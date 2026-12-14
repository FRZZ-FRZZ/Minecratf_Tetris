using UnityEngine;
/// <summary>
/// 水方块：灰度动画按权重随机映射为列表中的颜色（每局开始游戏时抽取）。
/// 可被其它方块下落占位；液体被挤到上方继续流动。
/// 树叶与液体共存：同高渲染、参与流动，可流出（不再吸水满层）。
/// 创建：Tools → Tetris → 特殊效果 → 水
/// </summary>
public class WaterSpecialEffect : PieceEffect, IFluidEffectConfig
{
    [System.Serializable]
    public class GrayscaleTintEntry
    {
        [ChineseLabel("名称ID")]
        public string tintId;

        [ChineseLabel("灰度映射颜色")]
        public Color tintColor = GrayscaleTintSprite.DefaultWaterTint;

        [ChineseLabel("权重")]
        [Min(0f)]
        public float weight = 1f;
    }

    [Header("动画")]
    [ChineseLabel("方块动画")]
    [SerializeField] private AnimatedSpriteProfile blockAnimation;

    [Header("下落")]
    [ChineseLabel("每步最大流量")]
    [SerializeField, Min(1)] private int flowRatePerStep = FluidConstants.MaxAmount;

    [ChineseLabel("每步流动量")]
    [SerializeField, Min(1)] private int flowAmountPerStep = FluidConstants.DefaultFlowAmountPerStep;

    [ChineseLabel("每 tick 模拟步数")]
    [SerializeField, Min(1)] private int stepsPerTick = 2;

    [Header("着色")]
    [ChineseLabel("启用灰度着色")]
    [SerializeField] private bool useGrayscaleTint = true;

    [ChineseLabel("灰度映射颜色列表")]
    [SerializeField] private GrayscaleTintEntry[] tintEntries =
    {
        new GrayscaleTintEntry(),
    };

    [System.NonSerialized] private Color _sessionTintColor = GrayscaleTintSprite.DefaultWaterTint;
    [System.NonSerialized] private string _sessionTintId;
    [System.NonSerialized] private bool _hasSessionTint;

    public override string EffectId => PieceShape.EffectWater;

    public FluidKind FluidKind => FluidKind.Water;

    public bool UseGrayscaleTint => useGrayscaleTint;

    public float FallCellsPerSecond => Mathf.Max(0.1f, flowRatePerStep);

    public byte FlowRatePerStep => (byte)Mathf.Clamp(flowRatePerStep, 1, FluidConstants.MaxAmount);

    public byte FlowAmountPerStep =>
        (byte)Mathf.Clamp(flowAmountPerStep, 1, FluidConstants.MaxAmount);

    public int StepsPerTick => Mathf.Max(1, stepsPerTick);

    public Color SessionTintColor => _hasSessionTint ? _sessionTintColor : GetFallbackTintColor();

    public string SessionTintId => _hasSessionTint ? _sessionTintId : GetFallbackTintId();

    public override void OnAfterBoardChanged(TetrisBoard board)
    {
        if (board == null)
            return;

        FluidRuntime runtime = FluidRuntime.GetOrCreate(board);
        runtime.BindEffect(this);
        runtime.EnqueueUnsettledFluid(FluidKind.Water);
    }

    /// <summary>获取含水方块底层水动画参数。</summary>
    public bool TryGetUnderlayAnimation(
        out Sprite[] frames,
        out float fps,
        out Sprite maskSprite,
        out Sprite borderSprite)
    {
        frames = null;
        fps = 10f;
        maskSprite = null;
        borderSprite = null;

        if (blockAnimation == null)
            return false;

        frames = blockAnimation.GetFrames();
        if (frames == null || frames.Length <= 1)
            return false;

        fps = blockAnimation.AnimationFps;
        maskSprite = blockAnimation.GetMaskSprite();
        borderSprite = frames[0];
        return true;
    }

    /// <summary>写入动画与着色运行时字段（由形状库 StampRuntimeMeta 调用）。</summary>
    public void StampRuntimeMeta(PieceShape shape)
    {
        if (shape == null)
            return;

        shape.animatedFrames = null;
        shape.animatedFps = 10f;
        shape.animatedMaskSprite = null;
        shape.useAnimatedGrayscaleTint = useGrayscaleTint;
        shape.animatedGrayscaleTintColor = SessionTintColor;
        shape.animatedGrayscaleTintId = SessionTintId;

        if (blockAnimation == null)
            return;

        Sprite[] frames = blockAnimation.GetFrames();
        if (frames == null || frames.Length <= 1)
            return;

        shape.animatedFrames = frames;
        shape.animatedFps = blockAnimation.AnimationFps;
        shape.animatedMaskSprite = blockAnimation.GetMaskSprite();
        if (shape.stampedSprite == null)
            shape.stampedSprite = frames[0];
    }

