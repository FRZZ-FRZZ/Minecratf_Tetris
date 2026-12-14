using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(AchievementSystem))]
public class AchievementSystemEditor : Editor
{
    private const string DefaultImportFolder = "Assets/Achievement";

    private void OnEnable()
    {
        EnsureUnlockConditionsBoundOnAchievements();
    }

    public override void OnInspectorGUI()
    {
        if (DrawDefaultInspector())
            EnsureUnlockConditionsBoundOnAchievements();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("导入", EditorStyles.boldLabel);

        var system = (AchievementSystem)target;
        if (GUILayout.Button("一键导入文件夹及子文件夹成就"))
        {
            string folderPath = ResolveImportFolderPath(system);
            if (AchievementImportUtility.TryImportFromFolder(system, folderPath, out string message))
                Debug.Log($"[AchievementSystem] {message}", system);
            else
                Debug.LogWarning($"[AchievementSystem] {message}", system);
        }

        DrawRuntimeWarnings(system);
    }

    private void EnsureUnlockConditionsBoundOnAchievements()
    {
        var so = serializedObject;
        SerializedProperty achievementsProp = so.FindProperty("achievements");
        if (achievementsProp == null || !achievementsProp.isArray)
            return;

        bool changed = false;
        for (int i = 0; i < achievementsProp.arraySize; i++)
        {
            var def = achievementsProp.GetArrayElementAtIndex(i).objectReferenceValue as AchievementDefinition;
            if (def == null || def.UnlockCondition != null)
                continue;

            AchievementImportUtility.BindUnlockConditionToDefinition(def);
            changed = true;
        }

        if (changed)
            so.Update();
    }

    private static void DrawRuntimeWarnings(AchievementSystem system)
    {
        var so = new SerializedObject(system);
        SerializedProperty achievementsProp = so.FindProperty("achievements");
        if (achievementsProp == null || !achievementsProp.isArray || achievementsProp.arraySize == 0)
            return;

        int missingConditionCount = 0;
        for (int i = 0; i < achievementsProp.arraySize; i++)
        {
            var def = achievementsProp.GetArrayElementAtIndex(i).objectReferenceValue as AchievementDefinition;
            if (def == null)
                continue;
            if (def.UnlockCondition == null)
                missingConditionCount++;
        }

        if (missingConditionCount > 0)
        {
            EditorGUILayout.HelpBox(
                $"列表中有 {missingConditionCount} 个成就未找到同级解锁条件资源，运行时不会触发。\n" +
                "请确认成就文件夹内存在解锁条件 .asset，或使用菜单 Tools/Tetris/成就/同步全部解锁条件绑定。",
                MessageType.Warning);
        }
    }

    private static string ResolveImportFolderPath(AchievementSystem system)
    {
        var so = new SerializedObject(system);
        SerializedProperty folderProp = so.FindProperty("achievementImportFolder");
        if (folderProp != null && folderProp.objectReferenceValue != null)
        {
            string path = AssetDatabase.GetAssetPath(folderProp.objectReferenceValue);
            if (!string.IsNullOrEmpty(path) && AssetDatabase.IsValidFolder(path))
                return path;
        }

        return DefaultImportFolder;
    }
}

/// <summary>
/// 从指定文件夹递归收集成就定义与同级解锁条件，写入 AchievementSystem。
/// </summary>
public static class AchievementImportUtility
{
    public static bool TryImportFromFolder(
        AchievementSystem system,
        string folderPath,
        out string message)
    {
        message = string.Empty;
        if (system == null)
        {
            message = "AchievementSystem 为空。";
            return false;
        }

        if (string.IsNullOrWhiteSpace(folderPath) || !AssetDatabase.IsValidFolder(folderPath))
        {
            message = $"文件夹无效：{folderPath}";
            return false;
        }

        string[] defGuids = AssetDatabase.FindAssets("t:AchievementDefinition", new[] { folderPath });
        if (defGuids.Length == 0)
        {
            message = $"文件夹内未找到成就定义：{folderPath}";
            return false;
        }

        var definitions = new List<AchievementDefinition>(defGuids.Length);
        for (int i = 0; i < defGuids.Length; i++)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(defGuids[i]);
            var def = AssetDatabase.LoadAssetAtPath<AchievementDefinition>(assetPath);
            if (def != null)
                definitions.Add(def);
        }

