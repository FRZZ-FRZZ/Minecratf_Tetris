using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

/// <summary>
/// 方块形状编辑器：左侧多 Shape 列表，右侧编辑当前项；Sprite/锁定音效全局共用。
/// 可批量导出 JSON，或导出为材质形状库（PieceShapeLibrary）。
/// </summary>
public class PieceShapeEditorWindow : EditorWindow
{
    private const string MenuPath = "Tools/Tetris/Piece Shape Editor";
    private const string PrefsLastJsonDir = "PieceShapeEditor.LastJsonDir";
    private const float CellButtonSize = 36f;
    private const float ListWidth = 180f;

    private class ShapeEntry
    {
        public PieceShape Shape = new PieceShape();
        public string JsonPath = "";
    }

    private readonly List<ShapeEntry> _entries = new List<ShapeEntry>();
    private int _selectedIndex;
    private Sprite _sharedSprite;
    private readonly List<AudioClip> _sharedLockSfxList = new List<AudioClip>();
    private string _sharedSpritePath = "";
    private string _commonName = "NewPiece";
    private Vector2 _listScroll;
    private Vector2 _detailScroll;
    private string _status = "";
    private bool _editPivot;
    private ReorderableList _reorderable;

    [MenuItem(MenuPath)]
    public static void Open()
    {
        var window = GetWindow<PieceShapeEditorWindow>("Piece Shape");
        window.minSize = new Vector2(560f, 480f);
        window.Show();
    }

    private void OnEnable()
    {
        if (_entries.Count == 0)
            AddNewEntry();
        EnsureSelectionValid();
        BuildReorderable();
        RefreshIndexedNames();
        SyncSharedFromUi();
    }

    private void BuildReorderable()
    {
        _reorderable = new ReorderableList(_entries, typeof(ShapeEntry), true, true, true, true)
        {
            drawHeaderCallback = rect => EditorGUI.LabelField(rect, "Shapes"),
            elementHeight = 22f,
            onSelectCallback = list => _selectedIndex = list.index,
            onReorderCallback = _ => RefreshIndexedNames(),
            onAddCallback = _ =>
            {
                AddNewEntry();
                _selectedIndex = _entries.Count - 1;
                RefreshIndexedNames();
                _status = "Added shape.";
            },
            onRemoveCallback = list =>
            {
                if (_entries.Count <= 1)
                {
                    _status = "至少保留一个 Shape。";
                    return;
                }

                int removeAt = list.index;
                _entries.RemoveAt(removeAt);
                if (_selectedIndex >= _entries.Count)
                    _selectedIndex = _entries.Count - 1;
                RefreshIndexedNames();
                _status = "Removed shape.";
            },
            drawElementCallback = (rect, index, active, focused) =>
            {
                if (index < 0 || index >= _entries.Count)
                    return;
                ShapeEntry entry = _entries[index];
                string label = string.IsNullOrWhiteSpace(entry.Shape.name)
                    ? $"(unnamed {index + 1})"
                    : entry.Shape.name;
                int w = entry.Shape != null ? Mathf.Max(1, entry.Shape.weight) : 1;
                rect.y += 2f;
                EditorGUI.LabelField(rect, $"{label}  ×{w}");
            }
        };
    }

