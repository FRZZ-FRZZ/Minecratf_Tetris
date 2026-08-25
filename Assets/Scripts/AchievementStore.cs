using System;
using UnityEngine;

/// <summary>
/// 成就解锁本地存档（PlayerPrefs）。
/// </summary>
public static class AchievementStore
{
    private const string Prefix = "Achievement.v1.";

    public static bool IsUnlocked(string achievementId)
    {
        if (string.IsNullOrWhiteSpace(achievementId))
            return false;
        return PlayerPrefs.GetInt(Prefix + achievementId.Trim(), 0) != 0;
    }

    public static void Unlock(string achievementId)
    {
        if (string.IsNullOrWhiteSpace(achievementId))
            return;

        string key = Prefix + achievementId.Trim();
        if (PlayerPrefs.GetInt(key, 0) != 0)
            return;

        PlayerPrefs.SetInt(key, 1);
        SaveUnlockDate(achievementId);
        PlayerPrefs.Save();
    }

    public static string GetUnlockDateText(string achievementId)
    {
        if (string.IsNullOrWhiteSpace(achievementId) || !IsUnlocked(achievementId))
            return string.Empty;

        return PlayerPrefs.GetString(UnlockDateKey(achievementId), string.Empty);
    }

    private static string UnlockDateKey(string achievementId) =>
        Prefix + "date." + achievementId.Trim();

    private static void SaveUnlockDate(string achievementId)
    {
        DateTime now = DateTime.Now;
        string text = $"{now.Year:0000}.{now.Month:00}.{now.Day:00}";
        PlayerPrefs.SetString(UnlockDateKey(achievementId), text);
    }

    public static bool Lock(string achievementId)
    {
        return ClearUnlockRecord(achievementId);
    }

    /// <summary>清除单条成就的解锁标记与完成日期。</summary>
    public static bool ClearUnlockRecord(string achievementId)
    {
        if (string.IsNullOrWhiteSpace(achievementId))
            return false;

        string id = achievementId.Trim();
        string unlockKey = Prefix + id;
        string dateKey = UnlockDateKey(id);
        bool hadData = PlayerPrefs.GetInt(unlockKey, 0) != 0 || PlayerPrefs.HasKey(dateKey);

        PlayerPrefs.DeleteKey(unlockKey);
        PlayerPrefs.DeleteKey(dateKey);
        if (hadData)
            PlayerPrefs.Save();

        return hadData;
    }

    /// <summary>清除累计锁定次数等成就进度统计。</summary>
    public static void ClearProgressStats()
    {
        PlayerPrefs.DeleteKey(PieceLockCountKey);
        PlayerPrefs.DeleteKey(TntExplosionCountKey);
        PlayerPrefs.DeleteKey(NetherPortalActivationCountKey);
        PlayerPrefs.DeleteKey(RedstoneLampActivationCountKey);
        PlayerPrefs.Save();
    }

    private const string PieceLockCountKey = Prefix + "stat.piece_lock_count";
    private const string TntExplosionCountKey = Prefix + "stat.tnt_explosion_count";
    private const string NetherPortalActivationCountKey = Prefix + "stat.nether_portal_activation_count";
    private const string RedstoneLampActivationCountKey = Prefix + "stat.redstone_lamp_activation_count";

    public static int PieceLockCount => PlayerPrefs.GetInt(PieceLockCountKey, 0);

    public static int TntExplosionCount => PlayerPrefs.GetInt(TntExplosionCountKey, 0);

    public static int NetherPortalActivationCount =>
        PlayerPrefs.GetInt(NetherPortalActivationCountKey, 0);

    public static int RedstoneLampActivationCount =>
        PlayerPrefs.GetInt(RedstoneLampActivationCountKey, 0);

    public static int IncrementTntExplosionCount()
    {
        int next = TntExplosionCount + 1;
        PlayerPrefs.SetInt(TntExplosionCountKey, next);
        PlayerPrefs.Save();
        return next;
    }

    public static int IncrementNetherPortalActivationCount()
    {
        int next = NetherPortalActivationCount + 1;
        PlayerPrefs.SetInt(NetherPortalActivationCountKey, next);
        PlayerPrefs.Save();
        return next;
    }

    public static int AddRedstoneLampActivationCount(int delta)
    {
        if (delta <= 0)
            return RedstoneLampActivationCount;

        int next = RedstoneLampActivationCount + delta;
        PlayerPrefs.SetInt(RedstoneLampActivationCountKey, next);
        PlayerPrefs.Save();
        return next;
    }

    public static int IncrementPieceLockCount()
    {
        int next = PieceLockCount + 1;
        PlayerPrefs.SetInt(PieceLockCountKey, next);
        PlayerPrefs.Save();
        return next;
    }
}
