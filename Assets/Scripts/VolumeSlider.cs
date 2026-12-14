using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 音量滑条：默认不可滑动调音（Thumb 不随拖动移动）；拖动时可用失败同款底部文字弹出提示。
/// 触控由 <see cref="ProcessPointerInput"/> 统一处理。
/// </summary>
[AddComponentMenu("Tetris/Volume Slider")]
public class VolumeSlider : MonoBehaviour
{
    private const int MousePointerId = -1;

    private static readonly List<VolumeSlider> ActiveSliders = new List<VolumeSlider>();
    private static readonly Dictionary<int, VolumeSlider> PointerOwners = new Dictionary<int, VolumeSlider>();
    private static bool IgnoreMouseUntilRelease;

    [Header("通道")]
    [ChineseLabel("音量通道")]
    [SerializeField] private VolumeChannel channel = VolumeChannel.Master;

    [Header("调音")]
    [ChineseLabel("允许滑动调音")]
    [SerializeField] private bool allowVolumeAdjust;

    [Header("拖动提示")]
    [ChineseLabel("底部文字")]
    [SerializeField] private BottomText bottomText;

    [ChineseLabel("拖动提示文案")]
    [SerializeField] private string dragHintMessage = string.Empty;

    [ChineseLabel("提示延迟(秒)")]
    [SerializeField, Min(0f)] private float dragHintDelay;

    [Header("尺寸")]
    [ChineseLabel("轨道长度")]
    [SerializeField, Min(0.5f)] private float trackLength = 3.2f;

    [ChineseLabel("轨道厚度")]
    [SerializeField, Min(0.05f)] private float trackThickness = 0.35f;

    [ChineseLabel("滑块大小")]
    [SerializeField, Min(0.05f)] private float thumbSize = 0.55f;

    [Header("外观")]
    [ChineseLabel("轨道精灵")]
    [SerializeField] private Sprite trackSprite;

    [ChineseLabel("滑块精灵")]
    [SerializeField] private Sprite thumbSprite;

    [ChineseLabel("轨道颜色")]
    [SerializeField] private Color trackColor = new Color(0.35f, 0.35f, 0.35f, 0.95f);

    [ChineseLabel("滑块颜色")]
    [SerializeField] private Color thumbColor = Color.white;

    [ChineseLabel("排序")]
    [SerializeField] private int sortingOrder = 30;

    [Header("引用")]
    [ChineseLabel("轨道")]
    [SerializeField] private Transform track;

    [ChineseLabel("滑块")]
    [SerializeField] private Transform thumb;

    [ChineseLabel("触控摄像机")]
    [SerializeField] private Camera pointerCamera;

    private static Sprite _fallbackSprite;

    private SpriteRenderer _trackRenderer;
    private SpriteRenderer _thumbRenderer;
    private BoxCollider2D _hitCollider;
    private bool _dragging;
    private float _dragOffsetX;
    private bool _hintShownThisDrag;
    private bool _thumbForcedHidden;

    public VolumeChannel Channel => channel;

    private void OnEnable()
    {
        if (!ActiveSliders.Contains(this))
            ActiveSliders.Add(this);
        AudioVolumeStore.Changed += RefreshFromStore;
        EnsureVisuals();
        RefreshFromStore();
    }

    private void OnDisable()
    {
        ActiveSliders.Remove(this);
        AudioVolumeStore.Changed -= RefreshFromStore;
        ReleaseAllPointersFor(this);
        _dragging = false;
        _hintShownThisDrag = false;
    }

    private void Awake()
    {
        ResolveBottomText();
        EnsureVisuals();
        RefreshFromStore();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        trackLength = Mathf.Max(0.5f, trackLength);
        trackThickness = Mathf.Max(0.05f, trackThickness);
        thumbSize = Mathf.Max(0.05f, thumbSize);
        dragHintDelay = Mathf.Max(0f, dragHintDelay);
        if (!Application.isPlaying)
            return;
        EnsureVisuals();
        RefreshFromStore();
    }
#endif