    private void OnGUI()
    {
        EnsureSelectionValid();
        if (_reorderable == null)
            BuildReorderable();

        EditorGUILayout.LabelField("Piece Shape Editor（多 Shape）", EditorStyles.boldLabel);
        EditorGUILayout.Space(4f);

        EditorGUI.BeginChangeCheck();
        _commonName = EditorGUILayout.TextField("通用名", _commonName);
        if (EditorGUI.EndChangeCheck())
            RefreshIndexedNames();

        EditorGUILayout.LabelField(
            $"命名规则: {_commonName}1, {_commonName}2, …（按列表顺序，从 1 起）",
            EditorStyles.miniLabel);
        EditorGUILayout.Space(4f);

        using (new EditorGUILayout.HorizontalScope())
        {
            DrawListPane();
            DrawDetailPane();
        }

        EditorGUILayout.Space(8f);
        DrawSharedMeta();
        EditorGUILayout.Space(8f);
        DrawExportImport();

        if (!string.IsNullOrEmpty(_status))
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.HelpBox(_status, MessageType.Info);
        }
    }

    private void DrawListPane()
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(ListWidth)))
        {
            _listScroll = EditorGUILayout.BeginScrollView(_listScroll, GUILayout.Width(ListWidth));
            _reorderable.DoLayoutList();
            EditorGUILayout.EndScrollView();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("复制"))
                    DuplicateSelected();
            }
        }
    }

    private void DrawDetailPane()
    {
        ShapeEntry entry = CurrentEntry;
        if (entry == null)
        {
            EditorGUILayout.HelpBox("没有可编辑的 Shape。", MessageType.Warning);
            return;
        }

        PieceShape shape = entry.Shape;
        shape.EnsureCells();

        _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);

        EditorGUILayout.LabelField("当前 Shape", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Name", shape.name);
        shape.weight = Mathf.Max(1, EditorGUILayout.IntField("权重", shape.weight));

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Shape (4×4)", EditorStyles.boldLabel);
        _editPivot = EditorGUILayout.ToggleLeft(
            "编辑旋转中心（开启后点击格子设置中心）",
            _editPivot);
        EditorGUILayout.LabelField(
            $"旋转中心: ({shape.pivotX}, {shape.pivotY})",
            EditorStyles.miniLabel);
        DrawGrid(shape);

        EditorGUILayout.Space(8f);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Clear 格子"))
            {
                shape.Clear();
                _status = "Cleared cells.";
            }
        }

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField(
            string.IsNullOrEmpty(entry.JsonPath) ? "JSON: (unsaved)" : "JSON: " + entry.JsonPath,
            EditorStyles.miniLabel);

        EditorGUILayout.EndScrollView();
    }

    private void DrawSharedMeta()
    {
        EditorGUILayout.LabelField("共用贴图 / 音效（导出到材质形状库）", EditorStyles.boldLabel);

        EditorGUI.BeginChangeCheck();
        _sharedSprite = (Sprite)EditorGUILayout.ObjectField("Sprite", _sharedSprite, typeof(Sprite), false);
        if (EditorGUI.EndChangeCheck())
        {
            _sharedSpritePath = _sharedSprite != null
                ? AssetDatabase.GetAssetPath(_sharedSprite)
                : "";
            _status = string.IsNullOrEmpty(_sharedSpritePath)
                ? "Shared sprite cleared."
                : "Shared sprite: " + _sharedSpritePath;
        }

        if (!string.IsNullOrEmpty(_sharedSpritePath))
            EditorGUILayout.LabelField("Sprite Path", _sharedSpritePath);

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("锁定音效列表（随机抽取）", EditorStyles.boldLabel);
        DrawSharedLockSfxList();
    }

    private void DrawExportImport()
    {
        EditorGUILayout.LabelField("导入 / 导出", EditorStyles.boldLabel);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Load JSON..."))
                LoadJsonSingle();

            if (GUILayout.Button("Load JSON（多选/文件夹）..."))
                LoadJsonMulti();
        }

        EditorGUILayout.Space(4f);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("导出全部 JSON 到文件夹..."))
                ExportAllJsonToFolder();

            if (GUILayout.Button("导出为材质形状库..."))
                ExportAsShapeLibrary();
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("保存当前项 JSON"))
                SaveCurrentJson();

            if (GUILayout.Button("另存当前项 JSON As..."))
                SaveCurrentJsonAs();
        }
    }

    private void DrawSharedLockSfxList()
    {
        int newCount = Mathf.Max(0, EditorGUILayout.IntField("数量", _sharedLockSfxList.Count));
        while (_sharedLockSfxList.Count < newCount)
            _sharedLockSfxList.Add(null);
        while (_sharedLockSfxList.Count > newCount)
            _sharedLockSfxList.RemoveAt(_sharedLockSfxList.Count - 1);

        for (int i = 0; i < _sharedLockSfxList.Count; i++)
        {
            _sharedLockSfxList[i] = (AudioClip)EditorGUILayout.ObjectField(
                $"音效 {i}",
                _sharedLockSfxList[i],
                typeof(AudioClip),
                false);
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("+ 添加"))
                _sharedLockSfxList.Add(null);

            if (GUILayout.Button("- 移除末项") && _sharedLockSfxList.Count > 0)
                _sharedLockSfxList.RemoveAt(_sharedLockSfxList.Count - 1);
        }
    }

    private void DrawGrid(PieceShape shape)
    {
        for (int displayRow = 0; displayRow < PieceShape.Size; displayRow++)
        {
            int y = PieceShape.Size - 1 - displayRow;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                for (int x = 0; x < PieceShape.Size; x++)
                {
                    bool occupied = shape.GetCell(x, y);
                    bool isPivot = shape.pivotX == x && shape.pivotY == y;
                    var prev = GUI.backgroundColor;
                    if (isPivot)
                        GUI.backgroundColor = new Color(1f, 0.85f, 0.2f);
                    else if (occupied)
                        GUI.backgroundColor = new Color(0.35f, 0.85f, 0.45f);
                    else
                        GUI.backgroundColor = new Color(0.55f, 0.55f, 0.55f);

                    string label = isPivot ? "◎" : (occupied ? "■" : "");
                    if (GUILayout.Button(
                            label,
                            GUILayout.Width(CellButtonSize),
                            GUILayout.Height(CellButtonSize)))
                    {
                        if (_editPivot)
                        {
                            shape.pivotX = x;
                            shape.pivotY = y;
                            shape.ClampPivot();
                            _status = $"旋转中心设为 ({x},{y})";
                        }
                        else
                        {
                            shape.SetCell(x, y, !occupied);
                            _status = $"Toggled ({x},{y})";
                        }
                    }

                    GUI.backgroundColor = prev;
                }

                GUILayout.FlexibleSpace();
            }
        }
    }

    private ShapeEntry CurrentEntry =>
        _selectedIndex >= 0 && _selectedIndex < _entries.Count
            ? _entries[_selectedIndex]
            : null;

    private void EnsureSelectionValid()
    {
        if (_entries.Count == 0)
            AddNewEntry();
        _selectedIndex = Mathf.Clamp(_selectedIndex, 0, _entries.Count - 1);
        if (_reorderable != null)
            _reorderable.index = _selectedIndex;
    }

    private void AddNewEntry()
    {
        var shape = new PieceShape();
        shape.EnsureCells();
        _entries.Add(new ShapeEntry { Shape = shape });
        RefreshIndexedNames();
    }

    private void RefreshIndexedNames()
    {
        string baseName = string.IsNullOrWhiteSpace(_commonName) ? "NewPiece" : _commonName.Trim();
        _commonName = baseName;
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i]?.Shape == null)
                continue;
            _entries[i].Shape.name = baseName + (i + 1);
        }

        Repaint();
    }

    private void DuplicateSelected()
    {
        ShapeEntry cur = CurrentEntry;
        if (cur == null)
            return;

        PieceShape clone = cur.Shape.Clone();
        _entries.Add(new ShapeEntry { Shape = clone });
        _selectedIndex = _entries.Count - 1;
        RefreshIndexedNames();
        _status = "Duplicated.";
    }

    private void ApplySharedMeta(PieceShape shape)
    {
        if (shape == null)
            return;
        shape.spritePath = _sharedSpritePath ?? "";
        shape.lockSfxPaths = CollectSharedLockSfxPaths();
        shape.lockSfxPath = "";
        shape.EnsureCells();
    }

    /// <summary>写入形状库用的 JSON：贴图/音效改由库资源持有，JSON 里清空。</summary>
    private void ApplyShapeOnlyMeta(PieceShape shape)
    {
        if (shape == null)
            return;
        shape.spritePath = "";
        shape.lockSfxPaths = System.Array.Empty<string>();
        shape.lockSfxPath = "";
        shape.EnsureCells();
    }

    private List<AudioClip> CollectSharedLockSfxClips()
    {
        var clips = new List<AudioClip>();
        for (int i = 0; i < _sharedLockSfxList.Count; i++)
        {
            if (_sharedLockSfxList[i] != null)
                clips.Add(_sharedLockSfxList[i]);
        }

        return clips;
    }

    private string[] CollectSharedLockSfxPaths()
    {
        var paths = new List<string>();
        for (int i = 0; i < _sharedLockSfxList.Count; i++)
        {
            if (_sharedLockSfxList[i] == null)
                continue;
            string path = AssetDatabase.GetAssetPath(_sharedLockSfxList[i]);
            if (!string.IsNullOrEmpty(path))
                paths.Add(path);
        }

        return paths.ToArray();
    }

    private void SyncSharedFromUi()
    {
        _sharedSpritePath = _sharedSprite != null
            ? AssetDatabase.GetAssetPath(_sharedSprite)
            : (_sharedSpritePath ?? "");
    }

    private void ClearSharedMeta()
    {
        _sharedSprite = null;
        _sharedSpritePath = "";
        _sharedLockSfxList.Clear();
    }

    private void TryFillSharedFromShape(PieceShape shape)
    {
        if (shape == null)
            return;

        if (string.IsNullOrEmpty(_sharedSpritePath) && !string.IsNullOrEmpty(shape.spritePath))
        {
            _sharedSpritePath = shape.spritePath.Replace('\\', '/');
            _sharedSprite = LoadSpriteAtPath(_sharedSpritePath);
        }

        bool hasSfx = false;
        for (int i = 0; i < _sharedLockSfxList.Count; i++)
        {
            if (_sharedLockSfxList[i] != null)
            {
                hasSfx = true;
                break;
            }
        }

        if (!hasSfx)
        {
            shape.EnsureLockSfxPaths();
            if (shape.lockSfxPaths != null)
            {
                _sharedLockSfxList.Clear();
                for (int i = 0; i < shape.lockSfxPaths.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(shape.lockSfxPaths[i]))
                        continue;
                    string sfxPath = shape.lockSfxPaths[i].Replace('\\', '/');
                    _sharedLockSfxList.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(sfxPath));
                }
            }
        }
    }

    private static Sprite LoadSpriteAtPath(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath))
            return null;

        Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (direct != null)
            return direct;

        Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        if (all == null)
            return null;

        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] is Sprite sp)
                return sp;
        }

        return null;
    }

    private void InferCommonNameFromLoadedShapes()
    {
        if (_entries.Count == 0)
            return;

        string first = _entries[0].Shape != null ? _entries[0].Shape.name : "";
        if (string.IsNullOrWhiteSpace(first))
            return;

        // 若名称形如 xxx1、xxx2… 则抽出通用前缀
        string prefix = first;
        for (int i = first.Length - 1; i >= 0; i--)
        {
            if (!char.IsDigit(first[i]))
            {
                prefix = first.Substring(0, i + 1);
                break;
            }

            if (i == 0)
                prefix = first;
        }

        if (string.IsNullOrWhiteSpace(prefix))
            return;

        bool allMatch = true;
        for (int i = 0; i < _entries.Count; i++)
        {
            string expected = prefix + (i + 1);
            if (_entries[i].Shape == null || _entries[i].Shape.name != expected)
            {
                allMatch = false;
                break;
            }
        }

        if (allMatch)
            _commonName = prefix;
    }

    private void SaveCurrentJson()
    {
        ShapeEntry entry = CurrentEntry;
        if (entry == null)
            return;

        if (string.IsNullOrEmpty(entry.JsonPath))
        {
            SaveCurrentJsonAs();
            return;
        }

        WriteEntryToPath(entry, entry.JsonPath);
    }

    private void SaveCurrentJsonAs()
    {
        ShapeEntry entry = CurrentEntry;
        if (entry == null)
            return;

        string defaultName = string.IsNullOrWhiteSpace(entry.Shape.name)
            ? "PieceShape.json"
            : entry.Shape.name + ".json";

        string path = EditorUtility.SaveFilePanel(
            "Save Piece Shape JSON",
            GetDialogDirectory(entry.JsonPath),
            defaultName,
            "json");

        if (string.IsNullOrEmpty(path))
            return;

        WriteEntryToPath(entry, path);
    }

    private void WriteEntryToPath(ShapeEntry entry, string path)
    {
        RefreshIndexedNames();
        ApplySharedMeta(entry.Shape);
        File.WriteAllText(path, entry.Shape.ToJson(prettyPrint: true));
        entry.JsonPath = path;
        RememberDialogDirectory(path);
        _status = "Saved: " + path;
        AssetDatabase.Refresh();
    }

    private void ExportAllJsonToFolder()
    {
        if (_entries.Count == 0)
        {
            _status = "没有可导出的 Shape。";
            return;
        }

        RefreshIndexedNames();

        string folder = EditorUtility.OpenFolderPanel(
            "选择导出 JSON 的文件夹",
            GetDialogDirectory(null),
            "");
        if (string.IsNullOrEmpty(folder))
            return;

        int written = 0;
        var usedNames = new HashSet<string>();
        for (int i = 0; i < _entries.Count; i++)
        {
            ShapeEntry entry = _entries[i];
            ApplySharedMeta(entry.Shape);
            string fileName = MakeUniqueFileName(entry.Shape.name, usedNames);
            string path = Path.Combine(folder, fileName + ".json");
            File.WriteAllText(path, entry.Shape.ToJson(prettyPrint: true));
            entry.JsonPath = path;
            written++;
        }

        RememberDialogDirectory(Path.Combine(folder, "x"));
        AssetDatabase.Refresh();
        _status = $"已导出 {written} 个 JSON → {folder}";
    }

    private void ExportAsShapeLibrary()
    {
        if (_entries.Count == 0)
        {
            _status = "没有可导出的 Shape。";
            return;
        }

        RefreshIndexedNames();

        string defaultDir = GetDialogDirectory(null);
        if (defaultDir.Replace('\\', '/').StartsWith(Application.dataPath.Replace('\\', '/')))
        {
            // keep under Assets
        }
        else
            defaultDir = Application.dataPath;

        string defaultAssetName = string.IsNullOrWhiteSpace(_commonName)
            ? "MaterialShapeLibrary"
            : SanitizeFileName(_commonName.Trim());

        string assetPath = EditorUtility.SaveFilePanelInProject(
            "导出为材质形状库",
            defaultAssetName,
            "asset",
            "选择 PieceShapeLibrary 保存位置（同目录会写入各 Shape 的 JSON）",
            ToAssetRelativeFolder(defaultDir));

        if (string.IsNullOrEmpty(assetPath))
            return;

        string absoluteAsset = ToAbsolutePath(assetPath);
        string folderAbs = Path.GetDirectoryName(absoluteAsset);
        string folderAsset = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
        if (string.IsNullOrEmpty(folderAbs) || string.IsNullOrEmpty(folderAsset))
        {
            _status = "无效的保存路径。";
            return;
        }

        var textAssets = new List<TextAsset>();
        var fileNames = new List<string>();
        var usedNames = new HashSet<string>();
        for (int i = 0; i < _entries.Count; i++)
        {
            ShapeEntry entry = _entries[i];
            ApplyShapeOnlyMeta(entry.Shape);
            string fileName = MakeUniqueFileName(entry.Shape.name, usedNames);
            fileNames.Add(fileName);
            string jsonAbs = Path.Combine(folderAbs, fileName + ".json");
            File.WriteAllText(jsonAbs, entry.Shape.ToJson(prettyPrint: true));
            entry.JsonPath = jsonAbs;
        }

        AssetDatabase.Refresh();

        for (int i = 0; i < fileNames.Count; i++)
        {
            string jsonAssetPath = $"{folderAsset}/{fileNames[i]}.json";
            var text = AssetDatabase.LoadAssetAtPath<TextAsset>(jsonAssetPath);
            if (text != null)
                textAssets.Add(text);
            else
                Debug.LogWarning($"[PieceShapeEditor] 未能加载 TextAsset: {jsonAssetPath}");
        }

        PieceShapeLibrary library = AssetDatabase.LoadAssetAtPath<PieceShapeLibrary>(assetPath);
        if (library == null)
        {
            library = CreateInstance<PieceShapeLibrary>();
            AssetDatabase.CreateAsset(library, assetPath);
        }

        string libName = string.IsNullOrWhiteSpace(_commonName)
            ? Path.GetFileNameWithoutExtension(assetPath)
            : _commonName.Trim();
        var so = new SerializedObject(library);
        SerializedProperty nameProp = so.FindProperty("libraryName");
        if (nameProp != null)
            nameProp.stringValue = libName;

        SerializedProperty spriteProp = so.FindProperty("pieceSprite");
        if (spriteProp != null)
            spriteProp.objectReferenceValue = _sharedSprite;

        SerializedProperty sfxProp = so.FindProperty("lockSfxClips");
        if (sfxProp != null)
        {
            List<AudioClip> clips = CollectSharedLockSfxClips();
            sfxProp.arraySize = clips.Count;
            for (int i = 0; i < clips.Count; i++)
                sfxProp.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
        }

        SerializedProperty entriesProp = so.FindProperty("shapeEntries");
        if (entriesProp != null)
        {
            entriesProp.arraySize = textAssets.Count;
            for (int i = 0; i < textAssets.Count; i++)
            {
                SerializedProperty entry = entriesProp.GetArrayElementAtIndex(i);
                SerializedProperty json = entry.FindPropertyRelative("jsonAsset");
                SerializedProperty weight = entry.FindPropertyRelative("weight");
                if (json != null)
                    json.objectReferenceValue = textAssets[i];
                if (weight != null)
                {
                    int w = 1;
                    if (i < _entries.Count && _entries[i].Shape != null)
                        w = Mathf.Max(1, _entries[i].Shape.weight);
                    weight.intValue = w;
                }
            }
        }
        else
        {
            // 兼容旧字段名
            SerializedProperty jsonProp = so.FindProperty("shapeJsonAssets");
            if (jsonProp != null)
            {
                jsonProp.arraySize = textAssets.Count;
                for (int i = 0; i < textAssets.Count; i++)
                    jsonProp.GetArrayElementAtIndex(i).objectReferenceValue = textAssets[i];
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeObject = library;

        _status = $"已导出材质形状库: {assetPath}（贴图/音效写入库；含 {textAssets.Count} 个 JSON）";
    }

    private void LoadJsonSingle()
    {
        string path = EditorUtility.OpenFilePanel(
            "Load Piece Shape JSON",
            GetDialogDirectory(null),
            "json");
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return;

        LoadPathsIntoList(new[] { path }, replaceAll: false);
    }

    private void LoadJsonMulti()
    {
        string folder = EditorUtility.OpenFolderPanel(
            "选择含多个 JSON 的文件夹（将加载其中全部 .json）",
            GetDialogDirectory(null),
            "");
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            return;

        string[] files = Directory.GetFiles(folder, "*.json", SearchOption.TopDirectoryOnly);
        if (files.Length == 0)
        {
            _status = "文件夹内没有 JSON。";
            return;
        }

        System.Array.Sort(files);
        bool replace = EditorUtility.DisplayDialog(
            "加载多个 JSON",
            $"找到 {files.Length} 个 JSON。\n是 = 替换当前列表\n否 = 追加到列表",
            "替换",
            "追加");
        LoadPathsIntoList(files, replaceAll: replace);
    }

    private void LoadPathsIntoList(IList<string> paths, bool replaceAll)
    {
        if (paths == null || paths.Count == 0)
            return;

        if (replaceAll)
        {
            _entries.Clear();
            ClearSharedMeta();
        }

        int loaded = 0;
        string firstPath = null;
        for (int i = 0; i < paths.Count; i++)
        {
            string path = paths[i];
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                continue;

            if (firstPath == null)
                firstPath = path;

            string json = File.ReadAllText(path);
            PieceShape shape = PieceShape.FromJson(json);
            shape.EnsureCells();
            TryFillSharedFromShape(shape);
            _entries.Add(new ShapeEntry { Shape = shape, JsonPath = path });
            RememberDialogDirectory(path);
            loaded++;
        }

        // 库导出的 JSON 已清空贴图/音效路径：从同目录 PieceShapeLibrary 补回
        TryFillSharedFromNearbyLibraries(firstPath);

        if (_entries.Count == 0)
            AddNewEntry();

        InferCommonNameFromLoadedShapes();
        RefreshIndexedNames();
        _selectedIndex = Mathf.Clamp(_entries.Count - 1, 0, _entries.Count - 1);
        BuildReorderable();
        _status = $"已加载 {loaded} 个 Shape。";
        if (_sharedSprite != null || HasAnySharedLockSfx())
            _status += " 已同步共用贴图/音效。";
    }

    private bool HasAnySharedLockSfx()
    {
        for (int i = 0; i < _sharedLockSfxList.Count; i++)
        {
            if (_sharedLockSfxList[i] != null)
                return true;
        }

        return false;
    }

    /// <summary>
    /// 从 JSON 所在目录的材质形状库资源读取贴图/锁定音效（导出库时这些字段不在 JSON 里）。
    /// </summary>
    private void TryFillSharedFromNearbyLibraries(string anyJsonAbsolutePath)
    {
        if (string.IsNullOrEmpty(anyJsonAbsolutePath))
            return;

        string absDir = Path.GetDirectoryName(anyJsonAbsolutePath);
        if (string.IsNullOrEmpty(absDir))
            return;

        string assetFolder = ToAssetRelativeFolder(absDir);
        if (string.IsNullOrEmpty(assetFolder) || !assetFolder.StartsWith("Assets"))
            return;

        string[] guids = AssetDatabase.FindAssets("t:PieceShapeLibrary", new[] { assetFolder });
        if (guids == null || guids.Length == 0)
            return;

        bool needSprite = _sharedSprite == null && string.IsNullOrEmpty(_sharedSpritePath);
        bool needSfx = !HasAnySharedLockSfx();
        if (!needSprite && !needSfx)
            return;

        for (int g = 0; g < guids.Length; g++)
        {
            string libPath = AssetDatabase.GUIDToAssetPath(guids[g]);
            if (string.IsNullOrEmpty(libPath))
                continue;

            // 只取与 JSON 同级目录的库，避免扫到子文件夹误用
            string libDir = Path.GetDirectoryName(libPath)?.Replace('\\', '/');
            if (!string.Equals(libDir, assetFolder.Replace('\\', '/'), System.StringComparison.OrdinalIgnoreCase))
                continue;

            var library = AssetDatabase.LoadAssetAtPath<PieceShapeLibrary>(libPath);
            if (library == null)
                continue;

            if (needSprite && library.PieceSprite != null)
            {
                _sharedSprite = library.PieceSprite;
                _sharedSpritePath = AssetDatabase.GetAssetPath(_sharedSprite) ?? "";
                needSprite = false;
            }

            if (needSfx)
            {
                IReadOnlyList<AudioClip> clips = library.LockSfxClips;
                if (clips != null && clips.Count > 0)
                {
                    _sharedLockSfxList.Clear();
                    for (int i = 0; i < clips.Count; i++)
                    {
                        if (clips[i] != null)
                            _sharedLockSfxList.Add(clips[i]);
                    }

                    needSfx = !HasAnySharedLockSfx();
                }
            }

            if (!needSprite && !needSfx)
                break;
        }
    }

    private static string SanitizeFileName(string rawName)
    {
        string baseName = string.IsNullOrWhiteSpace(rawName) ? "PieceShape" : rawName.Trim();
        foreach (char c in Path.GetInvalidFileNameChars())
            baseName = baseName.Replace(c, '_');
        return baseName;
    }

    private static string MakeUniqueFileName(string rawName, HashSet<string> used)
    {
        string baseName = SanitizeFileName(rawName);
        string name = baseName;
        int n = 2;
        while (used.Contains(name))
        {
            name = $"{baseName}_{n}";
            n++;
        }

        used.Add(name);
        return name;
    }

    private string GetDialogDirectory(string preferredFilePath)
    {
        if (!string.IsNullOrEmpty(preferredFilePath))
        {
            string dir = Path.GetDirectoryName(preferredFilePath);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                return dir;
        }

        string last = EditorPrefs.GetString(PrefsLastJsonDir, "");
        if (!string.IsNullOrEmpty(last) && Directory.Exists(last))
            return last;

        return Application.dataPath;
    }

    private static void RememberDialogDirectory(string filePath)
    {
        if (string.IsNullOrEmpty(filePath))
            return;
        string dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            EditorPrefs.SetString(PrefsLastJsonDir, dir);
    }

    private static string ToAbsolutePath(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath))
            return "";
        string normalized = assetPath.Replace('\\', '/');
        if (normalized.StartsWith("Assets/"))
            return Path.Combine(Application.dataPath, normalized.Substring("Assets/".Length));
        return assetPath;
    }

    private static string ToAssetRelativeFolder(string absoluteOrAssets)
    {
        if (string.IsNullOrEmpty(absoluteOrAssets))
            return "Assets";
        string abs = absoluteOrAssets.Replace('\\', '/');
        string data = Application.dataPath.Replace('\\', '/');
        if (abs.StartsWith(data))
        {
            string rel = "Assets" + abs.Substring(data.Length);
            return string.IsNullOrEmpty(rel) ? "Assets" : rel;
        }

        if (abs.StartsWith("Assets"))
            return abs;
        return "Assets";
    }
}
