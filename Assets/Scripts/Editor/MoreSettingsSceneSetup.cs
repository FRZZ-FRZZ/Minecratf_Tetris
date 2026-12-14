#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 在当前打开的主场景创建 MoreSettingsPanel / Option 入口 / 返回按钮。
/// 菜单：Tools → Tetris → 布置更多设置面板
/// </summary>
public static class MoreSettingsSceneSetup
{
    private const string MenuPath = "Tools/Tetris/布置更多设置面板";

    [MenuItem(MenuPath)]
    public static void Setup()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            EditorUtility.DisplayDialog("更多设置", "请先打开主游戏场景。", "确定");
            return;
        }

        GameUI gameUI = Object.FindObjectOfType<GameUI>();
        if (gameUI == null)
        {
            EditorUtility.DisplayDialog("更多设置", "场景中未找到 GameUI。", "确定");
            return;
        }

        Transform gameUiRoot = gameUI.transform;
        Transform option = FindChildRecursive(gameUiRoot, "Option");
        Transform settingsGroup = FindChildRecursive(gameUiRoot, "Settings");
        GameControlButton volumeButton = FindControlButton(option, GameControlButton.ActionType.ToggleVolumeSettings);
        GameControlButton exitVolume = FindControlButton(settingsGroup, GameControlButton.ActionType.BackToSettings);

        Undo.SetCurrentGroupName("布置更多设置面板");
        int undo = Undo.GetCurrentGroup();

        GameObject panel = EnsureMoreSettingsPanel(gameUiRoot);
        GameObject optionBtn = EnsureOptionButton(option, volumeButton, gameUI);
        EnsureExitButton(settingsGroup, exitVolume, gameUI, panel.transform);
        EnsureItemPrefabAndWall(panel);
        EnsureCameraPan(optionBtn);

        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undo);
        Selection.activeGameObject = panel;
        Debug.Log("[MoreSettings] 已布置 MoreSettingsPanel、Option 入口与返回按钮。请保存场景。", panel);
    }

    private static GameObject EnsureMoreSettingsPanel(Transform gameUiRoot)
    {
        Transform existing = FindChildRecursive(gameUiRoot, "MoreSettingsPanel");
        if (existing != null)
            return existing.gameObject;

        var panel = new GameObject("MoreSettingsPanel");
        Undo.RegisterCreatedObjectUndo(panel, "MoreSettingsPanel");
        panel.transform.SetParent(gameUiRoot, false);
        // VolumePanel 在 x=-20；更多设置放对面 x=20
        panel.transform.localPosition = new Vector3(20f, -3f, -1f);

        panel.AddComponent<MoreSettingsPanelElement>();
        panel.AddComponent<MoreSettingsWallView>();

        // Title
        var titleGo = new GameObject("Title");
        Undo.RegisterCreatedObjectUndo(titleGo, "MoreSettings Title");
        titleGo.transform.SetParent(panel.transform, false);
        titleGo.transform.localPosition = new Vector3(0f, 2.4f, 0f);
        var titleMesh = titleGo.AddComponent<TextMesh>();
        titleMesh.text = "更多设置";
        titleMesh.anchor = TextAnchor.MiddleCenter;
        titleMesh.alignment = TextAlignment.Center;
        titleMesh.characterSize = 0.45f;
        titleMesh.fontSize = 0;
        titleMesh.color = Color.white;
        Font font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/ark-pixel-12px-monospaced-zh_tw.ttf");
        if (font != null)
        {
            titleMesh.font = font;
            MeshRenderer mr = titleGo.GetComponent<MeshRenderer>();
            if (mr != null && font.material != null)
                mr.sharedMaterial = font.material;
        }

        // List
        var listGo = new GameObject("List");
        Undo.RegisterCreatedObjectUndo(listGo, "MoreSettings List");
        listGo.transform.SetParent(panel.transform, false);
        listGo.transform.localPosition = Vector3.zero;
        var scroll = listGo.AddComponent<AchievementWallListScroll>();
        SerializedObject soScroll = new SerializedObject(scroll);
        soScroll.FindProperty("activeUiGate").enumValueIndex = 1; // MoreSettings
        soScroll.FindProperty("maskWidth").floatValue = 6f;
        soScroll.FindProperty("maskHeight").floatValue = 5.5f;
        soScroll.FindProperty("scrollbarWidth").floatValue = 0.1f;
        soScroll.FindProperty("scrollbarGap").floatValue = 0.12f;
        soScroll.FindProperty("scrollbarSortingOrder").intValue = 410;
        Camera mainCam = Camera.main;
        if (mainCam != null)
            soScroll.FindProperty("pointerCamera").objectReferenceValue = mainCam;
        Shader clipShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Scripts/Shaders/TextMeshRectClip.shader");
        if (clipShader != null)
            soScroll.FindProperty("textRectClipShader").objectReferenceValue = clipShader;
        soScroll.ApplyModifiedPropertiesWithoutUndo();

        var contentGo = new GameObject("Content");
        Undo.RegisterCreatedObjectUndo(contentGo, "MoreSettings Content");
        contentGo.transform.SetParent(listGo.transform, false);
        var layout = contentGo.AddComponent<SpriteVerticalLayout>();
        SerializedObject soLayout = new SerializedObject(layout);
        soLayout.FindProperty("verticalAlign").enumValueIndex = 0; // Top
        soLayout.FindProperty("spacing").floatValue = 0.08f;
        soLayout.FindProperty("fallbackChildHeight").floatValue = 0.7f;
        soLayout.ApplyModifiedPropertiesWithoutUndo();

        soScroll = new SerializedObject(scroll);
        soScroll.FindProperty("contentRoot").objectReferenceValue = contentGo.transform;
        soScroll.ApplyModifiedPropertiesWithoutUndo();

        return panel;
    }

    private static void EnsureItemPrefabAndWall(GameObject panel)
    {
        MoreSettingsWallView wall = panel.GetComponent<MoreSettingsWallView>();
        if (wall == null)
            return;

        // 条目用 Prefab：Assets/Prefab/MoreSettingsItem_placeholder.prefab
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Prefab/MoreSettingsItem_placeholder.prefab");

        Transform list = panel.transform.Find("List");
        Transform content = list != null ? list.Find("Content") : null;
        SpriteVerticalLayout layout = content != null ? content.GetComponent<SpriteVerticalLayout>() : null;
        AchievementWallListScroll scroll = list != null ? list.GetComponent<AchievementWallListScroll>() : null;

        SerializedObject so = new SerializedObject(wall);
        so.FindProperty("itemPrefab").objectReferenceValue = prefab;
        so.FindProperty("listRoot").objectReferenceValue = content;
        so.FindProperty("listScroll").objectReferenceValue = scroll;
        so.FindProperty("verticalLayout").objectReferenceValue = layout;

        SerializedProperty entries = so.FindProperty("entries");
        if (entries != null && entries.arraySize < 14)
        {
            entries.arraySize = 14;
            SetEntry(entries.GetArrayElementAtIndex(0), MoreSettingsIds.LockCameraImpulse, "锁定镜头冲击", true);
            SetEntry(entries.GetArrayElementAtIndex(1), MoreSettingsIds.LockFlash, "锁定闪白", true);
            SetEntry(entries.GetArrayElementAtIndex(2), MoreSettingsIds.Vibrate, "启用震动", true);
            SetEntry(entries.GetArrayElementAtIndex(3), MoreSettingsIds.WeatherEffects, "天气更迭", true);
            SetEntry(entries.GetArrayElementAtIndex(4), MoreSettingsIds.WetReflect, "湿反光", true);
            SetEntry(entries.GetArrayElementAtIndex(5), MoreSettingsIds.ThunderSkyFlash, "雷暴闪光", true);
            SetEntry(entries.GetArrayElementAtIndex(6), MoreSettingsIds.AchievementToast, "成就弹出提示", true);
            SetEntry(entries.GetArrayElementAtIndex(7), MoreSettingsIds.NextPiecePreview, "显示下一预览", true);
            SetEntry(entries.GetArrayElementAtIndex(8), MoreSettingsIds.BoardGrid, "显示棋盘网格", true);
            SetEntry(entries.GetArrayElementAtIndex(9), MoreSettingsIds.FluidSystem, "启用流体系统", true);
            SetEntry(entries.GetArrayElementAtIndex(10), MoreSettingsIds.PieceSpecialEffects, "启用方块特殊效果", true);
            SetEntry(entries.GetArrayElementAtIndex(11), MoreSettingsIds.RandomShapes, "启用随机形状", false);
            SetEntry(entries.GetArrayElementAtIndex(12), MoreSettingsIds.ShapeLibrary, "形状库", false);
            SetEntry(entries.GetArrayElementAtIndex(13), MoreSettingsIds.DebugKeys, "启用调试按键", false);
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(wall);
    }

    private static void SetEntry(SerializedProperty e, string id, string name, bool on)
    {
        e.FindPropertyRelative("id").stringValue = id;
        e.FindPropertyRelative("displayName").stringValue = name;
        e.FindPropertyRelative("defaultOn").boolValue = on;
    }

    private static GameObject CreateItemPrefabTemplate(Transform parent)
    {
        var root = new GameObject("ItemPrefab");
        Undo.RegisterCreatedObjectUndo(root, "MoreSettings ItemPrefab");
        root.transform.SetParent(parent, false);
        root.SetActive(false);

        var item = root.AddComponent<MoreSettingsToggleItem>();

        // 背景条（高度供垂直布局）
        var bg = new GameObject("Background");
        bg.transform.SetParent(root.transform, false);
        var bgSr = bg.AddComponent<SpriteRenderer>();
        bgSr.sprite = LoadUiSprite("3774f37a8299e6c4ead25bcd422a2ca5");
        bgSr.color = new Color(0.15f, 0.15f, 0.15f, 0.55f);
        bgSr.sortingOrder = 200;
        bg.transform.localScale = new Vector3(24f, 3f, 1f);

        var titleGo = new GameObject("Title");
        titleGo.transform.SetParent(root.transform, false);
        titleGo.transform.localPosition = new Vector3(-1.6f, 0f, 0f);
        var titleMesh = titleGo.AddComponent<TextMesh>();
        titleMesh.text = "选项";
        titleMesh.anchor = TextAnchor.MiddleLeft;
        titleMesh.alignment = TextAlignment.Left;
        titleMesh.characterSize = 0.12f;
        titleMesh.fontSize = 36;
        titleMesh.color = Color.white;
        Font font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/ark-pixel-12px-monospaced-zh_tw.ttf");
        if (font != null)
        {
            titleMesh.font = font;
            MeshRenderer mr = titleGo.GetComponent<MeshRenderer>();
            if (mr != null && font.material != null)
                mr.sharedMaterial = font.material;
        }

        var boxGo = new GameObject("Checkbox");
        boxGo.transform.SetParent(root.transform, false);
        boxGo.transform.localPosition = new Vector3(2.2f, 0f, 0f);
        boxGo.transform.localScale = new Vector3(3f, 3f, 1f);
        var boxSr = boxGo.AddComponent<SpriteRenderer>();
        boxSr.sprite = LoadUiSprite("a7c3e672c011a53439f498077fca9646");
        boxSr.color = new Color(0.55f, 0.55f, 0.55f, 1f);
        boxSr.sortingOrder = 210;
        var boxCol = boxGo.AddComponent<BoxCollider2D>();
        boxCol.size = new Vector2(0.22f, 0.22f);

        SerializedObject soItem = new SerializedObject(item);
        soItem.FindProperty("titleText").objectReferenceValue = titleMesh;
        soItem.FindProperty("checkboxRenderer").objectReferenceValue = boxSr;
        soItem.FindProperty("checkboxCollider").objectReferenceValue = boxCol;
        soItem.FindProperty("checkedColor").colorValue = new Color(0.35f, 0.85f, 0.4f, 1f);
        soItem.FindProperty("uncheckedColor").colorValue = new Color(0.55f, 0.55f, 0.55f, 1f);
        soItem.ApplyModifiedPropertiesWithoutUndo();

        return root;
    }

    private static GameObject EnsureOptionButton(Transform option, GameControlButton volumeTemplate, GameUI gameUI)
    {
        if (option == null)
        {
            Debug.LogWarning("[MoreSettings] 未找到 Option，跳过入口按钮。");
            return null;
        }

        Transform existing = option.Find("MoreSettings");
        if (existing == null)
            existing = option.Find("更多设置");
        if (existing != null)
            return existing.gameObject;

        var go = new GameObject("MoreSettings");
        Undo.RegisterCreatedObjectUndo(go, "MoreSettings Option");
        go.transform.SetParent(option, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localScale = volumeTemplate != null
            ? volumeTemplate.transform.localScale
            : new Vector3(6.75f, 6.75f, 0f);

        var sr = go.AddComponent<SpriteRenderer>();
        Sprite sprite = volumeTemplate != null
            ? volumeTemplate.GetComponent<SpriteRenderer>()?.sprite
            : LoadUiSprite("a7c3e672c011a53439f498077fca9646");
        // 临时用编辑布局图标区分；可在 Inspector 换成专用贴图
        Sprite alt = LoadUiSprite("4241426426ae3da4e98260fbc4ebf0f8");
        if (alt != null)
            sprite = alt;
        sr.sprite = sprite;
        sr.sortingOrder = 20;

        var col = go.AddComponent<BoxCollider2D>();
        if (sprite != null)
            col.size = sprite.bounds.size;

        var btn = go.AddComponent<GameControlButton>();
        SerializedObject so = new SerializedObject(btn);
        so.FindProperty("gameUI").objectReferenceValue = gameUI;
        GameController controller = Object.FindObjectOfType<GameController>();
        so.FindProperty("gameController").objectReferenceValue = controller;
        so.FindProperty("action").intValue = (int)GameControlButton.ActionType.ToggleMoreSettings;
        so.FindProperty("spriteRenderer").objectReferenceValue = sr;
        so.FindProperty("normalSprite").objectReferenceValue = sprite;
        so.FindProperty("pressedSprite").objectReferenceValue = sprite;
        so.ApplyModifiedPropertiesWithoutUndo();

        return go;
    }

    private static void EnsureExitButton(
        Transform settingsGroup,
        GameControlButton exitVolumeTemplate,
        GameUI gameUI,
        Transform morePanel)
    {
        if (settingsGroup == null)
            return;

        Transform existing = settingsGroup.Find("Exit Settings(MoreSettings)");
        if (existing != null)
            return;

        var go = new GameObject("Exit Settings(MoreSettings)");
        Undo.RegisterCreatedObjectUndo(go, "Exit MoreSettings");
        go.transform.SetParent(settingsGroup, false);

        // Volume 退出在 (-13.75,-6.25)；更多设置面板在 x=20，对称放在 (26.25,-6.25)
        go.transform.localPosition = new Vector3(26.25f, -6.25f, -1f);
        go.transform.localScale = exitVolumeTemplate != null
            ? exitVolumeTemplate.transform.localScale
            : new Vector3(5.35f, 5.35f, 0f);

        var sr = go.AddComponent<SpriteRenderer>();
        Sprite normal = LoadUiSprite("3774f37a8299e6c4ead25bcd422a2ca5");
        Sprite pressed = LoadUiSprite("4f2d33ae3dfbfdb4fbc8331d7353c5eb");
        if (exitVolumeTemplate != null)
        {
            var tsr = exitVolumeTemplate.GetComponent<SpriteRenderer>();
            if (tsr != null && tsr.sprite != null)
                normal = tsr.sprite;
        }

        sr.sprite = normal;
        sr.sortingOrder = 0;

        var col = go.AddComponent<BoxCollider2D>();
        if (normal != null)
            col.size = normal.bounds.size;

        var btn = go.AddComponent<GameControlButton>();
        SerializedObject so = new SerializedObject(btn);
        so.FindProperty("gameUI").objectReferenceValue = gameUI;
        so.FindProperty("gameController").objectReferenceValue = Object.FindObjectOfType<GameController>();
        so.FindProperty("action").intValue = (int)GameControlButton.ActionType.BackToSettings;
        so.FindProperty("spriteRenderer").objectReferenceValue = sr;
        so.FindProperty("normalSprite").objectReferenceValue = normal;
        so.FindProperty("pressedSprite").objectReferenceValue = pressed != null ? pressed : normal;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void EnsureCameraPan(GameObject optionButton)
    {
        if (optionButton == null)
            return;

        if (optionButton.GetComponentInChildren<MoreSettingsCameraPan>(true) != null)
            return;

        var host = new GameObject("More Settings Camera Pan");
        Undo.RegisterCreatedObjectUndo(host, "MoreSettingsCameraPan");
        host.transform.SetParent(optionButton.transform, false);
        var pan = host.AddComponent<MoreSettingsCameraPan>();
        SerializedObject so = new SerializedObject(pan);
        Camera cam = Camera.main;
        if (cam != null)
            so.FindProperty("targetCamera").objectReferenceValue = cam;
        Transform panel = GameObject.Find("MoreSettingsPanel")?.transform;
        if (panel != null)
            so.FindProperty("moreSettingsPanel").objectReferenceValue = panel;
        so.FindProperty("duration").floatValue = 0.35f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Sprite LoadUiSprite(string guid)
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        if (string.IsNullOrEmpty(path))
            return null;
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static GameControlButton FindControlButton(Transform root, GameControlButton.ActionType action)
    {
        if (root == null)
            return null;

        GameControlButton[] buttons = root.GetComponentsInChildren<GameControlButton>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] != null && buttons[i].Action == action)
                return buttons[i];
        }

        return null;
    }

    private static Transform FindChildRecursive(Transform root, string name)
    {
        if (root == null)
            return null;
        if (root.name == name)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildRecursive(root.GetChild(i), name);
            if (found != null)
                return found;
        }

        return null;
    }
}
#endif
