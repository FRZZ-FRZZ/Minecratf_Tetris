using UnityEngine;

/// <summary>
/// TNT 特殊效果配置。锁定后由 TntRuntime 监测周围标签并激活。
/// 爆炸范围/音效/免疫/摄像由「爆炸表」资源配置。
/// 创建：Tools → Tetris → 特殊效果 → TNT Special Effect
/// </summary>
public class TntSpecialEffect : PieceEffect
{
    [Header("触发标签（以后火/红石可挂同名 EffectId）")]
    [ChineseLabel("火标签")]
    [SerializeField] private string fireTag = "火";

    [ChineseLabel("红石充能标签")]
    [SerializeField] private string redstoneTag = "红石充能";

    [Header("监测")]
    [ChineseLabel("监测间隔(秒)")]
    [SerializeField, Min(0.05f)] private float monitorInterval = 0.25f;

    [ChineseLabel("锁定就爆炸(测试)")]
    [SerializeField] private bool explodeOnLock;

    [Header("引信")]
    [ChineseLabel("标签激活引信(秒)")]
    [SerializeField, Min(0.01f)] private float tagFuseSeconds = 4f;

    [ChineseLabel("爆炸波及引信最短(秒)")]
    [SerializeField, Min(0.01f)] private float chainFuseMin = 0.5f;

    [ChineseLabel("爆炸波及引信最长(秒)")]
    [SerializeField, Min(0.01f)] private float chainFuseMax = 1.45f;

    [Header("运动（激活瞬间冲量，非持续速度）")]
    [ChineseLabel("瞬间垂直冲量(格/秒)")]
    [SerializeField] private float activateVerticalSpeed = 4f;

    [ChineseLabel("瞬间水平冲量(格/秒)")]
    [SerializeField] private float activateHorizontalSpeed = 4f;

    [ChineseLabel("冲量衰减")]
    [SerializeField, Min(0f)] private float impulseDrag = 18f;

    [ChineseLabel("重力(格/秒²)")]
    [SerializeField, Min(0f)] private float gravity = 28f;

    [Header("闪烁")]
    [ChineseLabel("每秒闪烁次数")]
    [SerializeField, Min(0.1f)] private float flashesPerSecond = 2f;

    [ChineseLabel("亮部亮度增加(%)")]
    [SerializeField, Min(0f)] private float brightBoostPercent = 100f;

    [Header("爆炸")]
    [ChineseLabel("爆炸表")]
    [SerializeField] private TntBlastTable blastTable;

    /// <summary>旧版内嵌爆炸表；未指定爆炸表资源时作回退。</summary>
    [SerializeField, HideInInspector] private TntBlastShape blastShape = new TntBlastShape();

    /// <summary>旧版爆炸中心上移；未指定爆炸表资源时作回退。</summary>
    [SerializeField, HideInInspector] private float blastOriginYOffset = 0.06125f;

    /// <summary>旧版半径字段，仅用于迁移到爆炸范围表。</summary>
    [SerializeField, HideInInspector] private int blastRadius = 2;

    [SerializeField, HideInInspector] private AudioClip[] explodeSfxClips;
    [SerializeField, HideInInspector] private PieceShapeLibrary[] explosionImmuneLibraries;
    [SerializeField, HideInInspector] private AudioClip[] primedSfxClips;
    [SerializeField, HideInInspector] private float explodeZoomOut = 2f;
    [SerializeField, HideInInspector] private float explodeZoomOutSeconds = 0.1f;
    [SerializeField, HideInInspector] private float explodeZoomRestoreSeconds = 0.6f;

    public override string EffectId => PieceShape.EffectTnt;

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public string FireTag => fireTag;
    public string RedstoneTag => redstoneTag;
    public float MonitorInterval => monitorInterval;
    public bool ExplodeOnLock => explodeOnLock;
    public float TagFuseSeconds => tagFuseSeconds;
    public float ChainFuseMin => Mathf.Min(chainFuseMin, chainFuseMax);
    public float ChainFuseMax => Mathf.Max(chainFuseMin, chainFuseMax);
    public float ActivateVerticalSpeed => activateVerticalSpeed;
    public float ActivateHorizontalSpeed => activateHorizontalSpeed;
    public float ImpulseDrag => impulseDrag;
    public float Gravity => gravity;
    public float FlashesPerSecond => flashesPerSecond;
    /// <summary>亮部叠白强度：1 + 亮度增加%/100（100% → 全白闪）。</summary>
    public float BrightMultiplier => 1f + Mathf.Max(0f, brightBoostPercent) / 100f;

    public TntBlastTable BlastTable => blastTable;

    public TntBlastShape BlastShape
    {
        get
        {
            if (blastTable != null)
                return blastTable.BlastShape;

            if (blastShape == null)
                blastShape = new TntBlastShape();
            blastShape.EnsureInitialized(blastRadius);
            return blastShape;
        }
    }

