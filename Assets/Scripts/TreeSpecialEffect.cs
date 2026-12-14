using UnityEngine;

/// <summary>
/// 树木：锁定时检测每个树格四向邻居，空则填充非实体树叶（可贴图）。
/// 创建：Tools → Tetris → 特殊效果 → 树木
/// </summary>
public class TreeSpecialEffect : PieceEffect
{
    private static readonly Vector2Int[] Neighbor4 =
    {
        new Vector2Int(0, 1),
        new Vector2Int(0, -1),
        new Vector2Int(1, 0),
        new Vector2Int(-1, 0),
    };

    [Header("树叶")]
    [ChineseLabel("树叶贴图")]
    [SerializeField] private Sprite leafSprite;

    [ChineseLabel("树叶效果标签")]
    [SerializeField] private string leafTag = "树叶";

    [ChineseLabel("生成树叶音效列表")]
    [SerializeField] private AudioClip[] leafPlaceSfxClips;

    [ChineseLabel("树叶音效音量")]
    [SerializeField, Range(0f, 1f)] private float leafPlaceSfxVolume = 0.55f;

    public override string EffectId => PieceShape.EffectTree;

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public Sprite LeafSprite => leafSprite;

    public string LeafTag =>
        string.IsNullOrWhiteSpace(leafTag) ? PieceShape.EffectLeaf : leafTag.Trim();

    public override void OnBeforeLock(
        TetrisBoard board,
        PieceShape lockingShape,
        int originX,
        int originY)
    {
        if (board == null || lockingShape == null || leafSprite == null)
            return;

        // 只处理本形状库锁定的树木；避免橡树效果作用到樱花等其它库
        PieceShapeLibrary source = lockingShape.sourceLibrary;
        if (source == null ||
            !source.TryGetEffect(out TreeSpecialEffect tree) ||
            tree != this)
            return;

        lockingShape.EnsureCells();
        string tag = LeafTag;
        int placed = 0;

        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!lockingShape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int by = board.ResolveDevourLockY(lockingShape, lx, ly, originX, originY);
                if (!board.IsInside(bx, by))
                    continue;

                for (int i = 0; i < Neighbor4.Length; i++)
                {
                    int nx = bx + Neighbor4[i].x;
                    int ny = by + Neighbor4[i].y;
                    if (!board.IsInside(nx, ny))
                        continue;

                    // 本形状吞噬后实际占用的格不填树叶
                    if (WillLockingShapeOccupyAfterDevour(board, lockingShape, originX, originY, nx, ny))
                        continue;

                    // 空格、火焰或水格可填树叶（树叶可覆盖火焰；水格变为含水树叶）
                    BoardCellKind kind = board.GetCellKind(nx, ny);
                    if (kind != BoardCellKind.Empty && kind != BoardCellKind.Fire && !board.IsWater(nx, ny))
                        continue;

                    board.PlaceNonSolidLeaf(nx, ny, leafSprite, tag, source != null ? source.LibraryName : null);
                    placed++;
                }
            }
        }

        if (placed > 0)
            PlayLeafPlaceSfx();
    }

    private static bool WillLockingShapeOccupyAfterDevour(
        TetrisBoard board,
        PieceShape lockingShape,
        int originX,
        int originY,
        int x,
        int y)
    {
        if (board == null || lockingShape == null)
            return false;

        lockingShape.EnsureCells();
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!lockingShape.GetCell(lx, ly))
                    continue;

                if (originX + lx == x &&
                    board.ResolveDevourLockY(lockingShape, lx, ly, originX, originY) == y)
                    return true;
            }
        }

        return false;
    }

    public void PlayLeafPlaceSfx()
    {
        if (leafPlaceSfxClips == null || leafPlaceSfxClips.Length == 0)
            return;

        AudioController audio = Object.FindObjectOfType<AudioController>();
        if (audio == null)
            return;

        audio.PlaySfxRandomOverlay(leafPlaceSfxClips, 1f, leafPlaceSfxVolume);
    }

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(leafTag))
            leafTag = PieceShape.EffectLeaf;
        leafPlaceSfxVolume = Mathf.Clamp01(leafPlaceSfxVolume);
    }
}
