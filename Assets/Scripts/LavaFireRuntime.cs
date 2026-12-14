using UnityEngine;

/// <summary>
/// 熔岩引火：毗邻可燃固体着火；清除熔岩池同格/正上方空格火（清火不依赖引火开关）。
/// </summary>
[AddComponentMenu("Tetris/Lava Fire Runtime")]
public class LavaFireRuntime : MonoBehaviour
{
    private TetrisBoard _board;
    private LavaSpecialEffect _effect;
    private float _accum;

    public static LavaFireRuntime GetOrCreate(TetrisBoard board)
    {
        if (board == null)
            return null;

        var runtime = board.GetComponent<LavaFireRuntime>();
        if (runtime == null)
            runtime = board.gameObject.AddComponent<LavaFireRuntime>();
        runtime._board = board;
        return runtime;
    }

    public void BindEffect(LavaSpecialEffect effect)
    {
        if (effect == null)
            return;

        _effect = effect;
        if (_board != null && effect.FireProfile != null)
            _board.EnsureFireRuntime(effect.FireProfile);
    }

    private void Awake()
    {
        if (_board == null)
            _board = GetComponent<TetrisBoard>();
    }

    private void Update()
    {
        if (GameplayClock.Instance != null && GameplayClock.Instance.IsDriving)
            return;

        if (_board == null || _effect == null)
            return;

        SimulationTick(Time.deltaTime);
    }

    public void SimulationTick(float dt)
    {
        if (_board == null || _effect == null)
            return;

        // 清火始终跑；引燃毗邻仅在开启引火时
        float interval = _effect.EnableLavaFire
            ? _effect.LavaFireTickSeconds
            : 0.5f;
        if (interval <= 0.0001f)
            return;

        _accum += dt;
        int guard = 0;
        while (_accum >= interval && guard++ < 4)
        {
            _accum -= interval;
            if (!_board.TickLavaFireSpawn(_effect))
                continue;

            _board.FinishBatchBoardEdit();
        }
    }
}
