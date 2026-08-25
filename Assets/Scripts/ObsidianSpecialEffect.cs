using UnityEngine;

/// <summary>
/// Obsidian Special Effect: when obsidian forms a closed rectangular interior
/// (no concave/convex outline) with width &gt;= 2 and height &gt;= 3, clear interior
/// blocks then fill with the special sprite. On board change fills are re-evaluated.
/// GIF 填充贴图会自动拆帧循环播放。
/// Create: Tools → Tetris → 特殊效果 → Obsidian Special Effect
/// </summary>
public class ObsidianSpecialEffect : PieceEffect
{
    [Header("填充")]
    [ChineseLabel("填充贴图")]
    [SerializeField] private Sprite fillSprite;

    [ChineseLabel("动画帧率")]
    [SerializeField, Min(0.1f)] private float animationFps = 10f;

    [ChineseLabel("内部最小宽度(须大于等于)")]
    [SerializeField, Min(0)] private int minInteriorWidth = 2;

    [ChineseLabel("内部最小高度(须大于等于)")]
    [SerializeField, Min(0)] private int minInteriorHeight = 3;

    [Header("消失音效")]
    [ChineseLabel("消失音效列表")]
    [SerializeField] private AudioClip[] vanishSfxClips;

    [SerializeField, HideInInspector] private byte[] embeddedGifBytes;

    private Sprite[] _cachedFrames;

    public override string EffectId => PieceShape.EffectObsidian;

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public Sprite FillSprite => fillSprite;

    public float AnimationFps => animationFps;

    public Sprite[] GetFillFrames()
    {
        if (_cachedFrames != null && _cachedFrames.Length > 0)
            return _cachedFrames;

        if (fillSprite == null)
            return System.Array.Empty<Sprite>();

        _cachedFrames = GifSpriteLoader.LoadFramesFromSprite(fillSprite, embeddedGifBytes);
        if (_cachedFrames == null || _cachedFrames.Length == 0)
            _cachedFrames = new[] { fillSprite };

        return _cachedFrames;
    }

    private void OnValidate()
    {
        _cachedFrames = null;
        if (GifSpriteLoader.TryRefreshEmbeddedGifBytes(fillSprite, ref embeddedGifBytes))
        {
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }
    }

    public void PlayVanishSfx()
    {
        if (vanishSfxClips == null || vanishSfxClips.Length == 0)
            return;

        AudioController audio = Object.FindObjectOfType<AudioController>();
        if (audio == null)
            return;

        audio.PlaySfxRandomOverlay(vanishSfxClips);
    }

    public override void OnAfterBoardChanged(TetrisBoard board)
    {
        if (board == null)
            return;

        if (board.ConsumePortalBreakSfxPending())
            PlayVanishSfx();

        if (fillSprite == null)
            return;

        int before = board.CountPortalFills();
        Sprite[] frames = GetFillFrames();
        Sprite first = frames.Length > 0 ? frames[0] : fillSprite;
        board.FillObsidianEnclosedVoids(
            first,
            minInteriorWidth,
            minInteriorHeight,
            frames,
            animationFps);

        int after = board.CountPortalFills();
        if (after > before)
            AchievementSystem.Instance?.NotifyNetherPortalActivated();

        if (before > 0 && after < before)
            PlayVanishSfx();
    }
}
