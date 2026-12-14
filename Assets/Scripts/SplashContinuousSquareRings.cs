using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 开屏氛围：中心实心方块 + 由外部事件触发冒出方形外扩圈。
/// 与落地冲击圈 SplashExpandingSquareRings 独立。
/// </summary>
[AddComponentMenu("Tetris/Splash Continuous Square Rings")]
public class SplashContinuousSquareRings : MonoBehaviour
{
    [Header("中心实心方块")]
    [ChineseLabel("方块边长（世界）")]
    [SerializeField, Min(0.01f)] private float coreWorldSize = 0.55f;

    [ChineseLabel("方块颜色")]
    [SerializeField] private Color coreColor = Color.white;

    [ChineseLabel("方块排序层级")]
    [SerializeField] private int coreSortingOrder = 505;

    [Header("外扩圈")]
    [ChineseLabel("起始边长（世界）")]
    [SerializeField, Min(0.01f)] private float ringStartWorldSize = 0.55f;

    [ChineseLabel("结束边长（世界）")]
    [SerializeField, Min(0.01f)] private float ringEndWorldSize = 6f;

    [ChineseLabel("线宽（世界）")]
    [SerializeField, Min(0.01f)] private float ringLineThickness = 0.1f;

    [ChineseLabel("扩大时长(秒)")]
    [SerializeField, Min(0.05f)] private float ringExpandSeconds = 1.2f;

    [ChineseLabel("圈颜色")]
    [SerializeField] private Color ringColor = Color.white;

    [ChineseLabel("圈排序层级")]
    [SerializeField] private int ringSortingOrder = 504;

    [ChineseLabel("扩大曲线")]
    [SerializeField] private AnimationCurve expandCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [ChineseLabel("淡出起始进度")]
    [Tooltip("扩大进度达到该值后开始透明；1=不提前淡出")]
    [SerializeField, Range(0f, 1f)] private float fadeStartProgress = 0.55f;

    [Header("播放")]
    [ChineseLabel("启用时自动播放")]
    [SerializeField] private bool playOnEnable;

    [ChineseLabel("出现延迟(秒)")]
    [Tooltip("开播后先保持透明等待该时间，结束后再开始渐显")]
    [SerializeField, Min(0f)] private float appearDelaySeconds;

    [ChineseLabel("渐显时长(秒)")]
    [Tooltip("出现延迟结束后，整体从透明渐显到不透明；0=立刻显示")]
    [SerializeField, Min(0f)] private float fadeInSeconds = 0.6f;

    [ChineseLabel("渐显曲线")]
    [SerializeField] private AnimationCurve fadeInCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private static Sprite _pixelSprite;
    private Transform _core;
    private SpriteRenderer _coreRenderer;
    private Transform _ringsRoot;
    private Coroutine _loopCo;
    private bool _playing;
    /// <summary>未 Play 前保持 0，避免手机上 Awake 后、渐显前露出方块/边框。</summary>
    private float _globalAlpha;
    private bool _inAppearDelay;
    private bool _skipNextEmit;
    private readonly List<ActiveRing> _activeRings = new List<ActiveRing>(16);

    private struct ActiveRing
    {
        public Transform root;
        public float age;
        public float duration;
    }

    public bool IsPlaying => _playing;

    private void Awake()
    {
        EnsureVisuals();
        // 场景里可能已有 CoreSquare / 残留圈：加载完成并 Play 前一律藏住
        if (!_playing)
            ConcealUntilPlay();
    }

    private void OnEnable()
    {
        if (!Application.isPlaying)
            return;
        if (!_playing)
            ConcealUntilPlay();
        // Unity 闪屏/预加载期间不自动播，避免空心边框先闪出来
        if (playOnEnable && !SplashOpeningController.IsHoldingUnitySplash)
            Play();
    }

    private void OnDisable()
    {
        if (!Application.isPlaying)
            return;
        Stop();
    }

