using UnityEngine;

/// <summary>
/// 挂在更多设置面板根物体上：开关面板级碰撞体。
/// 不管理 <see cref="MoreSettingsToggleItem"/> 上的复选框碰撞（由条目自己负责）。
/// </summary>
[AddComponentMenu("Tetris/More Settings Panel Element")]
public class MoreSettingsPanelElement : MonoBehaviour
{
    [Header("碰撞")]
    [ChineseLabel("碰撞体列表")]
    [SerializeField] private Collider[] colliders3D;

    [ChineseLabel("2D碰撞体列表")]
    [SerializeField] private Collider2D[] colliders2D;

    private void Awake()
    {
        RecaptureColliders();
        Refresh(MoreSettingsMode.IsOpen);
    }

    private void OnEnable()
    {
        MoreSettingsMode.Changed += Refresh;
        RecaptureColliders();
        Refresh(MoreSettingsMode.IsOpen);
    }

    private void OnDisable()
    {
        MoreSettingsMode.Changed -= Refresh;
    }

    private void Refresh(bool open)
    {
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

    private void RecaptureColliders()
    {
        Collider[] all3D = GetComponentsInChildren<Collider>(true);
        Collider2D[] all2D = GetComponentsInChildren<Collider2D>(true);

        var list3D = new System.Collections.Generic.List<Collider>(all3D.Length);
        for (int i = 0; i < all3D.Length; i++)
        {
            if (all3D[i] == null)
                continue;
            if (all3D[i].GetComponentInParent<MoreSettingsToggleItem>() != null)
                continue;
            list3D.Add(all3D[i]);
        }

        var list2D = new System.Collections.Generic.List<Collider2D>(all2D.Length);
        for (int i = 0; i < all2D.Length; i++)
        {
            if (all2D[i] == null)
                continue;
            if (all2D[i].GetComponentInParent<MoreSettingsToggleItem>() != null)
                continue;
            list2D.Add(all2D[i]);
        }

        colliders3D = list3D.ToArray();
        colliders2D = list2D.ToArray();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        RecaptureColliders();
    }
#endif
}
