using UnityEngine;

/// <summary>
/// TNT 运行时门面：编排判定系统与动画系统，保持对外 API 不变。
/// </summary>
[AddComponentMenu("Tetris/Tnt Runtime")]
public class TntRuntime : MonoBehaviour
{
    private TetrisBoard _board;
    private TntSpecialEffect _effect;
    private TntJudgementSystem _judgement;
    private TntAnimationSystem _animation;

    public static TntRuntime GetOrCreate(TetrisBoard board)
    {
        if (board == null)
            return null;

        var runtime = board.GetComponent<TntRuntime>();
        if (runtime == null)
            runtime = board.gameObject.AddComponent<TntRuntime>();
        runtime._board = board;
        runtime.EnsureSystems();
        return runtime;
    }

    public void BindEffect(TntSpecialEffect effect)
    {
        if (effect == null)
            return;

        _effect = effect;
        EnsureSystems();
        _judgement.Bind(_board, _effect);
        _animation.BindEffect(_effect);
    }

    private void Awake()
    {
        if (_board == null)
            _board = GetComponent<TetrisBoard>();
        EnsureSystems();
    }

    private void Update()
    {
        if (_board == null || _effect == null || _board.Border == null)
            return;

        EnsureSystems();
        _judgement.Bind(_board, _effect);
        _animation.BindEffect(_effect);

        // 下落：每显示帧做支撑/重叠判定；闪白/引信/爆炸仍走 SimulationTick
        float dt = Time.deltaTime;
        _judgement.TickDisplayMotion(dt, _animation);
        _animation.TickDisplayFrame(_judgement.PrimedStates, _board);

        if (GameplayClock.Instance != null && GameplayClock.Instance.IsDriving)
            return;

        _judgement.SimulationTick(dt, _animation, out _);
    }

    public void SimulationTick(float dt)
    {
        if (_board == null || _effect == null || _board.Border == null)
            return;

        EnsureSystems();
        _judgement.Bind(_board, _effect);
        _animation.BindEffect(_effect);
        _judgement.SimulationTick(dt, _animation, out _);
    }

    private void OnDisable()
    {
        _animation?.StopPrimedSfx();
        _animation?.StopExplodeZoom(restore: true);
    }

    private void OnDestroy()
    {
        _animation?.StopPrimedSfx();
        _animation?.StopExplodeZoom(restore: true);
    }

    public void SyncIdleFromBoard()
    {
        EnsureSystems();
        _judgement.Bind(_board, _effect);
        _judgement.SyncIdleFromBoard(_animation);
    }

    /// <summary>测试用：激活棋盘上全部闲置 TNT。</summary>
    public void ActivateAllIdleTnt(float fuseSeconds)
    {
        EnsureSystems();
        _judgement.Bind(_board, _effect);
        _animation.BindEffect(_effect);
        _judgement.ActivateAllIdleTnt(fuseSeconds, _animation);
    }

    public void ActivateFromBoard(int x, int y, float fuseSeconds, bool notify = true)
    {
        EnsureSystems();
        _judgement.Bind(_board, _effect);
        _animation.BindEffect(_effect);
        _judgement.ActivateFromBoard(x, y, fuseSeconds, _animation, notify);
    }

    private void EnsureSystems()
    {
        if (_judgement == null)
            _judgement = new TntJudgementSystem();
        if (_animation == null)
            _animation = new TntAnimationSystem(this);

        if (_board != null && _effect != null)
        {
            _judgement.Bind(_board, _effect);
            _animation.BindEffect(_effect);
        }
    }
}
