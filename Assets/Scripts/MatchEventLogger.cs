using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// 整局事件 txt 记录：内存缓冲详细事件，每隔固定间隔批量写入文件（非 Debug.Log）。
/// </summary>
[AddComponentMenu("Tetris/Match Event Logger")]
[DisallowMultipleComponent]
public sealed class MatchEventLogger : MonoBehaviour
{
    private static MatchEventLogger _instance;

    [Header("开关")]
    [ChineseLabel("启用")]
    [SerializeField] private bool loggingEnabled = true;

    [Header("写入")]
    [ChineseLabel("写入间隔(秒)")]
    [SerializeField, Min(0.1f)] private float flushIntervalSeconds = 1f;

    [ChineseLabel("日志子文件夹")]
    [Tooltip("留空则 txt 直接写在 exe 同目录；可填 MatchLogs 等子文件夹名。")]
    [SerializeField] private string logFolderName = "";

    [Header("引用")]
    [ChineseLabel("游戏控制器")]
    [SerializeField] private GameController gameController;

    [ChineseLabel("游戏棋盘")]
    [SerializeField] private TetrisBoard board;

    private readonly List<string> _pendingLines = new List<string>(128);
    private StreamWriter _writer;
    private string _sessionFilePath;
    private float _sessionStartRealtime;
    private float _flushTimer;
    private int _sessionSerial;
    private int _batchIndex;
    private bool _sessionActive;
    private bool _boardSubscribed;
    private bool _loggingPaused;
    private float _pauseStartedRealtime;
    private float _accumulatedPauseSeconds;
    private bool _settingsSubscribed;

    private bool CanRecordEvents =>
        loggingEnabled && _sessionActive && !_loggingPaused;

    public static MatchEventLogger Instance
    {
        get
        {
            if (_instance != null)
                return _instance;
            _instance = FindObjectOfType<MatchEventLogger>();
            return _instance;
        }
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Debug.LogWarning("[MatchEventLogger] 场景中存在多个实例，仅保留先创建的。", this);
            return;
        }

