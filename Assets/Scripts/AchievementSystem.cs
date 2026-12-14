using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// 成就系统：解锁判定、存档，并通知右下角弹出条。
/// 仅对局进行中可推进条件与解锁；开屏/等待开局期间不获得成就。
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

    [Header("调试")]
    [ChineseLabel("打印解锁条件发现日志")]
    [SerializeField] private bool debugUnlockConditionDiscovery;

    [ChineseLabel("打印解锁事件日志")]
    [SerializeField] private bool debugUnlockEvents;

#if UNITY_EDITOR
    [Header("编辑器")]
    [ChineseLabel("成就导入文件夹")]
    [SerializeField] private UnityEngine.Object achievementImportFolder;
#endif

    private readonly Dictionary<string, AchievementDefinition> _byId =
        new Dictionary<string, AchievementDefinition>();

    private AchievementUnlockCondition[] _unlockConditions = Array.Empty<AchievementUnlockCondition>();
    private GameController _gameController;
    private bool _loggedConditionDiscovery;
    private bool _definitionsReady;
    private bool _conditionsReady;
    private bool _storeMetaSynced;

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

    public int UnlockConditionCount => _unlockConditions != null ? _unlockConditions.Length : 0;

    public bool DebugUnlockEventsEnabled => debugUnlockEvents;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Debug.LogWarning("[AchievementSystem] 场景中存在多个实例，后者将被忽略。", this);
            return;
        }

        _instance = this;
        LogDiscovery("Awake → EnsureCatalogReady");
        EnsureCatalogReady(forceRebuildConditions: true);
        ResolveToast();
        ResolveAudio();
        LogDiscovery(
            $"Awake 完成：成就定义={_byId.Count}，解锁条件={UnlockConditionCount}，toast={(toastView != null)}");
    }

    private void Start()
    {
        // 历史最高分已达标的分数成就：开局即补齐解锁（不依赖本局是否在进行）。
        EvaluateScoreAchievementsFromHighScore();
    }

    /// <summary>
    /// 用历史最高分检查并解锁分数类成就（不含「无旋转达分」等需本局条件者）。
    /// 开局或历史最高更新时调用。
    /// </summary>
    public void EvaluateScoreAchievementsFromHighScore()
    {
        EnsureCatalogReady();
        int highScore = ScoreHistoryStore.HighScore;
        if (highScore <= 0 || _unlockConditions == null || _unlockConditions.Length == 0)
            return;

        LogEvent($"EvaluateScoreAchievementsFromHighScore high={highScore} conditions={UnlockConditionCount}");

        bool previous = _unlockDespiteMatchEnded;
        _unlockDespiteMatchEnded = true;
        try
        {
            for (int i = 0; i < _unlockConditions.Length; i++)
            {
                if (_unlockConditions[i] is ScoreAchievementUnlockCondition scoreCondition)
                    scoreCondition.OnScoreChanged(this, highScore);
            }
        }
        finally
        {
            _unlockDespiteMatchEnded = previous;
        }
    }

    /// <summary>方块成功锁定到棋盘后调用，检查条件并解锁成就。</summary>
    public void NotifyPieceLocked(PieceShape lockedShape)
    {
        bool can = CanProgressAchievements();
        LogEvent(
            $"NotifyPieceLocked canProgress={can} shape={(lockedShape != null ? lockedShape.name : "null")} " +
            $"conditions={UnlockConditionCount} locks={AchievementStore.PieceLockCount}");
        if (!can)
            return;

        EnsureCatalogReady();
        int locks = AchievementStore.IncrementPieceLockCount();
        LogEvent($"IncrementPieceLockCount → {locks}，遍历 {_unlockConditions.Length} 个条件");

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition == null)
                continue;
            condition.OnPieceLocked(this, lockedShape);
        }
    }

    /// <summary>分数变化后调用，检查分数类成就。</summary>
    public void NotifyScoreChanged(int score)
    {
        if (!CanProgressAchievements())
            return;

        EnsureCatalogReady();
        LogEvent($"NotifyScoreChanged score={score} conditions={UnlockConditionCount}");

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition == null)
                continue;

            if (condition is ScoreAchievementUnlockCondition scoreCondition)
                scoreCondition.OnScoreChanged(this, score);
            else
                condition.OnScoreChanged(this, score);
        }
    }

    /// <summary>本局发生有效旋转时调用。</summary>
    public void NotifyPieceRotated()
    {
        MatchSession.MarkRotated();
    }

    /// <summary>新开一局时清零会话状态。</summary>
    public static void ResetMatchSession()
    {
        MatchSession.Reset();
    }

    /// <summary>本局是否已旋转过。</summary>
    public static bool HasRotatedThisMatch => MatchSession.HasRotated;

    /// <summary>消行涉及玻璃被吞噬态格时调用。</summary>
    public void NotifyGlassDevourLineCleared()
    {
        if (!CanProgressAchievements())
            return;

        EnsureCatalogReady();
        LogEvent($"NotifyGlassDevourLineCleared conditions={UnlockConditionCount}");

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnGlassDevourLineCleared(this);
        }
    }

    /// <summary>脚手架连锁掉落后消行时调用。</summary>
    public void NotifyScaffoldingCollapseLineCleared()
    {
        if (!CanProgressAchievements())
            return;

        EnsureCatalogReady();
        LogEvent($"NotifyScaffoldingCollapseLineCleared conditions={UnlockConditionCount}");

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnScaffoldingCollapseLineCleared(this);
        }
    }

    /// <summary>干海绵变成湿海绵时调用。</summary>
    public void NotifySpongeBecameWet()
    {
        if (!CanProgressAchievements())
            return;

        EnsureCatalogReady();
        LogEvent($"NotifySpongeBecameWet conditions={UnlockConditionCount}");

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnSpongeBecameWet(this);
        }
    }

    /// <summary>沙子下落落地后消行时调用。</summary>
    public void NotifySandFallLineCleared()
    {
        if (!CanProgressAchievements())
            return;

        EnsureCatalogReady();
        LogEvent($"NotifySandFallLineCleared conditions={UnlockConditionCount}");

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnSandFallLineCleared(this);
        }
    }

    /// <summary>消行涉及命令方块生成的方块时调用。</summary>
    public void NotifyCommandBlockSpawnLineCleared()
    {
        if (!CanProgressAchievements())
            return;

        EnsureCatalogReady();
        LogEvent($"NotifyCommandBlockSpawnLineCleared conditions={UnlockConditionCount}");

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnCommandBlockSpawnLineCleared(this);
        }
    }

    /// <summary>命令方块四邻有红石充能（双倍效率）时调用。</summary>
    public void NotifyCommandBlockRedstoneBoosted()
    {
        if (!CanProgressAchievements())
            return;

        EnsureCatalogReady();
        LogEvent($"NotifyCommandBlockRedstoneBoosted conditions={UnlockConditionCount}");

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnCommandBlockRedstoneBoosted(this);
        }
    }

    /// <summary>TNT 爆炸后调用，检查爆炸类成就。</summary>
    public void NotifyTntExploded(int explosionCount = 1)
    {
        if (explosionCount <= 0 || !CanProgressAchievements())
            return;

        EnsureCatalogReady();
        for (int i = 0; i < explosionCount; i++)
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
        if (!CanProgressAchievements())
            return;

        EnsureCatalogReady();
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
        if (activatedCount <= 0 || !CanProgressAchievements())
            return;

        EnsureCatalogReady();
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
        if (!CanProgressAchievements())
            return;

        EnsureCatalogReady();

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
        if (ignitedCount <= 0 || !CanProgressAchievements())
            return;

        EnsureCatalogReady();

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnBlocksIgnited(this, ignitedCount);
        }
    }

    /// <summary>铁砧一次下落砸穿结束后调用，检查单次清除数量类成就。</summary>
    public void NotifyAnvilSmashFall(int clearedCount)
    {
        if (clearedCount <= 0 || !CanProgressAchievements())
            return;

        EnsureCatalogReady();
        LogEvent($"NotifyAnvilSmashFall cleared={clearedCount} conditions={UnlockConditionCount}");

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnAnvilSmashFall(this, clearedCount);
        }
    }

    /// <summary>铁砧落到基岩/屏障上时调用。</summary>
    public void NotifyAnvilLandedOnIndestructible()
    {
        if (!CanProgressAchievements())
            return;

        EnsureCatalogReady();
        LogEvent($"NotifyAnvilLandedOnIndestructible conditions={UnlockConditionCount}");

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnAnvilLandedOnIndestructible(this);
        }
    }

    private bool _unlockDespiteMatchEnded;

    /// <summary>自定义形状库已禁用全部形状时硬降调用。</summary>
    public void NotifyHardDropWithAllShapeLibrariesDisabled()
    {
        if (!CanProgressAchievements())
            return;

        EnsureCatalogReady();
        LogEvent($"NotifyHardDropWithAllShapeLibrariesDisabled conditions={UnlockConditionCount}");

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnHardDropWithAllShapeLibrariesDisabled(this);
        }
    }

    /// <summary>水与满熔岩反应生成黑曜石时调用。</summary>
    public void NotifyLavaWaterObsidianCreated()
    {
        if (!CanProgressAchievements())
            return;

        EnsureCatalogReady();
        LogEvent($"NotifyLavaWaterObsidianCreated conditions={UnlockConditionCount}");

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnLavaWaterObsidianCreated(this);
        }
    }

    /// <summary>天气开启状态每帧累计；持续满条件秒数后解锁对应天气成就。</summary>
    public void NotifyWeatherHoldTick(bool rainActive, bool snowActive, float deltaSeconds)
    {
        if (deltaSeconds <= 0f || !CanProgressAchievements())
            return;

        WeatherAchievementHoldTracker.Tick(rainActive, snowActive, deltaSeconds);
        EnsureCatalogReady();

        float rainHold = WeatherAchievementHoldTracker.RainHoldSeconds;
        float snowHold = WeatherAchievementHoldTracker.SnowHoldSeconds;

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnWeatherHoldTick(this, rainHold, snowHold);
        }
    }

    /// <summary>打雷（落雷/雷声）时调用，检查打雷类成就。</summary>
    public void NotifyLightningStrike()
    {
        if (!CanProgressAchievements())
            return;

        EnsureCatalogReady();

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnLightningStrike(this);
        }
    }

    /// <summary>棋盘组成变化后调用（锁定、消除、流体反应等之后）。</summary>
    public void NotifyBoardCompositionChanged(TetrisBoard board)
    {
        if (board == null || !CanProgressAchievements())
            return;

        EnsureCatalogReady();

        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            AchievementUnlockCondition condition = _unlockConditions[i];
            if (condition != null)
                condition.OnBoardCompositionChanged(this, board);
        }
    }

    public bool IsUnlocked(string achievementId) =>
        AchievementStore.IsUnlocked(achievementId);

    public bool IsUnlocked(AchievementDefinition definition) =>
        definition != null && IsUnlocked(definition.Id);

    public AchievementDefinition GetDefinition(string achievementId) =>
        FindDefinition(achievementId);

    /// <summary>
    /// 成就是否应出现在成就墙。
    /// 「未解锁时隐藏」为 true 且未解锁：完全不进列表（不是半透明占位）。
    /// </summary>
    public bool ShouldShowOnWall(AchievementDefinition def, bool unlockedOnly)
    {
        if (def == null)
            return false;

        bool unlocked = IsUnlocked(def);
        if (unlockedOnly && !unlocked)
            return false;
        if (def.HideWhenLocked && !unlocked)
            return false;
        return true;
    }

    public string GetDisplayDescription(AchievementDefinition definition)
    {
        if (definition == null)
            return string.Empty;

        EnsureCatalogReady();
        for (int i = 0; i < _unlockConditions.Length; i++)
        {
            if (_unlockConditions[i] is ScoreAchievementUnlockCondition scoreCondition &&
                scoreCondition.Achievement == definition)
            {
                string dynamicDescription = scoreCondition.GetDynamicDescription();
                if (!string.IsNullOrEmpty(dynamicDescription))
                    return dynamicDescription;
            }
        }

        return definition.Description;
    }

    public void CollectForWall(List<AchievementDefinition> buffer, bool unlockedOnly)
    {
        if (buffer == null)
            return;

        buffer.Clear();
        EnsureCatalogReady();

        // 按 AchievementSystem 列表（Unity 配置）顺序，不按 ID 排序
        if (achievements == null)
            return;

        for (int i = 0; i < achievements.Length; i++)
        {
            AchievementDefinition def = achievements[i];
            if (def == null || string.IsNullOrEmpty(def.Id))
                continue;
            if (!_byId.ContainsKey(def.Id))
                continue;

            bool unlocked = IsUnlocked(def);
            if (unlockedOnly && !unlocked)
                continue;
            if (!unlocked && def.HideWhenLocked)
                continue;
            buffer.Add(def);
        }
    }

    public void CollectAllDefinitions(List<AchievementDefinition> buffer)
    {
        if (buffer == null)
            return;

        buffer.Clear();
        EnsureCatalogReady();

        if (achievements == null)
            return;

        for (int i = 0; i < achievements.Length; i++)
        {
            AchievementDefinition def = achievements[i];
            if (def != null && !string.IsNullOrEmpty(def.Id))
                buffer.Add(def);
        }
    }

    public void CollectWarmupClips(List<AudioClip> dst)
    {
        if (dst == null)
            return;
        AppendClips(dst, unlockSfxClips);
    }

    private static void AppendClips(List<AudioClip> dst, AudioClip[] clips)
    {
        if (clips == null)
            return;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null)
                dst.Add(clips[i]);
        }
    }

    /// <summary>若尚未解锁则解锁并弹出；返回是否本次新解锁。仅对局进行中可解锁。</summary>
    public bool TryUnlock(string achievementId)
    {
        bool can = CanProgressAchievements() || _unlockDespiteMatchEnded;
        LogEvent($"TryUnlock('{achievementId}') canProgress={can} already={IsUnlocked(achievementId)}");
        if (!can)
            return false;
        return UnlockInternal(achievementId, playFeedback: true);
    }

    /// <summary>调试用：无视对局状态，强制写入解锁到 txt 并可选弹出。</summary>
    public bool DebugForceUnlock(string achievementId, bool playFeedback = true)
    {
        LogEvent($"DebugForceUnlock('{achievementId}') already={IsUnlocked(achievementId)}");
        return UnlockInternal(achievementId, playFeedback);
    }

    private bool UnlockInternal(string achievementId, bool playFeedback)
    {
        if (string.IsNullOrWhiteSpace(achievementId) || IsUnlocked(achievementId))
        {
            LogEvent($"UnlockInternal skip id='{achievementId}'");
            return false;
        }

        AchievementStore.Unlock(achievementId);
        LogEvent($"AchievementStore.Unlock 已调用 → IsUnlocked={IsUnlocked(achievementId)}");
        AchievementDefinition def = FindDefinition(achievementId);
        if (def != null)
            AchievementStore.SyncCatalogMeta(new[] { def });

        NotifyUnlockStateChanged();
        if (playFeedback)
        {
            ShowToast(def, achievementId);
            PlayUnlockSfx();
        }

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
        EnsureCatalogReady();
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
        WeatherAchievementHoldTracker.Clear();
        MatchSession.Reset();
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

        EnsureCatalogReady();
        _byId.TryGetValue(achievementId.Trim(), out AchievementDefinition def);
        return def;
    }

    /// <summary>
    /// 热路径用：成就表与解锁条件只构建一次，避免每次落块/天气帧都扫盘写文件。
    /// </summary>
    private void EnsureCatalogReady(bool forceRebuildConditions = false)
    {
        if (!_definitionsReady)
        {
            _byId.Clear();
            AppendAchievements(achievements);
            _definitionsReady = true;
            AchievementStore.EnsureLoadedWithAchievementIds(_byId.Keys);
        }

        if (!_conditionsReady || forceRebuildConditions)
        {
            _unlockConditions = BuildUnlockConditions();
            _conditionsReady = true;
        }

        if (!_storeMetaSynced)
        {
            AchievementStore.SyncCatalogMeta(_byId.Values);
            _storeMetaSynced = true;
        }
    }

    /// <summary>强制重建（调试/重载存档用）。</summary>
    private void RebuildCatalog()
    {
        _definitionsReady = false;
        _conditionsReady = false;
        _storeMetaSynced = false;
        _loggedConditionDiscovery = false;
        EnsureCatalogReady(forceRebuildConditions: true);
    }

    /// <summary>重读解锁 txt 后重新同步成就表元数据（标题/描述仅写入文件供查阅）。</summary>
    public void ResyncUnlockStore()
    {
        AchievementStore.Reload();
        _storeMetaSynced = false;
        EnsureCatalogReady();
        AchievementStore.SyncCatalogMeta(_byId.Values);
        _storeMetaSynced = true;
    }

    private AchievementUnlockCondition[] BuildUnlockConditions()
    {
        bool log = debugUnlockConditionDiscovery && !_loggedConditionDiscovery;
        StringBuilder report = log ? new StringBuilder(512) : null;
        if (log)
        {
            report.AppendLine("[AchievementSystem][Discovery] ===== BuildUnlockConditions 开始 =====");
            report.AppendLine(
                $"playing={Application.isPlaying} platform={Application.platform} " +
                $"achievementsField={(achievements == null ? "null" : achievements.Length.ToString())}");
        }

        if (achievements == null || achievements.Length == 0)
        {
            if (log)
            {
                report.AppendLine("失败：achievements 列表为空");
                FlushDiscovery(report, 0);
            }

            return Array.Empty<AchievementUnlockCondition>();
        }

        var list = new List<AchievementUnlockCondition>(achievements.Length);

        int fromDef = 0;
        int defNull = 0;
        int condNullOnDef = 0;
        for (int i = 0; i < achievements.Length; i++)
        {
            AchievementDefinition def = achievements[i];
            if (def == null)
            {
                defNull++;
                continue;
            }

            AchievementUnlockCondition cond = def.UnlockCondition;
            if (cond == null)
            {
                condNullOnDef++;
                continue;
            }

            TryAddUnlockCondition(list, cond);
            fromDef++;
        }

        if (log)
        {
            report.AppendLine(
                $"StepA 定义引用：成功={fromDef}，defNull={defNull}，condNull={condNullOnDef}，list={list.Count}");
        }

        int beforeReg = list.Count;
        AppendUnlockConditionsFromRegistry(list, report);
        if (log)
            report.AppendLine($"StepB 注册表后 list={list.Count} (+{list.Count - beforeReg})");

#if UNITY_EDITOR
        // 仅在定义引用+注册表都不够时才扫盘，避免每次启动全量 AssetDatabase/IO
        if (list.Count == 0)
        {
            int beforeAdb = list.Count;
            AppendUnlockConditionsFromAssetDatabase(list, report);
            if (log)
                report.AppendLine($"StepC AssetDatabase 后 list={list.Count} (+{list.Count - beforeAdb})");

            if (list.Count == 0)
            {
                int beforeDirect = list.Count;
                AppendUnlockConditionsByDirectFileScan(list, report);
                if (log)
                    report.AppendLine($"StepD 直接文件扫描后 list={list.Count} (+{list.Count - beforeDirect})");
            }
        }
#endif

        if (log)
        {
            report.AppendLine($"最终解锁条件数={list.Count}");
            FlushDiscovery(report, list.Count);
        }

        if (list.Count == 0 && Application.isPlaying)
        {
            Debug.LogWarning(
                "[AchievementSystem] 未找到任何解锁条件，成就将无法自动解锁。需要时勾选「打印解锁条件发现日志」。",
                this);
        }

        return list.ToArray();
    }

    private void AppendUnlockConditionsFromRegistry(
        List<AchievementUnlockCondition> list,
        StringBuilder report)
    {
        UnityEngine.Object raw = Resources.Load("AchievementRegistry");
        if (report != null)
        {
            report.AppendLine(
                $"  B Resources.Load(\"AchievementRegistry\") raw={(raw == null ? "null" : raw.GetType().FullName)}");
        }

        AchievementRegistry registry = raw as AchievementRegistry;
        if (registry == null)
            registry = Resources.Load<AchievementRegistry>("AchievementRegistry");

        if (registry == null)
        {
            AchievementRegistry[] all = Resources.LoadAll<AchievementRegistry>(string.Empty);
            if (report != null)
                report.AppendLine($"  B LoadAll<AchievementRegistry> count={(all != null ? all.Length : 0)}");
            if (all != null && all.Length > 0)
                registry = all[0];
        }

        if (registry == null)
        {
            if (report != null)
                report.AppendLine("  B 失败：AchievementRegistry 未能从 Resources 加载");
            return;
        }

        AchievementUnlockCondition[] conditions = registry.UnlockConditions;
        if (report != null)
        {
            report.AppendLine(
                $"  B registry OK name={registry.name} unlockConditions={(conditions == null ? "null" : conditions.Length.ToString())}");
        }

        if (conditions == null)
            return;

        int nullSlots = 0;
        int added = 0;
        for (int i = 0; i < conditions.Length; i++)
        {
            AchievementUnlockCondition condition = conditions[i];
            if (condition == null)
            {
                nullSlots++;
                continue;
            }

            AchievementDefinition def = condition.Achievement;
            if (def != null)
                def.SetRuntimeUnlockCondition(condition);

            int before = list.Count;
            TryAddUnlockCondition(list, condition);
            if (list.Count > before)
                added++;
        }

        if (report != null)
            report.AppendLine($"  B 汇总：null槽={nullSlots}，新加入={added}");
    }

