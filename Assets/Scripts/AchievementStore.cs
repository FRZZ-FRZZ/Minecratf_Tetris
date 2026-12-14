using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// 成就存档：解锁状态写入独立 txt（玩家可改）；进度计数仍用 JSON。
/// txt 块格式：成就ID / 标题 / 描述 / 解锁状态 / 解锁日期；成就之间空行分隔。
/// 标题/描述仅供查阅，游戏内不读。
/// </summary>
public static class AchievementStore
{
    private const string StatsFileName = "achievement_save.json";
    private const string UnlockFileName = "achievement_unlocks.txt";
    private const string LegacyPrefix = "Achievement.v1.";

    [Serializable]
    private class StatsFileDto
    {
        public UnlockEntry[] unlocks;
        public int pieceLockCount;
        public int tntExplosionCount;
        public int netherPortalActivationCount;
        public int redstoneLampActivationCount;
    }

    [Serializable]
    private class UnlockEntry
    {
        public string id;
        public string unlockDate;
    }

    private class UnlockRow
    {
        public string Id = string.Empty;
        public string Title = string.Empty;
        public string Description = string.Empty;
        public bool Unlocked;
        public string UnlockDate = string.Empty;
    }

    private static readonly List<UnlockRow> _rows = new List<UnlockRow>(64);
    private static readonly Dictionary<string, UnlockRow> _byId =
        new Dictionary<string, UnlockRow>(StringComparer.Ordinal);

    private static int _pieceLockCount;
    private static int _tntExplosionCount;
    private static int _netherPortalActivationCount;
    private static int _redstoneLampActivationCount;

    private static bool _loaded;
    private static bool _prefsMigrated;
    private static bool _unlockFileDirty;

    private static string StatsFilePath => GameLocalPaths.GetFilePath(StatsFileName);
    private static string UnlockFilePath => GameLocalPaths.GetFilePath(UnlockFileName);

    public static bool IsUnlocked(string achievementId)
    {
        if (string.IsNullOrWhiteSpace(achievementId))
            return false;

        EnsureLoaded();
        return _byId.TryGetValue(achievementId.Trim(), out UnlockRow row) && row.Unlocked;
    }

    public static void Unlock(string achievementId)
    {
        if (string.IsNullOrWhiteSpace(achievementId))
            return;

        EnsureLoaded();
        string id = achievementId.Trim();
        UnlockRow row = GetOrCreateRow(id);
        if (row.Unlocked)
            return;

        row.Unlocked = true;
        if (string.IsNullOrWhiteSpace(row.UnlockDate))
            row.UnlockDate = FormatUnlockDate(DateTime.Now);
        _unlockFileDirty = true;
        SaveUnlockFile();
    }

    public static string GetUnlockDateText(string achievementId)
    {
        if (string.IsNullOrWhiteSpace(achievementId) || !IsUnlocked(achievementId))
            return string.Empty;

        return _byId.TryGetValue(achievementId.Trim(), out UnlockRow row)
            ? row.UnlockDate ?? string.Empty
            : string.Empty;
    }

    public static bool Lock(string achievementId) => ClearUnlockRecord(achievementId);

    public static bool ClearUnlockRecord(string achievementId)
    {
        if (string.IsNullOrWhiteSpace(achievementId))
            return false;

        EnsureLoaded();
        string id = achievementId.Trim();
        if (!_byId.TryGetValue(id, out UnlockRow row) || !row.Unlocked)
            return false;

        row.Unlocked = false;
        row.UnlockDate = string.Empty;
        _unlockFileDirty = true;
        SaveUnlockFile();
        return true;
    }

    public static void ClearProgressStats()
    {
        EnsureLoaded();
        _pieceLockCount = 0;
        _tntExplosionCount = 0;
        _netherPortalActivationCount = 0;
        _redstoneLampActivationCount = 0;
        SaveStatsFile();
    }

    public static int PieceLockCount
    {
        get
        {
            EnsureLoaded();
            return _pieceLockCount;
        }
    }

    public static int TntExplosionCount
    {
        get
        {
            EnsureLoaded();
            return _tntExplosionCount;
        }
    }

