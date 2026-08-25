using System;
using UnityEngine;

/// <summary>水平移动三态：加速 / 匀速 / 减速。</summary>
public enum PieceHorizontalMoveState
{
    Idle,
    Accel,
    Cruise,
    Decel
}

/// <summary>
/// 水平坐标系统：独占逻辑 X / 视觉 X / 加速匀速减速 / 水平动画。
/// 匀速阶段：碰撞判定只改 LogicX，动画独立把 VisualX 追向 LogicX，二者不互相等待。
/// </summary>
public class PieceHorizontalCoordinator : MonoBehaviour
{
    [ChineseLabel("水平动画")]
    [SerializeField] private PieceHorizontalAnimator horizontalAnimator;

    private int _logicX;
    private float _visualX;
    private bool _animating;
    private int _animId;
    private int _moveDx;
    private PieceHorizontalMoveState _state = PieceHorizontalMoveState.Idle;

    private Action _onVisualChanged;
    private Action _onBusyChanged;

    public int LogicX => _logicX;
    public float VisualX => _visualX;
    public bool IsAnimating => _animating;
    public int MoveDx => _moveDx;
    public PieceHorizontalMoveState State => _state;
    public PieceHorizontalAnimator Animator => horizontalAnimator;

    public void ResolveAnimator()
    {
        if (horizontalAnimator == null)
        {
            horizontalAnimator = GetComponent<PieceHorizontalAnimator>();
            if (horizontalAnimator == null)
                horizontalAnimator = FindObjectOfType<PieceHorizontalAnimator>();
        }
    }

    public void SetImmediate(int logicX)
    {
        _logicX = logicX;
        _visualX = logicX;
        if (horizontalAnimator != null)
            horizontalAnimator.SetImmediate(_visualX);
    }

    public void SnapVisualToLogic()
    {
        _visualX = _logicX;
        if (horizontalAnimator != null)
            horizontalAnimator.SetImmediate(_visualX);
    }

    public void StopAndSnap()
    {
        _animId++;
        if (horizontalAnimator != null)
            horizontalAnimator.Stop();
        _animating = false;
        _moveDx = 0;
        _state = PieceHorizontalMoveState.Idle;
        SnapVisualToLogic();
    }

    /// <summary>打断水平动画并落到指定逻辑 X（视觉对齐）。</summary>
    public void StopAndSetImmediate(int logicX)
    {
        _animId++;
        if (horizontalAnimator != null)
            horizontalAnimator.Stop();
        _animating = false;
        _moveDx = 0;
        _state = PieceHorizontalMoveState.Idle;
        SetImmediate(logicX);
    }

    public void Stop()
    {
        _animId++;
        if (horizontalAnimator != null)
            horizontalAnimator.Stop();
        _animating = false;
        _moveDx = 0;
        _state = PieceHorizontalMoveState.Idle;
    }

    /// <summary>松开水平键：只清移动意图，不强制打断正在追 Logic 的视觉。</summary>
    public void ReleaseHold()
    {
        _moveDx = 0;
        if (!_animating)
        {
            if (Mathf.Abs(_visualX - _logicX) > 1e-4f)
                SnapVisualToLogic();
            _state = PieceHorizontalMoveState.Idle;
            _onBusyChanged?.Invoke();
        }
    }

    public void ApplyKickX(int kickX)
    {
        if (kickX == 0)
            return;
        _logicX += kickX;
        _visualX += kickX;
        if (horizontalAnimator == null)
            return;

        if (_animating)
            horizontalAnimator.OffsetBy(kickX);
        else
            horizontalAnimator.SetImmediate(_visualX);
    }

    /// <summary>旋转结束后若水平仍在播，把终点改到当前逻辑 X。</summary>
    public void RetargetToLogicX(Action onVisualChanged, Action onBusyMaybeCleared)
    {
        _onVisualChanged = onVisualChanged ?? _onVisualChanged;
        _onBusyChanged = onBusyMaybeCleared ?? _onBusyChanged;
        EnsureVisualChase();
    }

