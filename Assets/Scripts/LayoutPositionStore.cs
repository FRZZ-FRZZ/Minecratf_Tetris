using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// OreUI 布局位置本地存档（exe 同目录 JSON），下次进入自动还原。
/// </summary>
public static class LayoutPositionStore
{
    private const string FileName = "layout_save.json";
    private const string LegacyPrefix = "OreUI.Layout.v4.";
    private const string LegacyOreuiVisibleKey = LegacyPrefix + "OreuiVisible";
    private const float MaxLocalDistanceFromScene = 80f;

    [Serializable]
    private class SaveFile
    {
        public bool oreuiVisibleConfigured;
        public bool oreuiVisible = true;
        public PositionEntry[] positions = Array.Empty<PositionEntry>();
    }

    [Serializable]
    private class PositionEntry
    {
        public string key;
        public float x;
        public float y;
        public float z;
    }

    [Serializable]
    private class SaveFileDto
    {
        public bool oreuiVisibleConfigured;
        public bool oreuiVisible;
        public PositionEntry[] positions;
    }

    private static SaveFile _cache;
    private static bool _loaded;

    private static string FilePath => GameLocalPaths.GetFilePath(FileName);

    public static bool LoadOreuiVisible(bool defaultVisible = true)
    {
        EnsureLoaded();
        if (!_cache.oreuiVisibleConfigured)
            return defaultVisible;
        return _cache.oreuiVisible;
    }

    public static void SaveOreuiVisible(bool visible)
    {
        EnsureLoaded();
        _cache.oreuiVisibleConfigured = true;
        _cache.oreuiVisible = visible;
        Save();
    }

    public static bool TryLoad(string key, Transform target, Vector3 sceneLocalPosition)
    {
        if (target == null || string.IsNullOrWhiteSpace(key))
            return false;

        EnsureLoaded();
        string trimmed = key.Trim();
        if (!TryGetPosition(trimmed, out Vector3 local))
        {
            if (!TryMigratePositionFromPlayerPrefs(trimmed, out local))
                return false;

            SetPosition(trimmed, local);
            Save();
        }

        if (!IsFinite(local) ||
            (local - sceneLocalPosition).sqrMagnitude >
            MaxLocalDistanceFromScene * MaxLocalDistanceFromScene)
        {
            Delete(trimmed);
            return false;
        }

        target.localPosition = local;
        return true;
    }

    public static void Save(string key, Transform target)
    {
        if (target == null || string.IsNullOrWhiteSpace(key))
            return;

        Vector3 local = target.localPosition;
        if (!IsFinite(local))
            return;

        EnsureLoaded();
        SetPosition(key.Trim(), local);
        Save();
    }

    public static void Delete(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return;

        EnsureLoaded();
        string trimmed = key.Trim();
        if (!RemovePosition(trimmed))
            return;

        Save();
    }

    public static void Reload()
    {
        _loaded = false;
        EnsureLoaded();
    }

    private static void EnsureLoaded()
    {
        if (_loaded && _cache != null)
            return;

        _cache = new SaveFile();
        _loaded = true;

        string path = FilePath;
        if (File.Exists(path))
        {
            LoadFromFile(path);
            return;
        }

        MigrateOreuiVisibleFromPlayerPrefs();
        Save();
    }

    private static void LoadFromFile(string path)
    {
        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
                return;

            SaveFileDto dto = JsonUtility.FromJson<SaveFileDto>(json);
            if (dto == null)
                return;

            _cache.oreuiVisibleConfigured = dto.oreuiVisibleConfigured;
            _cache.oreuiVisible = dto.oreuiVisible;
            _cache.positions = dto.positions ?? Array.Empty<PositionEntry>();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[LayoutPositionStore] 读取失败，使用空记录: {e.Message}");
            _cache = new SaveFile();
        }
    }

    private static void MigrateOreuiVisibleFromPlayerPrefs()
    {
        if (!PlayerPrefs.HasKey(LegacyOreuiVisibleKey))
            return;

        _cache.oreuiVisibleConfigured = true;
        _cache.oreuiVisible = PlayerPrefs.GetInt(LegacyOreuiVisibleKey, 1) != 0;
    }

    private static bool TryMigratePositionFromPlayerPrefs(string key, out Vector3 local)
    {
        local = default;
        string legacyKey = LegacyPrefix + key;
        if (!PlayerPrefs.HasKey(legacyKey + ".x"))
            return false;

        local = new Vector3(
            PlayerPrefs.GetFloat(legacyKey + ".x"),
            PlayerPrefs.GetFloat(legacyKey + ".y"),
            PlayerPrefs.GetFloat(legacyKey + ".z"));
        return IsFinite(local);
    }

    private static void Save()
    {
        if (_cache == null)
            return;

        try
        {
            var dto = new SaveFileDto
            {
                oreuiVisibleConfigured = _cache.oreuiVisibleConfigured,
                oreuiVisible = _cache.oreuiVisible,
                positions = _cache.positions ?? Array.Empty<PositionEntry>(),
            };
            string json = JsonUtility.ToJson(dto, true);
            File.WriteAllText(FilePath, json);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[LayoutPositionStore] 写入失败: {e.Message}");
        }
    }

    private static bool TryGetPosition(string key, out Vector3 local)
    {
        local = default;
        if (_cache?.positions == null)
            return false;

        for (int i = 0; i < _cache.positions.Length; i++)
        {
            PositionEntry entry = _cache.positions[i];
            if (entry == null || string.IsNullOrEmpty(entry.key))
                continue;
            if (!string.Equals(entry.key, key, StringComparison.Ordinal))
                continue;

            local = new Vector3(entry.x, entry.y, entry.z);
            return true;
        }

        return false;
    }

    private static void SetPosition(string key, Vector3 local)
    {
        var list = new List<PositionEntry>(_cache.positions ?? Array.Empty<PositionEntry>());
        for (int i = 0; i < list.Count; i++)
        {
            PositionEntry entry = list[i];
            if (entry == null || !string.Equals(entry.key, key, StringComparison.Ordinal))
                continue;

            entry.x = local.x;
            entry.y = local.y;
            entry.z = local.z;
            _cache.positions = list.ToArray();
            return;
        }

        list.Add(new PositionEntry
        {
            key = key,
            x = local.x,
            y = local.y,
            z = local.z,
        });
        _cache.positions = list.ToArray();
    }

    private static bool RemovePosition(string key)
    {
        if (_cache?.positions == null || _cache.positions.Length == 0)
            return false;

        var list = new List<PositionEntry>(_cache.positions.Length);
        bool removed = false;
        for (int i = 0; i < _cache.positions.Length; i++)
        {
            PositionEntry entry = _cache.positions[i];
            if (entry == null || string.IsNullOrEmpty(entry.key))
                continue;
            if (string.Equals(entry.key, key, StringComparison.Ordinal))
            {
                removed = true;
                continue;
            }

            list.Add(entry);
        }

        if (!removed)
            return false;

        _cache.positions = list.ToArray();
        return true;
    }

    private static bool IsFinite(Vector3 v) =>
        !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
          float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
}
