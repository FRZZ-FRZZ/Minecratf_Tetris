using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 更多设置列表：从条目模板实例化开关，读写 <see cref="MoreSettingsStore"/>。
/// 条目用 Content 上的 SpriteVerticalLayout 排列；不改面板 Title 等原有物体 Transform。
/// </summary>
[AddComponentMenu("Tetris/More Settings Wall View")]
public class MoreSettingsWallView : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        [ChineseLabel("条目ID")]
        public string id = "option";

        [ChineseLabel("显示名称")]
        public string displayName = "选项";

        [ChineseLabel("默认勾选")]
        public bool defaultOn = true;
    }

    [Header("列表")]
    [ChineseLabel("条目预制体")]
    [Tooltip("例如 Assets/Prefab/MoreSettingsItem_placeholder.prefab")]
    [SerializeField] private GameObject itemPrefab;

    [ChineseLabel("列表内容根")]
    [SerializeField] private Transform listRoot;

    [ChineseLabel("列表滚动")]
    [SerializeField] private AchievementWallListScroll listScroll;

    [ChineseLabel("垂直布局")]
    [SerializeField] private SpriteVerticalLayout verticalLayout;

    [Header("选项")]
    [ChineseLabel("选项列表")]
    [SerializeField] private Entry[] entries =
    {
        new Entry
        {
            id = MoreSettingsIds.LockCameraImpulse,
            displayName = "锁定镜头冲击",
            defaultOn = true
        },
        new Entry
        {
            id = MoreSettingsIds.LockFlash,
            displayName = "锁定闪白",
            defaultOn = true
        },
        new Entry
        {
            id = MoreSettingsIds.Vibrate,
            displayName = "启用震动",
            defaultOn = true
        },
        new Entry
        {
            id = MoreSettingsIds.WeatherEffects,
            displayName = "天气更迭",
            defaultOn = true
        },
        new Entry
        {
            id = MoreSettingsIds.WetReflect,
            displayName = "湿反光",
            defaultOn = true
        },
        new Entry
        {
            id = MoreSettingsIds.ThunderSkyFlash,
            displayName = "雷暴闪光",
            defaultOn = true
        },
        new Entry
        {
            id = MoreSettingsIds.AchievementToast,
            displayName = "成就弹出提示",
            defaultOn = true
        },
        new Entry
        {
            id = MoreSettingsIds.NextPiecePreview,
            displayName = "显示下一预览",
            defaultOn = true
        },
        new Entry
        {
            id = MoreSettingsIds.BoardGrid,
            displayName = "显示棋盘网格",
            defaultOn = true
        },
        new Entry
        {
            id = MoreSettingsIds.FluidSystem,
            displayName = "启用流体系统",
            defaultOn = true
        },
        new Entry
        {
            id = MoreSettingsIds.PieceSpecialEffects,
            displayName = "启用方块特殊效果",
            defaultOn = true
        },
        new Entry
        {
            id = MoreSettingsIds.RandomShapes,
            displayName = "启用随机形状",
            defaultOn = false
        },
        new Entry
        {
            id = MoreSettingsIds.ShapeLibrary,
            displayName = "形状库",
            defaultOn = false
        },
        new Entry
        {
            id = MoreSettingsIds.DebugKeys,
            displayName = "启用调试按键",
            defaultOn = false
        },
    };

    private readonly List<GameObject> _spawnedItems = new List<GameObject>(16);
    private GameObject _shapeLibraryList;
    private Vector3 _settingsListRestLocalPos;
    private bool _hasSettingsListRest;
    private bool _shapeLibraryVisible;
    private float _shapeLibraryPresent;
    private Coroutine _shapeLibraryAnim;
    private readonly List<LibraryFadeSlot> _libraryFadeSlots = new List<LibraryFadeSlot>(32);
    private readonly List<SpriteRenderer> _libraryCheckboxes = new List<SpriteRenderer>(16);

    private struct LibraryFadeSlot
    {
        public SpriteRenderer Sprite;
        public TextMesh Text;
        public Color BaseColor;
    }

    private const float ShapeLibraryAnimSeconds = 0.32f;

    private void OnEnable()
    {
        MoreSettingsMode.Changed += OnMoreSettingsModeChanged;
        MoreSettingsStore.Changed += OnStoreChanged;
        ShapeLibraryDrawStore.Changed += OnShapeLibraryDrawChanged;
        if (MoreSettingsMode.IsOpen)
            EnsureList();
    }

    private void OnDisable()
    {
        MoreSettingsMode.Changed -= OnMoreSettingsModeChanged;
        MoreSettingsStore.Changed -= OnStoreChanged;
        ShapeLibraryDrawStore.Changed -= OnShapeLibraryDrawChanged;
    }

    private void Start()
    {
        EnsureList();
        if (listScroll != null)
        {
            listScroll.RefreshAfterRebuild();
            listScroll.ScrollToTop();
        }
    }

    private void OnMoreSettingsModeChanged(bool open)
    {
        if (!open)
            return;

        EnsureList();
        if (listScroll != null)
        {
            listScroll.RefreshAfterRebuild();
            listScroll.ScrollToTop();
        }
    }

    private void OnStoreChanged()
    {
        RefreshBindings();
        bool want = MoreSettingsStore.ShapeLibrary;
        if (want == _shapeLibraryVisible)
            return;

        SetShapeLibraryPresented(want, animate: true);
    }

    private void OnShapeLibraryDrawChanged() => RefreshShapeLibraryBindings();

    private void EnsureList()
    {
        EnsureShapeLibraryEntry();
        int expected = CountValidEntries();
        if (_spawnedItems.Count != expected)
            RebuildList();
        else
            RefreshBindings();

        if (MoreSettingsStore.ShapeLibrary && _shapeLibraryList == null)
            SetShapeLibraryPresented(true, animate: false);
    }

    /// <summary>
    /// 场景里的选项数组可能还是旧的（编辑器未重载场景），运行时补上「形状库」。
    /// </summary>
    private void EnsureShapeLibraryEntry()
    {
        if (HasEntry(MoreSettingsIds.ShapeLibrary))
            return;

        var entry = new Entry
        {
            id = MoreSettingsIds.ShapeLibrary,
            displayName = "形状库",
            defaultOn = false
        };

        if (entries == null || entries.Length == 0)
        {
            entries = new[] { entry };
            return;
        }

        var list = new List<Entry>(entries.Length + 1);
        bool inserted = false;
        for (int i = 0; i < entries.Length; i++)
        {
            Entry current = entries[i];
            if (!inserted &&
                current != null &&
                current.id == MoreSettingsIds.DebugKeys)
            {
                list.Add(entry);
                inserted = true;
            }

            list.Add(current);
        }

        if (!inserted)
            list.Add(entry);

        entries = list.ToArray();
    }

    private bool HasEntry(string id)
    {
        if (entries == null || string.IsNullOrEmpty(id))
            return false;

        for (int i = 0; i < entries.Length; i++)
        {
            Entry entry = entries[i];
            if (entry != null && entry.id == id)
                return true;
        }

        return false;
    }

    private int CountValidEntries()
    {
        if (entries == null)
            return 0;

        int count = 0;
        for (int i = 0; i < entries.Length; i++)
        {
            Entry entry = entries[i];
            if (entry != null && !string.IsNullOrEmpty(entry.id))
                count++;
        }

        return count;
    }

    private void RebuildList()
    {
        Resolve();
        ClearSpawned();
        ClearOrphanItemsUnderRoot();

        if (itemPrefab == null || listRoot == null || entries == null)
        {
            if (itemPrefab == null)
                Debug.LogWarning("[MoreSettingsWallView] 未指定条目模板（ItemPrefab）。", this);
            if (listRoot == null)
                Debug.LogWarning("[MoreSettingsWallView] 未指定列表内容根（Content）。", this);
            return;
        }

        for (int i = 0; i < entries.Length; i++)
        {
            Entry entry = entries[i];
            if (entry == null || string.IsNullOrEmpty(entry.id))
                continue;

            GameObject instance = Instantiate(itemPrefab, listRoot);
            instance.name = "MoreSettingsItem_" + entry.id;
            instance.SetActive(true);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            _spawnedItems.Add(instance);

            MoreSettingsToggleItem item = instance.GetComponent<MoreSettingsToggleItem>();
            if (item == null)
                item = instance.GetComponentInChildren<MoreSettingsToggleItem>(true);
            if (item == null)
                continue;

            bool on = MoreSettingsStore.GetBool(entry.id, entry.defaultOn);
            item.Bind(entry.id, entry.displayName, on, OnItemToggled);
        }

        if (verticalLayout != null)
        {
            verticalLayout.enabled = true;
            verticalLayout.RebuildLayout();
        }

        if (listScroll != null)
            listScroll.RefreshAfterRebuild();

        SetShapeLibraryPresented(MoreSettingsStore.ShapeLibrary, animate: false);
    }

    private void RefreshBindings()
    {
        for (int i = 0; i < _spawnedItems.Count; i++)
        {
            GameObject go = _spawnedItems[i];
            if (go == null)
                continue;

            MoreSettingsToggleItem item = go.GetComponent<MoreSettingsToggleItem>();
            if (item == null)
                item = go.GetComponentInChildren<MoreSettingsToggleItem>(true);
            if (item == null || string.IsNullOrEmpty(item.EntryId))
                continue;

            Entry entry = FindEntry(item.EntryId);
            bool fallback = entry != null && entry.defaultOn;
            item.SetOn(MoreSettingsStore.GetBool(item.EntryId, fallback), notify: false);
        }
    }

    private Entry FindEntry(string id)
    {
        if (entries == null || string.IsNullOrEmpty(id))
            return null;

        for (int i = 0; i < entries.Length; i++)
        {
            Entry entry = entries[i];
            if (entry != null && entry.id == id)
                return entry;
        }

        return null;
    }

    private void OnItemToggled(string id, bool on)
    {
        if (string.IsNullOrEmpty(id))
            return;
        MoreSettingsStore.SetBool(id, on);
    }

    private void ClearSpawned()
    {
        for (int i = 0; i < _spawnedItems.Count; i++)
        {
            if (_spawnedItems[i] == null)
                continue;
            if (Application.isPlaying)
                Destroy(_spawnedItems[i]);
            else
                DestroyImmediate(_spawnedItems[i]);
        }

        _spawnedItems.Clear();
    }

    private void ClearOrphanItemsUnderRoot()
    {
        if (listRoot == null)
            return;

        for (int i = listRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = listRoot.GetChild(i);
            if (child == null)
                continue;
            if (!child.name.StartsWith("MoreSettingsItem_", StringComparison.Ordinal))
                continue;

            if (Application.isPlaying)
                Destroy(child.gameObject);
            else
                DestroyImmediate(child.gameObject);
        }
    }

    private void Resolve()
    {
        if (itemPrefab == null)
        {
#if UNITY_EDITOR
            itemPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefab/MoreSettingsItem_placeholder.prefab");
#endif
            if (itemPrefab == null)
            {
                Transform template = transform.Find("ItemPrefab");
                if (template != null)
                    itemPrefab = template.gameObject;
            }
        }

        if (listScroll == null)
            listScroll = GetComponentInChildren<AchievementWallListScroll>(true);

        if (listRoot == null)
        {
            if (listScroll != null && listScroll.ContentRoot != null)
                listRoot = listScroll.ContentRoot;
            else
            {
                Transform list = transform.Find("List");
                Transform content = list != null ? list.Find("Content") : transform.Find("Content");
                if (content != null)
                    listRoot = content;
            }
        }

        if (verticalLayout == null && listRoot != null)
            verticalLayout = listRoot.GetComponent<SpriteVerticalLayout>();
    }

    /// <summary>开启时设置列表向右滑，左侧形状库列表同时向左滑，两列居中分开。</summary>
    private void SetShapeLibraryPresented(bool open, bool animate)
    {
        _shapeLibraryVisible = open;
        if (!open && _shapeLibraryList == null)
        {
            _shapeLibraryPresent = 0f;
            if (_hasSettingsListRest && listScroll != null)
                listScroll.transform.localPosition = _settingsListRestLocalPos;
            return;
        }

        Resolve();
        if (listScroll == null)
            return;

        if (open)
        {
            if (itemPrefab == null)
                return;
            if (_shapeLibraryList == null)
            {
                _shapeLibraryList = CreateShapeLibraryList();
                RebuildShapeLibraryItems();
                CaptureLibraryFadeSlots();
            }

            if (_shapeLibraryList == null)
                return;

            _shapeLibraryList.SetActive(true);
        }

        if (!animate || ShapeLibraryAnimSeconds <= 0.0001f)
        {
            StopShapeLibraryAnim();
            ApplyShapeLibraryPose(open ? 1f : 0f);
            if (!open)
                DestroyShapeLibraryList();
            return;
        }

        if (_shapeLibraryAnim != null)
            StopCoroutine(_shapeLibraryAnim);
        _shapeLibraryAnim = StartCoroutine(CoShapeLibraryPose(open ? 1f : 0f));
    }

    private IEnumerator CoShapeLibraryPose(float target)
    {
        float from = _shapeLibraryPresent;
        float duration = Mathf.Max(0.01f, ShapeLibraryAnimSeconds);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / duration);
            float eased = u * u * (3f - 2f * u);
            ApplyShapeLibraryPose(Mathf.Lerp(from, target, eased));
            yield return null;
        }

        ApplyShapeLibraryPose(target);
        _shapeLibraryAnim = null;
        if (target <= 0.0001f)
            DestroyShapeLibraryList();
    }

    private void ApplyShapeLibraryPose(float t)
    {
        _shapeLibraryPresent = Mathf.Clamp01(t);
        if (listScroll == null)
            return;

        if (!_hasSettingsListRest)
        {
            _settingsListRestLocalPos = listScroll.transform.localPosition;
            _hasSettingsListRest = true;
        }

        float pitch = ShapeLibraryListPitch();
        float visualBias = (listScroll.ScrollbarWidth + listScroll.ScrollbarGap) * 0.5f;
        float settingsEndX = _settingsListRestLocalPos.x + pitch * 0.5f - visualBias;
        float libraryEndX = _settingsListRestLocalPos.x - pitch * 0.5f - visualBias;

        Vector3 settingsPos = _settingsListRestLocalPos;
        settingsPos.x = Mathf.Lerp(_settingsListRestLocalPos.x, settingsEndX, _shapeLibraryPresent);
        listScroll.transform.localPosition = settingsPos;

        if (_shapeLibraryList == null)
            return;

        Vector3 libraryPos = _settingsListRestLocalPos;
        libraryPos.x = Mathf.Lerp(_settingsListRestLocalPos.x, libraryEndX, _shapeLibraryPresent);
        _shapeLibraryList.transform.localPosition = libraryPos;
        _shapeLibraryList.transform.localRotation = listScroll.transform.localRotation;
        _shapeLibraryList.transform.localScale = listScroll.transform.localScale;
        ApplyLibraryFade(_shapeLibraryPresent);
    }

    private void LateUpdate()
    {
        if (_shapeLibraryList == null)
            return;

        // 滚动条每帧会写回不透明颜色，帧末再套一次渐隐曲线
        ApplyLibraryFade(_shapeLibraryPresent);
    }

    private void CaptureLibraryFadeSlots()
    {
        _libraryFadeSlots.Clear();
        _libraryCheckboxes.Clear();
        if (_shapeLibraryList == null)
            return;

        SpriteRenderer[] sprites = _shapeLibraryList.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < sprites.Length; i++)
        {
            SpriteRenderer sprite = sprites[i];
            if (sprite == null || IsShapeLibraryScrollbarGraphic(sprite.transform))
                continue;

            // 复选框颜色由开关自己改，渐隐只动透明度，避免关了仍被写回绿色
            if (sprite.gameObject.name == "Checkbox")
            {
                _libraryCheckboxes.Add(sprite);
                continue;
            }
            _libraryFadeSlots.Add(new LibraryFadeSlot
            {
                Sprite = sprite,
                BaseColor = sprite.color
            });
        }

        TextMesh[] texts = _shapeLibraryList.GetComponentsInChildren<TextMesh>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TextMesh text = texts[i];
            if (text == null || IsShapeLibraryScrollbarGraphic(text.transform))
                continue;
            _libraryFadeSlots.Add(new LibraryFadeSlot
            {
                Text = text,
                BaseColor = text.color
            });
        }
    }

    private static bool IsShapeLibraryScrollbarGraphic(Transform graphic)
    {
        Transform current = graphic;
        while (current != null)
        {
            if (current.name == "Scrollbar")
                return true;
            current = current.parent;
        }

        return false;
    }

    private void ApplyLibraryFade(float alpha)
    {
        float a = Mathf.Clamp01(alpha);
        for (int i = 0; i < _libraryFadeSlots.Count; i++)
        {
            LibraryFadeSlot slot = _libraryFadeSlots[i];
            Color color = slot.BaseColor;
            color.a *= a;
            if (slot.Sprite != null)
                slot.Sprite.color = color;
            if (slot.Text != null)
                slot.Text.color = color;
        }

        for (int i = 0; i < _libraryCheckboxes.Count; i++)
        {
            SpriteRenderer checkbox = _libraryCheckboxes[i];
            if (checkbox == null)
                continue;

            Color color = checkbox.color;
            color.a = a;
            checkbox.color = color;
        }
    }

    private void StopShapeLibraryAnim()
    {
        if (_shapeLibraryAnim == null)
            return;
        StopCoroutine(_shapeLibraryAnim);
        _shapeLibraryAnim = null;
    }

    private float ShapeLibraryListPitch()
    {
        return listScroll.MaskWidth + listScroll.ScrollbarWidth + listScroll.ScrollbarGap + 0.25f;
    }

    private GameObject CreateShapeLibraryList()
    {
        if (!_hasSettingsListRest && listScroll != null)
        {
            _settingsListRestLocalPos = listScroll.transform.localPosition;
            _hasSettingsListRest = true;
        }

        GameObject clone = Instantiate(listScroll.gameObject, listScroll.transform.parent);
        clone.name = "ShapeLibraryList";
        clone.transform.localScale = listScroll.transform.localScale;

        AchievementWallListScroll clonedScroll = clone.GetComponent<AchievementWallListScroll>();
        if (clonedScroll != null)
            clonedScroll.PrepareClonedInstance(listScroll);

        Transform content = clone.transform.Find("Content");
        if (content != null)
        {
            for (int i = content.childCount - 1; i >= 0; i--)
                DestroyImmediate(content.GetChild(i).gameObject);
        }

        return clone;
    }

    private void RebuildShapeLibraryItems()
    {
        if (_shapeLibraryList == null)
            return;

        Transform content = _shapeLibraryList.transform.Find("Content");
        if (content == null)
            return;

        for (int i = content.childCount - 1; i >= 0; i--)
            DestroyImmediate(content.GetChild(i).gameObject);

        List<string> libraryNames = CollectShapeLibraryNames(out List<string> displayNames);
        bool allOn = ShapeLibraryDrawStore.AreAllEnabled(libraryNames);

        SpawnShapeLibraryToggleItem(
            content,
            ShapeLibraryDrawStore.AllToggleId,
            ShapeLibraryDrawStore.GetAllToggleDisplayName(allOn),
            allOn);

        for (int i = 0; i < libraryNames.Count; i++)
        {
            string libraryName = libraryNames[i];
            SpawnShapeLibraryToggleItem(
                content,
                libraryName,
                displayNames[i],
                ShapeLibraryDrawStore.IsEnabled(libraryName));
        }

        SpriteVerticalLayout layout = content.GetComponent<SpriteVerticalLayout>();
        if (layout != null)
        {
            layout.enabled = true;
            layout.RebuildLayout();
        }

        AchievementWallListScroll scroll = _shapeLibraryList.GetComponent<AchievementWallListScroll>();
        if (scroll != null)
            scroll.RefreshAfterRebuild();
    }

    private static List<string> CollectShapeLibraryNames(out List<string> displayNames)
    {
        var names = new List<string>();
        displayNames = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        PieceShapeLibrarySelector selector = FindObjectOfType<PieceShapeLibrarySelector>();
        IReadOnlyList<PieceShapeLibrary> libraries = selector != null ? selector.Libraries : null;
        if (libraries == null)
            return names;

        for (int i = 0; i < libraries.Count; i++)
        {
            PieceShapeLibrary lib = libraries[i];
            if (lib == null)
                continue;

            string libraryName = lib.LibraryName;
            if (string.IsNullOrEmpty(libraryName) || !seen.Add(libraryName))
                continue;

            names.Add(libraryName);
            displayNames.Add(lib.ChineseDisplayName);
        }

        return names;
    }

    private void SpawnShapeLibraryToggleItem(
        Transform content,
        string entryId,
        string displayName,
        bool isOn)
    {
        if (itemPrefab == null || content == null)
            return;

        GameObject instance = Instantiate(itemPrefab, content);
        instance.name = "ShapeLibraryItem_" + entryId;
        instance.SetActive(true);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        MoreSettingsToggleItem item = instance.GetComponent<MoreSettingsToggleItem>();
        if (item == null)
            item = instance.GetComponentInChildren<MoreSettingsToggleItem>(true);
        if (item == null)
            return;

        item.Bind(entryId, displayName, isOn, OnLibraryToggled);

        TextMesh title = instance.GetComponentInChildren<TextMesh>(true);
        if (title != null)
        {
            Vector3 titlePos = title.transform.localPosition;
            titlePos.x = -1.6f;
            title.transform.localPosition = titlePos;
        }
    }

    private void RefreshShapeLibraryBindings()
    {
        if (_shapeLibraryList == null)
            return;

        List<string> libraryNames = CollectShapeLibraryNames(out _);
        bool allOn = ShapeLibraryDrawStore.AreAllEnabled(libraryNames);

        MoreSettingsToggleItem[] items = _shapeLibraryList.GetComponentsInChildren<MoreSettingsToggleItem>(true);
        for (int i = 0; i < items.Length; i++)
        {
            MoreSettingsToggleItem item = items[i];
            if (item == null || string.IsNullOrEmpty(item.EntryId))
                continue;

            if (string.Equals(item.EntryId, ShapeLibraryDrawStore.AllToggleId, StringComparison.Ordinal))
            {
                item.SetOn(allOn, notify: false);
                item.SetDisplayName(ShapeLibraryDrawStore.GetAllToggleDisplayName(allOn));
            }
            else
                item.SetOn(ShapeLibraryDrawStore.IsEnabled(item.EntryId), notify: false);
        }
    }

    private void OnLibraryToggled(string libraryName, bool on)
    {
        if (string.Equals(libraryName, ShapeLibraryDrawStore.AllToggleId, StringComparison.Ordinal))
        {
            List<string> libraryNames = CollectShapeLibraryNames(out _);
            ShapeLibraryDrawStore.SetAllEnabled(libraryNames, on);
            return;
        }

        ShapeLibraryDrawStore.SetEnabled(libraryName, on);
    }

    private void DestroyShapeLibraryList()
    {
        if (_shapeLibraryList != null)
        {
            Destroy(_shapeLibraryList);
            _shapeLibraryList = null;
        }

        _libraryFadeSlots.Clear();
        _libraryCheckboxes.Clear();

        if (_hasSettingsListRest && listScroll != null)
            listScroll.transform.localPosition = _settingsListRestLocalPos;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        Resolve();
    }
#endif
}
