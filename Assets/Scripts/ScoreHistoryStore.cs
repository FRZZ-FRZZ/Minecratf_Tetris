using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// 分数历史静态存档：每局追加写入文件，最高分仅与历史最高比较更新。
/// </summary>
public static class ScoreHistoryStore
{
    private const string FileName = "score_history.json";

    [Serializable]
    private class Data
    {
        public int highScore;
        public List<int> scores = new List<int>();
    }

    [Serializable]
    private class DataDto
    {
        public int highScore;
        public int[] scores;
    }

    private static Data _cache;
    private static bool _loaded;

    public static int HighScore
    {
        get
        {
            EnsureLoaded();
            return _cache.highScore;
        }
    }

    public static IReadOnlyList<int> Scores
    {
        get
        {
            EnsureLoaded();
            return _cache.scores;
        }
    }

    /// <summary>
    /// 失败时记录本局分数：追加历史，并仅与历史最高比较更新。
    /// 返回更新后的历史最高分。
    /// </summary>
    public static int RecordGame(int score)
    {
        EnsureLoaded();
        if (score < 0)
            score = 0;

        _cache.scores.Add(score);
        if (score > _cache.highScore)
            _cache.highScore = score;

        Save();
        return _cache.highScore;
    }

    /// <summary>
    /// 局内即时刷新：当前分超过历史最高时写入存档并返回 true。
    /// 不追加历史列表（历史仍只在局终 RecordGame 写入）。
    /// </summary>
    public static bool TryUpdateHighScore(int score)
    {
        EnsureLoaded();
        if (score < 0)
            score = 0;
        if (score <= _cache.highScore)
            return false;

        _cache.highScore = score;
        Save();
        return true;
    }

    public static void Reload()
    {
        _loaded = false;
        EnsureLoaded();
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

            DataDto dto = JsonUtility.FromJson<DataDto>(json);
            if (dto == null)
                return;

            _cache.highScore = Mathf.Max(0, dto.highScore);
            _cache.scores = new List<int>();
            if (dto.scores != null)
            {
                for (int i = 0; i < dto.scores.Length; i++)
                    _cache.scores.Add(Mathf.Max(0, dto.scores[i]));
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[ScoreHistoryStore] 读取失败，使用空记录: {e.Message}");
            _cache = new Data();
        }
    }

    private static void Save()
    {
        if (_cache == null)
            return;

        try
        {
            var dto = new DataDto
            {
                highScore = _cache.highScore,
                scores = _cache.scores.ToArray(),
            };
            string json = JsonUtility.ToJson(dto, true);
            File.WriteAllText(FilePath, json);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[ScoreHistoryStore] 写入失败: {e.Message}");
        }
    }
}