        _instance = this;
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
        loggingEnabled = false;
#endif
        ResolveReferences();
    }

    private void OnEnable()
    {
        ResolveReferences();
        TrySubscribeBoard();
        TrySubscribeSettingsMode();
    }

    private void OnDisable()
    {
        UnsubscribeSettingsMode();
        UnsubscribeBoard();
        if (_sessionActive)
            EndSession("组件禁用");
    }

    private void OnDestroy()
    {
        if (_sessionActive)
            EndSession("组件销毁");
        if (_instance == this)
            _instance = null;
    }

    private void OnApplicationQuit()
    {
        if (_sessionActive)
            EndSession("应用退出");
    }

    private void Update()
    {
        if (!_sessionActive || !loggingEnabled || _writer == null || _loggingPaused)
            return;

        _flushTimer += Time.unscaledDeltaTime;
        if (_flushTimer < flushIntervalSeconds)
            return;

        _flushTimer = 0f;
        FlushPendingToFile(includeStateSnapshot: true);
    }

    private void ResolveReferences()
    {
        if (gameController == null)
            gameController = GetComponent<GameController>();
        if (gameController == null)
            gameController = FindObjectOfType<GameController>();

        if (board == null)
            board = GetComponent<TetrisBoard>();
        if (board == null && gameController != null)
            board = gameController.GetComponent<TetrisBoard>();
        if (board == null)
            board = FindObjectOfType<TetrisBoard>();
    }

    private void TrySubscribeBoard()
    {
        if (_boardSubscribed || board == null)
            return;

        board.FluidPieceLocked += OnFluidPieceLocked;
        _boardSubscribed = true;
    }

    private void UnsubscribeBoard()
    {
        if (!_boardSubscribed || board == null)
            return;

        board.FluidPieceLocked -= OnFluidPieceLocked;
        _boardSubscribed = false;
    }

    private void TrySubscribeSettingsMode()
    {
        if (_settingsSubscribed)
            return;

        SettingsMode.Changed += OnSettingsModeChanged;
        _settingsSubscribed = true;

        if (SettingsMode.IsOpen)
            PauseLogging(notify: _sessionActive);
    }

    private void UnsubscribeSettingsMode()
    {
        if (!_settingsSubscribed)
            return;

        SettingsMode.Changed -= OnSettingsModeChanged;
        _settingsSubscribed = false;
    }

    private void OnSettingsModeChanged(bool open)
    {
        if (open)
            PauseLogging(notify: true);
        else
            ResumeLogging();
    }

    private void PauseLogging(bool notify)
    {
        if (_loggingPaused)
            return;

        _loggingPaused = true;
        _pauseStartedRealtime = Time.realtimeSinceStartup;

        if (!notify || !_sessionActive || _writer == null)
            return;

        FlushPendingToFile(includeStateSnapshot: false);
        WriteDirect($"[{FormatSessionElapsed()}] [系统] 进入设置，暂停日志记录");
        WriteDirect(string.Empty);
        _writer.Flush();
    }

    private void ResumeLogging(bool writeMarker = true)
    {
        if (!_loggingPaused)
            return;

        _accumulatedPauseSeconds += Mathf.Max(0f, Time.realtimeSinceStartup - _pauseStartedRealtime);
        _pauseStartedRealtime = 0f;
        _loggingPaused = false;

        if (!writeMarker || !_sessionActive || _writer == null)
            return;

        WriteDirect($"[{FormatSessionElapsed()}] [系统] 退出设置，恢复日志记录");
        WriteDirect(string.Empty);
        _writer.Flush();
    }

    public void BeginSession()
    {
        if (!loggingEnabled)
            return;

        ResolveReferences();
        TrySubscribeBoard();

        if (_sessionActive)
            EndSession("新局覆盖");

        _sessionSerial++;
        _batchIndex = 0;
        _flushTimer = 0f;
        _sessionStartRealtime = Time.realtimeSinceStartup;
        _accumulatedPauseSeconds = 0f;
        _pauseStartedRealtime = 0f;
        _loggingPaused = false;
        _pendingLines.Clear();

        string folder = GameLocalPaths.EnsureDirectory(logFolderName);
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        _sessionFilePath = Path.Combine(folder, $"Match_{stamp}_{_sessionSerial:D3}.txt");

        try
        {
            _writer = new StreamWriter(_sessionFilePath, false, new UTF8Encoding(true));
            _sessionActive = true;

            WriteDirect("========== 局开始 ==========");
            WriteDirect($"本地时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            WriteDirect($"exe目录: {GameLocalPaths.ExecutableDirectory}");
            WriteDirect($"文件路径: {_sessionFilePath}");
            WriteDirect($"Unity版本: {Application.unityVersion}");
            WriteDirect($"平台: {Application.platform}");
            AppendBoardHeader();
            WriteDirect(string.Empty);
            _writer.Flush();
        }
        catch (Exception ex)
        {
            Debug.LogError($"[MatchEventLogger] 无法创建日志文件: {ex.Message}", this);
            CloseWriter();
            _sessionActive = false;
            return;
        }

        Enqueue("系统", "局开始");

        if (SettingsMode.IsOpen)
            PauseLogging(notify: true);
    }

    public void EndSession(string reason)
    {
        if (!_sessionActive)
            return;

        if (_loggingPaused)
            ResumeLogging(writeMarker: false);

        Enqueue("系统", $"局结束: {reason}");
        FlushPendingToFile(includeStateSnapshot: true);

        WriteDirect(string.Empty);
        WriteDirect("========== 局结束 ==========");
        WriteDirect($"结束原因: {reason}");
        WriteDirect($"局时长: {FormatSessionElapsed()}");
        if (gameController != null)
            WriteDirect($"最终得分: {gameController.CurrentScore}");

        CloseWriter();
        _sessionActive = false;

        Debug.Log($"[MatchEventLogger] 本局日志已保存: {_sessionFilePath}", this);
    }

    public void LogSpawn(PieceShape shape, int originX, int originY)
    {
        if (!CanRecordEvents || shape == null)
            return;

        Enqueue("生成", DescribeShape(shape) + $" 出生点=({originX},{originY})");
    }

    public void LogLock(PieceShape shape, int originX, int originY, int predictedClearRows)
    {
        if (!CanRecordEvents || shape == null)
            return;

        string cells = DescribeShapeCellsOnBoard(shape, originX, originY);
        Enqueue(
            "锁定",
            DescribeShape(shape) +
            $" 原点=({originX},{originY}) 落点格={cells} 预测满行数={predictedClearRows}");
        EnqueueBoardCellDetail("锁定后");
    }

    public void LogLineClear(int clearedRows, int scoreAfter)
    {
        if (!CanRecordEvents || clearedRows <= 0)
            return;

        Enqueue("消行", $"清除行数={clearedRows} 当前得分={scoreAfter}");
    }

    public void LogHardDrop(int fromY, int toY)
    {
        if (!CanRecordEvents)
            return;

        Enqueue("硬降", $"Y {fromY} -> {toY}");
    }

    private void OnFluidPieceLocked(FluidPieceLockRecord record)
    {
        if (!CanRecordEvents)
            return;

        Enqueue(
            $"流体锁定",
            $"{record.Kind} 原点=({record.OriginX},{record.OriginY}) 格数={record.CellsAdded} 液量={record.AmountAdded} 效果={record.ShapeEffectId}");
        EnqueueBoardCellDetail("流体锁定后");
    }

    private void Enqueue(string category, string message)
    {
        if (!CanRecordEvents)
            return;

        string line = $"[{FormatSessionElapsed()}] [{category}] {message}";
        _pendingLines.Add(line);
    }

    private void EnqueueContinuation(string message)
    {
        if (!CanRecordEvents)
            return;

        _pendingLines.Add($"           {message}");
    }

    private void EnqueueBoardCellDetail(string phaseLabel)
    {
        if (board == null || board.Border == null)
            return;

        int w = board.Width;
        int h = board.Height;
        var ascii = new StringBuilder(w * h + h * 8);
        ascii.Append($"{phaseLabel} ASCII(y高→低) ");
        for (int y = h - 1; y >= 0; y--)
        {
            if (y != h - 1)
                ascii.Append(" | ");
            ascii.Append(y.ToString().PadLeft(2)).Append(':');
            for (int x = 0; x < w; x++)
                ascii.Append(DescribeBoardCellChar(x, y));
        }

        Enqueue("盘面", ascii.ToString());

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                string detail = DescribeBoardCellDetail(x, y);
                if (!string.IsNullOrEmpty(detail))
                    EnqueueContinuation(detail);
            }
        }
    }

    private void FlushPendingToFile(bool includeStateSnapshot)
    {
        if (!_sessionActive || _writer == null)
            return;

        if (_pendingLines.Count == 0 && !includeStateSnapshot)
            return;

        _batchIndex++;
        WriteDirect($"---------- 批次 #{_batchIndex} 间隔={flushIntervalSeconds:0.###}s 时刻={FormatSessionElapsed()} ----------");

        for (int i = 0; i < _pendingLines.Count; i++)
            WriteDirect(_pendingLines[i]);

        _pendingLines.Clear();

        if (includeStateSnapshot)
            WriteStateSnapshot();

        WriteDirect(string.Empty);
        _writer.Flush();
    }

    private void WriteStateSnapshot()
    {
        if (gameController != null)
            WriteDirect($"[状态] 得分={gameController.CurrentScore} 进行中={gameController.IsPlaying}");

        if (board == null || board.Border == null)
            return;

        int w = board.Width;
        int h = board.Height;
        int occupied = 0;
        int glass = 0;
        int sulfurDevoured = 0;
        int waterCells = 0;
        int lavaCells = 0;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (board.GetFluidAmount(FluidKind.Water, x, y) >= FluidConstants.MinAmount)
                    waterCells++;
                if (board.GetFluidAmount(FluidKind.Lava, x, y) >= FluidConstants.MinAmount)
                    lavaCells++;

                if (!board.IsOccupied(x, y))
                    continue;

                occupied++;
                if (board.IsGlass(x, y))
                    glass++;
                if (board.IsSulfurAlreadyDevouredCell(x, y))
                    sulfurDevoured++;
            }
        }

        WriteDirect(
            $"[盘面] 尺寸={w}x{h} 占用={occupied} 玻璃={glass} 被吞噬态={sulfurDevoured} 水格={waterCells} 熔岩格={lavaCells}");
    }

    private void AppendBoardHeader()
    {
        if (board == null || board.Border == null)
        {
            WriteDirect("棋盘: (未绑定)");
            return;
        }

        WriteDirect($"棋盘尺寸: {board.Width} x {board.Height}");
    }

    private static string DescribeShape(PieceShape shape)
    {
        string name = string.IsNullOrEmpty(shape.name) ? "?" : shape.name;
        string effect = string.IsNullOrEmpty(shape.effectId) ? "(无效果)" : shape.effectId;
        string lib = shape.sourceLibrary != null ? shape.sourceLibrary.LibraryName : "(无库)";
        return $"形状={name} 效果={effect} 库={lib}";
    }

    private char DescribeBoardCellChar(int x, int y)
    {
        BoardCellKind kind = board.GetCellKind(x, y);
        byte water = board.GetFluidAmount(FluidKind.Water, x, y);
        byte lava = board.GetFluidAmount(FluidKind.Lava, x, y);

        if (kind == BoardCellKind.Fire)
            return 'f';
        if (kind == BoardCellKind.Glass || board.IsGlass(x, y))
            return 'g';
        if (kind == BoardCellKind.Empty)
        {
            if (lava >= FluidConstants.MinAmount)
                return 'L';
            if (water >= FluidConstants.MinAmount)
                return 'W';
            return '.';
        }

        if (board.IsLeafCell(x, y))
            return 'T';

        string effectId = board.GetEffectId(x, y);
        if (!string.IsNullOrEmpty(effectId))
        {
            char c = char.ToUpperInvariant(effectId[0]);
            if (char.IsLetterOrDigit(c))
                return c;
        }

        return '#';
    }

    private string DescribeBoardCellDetail(int x, int y)
    {
        BoardCellKind kind = board.GetCellKind(x, y);
        byte water = board.GetFluidAmount(FluidKind.Water, x, y);
        byte lava = board.GetFluidAmount(FluidKind.Lava, x, y);

        if (kind == BoardCellKind.Empty &&
            water < FluidConstants.MinAmount &&
            lava < FluidConstants.MinAmount)
        {
            return null;
        }

        SpriteRenderer renderer = board.GetLockedCell(x, y);
        string spriteName = renderer != null && renderer.sprite != null ? renderer.sprite.name : "-";
        string effectId = board.GetEffectId(x, y);
        string libraryName = board.GetSourceLibraryName(x, y);
        string libraryTag = board.GetSourceLibraryTag(x, y);

        var sb = new StringBuilder(96);
        sb.Append('(').Append(x).Append(',').Append(y).Append(") ");
        sb.Append("类型=").Append(kind);
        sb.Append(" 效果=").Append(string.IsNullOrEmpty(effectId) ? "-" : effectId);
        sb.Append(" 库=").Append(string.IsNullOrEmpty(libraryName) ? "-" : libraryName);
        if (!string.IsNullOrEmpty(libraryTag))
            sb.Append('/').Append(libraryTag);
        sb.Append(" 贴图=").Append(spriteName);
        if (water >= FluidConstants.MinAmount || lava >= FluidConstants.MinAmount)
            sb.Append(" 液量(w/l)=").Append(water).Append('/').Append(lava);

        AppendBoardCellFlags(sb, x, y);
        return sb.ToString();
    }

    private void AppendBoardCellFlags(StringBuilder sb, int x, int y)
    {
        var flags = new List<string>(8);
        if (board.IsBurning(x, y))
            flags.Add("燃烧");
        if (board.IsSulfurAlreadyDevouredCell(x, y))
        {
            if (board.IsGlassInDevourState(x, y))
                flags.Add("玻璃被吞噬态");
            else if (board.IsSlimeInDevourState(x, y))
                flags.Add("史莱姆被吞噬态");
            else
                flags.Add("被吞噬态");
        }
        if (board.IsObsidian(x, y))
            flags.Add("黑曜石");
        if (board.IsPortalFill(x, y))
            flags.Add("传送门填充");
        if (board.IsCombustible(x, y))
            flags.Add("可燃");
        if (board.IsSlime(x, y))
            flags.Add("粘液");
        if (board.IsBedrock(x, y))
            flags.Add("基岩");

        if (flags.Count == 0)
            return;

        sb.Append(" [");
        for (int i = 0; i < flags.Count; i++)
        {
            if (i > 0)
                sb.Append(',');
            sb.Append(flags[i]);
        }

        sb.Append(']');
    }

    private string DescribeShapeCellsOnBoard(PieceShape shape, int originX, int originY)
    {
        if (shape == null || board == null)
            return "[]";

        shape.EnsureCells();
        var sb = new StringBuilder();
        sb.Append('[');
        bool first = true;
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int by = board.ResolveDevourLockY(shape, lx, ly, originX, originY);
                if (!first)
                    sb.Append(", ");
                sb.Append('(').Append(bx).Append(',').Append(by).Append(')');
                first = false;
            }
        }

        sb.Append(']');
        return sb.ToString();
    }

    private string FormatSessionElapsed()
    {
        float elapsed = Time.realtimeSinceStartup - _sessionStartRealtime - _accumulatedPauseSeconds;
        if (_loggingPaused && _pauseStartedRealtime > 0f)
            elapsed -= Time.realtimeSinceStartup - _pauseStartedRealtime;

        elapsed = Mathf.Max(0f, elapsed);
        int minutes = (int)(elapsed / 60f);
        float seconds = elapsed - minutes * 60f;
        return $"{minutes:00}:{seconds:00.000}";
    }

    private void WriteDirect(string line)
    {
        _writer?.WriteLine(line);
    }

    private void CloseWriter()
    {
        if (_writer == null)
            return;

        try
        {
            _writer.Flush();
            _writer.Dispose();
        }
        catch
        {
            // ignore close errors
        }

        _writer = null;
    }
}
