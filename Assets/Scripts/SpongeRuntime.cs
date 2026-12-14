using UnityEngine;

/// <summary>
/// 海绵运行时：水流变化不一定触发 BoardChanged，故每帧检查干海绵是否碰到水。
/// </summary>
[AddComponentMenu("Tetris/Sponge Runtime")]
public class SpongeRuntime : MonoBehaviour
{
    private TetrisBoard _board;
    private SpongeSpecialEffect _effect;

    public static SpongeRuntime GetOrCreate(TetrisBoard board)
    {
        if (board == null)
            return null;

        var runtime = board.GetComponent<SpongeRuntime>();
        if (runtime == null)
            runtime = board.gameObject.AddComponent<SpongeRuntime>();

        runtime._board = board;
        return runtime;
    }

    public void BindEffect(SpongeSpecialEffect effect)
    {
        if (effect != null)
            _effect = effect;
    }

    private void LateUpdate()
    {
        if (_effect == null || _board == null)
            return;
        if (!MoreSettingsStore.PieceSpecialEffects)
            return;

        _board.TryProcessSpongeAbsorption(_effect);
    }
}
