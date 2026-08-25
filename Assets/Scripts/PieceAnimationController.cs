using UnityEngine;

/// <summary>
/// 已拆分为 PieceHorizontalAnimator / PieceFallAnimator / PieceRotateAnimator。
/// 保留空壳避免旧场景引用丢失；可手动删掉本组件。
/// </summary>
[System.Obsolete("使用 PieceRotateAnimator / PieceFallAnimator / PieceHorizontalAnimator")]
public class PieceAnimationController : MonoBehaviour
{
}
