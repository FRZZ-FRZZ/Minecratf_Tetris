using System.Collections;
using UnityEngine;

/// <summary>
/// 开屏：正方形向右翻滚。
/// 只改 RollOffset 位移、运行时翻滚轴旋转；不改根 / RollPivot / Square 的场景坐标。
/// </summary>
[AddComponentMenu("Tetris/Splash Edge Rolling Square")]
public class SplashEdgeRollingSquare : MonoBehaviour
{
    private const string OffsetName = "RollOffset";
    private const string PivotName = "RollPivot";
    private const string VisualName = "Square";
    private const string AxisName = "RollAxis";

    [Header("引用（可空=按子节点名查找）")]
    [ChineseLabel("补偿节点 RollOffset")]
    [SerializeField] private Transform offset;

    [ChineseLabel("翻滚枢轴 RollPivot")]
    [SerializeField] private Transform pivot;

    [ChineseLabel("方块 Square")]
    [SerializeField] private Transform visual;

    [Header("方块")]
    [ChineseLabel("边长（世界，可空=用渲染包围盒）")]
    [Tooltip("≤0 时用 Square 的渲染宽度作为翻滚边长与补偿量")]
    [SerializeField] private float sideWorldSize = 1.2f;

    [ChineseLabel("方块贴图池")]
    [Tooltip("可空：优先用此列表；否则读 Resources/SplashBlockSpriteCatalog（打 APK 前会从 Assets/Sprites/Block 自动同步）")]
    [SerializeField] private Sprite[] blockSprites;

    [ChineseLabel("每次循环换贴图")]
    [Tooltip("开启则每一轮推滚前重新随机；关闭则整次 Play 用同一张")]
    [SerializeField] private bool randomizeSpriteEachLoop = true;

    [ChineseLabel("颜色")]
    [SerializeField] private Color color = Color.white;

    [ChineseLabel("排序层级")]
    [SerializeField] private int sortingOrder = 490;

    [Header("出现")]
    [ChineseLabel("渐显时长(秒)")]
    [Tooltip("开播时从透明渐显到不透明；0=立刻显示")]
    [SerializeField, Min(0f)] private float fadeInSeconds = 0.6f;

