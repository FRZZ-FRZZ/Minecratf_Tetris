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

    [SerializeField, HideInInspector] private byte[] embeddedGifBytes;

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

    public Sprite[] GetIconFrames()
    {
        if (_cachedIconFrames != null && _cachedIconFrames.Length > 0)
            return _cachedIconFrames;

        if (icon == null)
            return System.Array.Empty<Sprite>();

        _cachedIconFrames = GifSpriteLoader.LoadFramesFromSprite(icon, embeddedGifBytes);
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
        if (GifSpriteLoader.TryRefreshEmbeddedGifBytes(icon, ref embeddedGifBytes))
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

        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:AchievementUnlockCondition", new[] { folder });
        AchievementUnlockCondition matched = null;
        for (int i = 0; i < guids.Length; i++)
        {
            string condPath = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
            var condition = UnityEditor.AssetDatabase.LoadAssetAtPath<AchievementUnlockCondition>(condPath);
            if (condition == null)
                continue;

            AchievementDefinition bound = condition.Achievement;
            if (bound != null && bound != this)
                continue;

            matched = condition;
            break;
        }

        if (matched == unlockCondition)
            return;

        unlockCondition = matched;
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