    public static int NetherPortalActivationCount
    {
        get
        {
            EnsureLoaded();
            return _netherPortalActivationCount;
        }
    }

    public static int RedstoneLampActivationCount
    {
        get
        {
            EnsureLoaded();
            return _redstoneLampActivationCount;
        }
    }

    public static int IncrementTntExplosionCount()
    {
        EnsureLoaded();
        _tntExplosionCount++;
        SaveStatsFile();
        return _tntExplosionCount;
    }

    public static int IncrementNetherPortalActivationCount()
    {
        EnsureLoaded();
        _netherPortalActivationCount++;
        SaveStatsFile();
        return _netherPortalActivationCount;
    }

    public static int AddRedstoneLampActivationCount(int delta)
    {
        if (delta <= 0)
            return RedstoneLampActivationCount;

        EnsureLoaded();
        _redstoneLampActivationCount += delta;
        SaveStatsFile();
        return _redstoneLampActivationCount;
    }

    public static int IncrementPieceLockCount()
    {
        EnsureLoaded();
        _pieceLockCount++;
        SaveStatsFile();
        return _pieceLockCount;
    }

    /// <summary>
    /// 成就表就绪后调用：同步 ID/标题/描述到 txt（游戏内仍用资源文本），并迁移旧存档。
    /// </summary>
    public static void EnsureLoadedWithAchievementIds(IEnumerable<string> achievementIds)
    {
        EnsureLoaded();
        if (achievementIds == null)
            return;

        bool catalogChanged = false;
        foreach (string rawId in achievementIds)
        {
            if (string.IsNullOrWhiteSpace(rawId))
                continue;
            string id = rawId.Trim();
            if (_byId.ContainsKey(id))
                continue;
            GetOrCreateRow(id);
            catalogChanged = true;
        }

        MigrateLegacyUnlocksIfNeeded(achievementIds);

        if (catalogChanged || _unlockFileDirty || !File.Exists(UnlockFilePath))
            SaveUnlockFile();
    }

    /// <summary>写入成就表中的标题/描述到 txt（仅供玩家查阅，运行时显示不读这些列）。</summary>
    public static void SyncCatalogMeta(IEnumerable<AchievementDefinition> definitions)
    {
        EnsureLoaded();
        if (definitions == null)
            return;

        bool changed = false;
        foreach (AchievementDefinition def in definitions)
        {
            if (def == null)
                continue;
            string id = def.Id;
            if (string.IsNullOrEmpty(id))
                continue;

            UnlockRow row = GetOrCreateRow(id);
            string title = def.Title ?? string.Empty;
            string description = def.Description ?? string.Empty;
            if (!string.Equals(row.Title, title, StringComparison.Ordinal) ||
                !string.Equals(row.Description, description, StringComparison.Ordinal))
            {
                row.Title = title;
                row.Description = description;
                changed = true;
            }
        }

        MigrateLegacyUnlocksIfNeeded(EnumerateRowIds());

        if (changed || _unlockFileDirty || !File.Exists(UnlockFilePath))
            SaveUnlockFile();
    }

    public static void Reload()
    {
        _loaded = false;
        _unlockFileDirty = false;
        _rows.Clear();
        _byId.Clear();
        // 不重置 _prefsMigrated：已有 txt 后以文件为准，避免打开成就墙时再次用 PlayerPrefs 覆盖玩家手改
        EnsureLoaded();
    }

    private static void EnsureLoaded()
    {
        if (_loaded)
            return;

        _rows.Clear();
        _byId.Clear();
        _pieceLockCount = 0;
        _tntExplosionCount = 0;
        _netherPortalActivationCount = 0;
        _redstoneLampActivationCount = 0;
        _loaded = true;
        _unlockFileDirty = false;

        LoadStatsFile();
        LoadUnlockFile();
        if (File.Exists(UnlockFilePath))
            _prefsMigrated = true;
    }

