using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// 材质形状库（可配置资源）：同一材质的形状 JSON + 双重权重（先抽库再抽形状）+ 多个可选特殊效果。
/// 创建：右键 Project → Create → Tetris → 材质形状库
/// </summary>
[CreateAssetMenu(
    fileName = "MaterialShapeLibrary",
    menuName = "Tetris/材质形状库",
    order = 0)]
public class PieceShapeLibrary : ScriptableObject
{
    [Serializable]
    public class ShapeEntry
    {
        [ChineseLabel("形状 JSON")]
        public TextAsset jsonAsset;

        /// <summary>旧字段；运行时权重以 JSON 内 PieceShape.weight 为准。</summary>
        [HideInInspector]
        public int weight = 1;
    }

    [ChineseLabel("库名称")]
    [SerializeField] private string libraryName = "未命名材质库";

    [ChineseLabel("中文显示名称")]
    [SerializeField] private string chineseDisplayName = "";

    [ChineseLabel("形状库标签")]
    [SerializeField] private string libraryTag = "";

    [Header("双重权重")]
    [ChineseLabel("第一层-库权重")]
    [SerializeField, Min(0f)] private float libraryWeight = 1f;

    [Header("实体标签")]
    [ChineseLabel("实体方块")]
    [SerializeField] private bool isSolidEntity = true;

    [ChineseLabel("可燃")]
    [SerializeField] private bool isCombustible = false;

    [Header("外观与音效")]
    [ChineseLabel("方块贴图")]
    [SerializeField] private Sprite pieceSprite;

    [ChineseLabel("锁定音效列表")]
    [SerializeField] private AudioClip[] lockSfxClips;

    [Header("特殊效果")]
    [ChineseLabel("特殊效果列表")]
    [SerializeField] private PieceEffect[] specialEffects;

    [SerializeField, HideInInspector]
    private PieceEffect specialEffect;

    [Header("形状")]
    [ChineseLabel("形状条目列表")]
    [SerializeField] private ShapeEntry[] shapeEntries;

    [FormerlySerializedAs("shapeJsonAssets")]
    [SerializeField, HideInInspector]
    private TextAsset[] shapeJsonAssets;

    private readonly List<PieceShape> _shapes = new List<PieceShape>();
    private readonly List<int> _weights = new List<int>();
    private bool _loaded;

    public string LibraryName =>
        string.IsNullOrWhiteSpace(libraryName)
            ? name
            : libraryName.Trim();

    /// <summary>列表等界面用的中文名；未填时回退库名称。</summary>
    public string ChineseDisplayName =>
        string.IsNullOrWhiteSpace(chineseDisplayName)
            ? LibraryName
            : chineseDisplayName.Trim();

    /// <summary>自定义分组标签；未填时使用库名称。</summary>
    public string LibraryTag =>
        string.IsNullOrWhiteSpace(libraryTag)
            ? LibraryName
            : libraryTag.Trim();

    /// <summary>
    /// 第一层库权重（可小数）：每次抽形状都会重新按此权重抽库，再在库内抽形状。
    /// </summary>
    public float LibraryWeight => Mathf.Max(0f, libraryWeight);

    /// <summary>实体方块标签（用于「上方是否有实体」等判定；碰撞规则以后再说）。</summary>
    public bool IsSolidEntity => isSolidEntity;

    /// <summary>可燃标签（默认可燃关闭；点燃/烧毁由火焰系统读取）。</summary>
    public bool IsCombustible => isCombustible;

    public Sprite PieceSprite => pieceSprite;

    public IReadOnlyList<AudioClip> LockSfxClips =>
        lockSfxClips ?? Array.Empty<AudioClip>();

    public IReadOnlyList<PieceEffect> SpecialEffects
    {
        get
        {
            MigrateLegacyEffect();
            return specialEffects ?? Array.Empty<PieceEffect>();
        }
    }

