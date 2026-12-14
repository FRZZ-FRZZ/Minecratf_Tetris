using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 冰块融化运行时：监视热源、计时、取消、融化成水。
/// </summary>
[AddComponentMenu("Tetris/Ice Melt Runtime")]
public class IceMeltRuntime : MonoBehaviour
{
    private struct MeltTimer
    {
        public int X;
        public int Y;
        public float Remain;
    }

    private TetrisBoard _board;
    private IceSpecialEffect _effect;
    private readonly List<MeltTimer> _melting = new List<MeltTimer>(32);
    private readonly HashSet<long> _meltingKeys = new HashSet<long>();

    public static IceMeltRuntime GetOrCreate(TetrisBoard board)
    {
        if (board == null)
            return null;

        var runtime = board.GetComponent<IceMeltRuntime>();
        if (runtime == null)
            runtime = board.gameObject.AddComponent<IceMeltRuntime>();
        runtime._board = board;
        return runtime;
    }

    public static IceMeltRuntime Find(TetrisBoard board)
    {
        if (board == null)
            return null;
        return board.GetComponent<IceMeltRuntime>();
    }

    public void BindEffect(IceSpecialEffect effect)
    {
        if (effect != null)
            _effect = effect;
    }

    private void Awake()
    {
        if (_board == null)
            _board = GetComponent<TetrisBoard>();
    }

    private void OnEnable()
    {
        if (_board == null)
            _board = GetComponent<TetrisBoard>();
        if (_board != null)
            _board.BoardChanged += OnBoardChanged;
    }

    private void OnDisable()
    {
        if (_board != null)
            _board.BoardChanged -= OnBoardChanged;
    }

    private void Update()
    {
        if (!IsEffectActive())
        {
            ClearAllTimers();
            return;
        }

        if (_board == null || _effect == null || _melting.Count == 0)
            return;

        float dt = Time.deltaTime;
        bool meltedAny = false;
        for (int i = _melting.Count - 1; i >= 0; i--)
        {
            MeltTimer timer = _melting[i];
            if (!IsStillIce(timer.X, timer.Y))
            {
                RemoveTimerAt(i);
                continue;
            }

            if (!HasHeatNear(timer.X, timer.Y))
            {
                RemoveTimerAt(i);
                continue;
            }

            timer.Remain -= dt;
            if (timer.Remain > 0f)
            {
                _melting[i] = timer;
                continue;
            }

            RemoveTimerAt(i);
            if (_board.TryMeltIceCellToWater(timer.X, timer.Y, _effect.IceTag))
                meltedAny = true;
        }

        if (meltedAny)
            _board.FinishBatchBoardEdit();
    }

    /// <summary>棋盘变化后：校验已有计时，并为新受热冰块开计时。</summary>
    public void RefreshHeatWatch()
    {
        if (!IsEffectActive() || _board == null || _effect == null || _board.Border == null)
        {
            ClearAllTimers();
            return;
        }

        PruneInvalidTimers();

        string tag = _effect.IceTag;
        int w = _board.Border.Width;
        int h = _board.Border.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!_board.HasEffectTag(x, y, tag))
                    continue;
                if (_meltingKeys.Contains(PackKey(x, y)))
                    continue;
                if (!HasHeatNear(x, y))
                    continue;

                StartMelt(x, y);
            }
        }
    }

    private void OnBoardChanged(TetrisBoard _) => RefreshHeatWatch();

    private bool IsEffectActive() =>
        MoreSettingsStore.FluidSystem && MoreSettingsStore.PieceSpecialEffects;

    private bool IsStillIce(int x, int y) =>
        _board != null &&
        _effect != null &&
        _board.IsInside(x, y) &&
        _board.HasEffectTag(x, y, _effect.IceTag);

    private bool HasHeatNear(int x, int y)
    {
        if (_board == null || _effect == null)
            return false;

        int half = _effect.HeatCheckHalfExtent;
        for (int dy = -half; dy <= half; dy++)
        {
            for (int dx = -half; dx <= half; dx++)
            {
                int nx = x + dx;
                int ny = y + dy;
                if (!_board.IsInside(nx, ny))
                    continue;
                if (_board.IsFire(nx, ny))
                    return true;
                if (_board.GetFluidAmount(FluidKind.Lava, nx, ny) >= FluidConstants.MinAmount)
                    return true;
            }
        }

        return false;
    }

    private void StartMelt(int x, int y)
    {
        long key = PackKey(x, y);
        if (!_meltingKeys.Add(key))
            return;

        _melting.Add(new MeltTimer
        {
            X = x,
            Y = y,
            Remain = _effect.RollMeltDuration(),
        });
    }

    private void PruneInvalidTimers()
    {
        for (int i = _melting.Count - 1; i >= 0; i--)
        {
            MeltTimer timer = _melting[i];
            if (!IsStillIce(timer.X, timer.Y) || !HasHeatNear(timer.X, timer.Y))
                RemoveTimerAt(i);
        }
    }

    private void RemoveTimerAt(int index)
    {
        if (index < 0 || index >= _melting.Count)
            return;

        MeltTimer timer = _melting[index];
        _meltingKeys.Remove(PackKey(timer.X, timer.Y));
        _melting.RemoveAt(index);
    }

    private void ClearAllTimers()
    {
        _melting.Clear();
        _meltingKeys.Clear();
    }

    private static long PackKey(int x, int y) => ((long)x << 32) ^ (uint)y;
}
