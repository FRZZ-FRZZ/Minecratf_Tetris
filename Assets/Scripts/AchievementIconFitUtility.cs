using UnityEngine;

/// <summary>
/// 成就图标自适应：以预制体 Icon 在 Transform 缩放后的视觉边长为标准，等比 fit 到正方形。
/// </summary>
public static class AchievementIconFitUtility
{
    public static Vector2 GetSpriteUnitSize(Sprite sprite)
    {
        if (sprite == null)
            return Vector2.zero;

        float ppu = Mathf.Max(1e-6f, sprite.pixelsPerUnit);
        return new Vector2(sprite.rect.width / ppu, sprite.rect.height / ppu);
    }

    /// <summary>测量 Sprite 在指定 localScale 下的正方形边长。</summary>
    public static float MeasureSquareSize(Sprite sprite, Vector3 localScale)
    {
        Vector2 spriteSize = GetSpriteUnitSize(sprite);
        if (spriteSize.x <= 0f || spriteSize.y <= 0f)
            return 0f;

        float width = Mathf.Abs(spriteSize.x * localScale.x);
        float height = Mathf.Abs(spriteSize.y * localScale.y);
        return Mathf.Max(width, height);
    }

    /// <summary>测量 SpriteRenderer 在本地空间中的正方形边长（sprite.rect × localScale）。</summary>
    public static float MeasureSquareSize(SpriteRenderer renderer)
    {
        if (renderer == null)
            return 0f;

        return MeasureSquareSize(renderer.sprite, renderer.transform.localScale);
    }

    /// <summary>将图标缩放为指定正方形边长（仅改 localScale，保持居中）。</summary>
    public static void FitSquare(SpriteRenderer renderer, float targetSquareSize)
    {
        if (renderer == null || renderer.sprite == null || targetSquareSize <= 0f)
            return;

        Vector2 spriteSize = GetSpriteUnitSize(renderer.sprite);
        if (spriteSize.x <= 0f || spriteSize.y <= 0f)
            return;

        float scale = targetSquareSize / Mathf.Max(spriteSize.x, spriteSize.y);
        Vector3 localScale = renderer.transform.localScale;
        renderer.transform.localScale = new Vector3(scale, scale, localScale.z);
    }
}
