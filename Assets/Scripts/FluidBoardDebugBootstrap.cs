using UnityEngine;

/// <summary>
/// 进入 Play 后自动在棋盘上挂载 <see cref="FluidBoardDebug"/>，无需手动 Add Component。
/// 挂到 GameController 或 TetrisBoard 所在对象，勾选「进入游戏自动添加」即可。
/// </summary>
[AddComponentMenu("Tetris/Fluid Board Debug Bootstrap")]
[DisallowMultipleComponent]
public sealed class FluidBoardDebugBootstrap : MonoBehaviour
{
    [Header("进入游戏")]
    [ChineseLabel("进入游戏自动添加")]
    [Tooltip("Play 开始时在 TetrisBoard 上添加 FluidBoardDebug（已存在则跳过）。")]
    [SerializeField] private bool addOnPlay = true;

    [ChineseLabel("开局输出一次快照")]
    [SerializeField] private bool logOnceOnStart;

    [ChineseLabel("目标棋盘")]
    [Tooltip("留空则自动查找场景中的 TetrisBoard。")]
    [SerializeField] private TetrisBoard board;

    private void Awake()
    {
        if (board == null)
            board = GetComponent<TetrisBoard>();
    }

    private void Start()
    {
        if (!addOnPlay)
            return;

#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
        return;
#endif

        if (board == null)
            board = FindObjectOfType<TetrisBoard>();

        FluidBoardDebug debug = FluidBoardDebug.EnsureOnBoard(board);
        if (debug != null && logOnceOnStart)
            debug.LogFluidState();
    }

    [ContextMenu("立即添加 FluidBoardDebug")]
    private void AddNow()
    {
        if (board == null)
            board = GetComponent<TetrisBoard>() ?? FindObjectOfType<TetrisBoard>();

        FluidBoardDebug.EnsureOnBoard(board);
    }
}
