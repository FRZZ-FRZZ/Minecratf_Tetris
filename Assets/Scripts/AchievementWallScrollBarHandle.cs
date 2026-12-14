using UnityEngine;

/// <summary>
/// 成就墙滚动条碰撞体：将鼠标事件转发给 AchievementWallListScroll。
/// </summary>
[RequireComponent(typeof(Collider2D))]
[AddComponentMenu("Tetris/Achievement Wall Scroll Bar Handle")]
public class AchievementWallScrollBarHandle : MonoBehaviour
{
    public enum HandleKind
    {
        Track = 0,
        Thumb = 1,
    }

    [ChineseLabel("滚动控制器")]
    [SerializeField] private AchievementWallListScroll owner;

    [ChineseLabel("类型")]
    [SerializeField] private HandleKind kind;

    public void Setup(AchievementWallListScroll scroll, HandleKind handleKind)
    {
        owner = scroll;
        kind = handleKind;
    }

    private void OnMouseDown()
    {
        if (owner == null || !owner.AcceptsPointer)
            return;

        Vector3 world = ResolveWorldPoint();
        if (kind == HandleKind.Track)
            owner.NotifyScrollbarTrackPressed(world);
        else
            owner.NotifyScrollbarThumbPressed(world);
    }

    private void OnMouseDrag()
    {
        if (owner == null || !owner.AcceptsPointer || kind != HandleKind.Thumb)
            return;

        owner.NotifyScrollbarDrag(ResolveWorldPoint());
    }

    private void OnMouseUp()
    {
        if (owner == null || kind != HandleKind.Thumb)
            return;

        owner.NotifyScrollbarRelease();
    }

    private static Vector3 ResolveWorldPoint()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return Vector3.zero;

        Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
        world.z = 0f;
        return world;
    }
}
