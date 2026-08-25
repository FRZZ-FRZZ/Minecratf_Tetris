using UnityEngine;

/// <summary>
/// 成就解锁条件：与同级文件夹内的 AchievementDefinition 配对使用。
/// </summary>
public abstract class AchievementUnlockCondition : ScriptableObject
{
    [Header("绑定")]
    [ChineseLabel("成就定义")]
    [SerializeField] private AchievementDefinition achievement;

    public AchievementDefinition Achievement => achievement;

    public abstract string GetSummary();

    public virtual void OnPieceLocked(AchievementSystem system, PieceShape lockedShape)
    {
    }

    public virtual void OnTntExploded(AchievementSystem system)
    {
    }

    public virtual void OnNetherPortalActivated(AchievementSystem system)
    {
    }

    public virtual void OnRedstoneLampActivated(AchievementSystem system)
    {
    }

    public virtual void OnUniqueLineCleared(AchievementSystem system)
    {
    }

    public virtual void OnBoardCompositionChanged(AchievementSystem system, TetrisBoard board)
    {
    }

    public virtual void OnBlocksIgnited(AchievementSystem system, int ignitedCount)
    {
    }

#if UNITY_EDITOR
    protected virtual void OnValidate()
    {
        if (achievement != null)
            return;

        string path = UnityEditor.AssetDatabase.GetAssetPath(this);
        if (string.IsNullOrEmpty(path))
            return;

        string folder = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
        if (string.IsNullOrEmpty(folder))
            return;

        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:AchievementDefinition", new[] { folder });
        if (guids.Length == 0)
            return;

        achievement = UnityEditor.AssetDatabase.LoadAssetAtPath<AchievementDefinition>(
            UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]));
    }
#endif
}
