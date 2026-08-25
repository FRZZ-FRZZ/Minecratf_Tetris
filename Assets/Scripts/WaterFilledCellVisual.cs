using UnityEngine;

/// <summary>
/// 含水方块视觉：水动画层与方块同级挂在 LockedCells 下，位于方块图层下方。
/// </summary>
public static class WaterFilledCellVisual
{
    public const string UnderlayRootName = "WaterUnderlay";

    private const int UnderlaySortingOffset = -5;

    public static SpriteRenderer ApplyUnderlay(
        Transform lockedRoot,
        Vector3 cellLocalPosition,
        int blockSortingOrder,
        WaterSpecialEffect waterEffect,
        Color tintColor,
        TetrisBoardBorder border,
        int cellX,
        int cellY,
        float cellSize,
        SpriteRenderer existing = null)
    {
        if (lockedRoot == null || waterEffect == null || cellSize <= 0.0001f)
            return existing;

        if (!waterEffect.TryGetUnderlayAnimation(
                out Sprite[] frames,
                out float fps,
                out Sprite maskSprite,
                out _))
            return existing;

        int underlayOrder = blockSortingOrder + UnderlaySortingOffset;
        SpriteRenderer underlaySr = existing;
        if (underlaySr == null)
        {
            var underlayGo = new GameObject($"{UnderlayRootName}_{cellX}_{cellY}");
            underlayGo.transform.SetParent(lockedRoot, false);
            underlaySr = underlayGo.AddComponent<SpriteRenderer>();
        }
        else
        {
            underlaySr.gameObject.name = $"{UnderlayRootName}_{cellX}_{cellY}";
            if (underlaySr.transform.parent != lockedRoot)
                underlaySr.transform.SetParent(lockedRoot, false);
        }

        underlaySr.transform.localPosition = cellLocalPosition;
        underlaySr.transform.localRotation = Quaternion.identity;
        underlaySr.transform.localScale = Vector3.one;
        underlaySr.sortingOrder = underlayOrder;
        underlaySr.enabled = true;

        MaskedSpriteCellVisual.Apply(
            underlaySr,
            null,
            maskSprite,
            frames,
            fps,
            cellSize,
            cellX,
            cellY,
            border,
            waterEffect.UseGrayscaleTint,
            tintColor);

        MaskedSpriteCellVisual.ReapplyContentTint(
            underlaySr,
            waterEffect.UseGrayscaleTint,
            tintColor);

        underlaySr.sortingOrder = underlayOrder;
        MaskedSpriteCellVisual.RefreshSorting(underlaySr);
        return underlaySr;
    }

    public static void DestroyUnderlay(ref SpriteRenderer underlaySr)
    {
        if (underlaySr == null)
            return;

        Object.Destroy(underlaySr.gameObject);
        underlaySr = null;
    }

    /// <summary>清理旧版挂在方块子节点下的水层（兼容迁移）。</summary>
    public static void RemoveLegacyChildUnderlay(Transform cellRoot)
    {
        if (cellRoot == null)
            return;

        Transform legacy = cellRoot.Find(UnderlayRootName);
        if (legacy != null)
            Object.Destroy(legacy.gameObject);
    }

    public static void SyncUnderlayTransform(
        SpriteRenderer underlaySr,
        Vector3 cellLocalPosition,
        int blockSortingOrder,
        TetrisBoardBorder border,
        float cellSize)
    {
        if (underlaySr == null)
            return;

        underlaySr.transform.localPosition = cellLocalPosition;
        int underlayOrder = blockSortingOrder + UnderlaySortingOffset;
        underlaySr.sortingOrder = underlayOrder;
        MaskedSpriteCellVisual.RefreshSorting(underlaySr);
        if (border != null && cellSize > 0.0001f)
            MaskedSpriteCellVisual.EnsurePlayfieldTopClip(underlaySr, border, cellSize);
    }
}
