using System;
using UnityEngine;

/// <summary>
/// 下落动画：仅做一格向下的曲线插值，只产出 Y，不写 Transform。
/// 用 Update 驱动（不用协程），避免禁用/时钟阶段导致协程中断后看起来「没有下落动画」。
/// </summary>
public class PieceFallAnimator : MonoBehaviour
{
    [Header("下落")]
    [ChineseLabel("下落时长")]
    [SerializeField, Min(0.01f)] private float fallDuration = 0.08f;
    [ChineseLabel("下落曲线")]
    [SerializeField] private AnimationCurve fallCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    [Header("调试")]
    [ChineseLabel("打印下落进程")]
    [SerializeField] private bool debugLogFallProcess;

    private int _animId;
    private bool _playing;
    private float _y;
    private float _playFrom;
    private float _playTo;
    private float _duration = 0.08f;
    private float _elapsed;
    private Action<float> _onUpdate;
    private Action _onComplete;
    private float _nextMilestone = 0.25f;

    public bool IsPlaying => _playing;
    public float CurrentY => _y;
    public float FallDuration => Mathf.Max(0.01f, fallDuration);

    public bool DebugLogFallProcess
    {
        get => debugLogFallProcess;
        set => debugLogFallProcess = value;
    }

    public void SetImmediate(float y) => _y = y;

    public bool Play(float fromY, float toY, Action<float> onUpdate, Action onComplete, float durationOverride = -1f)
    {
        EnsureUsableFallCurve();
        Stop();
        _animId++;
        _playFrom = fromY;
        _playTo = toY;
        _duration = Mathf.Max(0.01f, durationOverride > 0f ? durationOverride : fallDuration);
        _elapsed = 0f;
        _nextMilestone = 0.25f;
        _onUpdate = onUpdate;
        _onComplete = onComplete;
        _playing = true;
        float midW = EvaluateWeight(0.5f);
        LogProcess(
            $"Play {fromY:F3}→{toY:F3} duration={_duration:F3}s animId={_animId} curveMidW={midW:F2}");
        Emit(_playFrom);
        return true;
    }

    public void OffsetBy(float deltaY)
    {
        if (Mathf.Abs(deltaY) < 1e-8f)
            return;

        _playFrom += deltaY;
        _playTo += deltaY;
        _y += deltaY;
        LogProcess($"OffsetBy {deltaY:F3} now={_y:F3}");
    }

    public void Stop()
    {
        if (_playing)
            LogProcess($"Stop 中断 elapsed={_elapsed:F3}/{_duration:F3} y={_y:F3}");
        _animId++;
        _playing = false;
        _onUpdate = null;
        _onComplete = null;
    }

    private void Awake()
    {
        EnsureUsableFallCurve();
    }

    private void OnValidate()
    {
        EnsureUsableFallCurve();
    }

    /// <summary>
    /// 场景里常见「两端 value 0→1 但切线全 0」的曲线，Evaluate 在前 75% 几乎恒为 0，
    /// 看起来就像没有下落动画。检测到中点无效时改回线性。
    /// </summary>
    private void EnsureUsableFallCurve()
    {
        if (fallCurve == null || fallCurve.length < 2)
        {
            fallCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            return;
        }

        float mid = fallCurve.Evaluate(0.5f);
        if (mid > 0.15f && mid < 0.85f)
            return;

        fallCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    }

    private float EvaluateWeight(float t)
    {
        t = Mathf.Clamp01(t);
        if (fallCurve == null || fallCurve.length < 2)
            return t;

        float w = Mathf.Clamp01(fallCurve.Evaluate(t));
        // 运行时再兜底：中段权重仍贴在 0，强制线性
        if (t > 0.2f && t < 0.9f && w < t * 0.1f)
            return t;
        return w;
    }

    private void Update()
    {
        if (!_playing)
            return;

        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / _duration);
        float w = EvaluateWeight(t);
        Emit(Mathf.Lerp(_playFrom, _playTo, w));

        if (debugLogFallProcess && t >= _nextMilestone && _nextMilestone < 1f)
        {
            LogProcess(
                $"进度 t={t:F2} w={w:F2} y={_y:F3} from={_playFrom:F3} to={_playTo:F3} " +
                $"elapsed={_elapsed:F3}/{_duration:F3}");
            _nextMilestone += 0.25f;
        }

        if (_elapsed < _duration)
            return;

        Emit(_playTo);
        _playing = false;
        LogProcess($"完成 {_playFrom:F3}→{_playTo:F3} 用时={_elapsed:F3}s");
        Action done = _onComplete;
        _onUpdate = null;
        _onComplete = null;
        done?.Invoke();
    }

    private void Emit(float y)
    {
        _y = y;
        _onUpdate?.Invoke(y);
    }

    private void LogProcess(string message)
    {
        if (!debugLogFallProcess)
            return;
        Debug.Log($"[下落进程][Animator] {message}", this);
    }

    private void OnDisable()
    {
        if (_playing)
            LogProcess("OnDisable → Stop");
        Stop();
    }
}
