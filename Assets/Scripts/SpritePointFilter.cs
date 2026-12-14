using UnityEngine;

/// <summary>
/// SpriteRenderer 点采样与像素网格对齐，避免缩放后像素发糊。
/// </summary>
public static class SpritePointFilter
{
    public static void Apply(SpriteRenderer renderer)
    {
        if (renderer == null)
            return;

        if (Application.isPlaying)
            ForcePoint(renderer.material);
        else
            ForcePoint(renderer.sharedMaterial);

        if (renderer.sprite != null)
            ForcePoint(renderer.sprite.texture);
    }

    public static void Apply(Sprite sprite)
    {
        if (sprite != null)
            ForcePoint(sprite.texture);
    }

    /// <summary>缩放并对齐到格子中心，尺寸按像素取整（sizeRatio 如 14/16）。</summary>
    public static void FitToCellCenteredPixelPerfect(
        SpriteRenderer sr,
        float cellSize,
        Vector3 anchorLocal,
        float sizeRatio = 1f)
    {
        if (sr == null || sr.sprite == null || cellSize <= 0.0001f)
            return;

        Apply(sr);

        Sprite sprite = sr.sprite;
        float displaySize = SnapWorldSizeToPixelGrid(sprite, cellSize * sizeRatio);
        Vector3 boundsSize = sprite.bounds.size;
        if (boundsSize.x <= 0.0001f || boundsSize.y <= 0.0001f)
            return;

        float sx = displaySize / boundsSize.x;
        float sy = displaySize / boundsSize.y;
        sr.transform.localScale = new Vector3(sx, sy, 1f);
        Vector3 center = sprite.bounds.center;
        sr.transform.localPosition = anchorLocal + new Vector3(-center.x * sx, -center.y * sy, 0f);
        SnapLocalPositionToPixelGrid(sr, sprite, displaySize);
    }

    /// <summary>将目标世界尺寸对齐到精灵纹理的整像素数。</summary>
    public static float SnapWorldSizeToPixelGrid(Sprite sprite, float targetWorldSize)
    {
        if (sprite == null || targetWorldSize <= 0.0001f)
            return targetWorldSize;

        float ppu = Mathf.Max(1e-6f, sprite.pixelsPerUnit);
        int pixelCount = Mathf.Max(1, Mathf.RoundToInt(targetWorldSize * ppu));
        return pixelCount / ppu;
    }

    /// <summary>对齐本地坐标到像素网格，避免半像素糊边。</summary>
    public static void SnapLocalPositionToPixelGrid(SpriteRenderer sr, Sprite sprite, float displayWorldSize)
    {
        if (sr == null || sprite == null || displayWorldSize <= 0.0001f)
            return;

        float ppu = Mathf.Max(1e-6f, sprite.pixelsPerUnit);
        int pixelCount = Mathf.Max(1, Mathf.RoundToInt(displayWorldSize * ppu));
        float pixelUnit = displayWorldSize / pixelCount;
        if (pixelUnit <= 0.000001f)
            return;

        Vector3 p = sr.transform.localPosition;
        p.x = Mathf.Round(p.x / pixelUnit) * pixelUnit;
        p.y = Mathf.Round(p.y / pixelUnit) * pixelUnit;
        sr.transform.localPosition = p;
    }

    private static void ForcePoint(Material mat)
    {
        if (mat == null)
            return;

        if (mat.mainTexture != null)
            ForcePoint(mat.mainTexture);
    }

    private static void ForcePoint(Texture tex)
    {
        if (tex == null)
            return;

        if (tex.filterMode != FilterMode.Point)
            tex.filterMode = FilterMode.Point;
        if (tex.anisoLevel != 0)
            tex.anisoLevel = 0;
    }
}