    public float BlastOriginYOffset =>
        blastTable != null ? blastTable.BlastOriginYOffset : blastOriginYOffset;

    public float ExplodeZoomOut =>
        blastTable != null ? blastTable.ExplodeZoomOut : explodeZoomOut;

    public float ExplodeZoomOutSeconds =>
        blastTable != null ? blastTable.ExplodeZoomOutSeconds : explodeZoomOutSeconds;

    public float ExplodeZoomRestoreSeconds =>
        blastTable != null ? blastTable.ExplodeZoomRestoreSeconds : explodeZoomRestoreSeconds;

    public PieceShapeLibrary[] ExplosionImmuneLibraries =>
        blastTable != null ? blastTable.ExplosionImmuneLibraries : explosionImmuneLibraries;

    public AudioClip PickPrimedSfx() =>
        blastTable != null
            ? blastTable.PickPrimedSfx()
            : SfxController.PickRandom(primedSfxClips);

    public bool IsExplosionImmuneCell(TetrisBoard board, int x, int y)
    {
        if (board == null)
            return false;
        if (board.HasEffectTag(x, y, PieceShape.EffectAnvil))
            return true;
        if (NetheriteSpecialEffect.IsNetheriteCell(board, x, y))
            return true;
        if (CommandBlockSpecialEffect.IsCommandBlockCell(board, x, y))
            return true;
        return board.IsImmuneToExplosion(x, y, ExplosionImmuneLibraries);
    }

    /// <summary>尚未锁定的活动形状是否属于爆炸免疫（铁砧、下界合金、命令方块，或爆炸表里的免疫形状库）。</summary>
    public bool IsExplosionImmuneShape(PieceShape shape)
    {
        if (shape == null)
            return false;
        if (AnvilSpecialEffect.IsAnvilShape(shape))
            return true;
        if (NetheriteSpecialEffect.IsNetheriteShape(shape))
            return true;
        if (CommandBlockSpecialEffect.IsCommandBlockShape(shape))
            return true;

        PieceShapeLibrary[] libraries = ExplosionImmuneLibraries;
        if (libraries == null || libraries.Length == 0)
            return false;

        PieceShapeLibrary source = shape.sourceLibrary;
        string libName = source != null ? source.LibraryName : string.Empty;
        string effectId = !string.IsNullOrEmpty(shape.effectId)
            ? shape.effectId
            : (source != null ? source.EffectId : string.Empty);

        for (int i = 0; i < libraries.Length; i++)
        {
            PieceShapeLibrary lib = libraries[i];
            if (lib == null)
                continue;
            if (source != null && source == lib)
                return true;
            if (!string.IsNullOrEmpty(libName) &&
                string.Equals(lib.LibraryName, libName, System.StringComparison.OrdinalIgnoreCase))
                return true;

            string libEffect = lib.EffectId;
            if (!string.IsNullOrEmpty(libEffect) &&
                !string.IsNullOrEmpty(effectId) &&
                string.Equals(libEffect, effectId, System.StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public void PlayExplodeSfx()
    {
        if (blastTable != null)
        {
            blastTable.PlayExplodeSfx();
            return;
        }

        if (explodeSfxClips == null || explodeSfxClips.Length == 0)
            return;

        AudioController audio = AudioController.Instance;
        if (audio == null)
            return;

        audio.PlaySfxBreakOverlay(explodeSfxClips);
    }

    public override void OnAfterBoardChanged(TetrisBoard board)
    {
        if (board == null)
            return;
        TntRuntime runtime = TntRuntime.GetOrCreate(board);
        runtime.BindEffect(this);
        runtime.SyncIdleFromBoard();
        if (explodeOnLock)
            runtime.ActivateAllIdleTnt(tagFuseSeconds);
    }

    private void OnValidate()
    {
        if (monitorInterval < 0.05f)
            monitorInterval = 0.05f;
        if (tagFuseSeconds < 0.01f)
            tagFuseSeconds = 0.01f;
        if (chainFuseMin < 0.01f)
            chainFuseMin = 0.01f;
        if (chainFuseMax < chainFuseMin)
            chainFuseMax = chainFuseMin;
        if (flashesPerSecond < 0.1f)
            flashesPerSecond = 0.1f;
        if (brightBoostPercent < 0f)
            brightBoostPercent = 0f;
        if (blastRadius < 0)
            blastRadius = 0;
        if (blastTable == null)
        {
            if (blastShape == null)
                blastShape = new TntBlastShape();
            blastShape.EnsureInitialized(blastRadius);
        }
        if (gravity < 0f)
            gravity = 0f;
        if (impulseDrag < 0f)
            impulseDrag = 0f;
        if (explodeZoomOut < 0f)
            explodeZoomOut = 0f;
        if (explodeZoomOutSeconds < 0.01f)
            explodeZoomOutSeconds = 0.01f;
        if (explodeZoomRestoreSeconds < 0.05f)
            explodeZoomRestoreSeconds = 0.05f;
    }
}
