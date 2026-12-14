using System;
using UnityEngine;

/// <summary>
/// 方块形状：在固定 4×4 格子中标记占用格，可序列化为 JSON。
/// </summary>
[Serializable]
public class PieceShape
{
    public const int Size = 4;
    public const int CellCount = Size * Size;

    public const string EffectNone = "";
    public const string EffectGlass = "glass";
    public const string EffectDirt = "dirt";
    public const string EffectFollowUp = "follow_up";
    public const string EffectObsidian = "obsidian";
    public const string EffectTnt = "tnt";
    public const string EffectNetherrack = "netherrack";
    public const string EffectFire = "火";
    public const string EffectRedstone = "红石充能";
    public const string EffectRedstoneLamp = "红石灯";
    public const string EffectSlime = "粘液块";
    public const string EffectTree = "tree";
    public const string EffectLeaf = "树叶";
    public const string EffectCherryLeaf = "樱花树叶";
    public const string EffectCombustible = "可燃";
    public const string EffectSand = "沙子";
    public const string EffectScaffolding = "脚手架";
    public const string EffectCactus = "仙人掌";
    public const string EffectAnvil = "铁砧";
    public const string EffectNetherite = "下界合金";
    public const string EffectCommandBlock = "命令方块";
    public const string EffectSponge = "海绵";
    public const string EffectSeaLantern = "海晶灯";

    public static bool TryGetFluidPieceKind(PieceShape shape, out FluidKind kind)
    {
        kind = default;
        if (shape == null || string.IsNullOrEmpty(shape.effectId))
            return false;

        if (string.Equals(shape.effectId, EffectWater, System.StringComparison.Ordinal))
        {
            kind = FluidKind.Water;
            return true;
        }

        if (string.Equals(shape.effectId, EffectLava, System.StringComparison.Ordinal))
        {
            kind = FluidKind.Lava;
            return true;
        }

        return false;
    }