    public bool TryMove(
        int dx,
        Func<int, bool> canPlaceAtX,
        Action onVisualChanged,
        Action onBusyChanged)
    {
        if (dx == 0)
            return false;
        if (_animating && dx != _moveDx)
            return false;

        _onVisualChanged = onVisualChanged;
        _onBusyChanged = onBusyChanged;

        // —— 判定：只改逻辑 X，不依赖动画是否播完 ——
        int nx = _logicX + dx;
        if (canPlaceAtX == null || !canPlaceAtX(nx))
            return false;

        _logicX = nx;
        _moveDx = dx;

        bool startAccel = _state == PieceHorizontalMoveState.Idle && !_animating;
        if (startAccel)
            _state = PieceHorizontalMoveState.Accel;
        else
            _state = PieceHorizontalMoveState.Cruise;

        // —— 动画：独立把 Visual 追向 Logic ——
        if (horizontalAnimator == null)
        {
            _visualX = _logicX;
            _animating = false;
            onVisualChanged?.Invoke();
            return true;
        }

        if (startAccel)
            StartAccelVisual(nx);
        else
            EnsureVisualChase();

        return true;
    }

    private void StartAccelVisual(int toX)
    {
        if (!_animating)
            SnapVisualToLogicBeforeAccel();

        float fromX = _visualX;
        _animating = true;
        _onBusyChanged?.Invoke();
        int id = ++_animId;

        if (!horizontalAnimator.Play(
                fromX,
                toX,
                HorizontalMotionMode.AccelDecel,
                onUpdate: x =>
                {
                    _visualX = x;
                    _onVisualChanged?.Invoke();
                },
                onEnterDecel: () =>
                {
                    if (id != _animId)
                        return;
                    if (_state == PieceHorizontalMoveState.Accel)
                        _state = PieceHorizontalMoveState.Decel;
                },
                onComplete: () =>
                {
                    if (id != _animId)
                        return;
                    OnVisualSegmentComplete();
                }))
        {
            _animating = false;
            _onBusyChanged?.Invoke();
        }
    }

    private void SnapVisualToLogicBeforeAccel()
    {
        _visualX = _logicX - _moveDx;
        if (horizontalAnimator != null)
            horizontalAnimator.SetImmediate(_visualX);
    }

    /// <summary>匀速追赶：只重设视觉终点到当前 LogicX，判定已在 TryMove 里完成。</summary>
    private void EnsureVisualChase()
    {
        if (Mathf.Abs(_visualX - _logicX) < 1e-4f)
        {
            _visualX = _logicX;
            if (!_animating)
            {
                if (_moveDx == 0)
                    _state = PieceHorizontalMoveState.Idle;
                else
                    _state = PieceHorizontalMoveState.Cruise;
            }

            return;
        }

        float fromX = _visualX;
        float toX = _logicX;
        _state = PieceHorizontalMoveState.Cruise;
        _animating = true;
        _onBusyChanged?.Invoke();
        int id = ++_animId;

        if (!horizontalAnimator.Play(
                fromX,
                toX,
                HorizontalMotionMode.Cruise,
                onUpdate: x =>
                {
                    _visualX = x;
                    _onVisualChanged?.Invoke();
                },
                onEnterDecel: null,
                onComplete: () =>
                {
                    if (id != _animId)
                        return;
                    OnVisualSegmentComplete();
                }))
        {
            _animating = false;
            _onBusyChanged?.Invoke();
        }
    }

    private void OnVisualSegmentComplete()
    {
        _visualX = horizontalAnimator != null ? horizontalAnimator.CurrentX : _visualX;
        // 判定可能已超前：继续追 Logic，不把「动画结束」当成「判定结束」
        if (Mathf.Abs(_visualX - _logicX) > 1e-4f)
        {
            EnsureVisualChase();
            return;
        }

        _visualX = _logicX;
        if (horizontalAnimator != null)
            horizontalAnimator.SetImmediate(_logicX);

        _animating = false;
        if (_moveDx == 0)
            _state = PieceHorizontalMoveState.Idle;
        else
            _state = PieceHorizontalMoveState.Cruise;

        _onVisualChanged?.Invoke();
        _onBusyChanged?.Invoke();
    }
}
