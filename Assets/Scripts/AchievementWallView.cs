using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 成就墙：按成就表实例化条目预制体，垂直排列成一列。
/// </summary>
[AddComponentMenu("Tetris/Achievement Wall View")]
public class AchievementWallView : MonoBehaviour
{
    [Header("绑定")]
    [ChineseLabel("成就系统")]
    [SerializeField] private AchievementSystem achievementSystem;

    [Header("列表")]
    [ChineseLabel("成就条目预制体")]
    [SerializeField] private GameObject itemPrefab;

    [ChineseLabel("列表物体")]
    [SerializeField] private Transform listContainer;

    [ChineseLabel("列表内容根")]
    [SerializeField] private Transform listRoot;

    [ChineseLabel("列表滚动")]
    [SerializeField] private AchievementWallListScroll listScroll;

    [ChineseLabel("垂直布局")]
    [SerializeField] private SpriteVerticalLayout verticalLayout;

    [ChineseLabel("列表本地位置")]
    [SerializeField] private Vector3 listLocalPosition = Vector3.zero;

    [ChineseLabel("仅显示已解锁")]
    [SerializeField] private bool unlockedOnly;

    [Header("未解锁")]
    [ChineseLabel("未解锁透明度")]
    [SerializeField, Range(0f, 1f)] private float lockedAlpha = 0.75f;

    [ChineseLabel("未解锁隐藏描述")]
    [SerializeField] private bool hideDescriptionWhenLocked;

    [Header("摄像机")]
    [ChineseLabel("成就墙态Y位移")]
    [SerializeField] private float achievementPanY = -3f;

    public float AchievementPanY => achievementPanY;

    private readonly List<GameObject> _spawnedItems = new List<GameObject>(32);
    private Coroutine _clearListAfterPanRoutine;
    private bool _awaitingClearAfterSettingsPan;
    private SettingsCameraPan _settingsCameraPan;

    private void OnEnable()
    {
        AchievementViewMode.Changed += OnAchievementViewModeChanged;
        SettingsMode.Changed += OnSettingsModeChanged;
        SubscribeAchievementSystem();
        if (AchievementViewMode.IsOpen)
            EnsureList();
    }

    private void OnDisable()
    {
        AchievementViewMode.Changed -= OnAchievementViewModeChanged;
        SettingsMode.Changed -= OnSettingsModeChanged;
        UnsubscribeAchievementSystem();
        CancelScheduledClearList();
    }

    private void Start()
    {
        SubscribeAchievementSystem();
        if (AchievementViewMode.IsOpen)
            EnsureList();
    }

    private void OnAchievementViewModeChanged(bool open)
    {
        if (open)
            EnsureList();
    }

    private void OnSettingsModeChanged(bool open)
    {
        if (open)
            ScheduleClearListAfterSettingsPan();
        else
            CancelScheduledClearList();
    }

    private void ScheduleClearListAfterSettingsPan()
    {
        CancelScheduledClearList();
        _awaitingClearAfterSettingsPan = true;
        UiCameraPanState.PanCompleted += OnUiPanCompletedForClear;
        _clearListAfterPanRoutine = StartCoroutine(ClearListFallbackAfterPan());
    }

    private void CancelScheduledClearList()
    {
        _awaitingClearAfterSettingsPan = false;
        UiCameraPanState.PanCompleted -= OnUiPanCompletedForClear;
        if (_clearListAfterPanRoutine != null)
        {
            StopCoroutine(_clearListAfterPanRoutine);
            _clearListAfterPanRoutine = null;
        }
    }

    private void OnUiPanCompletedForClear()
    {
        FinishScheduledClearList();
    }

    private IEnumerator ClearListFallbackAfterPan()
    {
        yield return new WaitForSeconds(ResolveSettingsPanDuration());
        FinishScheduledClearList();
    }

    private void FinishScheduledClearList()
    {
        if (!_awaitingClearAfterSettingsPan)
            return;

        CancelScheduledClearList();
        ClearList();
    }

