using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// 开屏白色方块：长按出现在指针位置并保持放大，松开后播放缩小（落下感）。
/// 抬起阶段有向中心凝聚的碎块；放到最大后延迟出现颤抖。
/// </summary>
[AddComponentMenu("Tetris/Splash White Block")]
public class SplashWhiteBlock : MonoBehaviour
{
    private enum Phase
    {
        None = 0,
        Lift = 1,
        Held = 2,
        Drop = 3,
    }

    private struct CoalesceShard
    {
        public Transform Root;
        public SpriteRenderer Renderer;
        public Vector3 StartLocal;
        public float StartScale;
        public float SpinDeg;
    }

    [Header("显示")]
    [ChineseLabel("方块渲染")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    [ChineseLabel("排序层级")]
    [Tooltip("应低于 Title / ProgressMeetLines，高于 EdgeRollingSquare")]
    [SerializeField] private int sortingOrder = 500;

    [ChineseLabel("基准边长")]
    [Tooltip("倍率=1 时的世界边长")]
    [FormerlySerializedAs("peakWorldSize")]
    [SerializeField, Min(0.01f)] private float baseWorldSize = 8f;

    [Header("抬起")]
    [ChineseLabel("抬起前缩放倍率")]
    [FormerlySerializedAs("startScale")]
    [SerializeField, Min(0f)] private float liftStartScale = 0.35f;

    [ChineseLabel("抬起后缩放倍率")]
    [Tooltip("按住时保持的大小（相对基准）")]
    [FormerlySerializedAs("growMultiplier")]
    [SerializeField, Min(0f)] private float liftEndScale = 1f;

    [ChineseLabel("抬起时长(秒)")]
    [FormerlySerializedAs("growSeconds")]
    [SerializeField, Min(0.01f)] private float liftSeconds = 0.35f;

    [ChineseLabel("抬起曲线")]
    [Tooltip("横轴时间 0→1，纵轴进度 0→1（抬起前→抬起后）")]
    [FormerlySerializedAs("growCurve")]
    [SerializeField] private AnimationCurve liftCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("抬起凝聚")]
    [ChineseLabel("启用向中心凝聚")]
    [SerializeField] private bool coalesceEnabled = true;

    [ChineseLabel("凝聚碎块数量")]
    [SerializeField, Min(0)] private int coalesceShardCount = 12;

    [ChineseLabel("起始散布半径(世界)")]
    [Tooltip("相对主方块中心的初始半径")]
    [SerializeField, Min(0.01f)] private float coalesceStartRadius = 3.2f;

    [ChineseLabel("碎块边长比例")]
    [Tooltip("相对主方块当前边长")]
    [SerializeField, Range(0.05f, 0.6f)] private float coalesceShardSizeRatio = 0.18f;

    [ChineseLabel("凝聚时长(秒)")]
    [Tooltip("碎块向中心收拢的时长；可与抬起时长不同")]
    [SerializeField, Min(0.01f)] private float coalesceSeconds = 0.35f;

