using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// 底部文字：世界空间 TextMesh。
/// 开局提示：立刻显示，等待后再摇摆（无渐显放大）；失败文案支持延迟、渐显放大与摇摆。
/// </summary>
[RequireComponent(typeof(TextMesh))]
[AddComponentMenu("Tetris/Bottom Text")]
public class BottomText : MonoBehaviour
{
    [Header("显示")]
    [FormerlySerializedAs("failText")]
    [ChineseLabel("文案 TextMesh")]
    [SerializeField] private TextMesh messageText;

    [ChineseLabel("开始文案")]
    [SerializeField] private string startMessage = "按[空格]开始游戏";

    [ChineseLabel("失败文案")]
    [SerializeField] private string failMessage = "失败";

    [Header("图层")]
    [ChineseLabel("排序层")]
    [SerializeField] private string sortingLayerName = "Default";

    [ChineseLabel("排序顺序")]
    [SerializeField] private int sortingOrder = 150;

    [Header("摇摆")]
    [ChineseLabel("最小角度")]
    [SerializeField] private float minAngle = -12f;

    [ChineseLabel("最大角度")]
    [SerializeField] private float maxAngle = 12f;

    [ChineseLabel("摇摆周期(秒)")]
    [SerializeField, Min(0.01f)] private float swayPeriod = 1.2f;

