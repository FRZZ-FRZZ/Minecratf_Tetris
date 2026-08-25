using UnityEngine;

/// <summary>
/// TNT 爆炸表：范围格表、音效、免疫库、摄像机等爆炸相关配置，可被多个 TNT 效果共用。
/// 创建：Tools → Tetris → 特殊效果 → TNT 爆炸表
/// </summary>
public class TntBlastTable : ScriptableObject
{
    [Header("爆炸范围")]
    [SerializeField] private TntBlastShape blastShape = new TntBlastShape();

    [ChineseLabel("爆炸中心上移(格)")]
    [SerializeField] private float blastOriginYOffset = 0.06125f;

    [Header("爆炸音效")]
    [ChineseLabel("爆炸音效列表")]
    [SerializeField] private AudioClip[] explodeSfxClips;

    [Header("爆炸免疫")]
    [ChineseLabel("爆炸不可破坏的形状库")]
    [SerializeField] private PieceShapeLibrary[] explosionImmuneLibraries;

    [Header("激活音效")]
    [ChineseLabel("激活状态音效列表")]
    [SerializeField] private AudioClip[] primedSfxClips;

    [Header("爆炸摄像机")]
    [ChineseLabel("拉远量")]
    [SerializeField, Min(0f)] private float explodeZoomOut = 2f;

    [ChineseLabel("快速拉远时长(秒)")]
    [SerializeField, Min(0.01f)] private float explodeZoomOutSeconds = 0.1f;

    [ChineseLabel("缓慢复原时长(秒)")]
    [SerializeField, Min(0.05f)] private float explodeZoomRestoreSeconds = 0.6f;

    /// <summary>旧版半径，仅用于迁移空表。</summary>
    [SerializeField, HideInInspector] private int legacyBlastRadius = 2;

    public TntBlastShape BlastShape
    {
        get
        {
            if (blastShape == null)
                blastShape = new TntBlastShape();
            blastShape.EnsureInitialized(legacyBlastRadius);
            return blastShape;
        }
    }

    public float BlastOriginYOffset => blastOriginYOffset;
    public AudioClip[] ExplodeSfxClips => explodeSfxClips;
    public PieceShapeLibrary[] ExplosionImmuneLibraries => explosionImmuneLibraries;
    public AudioClip[] PrimedSfxClips => primedSfxClips;
    public float ExplodeZoomOut => explodeZoomOut;
    public float ExplodeZoomOutSeconds => explodeZoomOutSeconds;
    public float ExplodeZoomRestoreSeconds => explodeZoomRestoreSeconds;

    public AudioClip PickPrimedSfx() => SfxController.PickRandom(primedSfxClips);

    public void PlayExplodeSfx()
    {
        if (explodeSfxClips == null || explodeSfxClips.Length == 0)
            return;

        AudioController audio = Object.FindObjectOfType<AudioController>();
        if (audio == null)
            return;

        audio.PlaySfxBreakOverlay(explodeSfxClips);
    }

    private void OnValidate()
    {
        if (legacyBlastRadius < 0)
            legacyBlastRadius = 0;
        if (blastShape == null)
            blastShape = new TntBlastShape();
        blastShape.EnsureInitialized(legacyBlastRadius);
        if (explodeZoomOut < 0f)
            explodeZoomOut = 0f;
        if (explodeZoomOutSeconds < 0.01f)
            explodeZoomOutSeconds = 0.01f;
        if (explodeZoomRestoreSeconds < 0.05f)
            explodeZoomRestoreSeconds = 0.05f;
    }
}
