using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 更多设置存档：布尔开关（多数默认开；「启用随机形状」「启用调试按键」默认关）。
/// </summary>
public static class MoreSettingsStore
{
    private const string FileName = "more_settings.json";

    [Serializable]
    private class Data
    {
        public bool lockCameraImpulse = true;
        public bool lockFlash = true;
        public bool vibrate = true;
        public bool weatherEffects = true;
        public bool wetReflect = true;
        public bool thunderSkyFlash = true;
        public bool achievementToast = true;
        public bool nextPiecePreview = true;
        public bool boardGrid = true;
        public bool fluidSystem = true;
        public bool pieceSpecialEffects = true;
        public bool randomShapes;
        public bool shapeLibrary;
        public bool debugKeys;
    }

    private static Data _cache;
    private static bool _loaded;

    public static event Action Changed;

    public static bool LockCameraImpulse => GetBool(MoreSettingsIds.LockCameraImpulse);
    public static bool LockFlash => GetBool(MoreSettingsIds.LockFlash);
    public static bool Vibrate => GetBool(MoreSettingsIds.Vibrate);
    public static bool WeatherEffects => GetBool(MoreSettingsIds.WeatherEffects);
    public static bool WetReflect => GetBool(MoreSettingsIds.WetReflect);
    public static bool ThunderSkyFlash => GetBool(MoreSettingsIds.ThunderSkyFlash);
    public static bool AchievementToast => GetBool(MoreSettingsIds.AchievementToast);
    public static bool NextPiecePreview => GetBool(MoreSettingsIds.NextPiecePreview);
    public static bool BoardGrid => GetBool(MoreSettingsIds.BoardGrid);
    public static bool FluidSystem => GetBool(MoreSettingsIds.FluidSystem);
    public static bool PieceSpecialEffects => GetBool(MoreSettingsIds.PieceSpecialEffects);
    public static bool RandomShapes => GetBool(MoreSettingsIds.RandomShapes, fallback: false);
    public static bool ShapeLibrary => GetBool(MoreSettingsIds.ShapeLibrary, fallback: false);
    public static bool DebugKeys => GetBool(MoreSettingsIds.DebugKeys, fallback: false);

    /// <summary>流体可流动：需同时开启流体系统与方块特殊效果。</summary>
    public static bool FluidFlowEnabled => FluidSystem && PieceSpecialEffects;

    public static bool GetBool(string id, bool fallback = true)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(id) || _cache == null)
            return fallback;

        switch (id)
        {
            case MoreSettingsIds.LockCameraImpulse: return _cache.lockCameraImpulse;
            case MoreSettingsIds.LockFlash: return _cache.lockFlash;
            case MoreSettingsIds.Vibrate: return _cache.vibrate;
            case MoreSettingsIds.WeatherEffects: return _cache.weatherEffects;
            case MoreSettingsIds.WetReflect: return _cache.wetReflect;
            case MoreSettingsIds.ThunderSkyFlash: return _cache.thunderSkyFlash;
            case MoreSettingsIds.AchievementToast: return _cache.achievementToast;
            case MoreSettingsIds.NextPiecePreview: return _cache.nextPiecePreview;
            case MoreSettingsIds.BoardGrid: return _cache.boardGrid;
            case MoreSettingsIds.FluidSystem: return _cache.fluidSystem;
            case MoreSettingsIds.PieceSpecialEffects: return _cache.pieceSpecialEffects;
            case MoreSettingsIds.RandomShapes: return _cache.randomShapes;
            case MoreSettingsIds.ShapeLibrary: return _cache.shapeLibrary;
            case MoreSettingsIds.DebugKeys: return _cache.debugKeys;
            default: return fallback;
        }
    }

    public static void SetBool(string id, bool value)
    {
        if (string.IsNullOrEmpty(id))
            return;

        EnsureLoaded();
        if (_cache == null)
            return;

        bool changed;
        switch (id)
        {
            case MoreSettingsIds.LockCameraImpulse:
                changed = _cache.lockCameraImpulse != value;
                _cache.lockCameraImpulse = value;
                break;
            case MoreSettingsIds.LockFlash:
                changed = _cache.lockFlash != value;
                _cache.lockFlash = value;
                break;
            case MoreSettingsIds.Vibrate:
                changed = _cache.vibrate != value;
                _cache.vibrate = value;
                break;
            case MoreSettingsIds.WeatherEffects:
                changed = _cache.weatherEffects != value;
                _cache.weatherEffects = value;
                break;
            case MoreSettingsIds.WetReflect:
                changed = _cache.wetReflect != value;
                _cache.wetReflect = value;
                break;
            case MoreSettingsIds.ThunderSkyFlash:
                changed = _cache.thunderSkyFlash != value;
                _cache.thunderSkyFlash = value;
                break;
            case MoreSettingsIds.AchievementToast:
                changed = _cache.achievementToast != value;
                _cache.achievementToast = value;
                break;
            case MoreSettingsIds.NextPiecePreview:
                changed = _cache.nextPiecePreview != value;
                _cache.nextPiecePreview = value;
                break;
            case MoreSettingsIds.BoardGrid:
                changed = _cache.boardGrid != value;
                _cache.boardGrid = value;
                break;
            case MoreSettingsIds.FluidSystem:
                changed = _cache.fluidSystem != value;
                _cache.fluidSystem = value;
                break;
            case MoreSettingsIds.PieceSpecialEffects:
                changed = _cache.pieceSpecialEffects != value;
                _cache.pieceSpecialEffects = value;
                break;
            case MoreSettingsIds.RandomShapes:
                changed = _cache.randomShapes != value;
                _cache.randomShapes = value;
                break;
            case MoreSettingsIds.ShapeLibrary:
                changed = _cache.shapeLibrary != value;
                _cache.shapeLibrary = value;
                break;
            case MoreSettingsIds.DebugKeys:
                changed = _cache.debugKeys != value;
                _cache.debugKeys = value;
                break;
            default:
                return;
        }

        if (!changed)
            return;

        Save();
        Changed?.Invoke();
    }

    public static void Reload()
    {
        _loaded = false;
        EnsureLoaded();
        Changed?.Invoke();
    }

    private static string FilePath => GameLocalPaths.GetFilePath(FileName);

    private static void EnsureLoaded()
    {
        if (_loaded && _cache != null)
            return;

        _cache = new Data();
        _loaded = true;

        string path = FilePath;
        if (!File.Exists(path))
            return;

        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
                return;

            Data dto = JsonUtility.FromJson<Data>(json);
            if (dto == null)
                return;

            _cache = dto;
            // JsonUtility 对旧存档缺字段的 bool 会读成 false，新开项需保持默认开
            if (json.IndexOf("\"fluidSystem\"", StringComparison.Ordinal) < 0)
                _cache.fluidSystem = true;
            if (json.IndexOf("\"pieceSpecialEffects\"", StringComparison.Ordinal) < 0)
                _cache.pieceSpecialEffects = true;
            if (json.IndexOf("\"vibrate\"", StringComparison.Ordinal) < 0)
                _cache.vibrate = true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[MoreSettingsStore] 读取失败，使用默认设置: {e.Message}");
            _cache = new Data();
        }
    }

    private static void Save()
    {
        if (_cache == null)
            return;

        try
        {
            string json = JsonUtility.ToJson(_cache, true);
            File.WriteAllText(FilePath, json);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[MoreSettingsStore] 写入失败: {e.Message}");
        }
    }
}
