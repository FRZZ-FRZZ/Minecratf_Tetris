using UnityEditor;
using UnityEngine;

/// <summary>
/// TNT 爆炸范围表：Inspector 内可点击编辑相对格子。
/// </summary>
[CustomPropertyDrawer(typeof(TntBlastShape))]
public class TntBlastShapeDrawer : PropertyDrawer
{
    private const float CellSize = 22f;
    private const float CellPad = 2f;

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        SerializedProperty extentProp = property.FindPropertyRelative("extent");
        int extent = extentProp != null ? Mathf.Max(0, extentProp.intValue) : 2;
        int side = extent * 2 + 1;
        float grid = side * (CellSize + CellPad) + CellPad;
        return EditorGUIUtility.singleLineHeight * 4f + 12f + grid + 24f;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        SerializedProperty extentProp = property.FindPropertyRelative("extent");
        SerializedProperty cellsProp = property.FindPropertyRelative("cells");
        SerializedProperty initProp = property.FindPropertyRelative("initialized");
        if (extentProp == null || cellsProp == null)
            return;

        property.serializedObject.Update();
        EditorGUI.BeginProperty(position, label, property);

        if (cellsProp.arraySize == 0)
        {
            ClearAllButCenter(extentProp, cellsProp);
            SetInitialized(initProp);
            Apply(property);
        }

        var header = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        EditorGUI.LabelField(header, "爆炸范围表", EditorStyles.boldLabel);

        Rect row = header;
        row.y += EditorGUIUtility.singleLineHeight + 2f;

        EditorGUI.BeginChangeCheck();
        int newExtent = EditorGUI.IntField(row, "范围半宽(格)", Mathf.Max(0, extentProp.intValue));
        if (EditorGUI.EndChangeCheck())
        {
            extentProp.intValue = Mathf.Max(0, newExtent);
            EnsureArray(extentProp, cellsProp);
            SetInitialized(initProp);
            Apply(property);
        }

        EnsureArray(extentProp, cellsProp);

        row.y += EditorGUIUtility.singleLineHeight + 4f;
        float btnW = (row.width - 8f) / 3f;
        var b1 = new Rect(row.x, row.y, btnW, EditorGUIUtility.singleLineHeight);
        var b2 = new Rect(row.x + btnW + 4f, row.y, btnW, EditorGUIUtility.singleLineHeight);
        var b3 = new Rect(row.x + (btnW + 4f) * 2f, row.y, btnW, EditorGUIUtility.singleLineHeight);

        if (GUI.Button(b1, "切比雪夫填充"))
        {
            FillChebyshev(extentProp, cellsProp);
            SetInitialized(initProp);
            Apply(property);
        }

        if (GUI.Button(b2, "只留中心"))
        {
            ClearAllButCenter(extentProp, cellsProp);
            SetInitialized(initProp);
            Apply(property);
        }

        if (GUI.Button(b3, "全选"))
        {
            FillAll(extentProp, cellsProp);
            SetInitialized(initProp);
            Apply(property);
        }

        row.y += EditorGUIUtility.singleLineHeight + 4f;
        int marked = CountMarked(cellsProp);
        EditorGUI.LabelField(
            new Rect(row.x, row.y, row.width, EditorGUIUtility.singleLineHeight),
            $"红格=炸掉（已选 {marked}）· ★=TNT 中心 · 上=+Y · 改完请保存资源 Ctrl+S",
            EditorStyles.miniLabel);

        row.y += EditorGUIUtility.singleLineHeight + 4f;
        if (DrawGrid(row, extentProp, cellsProp, initProp))
            Apply(property);

