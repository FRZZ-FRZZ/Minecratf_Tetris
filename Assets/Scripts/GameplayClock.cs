using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 全系统统一逻辑 tick：固定步长累加器 + 分阶段调度（Input → ActivePiece → BoardSim → PostBoard）。
/// 显示帧 Update 只负责采样输入与视觉插值；格子判定在 SimTick 内完成。
/// <para>
/// 后台/失焦时 Unity 可能丢帧并产生巨大 deltaTime；若不夹紧累加器，恢复前台会疯狂追帧导致不稳定。
/// </para>
/// </summary>
[DefaultExecutionOrder(100)]
[AddComponentMenu("Tetris/Gameplay Clock")]
public class GameplayClock : MonoBehaviour
{
    public enum Phase
    {
        Input = 0,
        ActivePiece = 1,
        BoardSim = 2,
        PostBoard = 3
    }

    private static GameplayClock _instance;

    [Header("模拟")]
    [ChineseLabel("模拟频率(Hz)")]
    [SerializeField, Min(1f)] private float simHz = 60f;

    [ChineseLabel("每显示帧最多模拟步数")]
    [SerializeField, Min(1)] private int maxTicksPerFrame = 4;

    [ChineseLabel("单帧最大增量(秒)")]
    [Tooltip("限制写入累加器的 delta，避免切回前台时一次灌入数秒")]
    [SerializeField, Min(0.01f)] private float maxDeltaSeconds = 0.1f;

    [ChineseLabel("暂停模拟")]
    [SerializeField] private bool pauseSimulation;

    private bool _pauseWhenUnfocused = true;

    private readonly GameplayInputBuffer _input = new GameplayInputBuffer();
    private readonly List<Action<long, float>>[] _handlers =
    {
        new List<Action<long, float>>(),
        new List<Action<long, float>>(),
        new List<Action<long, float>>(),
        new List<Action<long, float>>()
    };

    private float _accum;
    private bool _applicationFocused = true;
    private bool _applicationPaused;

    public static GameplayClock Instance => _instance;

    /// <summary>由本 Clock 驱动各 Runtime 的 Update/LateUpdate 逻辑。</summary>
    public bool IsDriving => isActiveAndEnabled && !pauseSimulation && !IsFocusPaused;

    /// <summary>因失焦/后台而暂停。</summary>
    public bool IsFocusPaused =>
        _pauseWhenUnfocused && (!_applicationFocused || _applicationPaused);

    public bool PauseWhenUnfocused
    {
        get => _pauseWhenUnfocused;
        set => SetPauseWhenUnfocused(value);
    }

    public void SetPauseWhenUnfocused(bool pause)
    {
        _pauseWhenUnfocused = pause;
        if (IsFocusPaused)
            DiscardAccumulatedTime();
    }

    public long CurrentTick { get; private set; }

    public float SimHz => simHz;

    public float FixedDelta => simHz > 0.0001f ? 1f / simHz : 1f / 60f;

    public GameplayInputBuffer Input => _input;

    public int SecondsToTicks(float seconds)
    {
        if (seconds <= 0f)
            return 0;

        return Mathf.Max(1, Mathf.RoundToInt(seconds * simHz));
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Debug.LogWarning("[GameplayClock] 场景中存在多个实例，后者将被忽略。", this);
            return;
        }

        _instance = this;
#if !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
        // 手机上 60Hz 追帧（每显示帧最多 4 个模拟步）会在低帧时越追越卡。
        simHz = Mathf.Min(simHz, 30f);
        maxTicksPerFrame = 1;
        maxDeltaSeconds = Mathf.Min(maxDeltaSeconds, 0.05f);
#endif
        // 与累加器夹紧一致，降低引擎侧超大 delta
        Time.maximumDeltaTime = Mathf.Max(Time.maximumDeltaTime, maxDeltaSeconds);
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        _applicationFocused = hasFocus;
        // 仅在「失焦暂停」开启时清累加器；后台继续跑时不应打断
        if (!hasFocus && _pauseWhenUnfocused)
            DiscardAccumulatedTime();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        _applicationPaused = pauseStatus;
        if (pauseStatus && _pauseWhenUnfocused)
            DiscardAccumulatedTime();
    }

    private void OnValidate()
    {
        simHz = Mathf.Max(1f, simHz);
        maxTicksPerFrame = Mathf.Max(1, maxTicksPerFrame);
        maxDeltaSeconds = Mathf.Max(0.01f, maxDeltaSeconds);
    }

    private void Update()
    {
        if (!IsDriving)
            return;

        float step = FixedDelta;
        float dt = Mathf.Min(Mathf.Max(0f, Time.deltaTime), maxDeltaSeconds);
        // 累加器上限：最多积压「本帧能跑完」的量，防止后台慢帧把债越积越多
        float accumCap = step * maxTicksPerFrame;
        _accum = Mathf.Min(_accum + dt, accumCap);

        int ran = 0;
        while (_accum >= step && ran < maxTicksPerFrame)
        {
            _accum -= step;
            CurrentTick++;
            RunSingleTick(step);
            ran++;
        }
    }

    private void DiscardAccumulatedTime()
    {
        _accum = 0f;
        _input.ClearOneShots();
    }

    private void RunSingleTick(float dt)
    {
        InvokePhase(Phase.Input, dt);
        _input.ClearOneShots();
        InvokePhase(Phase.ActivePiece, dt);
        InvokePhase(Phase.BoardSim, dt);
        InvokePhase(Phase.PostBoard, dt);
    }

    public void RegisterPhase(Phase phase, Action<long, float> handler)
    {
        if (handler == null)
            return;

        List<Action<long, float>> list = _handlers[(int)phase];
        if (!list.Contains(handler))
            list.Add(handler);
    }

    public void UnregisterPhase(Phase phase, Action<long, float> handler)
    {
        if (handler == null)
            return;

        _handlers[(int)phase].Remove(handler);
    }

    public void ResetTick(long tick = 0)
    {
        CurrentTick = tick;
        _accum = 0f;
    }

    private void InvokePhase(Phase phase, float dt)
    {
        List<Action<long, float>> list = _handlers[(int)phase];
        for (int i = 0; i < list.Count; i++)
        {
            try
            {
                list[i]?.Invoke(CurrentTick, dt);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }
    }
}
