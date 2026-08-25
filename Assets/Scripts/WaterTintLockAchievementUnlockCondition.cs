using System;
using UnityEngine;

/// <summary>
/// 在指定灰度映射颜色 ID 下锁定水方块时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "WaterTintLockAchievementUnlockCondition",
    menuName = "Tetris/水着色锁定解锁条件",
    order = 8)]
public class WaterTintLockAchievementUnlockCondition : AchievementUnlockCondition
{
    [ChineseLabel("灰度映射颜色ID")]
    [SerializeField] private string requiredTintId;

    public string RequiredTintId => requiredTintId;

    public override string GetSummary()
    {
        string id = string.IsNullOrWhiteSpace(requiredTintId) ? "?" : requiredTintId.Trim();
        return $"锁定水方块（着色 ID：{id}）";
    }

    public override void OnPieceLocked(AchievementSystem system, PieceShape lockedShape)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        if (!IsWaterPiece(lockedShape))
            return;

        if (!MatchesRequiredTintId(lockedShape.animatedGrayscaleTintId))
            return;

        system.TryUnlock(def);
    }

    public bool MatchesRequiredTintId(string tintId)
    {
        if (string.IsNullOrWhiteSpace(requiredTintId))
            return false;

        return string.Equals(
            requiredTintId.Trim(),
            tintId?.Trim() ?? string.Empty,
            StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsWaterPiece(PieceShape shape)
    {
        if (shape == null)
            return false;

        if (string.Equals(shape.effectId, PieceShape.EffectWater, StringComparison.Ordinal))
            return true;

        return shape.sourceLibrary != null
               && shape.sourceLibrary.TryGetEffect<WaterSpecialEffect>(out _);
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();

        if (string.IsNullOrWhiteSpace(requiredTintId))
        {
            Debug.LogWarning(
                $"[{name}] 未填写「灰度映射颜色ID」，水着色锁定成就不会触发。",
                this);
        }
    }
#endif
}
