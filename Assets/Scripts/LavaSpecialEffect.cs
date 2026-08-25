using UnityEngine;

/// <summary>
/// 熔岩方块：接入流体系统，泰拉式流动；可被固体占位挤开。
/// 创建：Tools → Tetris → 特殊效果 → 熔岩
/// </summary>
public class LavaSpecialEffect : PieceEffect, IFluidEffectConfig
{
    [Header("动画")]
    [ChineseLabel("序列帧动画")]
    [SerializeField] private AnimatedSpriteProfile blockAnimation;

    [ChineseLabel("GIF动图贴图")]
    [SerializeField] private Sprite gifSourceSprite;

    [ChineseLabel("GIF动画帧率")]
    [SerializeField, Min(0.1f)] private float gifAnimationFps = 8f;

    [ChineseLabel("GIF剪贴蒙版")]
    [SerializeField] private Sprite gifMaskSprite;

    [SerializeField, HideInInspector] private byte[] embeddedGifBytes;

    [Header("流动")]
    [ChineseLabel("每步最大流量")]
    [SerializeField, Min(1)] private int flowRatePerStep = FluidConstants.MaxAmount;

    [ChineseLabel("每步流动量")]
    [SerializeField, Min(1)] private int flowAmountPerStep = FluidConstants.DefaultFlowAmountPerStep;

    [ChineseLabel("每 tick 模拟步数")]
    [SerializeField, Min(1)] private int stepsPerTick = 2;

    [Header("着色")]
    [ChineseLabel("启用灰度着色")]
    [SerializeField] private bool useGrayscaleTint = true;

    [ChineseLabel("灰度映射颜色")]
    [SerializeField] private Color tintColor = GrayscaleTintSprite.DefaultLavaTint;

    [Header("遇水反应")]
    [ChineseLabel("黑曜石贴图")]
    [SerializeField] private Sprite obsidianSprite;

    [ChineseLabel("石头贴图")]
    [SerializeField] private Sprite stoneSprite;

    [ChineseLabel("圆石贴图")]
    [SerializeField] private Sprite cobblestoneSprite;

    [Header("遇水反应扫描")]
    [ChineseLabel("有流体时每 tick 扫描")]
    [SerializeField] private bool enableCoexistencePeriodicScan = true;

    [Header("引火")]
    [ChineseLabel("火焰配置")]
    [SerializeField] private FireProfile fireProfile;

    [ChineseLabel("启用引火")]
    [SerializeField] private bool enableLavaFire = true;

    [ChineseLabel("判定间隔(秒)")]
    [SerializeField, Min(0.05f)] private float lavaFireTickSeconds = 0.5f;

    [ChineseLabel("引燃毗邻可燃概率")]
    [Tooltip("熔岩八邻可燃固体（含干燥树叶）直接着火的概率；不在熔岩上方生成空格火。")]
    [SerializeField, Range(0f, 1f)] private float lavaFireSpawnChance = 0.12f;

    [System.NonSerialized] private Color _sessionTintColor = GrayscaleTintSprite.DefaultLavaTint;
    [System.NonSerialized] private bool _hasSessionTint;

    private Sprite[] _cachedFrames;

    public override string EffectId => PieceShape.EffectLava;

    public FluidKind FluidKind => FluidKind.Lava;

    public bool UseGrayscaleTint => useGrayscaleTint;

    public byte FlowRatePerStep => (byte)Mathf.Clamp(flowRatePerStep, 1, FluidConstants.MaxAmount);

    public byte FlowAmountPerStep =>
        (byte)Mathf.Clamp(flowAmountPerStep, 1, FluidConstants.MaxAmount);

    public int StepsPerTick => Mathf.Max(1, stepsPerTick);

    public Color SessionTintColor => _hasSessionTint ? _sessionTintColor : tintColor;

    public Sprite ObsidianSprite => obsidianSprite;

    public Sprite StoneSprite => stoneSprite;

    public Sprite CobblestoneSprite => cobblestoneSprite;

    public bool EnableFluidReactionTickScan => enableCoexistencePeriodicScan;

    public FireProfile FireProfile => fireProfile;

    public bool EnableLavaFire => enableLavaFire && fireProfile != null;

    public float LavaFireTickSeconds => lavaFireTickSeconds;

    public float LavaFireSpawnChance => lavaFireSpawnChance;

    /// <summary>黑曜石贴图（需在 Inspector 配置）。</summary>
    public Sprite ResolveObsidianSprite() => obsidianSprite;

