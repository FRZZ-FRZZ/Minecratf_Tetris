using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 成就系统：解锁判定、存档，并通知右下角弹出条。
/// </summary>
[AddComponentMenu("Tetris/Achievement System")]
public class AchievementSystem : MonoBehaviour
{
    private static AchievementSystem _instance;

    [Header("弹出")]
    [ChineseLabel("成就弹出条")]
    [SerializeField] private AchievementToastView toastView;

    [Header("音效")]
    [ChineseLabel("音频总控")]
    [SerializeField] private AudioController audioController;
    [ChineseLabel("解锁音效")]
    [SerializeField] private AudioClip[] unlockSfxClips;

    [Header("成就表")]
    [ChineseLabel("成就定义列表")]
    [SerializeField] private AchievementDefinition[] achievements;

#if UNITY_EDITOR
    [Header("编辑器")]
    [ChineseLabel("成就导入文件夹")]
    [SerializeField] private UnityEngine.Object achievementImportFolder;
#endif

    private readonly Dictionary<string, AchievementDefinition> _byId =
        new Dictionary<string, AchievementDefinition>();

    private AchievementUnlockCondition[] _unlockConditions = System.Array.Empty<AchievementUnlockCondition>();

    /// <summary>成就解锁状态变化时触发（解锁或清除获得状态）。</summary>
    public event Action UnlockStateChanged;

    public static AchievementSystem Instance
    {
        get
        {
            if (_instance != null)
                return _instance;
            _instance = FindObjectOfType<AchievementSystem>();
            return _instance;
        }
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Debug.LogWarning("[AchievementSystem] 场景中存在多个实例，后者将被忽略。", this);
            return;
        }

