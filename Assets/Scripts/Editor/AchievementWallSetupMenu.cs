using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 一键补全 Achievement 预制体，并在当前场景创建成就墙层级。
/// </summary>
public static class AchievementWallSetupMenu
{
    private const string MenuRoot = "Tools/Tetris/成就/";
    private const string AchievementPrefabPath = "Assets/Prefab/Achievement.prefab";
    private const string ExitNormalSpritePath = "Assets/Sprites/UI/Box_exit_BE1.png";
    private const string ExitPressedSpritePath = "Assets/Sprites/UI/Box_exit_pressed_BE1.png";
    private const string WallRootName = "AchievementWall";

    [MenuItem(MenuRoot + "一键创建成就墙", false, 20)]
    public static void CreateAll()
    {
        EnsureAchievementPrefab();
        CreateAchievementWallInScene();
    }

    [MenuItem(MenuRoot + "补全 Achievement 预制体", false, 21)]
    public static void EnsureAchievementPrefab()
    {
        GameObject prefabRoot = AssetDatabase.LoadAssetAtPath<GameObject>(AchievementPrefabPath);
        if (prefabRoot == null)
        {
            Debug.LogError($"[成就墙] 找不到预制体：{AchievementPrefabPath}");
            return;
        }

        string prefabPath = AssetDatabase.GetAssetPath(prefabRoot);
        GameObject prefabContents = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            if (prefabContents.GetComponent<AchievementWallItem>() == null)
                prefabContents.AddComponent<AchievementWallItem>();

            PrefabUtility.SaveAsPrefabAsset(prefabContents, prefabPath);
            Debug.Log("[成就墙] Achievement 预制体已挂 Achievement Wall Item。", prefabContents);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabContents);
        }
    }

    [MenuItem(MenuRoot + "在当前场景创建成就墙", false, 22)]
    public static void CreateAchievementWallInScene()
    {
        Transform parent = ResolveAchievementParent();
        if (parent == null)
        {
            Debug.LogError("[成就墙] 场景中未找到 Achievement 父物体或 AchievementSystem。");
            return;
        }

        Transform existing = parent.Find(WallRootName);
        if (existing != null)
        {
            Debug.LogWarning("[成就墙] 场景中已有 AchievementWall，已跳过创建。", existing);
            Selection.activeTransform = existing;
            return;
        }

        GameObject itemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AchievementPrefabPath);
        if (itemPrefab == null)
        {
            Debug.LogError($"[成就墙] 找不到预制体：{AchievementPrefabPath}");
            return;
        }

        GameUI gameUI = Object.FindObjectOfType<GameUI>(true);
        GameController gameController = Object.FindObjectOfType<GameController>(true);
        AchievementSystem achievementSystem = Object.FindObjectOfType<AchievementSystem>(true);
        Camera mainCamera = Camera.main;

        GameObject wallRoot = new GameObject(WallRootName);
        Undo.RegisterCreatedObjectUndo(wallRoot, "Create Achievement Wall");
        wallRoot.transform.SetParent(parent, false);
        wallRoot.transform.localPosition = Vector3.zero;
        wallRoot.transform.localRotation = Quaternion.identity;
        wallRoot.transform.localScale = Vector3.one;

        AchievementWallView wallView = wallRoot.AddComponent<AchievementWallView>();
        SetWallViewReferences(wallView, itemPrefab, achievementSystem, null, null, null);

        GameObject listGo = new GameObject("List");
        Undo.RegisterCreatedObjectUndo(listGo, "Create Achievement Wall List");
        listGo.transform.SetParent(wallRoot.transform, false);
        listGo.transform.localPosition = Vector3.zero;
        listGo.transform.localRotation = Quaternion.identity;
        listGo.transform.localScale = Vector3.one;

        AchievementWallListScroll listScroll = listGo.AddComponent<AchievementWallListScroll>();

        GameObject contentGo = new GameObject("Content");
        Undo.RegisterCreatedObjectUndo(contentGo, "Create Achievement Wall Content");
        contentGo.transform.SetParent(listGo.transform, false);
        contentGo.transform.localPosition = Vector3.zero;
        contentGo.transform.localRotation = Quaternion.identity;
        contentGo.transform.localScale = Vector3.one;

        SpriteVerticalLayout layout = contentGo.AddComponent<SpriteVerticalLayout>();
        SetVerticalLayoutDefaults(layout);

        SerializedObject scrollSo = new SerializedObject(listScroll);
        scrollSo.FindProperty("contentRoot").objectReferenceValue = contentGo.transform;
        scrollSo.ApplyModifiedPropertiesWithoutUndo();

        SetWallViewReferences(wallView, itemPrefab, achievementSystem, listGo.transform, contentGo.transform, listScroll);

        GameObject cameraPanGo = new GameObject("AchievementCameraPan");
        Undo.RegisterCreatedObjectUndo(cameraPanGo, "Create Achievement Camera Pan");
        cameraPanGo.transform.SetParent(wallRoot.transform, false);
        cameraPanGo.transform.localPosition = Vector3.zero;
        AchievementCameraPan cameraPan = cameraPanGo.AddComponent<AchievementCameraPan>();
        SetCameraPanDefaults(cameraPan, mainCamera, wallView);

        CreateExitButton(wallRoot.transform, gameUI, gameController);

        EnsureExitSettingsPanelElementSilent();

        Selection.activeGameObject = wallRoot;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[成就墙] 已在场景中创建 AchievementWall。运行后点「成就」按钮即可查看。", wallRoot);
    }

    private static Transform ResolveAchievementParent()
    {
        AchievementSystem system = Object.FindObjectOfType<AchievementSystem>(true);
        if (system != null)
        {
            if (system.transform.parent != null)
                return system.transform.parent;
            return system.transform;
        }

        GameObject named = GameObject.Find("Achievement");
        return named != null ? named.transform : null;
    }

    [MenuItem(MenuRoot + "为现有成就墙补全列表蒙版与滚动", false, 24)]
    public static void UpgradeExistingAchievementWallList()
    {
        AchievementWallView[] walls = Object.FindObjectsOfType<AchievementWallView>(true);
        if (walls.Length == 0)
        {
            Debug.LogWarning("[成就墙] 场景中未找到 AchievementWallView。");
            return;
        }

        int upgraded = 0;
        for (int i = 0; i < walls.Length; i++)
        {
            if (UpgradeWallList(walls[i]))
                upgraded++;
        }

        if (upgraded > 0)
        {
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"[成就墙] 已为 {upgraded} 个成就墙补全 List 蒙版与滚动。");
        }
        else
        {
            Debug.Log("[成就墙] 成就墙 List 已是最新结构，无需升级。");
        }
    }

    private static bool UpgradeWallList(AchievementWallView wallView)
    {
        if (wallView == null)
            return false;

        Transform list = wallView.transform.Find("List");
        if (list == null)
            return false;

        AchievementWallListScroll scroll = list.GetComponent<AchievementWallListScroll>();
        if (scroll == null)
            scroll = Undo.AddComponent<AchievementWallListScroll>(list.gameObject);

        Transform content = list.Find("Content");
        if (content == null)
        {
            GameObject contentGo = new GameObject("Content");
            Undo.RegisterCreatedObjectUndo(contentGo, "Create Achievement Wall Content");
            contentGo.transform.SetParent(list, false);
            contentGo.transform.localPosition = Vector3.zero;
            content = contentGo.transform;
        }

        SpriteVerticalLayout layout = content.GetComponent<SpriteVerticalLayout>();
        SpriteVerticalLayout layoutOnList = list.GetComponent<SpriteVerticalLayout>();
        if (layout == null && layoutOnList != null)
        {
            layout = Undo.AddComponent<SpriteVerticalLayout>(content.gameObject);
            EditorUtility.CopySerialized(layoutOnList, layout);
            Undo.DestroyObjectImmediate(layoutOnList);
        }
        else if (layout == null)
        {
            layout = Undo.AddComponent<SpriteVerticalLayout>(content.gameObject);
            SetVerticalLayoutDefaults(layout);
        }

        SerializedObject scrollSo = new SerializedObject(scroll);
        scrollSo.FindProperty("contentRoot").objectReferenceValue = content;
        scrollSo.FindProperty("clipTextMeshes").boolValue = true;
        Shader clipShader = AssetDatabase.LoadAssetAtPath<Shader>(
            "Assets/Scripts/Shaders/TextMeshRectClip.shader");
        if (clipShader != null)
            scrollSo.FindProperty("textRectClipShader").objectReferenceValue = clipShader;
        scrollSo.ApplyModifiedPropertiesWithoutUndo();

        GameObject itemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AchievementPrefabPath);
        AchievementSystem achievementSystem = Object.FindObjectOfType<AchievementSystem>(true);
        SetWallViewReferences(wallView, itemPrefab, achievementSystem, list, content, scroll);
        return true;
    }

    private static void SetWallViewReferences(
        AchievementWallView wallView,
        GameObject itemPrefab,
        AchievementSystem achievementSystem,
        Transform listContainer,
        Transform listRoot,
        AchievementWallListScroll listScroll)
    {
        SerializedObject so = new SerializedObject(wallView);
        so.FindProperty("itemPrefab").objectReferenceValue = itemPrefab;
        so.FindProperty("achievementSystem").objectReferenceValue = achievementSystem;
        if (listContainer != null)
            so.FindProperty("listContainer").objectReferenceValue = listContainer;
        if (listRoot != null)
        {
            so.FindProperty("listRoot").objectReferenceValue = listRoot;
            so.FindProperty("verticalLayout").objectReferenceValue =
                listRoot.GetComponent<SpriteVerticalLayout>();
        }

        if (listScroll != null)
            so.FindProperty("listScroll").objectReferenceValue = listScroll;

        so.FindProperty("unlockedOnly").boolValue = false;
        so.FindProperty("achievementPanY").floatValue = -3f;
        so.FindProperty("listLocalPosition").vector3Value = Vector3.zero;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetVerticalLayoutDefaults(SpriteVerticalLayout layout)
    {
        SerializedObject so = new SerializedObject(layout);
        so.FindProperty("verticalAlign").enumValueIndex = (int)SpriteVerticalLayout.VerticalAlign.Center;
        so.FindProperty("spacing").floatValue = 0.15f;
        so.FindProperty("paddingTop").floatValue = 0f;
        so.FindProperty("paddingBottom").floatValue = 0f;
        so.FindProperty("preserveChildX").boolValue = true;
        so.FindProperty("preserveChildZ").boolValue = true;
        so.FindProperty("fallbackChildHeight").floatValue = 1.4f;
        so.FindProperty("rebuildOnAwake").boolValue = true;
        so.FindProperty("ensureChildSpritesVisible").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetCameraPanDefaults(
        AchievementCameraPan cameraPan,
        Camera mainCamera,
        AchievementWallView wallView)
    {
        SerializedObject so = new SerializedObject(cameraPan);
        so.FindProperty("targetCamera").objectReferenceValue = mainCamera;
        so.FindProperty("wallView").objectReferenceValue = wallView;
        so.FindProperty("duration").floatValue = 0.35f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreateExitButton(Transform parent, GameUI gameUI, GameController gameController)
    {
        Sprite normal = AssetDatabase.LoadAssetAtPath<Sprite>(ExitNormalSpritePath);
        Sprite pressed = AssetDatabase.LoadAssetAtPath<Sprite>(ExitPressedSpritePath);

        GameObject exitGo = new GameObject("Exit Achievements");
        Undo.RegisterCreatedObjectUndo(exitGo, "Create Exit Achievements");
        exitGo.transform.SetParent(parent, false);
        exitGo.transform.localPosition = new Vector3(6.75f, -6.25f, -1f);
        exitGo.transform.localRotation = Quaternion.identity;
        exitGo.transform.localScale = new Vector3(5.35f, 5.35f, 1f);

        SpriteRenderer sr = exitGo.AddComponent<SpriteRenderer>();
        sr.sprite = normal;
        sr.sortingOrder = 0;

        BoxCollider2D box = exitGo.AddComponent<BoxCollider2D>();
        if (normal != null)
            box.size = normal.bounds.size;

        GameControlButton button = exitGo.AddComponent<GameControlButton>();
        SerializedObject buttonSo = new SerializedObject(button);
        buttonSo.FindProperty("gameUI").objectReferenceValue = gameUI;
        buttonSo.FindProperty("gameController").objectReferenceValue = gameController;
        buttonSo.FindProperty("action").enumValueIndex = (int)GameControlButton.ActionType.CloseAchievements;
        buttonSo.FindProperty("spriteRenderer").objectReferenceValue = sr;
        buttonSo.FindProperty("normalSprite").objectReferenceValue = normal;
        buttonSo.FindProperty("pressedSprite").objectReferenceValue = pressed;
        buttonSo.ApplyModifiedPropertiesWithoutUndo();

        exitGo.AddComponent<AchievementPanelElement>();
    }

    [MenuItem(MenuRoot + "为 Exit Settings 补全 Panel Element", false, 23)]
    public static void EnsureExitSettingsPanelElement()
    {
        if (EnsureExitSettingsPanelElementSilent())
        {
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log("[成就墙] 已为 Exit Settings 补上 Settings Panel Element。");
            return;
        }

        Debug.LogWarning("[成就墙] 场景中未找到 Exit Settings 按钮。");
    }

    private static bool EnsureExitSettingsPanelElementSilent()
    {
        GameControlButton[] buttons = Object.FindObjectsOfType<GameControlButton>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            GameControlButton button = buttons[i];
            if (button == null || button.Action != GameControlButton.ActionType.CloseSettings)
                continue;

            if (button.GetComponent<SettingsPanelElement>() == null)
                button.gameObject.AddComponent<SettingsPanelElement>();

            return true;
        }

        return false;
    }
}
