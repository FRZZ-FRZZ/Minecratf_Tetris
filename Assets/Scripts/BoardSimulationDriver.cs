using UnityEngine;

/// <summary>
/// 棋盘后处理：在 GameplayClock 的 BoardSim / PostBoard 阶段驱动流体、火、TNT、沙子等。
/// </summary>
[AddComponentMenu("Tetris/Board Simulation Driver")]
public class BoardSimulationDriver : MonoBehaviour
{
    [ChineseLabel("逻辑时钟")]
    [SerializeField] private GameplayClock gameplayClock;

    [ChineseLabel("游戏棋盘")]
    [SerializeField] private TetrisBoard board;

    private TntRuntime _tntRuntime;

    private void Awake()
    {
        ResolveReferences();
    }

    private void OnEnable()
    {
        ResolveReferences();
        if (gameplayClock == null)
            return;

        gameplayClock.RegisterPhase(GameplayClock.Phase.BoardSim, OnBoardSimTick);
        gameplayClock.RegisterPhase(GameplayClock.Phase.PostBoard, OnPostBoardTick);
    }

    private void OnDisable()
    {
        if (gameplayClock == null)
            return;

        gameplayClock.UnregisterPhase(GameplayClock.Phase.BoardSim, OnBoardSimTick);
        gameplayClock.UnregisterPhase(GameplayClock.Phase.PostBoard, OnPostBoardTick);
    }

    private void ResolveReferences()
    {
        if (gameplayClock == null)
            gameplayClock = GetComponent<GameplayClock>();
        if (gameplayClock == null)
            gameplayClock = FindObjectOfType<GameplayClock>();

        if (board == null)
            board = GetComponent<TetrisBoard>();
        if (board == null)
            board = FindObjectOfType<TetrisBoard>();
    }

    private void OnBoardSimTick(long tick, float dt)
    {
        if (board == null)
            return;

        board.SimulationTick(dt);

        if (!MoreSettingsStore.PieceSpecialEffects)
            return;

        FluidRuntime fluid = FluidRuntime.Find(board);
        fluid?.SimulationTick(dt);

        FireRuntime fire = board.GetComponent<FireRuntime>();
        fire?.SimulationTick(dt);

        if (_tntRuntime == null)
            _tntRuntime = TntRuntime.GetOrCreate(board);
        _tntRuntime?.SimulationTick(dt);

        LavaFireRuntime lavaFire = board.GetComponent<LavaFireRuntime>();
        lavaFire?.SimulationTick(dt);
    }

    private void OnPostBoardTick(long tick, float dt)
    {
        if (board == null || !MoreSettingsStore.PieceSpecialEffects)
            return;

        FluidRuntime fluid = FluidRuntime.Find(board);
        fluid?.PostBoardTick();

        SandRuntime sand = SandRuntime.Find(board);
        sand?.PostBoardTick();

        ScaffoldingRuntime scaffolding = ScaffoldingRuntime.Find(board);
        scaffolding?.PostBoardTick();
    }
}
