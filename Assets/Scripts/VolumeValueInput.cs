using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// 音量数值输入框：显示 0～100，点击后键盘输入精准调节。
/// </summary>
[RequireComponent(typeof(TextMesh))]
[AddComponentMenu("Tetris/Volume Value Input")]
public class VolumeValueInput : MonoBehaviour
{
    private const int MaxDigits = 3;

    private static readonly List<VolumeValueInput> ActiveInputs = new List<VolumeValueInput>();
    private static VolumeValueInput _focused;
    private static bool IgnoreMouseUntilRelease;

    [Header("通道")]
    [ChineseLabel("音量通道")]
    [SerializeField] private VolumeChannel channel = VolumeChannel.Master;

    [Header("显示")]
    [ChineseLabel("数值 TextMesh")]
    [SerializeField] private TextMesh valueText;

    [ChineseLabel("背景精灵渲染")]
    [SerializeField] private SpriteRenderer backgroundRenderer;

    [ChineseLabel("背景精灵")]
    [SerializeField] private Sprite backgroundSprite;

    [ChineseLabel("背景颜色")]
    [SerializeField] private Color backgroundColor = new Color(0.2f, 0.2f, 0.2f, 0.92f);

    [ChineseLabel("编辑中文字颜色")]
    [SerializeField] private Color editingTextColor = new Color(1f, 0.95f, 0.55f, 1f);

    [ChineseLabel("背景宽度")]
    [SerializeField, Min(0.3f)] private float backgroundWidth = 1.1f;

    [ChineseLabel("背景高度")]
    [SerializeField, Min(0.2f)] private float backgroundHeight = 0.55f;

    [ChineseLabel("排序")]
    [SerializeField] private int sortingOrder = 30;

    [Header("触控")]
    [ChineseLabel("触控摄像机")]
    [SerializeField] private Camera pointerCamera;

    private BoxCollider2D _hitCollider;
    private Color _normalTextColor = Color.white;
    private readonly StringBuilder _editBuffer = new StringBuilder(MaxDigits);
    private bool _editing;
    private float _caretBlink;
    private TouchScreenKeyboard _mobileKeyboard;

    public VolumeChannel Channel => channel;
    public static bool IsAnyEditing => _focused != null && _focused._editing;

    private void Awake()
    {
        EnsureVisuals();
        RefreshFromStore();
    }

    private void OnEnable()
    {
        if (!ActiveInputs.Contains(this))
            ActiveInputs.Add(this);
        AudioVolumeStore.Changed += OnStoreChanged;
        VolumeSettingsMode.Changed += OnVolumeSettingsModeChanged;
        Font.textureRebuilt += OnFontTextureRebuilt;
        EnsureVisuals();
        RefreshFromStore();
    }

    private void OnDisable()
    {
        ActiveInputs.Remove(this);
        AudioVolumeStore.Changed -= OnStoreChanged;
        VolumeSettingsMode.Changed -= OnVolumeSettingsModeChanged;
        Font.textureRebuilt -= OnFontTextureRebuilt;
        if (_focused == this)
            CancelEdit();
    }

    private void LateUpdate()
    {
        if (!VolumeSettingsMode.IsOpen && !_editing)
            return;

        if (_editing)
            UpdateEditingVisual();
        TextMeshPointFilter.Apply(valueText);
    }