    /// <summary>本局开始游戏时按权重重新抽取映射色。</summary>
    public void RollSessionTintColor()
    {
        GrayscaleTintEntry entry = PickWeightedTintEntry(excludeTintId: null);
        ApplySessionTint(
            entry != null ? entry.tintColor : GetFallbackTintColor(),
            entry != null ? entry.tintId : GetFallbackTintId());
    }

    /// <summary>写入本局水色与群系 ID（成就判定依赖 tintId）。</summary>
    public void ApplySessionTint(Color color, string tintId)
    {
        _sessionTintColor = color;
        _sessionTintId = tintId;
        _hasSessionTint = true;
    }

    /// <summary>按权重随机抽取另一群系（排除当前 tintId）。</summary>
    public bool TryPickWeightedTintExcluding(string excludeTintId, out string tintId, out Color tintColor)
    {
        GrayscaleTintEntry entry = PickWeightedTintEntry(excludeTintId);
        if (entry == null)
        {
            tintId = null;
            tintColor = GetFallbackTintColor();
            return false;
        }

        tintId = entry.tintId;
        tintColor = entry.tintColor;
        return true;
    }

    private GrayscaleTintEntry PickWeightedTintEntry(string excludeTintId)
    {
        if (tintEntries == null || tintEntries.Length == 0)
            return null;

        bool exclude = !string.IsNullOrWhiteSpace(excludeTintId);
        string excludeTrim = exclude ? excludeTintId.Trim() : null;

        float total = 0f;
        for (int i = 0; i < tintEntries.Length; i++)
        {
            GrayscaleTintEntry entry = tintEntries[i];
            if (!IsSelectableTintEntry(entry, exclude, excludeTrim))
                continue;
            total += Mathf.Max(0f, entry.weight);
        }

        if (total <= 0.0001f)
            return null;

        float roll = Random.Range(0f, total);
        for (int i = 0; i < tintEntries.Length; i++)
        {
            GrayscaleTintEntry entry = tintEntries[i];
            if (!IsSelectableTintEntry(entry, exclude, excludeTrim))
                continue;

            float w = Mathf.Max(0f, entry.weight);
            if (roll < w)
                return entry;

            roll -= w;
        }

        for (int i = tintEntries.Length - 1; i >= 0; i--)
        {
            if (IsSelectableTintEntry(tintEntries[i], exclude, excludeTrim))
                return tintEntries[i];
        }

        return null;
    }

    private static bool IsSelectableTintEntry(GrayscaleTintEntry entry, bool exclude, string excludeTrim)
    {
        if (entry == null)
            return false;

        if (!exclude)
            return true;

        string id = entry.tintId?.Trim() ?? string.Empty;
        return !string.Equals(id, excludeTrim, System.StringComparison.OrdinalIgnoreCase);
    }

    private Color GetFallbackTintColor()
    {
        if (tintEntries != null)
        {
            for (int i = 0; i < tintEntries.Length; i++)
            {
                if (tintEntries[i] != null)
                    return tintEntries[i].tintColor;
            }
        }

        return GrayscaleTintSprite.DefaultWaterTint;
    }

    private string GetFallbackTintId()
    {
        if (tintEntries != null)
        {
            for (int i = 0; i < tintEntries.Length; i++)
            {
                if (tintEntries[i] != null)
                    return tintEntries[i].tintId;
            }
        }

        return null;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (flowRatePerStep < 1)
            flowRatePerStep = 1;
        if (flowAmountPerStep < 1)
            flowAmountPerStep = FluidConstants.DefaultFlowAmountPerStep;
        if (stepsPerTick < 1)
            stepsPerTick = 1;

        if (tintEntries == null || tintEntries.Length == 0)
            tintEntries = new[] { new GrayscaleTintEntry() };

        for (int i = 0; i < tintEntries.Length; i++)
        {
            if (tintEntries[i] == null)
                tintEntries[i] = new GrayscaleTintEntry();
            if (tintEntries[i].weight < 0f)
                tintEntries[i].weight = 0f;
        }
    }
#endif
}
