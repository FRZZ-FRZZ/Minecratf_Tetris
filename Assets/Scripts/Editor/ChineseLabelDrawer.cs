using UnityEditor;
using UnityEngine;

/// <summary>
/// 中文绘制器：将带 ChineseLabel 的可配置参数以中文显示在 Inspector。
/// </summary>
[CustomPropertyDrawer(typeof(ChineseLabelAttribute))]
public class ChineseLabelDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        var attr = (ChineseLabelAttribute)attribute;
        var content = new GUIContent(attr.Label, string.IsNullOrEmpty(label.tooltip) ? attr.Label : label.tooltip);
        EditorGUI.PropertyField(position, property, content, true);
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        var attr = (ChineseLabelAttribute)attribute;
        var content = new GUIContent(attr.Label);
        return EditorGUI.GetPropertyHeight(property, content, true);
    }
}
