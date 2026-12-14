using UnityEngine;

/// <summary>
/// 命令方块：场上存在时，按左→右、下→上找空位显示闪烁白块；
/// 下一次锁定后若该格仍空，则写入随机非流体方块（带其形状库特殊效果）；
/// 场上有几个命令方块就预告/生成几格；任一块四邻有红石充能时全体双倍；
/// 每次有方块锁定后，场上所有命令方块随机切换贴图。
/// 不可被铁砧砸穿、不可被爆炸摧毁、不可被硫吞噬。
/// 创建：Tools → Tetris → 特殊效果 → 命令方块
/// </summary>
public class CommandBlockSpecialEffect : PieceEffect
{
    [Header("标签")]
    [ChineseLabel("命令方块标签")]
    [SerializeField] private string commandBlockTag = PieceShape.EffectCommandBlock;

    [Header("贴图切换")]
    [ChineseLabel("随机切换贴图列表")]
    [SerializeField] private Sprite[] cycleSprites;

    [Header("闪白预告")]
    [ChineseLabel("闪烁频率(次/秒)")]
    [SerializeField, Min(0.1f)] private float flashFrequency = 2f;

    public override string EffectId =>
        string.IsNullOrWhiteSpace(commandBlockTag)
            ? PieceShape.EffectCommandBlock
            : commandBlockTag.Trim();

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public string CommandBlockTag => EffectId;

    public float FlashFrequency => flashFrequency;

    public static bool IsCommandBlockShape(PieceShape shape)
    {
        if (shape == null)
            return false;

        if (string.Equals(shape.effectId, PieceShape.EffectCommandBlock, System.StringComparison.OrdinalIgnoreCase))
            return true;

        if (shape.sourceLibrary != null &&
            shape.sourceLibrary.TryGetEffect<CommandBlockSpecialEffect>(out _))
            return true;

        return false;
    }

    public static bool IsCommandBlockCell(TetrisBoard board, int x, int y)
    {
        if (board == null || !board.IsInside(x, y))
            return false;

        return board.HasEffectTag(x, y, PieceShape.EffectCommandBlock);
    }

    /// <summary>从切换列表中随机取一张贴图；列表为空时返回 null。</summary>
    public Sprite PickRandomCycleSprite()
    {
        if (cycleSprites == null || cycleSprites.Length == 0)
            return null;

        int valid = 0;
        for (int i = 0; i < cycleSprites.Length; i++)
        {
            if (cycleSprites[i] != null)
                valid++;
        }

        if (valid == 0)
            return null;

        int pick = Random.Range(0, valid);
        for (int i = 0; i < cycleSprites.Length; i++)
        {
            if (cycleSprites[i] == null)
                continue;
            if (pick == 0)
                return cycleSprites[i];
            pick--;
        }

        return null;
    }

    public override void OnAfterBoardChanged(TetrisBoard board)
    {
        if (board == null)
            return;

        CommandBlockRuntime runtime = CommandBlockRuntime.GetOrCreate(board);
        runtime.BindEffect(this);
        runtime.RefreshPreview();
    }

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(commandBlockTag))
            commandBlockTag = PieceShape.EffectCommandBlock;
        if (flashFrequency < 0.1f)
            flashFrequency = 0.1f;
    }
}
