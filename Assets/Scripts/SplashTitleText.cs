using System.Collections;
using UnityEngine;

/// <summary>
/// 开屏标题：打字机逐字显示；光标为独立物体持续闪烁，不参与标题居中排版。
/// </summary>
[AddComponentMenu("Tetris/Splash Title Text")]
[RequireComponent(typeof(TextMesh))]
public class SplashTitleText : MonoBehaviour
{
    [Header("文案")]
    [ChineseLabel("标题文字")]
    [SerializeField] private string title = "Minecartf_Tertris";

    [ChineseLabel("标题 TextMesh")]
    [SerializeField] private TextMesh titleText;

    [ChineseLabel("字体（可空=统一字体）")]
    [SerializeField] private Font fontOverride;

    [Header("打字机")]
    [ChineseLabel("启用打字机")]
    [SerializeField] private bool enableTypewriter = true;

    [ChineseLabel("每字间隔(秒)")]
    [SerializeField, Min(0.01f)] private float secondsPerChar = 0.06f;

    [ChineseLabel("开始前延迟(秒)")]
    [SerializeField, Min(0f)] private float startDelaySeconds = 0.15f;

    [Header("光标")]
    [ChineseLabel("显示光标")]
    [SerializeField] private bool showCursor = true;

    [ChineseLabel("光标字符")]
    [SerializeField] private string cursorChar = "_";

    [ChineseLabel("光标闪烁间隔(秒)")]
    [SerializeField, Min(0.05f)] private float cursorBlinkSeconds = 0.35f;

    [ChineseLabel("光标相对右缘偏移")]
    [SerializeField] private Vector3 cursorOffset = new Vector3(0.05f, 0f, 0f);

    [Header("样式")]
    [ChineseLabel("字号")]
    [Tooltip("与项目像素字体一致时建议 12")]
    [SerializeField, Min(1)] private int fontSize = 12;

    [ChineseLabel("颜色")]
    [SerializeField] private Color color = Color.white;

    [ChineseLabel("锚点对齐")]
    [SerializeField] private TextAnchor anchor = TextAnchor.MiddleCenter;

    [ChineseLabel("对齐")]
    [SerializeField] private TextAlignment alignment = TextAlignment.Center;

    [Header("图层")]
    [ChineseLabel("排序顺序")]
    [SerializeField] private int sortingOrder = 520;

    private Coroutine _typeCo;
    private Coroutine _cursorBlinkCo;
    private bool _typing;
    private bool _hasPlayedThisSession;
    private string _fullTitle = "Minecartf_Tertris";
    private TextMesh _cursorText;
    private MeshRenderer _cursorRenderer;
    private MeshRenderer _titleRenderer;

    public bool IsTyping => _typing;

