using UnityEngine;

/// <summary>
/// 下界合金：TNT 爆炸不可摧毁（与铁砧同属硬编码免疫）。
/// 创建：Tools → Tetris → 特殊效果 → 下界合金
/// </summary>
public class NetheriteSpecialEffect : PieceEffect
{
    public const string LibraryNameKey = "netherite_block";

    [Header("标签")]
    [ChineseLabel("下界合金标签")]
    [SerializeField] private string netheriteTag = PieceShape.EffectNetherite;

    public override string EffectId =>
        string.IsNullOrWhiteSpace(netheriteTag)
            ? PieceShape.EffectNetherite
            : netheriteTag.Trim();

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public string NetheriteTag => EffectId;

    public static bool IsNetheriteLibraryName(string libraryName)
    {
        if (string.IsNullOrWhiteSpace(libraryName))
            return false;

        string name = libraryName.Trim();
        return string.Equals(name, LibraryNameKey, System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "下界合金块", System.StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsNetheriteShape(PieceShape shape)
    {
        if (shape == null)
            return false;

        if (string.Equals(shape.effectId, PieceShape.EffectNetherite, System.StringComparison.OrdinalIgnoreCase))
            return true;

        if (shape.sourceLibrary != null)
        {
            if (shape.sourceLibrary.TryGetEffect<NetheriteSpecialEffect>(out _))
                return true;
            if (IsNetheriteLibraryName(shape.sourceLibrary.LibraryName))
                return true;
        }

        return false;
    }

    public static bool IsNetheriteCell(TetrisBoard board, int x, int y)
    {
        if (board == null || !board.IsInside(x, y))
            return false;

        if (board.HasEffectTag(x, y, PieceShape.EffectNetherite))
            return true;

        return IsNetheriteLibraryName(board.GetSourceLibraryName(x, y));
    }

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(netheriteTag))
            netheriteTag = PieceShape.EffectNetherite;
    }
}
