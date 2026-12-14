#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// 打包时确保成就墙 TextMesh 裁切 Shader 不会被剥离。
/// </summary>
public static class TextMeshRectClipShaderInclude
{
    private static readonly string[] AlwaysIncludedShaderPaths =
    {
        "Assets/Scripts/Shaders/TextMeshRectClip.shader",
        "Assets/Scripts/Shaders/TextMeshToastExcludeClip.shader",
        "Assets/Scripts/Shaders/GrayscaleTintSprite.shader",
    };

    [InitializeOnLoadMethod]
    private static void EnsureOnEditorLoad()
    {
        for (int i = 0; i < AlwaysIncludedShaderPaths.Length; i++)
            EnsureAlwaysIncluded(AlwaysIncludedShaderPaths[i]);
    }

    public class BuildPreprocessor : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            for (int i = 0; i < AlwaysIncludedShaderPaths.Length; i++)
                EnsureAlwaysIncluded(AlwaysIncludedShaderPaths[i]);
        }
    }

    private static void EnsureAlwaysIncluded(string shaderAssetPath)
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderAssetPath);
        if (shader == null)
            return;

        Object graphicsSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0];
        if (graphicsSettings == null)
            return;

        SerializedObject so = new SerializedObject(graphicsSettings);
        SerializedProperty shaders = so.FindProperty("m_AlwaysIncludedShaders");
        if (shaders == null || !shaders.isArray)
            return;

        for (int i = 0; i < shaders.arraySize; i++)
        {
            if (shaders.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                return;
        }

        shaders.InsertArrayElementAtIndex(shaders.arraySize);
        shaders.GetArrayElementAtIndex(shaders.arraySize - 1).objectReferenceValue = shader;
        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }
}
#endif