    /// <summary>开始运行（显示中心方块、渐显、更新已有圈）；不自动冒圈。</summary>
    public void Play()
    {
        EnsureVisuals();
        gameObject.SetActive(true);
        if (_core != null && !_core.gameObject.activeSelf)
            _core.gameObject.SetActive(true);
        if (_ringsRoot != null && !_ringsRoot.gameObject.activeSelf)
            _ringsRoot.gameObject.SetActive(true);
        if (_coreRenderer != null)
            _coreRenderer.enabled = true;

        if (_playing && _loopCo != null)
            return;

        StopLoopOnly();
        _playing = true;
        _skipNextEmit = true; // 首次冒圈不显示（预加载/开局首帧边滚触发）
        _inAppearDelay = appearDelaySeconds > 0.0001f;
        _globalAlpha = (!_inAppearDelay && fadeInSeconds <= 0.0001f) ? 1f : 0f;
        ApplyCoreAlpha();
        _loopCo = StartCoroutine(CoTick());
    }

    /// <summary>冒出一圈方形外扩（由边滚方块换贴图/回弹等事件调用）。</summary>
    public void EmitRing()
    {
        if (!isActiveAndEnabled)
            return;

        EnsureVisuals();
        if (!_playing)
            Play();

        // 第一次扩张圈不显示
        if (_skipNextEmit)
        {
            _skipNextEmit = false;
            return;
        }

        // 出现延迟内保持全透明；渐显中允许冒圈（透明度随 _globalAlpha）
        if (_inAppearDelay)
            return;

        // 渐显中也允许冒圈（透明度随 _globalAlpha）；仅避免完全透明时看不见
        if (_globalAlpha < 0.01f && fadeInSeconds > 0.0001f)
            _globalAlpha = Mathf.Max(_globalAlpha, 0.01f);

        SpawnRing();
    }

    public void Stop()
    {
        StopLoopOnly();
        ClearRings();
        _playing = false;
        _skipNextEmit = false;
        _inAppearDelay = false;
        _globalAlpha = 0f;
        if (_coreRenderer != null)
            _coreRenderer.enabled = false;
    }

    /// <summary>隐藏中心方块与外扩圈（长按白块出现后调用）；停用物体以免后续 EmitRing 再拉起。</summary>
    public void Hide()
    {
        Stop();
        if (_core != null)
            _core.gameObject.SetActive(false);
        gameObject.SetActive(false);
    }

    private void StopLoopOnly()
    {
        if (_loopCo != null)
        {
            StopCoroutine(_loopCo);
            _loopCo = null;
        }
    }

    private IEnumerator CoTick()
    {
        float delayElapsed = 0f;
        float delayDur = Mathf.Max(0f, appearDelaySeconds);
        float fadeElapsed = 0f;
        float fadeDur = Mathf.Max(0f, fadeInSeconds);
        AnimationCurve fadeCurve = fadeInCurve != null && fadeInCurve.length > 0
            ? fadeInCurve
            : AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        _inAppearDelay = delayDur > 0.0001f;
        if (_inAppearDelay)
            _globalAlpha = 0f;

        while (_playing)
        {
            float dt = Time.unscaledDeltaTime;

            if (_inAppearDelay)
            {
                delayElapsed += dt;
                _globalAlpha = 0f;
                if (delayElapsed >= delayDur)
                    _inAppearDelay = false;
            }
            else if (fadeDur <= 0.0001f)
            {
                _globalAlpha = 1f;
            }
            else if (_globalAlpha < 0.999f)
            {
                fadeElapsed += dt;
                float u = Mathf.Clamp01(fadeElapsed / fadeDur);
                _globalAlpha = Mathf.Clamp01(fadeCurve.Evaluate(u));
            }
            else
            {
                _globalAlpha = 1f;
            }

            ApplyCoreAlpha();
            TickRings(dt);
            yield return null;
        }

        _loopCo = null;
    }

    private void SpawnRing()
    {
        EnsureVisuals();
        Transform ring = CreateSquareRing($"PulseRing_{_activeRings.Count}");
        float start = Mathf.Max(0.01f, ringStartWorldSize);
        float thick = Mathf.Max(0.01f, ringLineThickness);
        ApplySquareSize(ring, start, thick);
        SetRingAlpha(ring, _globalAlpha);

        _activeRings.Add(new ActiveRing
        {
            root = ring,
            age = 0f,
            duration = Mathf.Max(0.05f, ringExpandSeconds),
        });
    }

