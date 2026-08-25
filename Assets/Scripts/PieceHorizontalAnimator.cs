using System;
using System.Collections;
using UnityEngine;

public enum HorizontalMotionMode
{
    AccelDecel,
    Cruise
}

/// <summary>
/// 水平动画：只产出 X 数值，不写 Transform，由 GameController 写入统一视觉坐标。
/// </summary>
public class PieceHorizontalAnimator : MonoBehaviour
{
    [Header("水平移动")]
    [ChineseLabel("加速减速时长")]
    [SerializeField, Min(0.01f)] private float moveDuration = 0.08f;
    [ChineseLabel("匀速时长")]
    [SerializeField, Min(0.01f)] private float cruiseDuration = 0.05f;
    [ChineseLabel("加速曲线")]
    [SerializeField] private AnimationCurve accelCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0f),
        new Keyframe(1f, 1f, 2f, 0f));
    [ChineseLabel("减速曲线")]
    [SerializeField] private AnimationCurve decelCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 2f),
        new Keyframe(1f, 1f, 0f, 0f));
    [Header("水平长按")]
    [ChineseLabel("长按首次延迟")]
    [SerializeField, Min(0f)] private float dasDelay = 0.15f;
    [ChineseLabel("长按重复间隔")]
    [SerializeField, Min(0.01f)] private float arrInterval = 0.15f;

    private Coroutine _playing;
    private int _animId;
    private float _x;
    private float _playFrom;
    private float _playTo;

    public bool IsPlaying => _playing != null;
    public bool IsInAccelPhase { get; private set; }
    public float MoveDuration => moveDuration;
    public float CruiseDuration => cruiseDuration;
    public float DasDelay => dasDelay;
    public float ArrInterval => arrInterval;
    public float CurrentX => _x;

    public void SetImmediate(float x) => _x = x;

    public void Clear() => _x = 0f;

    public bool Play(
        float fromX,
        float toX,
        HorizontalMotionMode mode,
        Action<float> onUpdate,
        Action onEnterDecel,
        Action onComplete)
    {
        Stop();
        int id = ++_animId;
        _playFrom = fromX;
        _playTo = toX;

        if (mode == HorizontalMotionMode.Cruise)
        {
            IsInAccelPhase = false;
            float duration = Mathf.Max(0.01f, cruiseDuration);
            _playing = StartCoroutine(AxisRoutine(
                duration, AnimationCurve.Linear(0f, 0f, 1f, 1f),
                id, onUpdate, onComplete));
        }
        else
        {
            _playing = StartCoroutine(AccelDecelRoutine(
                id, onUpdate, onEnterDecel, onComplete));
        }

        return true;
    }

    /// <summary>
    /// 播放中整体平移起点/终点/当前值（旋转 X 轴心补偿用），不重播、不改进度。
    /// </summary>
    public void OffsetBy(float deltaX)
    {
        if (Mathf.Abs(deltaX) < 1e-8f)
            return;

        _playFrom += deltaX;
        _playTo += deltaX;
        _x += deltaX;
    }

    public void Stop()
    {
        _animId++;
        if (_playing != null)
        {
            StopCoroutine(_playing);
            _playing = null;
        }

        IsInAccelPhase = false;
    }

    private IEnumerator AxisRoutine(
        float duration,
        AnimationCurve curve,
        int id,
        Action<float> onUpdate,
        Action onComplete)
    {
        Emit(_playFrom, onUpdate);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (id != _animId)
                yield break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float w = curve != null && curve.length > 0 ? curve.Evaluate(t) : t;
            Emit(Mathf.LerpUnclamped(_playFrom, _playTo, w), onUpdate);
            yield return null;
        }

        if (id != _animId)
            yield break;

        Emit(_playTo, onUpdate);
        _playing = null;
        onComplete?.Invoke();
    }

    private IEnumerator AccelDecelRoutine(
        int id,
        Action<float> onUpdate,
        Action onEnterDecel,
        Action onComplete)
    {
        IsInAccelPhase = true;
        Emit(_playFrom, onUpdate);
        bool decelNotified = false;
        float elapsed = 0f;

        while (elapsed < moveDuration)
        {
            if (id != _animId)
                yield break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / moveDuration);
            if (!decelNotified && t >= 0.5f)
            {
                decelNotified = true;
                IsInAccelPhase = false;
                onEnterDecel?.Invoke();
            }

            Emit(Mathf.LerpUnclamped(_playFrom, _playTo, EvaluateAccelDecelWeight(t)), onUpdate);
            yield return null;
        }

        if (id != _animId)
            yield break;

        IsInAccelPhase = false;
        Emit(_playTo, onUpdate);
        _playing = null;
        onComplete?.Invoke();
    }

    /// <summary>前半加速、后半减速的进度权重（与单次水平移动相同）。</summary>
    public float EvaluateAccelDecelWeight(float t)
    {
        t = Mathf.Clamp01(t);
        if (t <= 0.5f)
        {
            float u = t / 0.5f;
            float w = accelCurve != null && accelCurve.length > 0 ? accelCurve.Evaluate(u) : u;
            return w * 0.5f;
        }

        float u2 = (t - 0.5f) / 0.5f;
        float w2 = decelCurve != null && decelCurve.length > 0 ? decelCurve.Evaluate(u2) : u2;
        return 0.5f + w2 * 0.5f;
    }

    private void Emit(float x, Action<float> onUpdate)
    {
        _x = x;
        onUpdate?.Invoke(x);
    }

    private void OnDisable() => Stop();
}
