using System.Text;

using UnityEngine;



/// <summary>

/// 流体模拟自检：守恒、待模拟格、停流卡住、硫误吞噬流体等；异常时 Debug.LogWarning。

/// </summary>

[AddComponentMenu("Tetris/Fluid Simulation Validator")]

[DisallowMultipleComponent]

public sealed class FluidSimulationValidator : MonoBehaviour

{

    [Header("检测")]

    [ChineseLabel("启用")]

    [SerializeField] private bool validatorEnabled = true;



    [ChineseLabel("检测间隔(秒)")]

    [SerializeField, Min(0.25f)] private float checkIntervalSeconds = 1f;



    [ChineseLabel("未停稳超时(秒)")]

    [SerializeField, Min(0.5f)] private float unsettledStuckSeconds = 4f;



    [ChineseLabel("锁定灌入忽略窗口(秒)")]

    [SerializeField, Min(0.5f)] private float lockInjectIgnoreSeconds = 2.5f;



    private TetrisBoard _board;

    private FluidRuntime _fluid;

    private float _accum;

    private float _unsettledSince = -1f;

    private int _lastWaterTotal = -1;

    private int _lastLavaTotal = -1;

    private int _pendingLockWaterDelta;

    private int _pendingLockLavaDelta;

    private float _pendingLockIgnoreUntil = -1f;

    private bool _boardChangedSinceLastCheck;

    private bool _subscribed;



    public static FluidSimulationValidator EnsureOnBoard(TetrisBoard board)

    {

        if (board == null)

            return null;

#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
        return board.GetComponent<FluidSimulationValidator>();
#endif

        var existing = board.GetComponent<FluidSimulationValidator>();

        if (existing != null)

            return existing;



        return board.gameObject.AddComponent<FluidSimulationValidator>();

    }



    private void Awake()

    {

        _board = GetComponent<TetrisBoard>();

        if (_board == null)

            _board = FindObjectOfType<TetrisBoard>();

#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
        validatorEnabled = false;
        enabled = false;
#endif

    }



    private void OnEnable()

    {

        TrySubscribe();

    }



    private void OnDisable()

    {

        TryUnsubscribe();

    }



    private void LateUpdate()

    {

        if (!validatorEnabled || !Application.isPlaying)

            return;



        EnsureRefs();

        TrySubscribe();

        if (_board == null)

            return;



        _accum += Time.unscaledDeltaTime;

        if (_accum < checkIntervalSeconds)

            return;



        _accum = 0f;

        RunChecks();

    }



    [ContextMenu("立即运行流体检测")]

    public void RunChecksNow()

    {

        EnsureRefs();

        TrySubscribe();

        RunChecks();

    }



    private void RunChecks()

    {

        if (!TryReadTotals(out int waterTotal, out int lavaTotal))

            return;



        CheckConservationJump(waterTotal, lavaTotal);

        CheckSubMinimumOrphans();

        CheckSulfurDevouredFluid();

        CheckUnsettledStuck();



        _lastWaterTotal = waterTotal;

        _lastLavaTotal = lavaTotal;

        _boardChangedSinceLastCheck = false;

    }



    private void CheckConservationJump(int waterTotal, int lavaTotal)

    {

        if (_lastWaterTotal < 0)

            return;



        int dW = waterTotal - _lastWaterTotal;

        int dL = lavaTotal - _lastLavaTotal;

        if (dW == 0 && dL == 0)

            return;



        if (ShouldIgnoreConservationJump(dW, dL))

            return;



        bool simulating = _fluid != null && _fluid.IsAnyFluidFlowing();

        if (simulating && IsLikelyTransferOnly(dW, dL))

            return;



        var sb = new StringBuilder(160);

        sb.Append("[FluidValidator] 液量跳变（非格间转移）");

        if (dW != 0)

            sb.Append(" 水Δ=").Append(dW);

        if (dL != 0)

            sb.Append(" 熔岩Δ=").Append(dL);

        sb.Append(" | 模拟中=").Append(simulating);

        Debug.LogWarning(sb.ToString(), this);

    }



    private bool ShouldIgnoreConservationJump(int dW, int dL)

    {

        float now = Time.unscaledTime;



        if (now <= _pendingLockIgnoreUntil)
        {
            if (dW > 0 && dW == _pendingLockWaterDelta && (dL == 0 || dL == _pendingLockLavaDelta))
            {
                _pendingLockWaterDelta = 0;
                if (dL > 0)
                    _pendingLockLavaDelta = 0;
                if (_pendingLockWaterDelta == 0 && _pendingLockLavaDelta == 0)
                    _pendingLockIgnoreUntil = -1f;
                return true;
            }

            if (dL > 0 && dL == _pendingLockLavaDelta && dW == 0)
            {
                _pendingLockLavaDelta = 0;
                if (_pendingLockWaterDelta == 0)
                    _pendingLockIgnoreUntil = -1f;
                return true;
            }
        }

        // 消行 / 反应 / 压缩等：BoardChanged 后盘面总量任意方向变化均可能
        if (_boardChangedSinceLastCheck)
            return true;

        // 锁定灌入 + 同窗口内熔岩因反应/消行减少
        if (now <= _pendingLockIgnoreUntil &&
            dW > 0 &&
            dW == _pendingLockWaterDelta &&
            dL < 0)
        {
            _pendingLockWaterDelta = 0;
            _pendingLockLavaDelta = 0;
            _pendingLockIgnoreUntil = -1f;
            return true;
        }

        return false;
    }

