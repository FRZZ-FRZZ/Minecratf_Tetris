using System.Collections;
using UnityEngine;

/// <summary>
/// 开屏落地冲击：3 个大小不同的方形圈曲速扩大，并带动屏幕颤抖。
/// 播放时驱动方形剪贴蒙版，裁开开屏面板露出下层对局。
/// </summary>
[AddComponentMenu("Tetris/Splash Expanding Square Rings")]
public class SplashExpandingSquareRings : MonoBehaviour
{
    [System.Serializable]
    public class RingForceProfile
    {
        [ChineseLabel("起始边长")]
        public float startWorldSize = 0.35f;

        [ChineseLabel("结束边长")]
        public float endWorldSize = 6f;

        [ChineseLabel("线宽（世界）")]
        public float lineThickness = 0.16f;

        [ChineseLabel("扩大时长(秒)")]
        public float expandSeconds = 0.55f;

        [ChineseLabel("相对首环延迟(秒)")]
        public float delaySeconds;

        [ChineseLabel("出现时颤抖强度")]
        [Tooltip("该环出现瞬间叠到屏幕颤抖的强度倍率")]
        public float shakePunch = 1f;
    }

    [Header("环（力量层次）")]
    [ChineseLabel("三环配置")]
    [Tooltip("由内到外：小而厚/快 → 中 → 大而薄/慢，表现落地冲击层")]
    [SerializeField] private RingForceProfile[] rings =
    {
        new RingForceProfile
        {
            startWorldSize = 0.25f,
            endWorldSize = 4.5f,
            lineThickness = 0.22f,
            expandSeconds = 0.42f,
            delaySeconds = 0f,
            shakePunch = 0.7f
        },
        new RingForceProfile
        {
            startWorldSize = 0.45f,
            endWorldSize = 8.5f,
            lineThickness = 0.14f,
            expandSeconds = 0.58f,
            delaySeconds = 0.06f,
            shakePunch = 0.4f
        },
        new RingForceProfile
        {
            startWorldSize = 0.7f,
            endWorldSize = 14f,
            lineThickness = 0.08f,
            expandSeconds = 0.78f,
            delaySeconds = 0.14f,
            shakePunch = 0.22f
        },
    };

    [ChineseLabel("颜色")]
    [SerializeField] private Color color = Color.white;

    [ChineseLabel("排序层级")]
    [SerializeField] private int sortingOrder = 510;

    [ChineseLabel("冲击波大小倍率")]
    [Tooltip("同时放大三环起始/结束边长与剪贴洞")]
    [SerializeField, Min(0.01f)] private float shockwaveSizeScale = 1f;

    public float ShockwaveSizeScale
    {
        get => Mathf.Max(0.01f, shockwaveSizeScale);
        set => shockwaveSizeScale = Mathf.Max(0.01f, value);
    }

    [ChineseLabel("开屏面板")]
    [Tooltip("可空：自动在父级/场景中查找")]
    [SerializeField] private SplashOpeningPanel openingPanel;

    [ChineseLabel("剪贴排序起点")]
    [Tooltip("须 ≥401（成就墙前排序为 400），且不高于遮挡排序")]
    [SerializeField] private int clipMaskBackOrder = 449;

    [ChineseLabel("剪贴排序终点")]
    [Tooltip("应不低于开屏标题排序")]
    [SerializeField] private int clipMaskFrontOrder = 600;

