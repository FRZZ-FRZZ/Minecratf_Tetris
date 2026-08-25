using UnityEngine;

/// <summary>
/// 熔岩与水的接触反应：同格共存→石头；满熔岩+水→黑曜石；满水+下方熔岩→石头；非满熔岩+水→圆石。
/// 由 FluidRuntime 在每个模拟 tick、且棋盘有池流体时扫描一次。
/// </summary>
[AddComponentMenu("Tetris/Lava Water Reaction Runtime")]
public class LavaWaterReactionRuntime : MonoBehaviour
{
    private TetrisBoard _board;
    private LavaSpecialEffect _effect;

    public static LavaWaterReactionRuntime GetOrCreate(TetrisBoard board)
    {
        if (board == null)
            return null;

        var runtime = board.GetComponent<LavaWaterReactionRuntime>();
        if (runtime == null)
            runtime = board.gameObject.AddComponent<LavaWaterReactionRuntime>();
        runtime._board = board;
        return runtime;
    }

    public void BindEffect(LavaSpecialEffect effect)
    {
        if (effect != null)
            _effect = effect;
    }

    /// <summary>流体模拟 tick 回调：有池流体时每 tick 扫描一次（由 FluidRuntime 调用）。</summary>
    public void TickReactionScanIfNeeded()
    {
        if (_board == null)
            return;

        LavaSpecialEffect effect = ResolveEffect();
        if (effect == null || !effect.EnableFluidReactionTickScan)
            return;

        if (!_board.HasPoolFluidOnBoard())
            return;

        ApplyReactionChanges(_board.ProcessLavaWaterReactions(effect));
    }

    /// <summary>兼容旧调用：与 tick 扫描合并，不再单独排队。</summary>
    public void QueueScan() { }

    private void Awake()
    {
        if (_board == null)
            _board = GetComponent<TetrisBoard>();
    }

    private LavaSpecialEffect ResolveEffect() =>
        _effect != null ? _effect : _board.GetLavaEffect();

    private void ApplyReactionChanges(bool changed)
    {
        if (!changed || _board == null)
            return;

        TryClearFullLinesAfterReaction();
        _board.FinishBatchBoardEdit();

        FluidRuntime fluid = FluidRuntime.Find(_board);
        if (fluid == null)
            return;

        fluid.EnqueueUnsettledFluid(FluidKind.Water);
        fluid.EnqueueUnsettledFluid(FluidKind.Lava);
    }

    /// <summary>反应生成固体后尝试消行（固体行不受流体流动影响；流体格仍由 CountsForLineClear 判定）。</summary>
    private void TryClearFullLinesAfterReaction()
    {
        GameController game = Object.FindObjectOfType<GameController>();
        if (game != null)
        {
            game.ClearFullLinesWithRewards();
            return;
        }

        if (_board.ClearFullLines(out bool clearedUniqueRow) > 0 && clearedUniqueRow)
            AchievementSystem.Instance?.NotifyUniqueLineCleared();
    }
}
