using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// 把 Assets/Sprites/Block 同步进 Resources/SplashBlockSpriteCatalog，供 APK 加载。
/// </summary>
public static class SplashBlockSpriteCatalogBuilder
{
    [MenuItem("Tools/Tetris/开屏/同步方块贴图目录(Resources)")]
    public static SplashBlockSpriteCatalog Refresh()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");

        string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { SplashBlockSpriteCatalog.SourceFolder });
        var list = new List<Sprite>(guids != null ? guids.Length : 0);
        if (guids != null)
        {
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path))
                    continue;
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite != null)
                    list.Add(sprite);
            }
        }

        SplashBlockSpriteCatalog catalog =
            AssetDatabase.LoadAssetAtPath<SplashBlockSpriteCatalog>(SplashBlockSpriteCatalog.ResourcesAssetPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<SplashBlockSpriteCatalog>();
            AssetDatabase.CreateAsset(catalog, SplashBlockSpriteCatalog.ResourcesAssetPath);
        }

        catalog.sprites = list.ToArray();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[开屏] 已同步方块贴图目录：{list.Count} 张 → {SplashBlockSpriteCatalog.ResourcesAssetPath}");
        return catalog;
    }
}

/// <summary>打 APK/包前自动同步，避免真机贴图池为空。</summary>
public class SplashBlockSpriteCatalogBuildHook : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        SplashBlockSpriteCatalogBuilder.Refresh();
    }
}
