using UnityEngine;

/// <summary>
/// 铁砧：
/// 1) 硬降锁定：清除铁砧所占各列中可砸穿的方块，铁砧落到列底（软降/自然落地锁定不触发）；
/// 2) 场上悬空或下方有可砸穿方块时像沙子一样下落；从上往下检索，可破坏则清除，碰到基岩/屏障则落在上方；
/// 3) 硬降砸列同样自上而下：可破坏清除，不可破坏则铁砧落在该格上方；
/// 4) 落到基岩或屏障上时触发「坚不可摧」成就；
/// 5) 可含水（水流入格内后保留，与树叶/脚手架同类）；
/// 6) TNT 爆炸不能破坏铁砧。
/// 创建：Tools → Tetris → 特殊效果 → 铁砧
/// </summary>
public class AnvilSpecialEffect : PieceEffect
{
    [Header("标签")]
    [ChineseLabel("铁砧标签")]
    [SerializeField] private string anvilTag = PieceShape.EffectAnvil;

    [Header("下落")]
    [ChineseLabel("下落速度(格/秒)")]
    [SerializeField, Min(0.1f)] private float fallCellsPerSecond = 14f;

    public override string EffectId =>
        string.IsNullOrWhiteSpace(anvilTag)
            ? PieceShape.EffectAnvil
            : anvilTag.Trim();

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public string AnvilTag => EffectId;

    public float FallCellsPerSecond => Mathf.Max(0.1f, fallCellsPerSecond);

    public static bool IsAnvilShape(PieceShape shape)
    {
        if (shape == null || string.IsNullOrEmpty(shape.effectId))
            return false;

        if (string.Equals(shape.effectId, PieceShape.EffectAnvil, System.StringComparison.OrdinalIgnoreCase))
            return true;

        return shape.sourceLibrary != null &&
               shape.sourceLibrary.TryGetEffect(out AnvilSpecialEffect anvil) &&
               anvil != null &&
               string.Equals(shape.effectId, anvil.EffectId, System.StringComparison.OrdinalIgnoreCase);
    }

    public static AnvilSpecialEffect FindConfigured(PieceShape shape = null)
    {
        if (shape != null &&
            shape.sourceLibrary != null &&
            shape.sourceLibrary.TryGetEffect(out AnvilSpecialEffect onSource) &&
            onSource != null)
            return onSource;

        PieceShapeLibrarySelector selector = Object.FindObjectOfType<PieceShapeLibrarySelector>();
        if (selector == null)
            return null;

        return FindInLibraries(selector.Libraries);
    }

    private static AnvilSpecialEffect FindInLibraries(
        System.Collections.Generic.IReadOnlyList<PieceShapeLibrary> libs)
    {
        if (libs == null)
            return null;

        for (int i = 0; i < libs.Count; i++)
        {
            PieceShapeLibrary lib = libs[i];
            if (lib != null && lib.TryGetEffect(out AnvilSpecialEffect anvil) && anvil != null)
                return anvil;
        }

        return null;
    }

    public override void OnAfterBoardChanged(TetrisBoard board)
    {
        if (board == null)
            return;

        AnvilRuntime runtime = AnvilRuntime.GetOrCreate(board);
        runtime.BindEffect(this);
        runtime.ScanAndStartFalling();
        runtime.NotifyRestingAnvilsOnIndestructible();
    }

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(anvilTag))
            anvilTag = PieceShape.EffectAnvil;
        if (fallCellsPerSecond < 0.1f)
            fallCellsPerSecond = 0.1f;
    }
}