    private void Awake()
    {
        EnsureReady();
        ApplyStyle();
        EnsureCursor();
        if (Application.isPlaying && titleText != null)
            titleText.text = string.Empty;
        SetCursorVisible(false);
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying)
            return;
        if (!showCursor || _cursorText == null)
            return;
        // 标题变宽时把光标贴在文字右缘外侧，不改标题自身排版
        UpdateCursorPosition();
    }

    private void OnDisable()
    {
        StopTypewriter(keepVisibleText: true);
        StopCursorBlink();
    }

    /// <summary>只刷新样式，不重播打字机。</summary>
    public void RefreshStyleOnly()
    {
        EnsureReady();
        ApplyStyle();
        EnsureCursor();
        ApplyCursorStyle();
        UpdateCursorPosition();
    }

    public void Apply() => RefreshStyleOnly();

    /// <summary>播放打字机。默认同一开屏会话只播一次。</summary>
    public void PlayTypewriter(bool forceRestart = false)
    {
        if (!forceRestart && (_hasPlayedThisSession || _typing))
            return;

        EnsureReady();
        ApplyStyle();
        EnsureCursor();
        ApplyCursorStyle();
        StopTypewriter(keepVisibleText: false);
        _fullTitle = string.IsNullOrEmpty(title) ? "Minecartf_Tertris" : title;
        _hasPlayedThisSession = true;

        if (!enableTypewriter)
        {
            ShowFullImmediate();
            StartCursorBlinkForever();
            return;
        }

        if (titleText != null)
            titleText.text = string.Empty;

        UpdateCursorPosition();
        StartCursorBlinkForever();
        _typeCo = StartCoroutine(CoTypewriter());
    }

    public void ResetTypewriterSession()
    {
        StopTypewriter(keepVisibleText: false);
        StopCursorBlink();
        SetCursorVisible(false);
        _hasPlayedThisSession = false;
    }

    /// <summary>立刻隐藏标题与光标（开屏结束 / 遮挡空隙用）。</summary>
    public void HideImmediate()
    {
        StopTypewriter(keepVisibleText: false);
        StopCursorBlink();
        SetCursorVisible(false);
        if (titleText != null)
            titleText.text = string.Empty;
        if (!gameObject.activeSelf)
            return;
        gameObject.SetActive(false);
    }

    public void ShowFullImmediate()
    {
        StopTypewriter(keepVisibleText: false);
        EnsureReady();
        ApplyStyle();
        EnsureCursor();
        ApplyCursorStyle();
        _fullTitle = string.IsNullOrEmpty(title) ? "Minecartf_Tertris" : title;
        if (titleText != null)
            titleText.text = _fullTitle;
        _typing = false;
        _hasPlayedThisSession = true;
        UpdateCursorPosition();
        if (Application.isPlaying)
            StartCursorBlinkForever();
    }

    public void EnsureReady()
    {
        if (titleText == null)
            titleText = GetComponent<TextMesh>();
        if (titleText == null)
            titleText = gameObject.AddComponent<TextMesh>();

        GameUiFont.ApplyTo(titleText, fontOverride);
        _titleRenderer = titleText.GetComponent<MeshRenderer>();
    }

    private void ApplyStyle()
    {
        if (titleText == null)
            return;

        GameUiFont.ApplyTo(titleText, fontOverride);
        titleText.fontSize = Mathf.Max(1, fontSize);
        titleText.color = color;
        titleText.anchor = anchor;
        titleText.alignment = alignment;
        titleText.characterSize = 1f;
        // 不改写 Transform：位置/缩放完全由场景里的 Title 物体决定

        if (_titleRenderer == null)
            _titleRenderer = titleText.GetComponent<MeshRenderer>();
        if (_titleRenderer != null)
            _titleRenderer.sortingOrder = sortingOrder;

        TextMeshPointFilter.Apply(titleText);
    }

    private void EnsureCursor()
    {
        if (!showCursor)
        {
            if (_cursorText != null)
                _cursorText.gameObject.SetActive(false);
            return;
        }

        if (_cursorText != null)
        {
            _cursorText.gameObject.SetActive(true);
            return;
        }

        Transform existing = transform.Find("Cursor");
        GameObject go;
        if (existing != null)
        {
            go = existing.gameObject;
            _cursorText = go.GetComponent<TextMesh>();
        }
        else
        {
            go = new GameObject("Cursor");
            go.transform.SetParent(transform, false);
            _cursorText = go.AddComponent<TextMesh>();
        }

        if (_cursorText == null)
            _cursorText = go.AddComponent<TextMesh>();

        _cursorRenderer = _cursorText.GetComponent<MeshRenderer>();
        ApplyCursorStyle();
    }

    private void ApplyCursorStyle()
    {
        if (_cursorText == null)
            return;

        GameUiFont.ApplyTo(_cursorText, fontOverride);
        _cursorText.text = string.IsNullOrEmpty(cursorChar) ? "_" : cursorChar;
        _cursorText.fontSize = Mathf.Max(1, fontSize);
        _cursorText.color = color;
        _cursorText.anchor = TextAnchor.MiddleLeft;
        _cursorText.alignment = TextAlignment.Left;
        _cursorText.characterSize = 1f;
        _cursorText.transform.localScale = Vector3.one;

        if (_cursorRenderer == null)
            _cursorRenderer = _cursorText.GetComponent<MeshRenderer>();
        if (_cursorRenderer != null)
            _cursorRenderer.sortingOrder = sortingOrder + 1;

        TextMeshPointFilter.Apply(_cursorText);
    }

    private void UpdateCursorPosition()
    {
        if (_cursorText == null || titleText == null)
            return;

        // 标题为空时，光标放在标题锚点处
        if (string.IsNullOrEmpty(titleText.text))
        {
            _cursorText.transform.position = transform.position + transform.TransformVector(cursorOffset);
            return;
        }

        if (_titleRenderer == null)
            _titleRenderer = titleText.GetComponent<MeshRenderer>();
        if (_titleRenderer == null)
        {
            _cursorText.transform.localPosition = cursorOffset;
            return;
        }

        Bounds b = _titleRenderer.bounds;
        Vector3 pos = new Vector3(b.max.x, transform.position.y, transform.position.z);
        pos += transform.TransformVector(cursorOffset);
        _cursorText.transform.position = pos;
    }

    private IEnumerator CoTypewriter()
    {
        _typing = true;
        string full = _fullTitle ?? string.Empty;

        float delay = Mathf.Max(0f, startDelaySeconds);
        float waited = 0f;
        while (waited < delay)
        {
            waited += Time.unscaledDeltaTime;
            if (titleText != null)
                titleText.text = string.Empty;
            UpdateCursorPosition();
            yield return null;
        }

        float interval = Mathf.Max(0.01f, secondsPerChar);
        int len = full.Length;
        for (int i = 1; i <= len; i++)
        {
            if (titleText != null)
                titleText.text = full.Substring(0, i);
            UpdateCursorPosition();

            float tick = 0f;
            while (tick < interval)
            {
                tick += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        if (titleText != null)
            titleText.text = full;
        UpdateCursorPosition();

        _typing = false;
        _typeCo = null;
        // 光标继续由 StartCursorBlinkForever 闪烁
    }

    private void StartCursorBlinkForever()
    {
        StopCursorBlink();
        if (!showCursor || !Application.isPlaying)
        {
            SetCursorVisible(showCursor);
            return;
        }

        EnsureCursor();
        ApplyCursorStyle();
        UpdateCursorPosition();
        _cursorBlinkCo = StartCoroutine(CoCursorBlinkForever());
    }

    private IEnumerator CoCursorBlinkForever()
    {
        float blink = Mathf.Max(0.05f, cursorBlinkSeconds);
        bool on = true;
        SetCursorVisible(true);
        while (showCursor)
        {
            float t = 0f;
            while (t < blink)
            {
                t += Time.unscaledDeltaTime;
                UpdateCursorPosition();
                yield return null;
            }

            on = !on;
            SetCursorVisible(on);
        }
    }

    private void SetCursorVisible(bool visible)
    {
        if (_cursorText == null)
            return;
        if (_cursorRenderer == null)
            _cursorRenderer = _cursorText.GetComponent<MeshRenderer>();
        if (_cursorRenderer != null)
            _cursorRenderer.enabled = visible && showCursor;
        else
            _cursorText.gameObject.SetActive(visible && showCursor);
    }

    private void StopCursorBlink()
    {
        if (_cursorBlinkCo != null)
        {
            StopCoroutine(_cursorBlinkCo);
            _cursorBlinkCo = null;
        }
    }

    private void StopTypewriter(bool keepVisibleText)
    {
        if (_typeCo != null)
        {
            StopCoroutine(_typeCo);
            _typeCo = null;
        }

        _typing = false;
        if (!keepVisibleText && titleText != null)
            titleText.text = string.Empty;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (fontSize < 1)
            fontSize = 1;
        if (secondsPerChar < 0.01f)
            secondsPerChar = 0.01f;
        if (startDelaySeconds < 0f)
            startDelaySeconds = 0f;
        if (cursorBlinkSeconds < 0.05f)
            cursorBlinkSeconds = 0.05f;
        if (string.IsNullOrEmpty(title))
            title = "Minecartf_Tertris";
        if (string.IsNullOrEmpty(cursorChar))
            cursorChar = "_";
        if (!Application.isPlaying)
        {
            EnsureReady();
            ApplyStyle();
            EnsureCursor();
            ApplyCursorStyle();
            ShowFullImmediate();
            SetCursorVisible(showCursor);
            UpdateCursorPosition();
        }
    }
#endif
}
