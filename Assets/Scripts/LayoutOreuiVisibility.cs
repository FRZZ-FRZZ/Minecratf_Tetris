using UnityEngine;

/// <summary>
/// 挂在 OreUI 根物体上：按全局开关隐藏/显示贴图（状态会保持），碰撞体不受影响。
/// </summary>
[AddComponentMenu("Tetris/Layout Oreui Visibility")]
public class LayoutOreuiVisibility : MonoBehaviour
{
    [Header("目标")]
    [ChineseLabel("目标根(空=自身)")]
    [SerializeField] private Transform targetRoot;

    private SpriteRenderer[] _sprites;
    private MeshRenderer[] _meshRenderers;
    private LineRenderer[] _lineRenderers;

    private void OnEnable()
    {
        LayoutEditMode.Changed += OnEditModeChanged;
        LayoutEditMode.OreuiVisibilityChanged += OnOreuiVisibilityChanged;
        ApplyVisibility();
    }

    private void OnDisable()
    {
        LayoutEditMode.Changed -= OnEditModeChanged;
        LayoutEditMode.OreuiVisibilityChanged -= OnOreuiVisibilityChanged;
    }

    private void Awake()
    {
        CacheRenderers();
    }

    private void OnEditModeChanged(bool _)
    {
        ApplyVisibility();
    }

    private void OnOreuiVisibilityChanged(bool _)
    {
        ApplyVisibility();
    }

    private void ApplyVisibility()
    {
        CacheRenderers();
        SetRenderersVisible(LayoutEditMode.IsOreuiVisible);
    }

    private void SetRenderersVisible(bool visible)
    {
        if (_sprites != null)
        {
            for (int i = 0; i < _sprites.Length; i++)
            {
                SpriteRenderer sr = _sprites[i];
                if (sr != null)
                    sr.enabled = visible;
            }
        }

        if (_meshRenderers != null)
        {
            for (int i = 0; i < _meshRenderers.Length; i++)
            {
                MeshRenderer mr = _meshRenderers[i];
                if (mr != null)
                    mr.enabled = visible;
            }
        }

        if (_lineRenderers != null)
        {
            for (int i = 0; i < _lineRenderers.Length; i++)
            {
                LineRenderer lr = _lineRenderers[i];
                if (lr != null)
                    lr.enabled = visible;
            }
        }
    }

    private void CacheRenderers()
    {
        Transform root = targetRoot != null ? targetRoot : transform;
        _sprites = root.GetComponentsInChildren<SpriteRenderer>(true);
        _meshRenderers = root.GetComponentsInChildren<MeshRenderer>(true);
        _lineRenderers = root.GetComponentsInChildren<LineRenderer>(true);

        if (_lineRenderers != null && _lineRenderers.Length > 0)
        {
            int keep = 0;
            for (int i = 0; i < _lineRenderers.Length; i++)
            {
                LineRenderer lr = _lineRenderers[i];
                if (lr == null)
                    continue;
                if (lr.gameObject.name == "LayoutEditOutline")
                    continue;
                _lineRenderers[keep++] = lr;
            }

            if (keep == 0)
                _lineRenderers = System.Array.Empty<LineRenderer>();
            else if (keep < _lineRenderers.Length)
                System.Array.Resize(ref _lineRenderers, keep);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        CacheRenderers();
    }
#endif
}
