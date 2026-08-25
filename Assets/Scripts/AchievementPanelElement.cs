using UnityEngine;

/// <summary>
/// 挂在屏外成就墙控件上：非成就墙态禁用碰撞，避免误点；成就墙态才可点击。
/// </summary>
[AddComponentMenu("Tetris/Achievement Panel Element")]
public class AchievementPanelElement : MonoBehaviour
{
    [Header("碰撞")]
    [ChineseLabel("碰撞体列表")]
    [SerializeField] private Collider[] colliders3D;

    [ChineseLabel("2D碰撞体列表")]
    [SerializeField] private Collider2D[] colliders2D;

    private void OnEnable()
    {
        AchievementViewMode.Changed += Refresh;
        Refresh(AchievementViewMode.IsOpen);
    }

    private void OnDisable()
    {
        AchievementViewMode.Changed -= Refresh;
    }

    private void Awake()
    {
        CaptureCollidersIfNeeded();
    }

    private void Refresh(bool open)
    {
        CaptureCollidersIfNeeded();
        SetCollidersEnabled(open);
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

    private void CaptureCollidersIfNeeded()
    {
        if (colliders3D == null || colliders3D.Length == 0)
            colliders3D = GetComponents<Collider>();

        if (colliders2D == null || colliders2D.Length == 0)
            colliders2D = GetComponents<Collider2D>();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        CaptureCollidersIfNeeded();
    }
#endif
}