    private void TickRings(float dt)
    {
        AnimationCurve curve = expandCurve != null && expandCurve.length > 0
            ? expandCurve
            : AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        float start = Mathf.Max(0.01f, ringStartWorldSize);
        float end = Mathf.Max(start, ringEndWorldSize);
        float thick = Mathf.Max(0.01f, ringLineThickness);
        float fadeStart = Mathf.Clamp01(fadeStartProgress);

        for (int i = _activeRings.Count - 1; i >= 0; i--)
        {
            ActiveRing ring = _activeRings[i];
            if (ring.root == null)
            {
                _activeRings.RemoveAt(i);
                continue;
            }

            ring.age += dt;
            float u = Mathf.Clamp01(ring.age / Mathf.Max(0.05f, ring.duration));
            float w = Mathf.Clamp01(curve.Evaluate(u));
            float size = Mathf.LerpUnclamped(start, end, w);
            ApplySquareSize(ring.root, size, thick);

            float alpha = 1f;
            if (fadeStart < 0.999f && u >= fadeStart)
                alpha = Mathf.InverseLerp(1f, fadeStart, u);
            SetRingAlpha(ring.root, alpha * _globalAlpha);

            if (u >= 1f)
            {
                Destroy(ring.root.gameObject);
                _activeRings.RemoveAt(i);
            }
            else
            {
                _activeRings[i] = ring;
            }
        }
    }

    /// <summary>创建中心方块/贴图但保持隐藏，供 Unity 闪屏期间预加载。</summary>
    public void PreloadHidden()
    {
        EnsureVisuals();
        ConcealUntilPlay();
    }

    private void ClearRings()
    {
        for (int i = 0; i < _activeRings.Count; i++)
        {
            if (_activeRings[i].root != null)
            {
                HideRenderersImmediate(_activeRings[i].root);
                Destroy(_activeRings[i].root.gameObject);
            }
        }

        _activeRings.Clear();
        if (_ringsRoot == null)
            return;

        HideRenderersImmediate(_ringsRoot);
        for (int i = _ringsRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = _ringsRoot.GetChild(i);
            HideRenderersImmediate(child);
            Destroy(child.gameObject);
        }
    }

    private void EnsureVisuals()
    {
        if (_ringsRoot == null)
        {
            Transform existing = transform.Find("PulseRings");
            if (existing != null)
                _ringsRoot = existing;
            else
            {
                var go = new GameObject("PulseRings");
                go.transform.SetParent(transform, false);
                _ringsRoot = go.transform;
            }
        }

        if (_core == null)
        {
            Transform existing = transform.Find("CoreSquare");
            if (existing != null)
            {
                _core = existing;
                _coreRenderer = _core.GetComponent<SpriteRenderer>();
            }
            else
            {
                var go = new GameObject("CoreSquare");
                go.transform.SetParent(transform, false);
                _core = go.transform;
                _coreRenderer = go.AddComponent<SpriteRenderer>();
            }
        }

        if (_coreRenderer == null)
            _coreRenderer = _core.GetComponent<SpriteRenderer>();
        if (_coreRenderer == null)
            _coreRenderer = _core.gameObject.AddComponent<SpriteRenderer>();

        _coreRenderer.sprite = GetPixelSprite();
        _coreRenderer.sortingOrder = coreSortingOrder;
        ApplyCoreSize();
        if (!_playing)
        {
            _globalAlpha = 0f;
            _coreRenderer.enabled = false;
        }

        ApplyCoreAlpha();
    }

    /// <summary>Play 之前隐藏中心方块与外扩圈，避免开屏资源未就绪时先闪边框。</summary>
    private void ConcealUntilPlay()
    {
        EnsureVisuals();
        _globalAlpha = 0f;
        ApplyCoreAlpha();
        if (_coreRenderer != null)
            _coreRenderer.enabled = false;
        if (_core != null)
            _core.gameObject.SetActive(false);
        HideRenderersImmediate(transform);
        ClearRings();
        if (_ringsRoot != null)
            _ringsRoot.gameObject.SetActive(false);
    }

