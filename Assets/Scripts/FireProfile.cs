using UnityEngine;

/// <summary>
/// 火焰共用配置：贴图/动画、环境音、烧毁与传播。
/// 创建：Tools → Tetris → 特殊效果 → 火焰配置
/// </summary>
public class FireProfile : ScriptableObject
{
    [Header("外观")]
    [ChineseLabel("火焰 GIF/贴图")]
    [SerializeField] private Sprite fireSprite;

    [ChineseLabel("火焰动画帧率")]
    [SerializeField, Min(0.1f)] private float fireAnimFps = 10f;

    [ChineseLabel("火焰标签(供TNT检测)")]
    [SerializeField] private string fireTag = "火";

    [Header("环境音")]
    [ChineseLabel("火焰燃烧音效列表")]
    [SerializeField] private AudioClip[] fireBurnSfxClips;

    [ChineseLabel("判定间隔(秒)")]
    [SerializeField, Min(0.01f)] private float fireAmbientTickSeconds = 0.5f;

    [ChineseLabel("每格触发分母(1/N)")]
    [SerializeField, Min(1)] private int fireAmbientChanceDenom = 24;

    [ChineseLabel("最多重叠数")]
    [SerializeField, Min(1)] private int fireAmbientMaxOverlap = 3;

    [ChineseLabel("音调最小")]
    [SerializeField, Range(0.1f, 3f)] private float fireAmbientPitchMin = 0.3f;

    [ChineseLabel("音调最大")]
    [SerializeField, Range(0.1f, 3f)] private float fireAmbientPitchMax = 1f;

    [ChineseLabel("音量最小")]
    [SerializeField, Range(0f, 1f)] private float fireAmbientVolumeMin = 0.5f;

    [ChineseLabel("音量最大")]
    [SerializeField, Range(0f, 1f)] private float fireAmbientVolumeMax = 1f;

    [Header("烧毁")]
    [ChineseLabel("烧毁最短(秒)")]
    [SerializeField, Min(0.05f)] private float burnSecondsMin = 2f;

    [ChineseLabel("烧毁最长(秒)")]
    [SerializeField, Min(0.05f)] private float burnSecondsMax = 5f;

    [ChineseLabel("树叶烧毁时间倍率")]
    [SerializeField, Min(0.1f)] private float leafBurnDurationMultiplier = 2f;

    [Header("传播")]
    [ChineseLabel("传播判定间隔(秒)")]
    [SerializeField, Min(0.05f)] private float spreadIntervalSeconds = 0.5f;

    [ChineseLabel("七格每格点燃概率")]
    [SerializeField, Range(0f, 1f)] private float spreadChancePerCell = 0.15f;

    [Header("上方生火")]
    [ChineseLabel("上方生火判定间隔(秒)")]
    [SerializeField, Min(0.05f)] private float spawnAboveIntervalSeconds = 0.5f;

    [ChineseLabel("上方生火概率")]
    [SerializeField, Range(0f, 1f)] private float spawnAboveChance = 0.08f;

    [Header("空格火熄灭")]
    [ChineseLabel("不可燃上存续最短(秒)")]
    [SerializeField, Min(0.05f)] private float fireLifeSecondsMin = 3f;

    [ChineseLabel("不可燃上存续最长(秒)")]
    [SerializeField, Min(0.05f)] private float fireLifeSecondsMax = 8f;

    [SerializeField, HideInInspector] private byte[] embeddedGifBytes;

    private Sprite[] _cachedFireFrames;

    public Sprite FireSprite => fireSprite;
    public float FireAnimFps => fireAnimFps;

    public string FireTag =>
        string.IsNullOrWhiteSpace(fireTag) ? PieceShape.EffectFire : fireTag.Trim();