        _instance = this;
        RebuildCatalog();
        ResolveToast();
        ResolveAudio();
    }

    /// <summary>方块成功锁定到棋盘后调用，检查条件并解锁成就。</summary>
    public void NotifyPieceLocked(PieceShape lockedShape)
    {
        RebuildCatalog();
        AchievementStore.IncrementPieceLockCount();

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnPieceLocked(this, lockedShape);
        }
    }

    /// <summary>分数变化后调用，检查分数类成就。</summary>
    public void NotifyScoreChanged(int score)
    {
        RebuildCatalog();

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            if (_unlockConditions[i] is ScoreAchievementUnlockCondition scoreCondition)
                scoreCondition.OnScoreChanged(this, score);
        }
    }

    /// <summary>TNT 爆炸后调用，检查爆炸类成就。</summary>
    public void NotifyTntExploded()
    {
        RebuildCatalog();
        AchievementStore.IncrementTntExplosionCount();

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnTntExploded(this);
        }
    }

    /// <summary>地狱传送门激活后调用，检查传送门类成就。</summary>
    public void NotifyNetherPortalActivated()
    {
        RebuildCatalog();
        AchievementStore.IncrementNetherPortalActivationCount();

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnNetherPortalActivated(this);
        }
    }

    /// <summary>红石灯被激活后调用，检查红石灯类成就。</summary>
    public void NotifyRedstoneLampActivated(int activatedCount = 1)
    {
        if (activatedCount <= 0)
            return;

        RebuildCatalog();
        AchievementStore.AddRedstoneLampActivationCount(activatedCount);

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnRedstoneLampActivated(this);
        }
    }

    /// <summary>消除一行且该行方块互不重复时调用。</summary>
    public void NotifyUniqueLineCleared()
    {
        RebuildCatalog();

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnUniqueLineCleared(this);
        }
    }

    /// <summary>可燃方块着火时调用，检查燃烧爆发类成就（含已烧毁的累计统计）。</summary>
    public void NotifyBlocksIgnited(int ignitedCount)
    {
        if (ignitedCount <= 0)
            return;

        RebuildCatalog();

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnBlocksIgnited(this, ignitedCount);
        }
    }

    /// <summary>棋盘组成变化后调用（锁定、消行、沙子等）。</summary>
    public void NotifyBoardCompositionChanged(TetrisBoard board)
    {
        if (board == null)
            return;

        RebuildCatalog();

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnBoardCompositionChanged(this, board);
        }
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    public bool IsUnlocked(string achievementId) =>
        AchievementStore.IsUnlocked(achievementId);

    public bool IsUnlocked(AchievementDefinition definition) =>
        definition != null && IsUnlocked(definition.Id);

    public AchievementDefinition GetDefinition(string achievementId) => FindDefinition(achievementId);

    /// <summary>成就墙/弹出用描述；分数类可随历史最高分动态生成。</summary>
    public string GetDisplayDescription(AchievementDefinition definition)
    {
        if (definition == null)
            return string.Empty;

        RebuildCatalog();

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            if (_unlockConditions[i] is ScoreAchievementUnlockCondition scoreCondition
                && scoreCondition.Achievement == definition)
            {
                string dynamic = scoreCondition.GetDynamicDescription();
                if (!string.IsNullOrEmpty(dynamic))
                    return dynamic;
            }
        }

        return definition.Description ?? string.Empty;
    }

    /// <summary>收集成就墙要显示的条目（顺序与成就表一致）。</summary>
    public void CollectForWall(List<AchievementDefinition> buffer, bool unlockedOnly)
    {
        if (buffer == null)
            return;

        buffer.Clear();
        RebuildCatalog();

        if (achievements == null)
            return;

        for (int i = 0; i < achievements.Length; i++)
            TryAddToWallBuffer(buffer, achievements[i], unlockedOnly);
    }

    private void TryAddToWallBuffer(
        List<AchievementDefinition> buffer,
        AchievementDefinition def,
        bool unlockedOnly)
    {
        if (def == null)
            return;
        if (unlockedOnly && !IsUnlocked(def))
            return;
        if (buffer.Contains(def))
            return;
        buffer.Add(def);
    }

    /// <summary>若尚未解锁则解锁并弹出；返回是否本次新解锁。</summary>
    public bool TryUnlock(string achievementId)
    {
        if (string.IsNullOrWhiteSpace(achievementId) || IsUnlocked(achievementId))
            return false;

        AchievementStore.Unlock(achievementId);
        AchievementDefinition def = FindDefinition(achievementId);
        NotifyUnlockStateChanged();
        ShowToast(def, achievementId);
        PlayUnlockSfx();
        return true;
    }

    /// <summary>若已解锁则清除获得状态；返回是否本次有变化。</summary>
    public bool TryLock(string achievementId)
    {
        if (string.IsNullOrWhiteSpace(achievementId) || !IsUnlocked(achievementId))
            return false;

        if (!AchievementStore.Lock(achievementId))
            return false;

        NotifyUnlockStateChanged();
        return true;
    }

    /// <summary>清除成就表中所有已获得状态与完成日期，并重置锁定进度。</summary>
    public int ClearAllUnlockStates()
    {
        RebuildCatalog();
        int cleared = 0;

        foreach (AchievementDefinition def in _byId.Values)
        {
            if (def == null)
                continue;
            if (AchievementStore.ClearUnlockRecord(def.Id))
                cleared++;
        }

        AchievementStore.ClearProgressStats();
        AchievementIgnitionTracker.Clear();
        NotifyUnlockStateChanged();
        return cleared;
    }

    /// <summary>若尚未解锁则解锁并弹出；返回是否本次新解锁。</summary>
    public bool TryUnlock(AchievementDefinition definition)
    {
        if (definition == null)
            return false;
        return TryUnlock(definition.Id);
    }

    /// <summary>测试用：仅弹出，不写入解锁存档（可重复触发）。</summary>
    public void ShowTestToast(string achievementId)
    {
        if (string.IsNullOrWhiteSpace(achievementId))
            return;

        AchievementDefinition def = FindDefinition(achievementId);
        ShowToast(def, achievementId.Trim());
    }

    private void ShowToast(AchievementDefinition def, string achievementId)
    {
        ResolveToast();
        if (toastView == null)
        {
            Debug.LogWarning(
                $"[AchievementSystem] 成就已解锁但无弹出条：{achievementId}",
                this);
            return;
        }

        if (def != null)
            toastView.Enqueue(def);
        else
            toastView.Enqueue(achievementId, string.Empty, null);
    }

    private AchievementDefinition FindDefinition(string achievementId)
    {
        if (string.IsNullOrWhiteSpace(achievementId))
            return null;

        RebuildCatalog();
        _byId.TryGetValue(achievementId.Trim(), out AchievementDefinition def);
        return def;
    }

    private void RebuildCatalog()
    {
        _byId.Clear();
        AppendAchievements(achievements);
        _unlockConditions = BuildUnlockConditions();
    }

    private AchievementUnlockCondition[] BuildUnlockConditions()
    {
        if (achievements == null || achievements.Length == 0)
            return System.Array.Empty<AchievementUnlockCondition>();

        var list = new List<AchievementUnlockCondition>(achievements.Length);
        for (int i = 0; i < achievements.Length; i++)
            TryAddUnlockCondition(list, achievements[i]?.UnlockCondition);

        return list.ToArray();
    }

    private static void TryAddUnlockCondition(
        List<AchievementUnlockCondition> list,
        AchievementUnlockCondition condition)
    {
        if (condition == null || list.Contains(condition))
            return;
        list.Add(condition);
    }

    private void AppendAchievements(AchievementDefinition[] list)
    {
        if (list == null)
            return;

        for (int i = 0; i < list.Length; i++)
        {
            AchievementDefinition def = list[i];
            if (def == null)
                continue;
            string id = def.Id;
            if (string.IsNullOrEmpty(id))
                continue;
            _byId[id] = def;
        }
    }

    private void ResolveToast()
    {
        if (toastView == null)
            toastView = FindObjectOfType<AchievementToastView>();
    }

    private void ResolveAudio()
    {
        if (audioController == null)
            audioController = FindObjectOfType<AudioController>();
    }

    private void PlayUnlockSfx()
    {
        if (unlockSfxClips == null || unlockSfxClips.Length == 0)
            return;

        ResolveAudio();
        if (audioController == null)
            return;

        audioController.PlaySfxRandomOverlay(unlockSfxClips);
    }

    private void NotifyUnlockStateChanged()
    {
        UnlockStateChanged?.Invoke();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        RebuildCatalog();
    }
#endif
}
