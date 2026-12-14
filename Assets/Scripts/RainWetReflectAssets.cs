using UnityEngine;

/// <summary>
/// 湿反光材质 / Shader 静态资源解析。
/// </summary>
public static class RainWetReflectAssets
{
    public const string ShaderName = "Tetris/Rain Wet Reflect Sprite";
    public const string DefaultMaterialAssetPath = "Assets/Materials/RainWetReflect.mat";

    private static Material _defaultTemplate;

    public static Material ResolveDefaultTemplate()
    {
        if (_defaultTemplate != null)
            return _defaultTemplate;

#if UNITY_EDITOR
        _defaultTemplate = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialAssetPath);
        if (_defaultTemplate == null)
            Debug.LogWarning($"[RainWetReflect] 编辑器未找到材质：{DefaultMaterialAssetPath}");
#else
        _defaultTemplate = Resources.Load<Material>("Materials/RainWetReflect");
#endif
        return _defaultTemplate;
    }
}
