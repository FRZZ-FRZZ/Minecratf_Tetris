using UnityEngine;

/// <summary>
/// 火焰运行时：烧毁倒计时、七格点燃传播（自身/左/右/下/左上/上/右上）；
/// 着火可燃块才可能在上方刷空格火（自然上方生火仅地狱岩负责）。
/// </summary>
public class FireRuntime : MonoBehaviour
{
    private TetrisBoard _board;
    private FireProfile _profile;
    private float _spreadAccum;
    private float _spawnAboveAccum;

    public FireProfile Profile => _profile;

    public void Bind(TetrisBoard board, FireProfile profile)
    {
        _board = board;
        if (profile == null)
            return;

        _profile = profile;
        board.BindFireProfile(profile);
    }

    private void Update()
    {
        if (GameplayClock.Instance != null && GameplayClock.Instance.IsDriving)
            return;

        if (_board == null || _profile == null)
            return;

        SimulationTick(Time.deltaTime);
    }

    public void SimulationTick(float dt)
    {
        if (_board == null || _profile == null)
            return;

        bool changed = false;
        int ignitedThisFrame = 0;

        if (_board.TickRainExposedColumnTops())
            changed = true;

        if (_board.TickFireLifeCountdowns(dt, _profile))
            changed = true;

        _spreadAccum += dt;
        float spreadInterval = Mathf.Max(0.05f, _profile.SpreadIntervalSeconds);
        int spreadGuard = 0;
        while (_spreadAccum >= spreadInterval && spreadGuard++ < 4)
        {
            _spreadAccum -= spreadInterval;
            int ignited = _board.TickFireSpread(_profile);
            if (ignited > 0)
            {
                ignitedThisFrame += ignited;
                changed = true;
            }
        }

        _spawnAboveAccum += dt;
        float spawnInterval = Mathf.Max(0.05f, _profile.SpawnAboveIntervalSeconds);
        int spawnGuard = 0;
        while (_spawnAboveAccum >= spawnInterval && spawnGuard++ < 4)
        {
            _spawnAboveAccum -= spawnInterval;
            if (_board.TickCombustibleSpawnFireAbove(_profile))
                changed = true;
        }

        if (ignitedThisFrame > 0)
            AchievementSystem.Instance?.NotifyBlocksIgnited(ignitedThisFrame);

        if (changed)
            _board.FinishBatchBoardEdit();
    }
}