    /// <summary>可存水的固体效果标签（锁定格 effectId 匹配）。</summary>
    public static bool IsWaterCapableEffectTag(string tag)
    {
        if (string.IsNullOrEmpty(tag))
            return false;

        return IsLeafEffectTag(tag) ||
               string.Equals(tag, EffectScaffolding, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(tag, EffectAnvil, StringComparison.OrdinalIgnoreCase);
    }
    public const string EffectBedrock = "基岩";
    public const string EffectCopper = "铜块";
    public const string EffectSulfurMonster = "硫方怪";
    public const string EffectWater = "水";
    public const string EffectLava = "熔岩";
    public const string EffectLavaWaterStone = "熔岩遇水石头";
    public const string EffectLavaWaterCobble = "熔岩遇水圆石";
    public const string EffectWaterFilled = "含水";
    public const string EffectIce = "冰块";

    /// <summary>熔岩-水反应生成的实体固体（圆石/石头/黑曜石）。</summary>
    public static bool IsLavaWaterReactionSolidEffect(string effectId)
    {
        if (string.IsNullOrEmpty(effectId))
            return false;

        return string.Equals(effectId, EffectLavaWaterStone, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(effectId, EffectLavaWaterCobble, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(effectId, EffectObsidian, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsSulfurMonsterEffect(string effectId) =>
        !string.IsNullOrEmpty(effectId) &&
        string.Equals(effectId, EffectSulfurMonster, StringComparison.OrdinalIgnoreCase);

    public static bool IsGlassEffect(string effectId) =>
        !string.IsNullOrEmpty(effectId) &&
        string.Equals(effectId, EffectGlass, StringComparison.OrdinalIgnoreCase);

    public string name = "NewPiece";

    /// <summary>运行时由材质形状库的特殊效果写入；不进 JSON。</summary>
    [System.NonSerialized]
    public string effectId = "";

    /// <summary>运行时由形状库「实体方块」标签写入；不进 JSON。</summary>
    [System.NonSerialized]
    public bool isSolidEntity = true;

    /// <summary>运行时由形状库「可燃」标签写入；默认不可燃；不进 JSON。</summary>
    [System.NonSerialized]
    public bool isCombustible;

    /// <summary>运行时：本形状是 Follow-Up 插入件，不应再触发 Follow-Up 预约。</summary>
    [System.NonSerialized]
    public bool isFollowUpInsert;

    /// <summary>运行时：是否为黑曜石格（用于围成判定）；不进 JSON。</summary>
    [System.NonSerialized]
    public bool isObsidian;

    /// <summary>运行时由 Dirt Special Effect 写入；不进 JSON。空表示无此效果。</summary>
    [System.NonSerialized]
    public Sprite topExposedSprite;

    /// <summary>运行时由形状库贴图写入；优先于 spritePath。</summary>
    [System.NonSerialized]
    public Sprite stampedSprite;

    /// <summary>运行时：随机贴图已抽定，再盖章不再重抽；不进 JSON。</summary>
    [System.NonSerialized]
    public bool randomSpriteLocked;

    /// <summary>运行时由形状库序列帧动画写入；不进 JSON。</summary>
    [System.NonSerialized]
    public Sprite[] animatedFrames;

    /// <summary>运行时序列帧动画帧率；不进 JSON。</summary>
    [System.NonSerialized]
    public float animatedFps = 10f;

    /// <summary>运行时蒙版剪贴贴图；不进 JSON。</summary>
    [System.NonSerialized]
    public Sprite animatedMaskSprite;

    /// <summary>运行时：动画内容是否按灰度映射着色；不进 JSON。</summary>
    [System.NonSerialized]
    public bool useAnimatedGrayscaleTint;

    /// <summary>运行时：灰度映射颜色；不进 JSON。</summary>
    [System.NonSerialized]
    public Color animatedGrayscaleTintColor = GrayscaleTintSprite.DefaultWaterTint;

    /// <summary>运行时：灰度映射颜色 ID（由水特殊效果写入）；不进 JSON。</summary>
    [System.NonSerialized]
    public string animatedGrayscaleTintId;

    /// <summary>运行时由形状库锁定音效写入；优先于 lockSfxPaths。</summary>
    [System.NonSerialized]
    public AudioClip[] stampedLockSfx;

    /// <summary>来源形状库（运行时）；不进 JSON。</summary>
    [System.NonSerialized]
    public PieceShapeLibrary sourceLibrary;

    /// <summary>来源形状 JSON 资源名（运行时，供粘液免疫列表等匹配）；不进 JSON。</summary>
    [System.NonSerialized]
    public string sourceJsonAssetName;

    /// <summary>随机抽取权重（进 JSON；由 Piece Shape Editor 编辑）。</summary>
    public int weight = 1;

    /// <summary>贴图精灵的 Assets 相对路径，例如 Assets/Sprites/Block.png</summary>
    public string spritePath = "";

    /// <summary>锁定音效路径列表（Assets 相对路径），由 SfxController 随机抽取。</summary>
    public string[] lockSfxPaths = Array.Empty<string>();

    /// <summary>旧版单音效字段，仅用于兼容读取旧 JSON。</summary>
    public string lockSfxPath = "";

    /// <summary>旋转中心格子 X（0~3，与 cells 同一坐标系，左下为原点）。</summary>
    public int pivotX = 1;

    /// <summary>旋转中心格子 Y（0~3，与 cells 同一坐标系，左下为原点）。</summary>
    public int pivotY = 1;

    /// <summary>行优先：index = y * Size + x，左下为 (0,0)。</summary>
    public bool[] cells = new bool[CellCount];

    public bool IsGlass =>
        (!string.IsNullOrEmpty(effectId) &&
         string.Equals(effectId, EffectGlass, StringComparison.OrdinalIgnoreCase)) ||
        (sourceLibrary != null && sourceLibrary.TryGetEffect<GlassPieceEffect>(out _));

    public bool IsObsidianCell =>
        isObsidian ||
        (!string.IsNullOrEmpty(effectId) &&
         string.Equals(effectId, EffectObsidian, StringComparison.OrdinalIgnoreCase));

    /// <summary>运行时：仙人掌在每列最下方再附一格沙子（本地 Y 可小于 0）。已盖章后不再按剩余格重算。</summary>
    [System.NonSerialized] public bool sandFootStamped;

    [System.NonSerialized] public int[] sandFootLocalY;

    public bool GetCell(int x, int y)
    {
        if (!IsValid(x, y))
            return false;
        EnsureCells();
        return cells[ToIndex(x, y)];
    }

    public void SetCell(int x, int y, bool occupied)
    {
        if (!IsValid(x, y))
            return;
        EnsureCells();
        cells[ToIndex(x, y)] = occupied;
    }

    public void Clear()
    {
        EnsureCells();
        for (int i = 0; i < cells.Length; i++)
            cells[i] = false;
    }

    public PieceShape Clone()
    {
        EnsureCells();
        var clone = new PieceShape
        {
            name = name,
            effectId = effectId ?? "",
            isSolidEntity = isSolidEntity,
            isCombustible = isCombustible,
            isFollowUpInsert = isFollowUpInsert,
            isObsidian = isObsidian,
            topExposedSprite = topExposedSprite,
            stampedSprite = stampedSprite,
            randomSpriteLocked = randomSpriteLocked,
            animatedFrames = animatedFrames,
            animatedFps = animatedFps,
            animatedMaskSprite = animatedMaskSprite,
            useAnimatedGrayscaleTint = useAnimatedGrayscaleTint,
            animatedGrayscaleTintColor = animatedGrayscaleTintColor,
            animatedGrayscaleTintId = animatedGrayscaleTintId,
            stampedLockSfx = stampedLockSfx,
            sourceLibrary = sourceLibrary,
            sourceJsonAssetName = sourceJsonAssetName,
            spritePath = spritePath ?? "",
            lockSfxPath = "",
            weight = weight < 1 ? 1 : weight,
            pivotX = pivotX,
            pivotY = pivotY,
            sandFootStamped = sandFootStamped,
            sandFootLocalY = sandFootLocalY == null ? null : (int[])sandFootLocalY.Clone(),
            cells = new bool[CellCount]
        };
        Array.Copy(cells, clone.cells, CellCount);
        clone.EnsureLockSfxPaths();
        if (lockSfxPaths != null && lockSfxPaths.Length > 0)
        {
            clone.lockSfxPaths = new string[lockSfxPaths.Length];
            Array.Copy(lockSfxPaths, clone.lockSfxPaths, lockSfxPaths.Length);
        }

        clone.ClampPivot();
        return clone;
    }

    /// <summary>顺时针旋转 90°（原地修改，旋转中心一并变换）。</summary>
    public void RotateClockwise()
    {
        EnsureCells();
        var next = new bool[CellCount];
        for (int x = 0; x < Size; x++)
        {
            for (int y = 0; y < Size; y++)
            {
                // (x,y) -> (y, Size-1-x)
                next[ToIndex(y, Size - 1 - x)] = cells[ToIndex(x, y)];
            }
        }

        cells = next;
        int nx = pivotY;
        int ny = Size - 1 - pivotX;
        pivotX = nx;
        pivotY = ny;
        ClampPivot();
    }

    /// <summary>逆时针旋转 90°（原地修改，旋转中心一并变换）。</summary>
    public void RotateCounterClockwise()
    {
        EnsureCells();
        var next = new bool[CellCount];
        for (int x = 0; x < Size; x++)
        {
            for (int y = 0; y < Size; y++)
            {
                // (x,y) -> (Size-1-y, x)
                next[ToIndex(Size - 1 - y, x)] = cells[ToIndex(x, y)];
            }
        }

        cells = next;
        int nx = Size - 1 - pivotY;
        int ny = pivotX;
        pivotX = nx;
        pivotY = ny;
        ClampPivot();
    }

    public string ToJson(bool prettyPrint = true)
    {
        EnsureCells();
        if (spritePath == null)
            spritePath = "";
        EnsureLockSfxPaths();
        lockSfxPath = "";
        ClampPivot();
        return JsonUtility.ToJson(this, prettyPrint);
    }

    public static PieceShape FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new PieceShape();

        var shape = JsonUtility.FromJson<PieceShape>(json);
        if (shape == null)
            return new PieceShape();

        shape.EnsureCells();
        if (shape.spritePath == null)
            shape.spritePath = "";
        if (shape.effectId == null)
            shape.effectId = "";
        if (shape.weight < 1)
            shape.weight = 1;
        shape.EnsureLockSfxPaths();
        shape.ClampPivot();
        return shape;
    }

    public void EnsureCells()
    {
        if (cells == null || cells.Length != CellCount)
        {
            var resized = new bool[CellCount];
            if (cells != null)
            {
                int copy = Mathf.Min(cells.Length, CellCount);
                Array.Copy(cells, resized, copy);
            }
            cells = resized;
        }

        if (string.IsNullOrEmpty(name))
            name = "NewPiece";

        if (effectId == null)
            effectId = "";

        if (spritePath == null)
            spritePath = "";

        EnsureLockSfxPaths();
        ClampPivot();
    }

    /// <summary>规范化锁定音效列表，并把旧版单路径迁移进来。</summary>
    public void EnsureLockSfxPaths()
    {
        if (lockSfxPaths == null)
            lockSfxPaths = Array.Empty<string>();

        if (lockSfxPaths.Length == 0 && !string.IsNullOrWhiteSpace(lockSfxPath))
            lockSfxPaths = new[] { lockSfxPath };

        int valid = 0;
        for (int i = 0; i < lockSfxPaths.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(lockSfxPaths[i]))
                valid++;
        }

        if (valid == lockSfxPaths.Length)
            return;

        var cleaned = new string[valid];
        int w = 0;
        for (int i = 0; i < lockSfxPaths.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lockSfxPaths[i]))
                continue;
            cleaned[w++] = lockSfxPaths[i];
        }

        lockSfxPaths = cleaned;
    }

    public void ClampPivot()
    {
        pivotX = Mathf.Clamp(pivotX, 0, Size - 1);
        pivotY = Mathf.Clamp(pivotY, 0, Size - 1);
    }

    /// <summary>树叶类效果标签（含水方块）。</summary>
    public static bool IsLeafEffectTag(string tag)
    {
        if (string.IsNullOrEmpty(tag))
            return false;

        return string.Equals(tag, EffectLeaf, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(tag, EffectCherryLeaf, StringComparison.OrdinalIgnoreCase);
    }

    public static int ToIndex(int x, int y) => y * Size + x;

    public static bool IsValid(int x, int y) =>
        x >= 0 && x < Size && y >= 0 && y < Size;
}
