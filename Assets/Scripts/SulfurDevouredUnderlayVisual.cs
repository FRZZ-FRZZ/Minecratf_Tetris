using UnityEngine;

/// <summary>
/// 硫方怪吞噬：在硫格下方绘制被吞原方块贴图（14/16 居中）。
/// </summary>
public static class SulfurDevouredUnderlayVisual
{
    public const string UnderlayRootName = "SulfurDevouredUnderlay";

    public const float DisplaySizeRatio = 14f / 16f;

    private const int UnderlaySortingOffset = -5;

    public static SpriteRenderer ApplyUnderlay(
        Transform lockedRoot,
        Vector3 cellLocalPosition,
        SpriteRenderer hostBlockRenderer,
        int fallbackBlockSortingOrder,
        Sprite devouredSprite,
        TetrisBoardBorder border,
        int cellX,
        int cellY,
        float cellSize,
        SpriteRenderer existing = null)
    {
        if (lockedRoot == null || devouredSprite == null || cellSize <= 0.0001f)
        {
            DestroyUnderlay(ref existing);
            return null;
        }

        int hostOrder = hostBlockRenderer != null
            ? hostBlockRenderer.sortingOrder
            : fallbackBlockSortingOrder;
        int underlayOrder = hostOrder + UnderlaySortingOffset;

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

        underlaySr.sprite = devouredSprite;
        underlaySr.color = Color.white;
        underlaySr.enabled = true;
        underlaySr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        underlaySr.sortingOrder = underlayOrder;
        ApplyScaledCentered(underlaySr, devouredSprite, cellSize, cellLocalPosition);

        return underlaySr;
    }

    public static void SyncUnderlayTransform(
        SpriteRenderer underlaySr,
        Vector3 cellLocalPosition,
        SpriteRenderer hostBlockRenderer,
        int fallbackBlockSortingOrder,
        float cellSize)
    {
        if (underlaySr == null || underlaySr.sprite == null || cellSize <= 0.0001f)
            return;

        int hostOrder = hostBlockRenderer != null
            ? hostBlockRenderer.sortingOrder
            : fallbackBlockSortingOrder;
        underlaySr.sortingOrder = hostOrder + UnderlaySortingOffset;
        ApplyScaledCentered(underlaySr, underlaySr.sprite, cellSize, cellLocalPosition);
    }

    private static void ApplyScaledCentered(
        SpriteRenderer underlaySr,
        Sprite sprite,
        float cellSize,
        Vector3 cellLocalPosition)
    {
        if (underlaySr == null || sprite == null || cellSize <= 0.0001f)
            return;

        underlaySr.sprite = sprite;
        SpritePointFilter.FitToCellCenteredPixelPerfect(
            underlaySr,
            cellSize,
            cellLocalPosition,
            DisplaySizeRatio);
    }

    public static void DestroyUnderlay(ref SpriteRenderer underlaySr)
    {
        if (underlaySr == null)
            return;

        Object.Destroy(underlaySr.gameObject);
        underlaySr = null;
    }
}
