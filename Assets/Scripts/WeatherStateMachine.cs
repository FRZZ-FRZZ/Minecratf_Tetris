using System;
using UnityEngine;

/// <summary>
/// 互斥天气状态机：同时仅一种状态（晴 / 雨 / 雷暴 / 雪）。
/// 循环：晴到期 → 随机非晴；非晴到期 → 未达连续上限时可再随机非晴或回晴，连续非晴满 2 次必须回晴。
/// </summary>
public sealed class WeatherStateMachine
{
    public const int MaxConsecutiveNonClear = 2;

    public enum State
    {
        Clear = 0,
        Rain = 1,
        Thunder = 2,
        Snow = 3,
    }

    public delegate float DurationProvider(State state);
    public delegate State ActiveWeatherPicker();

    private readonly DurationProvider _durationOf;
    private readonly ActiveWeatherPicker _pickActive;

    private int _consecutiveNonClear;

    public State Current { get; private set; } = State.Clear;
    public float TimeRemaining { get; private set; }
    public bool IsStarted { get; private set; }
    public int ConsecutiveNonClear => _consecutiveNonClear;

    /// <summary>状态变化时回调（含首次进入）。参数：prev, next。</summary>
    public event Action<State, State> StateChanged;

    public WeatherStateMachine(DurationProvider durationOf, ActiveWeatherPicker pickActive)
    {
        _durationOf = durationOf ?? throw new ArgumentNullException(nameof(durationOf));
        _pickActive = pickActive ?? throw new ArgumentNullException(nameof(pickActive));
    }

    public void EnsureStarted()
    {
        if (IsStarted)
            return;
        Enter(State.Clear, resetTimer: true);
    }

    /// <summary>
    /// 进入目标状态。返回是否发生了状态变化。
    /// </summary>
    public bool Enter(State next, bool resetTimer)
    {
        State previous = Current;
        bool wasStarted = IsStarted;
        bool changed = !wasStarted || previous != next;
        IsStarted = true;
        Current = next;

        if (changed)
            UpdateConsecutiveNonClear(previous, next, wasStarted);

        if (resetTimer || changed)
            TimeRemaining = Mathf.Max(0.01f, _durationOf(next));

        if (changed)
            StateChanged?.Invoke(previous, next);

        return changed;
    }

    /// <summary>切换：已是该天气则回晴，否则进入该天气。</summary>
    public void Toggle(State target)
    {
        if (target == State.Clear)
        {
            Enter(State.Clear, resetTimer: true);
            return;
        }

        Enter(Current == target ? State.Clear : target, resetTimer: true);
    }

    /// <summary>
    /// 循环推进。非晴最多连续 <see cref="MaxConsecutiveNonClear"/> 次，之后必须回晴。
    /// </summary>
    public void TickCycle(float deltaTime)
    {
        EnsureStarted();
        TimeRemaining -= Mathf.Max(0f, deltaTime);
        if (TimeRemaining > 0f)
            return;

        if (Current == State.Clear)
        {
            Enter(_pickActive(), resetTimer: true);
            return;
        }

        if (_consecutiveNonClear >= MaxConsecutiveNonClear)
        {
            Enter(State.Clear, resetTimer: true);
            return;
        }

        // 尚未达连续上限：一半回晴，一半再开一场非晴
        if (UnityEngine.Random.Range(0, 2) == 0)
            Enter(State.Clear, resetTimer: true);
        else
            Enter(_pickActive(), resetTimer: true);
    }

    public static State PickUniformActiveWeather()
    {
        int roll = UnityEngine.Random.Range(0, 3);
        if (roll == 0)
            return State.Rain;
        if (roll == 1)
            return State.Thunder;
        return State.Snow;
    }

    private void UpdateConsecutiveNonClear(State previous, State next, bool wasStarted)
    {
        if (next == State.Clear)
        {
            _consecutiveNonClear = 0;
            return;
        }

        if (!wasStarted || previous == State.Clear)
        {
            _consecutiveNonClear = 1;
            return;
        }

        _consecutiveNonClear = Mathf.Min(MaxConsecutiveNonClear + 1, _consecutiveNonClear + 1);
    }
}