        definitions.Sort(CompareDefinitionPath);

        for (int i = 0; i < definitions.Count; i++)
            BindUnlockConditionToDefinition(definitions[i]);

        Undo.RecordObject(system, "导入成就");
        var so = new SerializedObject(system);
        SetArray(so, "achievements", definitions);
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(system);

        message = $"已从 {folderPath} 导入 {definitions.Count} 个成就。";
        return true;
    }

    private static int CompareDefinitionPath(AchievementDefinition a, AchievementDefinition b)
    {
        string pathA = a != null ? AssetDatabase.GetAssetPath(a) : string.Empty;
        string pathB = b != null ? AssetDatabase.GetAssetPath(b) : string.Empty;
        return string.Compare(pathA, pathB, StringComparison.OrdinalIgnoreCase);
    }

    private static void CollectConditionsForDefinition(
        AchievementDefinition definition,
        List<AchievementUnlockCondition> buffer)
    {
        if (definition == null)
            return;

        string assetPath = AssetDatabase.GetAssetPath(definition);
        string folder = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
        if (string.IsNullOrEmpty(folder))
            return;

        string[] condGuids = AssetDatabase.FindAssets("t:ScriptableObject", new[] { folder });
        for (int i = 0; i < condGuids.Length; i++)
        {
            string condPath = AssetDatabase.GUIDToAssetPath(condGuids[i]);
            if (string.IsNullOrEmpty(condPath) ||
                string.Equals(condPath, assetPath, StringComparison.OrdinalIgnoreCase))
                continue;

            var condition = AssetDatabase.LoadAssetAtPath<AchievementUnlockCondition>(condPath);
            if (condition == null)
                continue;

            AchievementDefinition bound = condition.Achievement;
            if (bound != null && bound != definition)
                continue;

            if (!buffer.Contains(condition))
                buffer.Add(condition);
        }
    }

    private static void SetArray<T>(SerializedObject so, string propertyName, List<T> items) where T : UnityEngine.Object
    {
        SerializedProperty arrayProp = so.FindProperty(propertyName);
        if (arrayProp == null || !arrayProp.isArray)
            return;

        arrayProp.arraySize = items.Count;
        for (int i = 0; i < items.Count; i++)
            arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    public static void BindUnlockConditionToDefinition(AchievementDefinition definition)
    {
        if (definition == null)
            return;

        var matched = new List<AchievementUnlockCondition>(1);
        CollectConditionsForDefinition(definition, matched);

        var so = new SerializedObject(definition);
        SerializedProperty conditionProp = so.FindProperty("unlockCondition");
        if (conditionProp == null)
            return;

        UnityEngine.Object next = matched.Count > 0 ? matched[0] : null;
        if (conditionProp.objectReferenceValue == next)
            return;

        conditionProp.objectReferenceValue = next;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(definition);
    }

    public static int SyncAllDefinitionUnlockConditions(string rootFolder = "Assets/Achievement")
    {
        if (string.IsNullOrWhiteSpace(rootFolder) || !AssetDatabase.IsValidFolder(rootFolder))
            return 0;

        string[] guids = AssetDatabase.FindAssets("t:AchievementDefinition", new[] { rootFolder });
        int synced = 0;
        for (int i = 0; i < guids.Length; i++)
        {
            var def = AssetDatabase.LoadAssetAtPath<AchievementDefinition>(
                AssetDatabase.GUIDToAssetPath(guids[i]));
            if (def == null)
                continue;

            BindUnlockConditionToDefinition(def);
            synced++;
        }

        AssetDatabase.SaveAssets();
        return synced;
    }
}
