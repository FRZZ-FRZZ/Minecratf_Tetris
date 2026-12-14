using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 更多设置列表单条：左侧名称 + 右侧复选框。
/// </summary>
[AddComponentMenu("Tetris/More Settings Toggle Item")]
public class MoreSettingsToggleItem : MonoBehaviour
{
    private const int MousePointerId = -1;

    private static readonly List<MoreSettingsToggleItem> ActiveItems = new List<MoreSettingsToggleItem>();
    private static readonly Dictionary<int, MoreSettingsToggleItem> PointerOwners =
        new Dictionary<int, MoreSettingsToggleItem>();
    private static readonly Collider2D[] HitBuffer = new Collider2D[16];
    private static bool IgnoreMouseUntilRelease;

    [Header("引用")]
    [ChineseLabel("名称文字")]
    [SerializeField] private TextMesh titleText;

    [ChineseLabel("复选框精灵")]
    [SerializeField] private SpriteRenderer checkboxRenderer;

    [ChineseLabel("复选框碰撞")]
    [SerializeField] private Collider2D checkboxCollider;

    [Header("外观")]
    [ChineseLabel("开启精灵")]
    [SerializeField] private Sprite checkedSprite;

    [ChineseLabel("关闭精灵")]
    [SerializeField] private Sprite uncheckedSprite;

    [ChineseLabel("开启颜色")]
    [SerializeField] private Color checkedColor = new Color(0.35f, 0.85f, 0.4f, 1f);

    [ChineseLabel("关闭颜色")]
    [SerializeField] private Color uncheckedColor = new Color(0.55f, 0.55f, 0.55f, 1f);

    [ChineseLabel("名称颜色")]
    [SerializeField] private Color titleColor = Color.white;

    private string _entryId;
    private bool _isOn;
    private Action<string, bool> _onToggled;

    public string EntryId => _entryId;
    public bool IsOn => _isOn;

    private void OnEnable()
    {
        if (!ActiveItems.Contains(this))
            ActiveItems.Add(this);
        Font.textureRebuilt += OnFontTextureRebuilt;
        EnsureCheckboxCollider();
        EnsureTitleFont();
    }

    private void OnDisable()
    {
        Font.textureRebuilt -= OnFontTextureRebuilt;
        ActiveItems.Remove(this);
        ReleaseAllPointersFor(this);
    }

    public void Bind(string id, string displayName, bool isOn, Action<string, bool> onToggled)
    {
        _entryId = id ?? string.Empty;
        _isOn = isOn;
        _onToggled = onToggled;

        if (titleText != null)
            titleText.color = titleColor;
        SetDisplayName(displayName);

        EnsureCheckboxCollider();
        ApplyCheckboxVisual();
    }

    public void SetDisplayName(string displayName)
    {
        if (titleText == null)
            return;
        ApplyTextMeshContent(titleText, displayName);
    }

    private void EnsureTitleFont()
    {
        if (titleText == null)
            return;
        GameUiFont.ApplyTo(titleText, titleText.font);
    }

    /// <summary>写入 TextMesh，并预请求字形进动态字体图集（与成就墙一致，避免中文空白）。</summary>
    private static void ApplyTextMeshContent(TextMesh textMesh, string content)
    {
        if (textMesh == null)
            return;

        GameUiFont.ApplyTo(textMesh, textMesh.font);

        string text = content ?? string.Empty;
        if (textMesh.font != null && !string.IsNullOrEmpty(text))
            textMesh.font.RequestCharactersInTexture(text, textMesh.fontSize, textMesh.fontStyle);

        textMesh.text = text;
        TextMeshPointFilter.Apply(textMesh);
    }

    private void OnFontTextureRebuilt(Font font)
    {
        if (titleText == null || titleText.font != font)
            return;

        string text = titleText.text;
        titleText.text = string.Empty;
        titleText.text = text ?? string.Empty;
        TextMeshPointFilter.Apply(titleText);
    }

    public void SetOn(bool on, bool notify)
    {
        if (_isOn == on)
            return;

        _isOn = on;
        ApplyCheckboxVisual();
        if (notify)
            _onToggled?.Invoke(_entryId, _isOn);
    }

    private void EnsureCheckboxCollider()
    {
        if (checkboxCollider == null && checkboxRenderer != null)
            checkboxCollider = checkboxRenderer.GetComponent<Collider2D>();
        if (checkboxCollider == null)
            checkboxCollider = GetComponentInChildren<Collider2D>(true);
        if (checkboxCollider != null)
            checkboxCollider.enabled = true;
    }

