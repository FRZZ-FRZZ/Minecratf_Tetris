using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 下落动画：仅做一格向下的曲线插值，只产出 Y，不写 Transform。
/// </summary>
public class PieceFallAnimator : MonoBehaviour
{
    [Header("下落")]
    [ChineseLabel("下落时长")]
    [SerializeField, Min(0.01f)] private float fallDuration = 0.08f;
    [ChineseLabel("下落曲线")]
    [SerializeField] private AnimationCurve fallCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    private Coroutine _playing;
    private int _animId;
    private float _y;
    private float _playFrom;
    private float _playTo;

    public bool IsPlaying => _playing != null;
    public float CurrentY => _y;

    public void SetImmediate(float y) => _y = y;

    public bool Play(float fromY, float toY, Action<float> onUpdate, Action onComplete)
    {
        Stop();
        int id = ++_animId;
        _playFrom = fromY;
        _playTo = toY;
        _playing = StartCoroutine(StandardRoutine(id, onUpdate, onComplete));
        return true;
    }

    public void OffsetBy(float deltaY)
    {
        if (Mathf.Abs(deltaY) < 1e-8f)
            return;

        _playFrom += deltaY;
        _playTo += deltaY;
        _y += deltaY;
    }

    public void Stop()
    {
        _animId++;
        if (_playing != null)
        {
            StopCoroutine(_playing);
            _playing = null;
        }
    }

    private IEnumerator StandardRoutine(int id, Action<float> onUpdate, Action onComplete)
    {
        Emit(_playFrom, onUpdate);

        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, fallDuration);
        while (elapsed < duration)
        {
            if (id != _animId)
                yield break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float w = fallCurve != null && fallCurve.length > 0
                ? Mathf.Clamp01(fallCurve.Evaluate(t))
                : t;
            Emit(Mathf.Lerp(_playFrom, _playTo, w), onUpdate);
            yield return null;
        }

        if (id != _animId)
            yield break;

        Emit(_playTo, onUpdate);
        _playing = null;
        onComplete?.Invoke();
    }

    private void Emit(float y, Action<float> onUpdate)
    {
        _y = y;
        onUpdate?.Invoke(y);
    }

    private void OnDisable() => Stop();
}