#if UNITY_EDITOR
    private void AppendUnlockConditionsFromAssetDatabase(
        List<AchievementUnlockCondition> list,
        StringBuilder report)
    {
        if (achievements == null)
            return;

        int foldersOk = 0;
        int guidsTotal = 0;
        int loadNull = 0;
        int loadWrongType = 0;
        int added = 0;
        int sampleLogged = 0;

        for (int i = 0; i < achievements.Length; i++)
        {
            AchievementDefinition def = achievements[i];
            if (def == null)
                continue;

            string path = UnityEditor.AssetDatabase.GetAssetPath(def);
            if (string.IsNullOrEmpty(path))
            {
                if (report != null && sampleLogged < 3)
                {
                    report.AppendLine($"  C[{i}] id={def.Id} GetAssetPath 空");
                    sampleLogged++;
                }

                continue;
            }

            string folder = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(folder))
                continue;

            foldersOk++;
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:ScriptableObject", new[] { folder });
            guidsTotal += guids != null ? guids.Length : 0;

            if (guids == null)
                continue;

            for (int g = 0; g < guids.Length; g++)
            {
                string condPath = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[g]);
                if (string.IsNullOrEmpty(condPath) ||
                    string.Equals(condPath, path, StringComparison.OrdinalIgnoreCase))
                    continue;

                UnityEngine.Object raw = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(condPath);
                var condition = raw as AchievementUnlockCondition;
                if (condition == null)
                {
                    if (raw == null)
                        loadNull++;
                    else
                        loadWrongType++;

                    if (report != null &&
                        sampleLogged < 6 &&
                        condPath.IndexOf("UnlockCondition", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        report.AppendLine(
                            $"  C 加载失败 path={condPath} raw={(raw == null ? "null" : raw.GetType().FullName)}");
                        sampleLogged++;
                    }

                    continue;
                }

                AchievementDefinition bound = condition.Achievement;
                if (bound != null && bound != def)
                    continue;

                def.SetRuntimeUnlockCondition(condition);
                int before = list.Count;
                TryAddUnlockCondition(list, condition);
                if (list.Count > before)
                    added++;
            }
        }

        if (report != null)
        {
            report.AppendLine(
                $"  C 汇总：有路径文件夹≈{foldersOk}，FindAssets总数={guidsTotal}，Load null={loadNull}，类型不符={loadWrongType}，新加入={added}");
        }
    }

    private void AppendUnlockConditionsByDirectFileScan(
        List<AchievementUnlockCondition> list,
        StringBuilder report)
    {
        if (achievements == null)
            return;

        int filesFound = 0;
        int loaded = 0;
        int added = 0;

        for (int i = 0; i < achievements.Length; i++)
        {
            AchievementDefinition def = achievements[i];
            if (def == null)
                continue;

            string path = UnityEditor.AssetDatabase.GetAssetPath(def);
            if (string.IsNullOrEmpty(path))
                continue;

            string folder = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                // AssetDatabase 路径 → 绝对路径
                string projectRoot = Path.GetDirectoryName(Application.dataPath);
                string abs = Path.Combine(projectRoot ?? string.Empty, folder ?? string.Empty);
                if (!Directory.Exists(abs))
                    continue;
                folder = abs;
            }
            else
            {
                string projectRoot = Path.GetDirectoryName(Application.dataPath);
                if (!Path.IsPathRooted(folder) && !string.IsNullOrEmpty(projectRoot))
                    folder = Path.Combine(projectRoot, folder);
            }

            if (!Directory.Exists(folder))
                continue;

            string[] files = Directory.GetFiles(folder, "*UnlockCondition*.asset");
            filesFound += files.Length;
            for (int f = 0; f < files.Length; f++)
            {
                string absFile = files[f].Replace('\\', '/');
                string assetPath = absFile;
                int assetsIdx = absFile.IndexOf("/Assets/", StringComparison.OrdinalIgnoreCase);
                if (assetsIdx >= 0)
                    assetPath = absFile.Substring(assetsIdx + 1); // "Assets/..."
                else if (absFile.StartsWith(Application.dataPath.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase))
                    assetPath = "Assets" + absFile.Substring(Application.dataPath.Replace('\\', '/').Length);

                UnityEngine.Object raw = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath);
                var condition = raw as AchievementUnlockCondition;
                if (condition == null)
                {
                    if (report != null && added + loaded < 4)
                        report.AppendLine(
                            $"  D 失败 assetPath={assetPath} raw={(raw == null ? "null" : raw.GetType().FullName)}");
                    continue;
                }

                loaded++;
                def.SetRuntimeUnlockCondition(condition);
                int before = list.Count;
                TryAddUnlockCondition(list, condition);
                if (list.Count > before)
                {
                    added++;
                    if (report != null && added <= 5)
                        report.AppendLine(
                            $"  D +{condition.GetType().Name} for {def.Id} via {assetPath}");
                }
            }
        }

        if (report != null)
            report.AppendLine($"  D 汇总：匹配文件={filesFound}，加载成功={loaded}，新加入={added}");
    }
