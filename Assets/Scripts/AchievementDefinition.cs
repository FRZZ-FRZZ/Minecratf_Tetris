using UnityEngine;

/// <summary>
/// 单条成就配置。
/// 建议路径：Assets/Achievement/{achievementId}/{achievementId}.asset
/// 文件夹名必须与成就 ID 相同；同级另放解锁条件源资源（如 LockCountAchievementUnlockCondition.asset）。
/// </summary>
[CreateAssetMenu(
    fileName = "achievement_id",
    menuName = "Tetris/成就定义",
    order = 0)]
public class AchievementDefinition : ScriptableObject
{
    [ChineseLabel("成就ID")]
    [SerializeField] private string achievementId;

    [ChineseLabel("标题")]
    [SerializeField] private string title;

    [ChineseLabel("描述")]
    [SerializeField] private string description;

    [ChineseLabel("图标")]
    [SerializeField] private Sprite icon;

    [ChineseLabel("图标动画帧率")]
    [SerializeField, Min(0.1f)] private float iconAnimFps = 10f;

    [ChineseLabel("未解锁时隐藏")]
    [SerializeField] private bool hideWhenLocked;

    [SerializeField, HideInInspector] private byte[] embeddedGifBytes;

    /// <summary>多切片图集图标的序列帧（构建后也能播，不依赖 AssetDatabase）。</summary>
    [SerializeField, HideInInspector] private Sprite[] embeddedSpriteSheetFrames;

    [SerializeField, HideInInspector] private AchievementUnlockCondition unlockCondition;

    private Sprite[] _cachedIconFrames;

    public AchievementUnlockCondition UnlockCondition => unlockCondition;

    public string Id =>
        string.IsNullOrWhiteSpace(achievementId)
            ? name
            : achievementId.Trim();

    public string Title => title ?? string.Empty;

    public string Description => description ?? string.Empty;

    public Sprite Icon => icon;

    public float IconAnimFps => iconAnimFps;

    /// <summary>为 true 时：未解锁不进成就墙，解锁后才显示。</summary>
    public bool HideWhenLocked => hideWhenLocked;

    public Sprite[] GetIconFrames()
    {
        if (_cachedIconFrames != null && _cachedIconFrames.Length > 0)
            return _cachedIconFrames;

        if (icon == null)
            return System.Array.Empty<Sprite>();

        _cachedIconFrames = GifSpriteLoader.LoadFramesFromSprite(
            icon,
            embeddedGifBytes,
            embeddedSpriteSheetFrames);
        if (_cachedIconFrames == null || _cachedIconFrames.Length == 0)
            _cachedIconFrames = new[] { icon };

        return _cachedIconFrames;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!string.IsNullOrWhiteSpace(achievementId))
            name = achievementId.Trim();

        _cachedIconFrames = null;
        bool dirty = false;
        if (GifSpriteLoader.TryRefreshEmbeddedGifBytes(icon, ref embeddedGifBytes))
            dirty = true;
        if (GifSpriteLoader.TryRefreshEmbeddedSpriteSheetFrames(icon, ref embeddedSpriteSheetFrames))
            dirty = true;
        if (dirty)
            UnityEditor.EditorUtility.SetDirty(this);

        if (iconAnimFps < 0.1f)
            iconAnimFps = 0.1f;

        TryAutoBindUnlockCondition();
    }

    private void TryAutoBindUnlockCondition()
    {
        string path = UnityEditor.AssetDatabase.GetAssetPath(this);
        if (string.IsNullOrEmpty(path))
            return;

        string folder = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
        if (string.IsNullOrEmpty(folder))
            return;

        // 不能用 t:AchievementUnlockCondition：对子类 ScriptableObject 经常扫不到，反而会把已有引用清掉
        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:ScriptableObject", new[] { folder });
        AchievementUnlockCondition matched = null;
        for (int i = 0; i < guids.Length; i++)
        {
            string condPath = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrEmpty(condPath) ||
                string.Equals(condPath, path, System.StringComparison.OrdinalIgnoreCase))
                continue;

            var condition = UnityEditor.AssetDatabase.LoadAssetAtPath<AchievementUnlockCondition>(condPath);
            if (condition == null)
                continue;

            AchievementDefinition bound = condition.Achievement;
            if (bound != null && bound != this)
                continue;

            matched = condition;
            break;
        }

        // 扫不到时保留原引用，绝不写成 null
        if (matched == null || matched == unlockCondition)
            return;

        unlockCondition = matched;
        UnityEditor.EditorUtility.SetDirty(this);
    }

    /// <summary>运行时/编辑器补绑：供 AchievementSystem 在 UnlockCondition 为空时写入。</summary>
    public void EditorSetUnlockCondition(AchievementUnlockCondition condition)
    {
        if (condition == unlockCondition)
            return;
        unlockCondition = condition;
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif

    /// <summary>运行时设置解锁条件（不依赖 OnValidate / AssetDatabase）。</summary>
    public void SetRuntimeUnlockCondition(AchievementUnlockCondition condition)
    {
        if (condition == null)
            return;
        unlockCondition = condition;
    }
}
