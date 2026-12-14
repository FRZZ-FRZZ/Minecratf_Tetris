using UnityEngine;

/// <summary>
/// 仙人掌：
/// 1) 操控中不可旋转；
/// 2) 形状每列最下方再附一格沙子（仙人掌格本身不变），下落和预览都显示；
/// 3) 下落过程中左右贴墙/贴块不清除，可正常滑落；
/// 4) 锁定时若左右贴到非仙人掌方块 → 只清除仙人掌，沙子留下；贴到仙人掌则可以锁上；
/// 5) 场上仙人掌左右贴到非仙人掌方块时清除；两株仙人掌相贴时只清更早锁定的，留下后锁定的。
/// 6) 正下方不是仙人掌也不是沙子时清除。
/// 创建：Tools → Tetris → 特殊效果 → 仙人掌
/// </summary>
public class CactusSpecialEffect : PieceEffect
{
    [Header("标签")]
    [ChineseLabel("仙人掌标签")]
    [SerializeField] private string cactusTag = PieceShape.EffectCactus;

    [ChineseLabel("底部沙子标签")]
    [SerializeField] private string sandTag = PieceShape.EffectSand;

    [Header("沙子")]
    [ChineseLabel("沙子贴图")]
    [Tooltip("附在形状下方的沙子；为空则用沙子形状库的方块贴图")]
    [SerializeField] private Sprite sandSprite;

    [ChineseLabel("沙子下落速度(格/秒)")]
    [SerializeField, Min(0.1f)] private float sandFallCellsPerSecond = 12f;

    public override string EffectId =>
        string.IsNullOrWhiteSpace(cactusTag)
            ? PieceShape.EffectCactus
            : cactusTag.Trim();

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public string CactusTag => EffectId;

    public string SandTag =>
        string.IsNullOrWhiteSpace(sandTag)
            ? PieceShape.EffectSand
            : sandTag.Trim();

    public Sprite SandSprite => sandSprite;

    public float SandFallCellsPerSecond => Mathf.Max(0.1f, sandFallCellsPerSecond);

    public static bool IsCactusShape(PieceShape shape)
    {
        if (shape == null || string.IsNullOrEmpty(shape.effectId))
            return false;

        if (string.Equals(shape.effectId, PieceShape.EffectCactus, System.StringComparison.OrdinalIgnoreCase))
            return true;

        return shape.sourceLibrary != null &&
               shape.sourceLibrary.TryGetEffect(out CactusSpecialEffect cactus) &&
               cactus != null &&
               string.Equals(shape.effectId, cactus.EffectId, System.StringComparison.OrdinalIgnoreCase);
    }

    public static CactusSpecialEffect FindConfigured(PieceShape shape = null)
    {
        if (shape != null &&
            shape.sourceLibrary != null &&
            shape.sourceLibrary.TryGetEffect(out CactusSpecialEffect onSource) &&
            onSource != null)
            return onSource;

        PieceShapeLibrarySelector selector = Object.FindObjectOfType<PieceShapeLibrarySelector>();
        if (selector == null)
            return null;

        return FindInLibraries(selector.Libraries);
    }

    private static CactusSpecialEffect FindInLibraries(System.Collections.Generic.IReadOnlyList<PieceShapeLibrary> libs)
    {
        if (libs == null)
            return null;

        for (int i = 0; i < libs.Count; i++)
        {
            PieceShapeLibrary lib = libs[i];
            if (lib != null &&
                lib.TryGetEffect(out CactusSpecialEffect cactus) &&
                cactus != null)
                return cactus;
        }

        return null;
    }

    /// <summary>
    /// 按当前仙人掌格，在每列最下方再记一格沙子。已盖章后不重算，避免刺掉仙人掌后沙子跟着消失。
    /// </summary>
    public static void EnsureSandFoot(PieceShape shape)
    {
        if (shape == null || !MoreSettingsStore.PieceSpecialEffects || !IsCactusShape(shape) || shape.sandFootStamped)
            return;

        shape.EnsureCells();
        var feet = new int[PieceShape.Size];
        for (int i = 0; i < feet.Length; i++)
            feet[i] = int.MinValue;

        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            int minLy = int.MaxValue;
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;
                if (ly < minLy)
                    minLy = ly;
            }