        EditorGUI.EndProperty();
    }

    private static void Apply(SerializedProperty property)
    {
        property.serializedObject.ApplyModifiedProperties();
        if (property.serializedObject.targetObject != null)
            EditorUtility.SetDirty(property.serializedObject.targetObject);
    }

    private static void SetInitialized(SerializedProperty initProp)
    {
        if (initProp != null)
            initProp.boolValue = true;
    }

    private static int CountMarked(SerializedProperty cellsProp)
    {
        int n = 0;
        for (int i = 0; i < cellsProp.arraySize; i++)
        {
            if (cellsProp.GetArrayElementAtIndex(i).boolValue)
                n++;
        }

        return n;
    }

    /// <returns>是否有格子被点击修改。</returns>
    private static bool DrawGrid(
        Rect origin,
        SerializedProperty extentProp,
        SerializedProperty cellsProp,
        SerializedProperty initProp)
    {
        int extent = Mathf.Max(0, extentProp.intValue);
        int side = extent * 2 + 1;
        float step = CellSize + CellPad;
        bool changed = false;

        for (int row = 0; row < side; row++)
        {
            int dy = extent - row;
            for (int col = 0; col < side; col++)
            {
                int dx = col - extent;
                int index = (dy + extent) * side + (dx + extent);
                if (index < 0 || index >= cellsProp.arraySize)
                    continue;

                var cellRect = new Rect(
                    origin.x + CellPad + col * step,
                    origin.y + CellPad + row * step,
                    CellSize,
                    CellSize);

                bool isCenter = dx == 0 && dy == 0;
                bool on = cellsProp.GetArrayElementAtIndex(index).boolValue;

                Color prev = GUI.backgroundColor;
                if (isCenter)
                    GUI.backgroundColor = new Color(1f, 0.55f, 0.2f);
                else if (on)
                    GUI.backgroundColor = new Color(0.95f, 0.35f, 0.25f);
                else
                    GUI.backgroundColor = new Color(0.35f, 0.35f, 0.35f);

                string label = isCenter ? "★" : "";
                if (GUI.Button(cellRect, label) && !isCenter)
                {
                    var p = cellsProp.GetArrayElementAtIndex(index);
                    p.boolValue = !p.boolValue;
                    SetInitialized(initProp);
                    changed = true;
                }

                GUI.backgroundColor = prev;
            }
        }

        return changed;
    }

    private static void EnsureArray(SerializedProperty extentProp, SerializedProperty cellsProp)
    {
        int extent = Mathf.Max(0, extentProp.intValue);
        int side = extent * 2 + 1;
        int len = side * side;

        if (cellsProp.arraySize == len)
        {
            int center = extent * side + extent;
            if (center >= 0 && center < cellsProp.arraySize)
                cellsProp.GetArrayElementAtIndex(center).boolValue = true;
            return;
        }

        bool[] old = null;
        int oldE = 0;
        if (cellsProp.arraySize > 0)
        {
            int oldSide = Mathf.RoundToInt(Mathf.Sqrt(cellsProp.arraySize));
            if (oldSide * oldSide == cellsProp.arraySize)
            {
                oldE = (oldSide - 1) / 2;
                old = new bool[cellsProp.arraySize];
                for (int i = 0; i < cellsProp.arraySize; i++)
                    old[i] = cellsProp.GetArrayElementAtIndex(i).boolValue;
            }
        }

        cellsProp.arraySize = len;
        for (int dy = -extent; dy <= extent; dy++)
        {
            for (int dx = -extent; dx <= extent; dx++)
            {
                int index = (dy + extent) * side + (dx + extent);
                bool value = dx == 0 && dy == 0;
                if (old != null && Mathf.Abs(dx) <= oldE && Mathf.Abs(dy) <= oldE)
                {
                    int oldSide = oldE * 2 + 1;
                    int oldIndex = (dy + oldE) * oldSide + (dx + oldE);
                    if (oldIndex >= 0 && oldIndex < old.Length)
                        value = old[oldIndex] || value;
                }

                cellsProp.GetArrayElementAtIndex(index).boolValue = value;
            }
        }
    }

    private static void FillChebyshev(SerializedProperty extentProp, SerializedProperty cellsProp)
    {
        EnsureArray(extentProp, cellsProp);
        int extent = Mathf.Max(0, extentProp.intValue);
        int side = extent * 2 + 1;
        for (int dy = -extent; dy <= extent; dy++)
        {
            for (int dx = -extent; dx <= extent; dx++)
            {
                int index = (dy + extent) * side + (dx + extent);
                cellsProp.GetArrayElementAtIndex(index).boolValue =
                    Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) <= extent;
            }
        }
    }

    private static void FillAll(SerializedProperty extentProp, SerializedProperty cellsProp)
    {
        EnsureArray(extentProp, cellsProp);
        for (int i = 0; i < cellsProp.arraySize; i++)
            cellsProp.GetArrayElementAtIndex(i).boolValue = true;
    }

    private static void ClearAllButCenter(SerializedProperty extentProp, SerializedProperty cellsProp)
    {
        EnsureArray(extentProp, cellsProp);
        int extent = Mathf.Max(0, extentProp.intValue);
        int side = extent * 2 + 1;
        for (int i = 0; i < cellsProp.arraySize; i++)
            cellsProp.GetArrayElementAtIndex(i).boolValue = false;
        int center = extent * side + extent;
        if (center >= 0 && center < cellsProp.arraySize)
            cellsProp.GetArrayElementAtIndex(center).boolValue = true;
    }
}
