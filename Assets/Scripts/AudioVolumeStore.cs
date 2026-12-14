using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 音量设置存档：主音量 / BGM / 音效（0～1）。
/// </summary>
public static class AudioVolumeStore
{
    private const string FileName = "audio_volume.json";

    [Serializable]
    private class Data
    {
        public float master = 1f;
        public float bgm = 1f;
        public float sfx = 1f;
    }

    private static Data _cache;
    private static bool _loaded;

    public static event Action Changed;

    public static float Master
    {
        get
        {
            EnsureLoaded();
            return _cache.master;
        }
    }

    public static float Bgm
    {
        get
        {
            EnsureLoaded();
            return _cache.bgm;
        }
    }

    public static float Sfx
    {
        get
        {
            EnsureLoaded();
            return _cache.sfx;
        }
    }

    public static void SetMaster(float value) => Set(ref _cache.master, value);

    public static void SetBgm(float value) => Set(ref _cache.bgm, value);

    public static void SetSfx(float value) => Set(ref _cache.sfx, value);

    public static void AdjustMaster(float delta) => SetMaster(Master + delta);

    public static void AdjustBgm(float delta) => SetBgm(Bgm + delta);

    public static void AdjustSfx(float delta) => SetSfx(Sfx + delta);

    public static void Reload()
    {
        _loaded = false;
        EnsureLoaded();
        Changed?.Invoke();
    }

    private static void Set(ref float field, float value)
    {
        EnsureLoaded();
        float next = Mathf.Clamp01(value);
        if (Mathf.Abs(field - next) < 0.0001f)
            return;

        field = next;
        Save();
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

            _cache.master = Mathf.Clamp01(dto.master);
            _cache.bgm = Mathf.Clamp01(dto.bgm);
            _cache.sfx = Mathf.Clamp01(dto.sfx);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[AudioVolumeStore] 读取失败，使用默认音量: {e.Message}");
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
            Debug.LogWarning($"[AudioVolumeStore] 写入失败: {e.Message}");
        }
    }
}