    private float ResolveSettingsPanDuration()
    {
        if (_settingsCameraPan == null)
            _settingsCameraPan = FindObjectOfType<SettingsCameraPan>();

        return _settingsCameraPan != null ? _settingsCameraPan.PanDuration : 0.35f;
    }

    private void SubscribeAchievementSystem()
    {
        Resolve();
        if (achievementSystem == null)
            return;

        achievementSystem.UnlockStateChanged -= OnAchievementUnlockStateChanged;
        achievementSystem.UnlockStateChanged += OnAchievementUnlockStateChanged;
    }

    private void UnsubscribeAchievementSystem()
    {
        if (achievementSystem == null)
            return;

        achievementSystem.UnlockStateChanged -= OnAchievementUnlockStateChanged;
    }

    private void OnAchievementUnlockStateChanged()
    {
        RefreshUnlockedVisuals();
    }

    private void RefreshUnlockedVisuals()
    {
        if (_spawnedItems.Count == 0)
            return;

        Resolve();
        if (achievementSystem == null)
            return;

        for (int i = 0; i < _spawnedItems.Count; i++)
        {
            GameObject instance = _spawnedItems[i];
            if (instance == null)
                continue;

            AchievementWallItem item = instance.GetComponent<AchievementWallItem>();
            if (item == null)
                item = instance.GetComponentInChildren<AchievementWallItem>(true);
            if (item != null)
                RefreshWallItem(instance, item);
        }
    }

    private void RefreshWallItem(GameObject instance, AchievementWallItem item)
    {
        item.ApplyLockedStyle(lockedAlpha, hideDescriptionWhenLocked);

        if (item.HasDefinition)
        {
            item.RefreshUnlocked(achievementSystem);
            return;
        }

        TryBindWallItem(instance, item);
    }

    private void TryBindWallItem(GameObject instance, AchievementWallItem item)
    {
        if (achievementSystem == null || item == null || instance == null)
            return;

        string id = ParseAchievementId(instance.name);
        if (string.IsNullOrEmpty(id))
            return;

        AchievementDefinition def = achievementSystem.GetDefinition(id);
        if (def == null)
            return;

        item.ApplyLockedStyle(lockedAlpha, hideDescriptionWhenLocked);
        item.Bind(def, achievementSystem.IsUnlocked(def), achievementSystem);
    }

    private static string ParseAchievementId(string objectName)
    {
        if (string.IsNullOrEmpty(objectName))
            return null;

        const string prefix = "Achievement_";
        if (!objectName.StartsWith(prefix))
            return null;

        return objectName.Substring(prefix.Length);
    }

    private void ConfigureSpawnedItemsLockedStyle()
    {
        for (int i = 0; i < _spawnedItems.Count; i++)
        {
            GameObject instance = _spawnedItems[i];
            if (instance == null)
                continue;

            AchievementWallItem item = instance.GetComponent<AchievementWallItem>();
            if (item == null)
                item = instance.GetComponentInChildren<AchievementWallItem>(true);
            if (item != null)
                item.ApplyLockedStyle(lockedAlpha, hideDescriptionWhenLocked);
        }
    }

    /// <summary>打开成就墙时确保列表存在；已有 Content 子物体则保留，不销毁。</summary>
    public void EnsureList()
    {
        Resolve();
        ApplyListTransform();
        PruneSpawnedItems();

        if (_spawnedItems.Count == 0)
            AdoptExistingContentChildren();

        if (_spawnedItems.Count == 0)
            BuildList();
        else
        {
            RefreshUnlockedVisuals();
            if (listScroll != null)
                listScroll.RefreshAfterRebuild();
        }

        if (listScroll != null && AchievementViewMode.IsOpen)
            listScroll.ScrollToTop();
    }

    /// <summary>兼容旧调用：等同 EnsureList，不会在打开时清空列表。</summary>
    public void RebuildList() => EnsureList();

