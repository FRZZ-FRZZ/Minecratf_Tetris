using UnityEngine;

/// <summary>
/// 将指定材质形状库中的形状锁定到棋盘时解锁（按运行时 sourceLibrary 匹配）。
/// </summary>
[CreateAssetMenu(
    fileName = "LockShapeAchievementUnlockCondition",
    menuName = "Tetris/锁定形状解锁条件",
    order = 3)]
public class LockShapeAchievementUnlockCondition : AchievementUnlockCondition
{
    [ChineseLabel("目标形状库")]
    [SerializeField] private PieceShapeLibrary targetShapeLibrary;

    public PieceShapeLibrary TargetShapeLibrary => targetShapeLibrary;

    public override string GetSummary()
    {
        if (targetShapeLibrary == null)
            return "锁定指定形状（未指定形状库）";

        return $"锁定形状库：{targetShapeLibrary.LibraryName}";
    }

    public override void OnPieceLocked(AchievementSystem system, PieceShape lockedShape)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        if (!MatchesTargetShape(lockedShape))
            return;

        system.TryUnlock(def);
    }

    public bool MatchesTargetShape(PieceShape lockedShape)
    {
        if (lockedShape == null || targetShapeLibrary == null)
            return false;

        if (lockedShape.sourceLibrary == targetShapeLibrary)
            return true;

        string targetName = targetShapeLibrary.LibraryName;
        PieceShapeLibrary source = lockedShape.sourceLibrary;
        return !string.IsNullOrEmpty(targetName)
               && source != null
               && string.Equals(source.LibraryName, targetName, System.StringComparison.OrdinalIgnoreCase);
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();

        if (targetShapeLibrary == null)
        {
            Debug.LogWarning(
                $"[{name}] 未指定「目标形状库」，锁定指定方块成就不会触发。",
                this);
            return;
        }

        string conditionPath = UnityEditor.AssetDatabase.GetAssetPath(this);
        string folder = System.IO.Path.GetDirectoryName(conditionPath)?.Replace('\\', '/');
        if (string.IsNullOrEmpty(folder))
            return;

        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:AchievementDefinition", new[] { folder });
        if (guids.Length == 0)
            return;

        var localDef = UnityEditor.AssetDatabase.LoadAssetAtPath<AchievementDefinition>(
            UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]));
        if (localDef == null || Achievement == localDef)
            return;

        string achievementPath = UnityEditor.AssetDatabase.GetAssetPath(Achievement);
        if (!string.IsNullOrEmpty(achievementPath)
            && achievementPath.Replace('\\', '/').StartsWith(folder + "/", System.StringComparison.OrdinalIgnoreCase))
            return;

        Debug.LogWarning(
            $"[{name}] 「成就定义」仍指向 {Achievement?.name}，但同级文件夹内已有 {localDef.name}，请在 Inspector 中改绑。",
            this);
    }
#endif
}
