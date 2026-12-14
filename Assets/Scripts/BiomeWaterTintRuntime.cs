using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// 生物群系水色：每锁定若干块或按键切换群系，水色渐变到目标色（含场上已有水）。
/// </summary>
[AddComponentMenu("Tetris/Biome Water Tint Runtime")]
[DisallowMultipleComponent]
public sealed class BiomeWaterTintRuntime : MonoBehaviour
{
    [Header("引用")]
    [ChineseLabel("游戏控制器")]
    [SerializeField] private GameController gameController;

    [ChineseLabel("棋盘")]
    [SerializeField] private TetrisBoard board;

    [ChineseLabel("形状库选择器")]
    [SerializeField] private PieceShapeLibrarySelector shapeLibrarySelector;

    [Header("切换")]
    [ChineseLabel("每锁定块数")]
    [SerializeField, Min(1)] private int locksPerSwitch = 50;

    [ChineseLabel("渐变秒数")]
    [SerializeField, Min(0.05f)] private float fadeSeconds = 3f;

    [Header("调试")]
    [ChineseLabel("启用调试切换键")]
    [Tooltip("需同时勾选 GameController「启用调试按键」才会生效")]
    [SerializeField] private bool enableDebugSwitchKey = true;

    [ChineseLabel("调试切换键")]
    [FormerlySerializedAs("switchKey")]
    [SerializeField] private KeyCode debugSwitchKey = KeyCode.H;

    private int _lockCount;
    private bool _lerping;
    private float _lerpElapsed;
    private Color _lerpFrom;
    private Color _lerpTo;
    private string _targetTintId;
    private Color _displayColor;
    private string _displayTintId;
    private bool _hasDisplay;

    public static BiomeWaterTintRuntime EnsureOn(GameController controller)
    {
        if (controller == null)
            return null;

        var existing = controller.GetComponent<BiomeWaterTintRuntime>();
        if (existing != null)
        {
            existing.Bind(controller);
            return existing;
        }

        var runtime = controller.gameObject.AddComponent<BiomeWaterTintRuntime>();
        runtime.Bind(controller);
        return runtime;
    }

    public void Bind(GameController controller)
    {
        gameController = controller;
        if (controller == null)
            return;

        if (board == null)
            board = controller.Board;
        if (shapeLibrarySelector == null)
            shapeLibrarySelector = controller.ShapeLibrarySelector;
    }

    /// <summary>新开一局：清零锁定计数，并同步当前 session 水色为显示色。</summary>
    public void ResetMatch()
    {
        _lockCount = 0;
        _lerping = false;
        _lerpElapsed = 0f;
        SyncDisplayFromSession();
        PushTint(immediateBoard: true);
    }

    public void NotifyPieceLocked()
    {
        if (!isActiveAndEnabled)
            return;

        _lockCount++;
        int threshold = Mathf.Max(1, locksPerSwitch);
        if (_lockCount % threshold == 0)
            TrySwitchBiome();
    }

    private void Update()
    {
        if (CanUseDebugSwitchKey() && Input.GetKeyDown(debugSwitchKey))
            TrySwitchBiome();

        if (!_lerping)
            return;

        float duration = Mathf.Max(0.05f, fadeSeconds);
        _lerpElapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_lerpElapsed / duration);
        _displayColor = Color.Lerp(_lerpFrom, _lerpTo, t);
        _displayTintId = _targetTintId;
        _hasDisplay = true;
        PushTint(immediateBoard: true);

        if (t >= 1f)
        {
            _lerping = false;
            _displayColor = _lerpTo;
            ApplySessionToAll(_displayColor, _targetTintId);
        }
    }

    private bool CanUseDebugSwitchKey()
    {
        if (!enableDebugSwitchKey || debugSwitchKey == KeyCode.None)
            return false;

        if (gameController == null)
            return true;

        return gameController.EnableDebugKeys && gameController.IsMatchPlaying;
    }

    private void TrySwitchBiome()
    {
        WaterSpecialEffect water = ResolveWater();
        if (water == null)
            return;

        string currentId = _hasDisplay ? _displayTintId : water.SessionTintId;
        if (!water.TryPickWeightedTintExcluding(currentId, out string nextId, out Color nextColor))
            return;

        Color from = _hasDisplay ? _displayColor : water.SessionTintColor;
        _lerpFrom = from;
        _lerpTo = nextColor;
        _targetTintId = nextId;
        _lerpElapsed = 0f;
        _lerping = true;
        _displayColor = from;
        _displayTintId = nextId;
        _hasDisplay = true;

        // tintId 立刻切到目标，颜色从当前显示色开始渐变
        ApplySessionToAll(from, nextId);
        PushTint(immediateBoard: true);
    }

    private void SyncDisplayFromSession()
    {
        WaterSpecialEffect water = ResolveWater();
        if (water == null)
        {
            _hasDisplay = false;
            return;
        }

        _displayColor = water.SessionTintColor;
        _displayTintId = water.SessionTintId;
        _hasDisplay = true;
        _targetTintId = _displayTintId;
    }

    private void PushTint(bool immediateBoard)
    {
        if (!_hasDisplay)
            return;

        ApplySessionToAll(_displayColor, _displayTintId);

        if (immediateBoard && board != null)
            board.ApplyGlobalWaterTint(_displayColor);

        gameController?.ApplyWaterBiomeTint(_displayColor, _displayTintId);
    }

    private void ApplySessionToAll(Color color, string tintId)
    {
        if (shapeLibrarySelector != null)
        {
            shapeLibrarySelector.ApplyWaterSessionTintToAll(color, tintId);
            return;
        }

        WaterSpecialEffect water = ResolveWater();
        water?.ApplySessionTint(color, tintId);
    }

    private WaterSpecialEffect ResolveWater()
    {
        if (shapeLibrarySelector != null)
            return shapeLibrarySelector.FindWaterEffect();
        return null;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (locksPerSwitch < 1)
            locksPerSwitch = 1;
        if (fadeSeconds < 0.05f)
            fadeSeconds = 0.05f;
    }
#endif
}
