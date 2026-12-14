using UnityEditor;
using UnityEngine;

public static class AchievementAssetMenu
{
    private const string Root = "Tools/Tetris/成就/";

    [MenuItem(Root + "成就定义", false, 0)]
    private static void CreateAchievementDefinition() => Create<AchievementDefinition>("Achievement");

    [MenuItem(Root + "锁定形状解锁条件", false, 1)]
    private static void CreateLockShapeUnlockCondition() =>
        Create<LockShapeAchievementUnlockCondition>("LockShapeAchievementUnlockCondition");

    [MenuItem(Root + "TNT爆炸解锁条件", false, 2)]
    private static void CreateTntExplosionUnlockCondition() =>
        Create<TntExplosionAchievementUnlockCondition>("TntExplosionAchievementUnlockCondition");

    [MenuItem(Root + "地狱传送门解锁条件", false, 3)]
    private static void CreateNetherPortalUnlockCondition() =>
        Create<NetherPortalAchievementUnlockCondition>("NetherPortalAchievementUnlockCondition");

    [MenuItem(Root + "红石灯解锁条件", false, 4)]
    private static void CreateRedstoneLampUnlockCondition() =>
        Create<RedstoneLampAchievementUnlockCondition>("RedstoneLampAchievementUnlockCondition");

    [MenuItem(Root + "各行不重复消行解锁条件", false, 5)]
    private static void CreateUniqueLineClearUnlockCondition() =>
        Create<UniqueLineClearAchievementUnlockCondition>("UniqueLineClearAchievementUnlockCondition");

    [MenuItem(Root + "标签贴图场上解锁条件", false, 6)]
    private static void CreateLibraryTagOnBoardUnlockCondition() =>
        Create<LibraryTagOnBoardAchievementUnlockCondition>("LibraryTagOnBoardAchievementUnlockCondition");

    [MenuItem(Root + "燃烧爆发解锁条件", false, 7)]
    private static void CreateBurnBurstUnlockCondition() =>
        Create<BurnBurstAchievementUnlockCondition>("BurnBurstAchievementUnlockCondition");

    [MenuItem(Root + "水着色锁定解锁条件", false, 8)]
    private static void CreateWaterTintLockUnlockCondition() =>
        Create<WaterTintLockAchievementUnlockCondition>("WaterTintLockAchievementUnlockCondition");

    [MenuItem(Root + "史莱姆被吞噬解锁条件", false, 9)]
    private static void CreateSlimeDevouredUnlockCondition() =>
        Create<SlimeDevouredAchievementUnlockCondition>("SlimeDevouredAchievementUnlockCondition");

    [MenuItem(Root + "硫方怪吞噬解锁条件", false, 10)]
    private static void CreateSulfurDevourUnlockCondition() =>
        Create<SulfurDevourAchievementUnlockCondition>("SulfurDevourAchievementUnlockCondition");

    [MenuItem(Root + "天气持续解锁条件", false, 11)]
    private static void CreateWeatherHoldUnlockCondition() =>
        Create<WeatherHoldAchievementUnlockCondition>("WeatherHoldAchievementUnlockCondition");

    [MenuItem(Root + "打雷解锁条件", false, 12)]
    private static void CreateLightningStrikeUnlockCondition() =>
        Create<LightningStrikeAchievementUnlockCondition>("LightningStrikeAchievementUnlockCondition");

    [MenuItem(Root + "铁砧砸穿解锁条件", false, 13)]
    private static void CreateAnvilSmashUnlockCondition() =>
        Create<AnvilSmashAchievementUnlockCondition>("AnvilSmashAchievementUnlockCondition");

    [MenuItem(Root + "铁砧落坚固块解锁条件", false, 14)]
    private static void CreateAnvilIndestructibleLandUnlockCondition() =>
        Create<AnvilIndestructibleLandAchievementUnlockCondition>(
            "AnvilIndestructibleLandAchievementUnlockCondition");

