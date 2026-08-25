/// <summary>
/// 棋盘格类型：空 / 固体 / 玻璃（不挡碰撞） / 火焰（不挡碰撞、不参与消行）。
/// </summary>
public enum BoardCellKind : byte
{
    Empty = 0,
    Solid = 1,
    Glass = 2,
    Fire = 3
}
