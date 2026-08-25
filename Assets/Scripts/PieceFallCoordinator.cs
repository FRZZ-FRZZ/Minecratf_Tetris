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

    private int _logicY;
    private float _visualY;
    private float _fallToY;
    private float _nextDueTime;
    private bool _animating;
    private int _animId;

    public int LogicY => _logicY;
    public float VisualY => _visualY;
    public bool IsAnimating => _animating;
    public PieceFallAnimator Animator => fallAnimator;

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

    public void SetImmediate(int logicY)
    {
        _logicY = logicY;
        _visualY = logicY;
        _fallToY = logicY;
        if (fallAnimator != null)
            fallAnimator.SetImmediate(_visualY);
    }

    public void SnapVisualToLogic()
    {
        _visualY = _logicY;
        _fallToY = _logicY;
        if (fallAnimator != null)
            fallAnimator.SetImmediate(_visualY);
    }

    public void StopAndSetImmediate(int logicY)
    {
        Stop();
        SetImmediate(logicY);
    }

    public void ScheduleNext(float interval)
    {
        _nextDueTime = Time.time + Mathf.Max(0f, interval);
    }

    public bool IsDue => Time.time >= _nextDueTime;

    public void Stop()
    {
        _animId++;
        _animating = false;
        if (fallAnimator != null)
            fallAnimator.Stop();
    }

    public void NotifyRotateKickY(int kickY)
    {
        if (kickY == 0)
            return;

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
        Action onStepCompleted)
    {
        if (_animating)
            return false;

        int ny = _logicY - 1;
        if (canPlaceAt == null || !canPlaceAt(ny))
            return false;

        _logicY = ny;
        _fallToY = ny;
        onStepStarted?.Invoke();

        if (fallAnimator == null)
        {
            SetImmediate(ny);
            onVisualChanged?.Invoke();
            onStepCompleted?.Invoke();
            return true;
        }

        StartStandardVisual(onVisualChanged, onStepCompleted);
        return true;
    }

    private void StartStandardVisual(Action onVisualChanged, Action onStepCompleted)
    {
        float fromY = _visualY;
        float toY = _logicY;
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
                        return;

                    SetImmediate(Mathf.RoundToInt(_fallToY));
                    onVisualChanged?.Invoke();
                    _animating = false;
                    onStepCompleted?.Invoke();
                }))
        {
            _animating = false;
        }
    }

    public void HardDropTo(int logicY, Action onVisualChanged)
    {
        Stop();
        SetImmediate(logicY);
        onVisualChanged?.Invoke();
    }
}