    [MenuItem(Root + "禁用全部形状后硬降解锁条件", false, 15)]
    private static void CreateAllShapesDisabledLockUnlockCondition() =>
        Create<AllShapesDisabledLockAchievementUnlockCondition>(
            "AllShapesDisabledLockAchievementUnlockCondition");

    [MenuItem(Root + "水熔岩成黑曜石解锁条件", false, 16)]
    private static void CreateLavaWaterObsidianUnlockCondition() =>
        Create<LavaWaterObsidianAchievementUnlockCondition>(
            "LavaWaterObsidianAchievementUnlockCondition");

    [MenuItem(Root + "无旋转达分解锁条件", false, 17)]
    private static void CreateNoRotateScoreUnlockCondition() =>
        Create<NoRotateScoreAchievementUnlockCondition>(
            "NoRotateScoreAchievementUnlockCondition");

    [MenuItem(Root + "玻璃胃解锁条件", false, 18)]
    private static void CreateGlassDevourLineClearUnlockCondition() =>
        Create<GlassDevourLineClearAchievementUnlockCondition>(
            "GlassDevourLineClearAchievementUnlockCondition");

    [MenuItem(Root + "脚手架塌落消行解锁条件", false, 19)]
    private static void CreateScaffoldingCollapseLineClearUnlockCondition() =>
        Create<ScaffoldingCollapseLineClearAchievementUnlockCondition>(
            "ScaffoldingCollapseLineClearAchievementUnlockCondition");

    [MenuItem(Root + "海绵吸水解锁条件", false, 20)]
    private static void CreateSpongeWetUnlockCondition() =>
        Create<SpongeWetAchievementUnlockCondition>(
            "SpongeWetAchievementUnlockCondition");

    [MenuItem(Root + "沙尘暴解锁条件", false, 21)]
    private static void CreateSandFallLineClearUnlockCondition() =>
        Create<SandFallLineClearAchievementUnlockCondition>(
            "SandFallLineClearAchievementUnlockCondition");

    [MenuItem(Root + "命令方块锁定解锁条件", false, 22)]
    private static void CreateCommandBlockLockUnlockCondition() =>
        Create<CommandBlockLockAchievementUnlockCondition>(
            "CommandBlockLockAchievementUnlockCondition");

    [MenuItem(Root + "命令方块生成消行解锁条件", false, 23)]
    private static void CreateCommandBlockSpawnLineClearUnlockCondition() =>
        Create<CommandBlockSpawnLineClearAchievementUnlockCondition>(
            "CommandBlockSpawnLineClearAchievementUnlockCondition");

    [MenuItem(Root + "命令方块双倍效率解锁条件", false, 24)]
    private static void CreateCommandBlockRedstoneBoostUnlockCondition() =>
        Create<CommandBlockRedstoneBoostAchievementUnlockCondition>(
            "CommandBlockRedstoneBoostAchievementUnlockCondition");

    [MenuItem(Root + "同步全部解锁条件绑定", false, 30)]
    private static void SyncAllUnlockConditionBindings()
    {
        int count = AchievementImportUtility.SyncAllDefinitionUnlockConditions();
        Debug.Log($"[成就] 已同步 {count} 个成就定义的解锁条件绑定。");
    }

    private static void Create<T>(string defaultName) where T : ScriptableObject
    {
        string dir = "Assets/Achievement";
        if (Selection.activeObject != null)
        {
            string selectedPath = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (!string.IsNullOrEmpty(selectedPath))
            {
                if (AssetDatabase.IsValidFolder(selectedPath))
                    dir = selectedPath;
                else
                {
                    string parent = System.IO.Path.GetDirectoryName(selectedPath);
                    if (!string.IsNullOrEmpty(parent))
                        dir = parent.Replace('\\', '/');
                }
            }
        }

        var asset = ScriptableObject.CreateInstance<T>();
        string path = AssetDatabase.GenerateUniqueAssetPath($"{dir}/{defaultName}.asset");
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();
        EditorUtility.FocusProjectWindow();
        Selection.activeObject = asset;
    }
}