    [ChineseLabel("摇摆曲线")]
    [SerializeField] private AnimationCurve swayCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("出现")]
    [FormerlySerializedAs("showDelay")]
    [ChineseLabel("失败延迟显示(秒)")]
    [SerializeField, Min(0f)] private float failShowDelay = 3f;

    [ChineseLabel("开始后等待摇摆(秒)")]
    [SerializeField, Min(0f)] private float startShowDelay;

    [ChineseLabel("出现时长(秒)")]
    [SerializeField, Min(0.01f)] private float appearDuration = 0.4f;

    [ChineseLabel("起始缩放")]
    [SerializeField, Min(0f)] private float appearStartScale = 0.4f;

    [ChineseLabel("出现曲线")]
    [SerializeField] private AnimationCurve appearCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private MeshRenderer _meshRenderer;
    private Vector3 _baseScale = Vector3.one;
    private Color _baseColor = Color.white;
    private string _pendingMessage = string.Empty;
    private bool _pendingShow;
    private bool _waitingStartSway;
    private bool _animating;
    private bool _useSway;
    private bool _canAcceptAction;
    private float _delayT;
    private float _pendingDelay;
    private float _appearT = 1f;
    private float _swayTime;
    private bool _failAppearNotified;

    /// <summary>失败出现动画播完后才可重开；开始文案显示后即可开始。</summary>
    public bool CanAcceptAction => _canAcceptAction;

    /// <summary>失败文案渐显放大播完（可重开）时触发一次。</summary>
    public event System.Action FailAppearCompleted;

    /// <summary>兼容旧名。</summary>
    public bool CanRestart => CanAcceptAction;

    private void OnEnable()
    {
        Font.textureRebuilt += OnFontTextureRebuilt;
    }

    private void OnDisable()
    {
        Font.textureRebuilt -= OnFontTextureRebuilt;
    }

    private void Awake()
    {
        Resolve();
        ApplySorting();
        CaptureRestStyle();
        Hide();
    }

    private void OnFontTextureRebuilt(Font font)
    {
        if (messageText != null && messageText.font == font)
            ApplyPointFilter();
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        // 开始文案：先静止显示，等待结束后再摇摆
        if (_waitingStartSway)
        {
            _delayT += dt;
            if (_delayT >= _pendingDelay)
            {
                _waitingStartSway = false;
                _swayTime = 0f;
                _useSway = true;
                transform.localRotation = Quaternion.identity;
            }
        }

        if (_pendingShow)
        {
            _delayT += dt;
            if (_delayT < _pendingDelay)
                return;

            _pendingShow = false;
            BeginAppear(_pendingMessage);
        }

        if (_useSway)
            TickSway(dt);

        if (!_animating)
            return;

        TickAppear(dt);
    }

    private void LateUpdate()
    {
        ApplyPointFilter();
    }

    private void OnValidate()
    {
        Resolve();
        ApplySorting();
        if (failShowDelay < 0f)
            failShowDelay = 0f;
        if (startShowDelay < 0f)
            startShowDelay = 0f;
        if (swayPeriod < 0.01f)
            swayPeriod = 0.01f;
        if (appearDuration < 0.01f)
            appearDuration = 0.01f;
        if (appearStartScale < 0f)
            appearStartScale = 0f;
        if (swayCurve == null || swayCurve.length == 0)
            swayCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        if (appearCurve == null || appearCurve.length == 0)
            appearCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        if (!Application.isPlaying)
            CaptureRestStyle();
    }

    /// <summary>显示开局提示：立刻显示，等待后再开始摇摆（无渐显放大）。</summary>
    public void ShowStartPrompt()
    {
        Resolve();
        _pendingShow = false;
        _animating = false;
        _useSway = false;
        _waitingStartSway = false;
        _appearT = 1f;
        _swayTime = 0f;

        if (messageText != null)
        {
            messageText.text = startMessage ?? string.Empty;
            messageText.color = _baseColor;
        }

        transform.localScale = _baseScale;
        transform.localRotation = Quaternion.identity;
        _canAcceptAction = true;
        _failAppearNotified = false;
        SetVisible(true);
        ApplyPointFilter();

        float wait = Mathf.Max(0f, startShowDelay);
        if (wait <= 0f)
        {
            _swayTime = 0f;
            _useSway = true;
            transform.localRotation = Quaternion.identity;
        }
        else
        {
            _waitingStartSway = true;
            _delayT = 0f;
            _pendingDelay = wait;
        }
    }

    /// <summary>显示失败文案（带渐显放大与摇摆）。</summary>
    public void ShowFail()
    {
        ShowFailMessage(failMessage, failShowDelay);
    }

    /// <summary>
    /// 以与失败提示相同的方式弹出自定义文案（延迟 + 渐显放大 + 摇摆）。
    /// </summary>
    public void ShowFailStyleMessage(string message, float delay = 0f)
    {
        ShowFailMessage(message, delay);
    }

    /// <summary>兼容旧调用：等同 ShowFail。</summary>
    public void Show()
    {
        ShowFail();
    }

    public void Hide()
    {
        Resolve();
        _pendingShow = false;
        _waitingStartSway = false;
        _animating = false;
        _useSway = false;
        _canAcceptAction = false;
        _failAppearNotified = false;
        _delayT = 0f;
        _appearT = 1f;
        _swayTime = 0f;
        _pendingMessage = string.Empty;

        if (messageText != null)
        {
            messageText.text = string.Empty;
            messageText.color = _baseColor;
        }

        transform.localScale = _baseScale;
        transform.localRotation = Quaternion.identity;
        SetVisible(false);
    }

    private void ShowFailMessage(string message, float delay)
    {
        Resolve();

        _pendingMessage = message ?? string.Empty;
        _pendingDelay = Mathf.Max(0f, delay);
        _pendingShow = true;
        _waitingStartSway = false;
        _delayT = 0f;
        _animating = false;
        _useSway = false;
        _canAcceptAction = false;
        _failAppearNotified = false;
        _appearT = 1f;
        _swayTime = 0f;

        if (messageText != null)
        {
            messageText.text = string.Empty;
            messageText.color = new Color(_baseColor.r, _baseColor.g, _baseColor.b, 0f);
        }

        transform.localScale = _baseScale * appearStartScale;
        transform.localRotation = Quaternion.identity;
        SetVisible(false);

        if (_pendingDelay <= 0f)
        {
            _pendingShow = false;
            BeginAppear(_pendingMessage);
        }
    }

    private void BeginAppear(string message)
    {
        Resolve();

        if (messageText != null)
        {
            messageText.text = message ?? string.Empty;
            messageText.color = new Color(_baseColor.r, _baseColor.g, _baseColor.b, 0f);
        }

        transform.localScale = _baseScale * appearStartScale;
        transform.localRotation = Quaternion.identity;

        _appearT = 0f;
        _swayTime = 0f;
        _animating = true;
        _useSway = true;
        _canAcceptAction = false;
        SetVisible(true);
        ApplyPointFilter();
    }

    private void TickAppear(float dt)
    {
        if (_appearT >= 1f)
        {
            FinishFailAppear();
            return;
        }

        _appearT = Mathf.Min(1f, _appearT + dt / appearDuration);
        float u = appearCurve != null ? appearCurve.Evaluate(_appearT) : _appearT;
        u = Mathf.Clamp01(u);
        transform.localScale = _baseScale * Mathf.LerpUnclamped(appearStartScale, 1f, u);
        SetTextAlpha(u);

        if (_appearT >= 1f)
            FinishFailAppear();
    }

    private void FinishFailAppear()
    {
        transform.localScale = _baseScale;
        SetTextAlpha(1f);
        _canAcceptAction = true;
        if (_failAppearNotified)
            return;

        _failAppearNotified = true;
        FailAppearCompleted?.Invoke();
    }

    private void TickSway(float dt)
    {
        _swayTime += dt;
        float period = Mathf.Max(0.01f, swayPeriod);
        float cycle = Mathf.Repeat(_swayTime / period, 1f);
        // 曲线变速后的相位；Sin(0)=0，从 0 度起摆
        float phaseT = swayCurve != null ? Mathf.Clamp01(swayCurve.Evaluate(cycle)) : cycle;
        float wave = Mathf.Sin(phaseT * Mathf.PI * 2f);
        float angle = wave >= 0f
            ? Mathf.LerpUnclamped(0f, maxAngle, wave)
            : Mathf.LerpUnclamped(0f, minAngle, -wave);
        transform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void Resolve()
    {
        if (messageText == null)
            messageText = GetComponent<TextMesh>();
        if (_meshRenderer == null && messageText != null)
            _meshRenderer = messageText.GetComponent<MeshRenderer>();
    }

    private void ApplySorting()
    {
        Resolve();
        if (_meshRenderer == null)
            return;

        if (!string.IsNullOrEmpty(sortingLayerName))
            _meshRenderer.sortingLayerName = sortingLayerName;
        _meshRenderer.sortingOrder = sortingOrder;
    }

    private void CaptureRestStyle()
    {
        Vector3 s = transform.localScale;
        _baseScale = s == Vector3.zero ? Vector3.one : s;

        if (messageText != null)
        {
            Color c = messageText.color;
            _baseColor = new Color(c.r, c.g, c.b, c.a > 0.001f ? c.a : 1f);
        }
    }

    private void SetVisible(bool visible)
    {
        if (_meshRenderer != null)
            _meshRenderer.enabled = visible;
    }

    private void SetTextAlpha(float alpha)
    {
        if (messageText == null)
            return;
        messageText.color = new Color(_baseColor.r, _baseColor.g, _baseColor.b, Mathf.Clamp01(alpha) * _baseColor.a);
    }

    private void ApplyPointFilter()
    {
        TextMeshPointFilter.Apply(messageText);
    }
}
