using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 噪波显现运行时：在「显现时长」内把整板显现层 _RevealProgress 从 0 线性驱动到 1。
/// </summary>
[AddComponentMenu("Tetris/Rain Wet Noise Appear Runtime")]
[DisallowMultipleComponent]
public sealed class RainWetNoiseAppearRuntime : MonoBehaviour
{
    [Header("引用")]
    [ChineseLabel("棋盘")]
    [SerializeField] private TetrisBoard board;

    [ChineseLabel("天气")]
    [SerializeField] private WeatherRuntime weather;

    private readonly List<RainWetCellMaterial> _batch = new List<RainWetCellMaterial>(16);
    private RainWetMaterialRuntime _materialRuntime;
    private RainWetBoardMaterial _boardMaterial;

    private bool _playing;
    private float _startTime;
    private float _duration = 0.7f;

    public bool IsPlaying => _playing;

    public static RainWetNoiseAppearRuntime EnsureOnBoard(TetrisBoard board)
    {
        if (board == null)
            return null;

        var existing = board.GetComponent<RainWetNoiseAppearRuntime>();
        if (existing != null)
        {
            existing.board = board;
            return existing;
        }

        var runtime = board.gameObject.AddComponent<RainWetNoiseAppearRuntime>();
        runtime.board = board;
        return runtime;
    }

    /// <summary>开始一批噪波显现；失败返回 false（调用方应回滚）。</summary>
    public bool TryStartAppearBatch(
        RainWetBoardMaterial boardMaterial,
        List<RainWetCellMaterial> batch,
        RainWetMaterialRuntime materialRuntime)
    {
        EnsureRefs();
        if (boardMaterial == null || batch == null || batch.Count == 0)
            return false;
        if (_playing)
            return false;

        _boardMaterial = boardMaterial;
        _materialRuntime = materialRuntime;
        _batch.Clear();
        _batch.AddRange(batch);

        // 同步天气引用，避免 NoiseAppear 侧 weather 为空时误走 FinishImmediate（立刻满显）
        if (weather == null && materialRuntime != null)
            weather = materialRuntime.GetComponent<WeatherRuntime>()
                ?? (board != null ? board.GetComponent<WeatherRuntime>() : null)
                ?? FindObjectOfType<WeatherRuntime>();

        if (weather == null || !weather.WetAppearNoiseEnabled)
        {
            FinishImmediate();
            return true;
        }

        _duration = Mathf.Max(0.01f, weather.WetAppearDuration);
        // 第二次及以后：开播前再强制 Reveal=0，并确认挂的是显现材质
        boardMaterial.ForceResetAppearLayer();
        if (!boardMaterial.BeginAppearLayer())
        {
            _batch.Clear();
            _boardMaterial = null;
            _materialRuntime = null;
            return false;
        }

        _playing = true;
        _startTime = Time.time;
        boardMaterial.SetAppearReveal(0f);
        return true;
    }

    public void NotifyRainStopped()
    {
        _playing = false;
        _batch.Clear();
        _boardMaterial?.CancelAppear();
        _boardMaterial = null;
        _materialRuntime = null;
    }

    private void Update()
    {
        if (!_playing || _boardMaterial == null)
            return;

        // 按墙钟从开始到结束：progress = elapsed / duration，写入显现进度 0→1
        float elapsed = Time.time - _startTime;
        float progress = Mathf.Clamp01(elapsed / _duration);
        if (progress >= 1f)
        {
            // 不要先 SetAppearReveal(1) 再收尾，否则会满显现一帧再关，第二次开播更易叠白
            CompleteAndSettle();
            return;
        }

        _boardMaterial.SetAppearReveal(progress);
    }

    private void FinishImmediate()
    {
        CompleteAndSettle();
    }

    private void CompleteAndSettle()
    {
        _playing = false;
        var snapshot = new List<RainWetCellMaterial>(_batch);
        _batch.Clear();

        RainWetBoardMaterial boardMat = _boardMaterial;
        RainWetMaterialRuntime matRt = _materialRuntime;
        _boardMaterial = null;
        _materialRuntime = null;

        // 先硬重置显现层（Reveal 必须回到 0），再并入已湿。
        // 若先 SetAppearReveal(1) 再 Bind，容易把 Reveal=1 留到第二次开播，噪波蒙版失效、立刻满显。
        boardMat?.EndAppearLayer();
        matRt?.SettleAppearBatch(snapshot);
    }

    private void Awake()
    {
        EnsureRefs();
    }

    private void EnsureRefs()
    {
        if (board == null)
            board = GetComponent<TetrisBoard>();
        if (board == null)
            board = FindObjectOfType<TetrisBoard>();

        if (weather == null)
            weather = FindObjectOfType<WeatherRuntime>();
        if (weather == null && board != null && board.Border != null)
            weather = WeatherRuntime.EnsureInScene(board.Border);
    }
}
