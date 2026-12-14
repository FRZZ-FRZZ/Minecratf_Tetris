using UnityEditor;
using UnityEngine;

/// <summary>
/// 雨天湿反光材质 Inspector：分组与参数名均为中文。
/// 噪波显现参数改由 Weather Runtime（雨天控制器）配置，此处不显示。
/// </summary>
public sealed class RainWetReflectShaderGUI : ShaderGUI
{
    private static readonly GUIContent MainTexLabel = new GUIContent("精灵纹理");
    private static readonly GUIContent ColorLabel = new GUIContent("染色");
    private static readonly GUIContent ReflectColorLabel = new GUIContent("反光颜色");
    private static readonly GUIContent IntensityLabel = new GUIContent("反光强度");
    private static readonly GUIContent ScrollSpeedLabel = new GUIContent("滚动速度");
    private static readonly GUIContent BandFrequencyLabel = new GUIContent("条带频率");
    private static readonly GUIContent BandSharpnessLabel = new GUIContent("条带锐度");
    private static readonly GUIContent SparkThresholdLabel = new GUIContent("闪点阈值");
    private static readonly GUIContent SeedLabel = new GUIContent("随机种子");
    private static readonly GUIContent PixelSnapLabel = new GUIContent("像素对齐");

    public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
    {
        if (materialEditor == null || properties == null)
            return;

        materialEditor.SetDefaultGUIWidths();

        EditorGUILayout.LabelField("基础", EditorStyles.boldLabel);
        DrawProp(materialEditor, properties, "_MainTex", MainTexLabel);
        DrawProp(materialEditor, properties, "_Color", ColorLabel);

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("反光", EditorStyles.boldLabel);
        DrawProp(materialEditor, properties, "_ReflectColor", ReflectColorLabel);
        DrawProp(materialEditor, properties, "_Intensity", IntensityLabel);
        DrawProp(materialEditor, properties, "_ScrollSpeed", ScrollSpeedLabel);
        DrawProp(materialEditor, properties, "_BandFrequency", BandFrequencyLabel);
        DrawProp(materialEditor, properties, "_BandSharpness", BandSharpnessLabel);
        DrawProp(materialEditor, properties, "_SparkThreshold", SparkThresholdLabel);
        DrawProp(materialEditor, properties, "_Seed", SeedLabel);

        EditorGUILayout.Space(6f);
        EditorGUILayout.HelpBox(
            "噪波纹理 / 噪波缩放大小 / 显现软边等请在场景中的 Weather Runtime（雨天控制器）里配置。",
            MessageType.Info);

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("其它", EditorStyles.boldLabel);
        DrawProp(materialEditor, properties, "PixelSnap", PixelSnapLabel);

        EditorGUILayout.Space(8f);
        materialEditor.RenderQueueField();
        materialEditor.EnableInstancingField();
        materialEditor.DoubleSidedGIField();
    }

    private static void DrawProp(
        MaterialEditor editor,
        MaterialProperty[] properties,
        string name,
        GUIContent label)
    {
        MaterialProperty prop = FindProperty(name, properties, false);
        if (prop == null)
            return;

        editor.ShaderProperty(prop, label);
    }
}