    private static void HideRenderersImmediate(Transform root)
    {
        if (root == null)
            return;

        SpriteRenderer[] renderers = root.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                Color c = renderers[i].color;
                c.a = 0f;
                renderers[i].color = c;
                renderers[i].enabled = false;
            }
        }
    }

    private void ApplyCoreSize()
    {
        if (_core == null || _coreRenderer == null)
            return;

        Sprite sprite = _coreRenderer.sprite;
        float spriteSize = 1f;
        if (sprite != null)
        {
            Vector3 b = sprite.bounds.size;
            spriteSize = Mathf.Max(b.x, b.y, 1e-4f);
        }

        float side = Mathf.Max(0.01f, coreWorldSize);
        float uniform = side / spriteSize;
        _core.localScale = new Vector3(uniform, uniform, 1f);
        _core.localPosition = Vector3.zero;
    }

    private void ApplyCoreAlpha()
    {
        if (_coreRenderer == null)
            return;
        Color c = coreColor;
        c.a = coreColor.a * Mathf.Clamp01(_globalAlpha);
        _coreRenderer.color = c;
    }

    private Transform CreateSquareRing(string name)
    {
        var root = new GameObject(name);
        root.transform.SetParent(_ringsRoot, false);
        CreateEdge(root.transform, "Top");
        CreateEdge(root.transform, "Bottom");
        CreateEdge(root.transform, "Left");
        CreateEdge(root.transform, "Right");
        return root.transform;
    }

    private void CreateEdge(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetPixelSprite();
        sr.color = ringColor;
        sr.sortingOrder = ringSortingOrder;
    }

    private static void ApplySquareSize(Transform ringRoot, float worldSide, float lineThickness)
    {
        if (ringRoot == null)
            return;

        float side = Mathf.Max(0.01f, worldSide);
        float thick = Mathf.Max(0.01f, lineThickness);
        Transform top = ringRoot.Find("Top");
        Transform bottom = ringRoot.Find("Bottom");
        Transform left = ringRoot.Find("Left");
        Transform right = ringRoot.Find("Right");

        if (top != null)
        {
            top.localPosition = new Vector3(0f, side * 0.5f, 0f);
            top.localScale = new Vector3(side, thick, 1f);
        }

        if (bottom != null)
        {
            bottom.localPosition = new Vector3(0f, -side * 0.5f, 0f);
            bottom.localScale = new Vector3(side, thick, 1f);
        }

        if (left != null)
        {
            left.localPosition = new Vector3(-side * 0.5f, 0f, 0f);
            left.localScale = new Vector3(thick, side, 1f);
        }

        if (right != null)
        {
            right.localPosition = new Vector3(side * 0.5f, 0f, 0f);
            right.localScale = new Vector3(thick, side, 1f);
        }
    }

    private void SetRingAlpha(Transform ringRoot, float alpha)
    {
        if (ringRoot == null)
            return;

        Color c = ringColor;
        c.a = Mathf.Clamp01(alpha) * ringColor.a;
        for (int i = 0; i < ringRoot.childCount; i++)
        {
            var sr = ringRoot.GetChild(i).GetComponent<SpriteRenderer>();
            if (sr != null)
                sr.color = c;
        }
    }

    private static Sprite GetPixelSprite()
    {
        if (_pixelSprite != null)
            return _pixelSprite;

        Texture2D tex = Texture2D.whiteTexture;
        _pixelSprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f),
            tex.width);
        _pixelSprite.name = "SplashContinuousSquarePixel";
        return _pixelSprite;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (coreWorldSize < 0.01f)
            coreWorldSize = 0.01f;
        if (ringStartWorldSize < 0.01f)
            ringStartWorldSize = 0.01f;
        if (ringEndWorldSize < ringStartWorldSize)
            ringEndWorldSize = ringStartWorldSize;
        if (ringLineThickness < 0.01f)
            ringLineThickness = 0.01f;
        if (ringExpandSeconds < 0.05f)
            ringExpandSeconds = 0.05f;
        if (appearDelaySeconds < 0f)
            appearDelaySeconds = 0f;
        if (fadeInSeconds < 0f)
            fadeInSeconds = 0f;
        if (expandCurve == null || expandCurve.length == 0)
            expandCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        if (fadeInCurve == null || fadeInCurve.length == 0)
            fadeInCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        if (!Application.isPlaying && _coreRenderer != null)
            ApplyCoreSize();
    }
#endif
}