    private static bool IsLikelyTransferOnly(int dW, int dL)
    {
        if (dW == 0 && dL == 0)
            return true;

        // 格间转移总量不变
        if (dW != 0 && dL != 0 && dW + dL == 0)
            return true;

        // 水、熔岩同 tick 均变：模拟中只能是反应/成石，不可能是格间转移
        if (dW != 0 && dL != 0)
            return true;

        return false;
    }



    private void CheckSubMinimumOrphans()

    {

        int w = _board.Width;

        int h = _board.Height;

        int orphans = 0;



        for (int y = 0; y < h; y++)

        {

            for (int x = 0; x < w; x++)

            {

                byte wa = _board.GetFluidAmount(FluidKind.Water, x, y);

                if (wa > 0 && wa < FluidConstants.MinAmount)

                    orphans++;



                byte la = _board.GetFluidAmount(FluidKind.Lava, x, y);

                if (la > 0 && la < FluidConstants.MinAmount)

                    orphans++;

            }

        }



        if (orphans > 0)

            Debug.LogWarning($"[FluidValidator] 发现 {orphans} 格亚最小液量残留（应被合并或清除）", this);

    }



    private void CheckSulfurDevouredFluid()

    {

        int w = _board.Width;

        int h = _board.Height;



        for (int y = 0; y < h; y++)

        {

            for (int x = 0; x < w; x++)

            {

                if (!_board.IsSulfurAlreadyDevouredCell(x, y))

                    continue;



                byte wAmt = _board.GetFluidAmount(FluidKind.Water, x, y);

                byte lAmt = _board.GetFluidAmount(FluidKind.Lava, x, y);

                if (wAmt >= FluidConstants.MinAmount || lAmt >= FluidConstants.MinAmount)

                {

                    Debug.LogWarning(

                        $"[FluidValidator] 硫吞噬态格 ({x},{y}) 仍含池流体 水={wAmt} 熔岩={lAmt}",

                        this);

                }

            }

        }

    }



    private void CheckUnsettledStuck()

    {

        if (_fluid == null)

            return;



        bool unsettled = _fluid.HasAnyUnsettledFluid();

        bool simulating = _fluid.IsAnyFluidFlowing();



        if (!unsettled)

        {

            _unsettledSince = -1f;

            return;

        }



        if (simulating)

        {

            _unsettledSince = -1f;

            return;

        }



        float now = Time.unscaledTime;

        if (_unsettledSince < 0f)

        {

            _unsettledSince = now;

            return;

        }



        if (now - _unsettledSince < unsettledStuckSeconds)

            return;



        Debug.LogWarning(

            $"[FluidValidator] 流体待模拟但已停流 ≥{unsettledStuckSeconds:F1}s（可能未入队或 NeedsFlow 误判）",

            this);

        _unsettledSince = now;

    }



    private bool TryReadTotals(out int waterTotal, out int lavaTotal)

    {

        waterTotal = lavaTotal = 0;

        if (_board == null || _board.Width <= 0 || _board.Height <= 0)

            return false;



        int w = _board.Width;

        int h = _board.Height;

        for (int y = 0; y < h; y++)

        {

            for (int x = 0; x < w; x++)

            {

                byte wa = _board.GetFluidAmount(FluidKind.Water, x, y);

                if (wa >= FluidConstants.MinAmount)

                    waterTotal += wa;



                byte la = _board.GetFluidAmount(FluidKind.Lava, x, y);

                if (la >= FluidConstants.MinAmount)

                    lavaTotal += la;

            }

        }



        return true;

    }



    private void OnFluidPieceLocked(FluidPieceLockRecord record)

    {

        if (record.Kind == FluidKind.Water)

            _pendingLockWaterDelta = record.AmountAdded;

        else if (record.Kind == FluidKind.Lava)

            _pendingLockLavaDelta = record.AmountAdded;



        _pendingLockIgnoreUntil = Time.unscaledTime + lockInjectIgnoreSeconds;

    }



    private void OnBoardChanged(TetrisBoard _)

    {

        _boardChangedSinceLastCheck = true;

    }



    private void TrySubscribe()

    {

        if (_subscribed || _board == null)

            return;



        _board.FluidPieceLocked += OnFluidPieceLocked;

        _board.BoardChanged += OnBoardChanged;

        _subscribed = true;

    }



    private void TryUnsubscribe()

    {

        if (!_subscribed || _board == null)

            return;



        _board.FluidPieceLocked -= OnFluidPieceLocked;

        _board.BoardChanged -= OnBoardChanged;

        _subscribed = false;

    }



    private void EnsureRefs()

    {

        if (_board == null)

            _board = GetComponent<TetrisBoard>() ?? FindObjectOfType<TetrisBoard>();

        if (_board != null)

            _fluid = FluidRuntime.Find(_board);

    }

}