    private static void LoadStatsFile()
    {
        string path = StatsFilePath;
        if (!File.Exists(path))
        {
            MigrateStatsFromPlayerPrefs();
            SaveStatsFile();
            return;
        }

        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
                return;

            StatsFileDto dto = JsonUtility.FromJson<StatsFileDto>(json);
            if (dto == null)
                return;

            _pieceLockCount = Mathf.Max(0, dto.pieceLockCount);
            _tntExplosionCount = Mathf.Max(0, dto.tntExplosionCount);
            _netherPortalActivationCount = Mathf.Max(0, dto.netherPortalActivationCount);
            _redstoneLampActivationCount = Mathf.Max(0, dto.redstoneLampActivationCount);

            // 旧 JSON 里的 unlocks 仅作迁移源，不作为运行时主存
            if (dto.unlocks != null && dto.unlocks.Length > 0 && !File.Exists(UnlockFilePath))
            {
                for (int i = 0; i < dto.unlocks.Length; i++)
                {
                    UnlockEntry entry = dto.unlocks[i];
                    if (entry == null || string.IsNullOrWhiteSpace(entry.id))
                        continue;
                    UnlockRow row = GetOrCreateRow(entry.id.Trim());
                    row.Unlocked = true;
                    row.UnlockDate = entry.unlockDate ?? string.Empty;
                }

                _unlockFileDirty = true;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[AchievementStore] 读取进度 JSON 失败，使用空进度: {e.Message}");
        }
    }

    private static void LoadUnlockFile()
    {
        string path = UnlockFilePath;
        if (!File.Exists(path))
            return;

        try
        {
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            bool sawBlockFormat = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i] != null ? lines[i].TrimStart() : string.Empty;
                if (trimmed.StartsWith("[成就ID]:", StringComparison.Ordinal) ||
                    trimmed.StartsWith("[成就ID]：", StringComparison.Ordinal))
                {
                    sawBlockFormat = true;
                    break;
                }
            }

