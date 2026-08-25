using UnityEngine;

/// <summary>
/// 棋盘上同时存在指定标签的多种不同来源形状库时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "LibraryTagOnBoardAchievementUnlockCondition",
    menuName = "Tetris/形状库标签场上解锁条件",
    order = 6)]
public class LibraryTagOnBoardAchievementUnlockCondition : AchievementUnlockCondition
{
    [ChineseLabel("形状库标签")]
    [SerializeField] private string requiredLibraryTag = "wool";

    [ChineseLabel("需要不同库数量")]
    [SerializeField, Min(1)] private int requiredDistinctLibraryCount = 4;

    public string RequiredLibraryTag => requiredLibraryTag;

    public int RequiredDistinctLibraryCount => requiredDistinctLibraryCount;

    public override string GetSummary()
    {
        string tag = string.IsNullOrWhiteSpace(requiredLibraryTag) ? "?" : requiredLibraryTag.Trim();
        return $"场上同时存在 ≥ {requiredDistinctLibraryCount} 种「{tag}」形状库";
    }

    public override void OnBoardCompositionChanged(AchievementSystem system, TetrisBoard board)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || board == null || system.IsUnlocked(def))
            return;

        if (string.IsNullOrWhiteSpace(requiredLibraryTag))
            return;

        if (board.CountDistinctSourceLibrariesWithTag(requiredLibraryTag) >= requiredDistinctLibraryCount)
            system.TryUnlock(def);
    }
}