    /// <summary>由 GameUI 在音量设置打开时每帧调用，与操控按钮同一套触控路由。</summary>
    public static void ProcessPointerInput(Camera camera)
    {
        if (camera == null)
            camera = Camera.main;
        if (camera == null || ActiveSliders.Count == 0)
            return;

        if (!VolumeSettingsMode.IsOpen)
        {
            CancelAllInteraction();
            return;
        }

        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase == TouchPhase.Began)
                BeginPointer(camera, touch.fingerId, touch.position);
            else if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)
                MovePointer(camera, touch.fingerId, touch.position);
        }

        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                EndPointer(touch.fingerId);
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
        else if (Input.GetMouseButton(0))
            MovePointer(camera, MousePointerId, Input.mousePosition);
        else if (Input.GetMouseButtonUp(0))
            EndPointer(MousePointerId);
    }

    /// <summary>退出音量设置时取消全部拖拽。</summary>
    public static void CancelAllInteraction()
    {
        if (PointerOwners.Count == 0)
            return;

        var owners = new List<VolumeSlider>(PointerOwners.Count);
        foreach (KeyValuePair<int, VolumeSlider> pair in PointerOwners)
        {
            if (pair.Value != null && !owners.Contains(pair.Value))
                owners.Add(pair.Value);
        }

        PointerOwners.Clear();
        for (int i = 0; i < owners.Count; i++)
            owners[i].EndDrag();
    }

    public void EnsureVisuals()
    {
        // 只补缺引用/组件，不改写场景里已摆好的 Track/Thumb 位置与缩放
        if (track == null)
        {
            Transform existing = transform.Find("Track");
            if (existing != null)
                track = existing;
            else
            {
                track = new GameObject("Track").transform;
                track.SetParent(transform, false);
                track.localPosition = Vector3.zero;
            }
        }

        if (thumb == null)
        {
            Transform existing = transform.Find("Thumb");
            if (existing != null)
                thumb = existing;
            else
            {
                thumb = new GameObject("Thumb").transform;
                thumb.SetParent(transform, false);
            }
        }

        _trackRenderer = track.GetComponent<SpriteRenderer>();
        if (_trackRenderer == null)
            _trackRenderer = track.gameObject.AddComponent<SpriteRenderer>();
        _thumbRenderer = thumb.GetComponent<SpriteRenderer>();
        if (_thumbRenderer == null)
            _thumbRenderer = thumb.gameObject.AddComponent<SpriteRenderer>();

        // 仅在未指定精灵时回填；已有场景精灵/缩放则保持不动
        if (trackSprite != null && _trackRenderer.sprite == null)
            _trackRenderer.sprite = trackSprite;
        if (thumbSprite != null && _thumbRenderer.sprite == null)
            _thumbRenderer.sprite = thumbSprite;

        if (_trackRenderer.sprite == null)
            _trackRenderer.sprite = ResolveFallbackSprite();
        if (_thumbRenderer.sprite == null)
            _thumbRenderer.sprite = ResolveFallbackSprite();

        _trackRenderer.color = trackColor;
        _thumbRenderer.color = thumbColor;
        _trackRenderer.sortingOrder = sortingOrder;
        _thumbRenderer.sortingOrder = sortingOrder + 1;

        _hitCollider = GetComponent<BoxCollider2D>();
        if (_hitCollider == null)
        {
            _hitCollider = gameObject.AddComponent<BoxCollider2D>();
            _hitCollider.size = new Vector2(trackLength + thumbSize, Mathf.Max(trackThickness, thumbSize) * 1.4f);
            _hitCollider.offset = Vector2.zero;
        }
    }

    public void RefreshFromStore()
    {
        EnsureVisuals();
        // 始终按存档刷新 Thumb（输入框 / Icon 长按改音量时可见）
        // 拖动滑条且关闭「允许滑动调音」时不会走这里的拖动写音量
        SetThumbNormalized(ReadVolume());
        ApplyThumbVisible();
    }

    /// <summary>按归一化音量(0～1)计算 Thumb 应出现的世界坐标（不移动实际 Thumb）。</summary>
    public Vector3 GetThumbWorldPositionForVolume(float normalized)
    {
        EnsureVisuals();
        float t = Mathf.Clamp01(normalized);
        float x = Mathf.Lerp(-trackLength * 0.5f, trackLength * 0.5f, t);
        Vector3 local = new Vector3(x, 0f, -0.01f);
        return transform.TransformPoint(local);
    }

    /// <summary>长按 Icon 调音时隐藏 Thumb，松手后再显示。</summary>
    public void SetThumbVisible(bool visible)
    {
        _thumbForcedHidden = !visible;
        ApplyThumbVisible();
    }

    /// <summary>复制当前 Thumb 外观用于抛物线飞行（不改变真实 Thumb）。</summary>
    public GameObject CreateFlyingThumbClone(Vector3 worldPosition)
    {
        EnsureVisuals();
        var go = new GameObject("FlyingThumb");
        go.transform.position = worldPosition;
        go.transform.rotation = thumb != null ? thumb.rotation : Quaternion.identity;
        go.transform.localScale = thumb != null ? thumb.lossyScale : Vector3.one;

        SpriteRenderer src = _thumbRenderer;
        if (src == null && thumb != null)
            src = thumb.GetComponent<SpriteRenderer>();

        SpriteRenderer dst = go.AddComponent<SpriteRenderer>();
        if (src != null)
        {
            dst.sprite = src.sprite;
            dst.color = src.color;
            dst.sortingLayerID = src.sortingLayerID;
            dst.sortingOrder = src.sortingOrder + 5;
            go.transform.localScale = src.transform.lossyScale;
        }
        else if (thumbSprite != null)
        {
            dst.sprite = thumbSprite;
            dst.color = thumbColor;
            dst.sortingOrder = sortingOrder + 5;
        }

        return go;
    }

    private void ApplyThumbVisible()
    {
        EnsureVisuals();
        if (thumb != null)
            thumb.gameObject.SetActive(!_thumbForcedHidden);
        if (_thumbRenderer != null)
            _thumbRenderer.enabled = !_thumbForcedHidden;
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

    private void SetThumbNormalized(float normalized)
    {
        if (thumb == null)
            return;

        float t = Mathf.Clamp01(normalized);
        float x = Mathf.Lerp(-trackLength * 0.5f, trackLength * 0.5f, t);
        thumb.localPosition = new Vector3(x, 0f, -0.01f);
    }

    private float WorldXToNormalized(float worldX)
    {
        Vector3 local = transform.InverseTransformPoint(new Vector3(worldX, transform.position.y, transform.position.z));
        float half = trackLength * 0.5f;
        return Mathf.InverseLerp(-half, half, local.x);
    }

    private static void BeginPointer(Camera camera, int pointerId, Vector2 screenPosition)
    {
        if (PointerOwners.ContainsKey(pointerId))
            return;

        VolumeSlider slider = RaycastSlider(camera, screenPosition);
        if (slider == null || !slider.isActiveAndEnabled)
            return;

        PointerOwners[pointerId] = slider;
        slider.BeginDrag(camera, screenPosition);
    }

    private static void MovePointer(Camera camera, int pointerId, Vector2 screenPosition)
    {
        if (!PointerOwners.TryGetValue(pointerId, out VolumeSlider slider) || slider == null)
            return;

        slider.DragTo(camera, screenPosition);
    }

    private static void EndPointer(int pointerId)
    {
        if (!PointerOwners.TryGetValue(pointerId, out VolumeSlider slider))
            return;

        PointerOwners.Remove(pointerId);
        if (slider != null)
            slider.EndDrag();
    }

    private static void ReleaseAllPointersFor(VolumeSlider slider)
    {
        if (slider == null)
            return;

        var remove = new List<int>();
        foreach (KeyValuePair<int, VolumeSlider> pair in PointerOwners)
        {
            if (pair.Value == slider)
                remove.Add(pair.Key);
        }

        for (int i = 0; i < remove.Count; i++)
            PointerOwners.Remove(remove[i]);
    }

    private static VolumeSlider RaycastSlider(Camera camera, Vector2 screenPosition)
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
        VolumeSlider best = null;
        int bestOrder = int.MinValue;

        for (int i = 0; i < count; i++)
        {
            Collider2D col = hits[i];
            if (col == null)
                continue;

            VolumeSlider slider = col.GetComponentInParent<VolumeSlider>();
            if (slider == null || !slider.isActiveAndEnabled)
                continue;

            int order = slider.sortingOrder;
            if (best == null || order >= bestOrder)
            {
                best = slider;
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

    private void BeginDrag(Camera camera, Vector2 screenPosition)
    {
        _dragging = true;
        _hintShownThisDrag = false;
        TryShowDragHint();

        if (!allowVolumeAdjust)
            return;

        Vector2 world = ScreenToWorld2D(camera, screenPosition);
        float thumbWorldX = thumb != null ? thumb.position.x : transform.position.x;
        float norm = WorldXToNormalized(world.x);
        float thumbNorm = WorldXToNormalized(thumbWorldX);
        if (Mathf.Abs(norm - thumbNorm) > 0.08f)
            _dragOffsetX = 0f;
        else
            _dragOffsetX = thumbWorldX - world.x;

        ApplyWorldX(world.x + _dragOffsetX);
    }

    private void DragTo(Camera camera, Vector2 screenPosition)
    {
        if (!_dragging)
            return;

        // 禁用调音时仍保持拖动手势，但不移动 Thumb、不写音量
        if (!allowVolumeAdjust)
            return;

        Vector2 world = ScreenToWorld2D(camera, screenPosition);
        ApplyWorldX(world.x + _dragOffsetX);
    }

    private void EndDrag()
    {
        _dragging = false;
        _dragOffsetX = 0f;
        _hintShownThisDrag = false;
    }

    private void TryShowDragHint()
    {
        if (_hintShownThisDrag)
            return;
        if (string.IsNullOrWhiteSpace(dragHintMessage))
            return;

        ResolveBottomText();
        if (bottomText == null)
            return;

        _hintShownThisDrag = true;
        bottomText.ShowFailStyleMessage(dragHintMessage, dragHintDelay);
    }

    private void ResolveBottomText()
    {
        if (bottomText != null)
            return;

        GameUI ui = FindObjectOfType<GameUI>();
        if (ui != null)
            bottomText = ui.BottomText;

        if (bottomText == null)
            bottomText = FindObjectOfType<BottomText>();
    }

    private void ApplyWorldX(float worldX)
    {
        if (!allowVolumeAdjust)
            return;

        float value = WorldXToNormalized(worldX);
        WriteVolume(value);
        SetThumbNormalized(value);
    }

    private static Sprite ResolveFallbackSprite()
    {
        if (_fallbackSprite != null)
            return _fallbackSprite;

        Texture2D tex = Texture2D.whiteTexture;
        _fallbackSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 1f);
        return _fallbackSprite;
    }
}