    private void BuildList()
    {
        if (itemPrefab == null || listRoot == null)
        {
            Debug.LogWarning("[AchievementWallView] 未配置成就条目预制体或列表容器。", this);
            return;
        }

        if (achievementSystem == null)
        {
            Debug.LogWarning("[AchievementWallView] 未找到 AchievementSystem。", this);
            return;
        }

        var buffer = new List<AchievementDefinition>(32);
        achievementSystem.CollectForWall(buffer, unlockedOnly);
        if (buffer.Count == 0)
            return;

        for (int i = 0; i < buffer.Count; i++)
        {
            AchievementDefinition def = buffer[i];
            if (def == null)
                continue;

            GameObject instance = Instantiate(itemPrefab, listRoot);
            instance.name = $"Achievement_{def.Id}";
            _spawnedItems.Add(instance);

            AchievementWallItem item = instance.GetComponent<AchievementWallItem>();
            if (item == null)
                item = instance.GetComponentInChildren<AchievementWallItem>(true);
            if (item != null)
            {
                item.ApplyLockedStyle(lockedAlpha, hideDescriptionWhenLocked);
                item.Bind(def, achievementSystem.IsUnlocked(def), achievementSystem);
            }
        }

        ResolveVerticalLayout();
        if (verticalLayout != null)
            verticalLayout.RebuildLayout();

        if (listScroll != null)
            listScroll.RefreshAfterRebuild();
    }

    private void PruneSpawnedItems()
    {
        for (int i = _spawnedItems.Count - 1; i >= 0; i--)
        {
            if (_spawnedItems[i] == null)
                _spawnedItems.RemoveAt(i);
        }
    }

    private void AdoptExistingContentChildren()
    {
        if (listRoot == null)
            return;

        for (int i = 0; i < listRoot.childCount; i++)
        {
            Transform child = listRoot.GetChild(i);
            if (child != null)
                _spawnedItems.Add(child.gameObject);
        }
    }

    private void ClearList()
    {
        for (int i = _spawnedItems.Count - 1; i >= 0; i--)
        {
            if (_spawnedItems[i] != null)
                Destroy(_spawnedItems[i]);
        }

        _spawnedItems.Clear();
    }

    private void Resolve()
    {
        if (achievementSystem == null)
            achievementSystem = AchievementSystem.Instance;

        ResolveListHierarchy();
        ResolveVerticalLayout();
    }

    private void ResolveListHierarchy()
    {
        if (listContainer == null)
        {
            Transform named = transform.Find("List");
            if (named != null)
                listContainer = named;
        }

        if (listScroll == null && listContainer != null)
        {
            listScroll = listContainer.GetComponent<AchievementWallListScroll>();
            if (listScroll == null)
                listScroll = listContainer.gameObject.AddComponent<AchievementWallListScroll>();
        }

        if (listScroll == null)
            listScroll = GetComponentInChildren<AchievementWallListScroll>(true);

        if (listScroll != null && listScroll.ContentRoot != null)
            listRoot = listScroll.ContentRoot;

        if (listRoot == null && listContainer != null)
            listRoot = listContainer.Find("Content");

        if (listRoot == null)
            listRoot = listContainer != null ? listContainer : transform;
    }

    private void ResolveVerticalLayout()
    {
        if (verticalLayout != null)
            return;

        if (listRoot != null)
            verticalLayout = listRoot.GetComponent<SpriteVerticalLayout>();
        if (verticalLayout == null && listContainer != null)
            verticalLayout = listContainer.GetComponent<SpriteVerticalLayout>();
        if (verticalLayout == null)
            verticalLayout = GetComponent<SpriteVerticalLayout>();
    }

    private void ApplyListTransform()
    {
        Transform target = listContainer != null ? listContainer : listRoot;
        if (target == null || target.parent != transform)
            return;

        target.localPosition = listLocalPosition;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (lockedAlpha < 0f)
            lockedAlpha = 0f;

        Resolve();
        ApplyListTransform();

        if (!Application.isPlaying)
            return;

        ConfigureSpawnedItemsLockedStyle();
        RefreshUnlockedVisuals();
    }
#endif
}