    public string EffectId
    {
        get
        {
            if (TryGetEffect<GlassPieceEffect>(out _))
                return PieceShape.EffectGlass;
            if (TryGetEffect<DirtSpecialEffect>(out _))
                return PieceShape.EffectDirt;
            if (TryGetEffect<ObsidianSpecialEffect>(out _))
                return PieceShape.EffectObsidian;
            if (TryGetEffect<TntSpecialEffect>(out _))
                return PieceShape.EffectTnt;
            if (TryGetEffect<NetherrackSpecialEffect>(out _))
                return PieceShape.EffectNetherrack;
            if (TryGetEffect<TreeSpecialEffect>(out _))
                return PieceShape.EffectTree;
            if (TryGetEffect<RedstoneSpecialEffect>(out var redstone))
                return redstone.EffectId;
            if (TryGetEffect<RedstoneLampSpecialEffect>(out var lamp))
                return lamp.EffectId;
            if (TryGetEffect<SlimeBlockSpecialEffect>(out var slime))
                return slime.EffectId;
            if (TryGetEffect<CactusSpecialEffect>(out var cactus))
                return cactus.EffectId;
            if (TryGetEffect<AnvilSpecialEffect>(out var anvil))
                return anvil.EffectId;
            if (TryGetEffect<SandSpecialEffect>(out var sand))
                return sand.EffectId;
            if (TryGetEffect<ScaffoldingSpecialEffect>(out var scaffolding))
                return scaffolding.EffectId;
            if (TryGetEffect<BedrockSpecialEffect>(out var bedrock))
                return bedrock.EffectId;
            if (TryGetEffect<CopperSpecialEffect>(out var copper))
                return copper.EffectId;
            if (TryGetEffect<SpongeSpecialEffect>(out var sponge))
                return sponge.EffectId;
            if (TryGetEffect<WaterSpecialEffect>(out _))
                return PieceShape.EffectWater;
            if (TryGetEffect<LavaSpecialEffect>(out _))
                return PieceShape.EffectLava;

            var list = SpecialEffects;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && !string.IsNullOrEmpty(list[i].EffectId))
                    return list[i].EffectId;
            }

