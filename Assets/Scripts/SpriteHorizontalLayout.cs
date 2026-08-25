using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 世界空间 Sprite 子物体的水平自动布局（无需 Canvas / RectTransform）。
/// 按子物体 SpriteRenderer 宽度（或固定宽度）+ 间距排列 localPosition.x。
/// </summary>
[ExecuteAlways]
[DefaultExecutionOrder(100)]
[AddComponentMenu("Tetris/Sprite Horizontal Layout")]
public class SpriteHorizontalLayout : MonoBehaviour
{
    public enum HorizontalAlign
    {
        [InspectorName("左对齐")] Left = 0,
        [InspectorName("居中")] Center = 1,
        [InspectorName("右对齐")] Right = 2,
    }

    [Header("排列")]
    [ChineseLabel("水平对齐")]
    [SerializeField] private HorizontalAlign horizontalAlign = HorizontalAlign.Center;

    [ChineseLabel("子物体间距")]
    [SerializeField] private float spacing = 0.1f;

    [ChineseLabel("左内边距")]
    [SerializeField] private float paddingLeft;

    [ChineseLabel("右内边距")]
    [SerializeField] private float paddingRight;

    [Header("子物体")]
    [ChineseLabel("包含未激活子物体")]
    [SerializeField] private bool includeInactive = true;

    [ChineseLabel("保持子物体Y")]
    [SerializeField] private bool preserveChildY = true;

    [ChineseLabel("保持子物体Z")]
    [SerializeField] private bool preserveChildZ = true;

    [Header("宽度")]
    [ChineseLabel("无Sprite时用固定宽")]
    [SerializeField, Min(0f)] private float fallbackChildWidth = 1f;

    [ChineseLabel("运行时自动重建")]
    [SerializeField] private bool rebuildOnAwake = true;

    [ChineseLabel("排列后启用子精灵")]
    [SerializeField] private bool ensureChildSpritesVisible = true;

    private readonly List<Transform> _children = new List<Transform>(16);
    private readonly List<float> _widths = new List<float>(16);

    private void Awake()
    {
        if (rebuildOnAwake)
            RebuildLayout();
    }

    private void OnEnable()
    {
        LayoutEditMode.Changed += OnLayoutEditModeChanged;
        RebuildLayout();
    }

    private void OnDisable()
    {
        LayoutEditMode.Changed -= OnLayoutEditModeChanged;
    }

    private void OnTransformChildrenChanged()
    {
        RebuildLayout();
    }

    private void OnLayoutEditModeChanged(bool _)
    {
        if (ensureChildSpritesVisible)
            ApplyDirectChildSpriteVisibility();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (fallbackChildWidth < 0f)
            fallbackChildWidth = 0f;

        if (GetComponent<LayoutEditPanelElement>() != null)
        {
            Debug.LogWarning(
                "[SpriteHorizontalLayout] 同物体上的 Layout Edit Panel Element 会在非编辑布局时隐藏子精灵。" +
                "Option 等布局容器请移除该组件。",
                this);
        }

        if (transform is RectTransform && GetComponentInParent<Canvas>() != null)
        {
            Debug.LogWarning(
                "[SpriteHorizontalLayout] 父级在 Canvas 下时，SpriteRenderer 子物体可能无法显示。" +
                "请改用普通 Transform 世界空间父物体。",
                this);
        }

        RebuildLayout();
    }
#endif

    /// <summary>立即按当前参数重排直接子物体。</summary>
    public void RebuildLayout()
    {
        CollectDirectChildren();
        if (_children.Count == 0)
            return;

        _widths.Clear();
        float totalWidth = paddingLeft + paddingRight;
        for (int i = 0; i < _children.Count; i++)
        {
            float w = MeasureChildWidth(_children[i]);
            _widths.Add(w);
            totalWidth += w;
            if (i > 0)
                totalWidth += spacing;
        }

        float cursor = paddingLeft;
        switch (horizontalAlign)
        {
            case HorizontalAlign.Center:
                cursor = -totalWidth * 0.5f + paddingLeft;
                break;
            case HorizontalAlign.Right:
                cursor = -totalWidth + paddingLeft;
                break;
        }

        for (int i = 0; i < _children.Count; i++)
        {
            Transform child = _children[i];
            if (child == null)
                continue;

            float w = _widths[i];
            float x = cursor + w * 0.5f;
            Vector3 local = child.localPosition;
            local.x = x;
            if (!preserveChildY)
                local.y = 0f;
            if (!preserveChildZ)
                local.z = 0f;
            if (child is RectTransform rectChild)
            {
                Vector2 anchored = rectChild.anchoredPosition;
                anchored.x = x;
                if (!preserveChildY)
                    anchored.y = 0f;
                rectChild.anchoredPosition = anchored;

                if (!preserveChildZ)
                {
                    Vector3 lp = rectChild.localPosition;
                    lp.z = 0f;
                    rectChild.localPosition = lp;
                }
            }
            else
            {
                child.localPosition = local;
            }

            cursor += w + spacing;
        }

        if (ensureChildSpritesVisible)
            ApplyDirectChildSpriteVisibility();
    }

    /// <summary>排列完成后，确保直接子物体的 Sprite 可见（排除「切换OreUI显示」在非编辑态）。</summary>
    private void ApplyDirectChildSpriteVisibility()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child == null)
                continue;

            SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
            if (sr == null)
                continue;

            GameControlButton button = child.GetComponent<GameControlButton>();
            if (button != null &&
                button.Action == GameControlButton.ActionType.ToggleOreuiVisibility &&
                !LayoutEditMode.IsEditing)
            {
                sr.enabled = false;
                continue;
            }

            sr.enabled = true;
        }
    }

    private void CollectDirectChildren()
    {
        _children.Clear();
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child == null)
                continue;
            if (!includeInactive && !child.gameObject.activeSelf)
                continue;
            _children.Add(child);
        }
    }

    private float MeasureChildWidth(Transform child)
    {
        if (child == null)
            return fallbackChildWidth;

        SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
        if (sr == null)
            sr = child.GetComponentInChildren<SpriteRenderer>(true);
        if (sr == null || sr.sprite == null)
            return fallbackChildWidth;

        float worldWidth = sr.bounds.size.x;
        float parentScaleX = Mathf.Abs(transform.lossyScale.x);
        if (parentScaleX <= 1e-6f)
            return worldWidth;

        return worldWidth / parentScaleX;
    }
}
