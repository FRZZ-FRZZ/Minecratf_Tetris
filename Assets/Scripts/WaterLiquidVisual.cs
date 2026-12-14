using UnityEngine;

/// <summary>
/// 泰拉式液体格渲染：蒙版动画 + 按液量(0~1)自底裁剪，可不足整格（如半格）。
/// </summary>
public static class WaterLiquidVisual
{
    public const string LiquidRootPrefix = "LiquidCell";

    public static SpriteRenderer ApplyOrUpdate(
        Transform liquidRoot,
        Vector3 cellLocalPosition,
        int sortingOrder,
        WaterSpecialEffect waterEffect,
        Color tintColor,
        float fill01,
        TetrisBoardBorder border,
        int cellX,
        int cellY,
        float cellSize,
        SpriteRenderer existing = null,
        TetrisBoard board = null)
    {
        if (liquidRoot == null || waterEffect == null || cellSize <= 0.0001f)
            return existing;

        if (!waterEffect.TryGetUnderlayAnimation(
                out Sprite[] frames,
                out float fps,
                out Sprite maskSprite,
                out _))
            return existing;

        if (frames == null || frames.Length == 0)
            return existing;

        fill01 = Mathf.Clamp01(fill01);
        if (fill01 <= 0.0001f)
            return existing;

        SpriteRenderer sr = existing;
        if (sr == null)
        {
            var go = new GameObject($"{LiquidRootPrefix}_{cellX}_{cellY}");
            go.transform.SetParent(liquidRoot, false);
            sr = go.AddComponent<SpriteRenderer>();
        }
        else if (HasLiquidVisual(sr))
        {
            sr.transform.localPosition = cellLocalPosition;
            sr.sortingOrder = sortingOrder;
            MaskedSpriteCellVisual.ReapplyContentTint(
                sr,
                waterEffect.UseGrayscaleTint,
                tintColor);
            EnsureFillDriver(sr, cellSize, fill01, border, board, cellX, cellY);
            ApplyLiquidFillClip(sr, cellSize, fill01, border);
            return sr;
        }
        else
        {
            sr.gameObject.name = $"{LiquidRootPrefix}_{cellX}_{cellY}";
            if (sr.transform.parent != liquidRoot)
                sr.transform.SetParent(liquidRoot, false);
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
            waterEffect.UseGrayscaleTint,
            tintColor);

        sr.sortingOrder = sortingOrder;
        MaskedSpriteCellVisual.RefreshSorting(sr);
        EnsureFillDriver(sr, cellSize, fill01, border, board, cellX, cellY);
        ApplyLiquidFillClip(sr, cellSize, fill01, border);

        return sr;
    }

    public static bool HasLiquidVisual(SpriteRenderer root) =>
        root != null &&
        root.transform.Find(MaskedSpriteCellVisual.ContentChildName) != null;

    public static void EnsureFillDriver(
        SpriteRenderer root,
        float cellSize,
        float fill01,
        TetrisBoardBorder border,
        TetrisBoard board = null,
        int cellX = -1,
        int cellY = -1,
        FluidKind fluidKind = FluidKind.Water)
    {
        if (root == null)
            return;

        var playfieldClip = root.GetComponent<MaskedCellPlayfieldClip>();
        if (playfieldClip != null)
            Object.Destroy(playfieldClip);

        var driver = root.GetComponent<LiquidCellVisualDriver>();
        if (driver == null)
            driver = root.gameObject.AddComponent<LiquidCellVisualDriver>();
        driver.Configure(root, cellSize, fill01, border, board, cellX, cellY, fluidKind);
    }

    public static void ApplyLiquidFillClip(
        SpriteRenderer root,
        float cellSize,
        float fill01,
        TetrisBoardBorder border)
    {
        if (root == null || cellSize <= 0.0001f)
            return;

        fill01 = Mathf.Clamp01(fill01);
        if (fill01 <= 0.0001f)
            return;

        if (fill01 >= 0.999f && border == null)
        {
            MaskedSpriteCellVisual.RestoreCellFit(root.transform, cellSize);
            return;
        }

        float cellBottom = -cellSize * 0.5f;
        if (border == null)
        {
            MaskedSpriteCellVisual.ClipCellFromBottom(root.transform, cellSize, fill01, cellBottom);
            return;
        }

        MaskedSpriteCellVisual.ApplyPlayfieldTopClipWithFill(root, border, cellSize, fill01);
    }

    public static void ApplyFillFromBottom(SpriteRenderer root, float cellSize, float fill01) =>
        ApplyLiquidFillClip(root, cellSize, fill01, null);

    public static void DestroyRenderer(ref SpriteRenderer sr)
    {
        if (sr == null)
            return;

        Object.Destroy(sr.gameObject);
        sr = null;
    }
}