    public override void OnAfterBoardChanged(TetrisBoard board)
    {
        if (board == null)
            return;

        board.BindLavaEffect(this);
        LavaWaterReactionRuntime.GetOrCreate(board)?.BindEffect(this);
        LavaFireRuntime.GetOrCreate(board)?.BindEffect(this);
        if (fireProfile != null)
        {
            board.EnsureFireRuntime(fireProfile);
            board.BindFireBurnSfx(fireProfile);
        }
        FluidRuntime runtime = FluidRuntime.GetOrCreate(board);
        runtime.BindEffect(this);
        runtime.EnqueueUnsettledFluid(FluidKind.Lava);
    }

    public bool TryGetFluidAnimation(
        out Sprite[] frames,
        out float fps,
        out Sprite maskSprite,
        out Sprite borderSprite)
    {
        frames = ResolveFluidFrames(out fps, out maskSprite);
        borderSprite = frames != null && frames.Length > 0 ? frames[0] : null;
        return frames != null && frames.Length > 0;
    }

    public void StampRuntimeMeta(PieceShape shape)
    {
        if (shape == null)
            return;

        shape.animatedFrames = null;
        shape.animatedFps = 10f;
        shape.animatedMaskSprite = null;
        shape.useAnimatedGrayscaleTint = useGrayscaleTint;
        shape.animatedGrayscaleTintColor = SessionTintColor;
        shape.animatedGrayscaleTintId = null;

        Sprite[] frames = ResolveFluidFrames(out float fps, out Sprite maskSprite);
        if (frames == null || frames.Length == 0)
            return;

        shape.animatedFrames = frames;
        shape.animatedFps = fps;
        shape.animatedMaskSprite = maskSprite != null ? maskSprite : frames[0];
        if (shape.stampedSprite == null)
            shape.stampedSprite = frames[0];
    }

    public void RollSessionTintColor()
    {
        _sessionTintColor = tintColor;
        _hasSessionTint = true;
    }

    private Sprite[] ResolveFluidFrames(out float fps, out Sprite maskSprite)
    {
        fps = 10f;
        maskSprite = null;

        if (blockAnimation != null)
        {
            Sprite[] profileFrames = blockAnimation.GetFrames();
            if (profileFrames != null && profileFrames.Length > 0)
            {
                fps = blockAnimation.AnimationFps;
                maskSprite = blockAnimation.GetMaskSprite();
                if (maskSprite == null)
                    maskSprite = profileFrames[0];
                return profileFrames;
            }
        }

        if (_cachedFrames != null && _cachedFrames.Length > 0)
        {
            fps = gifAnimationFps;
            maskSprite = ResolveGifMask(_cachedFrames);
            return _cachedFrames;
        }

        if (gifSourceSprite == null)
            return System.Array.Empty<Sprite>();

        _cachedFrames = GifSpriteLoader.LoadFramesFromSprite(gifSourceSprite, embeddedGifBytes);
        if (_cachedFrames == null || _cachedFrames.Length == 0)
            _cachedFrames = new[] { gifSourceSprite };
        else if (_cachedFrames.Length > 1)
            GifSpriteLoader.SortSpriteFrames(_cachedFrames);

        fps = gifAnimationFps;
        maskSprite = ResolveGifMask(_cachedFrames);
        return _cachedFrames;
    }

    private Sprite ResolveGifMask(Sprite[] frames)
    {
        if (gifMaskSprite != null)
            return gifMaskSprite;
        if (blockAnimation != null && blockAnimation.GetMaskSprite() != null)
            return blockAnimation.GetMaskSprite();
        return frames != null && frames.Length > 0 ? frames[0] : gifSourceSprite;
    }

    private void OnValidate()
    {
        _cachedFrames = null;
        if (flowRatePerStep < 1)
            flowRatePerStep = 1;
        if (flowAmountPerStep < 1)
            flowAmountPerStep = FluidConstants.DefaultFlowAmountPerStep;
        if (stepsPerTick < 1)
            stepsPerTick = 1;
        if (gifAnimationFps < 0.1f)
            gifAnimationFps = 0.1f;
        if (lavaFireTickSeconds < 0.05f)
            lavaFireTickSeconds = 0.05f;
        if (lavaFireSpawnChance < 0f)
            lavaFireSpawnChance = 0f;

        if (GifSpriteLoader.TryRefreshEmbeddedGifBytes(gifSourceSprite, ref embeddedGifBytes))
        {
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }
    }
}