    [ChineseLabel("渐显曲线")]
    [SerializeField] private AnimationCurve fadeInCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("推（松手前）")]
    [ChineseLabel("松手角度(度)")]
    [SerializeField, Range(20f, 70f)] private float releaseAngleDegrees = 42f;

    [ChineseLabel("推动时长(秒)")]
    [SerializeField, Min(0.05f)] private float pushSeconds = 0.85f;

    [ChineseLabel("推动曲线")]
    [SerializeField] private AnimationCurve pushCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0f),
        new Keyframe(0.55f, 0.42f, 0.9f, 0.9f),
        new Keyframe(0.85f, 0.88f, 0.35f, 0.35f),
        new Keyframe(1f, 1f, 0f, 0f));

    [Header("重坠（松手后）")]
    [ChineseLabel("落下角加速度")]
    [SerializeField, Min(10f)] private float fallAngularAccel = 520f;

    [ChineseLabel("落下初角速度")]
    [SerializeField, Min(0f)] private float fallInitialAngularSpeed = 35f;

    [ChineseLabel("最大落下角速度")]
    [SerializeField, Min(10f)] private float fallMaxAngularSpeed = 720f;

    [ChineseLabel("过重心后加速倍率")]
    [SerializeField, Min(1f)] private float pastTipAccelMul = 2.4f;

    [Header("落地冲击")]
    [ChineseLabel("压扁比例")]
    [SerializeField, Range(0.4f, 1f)] private float impactSquashY = 0.62f;

    [ChineseLabel("压扁撑开X")]
    [SerializeField, Range(1f, 1.6f)] private float impactStretchX = 1.22f;

    [ChineseLabel("压扁时长(秒)")]
    [SerializeField, Min(0.02f)] private float impactSeconds = 0.1f;

    [ChineseLabel("回弹时长(秒)")]
    [SerializeField, Min(0.02f)] private float settleSeconds = 0.18f;

    [ChineseLabel("回弹曲线")]
    [SerializeField] private AnimationCurve settleCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 2f),
        new Keyframe(0.55f, 1.08f, 0f, 0f),
        new Keyframe(1f, 1f, 0f, 0f));

    [Header("循环")]
    [ChineseLabel("落地后再推间隔(秒)")]
    [SerializeField, Min(0f)] private float loopGapSeconds = 0.12f;

    [ChineseLabel("持续外扩圈（可空=自动查找）")]
    [Tooltip("换贴图、进入压扁时调用其冒圈")]
    [SerializeField] private SplashContinuousSquareRings continuousSquareRings;

    [ChineseLabel("启用时自动播放")]
    [SerializeField] private bool playOnEnable;

    private Transform _axis;
    private SpriteRenderer _renderer;
    private Coroutine _loopCo;
    private Coroutine _fadeCo;
    private bool _playing;
    private bool _rigReady;
    private Quaternion _axisBaseLocalRot;
    private Vector3 _visualBaseLocalScale = Vector3.one;
    private Vector3 _visualBaseLocalPos;
    private bool _visualBaseCached;
    private float _rollSide;
    private Sprite[] _resolvedBlockSprites;
    private Vector3 _restCenterWorld;
    private bool _restCenterCaptured;
    private float _impactGroundWorldY;
    private bool _impactGroundCaptured;
    private float _displayAlpha = 1f;

    private const string BlockSpriteFolder = "Assets/Sprites/Block";

    public bool IsPlaying => _playing;

    private void Awake()
    {
        if (EnsureRuntimeRig())
            ResetPose();
        else
            EnsureVisibleScale();
    }

    private void OnEnable()
    {
        if (!Application.isPlaying)
            return;
        if (playOnEnable && !SplashOpeningController.IsHoldingUnitySplash)
            Play();
        else if (!_playing)
            PreloadHidden();
    }

    /// <summary>预加载贴图与骨架，保持透明隐藏。</summary>
    public void PreloadHidden()
    {
        // 清掉可能仍在跑的协程，避免 Cover 阶段只藏渲染器、正式 Play 时状态卡住
        StopLoopOnly();
        _playing = false;
        EnsureRuntimeRig();
        _displayAlpha = 0f;
        ApplyRendererColor();
        if (_renderer != null)
            _renderer.enabled = false;
    }

    private void OnDisable()
    {
        if (!Application.isPlaying)
            return;
        Stop();
    }

    public void Play()
    {
        gameObject.SetActive(true);
        StopLoopOnly();
        _playing = true;
        if (!EnsureRuntimeRig())
        {
            Debug.LogWarning("[SplashEdgeRollingSquare] 骨架未就绪，无法播放。", this);
            _playing = false;
            return;
        }

        EnsureVisibleScale();
        if (_renderer != null)
        {
            _renderer.enabled = true;
            _renderer.maskInteraction = SpriteMaskInteraction.None;
            // 须高于开屏遮挡（默认 450），且冲击波把遮挡挪到 Splash 层后仍要同层盖住
            _renderer.sortingOrder = Mathf.Max(sortingOrder, 460);
        }

        ResetPose();
        _displayAlpha = fadeInSeconds <= 0.0001f ? 1f : 0f;
        ApplyRendererColor();
        if (_renderer != null)
            _renderer.enabled = true;
        _fadeCo = StartCoroutine(CoFadeIn());
        _loopCo = StartCoroutine(CoLoop());
    }

    /// <summary>
    /// 与开屏遮挡同处 Splash 排序层、不参与洞裁切，避免遮挡上 Splash 层后把 Default 层边滚整块盖住。
    /// </summary>
    public void PromoteAboveSplashOcclusion(int splashSortingLayerId, int minSortingOrder)
    {
        if (_renderer == null && visual != null)
            _renderer = visual.GetComponent<SpriteRenderer>();
        if (_renderer == null)
            return;

        _renderer.sortingLayerID = splashSortingLayerId;
        _renderer.maskInteraction = SpriteMaskInteraction.None;
        _renderer.sortingOrder = Mathf.Max(_renderer.sortingOrder, minSortingOrder);
        _renderer.enabled = _playing || _renderer.enabled;
    }

    public void RestoreSortingLayer(int sortingLayerId)
    {
        if (_renderer == null && visual != null)
            _renderer = visual.GetComponent<SpriteRenderer>();
        if (_renderer == null)
            return;
        _renderer.sortingLayerID = sortingLayerId;
        _renderer.maskInteraction = SpriteMaskInteraction.None;
    }

    public void Stop()
    {
        StopLoopOnly();
        _playing = false;
        ResetPose();
        _displayAlpha = 0f;
        ApplyRendererColor();
    }

    private void StopLoopOnly()
    {
        if (_loopCo != null)
        {
            StopCoroutine(_loopCo);
            _loopCo = null;
        }

        if (_fadeCo != null)
        {
            StopCoroutine(_fadeCo);
            _fadeCo = null;
        }
    }

    private IEnumerator CoLoop()
    {
        while (_playing)
        {
            if (randomizeSpriteEachLoop)
                ApplyRandomBlockSprite();

            yield return CoPush();
            if (!_playing)
                break;
            yield return CoFall();
            if (!_playing)
                break;

            // 保持 90° 落地姿态，不把角度扳回 0
            yield return CoImpactAndSettle();
            if (!_playing)
                break;

            ApplyVisualScale(1f, 1f);
            // 无视觉跳变地把当前姿态烘焙成下一轮的静止基准
            BakeCurrentPoseAsRest();

            float gap = Mathf.Max(0f, loopGapSeconds);
            float waited = 0f;
            while (_playing && waited < gap)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        _loopCo = null;
    }

    private IEnumerator CoFadeIn()
    {
        float dur = Mathf.Max(0f, fadeInSeconds);
        if (dur <= 0.0001f)
        {
            _displayAlpha = 1f;
            ApplyRendererColor();
            _fadeCo = null;
            yield break;
        }

        AnimationCurve curve = fadeInCurve != null && fadeInCurve.length > 0
            ? fadeInCurve
            : AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        _displayAlpha = 0f;
        ApplyRendererColor();

        float elapsed = 0f;
        while (_playing && elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            _displayAlpha = Mathf.Clamp01(curve.Evaluate(u));
            ApplyRendererColor();
            yield return null;
        }

        if (_playing)
        {
            _displayAlpha = 1f;
            ApplyRendererColor();
        }

        _fadeCo = null;
    }

    private IEnumerator CoPush()
    {
        float release = Mathf.Clamp(releaseAngleDegrees, 1f, 89f);
        float dur = Mathf.Max(0.05f, pushSeconds);
        AnimationCurve curve = pushCurve != null && pushCurve.length > 0
            ? pushCurve
            : AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        float elapsed = 0f;
        ApplyRollPose(0f);
        while (_playing && elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            float w = Mathf.Clamp01(curve.Evaluate(u));
            ApplyRollPose(Mathf.LerpUnclamped(0f, release, w));
            yield return null;
        }

        if (_playing)
            ApplyRollPose(release);
    }

    private IEnumerator CoFall()
    {
        float angle = Mathf.Clamp(releaseAngleDegrees, 1f, 89f);
        float tip = 45f;
        float omega = Mathf.Max(0f, fallInitialAngularSpeed);
        float maxOmega = Mathf.Max(10f, fallMaxAngularSpeed);
        float baseAccel = Mathf.Max(10f, fallAngularAccel);
        float pastMul = Mathf.Max(1f, pastTipAccelMul);

        ApplyRollPose(angle);
        while (_playing && angle < 90f)
        {
            float dt = Time.unscaledDeltaTime;
            float past = Mathf.Max(0f, angle - tip);
            float accelMul = 1f + (past / tip) * (pastMul - 1f);
            float lean = Mathf.Sin(angle * Mathf.Deg2Rad);
            float accel = baseAccel * accelMul * Mathf.Max(0.15f, lean);
            omega = Mathf.Min(maxOmega, omega + accel * dt);
            angle = Mathf.Min(90f, angle + omega * dt);
            ApplyRollPose(angle);
            yield return null;
        }

        if (_playing)
            ApplyRollPose(90f);
    }

    private IEnumerator CoImpactAndSettle()
    {
        float squashY = Mathf.Clamp(impactSquashY, 0.4f, 1f);
        float stretchX = Mathf.Clamp(impactStretchX, 1f, 1.6f);
        float impactDur = Mathf.Max(0.02f, impactSeconds);
        float settleDur = Mathf.Max(0.02f, settleSeconds);
        AnimationCurve settle = settleCurve != null && settleCurve.length > 0
            ? settleCurve
            : AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        // 以落地瞬间底部为锚：压扁/回弹只动上方与中间
        CaptureImpactGround();

        float elapsed = 0f;
        // 进入压扁时冒圈
        EmitContinuousRing();
        while (_playing && elapsed < impactDur)
        {
            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / impactDur);
            ApplyGroundAlignedScale(
                Mathf.Lerp(1f, stretchX, u),
                Mathf.Lerp(1f, squashY, u));
            yield return null;
        }

        ApplyGroundAlignedScale(stretchX, squashY);

        elapsed = 0f;
        while (_playing && elapsed < settleDur)
        {
            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / settleDur);
            float w = Mathf.Clamp01(settle.Evaluate(u));
            ApplyGroundAlignedScale(
                Mathf.LerpUnclamped(stretchX, 1f, w),
                Mathf.LerpUnclamped(squashY, 1f, w));
            yield return null;
        }

        ClearImpactGround();
        ApplyVisualScale(1f, 1f);
    }

    private void ResetPose()
    {
        ClearImpactGround();
        ApplyVisualScale(1f, 1f);
        ApplyRollPose(0f);
    }

    /// <summary>
    /// 绕右下角向右翻（顺时针）。
    /// 补偿：先旋转再按方块中心世界 X 的漂移反推 RollOffset，只消 X、保留 Y 起伏，避免线性补偿造成的滑动感。
    /// 不改 RollPivot / Square 的 localPosition。
    /// </summary>
    private void ApplyRollPose(float angleDegrees)
    {
        if (!_rigReady && !EnsureRuntimeRig())
            return;

        if (!_restCenterCaptured)
            CaptureRestCenter();

        float angle = Mathf.Clamp(angleDegrees, 0f, 90f);

        if (offset != null)
            offset.localPosition = Vector3.zero;

        if (_axis != null)
            _axis.localRotation = _axisBaseLocalRot * Quaternion.Euler(0f, 0f, -angle);

        if (offset == null || visual == null)
            return;

        // 旋转后中心相对静止姿态的水平漂移 → 整组向左/右补偿回去
        Vector3 center = GetVisualWorldBounds().center;
        float driftX = center.x - _restCenterWorld.x;

        Transform parent = offset.parent != null ? offset.parent : transform;
        Vector3 localDelta = parent.InverseTransformVector(new Vector3(-driftX, 0f, 0f));
        offset.localPosition = new Vector3(localDelta.x, 0f, localDelta.z);
    }

    private void CaptureRestCenter()
    {
        if (offset != null)
            offset.localPosition = Vector3.zero;
        if (_axis != null)
            _axis.localRotation = _axisBaseLocalRot;
        ApplyVisualScale(1f, 1f);

        if (visual != null)
        {
            _restCenterWorld = GetVisualWorldBounds().center;
            _restCenterCaptured = true;
        }
    }

    /// <summary>
    /// 翻完一轮后：不把角度 visually 扳回 0，而是把当前世界姿态定为新的静止态，
    /// 并把翻滚轴移到新的右下角，供下一轮继续向右翻。
    /// </summary>
    private void BakeCurrentPoseAsRest()
    {
        if (!_rigReady || visual == null || offset == null || _axis == null || pivot == null)
            return;

        ApplyVisualScale(1f, 1f);

        // 先把 Pivot 挂到根上保住世界坐标，再清补偿与轴旋转（避免清 offset 时整块挪走）
        pivot.SetParent(transform, true);

        offset.localPosition = Vector3.zero;
        _axis.SetParent(offset, false);
        _axis.localPosition = Vector3.zero;
        _axis.localRotation = Quaternion.identity;

        Bounds b = GetVisualWorldBounds();
        Vector3 bottomRight = new Vector3(b.max.x, b.min.y, visual.position.z);
        _axis.position = bottomRight;
        _axis.rotation = offset.rotation;
        pivot.SetParent(_axis, true);

        _axisBaseLocalRot = _axis.localRotation;
        CacheVisualBaseTransform();
        _rollSide = sideWorldSize > 0.0001f
            ? sideWorldSize
            : Mathf.Max(0.05f, b.size.x);

        CaptureRestCenter();
    }

    private void CacheVisualBaseTransform()
    {
        if (visual == null)
            return;

        Vector3 scale = visual.localScale;
        // 避免把已损坏的 0 缩放当成基准，否则之后永远看不见
        if (scale.sqrMagnitude < 1e-4f)
            scale = Vector3.one * Mathf.Max(1f, sideWorldSize);

        _visualBaseLocalScale = scale;
        _visualBaseLocalPos = visual.localPosition;
        _visualBaseCached = true;
    }

    private void EnsureVisibleScale()
    {
        if (visual == null)
            return;

        if (visual.localScale.sqrMagnitude < 1e-4f)
            visual.localScale = Vector3.one * Mathf.Max(1f, sideWorldSize);

        if (!_visualBaseCached || _visualBaseLocalScale.sqrMagnitude < 1e-4f)
            CacheVisualBaseTransform();
    }

    private void CaptureImpactGround()
    {
        if (visual == null)
        {
            _impactGroundCaptured = false;
            return;
        }

        ApplyVisualScale(1f, 1f);
        _impactGroundWorldY = GetVisualWorldBounds().min.y;
        _impactGroundCaptured = true;
    }

    private void ClearImpactGround()
    {
        _impactGroundCaptured = false;
    }

    private void ApplyVisualScale(float mulX, float mulY)
    {
        if (visual == null)
            return;

        if (!_visualBaseCached || _visualBaseLocalScale.sqrMagnitude < 1e-4f)
            EnsureVisibleScale();

        // 先回到基准本地坐标，再缩放（缩放默认绕中心，随后再钉住底部）
        visual.localPosition = _visualBaseLocalPos;
        visual.localScale = new Vector3(
            _visualBaseLocalScale.x * mulX,
            _visualBaseLocalScale.y * mulY,
            Mathf.Max(1e-4f, _visualBaseLocalScale.z));
    }

    /// <summary>
    /// 按世界地面方向压扁/撑开：横向撑开、竖直压扁，不受翻滚后本地轴朝向影响。
    /// 底部世界高度固定，只压缩/回弹上方与中间。
    /// </summary>
    private void ApplyGroundAlignedScale(float worldStretchX, float worldSquashY)
    {
        if (visual == null)
            return;

        Vector3 localXInWorld = visual.TransformDirection(Vector3.right);
        Vector3 localYInWorld = visual.TransformDirection(Vector3.up);

        float mulLocalX;
        float mulLocalY;
        // 更接近世界水平的本地轴 ← 横向撑开；另一轴 ← 竖直压扁
        if (Mathf.Abs(localXInWorld.x) >= Mathf.Abs(localYInWorld.x))
        {
            mulLocalX = worldStretchX;
            mulLocalY = worldSquashY;
        }
        else
        {
            mulLocalX = worldSquashY;
            mulLocalY = worldStretchX;
        }

        ApplyVisualScale(mulLocalX, mulLocalY);
        PinVisualBottomToImpactGround();
    }

    /// <summary>缩放后把包围盒底边钉回落地高度，形成底部固定、上方压扁的效果。</summary>
    private void PinVisualBottomToImpactGround()
    {
        if (!_impactGroundCaptured || visual == null)
            return;

        float dy = _impactGroundWorldY - GetVisualWorldBounds().min.y;
        if (Mathf.Abs(dy) < 0.00001f)
            return;

        Transform parent = visual.parent;
        Vector3 worldDelta = new Vector3(0f, dy, 0f);
        if (parent != null)
            visual.localPosition += parent.InverseTransformVector(worldDelta);
        else
            visual.position += worldDelta;
    }

    /// <summary>
    /// 运行时架好：Offset → Axis(右下角) → Pivot → Square。
    /// 用 worldPositionStays 挂接，不改 Pivot/Square 的世界位姿与场景里写的 local 意图。
    /// </summary>
    private bool EnsureRuntimeRig()
    {
        ResolveRefs();
        if (visual == null)
        {
            Debug.LogWarning("[SplashEdgeRollingSquare] 未找到 Square，无法播放。", this);
            _rigReady = false;
            return false;
        }

        EnsureSprite();
        ApplyRandomBlockSprite();

        if (offset == null)
        {
            var go = new GameObject(OffsetName);
            go.transform.SetParent(transform, false);
            offset = go.transform;
        }

        // 先保证 Pivot 在 Offset 下（保世界坐标）
        if (pivot == null)
        {
            Debug.LogWarning("[SplashEdgeRollingSquare] 未找到 RollPivot。", this);
            _rigReady = false;
            return false;
        }

        if (pivot.parent != offset)
            pivot.SetParent(offset, true);

        // 运行时翻滚轴：放在方块右下角，旋转只打在 Axis 上
        if (_axis == null)
        {
            Transform existing = offset.Find(AxisName);
            if (existing != null)
                _axis = existing;
            else
            {
                var go = new GameObject(AxisName);
                go.transform.SetParent(offset, false);
                _axis = go.transform;
            }
        }

        if (_axis.parent != offset)
            _axis.SetParent(offset, true);

        // 归零位移/旋转后再测包围盒，把轴放到右下角
        offset.localPosition = Vector3.zero;
        offset.localRotation = Quaternion.identity;
        _axis.localPosition = Vector3.zero;
        _axis.localRotation = Quaternion.identity;

        if (pivot.parent != _axis)
            pivot.SetParent(_axis, true);

        // 将 Axis 移到视觉右下角，同时保持 Pivot/Square 世界坐标不变
        Bounds b = GetVisualWorldBounds();
        Vector3 bottomRight = new Vector3(b.max.x, b.min.y, visual.position.z);
        pivot.SetParent(offset, true);
        _axis.position = bottomRight;
        _axis.rotation = offset.rotation;
        pivot.SetParent(_axis, true);

        _axisBaseLocalRot = _axis.localRotation;
        CacheVisualBaseTransform();
        _rollSide = sideWorldSize > 0.0001f
            ? sideWorldSize
            : Mathf.Max(0.05f, b.size.x);

        _rigReady = true;
        CaptureRestCenter();
        return true;
    }

    private void ResolveRefs()
    {
        if (offset == null)
            offset = transform.Find(OffsetName);

        if (pivot == null)
        {
            if (offset != null)
                pivot = offset.Find(PivotName);
            if (pivot == null)
                pivot = transform.Find(PivotName);
            if (pivot == null)
            {
                // 可能已在 Axis 下
                Transform axis = offset != null ? offset.Find(AxisName) : null;
                if (axis != null)
                    pivot = axis.Find(PivotName);
            }
        }

        if (visual == null)
        {
            if (pivot != null)
                visual = pivot.Find(VisualName);
            if (visual == null)
            {
                var sr = GetComponentInChildren<SpriteRenderer>(true);
                if (sr != null && sr.transform.name == VisualName)
                    visual = sr.transform;
            }
        }
    }

    private void EnsureSprite()
    {
        if (visual == null)
            return;
        if (_renderer == null)
            _renderer = visual.GetComponent<SpriteRenderer>();
        if (_renderer == null)
            _renderer = visual.gameObject.AddComponent<SpriteRenderer>();

        if (_renderer.sprite == null || _renderer.sprite.texture == null)
            ApplyRandomBlockSprite();

        _renderer.enabled = _playing;
        ApplyRendererColor();
        _renderer.sortingOrder = sortingOrder;
    }

    private void ApplyRendererColor()
    {
        if (_renderer == null)
            return;

        Color c = color;
        c.a = Mathf.Clamp01(color.a * _displayAlpha);
        _renderer.color = c;
    }

    private void ApplyRandomBlockSprite()
    {
        if (visual == null)
            return;
        if (_renderer == null)
            _renderer = visual.GetComponent<SpriteRenderer>();
        if (_renderer == null)
            _renderer = visual.gameObject.AddComponent<SpriteRenderer>();

        Sprite[] pool = GetBlockSpritePool();
        Sprite picked = null;
        if (pool != null && pool.Length > 0)
            picked = pool[Random.Range(0, pool.Length)];

        if (picked == null)
            picked = GetPixelSprite();

        _renderer.sprite = picked;
        _renderer.enabled = _playing;
        ApplyRendererColor();
        _renderer.sortingOrder = sortingOrder;

        if (_playing)
            EmitContinuousRing();

        if (_rigReady)
        {
            _rollSide = sideWorldSize > 0.0001f
                ? sideWorldSize
                : Mathf.Max(0.05f, GetVisualWorldBounds().size.x);
            // 换贴图后静止中心可能变化，重新采样
            _restCenterCaptured = false;
            CaptureRestCenter();
        }
    }

    private void EmitContinuousRing()
    {
        if (!Application.isPlaying)
            return;

        if (continuousSquareRings == null)
            continuousSquareRings = FindObjectOfType<SplashContinuousSquareRings>();

        if (continuousSquareRings != null)
            continuousSquareRings.EmitRing();
    }

    private Sprite[] GetBlockSpritePool()
    {
        if (blockSprites != null && blockSprites.Length > 0)
        {
            int valid = 0;
            for (int i = 0; i < blockSprites.Length; i++)
            {
                if (blockSprites[i] != null)
                    valid++;
            }

            if (valid > 0)
                return blockSprites;
        }

        if (_resolvedBlockSprites != null && _resolvedBlockSprites.Length > 0)
            return _resolvedBlockSprites;

        // APK：从 Resources 目录读（打包装前会从 Assets/Sprites/Block 同步）
        var catalog = Resources.Load<SplashBlockSpriteCatalog>(SplashBlockSpriteCatalog.ResourcesAssetName);
        if (catalog != null && catalog.sprites != null && catalog.sprites.Length > 0)
        {
            _resolvedBlockSprites = catalog.sprites;
            return _resolvedBlockSprites;
        }

        _resolvedBlockSprites = LoadSpritesFromBlockFolder();
        return _resolvedBlockSprites;
    }

    private static Sprite[] LoadSpritesFromBlockFolder()
    {
#if UNITY_EDITOR
        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:Sprite", new[] { BlockSpriteFolder });
        if (guids == null || guids.Length == 0)
            return System.Array.Empty<Sprite>();

        var list = new System.Collections.Generic.List<Sprite>(guids.Length);
        for (int i = 0; i < guids.Length; i++)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrEmpty(path))
                continue;
            var sprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null)
                list.Add(sprite);
        }

        return list.ToArray();