    [ChineseLabel("凝聚曲线")]
    [SerializeField] private AnimationCurve coalesceCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("放大后颤抖")]
    [ChineseLabel("启用颤抖")]
    [SerializeField] private bool trembleEnabled = true;

    [ChineseLabel("放大后颤抖延迟(秒)")]
    [Tooltip("放到最大缩放后再过该时间开始颤抖")]
    [SerializeField, Min(0f)] private float trembleDelayAfterMaxScale = 0.5f;

    [ChineseLabel("颤抖幅度(世界)")]
    [SerializeField, Min(0f)] private float trembleAmplitude = 0.12f;

    [ChineseLabel("颤抖频率")]
    [SerializeField, Min(1f)] private float trembleFrequency = 22f;

    [Header("落下")]
    [ChineseLabel("落下后缩放倍率")]
    [Tooltip("松开缩小结束时的大小")]
    [FormerlySerializedAs("shrinkMultiplier")]
    [FormerlySerializedAs("endScale")]
    [SerializeField, Min(0f)] private float dropEndScale;

    [ChineseLabel("落下时长(秒)")]
    [FormerlySerializedAs("shrinkSeconds")]
    [SerializeField, Min(0.01f)] private float dropSeconds = 0.85f;

    [ChineseLabel("落下曲线")]
    [Tooltip("横轴时间 0→1，纵轴进度 0→1（放大→缩小）")]
    [SerializeField] private AnimationCurve dropCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0f),
        new Keyframe(0.35f, 0.12f, 0.6f, 0.6f),
        new Keyframe(1f, 1f, 1.8f, 0f));

    [ChineseLabel("落地震动强度")]
    [Tooltip("贴图缩到 0、放出冲击波时的手机震动。Android 1～255，越大越强。")]
    [SerializeField, Range(1, 255)] private int landVibrateAmplitude = 96;

    [Header("活动范围")]
    [ChineseLabel("活动范围锚点")]
    [Tooltip("空物体：世界位置为范围中心，Scale 的 X/Y 为范围宽高。范围外长按无效；拖出范围立刻坠落。未指定则不限制。")]
    [SerializeField] private Transform moveBounds;

    [ChineseLabel("编辑器绘制范围")]
    [SerializeField] private bool drawMoveBoundsGizmo = true;

    [ChineseLabel("范围线颜色")]
    [SerializeField] private Color moveBoundsGizmoColor = new Color(1f, 0.85f, 0.2f, 0.9f);

    private static Sprite _whiteSprite;
    private Coroutine _playCo;
    private bool _playing;
    private bool _holdActive;
    private Phase _phase;
    private Vector3 _holdWorldPos;
    private bool _hasHoldWorldPos;
    private Vector3 _shakeOffset;
    private Transform _coalesceRoot;
    private readonly List<CoalesceShard> _shards = new List<CoalesceShard>(16);

    public bool IsPlaying => _playing;
    public bool IsHolding => _holdActive && (_phase == Phase.Lift || _phase == Phase.Held);
    public bool IsLifting => _playing && _phase == Phase.Lift;
    public bool IsDropping => _playing && _phase == Phase.Drop;

    public bool IsGrowing => IsLifting;
    public bool IsShrinking => IsDropping;

    public float GrowDuration => LiftDuration;
    public float ShrinkDuration => DropDuration;
    public float LiftDuration => Mathf.Max(0.01f, liftSeconds);
    public float DropDuration => Mathf.Max(0.01f, dropSeconds);
    public int LandVibrateAmplitude => Mathf.Clamp(landVibrateAmplitude, 1, 255);
    public float TotalDuration => LiftDuration + DropDuration;

    /// <summary>抬升视野权重：抬起 0→1，按住保持 1，落下回到 0。</summary>
    public float ViewLiftWeight => _viewLiftWeight;

    /// <summary>抬起阶段的线性时间 0→1，按住时保持 1。</summary>
    public float ViewLiftLinear01 => _viewLiftLinear01;

    /// <summary>落下阶段的线性时间 0→1。</summary>
    public float ViewDropLinear01 => _viewDropLinear01;

    private float _viewLiftWeight;
    private float _viewLiftLinear01;
    private float _viewDropLinear01;

    private void Awake()
    {
        EnsureVisual();
        HideImmediate();
    }

    /// <summary>开局隐藏，等长按再出现。</summary>
    public void HideImmediate()
    {
        StopCoroutineIfAny();
        _holdActive = false;
        _playing = false;
        _phase = Phase.None;
        _hasHoldWorldPos = false;
        _shakeOffset = Vector3.zero;
        _viewLiftWeight = 0f;
        _viewLiftLinear01 = 0f;
        _viewDropLinear01 = 0f;
        ClearCoalesceShards();
        ApplyScale(0f);
        if (spriteRenderer != null)
            spriteRenderer.enabled = false;
    }

    /// <summary>长按开始：出现在世界坐标，播抬起并保持放大。范围外直接忽略。</summary>
    public void BeginHoldAt(Vector3 worldPosition)
    {
        if (!IsInsideMoveBounds(worldPosition))
            return;

        EnsureVisual();
        StopCoroutineIfAny();
        gameObject.SetActive(true);
        SetHoldWorldPosition(worldPosition);
        if (spriteRenderer != null)
            spriteRenderer.enabled = true;
        _holdActive = true;
        _playCo = StartCoroutine(CoLiftThenHold());
    }

    /// <summary>按住期间跟随指针（保持当前 Z）。拖出活动范围则立刻坠落。</summary>
    public void UpdateHoldWorldPosition(Vector3 worldPosition)
    {
        if (!_holdActive)
            return;

        if (!IsInsideMoveBounds(worldPosition))
        {
            ReleaseHold();
            return;
        }

        SetHoldWorldPosition(worldPosition);
    }

    /// <summary>无范围锚点视为全域可用；有锚点时仅矩形内（含边）为真。</summary>
    public bool IsInsideMoveBounds(Vector3 worldPosition)
    {
        if (!TryGetMoveBoundsWorldRect(out float minX, out float maxX, out float minY, out float maxY))
            return true;

        return worldPosition.x >= minX && worldPosition.x <= maxX &&
               worldPosition.y >= minY && worldPosition.y <= maxY;
    }

    /// <summary>松开：结束保持，播放缩小动画。</summary>
    public void ReleaseHold()
    {
        if (!_holdActive && _phase != Phase.Lift && _phase != Phase.Held)
        {
            if (!_playing)
                PlayDropFromCurrent();
            return;
        }

        _holdActive = false;
        StopCoroutineIfAnyKeepPlayingFlag();
        ClearCoalesceShards();
        ApplyHoldWorldPosition(Vector3.zero);
        if (spriteRenderer != null)
            spriteRenderer.enabled = true;
        _playCo = StartCoroutine(CoPlayDropOnly());
    }

    /// <summary>兼容旧接口：完整抬起+落下（无按住）。</summary>
    public void Play()
    {
        EnsureVisual();
        StopCoroutineIfAny();
        gameObject.SetActive(true);
        if (spriteRenderer != null)
            spriteRenderer.enabled = true;
        _holdActive = false;
        _hasHoldWorldPos = false;
        _playCo = StartCoroutine(CoPlayFull());
    }

    public void PlayGrow() => PlayLift();
    public void PlayShrink() => PlayDrop();

    public void PlayLift()
    {
        EnsureVisual();
        StopCoroutineIfAny();
        gameObject.SetActive(true);
        if (spriteRenderer != null)
            spriteRenderer.enabled = true;
        _holdActive = true;
        if (!_hasHoldWorldPos)
            SetHoldWorldPosition(transform.position);
        _playCo = StartCoroutine(CoLiftThenHold());
    }

    public void PlayDrop()
    {
        _holdActive = false;
        EnsureVisual();
        StopCoroutineIfAny();
        ClearCoalesceShards();
        ApplyHoldWorldPosition(Vector3.zero);
        gameObject.SetActive(true);
        if (spriteRenderer != null)
            spriteRenderer.enabled = true;
        _playCo = StartCoroutine(CoPlayDropOnly());
    }

    public void Stop()
    {
        HideImmediate();
        ApplyScale(dropEndScale);
    }

    public IEnumerator WaitUntilFinished()
    {
        while (_playing || _holdActive)
            yield return null;
    }

    /// <summary>等待缩小段结束（按住期间不会结束）。</summary>
    public IEnumerator WaitUntilDropFinished()
    {
        while (_playing && _phase != Phase.None)
        {
            if (_phase == Phase.Drop || (!_holdActive && _phase != Phase.Lift && _phase != Phase.Held))
                break;
            yield return null;
        }

        while (_playing)
            yield return null;
    }

    private void PlayDropFromCurrent()
    {
        EnsureVisual();
        StopCoroutineIfAny();
        ClearCoalesceShards();
        ApplyHoldWorldPosition(Vector3.zero);
        gameObject.SetActive(true);
        if (spriteRenderer != null)
            spriteRenderer.enabled = true;
        _playCo = StartCoroutine(CoPlayDropOnly());
    }

    private IEnumerator CoPlayFull()
    {
        _playing = true;
        yield return CoLift();
        yield return CoDrop();
        _playing = false;
        _phase = Phase.None;
        _playCo = null;
    }

    private IEnumerator CoLiftThenHold()
    {
        _playing = true;
        yield return CoLift();
        if (!_holdActive)
        {
            ClearCoalesceShards();
            ApplyHoldWorldPosition(Vector3.zero);
            yield return CoDrop();
            _playing = false;
            _phase = Phase.None;
            _playCo = null;
            yield break;
        }

        _phase = Phase.Held;
        ApplyScale(liftEndScale);
        ClearCoalesceShards();
        yield return CoTrembleWhileHeld();

        ClearCoalesceShards();
        ApplyHoldWorldPosition(Vector3.zero);
        yield return CoDrop();
        _playing = false;
        _phase = Phase.None;
        _playCo = null;
    }

    private IEnumerator CoPlayDropOnly()
    {
        _playing = true;
        yield return CoDrop();
        _playing = false;
        _phase = Phase.None;
        _playCo = null;
        if (spriteRenderer != null && dropEndScale <= 0.0001f)
            spriteRenderer.enabled = false;
    }

    private IEnumerator CoLift()
    {
        _phase = Phase.Lift;
        float fromScale = Mathf.Max(0f, liftStartScale);
        float toScale = Mathf.Max(0f, liftEndScale);
        float dur = LiftDuration;
        AnimationCurve curve = liftCurve != null && liftCurve.length > 0
            ? liftCurve
            : AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        AnimationCurve coalesce = coalesceCurve != null && coalesceCurve.length > 0
            ? coalesceCurve
            : AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        float coalesceDur = Mathf.Max(0.01f, coalesceSeconds);

        SpawnCoalesceShards();

        float elapsed = 0f;
        bool coalesceCleared = false;
        ApplyScale(fromScale);
        _viewLiftLinear01 = 0f;
        TickCoalesce(0f, coalesce);
        while (elapsed < dur)
        {
            if (!_holdActive && _phase == Phase.Lift)
            {
                ClearCoalesceShards();
                yield break;
            }

            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            float w = Mathf.Clamp01(curve.Evaluate(u));
            ApplyScale(Mathf.LerpUnclamped(fromScale, toScale, w));
            _viewLiftLinear01 = u;
            _viewLiftWeight = w;

            if (!coalesceCleared)
            {
                float cu = Mathf.Clamp01(elapsed / coalesceDur);
                TickCoalesce(cu, coalesce);
                if (cu >= 1f)
                {
                    ClearCoalesceShards();
                    coalesceCleared = true;
                }
            }

            yield return null;
        }

        ApplyScale(toScale);
        _viewLiftLinear01 = 1f;
        _viewLiftWeight = 1f;
        if (!coalesceCleared)
        {
            TickCoalesce(1f, coalesce);
            ClearCoalesceShards();
        }
    }

    /// <summary>放到最大后延迟，再开始颤抖，直到松开。</summary>
    private IEnumerator CoTrembleWhileHeld()
    {
        ApplyHoldWorldPosition(Vector3.zero);

        float delay = Mathf.Max(0f, trembleDelayAfterMaxScale);
        float waited = 0f;
        while (_holdActive && waited < delay)
        {
            waited += Time.unscaledDeltaTime;
            ApplyHoldWorldPosition(Vector3.zero);
            yield return null;
        }

        if (!_holdActive || !trembleEnabled || trembleAmplitude <= 0.0001f)
        {
            while (_holdActive)
            {
                ApplyHoldWorldPosition(Vector3.zero);
                yield return null;
            }

            yield break;
        }

        float freq = Mathf.Max(1f, trembleFrequency);
        float amp = Mathf.Max(0f, trembleAmplitude);
        float t = 0f;
        while (_holdActive)
        {
            t += Time.unscaledDeltaTime;
            float ox = (Mathf.PerlinNoise(t * freq, 0.17f) * 2f - 1f) * amp;
            float oy = (Mathf.PerlinNoise(0.41f, t * freq) * 2f - 1f) * amp;
            ApplyHoldWorldPosition(new Vector3(ox, oy, 0f));
            yield return null;
        }

        ApplyHoldWorldPosition(Vector3.zero);
    }

    private IEnumerator CoDrop()
    {
        _phase = Phase.Drop;
        float fromScale = Mathf.Max(transform.localScale.x > 0f ? EstimateCurrentMultiplier() : liftEndScale, 0f);
        if (fromScale < 0.0001f)
            fromScale = Mathf.Max(0f, liftEndScale);
        float toScale = Mathf.Max(0f, dropEndScale);
        float dur = DropDuration;
        AnimationCurve curve = dropCurve != null && dropCurve.length > 0
            ? dropCurve
            : AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        float fromView = _viewLiftWeight;
        _viewDropLinear01 = 0f;

        float elapsed = 0f;
        ApplyScale(fromScale);
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            float w = Mathf.Clamp01(curve.Evaluate(u));
            ApplyScale(Mathf.LerpUnclamped(fromScale, toScale, w));
            _viewDropLinear01 = u;
            _viewLiftWeight = Mathf.Lerp(fromView, 0f, w);
            yield return null;
        }

        ApplyScale(toScale);
        _viewDropLinear01 = 1f;
        _viewLiftWeight = 0f;
    }

    private void SpawnCoalesceShards()
    {
        ClearCoalesceShards();
        if (!coalesceEnabled || coalesceShardCount <= 0)
            return;

        EnsureCoalesceRoot();
        float radius = Mathf.Max(0.01f, coalesceStartRadius);
        float sizeRatio = Mathf.Clamp(coalesceShardSizeRatio, 0.05f, 0.6f);

        for (int i = 0; i < coalesceShardCount; i++)
        {
            float ang = (i + Random.Range(0f, 0.85f)) * Mathf.PI * 2f / coalesceShardCount;
            float r = radius * Random.Range(0.55f, 1.05f);
            Vector3 start = new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, 0f);

            var go = new GameObject($"CoalesceShard_{i}");
            go.transform.SetParent(_coalesceRoot, false);
            go.transform.localPosition = start;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetWhiteSprite();
            sr.color = Color.white;
            sr.sortingOrder = sortingOrder - 1;
            sr.maskInteraction = SpriteMaskInteraction.None;

            float shardMul = sizeRatio * Random.Range(0.7f, 1.15f);
            ApplyShardScale(go.transform, shardMul);

            _shards.Add(new CoalesceShard
            {
                Root = go.transform,
                Renderer = sr,
                StartLocal = start,
                StartScale = shardMul,
                SpinDeg = Random.Range(-120f, 120f),
            });
        }
    }

    private void TickCoalesce(float liftU, AnimationCurve curve)
    {
        if (_shards.Count == 0)
            return;

        float w = Mathf.Clamp01(curve.Evaluate(Mathf.Clamp01(liftU)));
        for (int i = 0; i < _shards.Count; i++)
        {
            CoalesceShard shard = _shards[i];
            if (shard.Root == null)
                continue;

            shard.Root.localPosition = Vector3.LerpUnclamped(shard.StartLocal, Vector3.zero, w);
            float scale = Mathf.LerpUnclamped(shard.StartScale, 0.02f, w);
            ApplyShardScale(shard.Root, scale);
            shard.Root.localRotation = Quaternion.Euler(0f, 0f, shard.SpinDeg * w);

            if (shard.Renderer != null)
            {
                Color c = Color.white;
                c.a = Mathf.Lerp(1f, 0.15f, w);
                shard.Renderer.color = c;
            }
        }
    }

    private void ClearCoalesceShards()
    {
        for (int i = 0; i < _shards.Count; i++)
        {
            if (_shards[i].Root != null)
                Destroy(_shards[i].Root.gameObject);
        }

        _shards.Clear();
        if (_coalesceRoot != null)
        {
            for (int i = _coalesceRoot.childCount - 1; i >= 0; i--)
                Destroy(_coalesceRoot.GetChild(i).gameObject);
        }
    }

    private void EnsureCoalesceRoot()
    {
        if (_coalesceRoot != null)
            return;

        Transform existing = transform.Find("CoalesceShards");
        if (existing != null)
        {
            _coalesceRoot = existing;
            return;
        }

        var go = new GameObject("CoalesceShards");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        _coalesceRoot = go.transform;
    }

    private void ApplyShardScale(Transform shard, float scaleMultiplier)
    {
        if (shard == null)
            return;

        float size = Mathf.Max(0.01f, baseWorldSize);
        float s = Mathf.Max(0f, scaleMultiplier) * size;
        float spriteSize = 1f;
        if (_whiteSprite != null)
        {
            Vector3 b = _whiteSprite.bounds.size;
            spriteSize = Mathf.Max(b.x, b.y, 1e-4f);
        }

        // 碎块挂在主方块下，要抵消父级缩放，使世界边长接近目标
        float parentUniform = Mathf.Max(1e-4f, Mathf.Abs(transform.localScale.x));
        float uniform = (s / spriteSize) / parentUniform;
        shard.localScale = new Vector3(uniform, uniform, 1f);
    }

    private float EstimateCurrentMultiplier()
    {
        float size = Mathf.Max(0.01f, baseWorldSize);
        float spriteSize = 1f;
        if (spriteRenderer != null && spriteRenderer.sprite != null)
        {
            Vector3 b = spriteRenderer.sprite.bounds.size;
            spriteSize = Mathf.Max(b.x, b.y, 1e-4f);
        }

        float world = Mathf.Abs(transform.localScale.x) * spriteSize;
        return world / size;
    }

    private void SetHoldWorldPosition(Vector3 worldPosition)
    {
        Vector3 p = worldPosition;
        p.z = transform.position.z;
        _holdWorldPos = p;
        _hasHoldWorldPos = true;
        // 保留当前颤抖偏移，避免与指针跟随在同一帧互相覆盖
        ApplyHoldWorldPosition(_shakeOffset);
    }

    private void ApplyHoldWorldPosition(Vector3 shakeOffset)
    {
        _shakeOffset = shakeOffset;
        if (!_hasHoldWorldPos)
            return;
        transform.position = _holdWorldPos + _shakeOffset;
    }

    private bool TryGetMoveBoundsWorldRect(
        out float minX,
        out float maxX,
        out float minY,
        out float maxY)
    {
        minX = maxX = minY = maxY = 0f;
        if (moveBounds == null)
            return false;

        Vector3 c = moveBounds.position;
        float halfW = Mathf.Abs(moveBounds.lossyScale.x) * 0.5f;
        float halfH = Mathf.Abs(moveBounds.lossyScale.y) * 0.5f;
        minX = c.x - halfW;
        maxX = c.x + halfW;
        minY = c.y - halfH;
        maxY = c.y + halfH;
        return true;
    }

    private void ApplyScale(float scaleMultiplier)
    {
        float size = Mathf.Max(0.01f, baseWorldSize);
        float s = Mathf.Max(0f, scaleMultiplier) * size;

        float spriteSize = 1f;
        if (spriteRenderer != null && spriteRenderer.sprite != null)
        {
            Vector3 b = spriteRenderer.sprite.bounds.size;
            spriteSize = Mathf.Max(b.x, b.y, 1e-4f);
        }

        float uniform = s / spriteSize;
        transform.localScale = new Vector3(uniform, uniform, 1f);
    }

    private void StopCoroutineIfAny()
    {
        if (_playCo != null)
        {
            StopCoroutine(_playCo);
            _playCo = null;
        }

        _playing = false;
        _phase = Phase.None;
        ClearCoalesceShards();
    }

    private void StopCoroutineIfAnyKeepPlayingFlag()
    {
        if (_playCo != null)
        {
            StopCoroutine(_playCo);
            _playCo = null;
        }
    }

    private void EnsureVisual()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
            spriteRenderer = gameObject.AddComponent<SpriteRenderer>();

        if (spriteRenderer.sprite == null)
            spriteRenderer.sprite = GetWhiteSprite();

        spriteRenderer.color = Color.white;
        spriteRenderer.sortingOrder = sortingOrder;
        spriteRenderer.maskInteraction = SpriteMaskInteraction.None;
        EnsureCoalesceRoot();
    }

    private static Sprite GetWhiteSprite()
    {
        if (_whiteSprite != null)
            return _whiteSprite;

        Texture2D tex = Texture2D.whiteTexture;
        _whiteSprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f),
            tex.width);
        _whiteSprite.name = "SplashWhiteBlockSprite";
        return _whiteSprite;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (liftSeconds < 0.01f)
            liftSeconds = 0.01f;
        if (dropSeconds < 0.01f)
            dropSeconds = 0.01f;
        if (baseWorldSize < 0.01f)
            baseWorldSize = 0.01f;
        if (liftStartScale < 0f)
            liftStartScale = 0f;
        if (liftEndScale < 0f)
            liftEndScale = 0f;
        if (dropEndScale < 0f)
            dropEndScale = 0f;
        if (coalesceShardCount < 0)
            coalesceShardCount = 0;
        if (coalesceStartRadius < 0.01f)
            coalesceStartRadius = 0.01f;
        if (coalesceSeconds < 0.01f)
            coalesceSeconds = 0.01f;
        if (trembleDelayAfterMaxScale < 0f)
            trembleDelayAfterMaxScale = 0f;
        if (trembleAmplitude < 0f)
            trembleAmplitude = 0f;
        if (trembleFrequency < 1f)
            trembleFrequency = 1f;
        if (liftCurve == null || liftCurve.length == 0)
            liftCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        if (coalesceCurve == null || coalesceCurve.length == 0)
            coalesceCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        if (dropCurve == null || dropCurve.length == 0)
        {
            dropCurve = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 0f),
                new Keyframe(0.35f, 0.12f, 0.6f, 0.6f),
                new Keyframe(1f, 1f, 1.8f, 0f));
        }

        if (!Application.isPlaying)
        {
            EnsureVisual();
            ApplyScale(liftEndScale);
        }
    }

    private void OnDrawGizmos()
    {
        if (!drawMoveBoundsGizmo || moveBounds == null)
            return;
        if (!TryGetMoveBoundsWorldRect(out float minX, out float maxX, out float minY, out float maxY))
            return;

        float z = moveBounds.position.z;
        Vector3 bl = new Vector3(minX, minY, z);
        Vector3 br = new Vector3(maxX, minY, z);
        Vector3 tr = new Vector3(maxX, maxY, z);
        Vector3 tl = new Vector3(minX, maxY, z);

        Gizmos.color = moveBoundsGizmoColor;
        Gizmos.DrawLine(bl, br);
        Gizmos.DrawLine(br, tr);
        Gizmos.DrawLine(tr, tl);
        Gizmos.DrawLine(tl, bl);
    }
#endif
}
