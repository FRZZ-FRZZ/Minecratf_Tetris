using UnityEngine;

/// <summary>
/// 地狱岩：上方无固体/玻璃时，在正上方一格生成火焰（GIF 动画）。
/// 被水浇灭后该格地狱岩不再自燃；雨天仍可燃烧（雨不浇灭地狱岩火）。
/// 火焰不挡碰撞、不参与消行，效果标签默认「火」（供 TNT 检测）。
/// 创建：Tools → Tetris → 特殊效果 → 地狱岩
/// </summary>
public class NetherrackSpecialEffect : PieceEffect
{
    [Header("火焰")]
    [ChineseLabel("火焰配置")]
    [SerializeField] private FireProfile fireProfile;

    private Sprite[] _cachedFireFrames;

    public override string EffectId => PieceShape.EffectNetherrack;

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public FireProfile Profile => fireProfile;

    public float FireAnimFps =>
        fireProfile != null ? fireProfile.FireAnimFps : 10f;

    public string FireTag =>
        fireProfile != null ? fireProfile.FireTag : PieceShape.EffectFire;

    public AudioClip[] FireBurnSfxClips =>
        fireProfile != null ? fireProfile.FireBurnSfxClips : null;

    public float FireAmbientTickSeconds =>
        fireProfile != null ? fireProfile.FireAmbientTickSeconds : 0.5f;

    public int FireAmbientChanceDenom =>
        fireProfile != null ? fireProfile.FireAmbientChanceDenom : 24;

    public int FireAmbientMaxOverlap =>
        fireProfile != null ? fireProfile.FireAmbientMaxOverlap : 3;

    public float FireAmbientPitchMin =>
        fireProfile != null ? fireProfile.FireAmbientPitchMin : 0.3f;

    public float FireAmbientPitchMax =>
        fireProfile != null ? fireProfile.FireAmbientPitchMax : 1f;

    public float FireAmbientVolumeMin =>
        fireProfile != null ? fireProfile.FireAmbientVolumeMin : 0.5f;

    public float FireAmbientVolumeMax =>
        fireProfile != null ? fireProfile.FireAmbientVolumeMax : 1f;

    public Sprite[] GetFireFrames()
    {
        if (fireProfile != null)
            return fireProfile.GetFireFrames();

        if (_cachedFireFrames != null && _cachedFireFrames.Length > 0)
            return _cachedFireFrames;

        return System.Array.Empty<Sprite>();
    }

    public override void OnAfterBoardChanged(TetrisBoard board)
    {
        if (board == null)
            return;
        if (fireProfile == null)
        {
            Debug.LogWarning("NetherrackSpecialEffect: 未指定火焰配置。", this);
            return;
        }

        board.BindNetherrackEffect(this);
        board.RefreshNetherrackFires(this);
        board.EnsureFireRuntime(fireProfile);
        board.BindFireBurnSfx(fireProfile);
    }

    private void OnValidate()
    {
        _cachedFireFrames = null;
    }
}