            return PieceShape.EffectNone;
        }
    }

    public Sprite TopExposedSprite
    {
        get
        {
            if (TryGetEffect(out DirtSpecialEffect dirt))
                return dirt.ExposedSprite;
            if (TryGetEffect(out ScaffoldingSpecialEffect scaffolding))
                return scaffolding.BracedSprite;
            return null;
        }
    }

    public IReadOnlyList<PieceShape> Shapes
    {
        get
        {
            EnsureLoaded();
            return _shapes;
        }
    }

    public IReadOnlyList<int> Weights
    {
        get
        {
            EnsureLoaded();
            return _weights;
        }
    }

    public int Count
    {
        get
        {
            EnsureLoaded();
            return _shapes.Count;
        }
    }

    private void OnEnable()
    {
        _loaded = false;
        MigrateLegacyEffect();
        MigrateLegacyShapeAssets();
    }

    private void OnValidate()
    {
        MigrateLegacyEffect();
        MigrateLegacyShapeAssets();
        ClampEntryWeights();
        if (libraryWeight < 0f)
            libraryWeight = 0f;
        _loaded = false;
    }

    private void MigrateLegacyEffect()
    {
        if (specialEffect == null)
            return;

        if (specialEffects != null && specialEffects.Length > 0)
        {
            specialEffect = null;
            return;
        }

        specialEffects = new[] { specialEffect };
        specialEffect = null;
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    /// <summary>旧版仅 JSON 列表 → 带权重的条目列表。</summary>
    private void MigrateLegacyShapeAssets()
    {
        if (shapeJsonAssets == null || shapeJsonAssets.Length == 0)
            return;

        if (shapeEntries != null && shapeEntries.Length > 0)
        {
            shapeJsonAssets = null;
            return;
        }

        shapeEntries = new ShapeEntry[shapeJsonAssets.Length];
        for (int i = 0; i < shapeJsonAssets.Length; i++)
        {
            shapeEntries[i] = new ShapeEntry
            {
                jsonAsset = shapeJsonAssets[i],
                weight = 1,
            };
        }

        shapeJsonAssets = null;
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    private void ClampEntryWeights()
    {
        if (shapeEntries == null)
            return;
        for (int i = 0; i < shapeEntries.Length; i++)
        {
            if (shapeEntries[i] == null)
                continue;
            if (shapeEntries[i].weight < 1)
                shapeEntries[i].weight = 1;
        }
    }

    public bool TryGetEffect<T>(out T effect) where T : PieceEffect
    {
        var list = SpecialEffects;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] is T match)
            {
                effect = match;
                return true;
            }
        }

        effect = null;
        return false;
    }

    public void EnsureLoaded()
    {
        if (_loaded)
            return;

        MigrateLegacyEffect();
        MigrateLegacyShapeAssets();
        _shapes.Clear();
        _weights.Clear();

        if (shapeEntries == null)
        {
            _loaded = true;
            return;
        }

        for (int i = 0; i < shapeEntries.Length; i++)
        {
            ShapeEntry entry = shapeEntries[i];
            if (entry == null || entry.jsonAsset == null ||
                string.IsNullOrWhiteSpace(entry.jsonAsset.text))
            {
                Debug.LogWarning($"[PieceShapeLibrary:{LibraryName}] Skip empty JSON at index {i}.", this);
                continue;
            }

            var shape = PieceShape.FromJson(entry.jsonAsset.text);
            if (shape == null)
            {
                Debug.LogWarning(
                    $"[PieceShapeLibrary:{LibraryName}] Failed to parse JSON: {entry.jsonAsset.name}",
                    this);
                continue;
            }

            shape.EnsureCells();
            shape.sourceJsonAssetName = entry.jsonAsset.name;
            _shapes.Add(shape);
            // 权重以 JSON 为准
            _weights.Add(Mathf.Max(1, shape.weight));
        }

        _loaded = true;
    }

    public void Reload()
    {
        _loaded = false;
        EnsureLoaded();
    }

    public int GetWeight(int shapeIndex)
    {
        EnsureLoaded();
        if (shapeIndex < 0 || shapeIndex >= _weights.Count)
            return 1;
        return Mathf.Max(1, _weights[shapeIndex]);
    }

    /// <summary>收集库中每种形状各一份（权重用于随机抽取，不在此复制多份）。</summary>
    public void CollectShapesForBag(List<PieceShape> dst)
    {
        if (dst == null)
            return;

        EnsureLoaded();
        for (int i = 0; i < _shapes.Count; i++)
        {
            if (_shapes[i] == null)
                continue;

            PieceShape clone = _shapes[i].Clone();
            StampRuntimeMeta(clone);
            dst.Add(clone);
        }
    }

    /// <summary>
    /// 方块 ↔ 特殊效果回调入口。关闭「启用方块特殊效果」时在此切断，不调用任何 <see cref="IPieceEffect"/>。
    /// </summary>
    public void NotifyBeforeLock(TetrisBoard board, PieceShape lockingShape, int originX, int originY)
    {
        if (!MoreSettingsStore.PieceSpecialEffects)
            return;

        var list = SpecialEffects;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null)
                list[i].OnBeforeLock(board, lockingShape, originX, originY);
        }
    }

    /// <summary>棋盘变化后效果回调；关闭特殊效果时不派发。</summary>
    public void NotifyAfterBoardChanged(TetrisBoard board)
    {
        if (!MoreSettingsStore.PieceSpecialEffects)
            return;

        var list = SpecialEffects;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null)
                list[i].OnAfterBoardChanged(board);
        }
    }

    /// <summary>抽到形状时效果回调；关闭特殊效果时不派发。</summary>
    public void NotifyShapeDrawn(PieceShape drawn, PieceShapeLibrarySelector selector)
    {
        if (!MoreSettingsStore.PieceSpecialEffects)
            return;

        var list = SpecialEffects;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null)
                list[i].OnShapeDrawn(drawn, this, selector);
        }
    }

    /// <summary>按权重随机取一个与 excludeName 不同的形状副本；没有可选则返回 null。</summary>
    public PieceShape CreateRandomOtherShapeClone(string excludeName)
    {
        EnsureLoaded();
        if (_shapes.Count <= 1)
            return null;

        int totalWeight = 0;
        var indices = new List<int>();
        for (int i = 0; i < _shapes.Count; i++)
        {
            if (_shapes[i] == null)
                continue;
            if (!string.IsNullOrEmpty(excludeName) &&
                string.Equals(_shapes[i].name, excludeName, StringComparison.Ordinal))
                continue;

            indices.Add(i);
            totalWeight += GetWeight(i);
        }

        if (indices.Count == 0 || totalWeight <= 0)
            return null;

        int roll = UnityEngine.Random.Range(0, totalWeight);
        int pickIndex = indices[0];
        for (int n = 0; n < indices.Count; n++)
        {
            int idx = indices[n];
            int w = GetWeight(idx);
            if (roll < w)
            {
                pickIndex = idx;
                break;
            }

            roll -= w;
        }

        PieceShape clone = _shapes[pickIndex].Clone();
        StampRuntimeMeta(clone);
        return clone;
    }

    public void StampRuntimeMeta(PieceShape shape)
    {
        if (shape == null)
            return;

        shape.effectId = EffectId ?? PieceShape.EffectNone;
        shape.isSolidEntity = isSolidEntity;
        shape.isCombustible = isCombustible;
        shape.isObsidian = TryGetEffect<ObsidianSpecialEffect>(out _);
        shape.topExposedSprite = TopExposedSprite;
        shape.sourceLibrary = this;

        bool keepRandomSprite = shape.randomSpriteLocked && shape.stampedSprite != null;
        Sprite lockedRandomSprite = keepRandomSprite ? shape.stampedSprite : null;

        if (pieceSprite != null)
            shape.stampedSprite = pieceSprite;
        else if (shape.stampedSprite == null)
        {
            // 库未挂「方块贴图」时，回退读 JSON 里残留的 spritePath
            Sprite fromPath = SpritePathLoader.Load(shape.spritePath);
            if (fromPath != null)
                shape.stampedSprite = fromPath;
        }

        shape.animatedFrames = null;
        shape.animatedFps = 10f;
        shape.animatedMaskSprite = null;
        shape.useAnimatedGrayscaleTint = false;
        shape.animatedGrayscaleTintColor = GrayscaleTintSprite.DefaultWaterTint;
        shape.animatedGrayscaleTintId = null;
        if (TryGetEffect(out WaterSpecialEffect water))
            water.StampRuntimeMeta(shape);
        if (TryGetEffect(out LavaSpecialEffect lava))
            lava.StampRuntimeMeta(shape);
        if (TryGetEffect(out SeaLanternSpecialEffect seaLantern))
            seaLantern.StampRuntimeMeta(shape);

        if (TryGetEffect(out RandomSpritePieceEffect randomSprite))
        {
            if (keepRandomSprite)
            {
                shape.stampedSprite = lockedRandomSprite;
                shape.animatedMaskSprite = lockedRandomSprite;
            }
            else
            {
                randomSprite.StampRuntimeMeta(shape);
            }
        }

        if (shape.animatedMaskSprite == null)
            shape.animatedMaskSprite = shape.stampedSprite;

        if (lockSfxClips != null && lockSfxClips.Length > 0)
            shape.stampedLockSfx = lockSfxClips;
    }

    /// <summary>开屏预加载：解析形状 JSON、贴图与锁定音效。</summary>
    public void WarmRuntimeAssets()
    {
        EnsureLoaded();
        for (int i = 0; i < _shapes.Count; i++)
        {
            PieceShape shape = _shapes[i];
            if (shape == null)
                continue;

            StampRuntimeMeta(shape);
            if (TryGetEffect(out RandomSpritePieceEffect randomSprite))
            {
                // 预热只加载贴图，不把库内模板锁死成某次随机结果
                shape.randomSpriteLocked = false;
                if (pieceSprite != null)
                    shape.stampedSprite = pieceSprite;
                Sprite[] pool = randomSprite.Sprites;
                if (pool != null)
                {
                    for (int s = 0; s < pool.Length; s++)
                        TouchSprite(pool[s]);
                }
            }

            TouchSprite(shape.stampedSprite);
            TouchSprite(shape.topExposedSprite);
            TouchSprite(shape.animatedMaskSprite);
            if (shape.animatedFrames != null)
            {
                for (int f = 0; f < shape.animatedFrames.Length; f++)
                    TouchSprite(shape.animatedFrames[f]);
            }
        }

        TouchClips(lockSfxClips);
    }

    private static void TouchSprite(Sprite sprite)
    {
        if (sprite != null && sprite.texture != null)
            _ = sprite.texture.width;
    }

    private static void TouchClips(AudioClip[] clips)
    {
        if (clips == null)
            return;
        for (int i = 0; i < clips.Length; i++)
        {
            AudioClip clip = clips[i];
            if (clip == null)
                continue;
            if (clip.loadState != AudioDataLoadState.Loaded)
                clip.LoadAudioData();
        }
    }
}
