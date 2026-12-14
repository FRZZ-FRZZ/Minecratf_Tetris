using System.Collections;
using UnityEngine;

/// <summary>
/// 方块锁定时摄像机冲击：猛抬再沉稳回落（可略带回弹），连续锁定叠加强度。
/// </summary>
public class LockCameraImpulse : MonoBehaviour
{
    [Header("锁定摄像机冲击")]
    [ChineseLabel("基础抬起高度")]
    [SerializeField, Min(0.01f)] private float baseRise = 0.22f;
    [ChineseLabel("总时长")]
    [SerializeField, Min(0.05f)] private float duration = 0.28f;
    [ChineseLabel("抬起占比")]
    [SerializeField, Range(0.05f, 0.45f)] private float risePortion = 0.16f;
    [ChineseLabel("回落回弹比例")]
    [SerializeField, Range(0f, 0.4f)] private float overshoot = 0.14f;
    [ChineseLabel("叠加强度倍率")]
    [SerializeField, Min(1f)] private float stackMultiplier = 1.4f;
    [ChineseLabel("最大叠加强度")]
    [SerializeField, Min(1f)] private float maxIntensity = 3f;

    private Transform _camera;
    private Vector3 _restPosition;
    private bool _hasRest;
    private float _intensity = 1f;
    private Coroutine _playing;
    private int _animId;

    /// <summary>触发一次锁定冲击；播放中再次调用会叠加强度并重播。</summary>
    public void Play()
    {
        if (!MoreSettingsStore.LockCameraImpulse)
            return;

        if (!EnsureCamera())
            return;

        if (_playing != null)
        {
            _intensity = Mathf.Min(_intensity * stackMultiplier, maxIntensity);
            _animId++;
            StopCoroutine(_playing);
            _playing = null;
        }
        else
        {
            _intensity = 1f;
            _restPosition = _camera.position;
            _hasRest = true;
        }

        int id = ++_animId;
        _playing = StartCoroutine(ImpulseRoutine(id));
    }

    private bool EnsureCamera()
    {
        if (_camera != null)
            return true;

        var cam = Camera.main;
        if (cam == null)
            return false;

        _camera = cam.transform;
        return true;
    }

    private IEnumerator ImpulseRoutine(int id)
    {
        float peak = baseRise * _intensity;
        float bounce = peak * overshoot;
        float riseEnd = Mathf.Clamp(risePortion, 0.05f, 0.45f) * duration;
        float settleDuration = Mathf.Max(0.01f, duration - riseEnd);

        float elapsed = 0f;

        // 猛抬：短促、前快后缓，力量感
        while (elapsed < riseEnd)
        {
            if (id != _animId)
                yield break;

            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / riseEnd);
            float w = 1f - Mathf.Pow(1f - u, 3f); // EaseOutCubic
            ApplyOffset(peak * w);
            yield return null;
        }

        ApplyOffset(peak);
        elapsed = 0f;

        // 沉稳回落：先略过冲到下方，再弹回原位
        while (elapsed < settleDuration)
        {
            if (id != _animId)
                yield break;

            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / settleDuration);
            ApplyOffset(EvaluateSettle(u, peak, bounce));
            yield return null;
        }

        if (id != _animId)
            yield break;

        RestoreRest();
        _playing = null;
        _intensity = 1f;
        _hasRest = false;
    }

    /// <summary>
    /// u:0→1，从峰值落到 -bounce 再回到 0。
    /// </summary>
    private static float EvaluateSettle(float u, float peak, float bounce)
    {
        u = Mathf.Clamp01(u);
        if (bounce <= 0.0001f)
        {
            // 无回弹：EaseInOut 沉到 0
            float s = u * u * (3f - 2f * u);
            return Mathf.Lerp(peak, 0f, s);
        }

        // 前段：peak → -bounce（沉、带过冲）
        const float cross = 0.62f;
        if (u <= cross)
        {
            float t = u / cross;
            float s = t * t * (3f - 2f * t);
            return Mathf.Lerp(peak, -bounce, s);
        }

        // 后段：-bounce → 0（回正）
        float t2 = (u - cross) / (1f - cross);
        float s2 = 1f - Mathf.Pow(1f - t2, 2.5f); // EaseOut
        return Mathf.Lerp(-bounce, 0f, s2);
    }

    private void ApplyOffset(float yOffset)
    {
        if (_camera == null || !_hasRest)
            return;
        _camera.position = _restPosition + Vector3.up * yOffset;
    }

    private void RestoreRest()
    {
        if (_camera != null && _hasRest)
            _camera.position = _restPosition;
    }

    private void OnDisable()
    {
        _animId++;
        if (_playing != null)
        {
            StopCoroutine(_playing);
            _playing = null;
        }

        RestoreRest();
        _hasRest = false;
        _intensity = 1f;
    }
}
