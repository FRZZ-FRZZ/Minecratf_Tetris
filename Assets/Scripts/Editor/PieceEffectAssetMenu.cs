using UnityEditor;
using UnityEngine;

/// <summary>
/// 特殊效果资源创建入口（不放在 Create/Tetris 下，避免与材质形状库混在一起）。
/// </summary>
public static class PieceEffectAssetMenu
{
    private const string Root = "Tools/Tetris/特殊效果/";

    [MenuItem(Root + "玻璃", false, 100)]
    private static void CreateGlass() => Create<GlassPieceEffect>("GlassEffect");

    [MenuItem(Root + "随机贴图", false, 100)]
    private static void CreateRandomSprite() => Create<RandomSpritePieceEffect>("RandomSpriteEffect");

    [MenuItem(Root + "Dirt Special Effect", false, 101)]
    private static void CreateDirt() => Create<DirtSpecialEffect>("DirtSpecialEffect");

    [MenuItem(Root + "Follow-Up Shape", false, 102)]
    private static void CreateFollowUp() => Create<FollowUpShapeEffect>("FollowUpShapeEffect");

    [MenuItem(Root + "Obsidian Special Effect", false, 103)]
    private static void CreateObsidian() => Create<ObsidianSpecialEffect>("ObsidianSpecialEffect");

    [MenuItem(Root + "TNT Special Effect", false, 104)]
    private static void CreateTnt() => Create<TntSpecialEffect>("TntSpecialEffect");

    [MenuItem(Root + "TNT 爆炸表", false, 104)]
    private static void CreateTntBlastTable() => Create<TntBlastTable>("TntBlastTable");

    [MenuItem(Root + "火焰配置", false, 105)]
    private static void CreateFireProfile() => Create<FireProfile>("FireProfile");

    [MenuItem(Root + "地狱岩", false, 106)]
    private static void CreateNetherrack() => Create<NetherrackSpecialEffect>("NetherrackSpecialEffect");

    [MenuItem(Root + "可燃", false, 107)]
    private static void CreateCombustible() => Create<CombustibleSpecialEffect>("CombustibleSpecialEffect");

    [MenuItem(Root + "红石", false, 108)]
    private static void CreateRedstone() => Create<RedstoneSpecialEffect>("RedstoneSpecialEffect");

    [MenuItem(Root + "红石灯", false, 109)]
    private static void CreateRedstoneLamp() => Create<RedstoneLampSpecialEffect>("RedstoneLampSpecialEffect");

    [MenuItem(Root + "粘液块", false, 110)]
    private static void CreateSlimeBlock() => Create<SlimeBlockSpecialEffect>("SlimeBlockSpecialEffect");

    [MenuItem(Root + "树木", false, 111)]
    private static void CreateTree() => Create<TreeSpecialEffect>("TreeSpecialEffect");

    [MenuItem(Root + "沙子", false, 112)]
    private static void CreateSand() => Create<SandSpecialEffect>("SandSpecialEffect");

    [MenuItem(Root + "仙人掌", false, 112)]
    private static void CreateCactus() => Create<CactusSpecialEffect>("CactusSpecialEffect");

    [MenuItem(Root + "铁砧", false, 112)]
    private static void CreateAnvil() => Create<AnvilSpecialEffect>("AnvilSpecialEffect");

    [MenuItem(Root + "下界合金", false, 112)]
    private static void CreateNetherite() => Create<NetheriteSpecialEffect>("NetheriteSpecialEffect");

    [MenuItem(Root + "命令方块", false, 112)]
    private static void CreateCommandBlock() => Create<CommandBlockSpecialEffect>("CommandBlockSpecialEffect");

    [MenuItem(Root + "脚手架", false, 112)]
    private static void CreateScaffolding() => Create<ScaffoldingSpecialEffect>("ScaffoldingSpecialEffect");

    [MenuItem(Root + "基岩", false, 113)]
    private static void CreateBedrock() => Create<BedrockSpecialEffect>("BedrockSpecialEffect");

    [MenuItem(Root + "铜块", false, 114)]
    private static void CreateCopper() => Create<CopperSpecialEffect>("CopperSpecialEffect");

    [MenuItem(Root + "海绵", false, 114)]
    private static void CreateSponge() => Create<SpongeSpecialEffect>("SpongeSpecialEffect");

    [MenuItem(Root + "海晶灯", false, 114)]
    private static void CreateSeaLantern() => Create<SeaLanternSpecialEffect>("SeaLanternSpecialEffect");

    [MenuItem(Root + "冰块", false, 114)]
    private static void CreateIce() => Create<IceSpecialEffect>("IceSpecialEffect");

    [MenuItem(Root + "水", false, 115)]
    private static void CreateWater() => Create<WaterSpecialEffect>("WaterSpecialEffect");

    [MenuItem(Root + "熔岩", false, 116)]
    private static void CreateLava() => Create<LavaSpecialEffect>("LavaSpecialEffect");

    [MenuItem(Root + "硫方怪", false, 117)]
    private static void CreateSulfurMonster() => Create<SulfurMonsterSpecialEffect>("SulfurMonsterSpecialEffect");

    private static void Create<T>(string defaultName) where T : ScriptableObject
    {
        string dir = "Assets";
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

        string path = AssetDatabase.GenerateUniqueAssetPath($"{dir}/{defaultName}.asset");
        var asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();
        EditorUtility.FocusProjectWindow();
        Selection.activeObject = asset;
    }
}