    /// <summary>由 GameUI 在音量设置打开时每帧调用。</summary>
    public static void ProcessPointerInput(Camera camera)
    {
        if (camera == null)
            camera = Camera.main;
        if (camera == null || ActiveInputs.Count == 0)
            return;

        if (!VolumeSettingsMode.IsOpen)
        {
            CancelAllInteraction();
            return;
        }

        if (_focused != null)
            _focused.PollKeyboardWhileEditing();

        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase == TouchPhase.Began)
                HandlePress(camera, touch.position);
        }

        if (Input.touchCount > 0)
        {
            IgnoreMouseUntilRelease = true;
            return;
        }

        if (IgnoreMouseUntilRelease)
        {
            if (!Input.GetMouseButton(0))
                IgnoreMouseUntilRelease = false;
            return;
        }

        if (Input.GetMouseButtonDown(0))
            HandlePress(camera, Input.mousePosition);
    }

    /// <summary>退出音量设置时取消编辑焦点。</summary>
    public static void CancelAllInteraction()
    {
        if (_focused != null)
            _focused.CancelEdit();
    }

    public void EnsureVisuals()
    {
        ResolveText();
        if (valueText != null)
            _normalTextColor = valueText.color;

        if (backgroundRenderer == null)
        {
            Transform bg = transform.Find("Background");
            GameObject bgGo = bg != null ? bg.gameObject : new GameObject("Background");
            if (bg == null)
                bgGo.transform.SetParent(transform, false);
            bgGo.transform.localPosition = new Vector3(0f, 0f, 0.02f);
            backgroundRenderer = bgGo.GetComponent<SpriteRenderer>();
            if (backgroundRenderer == null)
                backgroundRenderer = bgGo.AddComponent<SpriteRenderer>();
        }

        if (backgroundSprite != null)
            backgroundRenderer.sprite = backgroundSprite;
        if (backgroundRenderer.sprite == null)
            backgroundRenderer.sprite = ResolveFallbackSprite();

        backgroundRenderer.color = backgroundColor;
        backgroundRenderer.sortingOrder = sortingOrder;

        FitSprite(backgroundRenderer, backgroundWidth, backgroundHeight);

        _hitCollider = GetComponent<BoxCollider2D>();
        if (_hitCollider == null)
            _hitCollider = gameObject.AddComponent<BoxCollider2D>();
        _hitCollider.size = new Vector2(backgroundWidth, backgroundHeight);
        _hitCollider.offset = Vector2.zero;
    }

    public void RefreshFromStore()
    {
        if (_editing)
            return;

        ResolveText();
        if (valueText == null)
            return;

        valueText.text = Mathf.RoundToInt(ReadVolume() * 100f).ToString();
        valueText.color = _normalTextColor;
        TextMeshPointFilter.Apply(valueText);
    }

    private void OnStoreChanged() => RefreshFromStore();

    private void OnVolumeSettingsModeChanged(bool open)
    {
        if (!open && _editing)
            CancelEdit();
    }

    private static void HandlePress(Camera camera, Vector2 screenPosition)
    {
        VolumeValueInput hit = RaycastInput(camera, screenPosition);
        if (hit != null)
        {
            if (_focused == hit && hit._editing)
                return;
            hit.BeginEdit();
            return;
        }

        if (_focused != null)
            _focused.CommitEdit();
    }

    private static VolumeValueInput RaycastInput(Camera camera, Vector2 screenPosition)
    {
        Vector2 world2D = ScreenToWorld2D(camera, screenPosition);
        var filter = new ContactFilter2D
        {
            useTriggers = true,
            useDepth = false,
            useLayerMask = false,
        };

        Collider2D[] hits = new Collider2D[16];
        int count = Physics2D.OverlapPoint(world2D, filter, hits);
        VolumeValueInput best = null;
        int bestOrder = int.MinValue;

        for (int i = 0; i < count; i++)
        {
            Collider2D col = hits[i];
            if (col == null)
                continue;

            VolumeValueInput input = col.GetComponentInParent<VolumeValueInput>();
            if (input == null || !input.isActiveAndEnabled)
                continue;

            int order = input.sortingOrder;
            if (best == null || order >= bestOrder)
            {
                best = input;
                bestOrder = order;
            }
        }

        return best;
    }

    private void BeginEdit()
    {
        if (_focused != null && _focused != this)
            _focused.CommitEdit();

        EnsureVisuals();
        _editing = true;
        _focused = this;
        _editBuffer.Clear();
        _editBuffer.Append(Mathf.RoundToInt(ReadVolume() * 100f).ToString());
        _caretBlink = 0f;
        valueText.color = editingTextColor;
        UpdateEditingVisual();

        if (TouchScreenKeyboard.isSupported)
        {
            _mobileKeyboard = TouchScreenKeyboard.Open(
                _editBuffer.ToString(),
                TouchScreenKeyboardType.NumberPad,
                false,
                false,
                false,
                false,
                "",
                MaxDigits);
        }
    }

    private void PollKeyboardWhileEditing()
    {
        if (!_editing)
            return;

        if (_mobileKeyboard != null)
        {
            if (_mobileKeyboard.status == TouchScreenKeyboard.Status.Done ||
                _mobileKeyboard.status == TouchScreenKeyboard.Status.Canceled)
            {
                if (_mobileKeyboard.status == TouchScreenKeyboard.Status.Done)
                {
                    _editBuffer.Clear();
                    _editBuffer.Append(SanitizeDigits(_mobileKeyboard.text));
                    CommitEdit();
                }
                else
                {
                    CancelEdit();
                }

                _mobileKeyboard = null;
                return;
            }

            if (_mobileKeyboard.active)
            {
                _editBuffer.Clear();
                _editBuffer.Append(SanitizeDigits(_mobileKeyboard.text));
                UpdateEditingVisual();
            }
        }

        // PC：数字 / 退格 / 回车 / Esc
        foreach (char c in Input.inputString)
        {
            if (c == '\b')
            {
                if (_editBuffer.Length > 0)
                    _editBuffer.Length--;
            }
            else if (c == '\n' || c == '\r')
            {
                CommitEdit();
                return;
            }
            else if (c == 27)
            {
                CancelEdit();
                return;
            }
            else if (c >= '0' && c <= '9' && _editBuffer.Length < MaxDigits)
            {
                _editBuffer.Append(c);
            }
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CancelEdit();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            CommitEdit();
            return;
        }

        UpdateEditingVisual();
    }

    private void CommitEdit()
    {
        if (!_editing)
            return;

        int percent = ParsePercent(_editBuffer.ToString());
        WriteVolume(percent / 100f);
        EndEditState();
        RefreshFromStore();
    }

    private void CancelEdit()
    {
        if (!_editing)
        {
            if (_focused == this)
                _focused = null;
            return;
        }

        EndEditState();
        RefreshFromStore();
    }

    private void EndEditState()
    {
        _editing = false;
        if (_focused == this)
            _focused = null;
        _editBuffer.Clear();
        if (_mobileKeyboard != null)
        {
            _mobileKeyboard.active = false;
            _mobileKeyboard = null;
        }

        if (valueText != null)
            valueText.color = _normalTextColor;
    }

    private void UpdateEditingVisual()
    {
        if (valueText == null)
            return;

        _caretBlink += Time.unscaledDeltaTime;
        bool caretOn = Mathf.Repeat(_caretBlink, 1f) < 0.5f;
        string body = _editBuffer.Length > 0 ? _editBuffer.ToString() : "";
        valueText.text = caretOn ? body + "|" : body + " ";
        TextMeshPointFilter.Apply(valueText);
    }

    private float ReadVolume()
    {
        switch (channel)
        {
            case VolumeChannel.Bgm: return AudioVolumeStore.Bgm;
            case VolumeChannel.Sfx: return AudioVolumeStore.Sfx;
            default: return AudioVolumeStore.Master;
        }
    }

    private void WriteVolume(float value)
    {
        switch (channel)
        {
            case VolumeChannel.Bgm:
                AudioVolumeStore.SetBgm(value);
                break;
            case VolumeChannel.Sfx:
                AudioVolumeStore.SetSfx(value);
                break;
            default:
                AudioVolumeStore.SetMaster(value);
                break;
        }
    }

    private static int ParsePercent(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return 0;
        if (!int.TryParse(raw, out int value))
            return 0;
        return Mathf.Clamp(value, 0, 100);
    }

    private static string SanitizeDigits(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;

        var sb = new StringBuilder(MaxDigits);
        for (int i = 0; i < raw.Length && sb.Length < MaxDigits; i++)
        {
            char c = raw[i];
            if (c >= '0' && c <= '9')
                sb.Append(c);
        }

        return sb.ToString();
    }

    private void ResolveText()
    {
        if (valueText == null)
            valueText = GetComponent<TextMesh>();
    }

    private void OnFontTextureRebuilt(Font font)
    {
        if (valueText != null && valueText.font == font)
            TextMeshPointFilter.Apply(valueText);
    }

    private static Vector2 ScreenToWorld2D(Camera camera, Vector2 screenPosition)
    {
        float depth = Mathf.Abs(camera.transform.position.z);
        if (depth < 0.01f)
            depth = 10f;
        Vector3 world = camera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, depth));
        return new Vector2(world.x, world.y);
    }

    private static void FitSprite(SpriteRenderer sr, float width, float height)
    {
        if (sr == null || sr.sprite == null)
            return;
        Vector2 size = sr.sprite.bounds.size;
        if (size.x < 1e-4f || size.y < 1e-4f)
            return;
        sr.transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
    }

    private static Sprite _fallbackSprite;

    private static Sprite ResolveFallbackSprite()
    {
        if (_fallbackSprite != null)
            return _fallbackSprite;
        Texture2D tex = Texture2D.whiteTexture;
        _fallbackSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 1f);
        return _fallbackSprite;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        backgroundWidth = Mathf.Max(0.3f, backgroundWidth);
        backgroundHeight = Mathf.Max(0.2f, backgroundHeight);
        if (!Application.isPlaying)
            return;
        EnsureVisuals();
        RefreshFromStore();
    }
#endif
}
