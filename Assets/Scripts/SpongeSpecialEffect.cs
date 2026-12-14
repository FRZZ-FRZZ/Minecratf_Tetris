using UnityEngine;

/// <summary>
/// 海绵：干海绵碰到水时，以该格为中心清除范围内的水，并切换为湿海绵贴图（每格独立，湿后不再吸水）。
/// 锁定时与之后水流过来都会检测。
/// 创建：Tools → Tetris → 特殊效果 → 海绵
/// </summary>
public class SpongeSpecialEffect : PieceEffect
{
    public const string WetSuffix = "wet";

    [Header("标签")]
    [ChineseLabel("海绵标签")]
    [SerializeField] private string spongeTag = PieceShape.EffectSponge;

    [Header("吸水")]
    [ChineseLabel("清除边长（奇数）")]
    [SerializeField, Min(1)] private int clearSize = 5;

    [Header("贴图")]
    [ChineseLabel("干海绵贴图")]
    [SerializeField] private Sprite drySprite;

    [ChineseLabel("湿海绵贴图")]
    [SerializeField] private Sprite wetSprite;

    public override string EffectId =>
        string.IsNullOrWhiteSpace(spongeTag)
            ? PieceShape.EffectSponge
            : spongeTag.Trim();

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public string SpongeTag => EffectId;

    public int ClearSize => Mathf.Max(1, clearSize);

    public int ClearHalfExtent => ClearSize / 2;

    public Sprite DrySprite => drySprite;

    public Sprite WetSprite => wetSprite;

    public static string MakeWetEffectId(string tag) =>
        $"{tag}:{WetSuffix}";

    public static bool IsSpongeEffectId(string effectId, string tag)
    {
        if (string.IsNullOrEmpty(effectId) || string.IsNullOrEmpty(tag))
            return false;

        if (string.Equals(effectId, tag, System.StringComparison.OrdinalIgnoreCase))
            return true;

        return effectId.StartsWith(tag + ":", System.StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsWetSpongeEffectId(string effectId, string tag)
    {
        if (string.IsNullOrEmpty(effectId) || string.IsNullOrEmpty(tag))
            return false;

        return string.Equals(
            effectId,
            MakeWetEffectId(tag),
            System.StringComparison.OrdinalIgnoreCase);
    }

    public static SpongeSpecialEffect FindConfigured(PieceShape shape = null)
    {
        if (shape != null &&
            shape.sourceLibrary != null &&
            shape.sourceLibrary.TryGetEffect(out SpongeSpecialEffect onSource) &&
            onSource != null)
            return onSource;

        PieceShapeLibrarySelector selector = Object.FindObjectOfType<PieceShapeLibrarySelector>();
        if (selector == null)
            return null;

        return FindInLibraries(selector.Libraries);
    }

    private static SpongeSpecialEffect FindInLibraries(
        System.Collections.Generic.IReadOnlyList<PieceShapeLibrary> libs)
    {
        if (libs == null)
            return null;

        for (int i = 0; i < libs.Count; i++)
        {
            PieceShapeLibrary lib = libs[i];
            if (lib != null && lib.TryGetEffect(out SpongeSpecialEffect sponge) && sponge != null)
                return sponge;
        }

        return null;
    }

    public override void OnAfterBoardChanged(TetrisBoard board)
    {
        if (board == null)
            return;

        SpongeRuntime runtime = SpongeRuntime.GetOrCreate(board);
        runtime.BindEffect(this);
        board.TryProcessSpongeAbsorption(this);
    }

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(spongeTag))
            spongeTag = PieceShape.EffectSponge;
        if (clearSize < 1)
            clearSize = 1;
        if ((clearSize & 1) == 0)
            clearSize++;
    }
}
