using UnityEngine;

/// <summary>
/// 在 Inspector 中以中文显示字段名称。
/// </summary>
public class ChineseLabelAttribute : PropertyAttribute
{
    public string Label { get; }

    public ChineseLabelAttribute(string label)
    {
        Label = label ?? string.Empty;
    }
}