    public AudioClip[] FireBurnSfxClips => fireBurnSfxClips;
    public float FireAmbientTickSeconds => fireAmbientTickSeconds;
    public int FireAmbientChanceDenom => fireAmbientChanceDenom;
    public int FireAmbientMaxOverlap => fireAmbientMaxOverlap;
    public float FireAmbientPitchMin => fireAmbientPitchMin;
    public float FireAmbientPitchMax => fireAmbientPitchMax;
    public float FireAmbientVolumeMin => fireAmbientVolumeMin;
    public float FireAmbientVolumeMax => fireAmbientVolumeMax;

    public float BurnSecondsMin => Mathf.Min(burnSecondsMin, burnSecondsMax);
    public float BurnSecondsMax => Mathf.Max(burnSecondsMin, burnSecondsMax);
    public float LeafBurnDurationMultiplier => Mathf.Max(0.1f, leafBurnDurationMultiplier);
    public float SpreadIntervalSeconds => spreadIntervalSeconds;
    public float SpreadChancePerCell => spreadChancePerCell;
    public float SpawnAboveIntervalSeconds => spawnAboveIntervalSeconds;
    public float SpawnAboveChance => spawnAboveChance;

    public float FireLifeSecondsMin => Mathf.Min(fireLifeSecondsMin, fireLifeSecondsMax);
    public float FireLifeSecondsMax => Mathf.Max(fireLifeSecondsMin, fireLifeSecondsMax);

    public Sprite[] GetFireFrames()
    {
        if (_cachedFireFrames != null && _cachedFireFrames.Length > 0)
            return _cachedFireFrames;

        if (fireSprite == null)
            return System.Array.Empty<Sprite>();

        _cachedFireFrames = GifSpriteLoader.LoadFramesFromSprite(fireSprite, embeddedGifBytes);
        if (_cachedFireFrames == null || _cachedFireFrames.Length == 0)
            _cachedFireFrames = new[] { fireSprite };

        return _cachedFireFrames;
    }

    public float RollBurnDuration(bool isLeaf = false)
    {
        float min = BurnSecondsMin;
        float max = BurnSecondsMax;
        if (max < min)
            max = min;
        float duration = Random.Range(min, max);
        if (isLeaf)
            duration *= LeafBurnDurationMultiplier;
        return duration;
    }

    public float RollFireLifeDuration()
    {
        float min = FireLifeSecondsMin;
        float max = FireLifeSecondsMax;
        if (max < min)
            max = min;
        return Random.Range(min, max);
    }

    private void OnValidate()
    {
        _cachedFireFrames = null;
        if (GifSpriteLoader.TryRefreshEmbeddedGifBytes(fireSprite, ref embeddedGifBytes))
        {
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }
        if (fireAnimFps < 0.1f)
            fireAnimFps = 0.1f;
        if (string.IsNullOrWhiteSpace(fireTag))
            fireTag = PieceShape.EffectFire;
        if (fireAmbientTickSeconds < 0.01f)
            fireAmbientTickSeconds = 0.01f;
        if (fireAmbientChanceDenom < 1)
            fireAmbientChanceDenom = 1;
        if (fireAmbientMaxOverlap < 1)
            fireAmbientMaxOverlap = 1;
        if (fireAmbientPitchMax < fireAmbientPitchMin)
            fireAmbientPitchMax = fireAmbientPitchMin;
        if (fireAmbientVolumeMax < fireAmbientVolumeMin)
            fireAmbientVolumeMax = fireAmbientVolumeMin;
        if (burnSecondsMin < 0.05f)
            burnSecondsMin = 0.05f;
        if (burnSecondsMax < burnSecondsMin)
            burnSecondsMax = burnSecondsMin;
        if (leafBurnDurationMultiplier < 0.1f)
            leafBurnDurationMultiplier = 0.1f;
        if (spreadIntervalSeconds < 0.05f)
            spreadIntervalSeconds = 0.05f;
        if (spawnAboveIntervalSeconds < 0.05f)
            spawnAboveIntervalSeconds = 0.05f;
        if (fireLifeSecondsMin < 0.05f)
            fireLifeSecondsMin = 0.05f;
        if (fireLifeSecondsMax < fireLifeSecondsMin)
            fireLifeSecondsMax = fireLifeSecondsMin;
    }
}