    private void ApplyCheckboxVisual()
    {
        if (checkboxRenderer == null)
            return;

        if (_isOn)
        {
            if (checkedSprite != null)
                checkboxRenderer.sprite = checkedSprite;
            checkboxRenderer.color = checkedColor;
        }
        else
        {
            if (uncheckedSprite != null)
                checkboxRenderer.sprite = uncheckedSprite;
            checkboxRenderer.color = uncheckedColor;
        }
    }

    private void ToggleFromPointer()
    {
        SetOn(!_isOn, notify: true);
    }

    /// <summary>由 GameUI 在更多设置打开时每帧调用。</summary>
    public static void ProcessPointerInput(Camera camera)
    {
        if (camera == null)
            camera = Camera.main;
        if (camera == null || ActiveItems.Count == 0)
            return;

        if (!MoreSettingsMode.IsOpen)
        {
            CancelAllInteraction();
            return;
        }

        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase == TouchPhase.Began)
                BeginPointer(camera, touch.fingerId, touch.position);
        }

        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                EndPointer(touch.fingerId, toggleOnRelease: touch.phase == TouchPhase.Ended);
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
            BeginPointer(camera, MousePointerId, Input.mousePosition);
        else if (Input.GetMouseButtonUp(0))
            EndPointer(MousePointerId, toggleOnRelease: true);
    }

    public static void CancelAllInteraction()
    {
        if (PointerOwners.Count == 0)
            return;

        var owners = new List<MoreSettingsToggleItem>(PointerOwners.Count);
        foreach (KeyValuePair<int, MoreSettingsToggleItem> pair in PointerOwners)
        {
            if (pair.Value != null && !owners.Contains(pair.Value))
                owners.Add(pair.Value);
        }

        PointerOwners.Clear();
        for (int i = 0; i < owners.Count; i++)
            ReleaseAllPointersFor(owners[i]);
    }

    private static void BeginPointer(Camera camera, int pointerId, Vector3 screenPosition)
    {
        if (PointerOwners.ContainsKey(pointerId))
            return;

        MoreSettingsToggleItem hit = HitTest(camera, screenPosition);
        if (hit == null)
            return;

        PointerOwners[pointerId] = hit;
    }

    private static void EndPointer(int pointerId, bool toggleOnRelease)
    {
        if (!PointerOwners.TryGetValue(pointerId, out MoreSettingsToggleItem item))
            return;

        PointerOwners.Remove(pointerId);
        if (toggleOnRelease && item != null && MoreSettingsMode.IsOpen)
            item.ToggleFromPointer();
    }

    private static void ReleaseAllPointersFor(MoreSettingsToggleItem item)
    {
        if (item == null || PointerOwners.Count == 0)
            return;

        var remove = new List<int>();
        foreach (KeyValuePair<int, MoreSettingsToggleItem> pair in PointerOwners)
        {
            if (pair.Value == item)
                remove.Add(pair.Key);
        }

        for (int i = 0; i < remove.Count; i++)
            PointerOwners.Remove(remove[i]);
    }

    private static MoreSettingsToggleItem HitTest(Camera camera, Vector3 screenPosition)
    {
        Vector2 world2D = ScreenToWorld2D(camera, screenPosition);
        var filter = new ContactFilter2D
        {
            useTriggers = true,
            useDepth = false,
            useLayerMask = false,
        };

        int count = Physics2D.OverlapPoint(world2D, filter, HitBuffer);
        MoreSettingsToggleItem best = null;
        int bestOrder = int.MinValue;

        for (int i = 0; i < count; i++)
        {
            Collider2D col = HitBuffer[i];
            if (col == null || !col.enabled)
                continue;

            MoreSettingsToggleItem item = col.GetComponentInParent<MoreSettingsToggleItem>();
            if (item == null || !item.isActiveAndEnabled)
                continue;
            if (!ActiveItems.Contains(item))
                continue;

            // 优先点到复选框碰撞体；点到条目其它碰撞体也算（若有）
            int order = 0;
            if (item.checkboxRenderer != null)
                order = item.checkboxRenderer.sortingOrder;
            if (best == null || order >= bestOrder)
            {
                best = item;
                bestOrder = order;
            }
        }

        return best;
    }

    private static Vector2 ScreenToWorld2D(Camera camera, Vector2 screenPosition)
    {
        float depth = Mathf.Abs(camera.transform.position.z);
        if (depth < 0.01f)
            depth = 10f;

        Vector3 world = camera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, depth));
        return new Vector2(world.x, world.y);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (titleText == null)
            titleText = GetComponentInChildren<TextMesh>(true);
        if (checkboxRenderer == null)
        {
            Transform box = transform.Find("Checkbox");
            if (box != null)
                checkboxRenderer = box.GetComponent<SpriteRenderer>();
        }

        if (checkboxCollider == null && checkboxRenderer != null)
            checkboxCollider = checkboxRenderer.GetComponent<Collider2D>();
    }
#endif
}