#endif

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

    /// <summary>仅对局进行中（已按开始键且未结束）可推进/解锁成就。</summary>
    public bool CanProgressAchievements()
    {
        if (_gameController == null)
            _gameController = FindObjectOfType<GameController>();
        return _gameController != null && _gameController.IsMatchPlaying;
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

    private void FlushDiscovery(StringBuilder report, int finalCount)
    {
        if (!debugUnlockConditionDiscovery)
            return;

        // 每局只打一次完整发现报告，避免墙预加载反复 Rebuild 刷屏
        if (_loggedConditionDiscovery)
            return;

        _loggedConditionDiscovery = true;
        Debug.Log(report.ToString().TrimEnd(), this);
    }

    private void LogDiscovery(string message)
    {
        if (!debugUnlockConditionDiscovery)
            return;
        Debug.Log($"[AchievementSystem][Discovery] {message}", this);
    }

    private void LogEvent(string message)
    {
        if (!debugUnlockEvents)
            return;
        Debug.Log($"[AchievementSystem][Event] {message}", this);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // 不在 OnValidate 里 RebuildCatalog
    }
#endif

    /// <summary>单局成就会话状态（开局清零）。</summary>
    private static class MatchSession
    {
        public static bool HasRotated { get; private set; }

        public static void Reset()
        {
            HasRotated = false;
        }

        public static void MarkRotated()
        {
            HasRotated = true;
        }
    }
}
