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

    [MenuItem(Root + "形状库标签场上解锁条件", false, 6)]
    private static void CreateLibraryTagOnBoardUnlockCondition() =>
        Create<LibraryTagOnBoardAchievementUnlockCondition>("LibraryTagOnBoardAchievementUnlockCondition");

    [MenuItem(Root + "燃烧爆发解锁条件", false, 7)]
    private static void CreateBurnBurstUnlockCondition() =>
        Create<BurnBurstAchievementUnlockCondition>("BurnBurstAchievementUnlockCondition");

    [MenuItem(Root + "水着色锁定解锁条件", false, 8)]
    private static void CreateWaterTintLockUnlockCondition() =>
        Create<WaterTintLockAchievementUnlockCondition>("WaterTintLockAchievementUnlockCondition");

    [MenuItem(Root + "同步全部解锁条件绑定", false, 20)]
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
