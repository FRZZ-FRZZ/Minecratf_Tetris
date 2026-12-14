using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// 形状库抽取开关：按库名称记住哪些库可以参与抽取。未记录的库默认允许。
/// 仅在「形状库」总开关打开时生效。
/// </summary>
public static class ShapeLibraryDrawStore
{
    /// <summary>更多设置形状库列表首位「全部打开/关闭」条目 ID（非真实库名）。</summary>
    public const string AllToggleId = "__shape_library_all__";

    public const string AllToggleOnLabel = "全部打开";
    public const string AllToggleOffLabel = "全部关闭";

    public static string GetAllToggleDisplayName(bool allEnabled) =>
        allEnabled ? AllToggleOnLabel : AllToggleOffLabel;

    private const string FileName = "shape_library_draw.json";

    [Serializable]
    private class Data
    {
        public string[] disabledLibraryNames;
    }

    private static readonly HashSet<string> Disabled =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private static bool _loaded;

    public static event Action Changed;

    /// <summary>该库当前能否被抽取。总开关关闭时一律允许。</summary>
    public static bool AllowsDraw(string libraryName)
    {
        if (!MoreSettingsStore.ShapeLibrary)
            return true;

        EnsureLoaded();
        if (string.IsNullOrEmpty(libraryName))
            return true;

        return !Disabled.Contains(libraryName);
    }

    public static bool IsEnabled(string libraryName)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(libraryName))
            return true;
        return !Disabled.Contains(libraryName);
    }

    /// <summary>列表中全部库是否都处于开启。</summary>
    public static bool AreAllEnabled(IReadOnlyList<string> libraryNames)
    {
        EnsureLoaded();
        if (libraryNames == null || libraryNames.Count == 0)
            return true;

        for (int i = 0; i < libraryNames.Count; i++)
        {
            string name = libraryNames[i];
            if (string.IsNullOrEmpty(name))
                continue;
            if (Disabled.Contains(name))
                return false;
        }

        return true;
    }

    public static void SetEnabled(string libraryName, bool enabled)
    {
        if (string.IsNullOrEmpty(libraryName) ||
            string.Equals(libraryName, AllToggleId, StringComparison.Ordinal))
            return;

        EnsureLoaded();
        bool contains = Disabled.Contains(libraryName);
        if (enabled)
        {
            if (!contains)
                return;
            Disabled.Remove(libraryName);
        }
        else
        {
            if (contains)
                return;
            Disabled.Add(libraryName);
        }

        Save();
        Changed?.Invoke();
    }

    /// <summary>开启：清空禁用表（全部可抽）；关闭：将给定库全部写入禁用表。</summary>
    public static void SetAllEnabled(IReadOnlyList<string> libraryNames, bool enabled)
    {
        EnsureLoaded();
        bool changed = false;

        if (enabled)
        {
            if (Disabled.Count > 0)
            {
                Disabled.Clear();
                changed = true;
            }
        }
        else if (libraryNames != null)
        {
            for (int i = 0; i < libraryNames.Count; i++)
            {
                string name = libraryNames[i];
                if (string.IsNullOrEmpty(name))
                    continue;
                if (Disabled.Add(name))
                    changed = true;
            }
        }

        if (!changed)
            return;

        Save();
        Changed?.Invoke();
    }

    private static string FilePath => GameLocalPaths.GetFilePath(FileName);

    private static void EnsureLoaded()
    {
        if (_loaded)
            return;

        _loaded = true;
        Disabled.Clear();

        string path = FilePath;
        if (!File.Exists(path))
            return;

        try
        {
            string json = File.ReadAllText(path);
            Data dto = JsonUtility.FromJson<Data>(json);
            if (dto?.disabledLibraryNames == null)
                return;

            for (int i = 0; i < dto.disabledLibraryNames.Length; i++)
            {
                string name = dto.disabledLibraryNames[i];
                if (!string.IsNullOrEmpty(name))
                    Disabled.Add(name);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[ShapeLibraryDrawStore] 读取失败，默认全部可抽: {e.Message}");
            Disabled.Clear();
        }
    }

    private static void Save()
    {
        try
        {
            var names = new string[Disabled.Count];
            Disabled.CopyTo(names);
            string json = JsonUtility.ToJson(new Data { disabledLibraryNames = names }, true);
            File.WriteAllText(FilePath, json);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[ShapeLibraryDrawStore] 写入失败: {e.Message}");
        }
    }
}
