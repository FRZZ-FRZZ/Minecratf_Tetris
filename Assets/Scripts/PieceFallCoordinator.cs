using System;
using UnityEngine;

/// <summary>
/// 下落坐标系统：独占逻辑 Y / 视觉 Y / 排程 / 下落动画。
/// 不写 Transform；由外部用 VisualY 与水平 X 合成根节点。
/// </summary>
public class PieceFallCoordinator : MonoBehaviour
{
    [ChineseLabel("下落动画")]
    [SerializeField] private PieceFallAnimator fallAnimator;

    [Header("调试")]
    [ChineseLabel("打印下落进程")]
    [SerializeField] private bool debugLogFallProcess;

    private int _logicY;
    private float _visualY;
    private float _fallToY;
    private float _nextDueTime;
    private long _nextDueTick;
    private bool _useTickSchedule;
    private bool _animating;
    private int _animId;

    public int LogicY => _logicY;
    public float VisualY => _visualY;
    public bool IsAnimating => _animating;
    public PieceFallAnimator Animator => fallAnimator;

    public bool DebugLogFallProcess
    {
        get => debugLogFallProcess;
        set
        {
            debugLogFallProcess = value;
            if (fallAnimator != null)
                fallAnimator.DebugLogFallProcess = value;
        }
    }

    /// <summary>碰撞用 Y：下落中取逻辑与视觉更低的整格。</summary>
    public int FitY =>
        _animating ? Mathf.Min(_logicY, Mathf.FloorToInt(_visualY + 1e-4f)) : _logicY;

    public void ResolveAnimator()
    {
        if (fallAnimator == null)
        {
            fallAnimator = GetComponent<PieceFallAnimator>();
            if (fallAnimator == null)
                fallAnimator = FindObjectOfType<PieceFallAnimator>();
        }
    }

    public void EnsureAnimator()
    {
        ResolveAnimator();
        if (fallAnimator == null)
            fallAnimator = gameObject.AddComponent<PieceFallAnimator>();
        if (fallAnimator != null)
            fallAnimator.DebugLogFallProcess = debugLogFallProcess;
    }

    public void SetImmediate(int logicY)
    {
        LogProcess($"SetImmediate y={logicY} (was logic={_logicY} visual={_visualY:F3} animating={_animating})");
        _logicY = logicY;
        _visualY = logicY;
        _fallToY = logicY;
        if (fallAnimator != null)
            fallAnimator.SetImmediate(_visualY);
    }

    public void SnapVisualToLogic()
    {
        LogProcess($"SnapVisualToLogic logic={_logicY} visualWas={_visualY:F3}");
        _visualY = _logicY;
        _fallToY = _logicY;
        if (fallAnimator != null)
            fallAnimator.SetImmediate(_visualY);
    }

    public void StopAndSetImmediate(int logicY)
    {
        LogProcess($"StopAndSetImmediate y={logicY}");
        Stop();
        SetImmediate(logicY);
    }

    public void ScheduleNext(float interval)
    {
        _useTickSchedule = false;
        _nextDueTime = Time.time + Mathf.Max(0f, interval);
    }

    public void ScheduleAfterTicks(long currentTick, int delayTicks)
    {
        _useTickSchedule = true;
        _nextDueTick = currentTick + Mathf.Max(0, delayTicks);
    }

    public bool IsDue => !_useTickSchedule && Time.time >= _nextDueTime;

    public bool IsDueAtTick(long currentTick) =>
        _useTickSchedule && currentTick >= _nextDueTick;

    public void Stop()
    {
        LogProcess($"Stop animatingWas={_animating} logic={_logicY} visual={_visualY:F3}");
        _animId++;
        _animating = false;
        if (fallAnimator != null)
            fallAnimator.Stop();
    }

    public void NotifyRotateKickY(int kickY)
    {
        if (kickY == 0)
            return;

        LogProcess($"NotifyRotateKickY kick={kickY} logic={_logicY}→{_logicY + kickY} animating={_animating}");
        _logicY += kickY;
        _visualY += kickY;
        _fallToY += kickY;

        if (_animating && fallAnimator != null)
            fallAnimator.OffsetBy(kickY);
        else if (fallAnimator != null)
            fallAnimator.SetImmediate(_visualY);
    }

    public bool TryFallOne(
        Func<int, bool> canPlaceAt,
        Action onVisualChanged,
        Action onStepStarted,
        Action onStepCompleted,
        float visualDuration = -1f)
    {
        if (_animating)
        {
            LogProcess("TryFallOne 拒绝：仍在动画中");
            return false;
        }

        EnsureAnimator();

        int ny = _logicY - 1;
        if (canPlaceAt == null || !canPlaceAt(ny))
        {
            LogProcess($"TryFallOne 拒绝：无法落到 y={ny}（当前 logic={_logicY}）");
            return false;
        }

        float fromY = _visualY;
        _logicY = ny;
        _fallToY = ny;

        if (fallAnimator == null)
        {
            LogProcess($"TryFallOne 无 Animator → 瞬移到 {ny}");
            SetImmediate(ny);
            onStepStarted?.Invoke();
            onVisualChanged?.Invoke();
            onStepCompleted?.Invoke();
            return true;
        }

        LogProcess(
            $"TryFallOne 开插值 {fromY:F3}→{ny} duration={(visualDuration > 0f ? visualDuration : -1f):F3}s");
        StartStandardVisual(fromY, ny, onVisualChanged, onStepCompleted, visualDuration);
        onStepStarted?.Invoke();
        return true;
    }

    private void StartStandardVisual(
        float fromY,
        float toY,
        Action onVisualChanged,
        Action onStepCompleted,
        float visualDuration)
    {
        _animating = true;
        int id = ++_animId;

        if (!fallAnimator.Play(
                fromY,
                toY,
                onUpdate: y =>
                {
                    _visualY = y;
                    onVisualChanged?.Invoke();
                },
                onComplete: () =>
                {
                    if (id != _animId)
                    {
                        LogProcess($"插值完成回调忽略：animId 过期 id={id} now={_animId}");
                        return;
                    }

                    LogProcess($"插值完成 {fromY:F3}→{toY}，对齐 logic");
                    SetImmediate(Mathf.RoundToInt(_fallToY));
                    onVisualChanged?.Invoke();
                    _animating = false;
                    onStepCompleted?.Invoke();
                },
                durationOverride: visualDuration))
        {
            LogProcess("Play 返回 false，取消 animating");
            _animating = false;
        }
    }

    public void HardDropTo(int logicY, Action onVisualChanged)
    {
        LogProcess($"HardDropTo y={logicY}");
        Stop();
        SetImmediate(logicY);
        onVisualChanged?.Invoke();
    }

    private void LogProcess(string message)
    {
        if (!debugLogFallProcess)
            return;
        Debug.Log($"[下落进程][Coordinator] {message}", this);
    }
}
