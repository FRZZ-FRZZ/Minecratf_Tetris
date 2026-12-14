using UnityEngine;

/// <summary>
/// 随机贴图：从列表中随机选一张写入形状 stampedSprite（抽块/预览时盖章，同实例保持不变）。
/// 抽取规则：指定贴图概率 2/3，其余贴图平分剩下的 1/3。
/// 可与玻璃等其它效果并存；EffectId 为空，不覆盖材质效果标签。
/// 创建：Tools → Tetris → 特殊效果 → 随机贴图
/// </summary>
public class RandomSpritePieceEffect : PieceEffect
{
    [Header("贴图")]
    [ChineseLabel("随机贴图列表")]
    [SerializeField] private Sprite[] sprites;

    [ChineseLabel("高概率贴图（2/3）")]
    [SerializeField] private Sprite favoredSprite;

    public override string EffectId => string.Empty;

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public Sprite[] Sprites => sprites;

    /// <summary>由形状库 StampRuntimeMeta 调用；已锁定贴图的实例不再重抽。</summary>
    public void StampRuntimeMeta(PieceShape shape)
    {
        if (shape == null || shape.randomSpriteLocked)
            return;

        Sprite pick = PickRandomSprite();
        if (pick == null)
        {
            shape.randomSpriteLocked = true;
            return;
        }

        shape.stampedSprite = pick;
        shape.animatedMaskSprite = pick;
        shape.randomSpriteLocked = true;
    }

    private Sprite PickRandomSprite()
    {
        if (sprites == null || sprites.Length == 0)
            return favoredSprite;

        Sprite favored = ResolveFavored();
        int otherCount = 0;
        for (int i = 0; i < sprites.Length; i++)
        {
            Sprite s = sprites[i];
            if (s == null || s == favored)
                continue;
            otherCount++;
        }

        if (favored == null)
        {
            if (otherCount <= 0)
                return null;
            return PickUniformAmongOthers(null, otherCount);
        }

        if (otherCount <= 0)
            return favored;

        // 指定贴图 2/3，其余平分剩下的 1/3
        if (Random.value < (2f / 3f))
            return favored;

        return PickUniformAmongOthers(favored, otherCount);
    }

    private Sprite ResolveFavored()
    {
        if (favoredSprite != null)
            return favoredSprite;

        // 未指定时：列表第一张非空作为高概率贴图
        if (sprites == null)
            return null;
        for (int i = 0; i < sprites.Length; i++)
        {
            if (sprites[i] != null)
                return sprites[i];
        }

        return null;
    }

    private Sprite PickUniformAmongOthers(Sprite excluded, int otherCount)
    {
        int roll = Random.Range(0, otherCount);
        for (int i = 0; i < sprites.Length; i++)
        {
            Sprite s = sprites[i];
            if (s == null || s == excluded)
                continue;
            if (roll == 0)
                return s;
            roll--;
        }

        return excluded;
    }
}