            if (sawBlockFormat)
                LoadUnlockFileBlocks(lines);
            else
                LoadUnlockFileLegacyCsv(lines);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[AchievementStore] 读取解锁 txt 失败，使用空记录: {e.Message}");
        }
    }

    private static void LoadUnlockFileBlocks(string[] lines)
    {
        UnlockRow current = null;
        for (int i = 0; i < lines.Length; i++)
        {
            string raw = lines[i] ?? string.Empty;
            string trimmed = raw.Trim();
            if (trimmed.StartsWith("#", StringComparison.Ordinal))
                continue;

            if (string.IsNullOrEmpty(trimmed))
            {
                CommitParsedRow(current);
                current = null;
                continue;
            }

            if (!TryReadLabeledField(trimmed, out string label, out string value))
                continue;

            if (IsLabel(label, "成就ID"))
            {
                CommitParsedRow(current);
                current = new UnlockRow { Id = value.Trim() };
                continue;
            }

            if (current == null || string.IsNullOrEmpty(current.Id))
                continue;

            if (IsLabel(label, "标题"))
                current.Title = value ?? string.Empty;
            else if (IsLabel(label, "描述"))
                current.Description = value ?? string.Empty;
            else if (IsLabel(label, "解锁状态"))
            {
                if (TryParseUnlockFlag(value, out bool unlocked))
                    current.Unlocked = unlocked;
            }
            else if (IsLabel(label, "解锁日期"))
                current.UnlockDate = value ?? string.Empty;
        }

        CommitParsedRow(current);
    }

    private static void LoadUnlockFileLegacyCsv(string[] lines)
    {
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
                continue;
            string trimmed = line.TrimStart();
            if (trimmed.StartsWith("#", StringComparison.Ordinal))
                continue;

            if (!TryParseLegacyCsvLine(line, out UnlockRow parsed))
                continue;

            CommitParsedRow(parsed);
        }

        // 旧 CSV 读入后下次保存会改写成新块格式
        _unlockFileDirty = true;
    }

    private static void CommitParsedRow(UnlockRow parsed)
    {
        if (parsed == null || string.IsNullOrWhiteSpace(parsed.Id))
            return;

        parsed.Id = parsed.Id.Trim();
        if (!parsed.Unlocked)
            parsed.UnlockDate = string.Empty;
        else if (parsed.UnlockDate == null)
            parsed.UnlockDate = string.Empty;

        if (_byId.TryGetValue(parsed.Id, out UnlockRow existing))
        {
            existing.Unlocked = parsed.Unlocked;
            existing.UnlockDate = parsed.UnlockDate;
            if (!string.IsNullOrEmpty(parsed.Title))
                existing.Title = parsed.Title;
            if (!string.IsNullOrEmpty(parsed.Description))
                existing.Description = parsed.Description;
        }
        else
        {
            _rows.Add(parsed);
            _byId[parsed.Id] = parsed;
        }
    }

    private static bool TryReadLabeledField(string line, out string label, out string value)
    {
        label = string.Empty;
        value = string.Empty;
        if (string.IsNullOrEmpty(line) || line[0] != '[')
            return false;

        int close = line.IndexOf(']');
        if (close <= 1)
            return false;

        label = line.Substring(1, close - 1).Trim();
        int colon = close + 1;
        while (colon < line.Length && (line[colon] == ':' || line[colon] == '：'))
            colon++;

        value = colon < line.Length ? line.Substring(colon) : string.Empty;
        // 保留描述原样，仅去掉首尾空格对 ID/状态更友好；标题描述保留中间内容
        if (!IsLabel(label, "描述") && !IsLabel(label, "标题"))
            value = value.Trim();
        else if (value.StartsWith(" ", StringComparison.Ordinal) || value.StartsWith("\t", StringComparison.Ordinal))
            value = value.TrimStart();

        return !string.IsNullOrEmpty(label);
    }

    private static bool IsLabel(string label, string expected) =>
        string.Equals(label, expected, StringComparison.Ordinal);

    private static void MigrateLegacyUnlocksIfNeeded(IEnumerable<string> achievementIds)
    {
        if (_prefsMigrated || achievementIds == null)
            return;

        bool changed = false;
        foreach (string rawId in achievementIds)
        {
            if (string.IsNullOrWhiteSpace(rawId))
                continue;

            string id = rawId.Trim();
            UnlockRow row = GetOrCreateRow(id);
            if (row.Unlocked)
                continue;

            string legacyUnlockKey = LegacyPrefix + id;
            if (PlayerPrefs.GetInt(legacyUnlockKey, 0) == 0)
                continue;

            row.Unlocked = true;
            row.UnlockDate = PlayerPrefs.GetString(LegacyPrefix + "date." + id, string.Empty);
            changed = true;
        }

        _prefsMigrated = true;
        if (changed)
            _unlockFileDirty = true;
    }

    private static IEnumerable<string> EnumerateRowIds()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            if (_rows[i] != null && !string.IsNullOrEmpty(_rows[i].Id))
                yield return _rows[i].Id;
        }
    }

    private static UnlockRow GetOrCreateRow(string id)
    {
        if (_byId.TryGetValue(id, out UnlockRow row))
            return row;

        row = new UnlockRow { Id = id };
        _rows.Add(row);
        _byId[id] = row;
        _unlockFileDirty = true;
        return row;
    }

    private static void MigrateStatsFromPlayerPrefs()
    {
        _pieceLockCount = Mathf.Max(0, PlayerPrefs.GetInt(LegacyPrefix + "stat.piece_lock_count", 0));
        _tntExplosionCount = Mathf.Max(0, PlayerPrefs.GetInt(LegacyPrefix + "stat.tnt_explosion_count", 0));
        _netherPortalActivationCount = Mathf.Max(
            0,
            PlayerPrefs.GetInt(LegacyPrefix + "stat.nether_portal_activation_count", 0));
        _redstoneLampActivationCount = Mathf.Max(
            0,
            PlayerPrefs.GetInt(LegacyPrefix + "stat.redstone_lamp_activation_count", 0));
    }

    private static void SaveStatsFile()
    {
        try
        {
            // unlocks 留空数组：解锁改由 txt 管理；保留字段以免旧工具读崩
            var dto = new StatsFileDto
            {
                unlocks = Array.Empty<UnlockEntry>(),
                pieceLockCount = _pieceLockCount,
                tntExplosionCount = _tntExplosionCount,
                netherPortalActivationCount = _netherPortalActivationCount,
                redstoneLampActivationCount = _redstoneLampActivationCount,
            };
            File.WriteAllText(StatsFilePath, JsonUtility.ToJson(dto, true), Encoding.UTF8);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[AchievementStore] 写入进度 JSON 失败: {e.Message}");
        }
    }

    private static void SaveUnlockFile()
    {
        try
        {
            var sb = new StringBuilder(_rows.Count * 96);

            bool wroteAny = false;
            for (int i = 0; i < _rows.Count; i++)
            {
                UnlockRow row = _rows[i];
                if (row == null || string.IsNullOrEmpty(row.Id))
                    continue;

                if (wroteAny)
                    sb.AppendLine();

                string date = row.Unlocked ? (row.UnlockDate ?? string.Empty) : string.Empty;
                sb.Append("[成就ID]:");
                sb.AppendLine(SanitizeSingleLine(row.Id));
                sb.Append("[标题]:");
                sb.AppendLine(SanitizeSingleLine(row.Title));
                sb.Append("[描述]:");
                sb.AppendLine(SanitizeSingleLine(row.Description));
                sb.Append("[解锁状态]:");
                sb.AppendLine(row.Unlocked ? "1" : "0");
                sb.Append("[解锁日期]:");
                sb.AppendLine(SanitizeSingleLine(date));
                wroteAny = true;
            }

            File.WriteAllText(UnlockFilePath, sb.ToString(), Encoding.UTF8);
            _unlockFileDirty = false;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[AchievementStore] 写入解锁 txt 失败: {e.Message}");
        }
    }

    private static string SanitizeSingleLine(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        return value.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
    }

    /// <summary>兼容旧版 CSV 单行：成就ID,标题,描述,0|1,日期</summary>
    private static bool TryParseLegacyCsvLine(string line, out UnlockRow row)
    {
        row = null;
        if (!TrySplitCsvLine(line, out List<string> fields) || fields.Count < 4)
            return false;

        string id;
        string title;
        string description;
        string statusText;
        string date;
        if (fields.Count == 4)
        {
            id = fields[0];
            title = fields[1];
            description = fields[2];
            statusText = fields[3];
            date = string.Empty;
        }
        else
        {
            id = fields[0];
            title = fields[1];
            description = fields[2];
            statusText = fields[fields.Count - 2];
            date = fields[fields.Count - 1];
            if (fields.Count > 5)
            {
                var descParts = new StringBuilder();
                for (int i = 2; i < fields.Count - 2; i++)
                {
                    if (i > 2)
                        descParts.Append(',');
                    descParts.Append(fields[i]);
                }

                description = descParts.ToString();
            }
        }

        if (string.IsNullOrWhiteSpace(id))
            return false;

        if (!TryParseUnlockFlag(statusText, out bool unlocked))
            return false;

        row = new UnlockRow
        {
            Id = id.Trim(),
            Title = title ?? string.Empty,
            Description = description ?? string.Empty,
            Unlocked = unlocked,
            UnlockDate = unlocked ? (date ?? string.Empty).Trim() : string.Empty,
        };
        return true;
    }

    private static bool TryParseUnlockFlag(string text, out bool unlocked)
    {
        unlocked = false;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string t = text.Trim();
        if (t == "1")
        {
            unlocked = true;
            return true;
        }

        if (t == "0")
        {
            unlocked = false;
            return true;
        }

        return false;
    }

    private static bool TrySplitCsvLine(string line, out List<string> fields)
    {
        fields = new List<string>(8);
        if (line == null)
            return false;

        var sb = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        sb.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                fields.Add(sb.ToString());
                sb.Length = 0;
            }
            else
            {
                sb.Append(c);
            }
        }

        fields.Add(sb.ToString());
        return true;
    }

    private static string FormatUnlockDate(DateTime now) =>
        $"{now.Year:0000}.{now.Month:00}.{now.Day:00}";
}
