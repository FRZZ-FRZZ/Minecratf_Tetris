using UnityEngine;

/// <summary>
/// 熔岩引火：毗邻可燃固体着火；熔岩池正上方不生成、不维持空格火。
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
        if (_board == null || _effect == null || !_effect.EnableLavaFire)
            return;

        float interval = _effect.LavaFireTickSeconds;
        if (interval <= 0.0001f)
            return;

        _accum += Time.deltaTime;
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
