using UnityEngine;

/// <summary>
/// 熔岩格渲染：蒙版动画 + 按液量自底裁剪。
/// </summary>
public static class LavaLiquidVisual
{
    public const string LiquidRootPrefix = "LavaCell";

    public static SpriteRenderer ApplyOrUpdate(
        Transform lavaRoot,
        Vector3 cellLocalPosition,
        int sortingOrder,
        LavaSpecialEffect lavaEffect,
        Color tintColor,
        float fill01,
        TetrisBoardBorder border,
        int cellX,
        int cellY,
        float cellSize,
        SpriteRenderer existing = null,
        TetrisBoard board = null)
    {
        if (lavaRoot == null || lavaEffect == null || cellSize <= 0.0001f)
            return existing;

        if (!lavaEffect.TryGetFluidAnimation(
                out Sprite[] frames,
                out float fps,
                out Sprite maskSprite,
                out _))
            return existing;

        fill01 = Mathf.Clamp01(fill01);
        if (fill01 <= 0.0001f)
            return existing;

        SpriteRenderer sr = existing;
        if (sr == null)
        {
            var go = new GameObject($"{LiquidRootPrefix}_{cellX}_{cellY}");
            go.transform.SetParent(lavaRoot, false);
            sr = go.AddComponent<SpriteRenderer>();
        }
        else if (WaterLiquidVisual.HasLiquidVisual(sr))
        {
            sr.transform.localPosition = cellLocalPosition;
            sr.sortingOrder = sortingOrder;
            EnsureFillDriver(sr, cellSize, fill01, border, board, cellX, cellY);
            WaterLiquidVisual.ApplyLiquidFillClip(sr, cellSize, fill01, border);
            return sr;
        }
        else
        {
            sr.gameObject.name = $"{LiquidRootPrefix}_{cellX}_{cellY}";
            if (sr.transform.parent != lavaRoot)
                sr.transform.SetParent(lavaRoot, false);
        }

        sr.transform.localPosition = cellLocalPosition;
        sr.transform.localRotation = Quaternion.identity;
        sr.transform.localScale = Vector3.one;
        sr.sortingOrder = sortingOrder;
        sr.enabled = true;

        MaskedSpriteCellVisual.Apply(
            sr,
            null,
            maskSprite,
            frames,
            fps,
            cellSize,
            cellX,
            cellY,
            border,
            lavaEffect.UseGrayscaleTint,
            tintColor);

        sr.sortingOrder = sortingOrder;
        MaskedSpriteCellVisual.RefreshSorting(sr);
        EnsureFillDriver(sr, cellSize, fill01, border, board, cellX, cellY);
        WaterLiquidVisual.ApplyLiquidFillClip(sr, cellSize, fill01, border);

        return sr;
    }

    private static void EnsureFillDriver(
        SpriteRenderer root,
        float cellSize,
        float fill01,
        TetrisBoardBorder border,
        TetrisBoard board,
        int cellX,
        int cellY)
    {
        WaterLiquidVisual.EnsureFillDriver(
            root,
            cellSize,
            fill01,
            border,
            board,
            cellX,
            cellY,
            FluidKind.Lava);
    }
}
