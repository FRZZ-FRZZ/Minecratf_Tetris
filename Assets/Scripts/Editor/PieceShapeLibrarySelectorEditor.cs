using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 为 PieceShapeLibrarySelector 提供：扫描文件夹（含子文件夹）下的材质形状库并一键添加。
/// </summary>
[CustomEditor(typeof(PieceShapeLibrarySelector))]
public class PieceShapeLibrarySelectorEditor : Editor
{
    private const string PrefKeyFolder = "PieceShapeLibrarySelectorEditor.ScanFolder.";

    private DefaultAsset _scanFolder;

    private void OnEnable()
    {
        string key = PrefKeyFolder + target.GetInstanceID();
        string path = EditorPrefs.GetString(key, string.Empty);
        if (string.IsNullOrEmpty(path))
            return;

        _scanFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(path);
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("批量扫描形状库", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "指定文件夹后，会扫描其下（含所有子文件夹）的 PieceShapeLibrary，并追加到对应列表（已存在的跳过）。",
            MessageType.Info);

        EditorGUI.BeginChangeCheck();
        _scanFolder = (DefaultAsset)EditorGUILayout.ObjectField(
            "扫描文件夹",
            _scanFolder,
            typeof(DefaultAsset),
            false);
        if (EditorGUI.EndChangeCheck())
        {
            string path = _scanFolder != null ? AssetDatabase.GetAssetPath(_scanFolder) : string.Empty;
            EditorPrefs.SetString(PrefKeyFolder + target.GetInstanceID(), path);
        }

        string folderPath = GetValidFolderPath(_scanFolder);
        bool canScan = !string.IsNullOrEmpty(folderPath);

        using (new EditorGUI.DisabledScope(!canScan))
        {
            if (GUILayout.Button("扫描并添加到「启用的形状库」"))
                ScanAndAdd(folderPath, "libraries");

            if (GUILayout.Button("扫描并添加到「测试形状库」"))
                ScanAndAdd(folderPath, "testLibraries");
        }

        if (_scanFolder != null && !canScan)
        {
            EditorGUILayout.HelpBox(
                "所选对象不是有效的 Assets 文件夹。",
                MessageType.Warning);
        }
    }

    private void ScanAndAdd(string folderPath, string arrayPropertyName)
    {
        PieceShapeLibrary[] found = FindLibrariesUnderFolder(folderPath);
        if (found.Length == 0)
        {
            EditorUtility.DisplayDialog(
                "扫描形状库",
                $"在「{folderPath}」及其子文件夹下未找到 PieceShapeLibrary。",
                "确定");
            return;
        }

        SerializedProperty arrayProp = serializedObject.FindProperty(arrayPropertyName);
        if (arrayProp == null || !arrayProp.isArray)
        {
            Debug.LogError(
                $"[PieceShapeLibrarySelectorEditor] 找不到数组字段：{arrayPropertyName}",
                target);
            return;
        }

        var existing = new HashSet<Object>();
        for (int i = 0; i < arrayProp.arraySize; i++)
        {
            Object obj = arrayProp.GetArrayElementAtIndex(i).objectReferenceValue;
            if (obj != null)
                existing.Add(obj);
        }

        int added = 0;
        serializedObject.Update();
        for (int i = 0; i < found.Length; i++)
        {
            PieceShapeLibrary lib = found[i];
            if (lib == null || !existing.Add(lib))
                continue;

            int index = arrayProp.arraySize;
            arrayProp.arraySize++;
            arrayProp.GetArrayElementAtIndex(index).objectReferenceValue = lib;
            added++;
        }

        serializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(target);

        string listName = arrayPropertyName == "testLibraries" ? "测试形状库" : "启用的形状库";
        EditorUtility.DisplayDialog(
            "扫描形状库",
            $"扫描到 {found.Length} 个库，新增 {added} 个到「{listName}」（跳过重复 {found.Length - added} 个）。",
            "确定");
    }

    private static PieceShapeLibrary[] FindLibrariesUnderFolder(string folderPath)
    {
        string[] guids = AssetDatabase.FindAssets("t:PieceShapeLibrary", new[] { folderPath });
        var list = new List<PieceShapeLibrary>(guids.Length);
        var seen = new HashSet<string>();

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrEmpty(path) || !seen.Add(path))
                continue;

            var lib = AssetDatabase.LoadAssetAtPath<PieceShapeLibrary>(path);
            if (lib != null)
                list.Add(lib);
        }

        list.Sort((a, b) =>
            string.Compare(
                AssetDatabase.GetAssetPath(a),
                AssetDatabase.GetAssetPath(b),
                System.StringComparison.OrdinalIgnoreCase));

        return list.ToArray();
    }

    private static string GetValidFolderPath(DefaultAsset folder)
    {
        if (folder == null)
            return null;

        string path = AssetDatabase.GetAssetPath(folder);
        if (string.IsNullOrEmpty(path))
            return null;

        return AssetDatabase.IsValidFolder(path) ? path : null;
    }
}