            if (minLy != int.MaxValue)
                feet[lx] = minLy - 1;
        }

        shape.sandFootLocalY = feet;
        shape.sandFootStamped = true;
    }

    public static bool HasSandFoot(PieceShape shape)
    {
        if (shape == null || shape.sandFootLocalY == null)
            return false;

        for (int i = 0; i < shape.sandFootLocalY.Length; i++)
        {
            if (shape.sandFootLocalY[i] != int.MinValue)
                return true;
        }

        return false;
    }

    public static int MinLocalY(PieceShape shape)
    {
        int min = PieceShape.Size;
        if (shape != null)
        {
            shape.EnsureCells();
            for (int lx = 0; lx < PieceShape.Size; lx++)
            {
                for (int ly = 0; ly < PieceShape.Size; ly++)
                {
                    if (shape.GetCell(lx, ly) && ly < min)
                        min = ly;
                }
            }
        }

        if (shape != null && shape.sandFootLocalY != null)
        {
            for (int i = 0; i < shape.sandFootLocalY.Length; i++)
            {
                int foot = shape.sandFootLocalY[i];
                if (foot != int.MinValue && foot < min)
                    min = foot;
            }
        }

        if (min >= PieceShape.Size)
            min = 0;
        return min;
    }

    public static bool SandFootCovers(PieceShape shape, int originX, int originY, int boardX, int boardY)
    {
        if (shape == null || shape.sandFootLocalY == null)
            return false;

        int n = Mathf.Min(shape.sandFootLocalY.Length, PieceShape.Size);
        for (int lx = 0; lx < n; lx++)
        {
            int ly = shape.sandFootLocalY[lx];
            if (ly == int.MinValue)
                continue;
            if (originX + lx == boardX && originY + ly == boardY)
                return true;
        }

        return false;
    }

    public static Sprite ResolveSandSprite(PieceShape shape, Sprite fallback)
    {
        CactusSpecialEffect cactus = FindConfigured(shape);
        Sprite sand = cactus != null ? cactus.ResolveSandSprite() : null;
        return sand != null ? sand : fallback;
    }

    public Sprite ResolveSandSprite()
    {
        if (sandSprite != null)
            return sandSprite;

        PieceShapeLibrarySelector selector = Object.FindObjectOfType<PieceShapeLibrarySelector>();
        if (selector == null)
            return null;

        System.Collections.Generic.IReadOnlyList<PieceShapeLibrary> libs = selector.Libraries;
        if (libs == null)
            return null;

        for (int i = 0; i < libs.Count; i++)
        {
            PieceShapeLibrary lib = libs[i];
            if (lib == null || !lib.TryGetEffect<SandSpecialEffect>(out _))
                continue;
            if (lib.PieceSprite != null)
                return lib.PieceSprite;
        }

        return null;
    }

    public override void OnAfterBoardChanged(TetrisBoard board)
    {
        if (board == null || !MoreSettingsStore.PieceSpecialEffects)
            return;

        board.ClearCactusWithLateralNeighbors(CactusTag);
        board.ClearCactusWithoutCactusOrSandBelow(CactusTag, SandTag);

        SandRuntime runtime = SandRuntime.GetOrCreate(board);
        if (runtime == null)
            return;

        runtime.BindSandParams(SandTag, SandFallCellsPerSecond);
        runtime.ScanAndStartFalling();
    }

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(cactusTag))
            cactusTag = PieceShape.EffectCactus;
        if (string.IsNullOrWhiteSpace(sandTag))
            sandTag = PieceShape.EffectSand;
        if (sandFallCellsPerSecond < 0.1f)
            sandFallCellsPerSecond = 0.1f;
    }
}