    [ChineseLabel("扩大曲线")]
    [Tooltip("横轴时间 0→1，纵轴进度 0→1")]
    [SerializeField] private AnimationCurve expandCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 2.2f),
        new Keyframe(0.2f, 0.35f, 1.2f, 1.2f),
        new Keyframe(1f, 1f, 0.2f, 0f));

    [Header("屏幕颤抖")]
    [ChineseLabel("启用颤抖")]
    [SerializeField] private bool enableScreenShake = true;

    [ChineseLabel("颤抖摄像机（可空=Main）")]
    [SerializeField] private Camera shakeCamera;

    [ChineseLabel("基础振幅")]
    [SerializeField, Min(0f)] private float shakeAmplitude = 0.055f;

    [ChineseLabel("颤抖时长(秒)")]
    [SerializeField, Min(0.01f)] private float shakeSeconds = 0.38f;

    [ChineseLabel("颤抖频率")]
    [SerializeField, Min(1f)] private float shakeFrequency = 24f;

    [ChineseLabel("颤抖衰减曲线")]
    [Tooltip("横轴时间 0→1，纵轴振幅 1→0")]
    [SerializeField] private AnimationCurve shakeDecay = new AnimationCurve(
        new Keyframe(0f, 1f, 0f, -0.5f),
        new Keyframe(0.35f, 0.45f, -1.2f, -1.2f),
        new Keyframe(1f, 0f, -0.2f, 0f));

    [Header("方形粒子")]
    [ChineseLabel("启用粒子")]
    [SerializeField] private bool enableSquareParticles = true;

    [ChineseLabel("每环爆发数量")]
    [SerializeField, Min(0)] private int particlesPerRingBurst = 10;

    [ChineseLabel("扩大中每秒追加")]
    [SerializeField, Min(0f)] private float particlesPerSecond = 14f;

    [ChineseLabel("粒子最小边长")]
    [SerializeField, Min(0.01f)] private float particleMinSize = 0.08f;

    [ChineseLabel("粒子最大边长")]
    [SerializeField, Min(0.01f)] private float particleMaxSize = 0.28f;

    [ChineseLabel("粒子寿命(秒)")]
    [SerializeField, Min(0.05f)] private float particleLifetime = 0.45f;

    [ChineseLabel("外甩速度")]
    [SerializeField, Min(0f)] private float particleOutwardSpeed = 3.2f;

    [ChineseLabel("随机速度抖动")]
    [SerializeField, Min(0f)] private float particleSpeedJitter = 1.4f;

    [ChineseLabel("粒子颜色")]
    [SerializeField] private Color particleColor = Color.white;

    [ChineseLabel("粒子排序偏移")]
    [SerializeField] private int particleSortingOffset = 1;

    private static Sprite _pixelSprite;
    private Coroutine _playCo;
    private Coroutine _shakeCo;
    private bool _playing;
    private Transform _ringsRoot;
    private Transform _particlesRoot;
    private SpriteMask _revealMask;
    private Transform _revealMaskTransform;
    private bool _clippingPanel;
    private float _shakeIntensity = 1f;
    private int _shakeId;
    private Vector3 _shakeRestPos;
    private bool _hasShakeRest;
    private bool _cameraReleasedForGameplay;
    private readonly System.Collections.Generic.List<SquareParticle> _particles =
        new System.Collections.Generic.List<SquareParticle>(64);

    private struct SquareParticle
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public Vector3 velocity;
        public float life;
        public float maxLife;
        public float startSize;
    }

    public bool IsPlaying => _playing;

    public float TotalDuration
    {
        get
        {
            RingForceProfile[] list = GetRings();
            float maxEnd = 0f;
            for (int i = 0; i < list.Length; i++)
            {
                RingForceProfile r = list[i];
                if (r == null)
                    continue;
                maxEnd = Mathf.Max(maxEnd, Mathf.Max(0f, r.delaySeconds) + Mathf.Max(0.01f, r.expandSeconds));
            }

            return Mathf.Max(0.01f, maxEnd);
        }
    }

    /// <summary>在世界坐标播放冲击圈 + 屏幕颤抖。</summary>
    public void PlayAt(Vector3 worldPosition, Camera camera = null)
    {
        Stop();
        _cameraReleasedForGameplay = false;
        if (camera != null)
            shakeCamera = camera;

        gameObject.SetActive(true);
        EnsureRoot();
        if (_ringsRoot != null && !_ringsRoot.gameObject.activeSelf)
            _ringsRoot.gameObject.SetActive(true);
        _ringsRoot.position = new Vector3(worldPosition.x, worldPosition.y, worldPosition.z);
        BeginPanelRevealClip();
        _playCo = StartCoroutine(CoPlay());
    }

    /// <summary>预创建根节点与像素贴图，不播放。</summary>
    public void Preload()
    {
        EnsureRoot();
        EnsureRevealMask();
        if (_ringsRoot != null)
            _ringsRoot.gameObject.SetActive(false);
        Stop();
    }

    public void Stop()
    {
        if (_playCo != null)
        {
            StopCoroutine(_playCo);
            _playCo = null;
        }

        StopShakeImmediate(restore: true);
        _playing = false;
        EndPanelRevealClip();
        ClearRings();
        ClearParticles();
        HideRevealMask();
    }

    /// <summary>进入游戏时调用：停止屏幕颤抖并交还摄像机，圈与粒子继续播。</summary>
    public void ReleaseCameraShake()
    {
        _cameraReleasedForGameplay = true;
        StopShakeImmediate(restore: true);
    }

    public IEnumerator WaitUntilFinished()
    {
        while (_playing)
            yield return null;
    }

    private RingForceProfile[] GetRings()
    {
        if (rings != null && rings.Length > 0)
            return rings;

        return new[]
        {
            new RingForceProfile { startWorldSize = 0.25f, endWorldSize = 4.5f, lineThickness = 0.22f, expandSeconds = 0.42f, delaySeconds = 0f, shakePunch = 0.7f },
            new RingForceProfile { startWorldSize = 0.45f, endWorldSize = 8.5f, lineThickness = 0.14f, expandSeconds = 0.58f, delaySeconds = 0.06f, shakePunch = 0.4f },
            new RingForceProfile { startWorldSize = 0.7f, endWorldSize = 14f, lineThickness = 0.08f, expandSeconds = 0.78f, delaySeconds = 0.14f, shakePunch = 0.22f },
        };
    }

    private IEnumerator CoPlay()
    {
        _playing = true;
        ClearRings();
        ClearParticles();
        EnsureParticlesRoot();
        EnsureRevealMask();

        RingForceProfile[] list = GetRings();
        int count = list.Length;
        AnimationCurve curve = expandCurve != null && expandCurve.length > 0
            ? expandCurve
            : AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        float sizeScale = Mathf.Max(0.01f, shockwaveSizeScale);

        var ringRoots = new Transform[count];
        var started = new bool[count];
        var currentSizes = new float[count];
        float spawnCarry = 0f;

        for (int i = 0; i < count; i++)
        {
            ringRoots[i] = CreateSquareRing($"Ring_{i}", list[i]);
            float start = list[i] != null ? list[i].startWorldSize : 0.4f;
            currentSizes[i] = Mathf.Max(0.01f, start) * sizeScale;
            if (ringRoots[i] != null && list[i] != null)
                ApplySquareSize(ringRoots[i], currentSizes[i], Mathf.Max(0.01f, list[i].lineThickness));
        }

        float total = TotalDuration;
        float elapsed = 0f;
        UpdateRevealMaskSize(0.01f);

        if (count > 0 && list[0] != null)
            PunchShake(list[0].shakePunch);

        while (elapsed < total)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;

            float largestActive = 0f;
            for (int i = 0; i < count; i++)
            {
                RingForceProfile profile = list[i];
                if (profile == null || ringRoots[i] == null)
                    continue;

                float localT = elapsed - Mathf.Max(0f, profile.delaySeconds);
                if (localT < 0f)
                {
                    SetRingVisible(ringRoots[i], false);
                    continue;
                }

                if (!started[i])
                {
                    started[i] = true;
                    if (i > 0)
                        PunchShake(profile.shakePunch);
                    BurstParticlesInsideSquare(
                        Mathf.Max(0.01f, profile.startWorldSize) * sizeScale,
                        particlesPerRingBurst);
                }

                SetRingVisible(ringRoots[i], true);
                float dur = Mathf.Max(0.01f, profile.expandSeconds);
                float u = Mathf.Clamp01(localT / dur);
                float w = Mathf.Clamp01(curve.Evaluate(u));
                float size = Mathf.LerpUnclamped(
                    Mathf.Max(0.01f, profile.startWorldSize) * sizeScale,
                    Mathf.Max(0.01f, profile.endWorldSize) * sizeScale,
                    w);
                currentSizes[i] = size;
                largestActive = Mathf.Max(largestActive, size);
                ApplySquareSize(ringRoots[i], size, Mathf.Max(0.01f, profile.lineThickness));

                float alpha = u >= 0.72f ? Mathf.InverseLerp(1f, 0.72f, u) : 1f;
                SetRingAlpha(ringRoots[i], alpha);
            }

            UpdateRevealMaskSize(largestActive);

            if (enableSquareParticles && largestActive > 0.01f && particlesPerSecond > 0f)
            {
                spawnCarry += particlesPerSecond * dt;
                int toSpawn = Mathf.FloorToInt(spawnCarry);
                if (toSpawn > 0)
                {
                    spawnCarry -= toSpawn;
                    BurstParticlesInsideSquare(largestActive, toSpawn);
                }
            }

            TickParticles(dt);
            yield return null;
        }

        // 收尾：粒子再飞一会儿
        float particleTail = Mathf.Max(0.05f, particleLifetime);
        float tailElapsed = 0f;
        while (tailElapsed < particleTail && _particles.Count > 0)
        {
            float dt = Time.unscaledDeltaTime;
            tailElapsed += dt;
            TickParticles(dt);
            yield return null;
        }

        ClearRings();
        ClearParticles();
        // 剪贴洞保持最大，直到 Stop / 关闭开屏，避免遮挡回盖对局

        float shakeWait = 0f;
        while (_shakeCo != null && shakeWait < shakeSeconds + 0.05f)
        {
            shakeWait += Time.unscaledDeltaTime;
            yield return null;
        }

        StopShakeImmediate(restore: true);
        _playing = false;
        _playCo = null;
    }

    private void PunchShake(float punch)
    {
        if (_cameraReleasedForGameplay)
            return;
        if (!enableScreenShake || punch <= 0.0001f)
            return;
        if (!EnsureShakeCamera())
            return;

        if (_shakeCo == null)
        {
            _shakeRestPos = shakeCamera.transform.position;
            _hasShakeRest = true;
            _shakeIntensity = Mathf.Max(0.01f, punch);
        }
        else
        {
            _shakeIntensity = Mathf.Min(_shakeIntensity + punch * 0.45f, 2f);
            _shakeId++;
            StopCoroutine(_shakeCo);
            _shakeCo = null;
            if (_hasShakeRest)
                shakeCamera.transform.position = _shakeRestPos;
        }

        int id = ++_shakeId;
        _shakeCo = StartCoroutine(CoShake(id));
    }

    private IEnumerator CoShake(int id)
    {
        if (!EnsureShakeCamera())
        {
            _shakeCo = null;
            yield break;
        }

        Transform t = shakeCamera.transform;
        if (!_hasShakeRest)
        {
            _shakeRestPos = t.position;
            _hasShakeRest = true;
        }

        float dur = Mathf.Max(0.01f, shakeSeconds);
        float amp = Mathf.Max(0f, shakeAmplitude) * _shakeIntensity;
        float freq = Mathf.Max(1f, shakeFrequency);
        AnimationCurve decay = shakeDecay != null && shakeDecay.length > 0
            ? shakeDecay
            : AnimationCurve.Linear(0f, 1f, 1f, 0f);

        float elapsed = 0f;
        while (elapsed < dur)
        {
            if (id != _shakeId)
                yield break;

            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            float falloff = Mathf.Clamp01(decay.Evaluate(u));
            float wobble = Mathf.Sin(elapsed * freq * Mathf.PI * 2f);
            float wobble2 = Mathf.Sin(elapsed * freq * 1.73f * Mathf.PI * 2f + 1.1f);
            Vector3 offset = new Vector3(wobble, wobble2 * 0.85f, 0f) * (amp * falloff);
            t.position = _shakeRestPos + offset;
            yield return null;
        }

        if (id == _shakeId)
        {
            t.position = _shakeRestPos;
            _shakeCo = null;
            _shakeIntensity = 1f;
        }
    }

    private void StopShakeImmediate(bool restore)
    {
        if (_shakeCo != null)
        {
            StopCoroutine(_shakeCo);
            _shakeCo = null;
        }

        _shakeId++;
        if (restore && _hasShakeRest && shakeCamera != null)
            shakeCamera.transform.position = _shakeRestPos;
        _hasShakeRest = false;
        _shakeIntensity = 1f;
    }

    private bool EnsureShakeCamera()
    {
        if (shakeCamera != null)
            return true;
        shakeCamera = Camera.main;
        return shakeCamera != null;
    }

    private void EnsureRoot()
    {
        if (_ringsRoot != null)
            return;
        var go = new GameObject("SquareRings");
        go.transform.SetParent(transform, false);
        _ringsRoot = go.transform;
    }

    private void EnsureRevealMask()
    {
        if (_revealMask != null && _revealMaskTransform != null)
            return;

        Transform existing = transform.Find("RevealMask");
        GameObject maskGo;
        if (existing != null)
        {
            maskGo = existing.gameObject;
        }
        else
        {
            maskGo = new GameObject("RevealMask");
            maskGo.transform.SetParent(transform, false);
        }

        _revealMaskTransform = maskGo.transform;
        _revealMask = maskGo.GetComponent<SpriteMask>();
        if (_revealMask == null)
            _revealMask = maskGo.AddComponent<SpriteMask>();

        _revealMask.sprite = GetPixelSprite();
        _revealMask.alphaCutoff = 0.1f;
        _revealMask.isCustomRangeActive = true;
        _revealMask.enabled = false;
        _revealMaskTransform.localScale = new Vector3(0.01f, 0.01f, 1f);
        if (maskGo.activeSelf)
            maskGo.SetActive(false);
    }

    private void BeginPanelRevealClip()
    {
        EnsureRevealMask();
        SplashOpeningPanel panel = ResolveOpeningPanel();
        if (panel == null || _revealMask == null || _revealMaskTransform == null)
            return;

        panel.EnsureOcclusion();
        // RevealMask 只绑 Splash 排序层；此处排序区间仅覆盖开屏遮挡～标题。
        int occlusionOrder = panel.OcclusionSortingOrder;
        int back = Mathf.Min(clipMaskBackOrder, occlusionOrder - 1);
        if (back < 0)
            back = Mathf.Max(0, occlusionOrder - 1);
        int front = Mathf.Max(clipMaskFrontOrder, occlusionOrder + 150);
        if (front <= back + 1)
            front = back + 160;

        if (_ringsRoot != null)
            _revealMaskTransform.position = _ringsRoot.position;
        else
            _revealMaskTransform.position = transform.position;

        _revealMaskTransform.rotation = Quaternion.identity;
        _revealMask.enabled = true;
        if (!_revealMaskTransform.gameObject.activeSelf)
            _revealMaskTransform.gameObject.SetActive(true);

        panel.BeginShockwaveClip(_revealMask, back, front);
        _clippingPanel = true;
        UpdateRevealMaskSize(0.01f);
    }

    private void UpdateRevealMaskSize(float worldSide)
    {
        if (_revealMask == null || _revealMaskTransform == null)
            return;

        float side = Mathf.Max(0.01f, worldSide);
        Sprite sprite = _revealMask.sprite != null ? _revealMask.sprite : GetPixelSprite();
        _revealMask.sprite = sprite;
        Vector3 spriteSize = sprite.bounds.size;
        float sx = spriteSize.x > 1e-4f ? side / spriteSize.x : side;
        float sy = spriteSize.y > 1e-4f ? side / spriteSize.y : side;
        _revealMaskTransform.localScale = new Vector3(sx, sy, 1f);

        if (_ringsRoot != null)
            _revealMaskTransform.position = _ringsRoot.position;

        if (_clippingPanel)
        {
            SplashOpeningPanel panel = ResolveOpeningPanel();
            if (panel != null)
                panel.UpdateShockwaveClipBounds(_revealMask.bounds);
        }
    }

    private void EndPanelRevealClip()
    {
        if (!_clippingPanel)
            return;

        SplashOpeningPanel panel = ResolveOpeningPanel();
        if (panel != null)
            panel.EndShockwaveClip();
        _clippingPanel = false;
    }

    private void HideRevealMask()
    {
        if (_revealMask != null)
            _revealMask.enabled = false;
        if (_revealMaskTransform != null && _revealMaskTransform.gameObject.activeSelf)
            _revealMaskTransform.gameObject.SetActive(false);
    }

    private SplashOpeningPanel ResolveOpeningPanel()
    {
        if (openingPanel != null)
            return openingPanel;

        openingPanel = GetComponentInParent<SplashOpeningPanel>();
        if (openingPanel != null)
            return openingPanel;

        openingPanel = FindObjectOfType<SplashOpeningPanel>();
        return openingPanel;
    }

    private void EnsureParticlesRoot()
    {
        if (_particlesRoot != null)
            return;
        EnsureRoot();
        var go = new GameObject("SquareParticles");
        go.transform.SetParent(_ringsRoot, false);
        go.transform.localPosition = Vector3.zero;
        _particlesRoot = go.transform;
    }

    private void ClearRings()
    {
        if (_ringsRoot == null)
            return;
        for (int i = _ringsRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = _ringsRoot.GetChild(i);
            if (_particlesRoot != null && child == _particlesRoot)
                continue;
            Destroy(child.gameObject);
        }
    }

    private void ClearParticles()
    {
        for (int i = 0; i < _particles.Count; i++)
        {
            if (_particles[i].transform != null)
                Destroy(_particles[i].transform.gameObject);
        }

        _particles.Clear();
        if (_particlesRoot != null)
        {
            for (int i = _particlesRoot.childCount - 1; i >= 0; i--)
                Destroy(_particlesRoot.GetChild(i).gameObject);
        }
    }

    private void BurstParticlesInsideSquare(float squareSide, int count)
    {
        if (!enableSquareParticles || count <= 0)
            return;

        EnsureParticlesRoot();
        float half = Mathf.Max(0.05f, squareSide) * 0.5f;
        // 稍微内收，保证在圈内
        float inner = half * 0.82f;
        int sorting = sortingOrder + particleSortingOffset;

        for (int i = 0; i < count; i++)
        {
            float x = Random.Range(-inner, inner);
            float y = Random.Range(-inner, inner);
            // 偶尔贴边内侧，增强碎屑感
            if (Random.value < 0.35f)
            {
                if (Random.value < 0.5f)
                    x = Random.value < 0.5f ? -inner : inner;
                else
                    y = Random.value < 0.5f ? -inner : inner;
            }

            float size = Random.Range(
                Mathf.Min(particleMinSize, particleMaxSize),
                Mathf.Max(particleMinSize, particleMaxSize));

            var go = new GameObject("SqParticle");
            go.transform.SetParent(_particlesRoot, false);
            go.transform.localPosition = new Vector3(x, y, 0f);

            float spriteSize = 1f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetPixelSprite();
            sr.color = particleColor;
            sr.sortingOrder = sorting;
            if (sr.sprite != null)
            {
                Vector3 b = sr.sprite.bounds.size;
                spriteSize = Mathf.Max(b.x, b.y, 1e-4f);
            }

            float uniform = size / spriteSize;
            go.transform.localScale = new Vector3(uniform, uniform, 1f);

            Vector2 dir = new Vector2(x, y);
            if (dir.sqrMagnitude < 0.0001f)
                dir = Random.insideUnitCircle;
            dir.Normalize();
            float speed = particleOutwardSpeed + Random.Range(-particleSpeedJitter, particleSpeedJitter);
            speed = Mathf.Max(0f, speed);

            var p = new SquareParticle
            {
                transform = go.transform,
                renderer = sr,
                velocity = new Vector3(dir.x, dir.y, 0f) * speed,
                life = 0f,
                maxLife = Mathf.Max(0.05f, particleLifetime) * Random.Range(0.75f, 1.15f),
                startSize = uniform,
            };
            _particles.Add(p);
        }
    }

    private void TickParticles(float dt)
    {
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            SquareParticle p = _particles[i];
            if (p.transform == null)
            {
                _particles.RemoveAt(i);
                continue;
            }

            p.life += dt;
            float u = Mathf.Clamp01(p.life / Mathf.Max(0.05f, p.maxLife));
            p.transform.localPosition += p.velocity * dt;
            // 轻微减速
            p.velocity *= 1f - Mathf.Clamp01(dt * 1.8f);

            float scaleMul = Mathf.Lerp(1f, 0.15f, u);
            float s = p.startSize * scaleMul;
            p.transform.localScale = new Vector3(s, s, 1f);

            if (p.renderer != null)
            {
                Color c = particleColor;
                c.a = particleColor.a * (1f - u);
                p.renderer.color = c;
            }

            if (u >= 1f)
            {
                Destroy(p.transform.gameObject);
                _particles.RemoveAt(i);
            }
            else
            {
                _particles[i] = p;
            }
        }
    }

    private Transform CreateSquareRing(string name, RingForceProfile profile)
    {
        EnsureRoot();
        var root = new GameObject(name);
        root.transform.SetParent(_ringsRoot, false);

        CreateEdge(root.transform, "Top");
        CreateEdge(root.transform, "Bottom");
        CreateEdge(root.transform, "Left");
        CreateEdge(root.transform, "Right");

        float start = profile != null ? profile.startWorldSize : 0.4f;
        float thick = profile != null ? profile.lineThickness : 0.12f;
        ApplySquareSize(root.transform, start, thick);
        SetRingVisible(root.transform, false);
        return root.transform;
    }

    private void CreateEdge(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetPixelSprite();
        sr.color = color;
        sr.sortingOrder = sortingOrder;
        sr.maskInteraction = SpriteMaskInteraction.None;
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

    private static void SetRingVisible(Transform ringRoot, bool visible)
    {
        if (ringRoot == null)
            return;
        if (ringRoot.gameObject.activeSelf != visible)
            ringRoot.gameObject.SetActive(visible);
    }

    private void SetRingAlpha(Transform ringRoot, float alpha)
    {
        if (ringRoot == null)
            return;
        Color c = color;
        c.a = Mathf.Clamp01(alpha) * color.a;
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
        _pixelSprite.name = "SplashSquareRingPixel";
        return _pixelSprite;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (rings == null || rings.Length == 0)
        {
            rings = new[]
            {
                new RingForceProfile { startWorldSize = 0.25f, endWorldSize = 4.5f, lineThickness = 0.22f, expandSeconds = 0.42f, delaySeconds = 0f, shakePunch = 0.7f },
                new RingForceProfile { startWorldSize = 0.45f, endWorldSize = 8.5f, lineThickness = 0.14f, expandSeconds = 0.58f, delaySeconds = 0.06f, shakePunch = 0.4f },
                new RingForceProfile { startWorldSize = 0.7f, endWorldSize = 14f, lineThickness = 0.08f, expandSeconds = 0.78f, delaySeconds = 0.14f, shakePunch = 0.22f },
            };
        }

        if (shakeAmplitude < 0f)
            shakeAmplitude = 0f;
        if (particleMinSize < 0.01f)
            particleMinSize = 0.01f;
        if (particleMaxSize < particleMinSize)
            particleMaxSize = particleMinSize;
        if (particleLifetime < 0.05f)
            particleLifetime = 0.05f;
        if (particlesPerRingBurst < 0)
            particlesPerRingBurst = 0;
        if (particlesPerSecond < 0f)
            particlesPerSecond = 0f;
        if (shakeSeconds < 0.01f)
            shakeSeconds = 0.01f;
        if (shakeFrequency < 1f)
            shakeFrequency = 1f;
        if (shockwaveSizeScale < 0.01f)
            shockwaveSizeScale = 0.01f;
        if (clipMaskBackOrder < 400)
            clipMaskBackOrder = 449;
        if (clipMaskFrontOrder < clipMaskBackOrder + 2)
            clipMaskFrontOrder = clipMaskBackOrder + 160;
        if (expandCurve == null || expandCurve.length == 0)
        {
            expandCurve = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 2.2f),
                new Keyframe(0.2f, 0.35f, 1.2f, 1.2f),
                new Keyframe(1f, 1f, 0.2f, 0f));
        }

        if (shakeDecay == null || shakeDecay.length == 0)
        {
            shakeDecay = new AnimationCurve(
                new Keyframe(0f, 1f, 0f, -0.5f),
                new Keyframe(0.35f, 0.45f, -1.2f, -1.2f),
                new Keyframe(1f, 0f, -0.2f, 0f));
        }
    }
#endif
}
