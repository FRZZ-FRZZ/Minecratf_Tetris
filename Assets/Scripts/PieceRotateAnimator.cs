using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 旋转动画系统：只改各格子相对轴心的本地位置（±90° 弧线），不写根节点、不改 localRotation。
/// 角度进度由旋转曲线控制变速，与水平 / 下落动画独立，可并行。
/// </summary>
public class PieceRotateAnimator : MonoBehaviour
{
    [Header("旋转")]
    [ChineseLabel("旋转时长")]
    [SerializeField, Min(0.01f)] private float rotateDuration = 0.08f;
    [ChineseLabel("旋转曲线")]
    [SerializeField] private AnimationCurve rotateCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Header("旋转长按")]
    [ChineseLabel("旋转首次延迟")]
    [SerializeField, Min(0f)] private float dasDelay = 0.15f;
    [ChineseLabel("旋转重复间隔")]
    [SerializeField, Min(0.01f)] private float arrInterval = 0.75f;

    private Coroutine _playing;
    private int _animId;

    public bool IsPlaying => _playing != null;
    public float RotateDuration => rotateDuration;
    public float DasDelay => dasDelay;
    public float ArrInterval => arrInterval;

    /// <param name="pivotLocal">形状本地空间中的旋转轴心（动画期间保持不动）</param>
    /// <param name="clockwise">true = 顺时针（-90°），false = 逆时针（+90°）</param>
    public bool Play(
        IList<SpriteRenderer> cells,
        IList<Vector3> fromLocals,
        Vector3 pivotLocal,
        bool clockwise,
        Action onComplete)
    {
        Stop();
        int id = ++_animId;
        _playing = StartCoroutine(
            RotateRoutine(cells, fromLocals, pivotLocal, clockwise, id, onComplete));
        return true;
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

    private IEnumerator RotateRoutine(
        IList<SpriteRenderer> cells,
        IList<Vector3> fromLocals,
        Vector3 pivotLocal,
        bool clockwise,
        int id,
        Action onComplete)
    {
        if (cells == null || fromLocals == null || cells.Count == 0)
        {
            if (id == _animId)
                _playing = null;
            onComplete?.Invoke();
            yield break;
        }

        int count = Mathf.Min(cells.Count, fromLocals.Count);
        float targetAngle = clockwise ? -90f : 90f;
        float duration = Mathf.Max(0.01f, rotateDuration);

        for (int i = 0; i < count; i++)
        {
            if (cells[i] == null)
                continue;
            cells[i].transform.localRotation = Quaternion.identity;
            cells[i].transform.localPosition = fromLocals[i];
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (id != _animId)
                yield break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float w = rotateCurve != null && rotateCurve.length > 0
                ? Mathf.Clamp01(rotateCurve.Evaluate(t))
                : t;
            float angle = Mathf.Lerp(0f, targetAngle, w);

            for (int i = 0; i < count; i++)
            {
                if (cells[i] == null)
                    continue;
                cells[i].transform.localPosition = RotateAroundZ(fromLocals[i], pivotLocal, angle);
            }

            yield return null;
        }

        if (id != _animId)
            yield break;

        for (int i = 0; i < count; i++)
        {
            if (cells[i] == null)
                continue;
            cells[i].transform.localPosition = RotateAroundZ(fromLocals[i], pivotLocal, targetAngle);
            cells[i].transform.localRotation = Quaternion.identity;
        }

        _playing = null;
        onComplete?.Invoke();
    }

    private static Vector3 RotateAroundZ(Vector3 point, Vector3 center, float degrees)
    {
        Vector3 o = point - center;
        float rad = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return center + new Vector3(
            o.x * cos - o.y * sin,
            o.x * sin + o.y * cos,
            0f);
    }

    private void OnDisable() => Stop();
}
