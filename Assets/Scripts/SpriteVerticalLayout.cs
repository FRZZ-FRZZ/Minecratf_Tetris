using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 世界空间 Sprite 子物体的垂直自动布局（无需 Canvas / RectTransform）。
/// 按子物体 SpriteRenderer 高度（或固定高度）+ 间距排列 localPosition.y。
/// </summary>
[ExecuteAlways]
[DefaultExecutionOrder(100)]
[AddComponentMenu("Tetris/Sprite Vertical Layout")]
public class SpriteVerticalLayout : MonoBehaviour
{
    public enum VerticalAlign
    {
        [InspectorName("顶对齐")] Top = 0,
        [InspectorName("居中")] Center = 1,
        [InspectorName("底对齐")] Bottom = 2,
    }

    [Header("排列")]
    [ChineseLabel("垂直对齐")]
    [SerializeField] private VerticalAlign verticalAlign = VerticalAlign.Top;

    [ChineseLabel("子物体间距")]
    [SerializeField] private float spacing = 0.1f;

    [ChineseLabel("上内边距")]
    [SerializeField] private float paddingTop;

    [ChineseLabel("下内边距")]
    [SerializeField] private float paddingBottom;

    [Header("子物体")]
    [ChineseLabel("包含未激活子物体")]
    [SerializeField] private bool includeInactive = true;

    [ChineseLabel("保持子物体X")]
    [SerializeField] private bool preserveChildX = true;

    [ChineseLabel("保持子物体Z")]
    [SerializeField] private bool preserveChildZ = true;

    [Header("高度")]
    [ChineseLabel("无Sprite时用固定高")]
    [SerializeField, Min(0f)] private float fallbackChildHeight = 1f;

    [ChineseLabel("运行时自动重建")]
    [SerializeField] private bool rebuildOnAwake = true;

    [ChineseLabel("排列后启用子精灵")]
    [SerializeField] private bool ensureChildSpritesVisible = true;

    private readonly List<Transform> _children = new List<Transform>(16);
    private readonly List<float> _heights = new List<float>(16);

    private void Awake()
    {
        if (rebuildOnAwake)
            RebuildLayout();
    }

    private void OnEnable()
    {
        RebuildLayout();
    }

    private void OnTransformChildrenChanged()
    {
        RebuildLayout();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (fallbackChildHeight < 0f)
            fallbackChildHeight = 0f;

        if (transform is RectTransform && GetComponentInParent<Canvas>() != null)
        {
            Debug.LogWarning(
                "[SpriteVerticalLayout] 父级在 Canvas 下时，SpriteRenderer 子物体可能无法显示。" +
                "请改用普通 Transform 世界空间父物体。",
                this);
        }

        RebuildLayout();
    }
#endif

    /// <summary>立即按当前参数重排直接子物体（自上而下）。</summary>
    public void RebuildLayout()
    {
        CollectDirectChildren();
        if (_children.Count == 0)
            return;

        _heights.Clear();
        float totalHeight = paddingTop + paddingBottom;
        for (int i = 0; i < _children.Count; i++)
        {
            float h = MeasureChildHeight(_children[i]);
            _heights.Add(h);
            totalHeight += h;
            if (i > 0)
                totalHeight += spacing;
        }

        float cursor = paddingTop;
        switch (verticalAlign)
        {
            case VerticalAlign.Center:
                cursor = totalHeight * 0.5f - paddingBottom;
                break;
            case VerticalAlign.Bottom:
                cursor = totalHeight - paddingBottom;
                break;
            case VerticalAlign.Top:
            default:
                cursor = totalHeight - paddingTop;
                break;
        }

        for (int i = 0; i < _children.Count; i++)
        {
            Transform child = _children[i];
            if (child == null)
                continue;

            float h = _heights[i];
            float y = cursor - h * 0.5f;
            Vector3 local = child.localPosition;
            local.y = y;
            if (!preserveChildX)
                local.x = 0f;
            if (!preserveChildZ)
                local.z = 0f;

            if (child is RectTransform rectChild)
            {
                Vector2 anchored = rectChild.anchoredPosition;
                anchored.y = y;
                if (!preserveChildX)
                    anchored.x = 0f;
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

            cursor -= h + spacing;
        }

        if (ensureChildSpritesVisible)
            ApplyDirectChildSpriteVisibility();
    }

    private void ApplyDirectChildSpriteVisibility()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child == null)
                continue;

            SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
            if (sr != null)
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

    private float MeasureChildHeight(Transform child)
    {
        if (child == null)
            return fallbackChildHeight;

        SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
        if (sr == null)
            sr = child.GetComponentInChildren<SpriteRenderer>(true);
        if (sr == null || sr.sprite == null)
            return fallbackChildHeight;

        float worldHeight = sr.bounds.size.y;
        float parentScaleY = Mathf.Abs(transform.lossyScale.y);
        if (parentScaleY <= 1e-6f)
            return worldHeight;

        return worldHeight / parentScaleY;
    }
}