#else
        return System.Array.Empty<Sprite>();
#endif
    }

    private Bounds GetVisualWorldBounds()
    {
        if (_renderer != null)
            return _renderer.bounds;
        var r = visual.GetComponent<Renderer>();
        if (r != null)
            return r.bounds;
        return new Bounds(visual.position, Vector3.one * Mathf.Max(0.05f, sideWorldSize));
    }

    private static Sprite _pixelSprite;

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
        _pixelSprite.name = "SplashRollingSquarePixel";
        return _pixelSprite;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (pushSeconds < 0.05f)
            pushSeconds = 0.05f;
        if (fadeInSeconds < 0f)
            fadeInSeconds = 0f;
        if (fadeInCurve == null || fadeInCurve.length == 0)
            fadeInCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        if (fallAngularAccel < 10f)
            fallAngularAccel = 10f;
        if (fallMaxAngularSpeed < 10f)
            fallMaxAngularSpeed = 10f;
        if (pastTipAccelMul < 1f)
            pastTipAccelMul = 1f;
        if (impactSeconds < 0.02f)
            impactSeconds = 0.02f;
        if (settleSeconds < 0.02f)
            settleSeconds = 0.02f;
        if (loopGapSeconds < 0f)
            loopGapSeconds = 0f;
        if (pushCurve == null || pushCurve.length == 0)
        {
            pushCurve = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 0f),
                new Keyframe(0.55f, 0.42f, 0.9f, 0.9f),
                new Keyframe(0.85f, 0.88f, 0.35f, 0.35f),
                new Keyframe(1f, 1f, 0f, 0f));
        }

        if (settleCurve == null || settleCurve.length == 0)
        {
            settleCurve = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 2f),
                new Keyframe(0.55f, 1.08f, 0f, 0f),
                new Keyframe(1f, 1f, 0f, 0f));
        }

        // 编辑器不改层级/坐标，避免污染场景
        _rigReady = false;
        _restCenterCaptured = false;
    }
#endif
}
