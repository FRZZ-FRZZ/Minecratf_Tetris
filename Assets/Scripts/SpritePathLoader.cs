using UnityEngine;

/// <summary>
/// 根据 PieceShape.spritePath 加载 Sprite。
/// 编辑器下可用 Assets 路径；打包后请将贴图放在 Resources 下。
/// </summary>
public static class SpritePathLoader
{
    public static Sprite Load(string spritePath)
    {
        if (string.IsNullOrWhiteSpace(spritePath))
            return null;

        string normalized = spritePath.Replace('\\', '/');

#if UNITY_EDITOR
        var editorSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(normalized);
        if (editorSprite != null)
            return editorSprite;
#endif

        string resourcesPath = normalized;
        if (resourcesPath.StartsWith("Assets/"))
            resourcesPath = resourcesPath.Substring("Assets/".Length);
        if (resourcesPath.StartsWith("Resources/"))
            resourcesPath = resourcesPath.Substring("Resources/".Length);

        int ext = resourcesPath.LastIndexOf('.');
        if (ext >= 0)
            resourcesPath = resourcesPath.Substring(0, ext);

        return Resources.Load<Sprite>(resourcesPath);
    }
}
