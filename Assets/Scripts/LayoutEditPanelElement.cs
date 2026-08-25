using UnityEngine;

/// <summary>
/// 挂在其它「仅编辑态可用」按钮上：非编辑态隐藏并禁用碰撞。
/// 「切换OreUI显示」类型的 GameControlButton 已内置同样逻辑，无需再挂本组件。
/// </summary>
[AddComponentMenu("Tetris/Layout Edit Panel Element")]
public class LayoutEditPanelElement : MonoBehaviour
{
    [Header("显示")]
    [ChineseLabel("隐藏子物体精灵")]
    [SerializeField] private bool hideChildSprites = true;

    [ChineseLabel("精灵渲染列表")]
    [SerializeField] private SpriteRenderer[] spriteRenderers;

    [Header("碰撞")]
    [ChineseLabel("碰撞体列表")]
    [SerializeField] private Collider[] colliders3D;

    [ChineseLabel("2D碰撞体列表")]
    [SerializeField] private Collider2D[] colliders2D;

    private void OnEnable()
    {
        LayoutEditMode.Changed += Refresh;
        Refresh(LayoutEditMode.IsEditing);
    }

    private void OnDisable()
    {
        LayoutEditMode.Changed -= Refresh;
    }

    private void Awake()
    {
        CaptureIfNeeded();
    }

    private void Refresh(bool editing)
    {
        CaptureIfNeeded();

#if UNITY_EDITOR
        // 编辑 Scene 里始终显示贴图，便于摆放 Option 等布局容器
        if (!Application.isPlaying)
        {
            SetSpritesVisible(true);
            SetCollidersEnabled(editing);
            return;
        }
#endif

        SetSpritesVisible(editing);
        SetCollidersEnabled(editing);
    }

    private void SetSpritesVisible(bool visible)
    {
        if (spriteRenderers == null)
            return;

        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            if (spriteRenderers[i] != null)
                spriteRenderers[i].enabled = visible;
        }
    }

    private void SetCollidersEnabled(bool enabled)
    {
        if (colliders3D != null)
        {
            for (int i = 0; i < colliders3D.Length; i++)
            {
                if (colliders3D[i] != null)
                    colliders3D[i].enabled = enabled;
            }
        }

        if (colliders2D != null)
        {
            for (int i = 0; i < colliders2D.Length; i++)
            {
                if (colliders2D[i] != null)
                    colliders2D[i].enabled = enabled;
            }
        }
    }

    private void CaptureIfNeeded()
    {
        if (spriteRenderers == null || spriteRenderers.Length == 0)
        {
            spriteRenderers = hideChildSprites
                ? GetComponentsInChildren<SpriteRenderer>(true)
                : GetComponents<SpriteRenderer>();
        }

        if (colliders3D == null || colliders3D.Length == 0)
            colliders3D = GetComponentsInChildren<Collider>(true);

        if (colliders2D == null || colliders2D.Length == 0)
            colliders2D = GetComponentsInChildren<Collider2D>(true);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        CaptureIfNeeded();

        if (GetComponent<SpriteHorizontalLayout>() != null && hideChildSprites)
        {
            Debug.LogWarning(
                "[LayoutEditPanelElement] 与 Sprite Horizontal Layout 同物体且「隐藏子物体精灵」开启时，" +
                "会关掉 Option 下所有子按钮贴图。布局容器请移除本组件，或取消「隐藏子物体精灵」。",
                this);
        }
    }
#endif
}
