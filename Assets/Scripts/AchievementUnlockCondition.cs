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

    /// <summary>天气持续累计（由 WeatherRuntime 每帧驱动）。</summary>
    public virtual void OnWeatherHoldTick(
        AchievementSystem system,
        float rainHoldSeconds,
        float snowHoldSeconds)
    {
    }

    /// <summary>打雷（落雷/雷声）时调用。</summary>
    public virtual void OnLightningStrike(AchievementSystem system)
    {
    }

    /// <summary>铁砧一次下落砸穿结束后调用（clearedCount 为本次清除的方块数）。</summary>
    public virtual void OnAnvilSmashFall(AchievementSystem system, int clearedCount)
    {
    }

    /// <summary>铁砧落到基岩或屏障上时调用。</summary>
    public virtual void OnAnvilLandedOnIndestructible(AchievementSystem system)
    {
    }

    /// <summary>自定义形状库禁用全部形状时硬降调用。</summary>
    public virtual void OnHardDropWithAllShapeLibrariesDisabled(AchievementSystem system)
    {
    }

    /// <summary>水与满熔岩反应生成黑曜石时调用。</summary>
    public virtual void OnLavaWaterObsidianCreated(AchievementSystem system)
    {
    }

    /// <summary>分数变化时调用。</summary>
    public virtual void OnScoreChanged(AchievementSystem system, int score)
    {
    }

    /// <summary>消行涉及玻璃被吞噬态格时调用。</summary>
    public virtual void OnGlassDevourLineCleared(AchievementSystem system)
    {
    }

    /// <summary>脚手架连锁掉落后消行时调用。</summary>
    public virtual void OnScaffoldingCollapseLineCleared(AchievementSystem system)
    {
    }

    /// <summary>干海绵变成湿海绵时调用。</summary>
    public virtual void OnSpongeBecameWet(AchievementSystem system)
    {
    }

    /// <summary>沙子下落落地后消行时调用。</summary>
    public virtual void OnSandFallLineCleared(AchievementSystem system)
    {
    }

    /// <summary>消行涉及命令方块生成的方块时调用。</summary>
    public virtual void OnCommandBlockSpawnLineCleared(AchievementSystem system)
    {
    }

    /// <summary>命令方块四邻有红石充能（双倍效率）时调用。</summary>
    public virtual void OnCommandBlockRedstoneBoosted(AchievementSystem system)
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
