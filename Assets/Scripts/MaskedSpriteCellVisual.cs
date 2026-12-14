using UnityEngine;

/// <summary>
/// 格子蒙版动画：独立蒙版子物体裁剪，动画内容子级播放序列帧（每格可带相位偏移）。
/// </summary>
public static class MaskedSpriteCellVisual
{
    public const string ContentChildName = "MaskedAnimContent";
    public const string MaskChildName = "MaskShape";
    public const string BorderFrameChildName = "CellBorderFrame";

    private static Sprite _defaultSquareMask;

    public static void Apply(
        SpriteRenderer root,
        Sprite borderSprite,
        Sprite maskSprite,
        Sprite[] animFrames,
        float fps,
        float cellSize,
        int cellX,
        int cellY,
        TetrisBoardBorder border = null,
        bool useGrayscaleTint = false,
        Color grayscaleTintColor = default)
    {
        if (root == null || animFrames == null || animFrames.Length == 0 || cellSize <= 0.0001f)
            return;

        GifSpriteAnimator rootAnimator = root.GetComponent<GifSpriteAnimator>();
        if (rootAnimator != null)
            Object.Destroy(rootAnimator);

        Sprite mask = maskSprite != null ? maskSprite : GetDefaultSquareMaskSprite();

        root.sprite = null;
        root.maskInteraction = SpriteMaskInteraction.None;
        root.enabled = true;
        root.transform.localScale = Vector3.one;
        root.transform.localRotation = Quaternion.identity;

        ConfigureBorderChild(root.transform, borderSprite, mask, root.sortingOrder, cellSize);
        ConfigureMaskChild(root.transform, mask, root.sortingOrder, cellSize);

        SpriteRenderer content = EnsureContentRenderer(root.transform);
        content.sortingOrder = root.sortingOrder + 1;

        GifSpriteAnimator animator = content.GetComponent<GifSpriteAnimator>();
        if (animator == null)
            animator = content.gameObject.AddComponent<GifSpriteAnimator>();

        int phase = ComputePhase(cellX, cellY, animFrames.Length);
        float animFps = fps > 0.01f ? fps : 10f;
        animator.Play(animFrames, animFps, cellSize, phase, centerInCell: true);
        TetrisBoard.FitToCellCentered(content, cellSize);
        ApplyContentTint(content, useGrayscaleTint, grayscaleTintColor);
        RefreshSorting(root);
        ApplyPlayfieldClip(root);
        if (border != null)
            EnsurePlayfieldTopClip(root, border, cellSize);
    }

    public static void EnsurePlayfieldTopClip(SpriteRenderer root, TetrisBoardBorder border, float cellSize)
    {
        if (root == null || border == null || cellSize <= 0.0001f)
            return;

        if (root.transform.Find(ContentChildName) == null)
            return;

        MaskedCellPlayfieldClip clip = root.GetComponent<MaskedCellPlayfieldClip>();
        if (clip == null)
            clip = root.gameObject.AddComponent<MaskedCellPlayfieldClip>();

        clip.Configure(border, cellSize);
        ApplyPlayfieldTopClip(root, border, cellSize);
    }

    /// <summary>
    /// 按格子 transform 实际本地 Y 裁切顶边（兼容下落/移动插值，不能只用整数 gridY）。
    /// </summary>
    public static void ApplyPlayfieldTopClip(SpriteRenderer root, TetrisBoardBorder border, float cellSize)
    {
        if (root == null || border == null || cellSize <= 0.0001f)
            return;

        Transform content = root.transform.Find(ContentChildName);
        if (content == null)
            return;

        float playfieldTop = border.Height * border.CellSize * 0.5f;
        float centerY = GetBorderLocalCenterY(root, border);
        float cellHalf = cellSize * 0.5f;
        float playfieldTopLocal = playfieldTop - centerY;
        float cellBottom = -cellHalf;

        if (playfieldTopLocal <= cellBottom + 1e-4f)
        {
            SetMaskedCellVisible(root, false);
            return;
        }

        SetMaskedCellVisible(root, true);

        if (playfieldTopLocal >= cellHalf - 1e-4f)
        {
            RestoreChildFit(root.transform, BorderFrameChildName, cellSize);
            RestoreChildFit(root.transform, ContentChildName, cellSize);
            RestoreMaskFit(root.transform, cellSize);
            return;
        }

        float visibleHeight = playfieldTopLocal - cellBottom;
        float scaleY = visibleHeight / cellSize;
        ClipChildFromBottom(root.transform, BorderFrameChildName, cellSize, scaleY, cellBottom);
        ClipChildFromBottom(root.transform, ContentChildName, cellSize, scaleY, cellBottom);
        ClipMaskFromBottom(root.transform, cellSize, scaleY, cellBottom);
    }

    private static float GetBorderLocalCenterY(SpriteRenderer root, TetrisBoardBorder border)
    {
        if (root == null || border == null)
            return 0f;

        return border.transform.InverseTransformPoint(root.transform.position).y;
    }

    private static void RestoreChildFit(Transform root, string childName, float cellSize)
    {
        Transform child = root.Find(childName);
        if (child == null)
            return;

        SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null)
            return;

        TetrisBoard.FitToCellCentered(sr, cellSize);
    }

    private static void RestoreMaskFit(Transform root, float cellSize)
    {
        Transform mask = root.Find(MaskChildName);
        if (mask == null)
            return;

        SpriteMask spriteMask = mask.GetComponent<SpriteMask>();
        if (spriteMask == null || spriteMask.sprite == null)
            return;

        TetrisBoard.FitTransformToCellCentered(mask, spriteMask.sprite, cellSize);
    }

    private static void ClipChildFromBottom(
        Transform root,
        string childName,
        float cellSize,
        float scaleY,
        float anchorY)
    {
        Transform child = root.Find(childName);
        if (child == null)
            return;

        SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null)
            return;

        TetrisBoard.FitToCellCentered(sr, cellSize);

        float newScaleY = child.localScale.y * scaleY;
        float newPosY = anchorY - sr.sprite.bounds.min.y * newScaleY;
        child.localScale = new Vector3(child.localScale.x, newScaleY, 1f);
        child.localPosition = new Vector3(child.localPosition.x, newPosY, child.localPosition.z);
    }

    private static void ClipMaskFromBottom(Transform root, float cellSize, float scaleY, float anchorY)
    {
        Transform mask = root.Find(MaskChildName);
        if (mask == null)
            return;

        SpriteMask spriteMask = mask.GetComponent<SpriteMask>();
        if (spriteMask == null || spriteMask.sprite == null)
            return;

        TetrisBoard.FitTransformToCellCentered(mask, spriteMask.sprite, cellSize);

        float newScaleY = mask.localScale.y * scaleY;
        float newPosY = anchorY - spriteMask.sprite.bounds.min.y * newScaleY;
        mask.localScale = new Vector3(mask.localScale.x, newScaleY, 1f);
        mask.localPosition = new Vector3(mask.localPosition.x, newPosY, mask.localPosition.z);
    }

    /// <summary>
    /// 液面裁切 + 棋盘顶边裁切：fill01 为格内液高(0~1)，与顶边取交集，支持半格等不足整格液面。
    /// </summary>
    public static void ApplyPlayfieldTopClipWithFill(
        SpriteRenderer root,
        TetrisBoardBorder border,
        float cellSize,
        float fill01)
    {
        if (root == null || border == null || cellSize <= 0.0001f)
            return;

        Transform content = root.transform.Find(ContentChildName);
        if (content == null)
            return;

        fill01 = Mathf.Clamp01(fill01);
        float cellHalf = cellSize * 0.5f;
        float cellBottom = -cellHalf;
        float waterTop = cellBottom + fill01 * cellSize;

        float playfieldTop = border.Height * border.CellSize * 0.5f;
        float centerY = GetBorderLocalCenterY(root, border);
        float playfieldTopLocal = playfieldTop - centerY;

        if (playfieldTopLocal <= cellBottom + 1e-4f || waterTop <= cellBottom + 1e-4f)
        {
            SetMaskedCellVisible(root, false);
            return;
        }

        SetMaskedCellVisible(root, true);

        float visibleTop = Mathf.Min(waterTop, playfieldTopLocal);
        float visibleHeight = visibleTop - cellBottom;
        float scaleY = Mathf.Clamp01(visibleHeight / cellSize);

        if (scaleY >= 0.999f)
        {
            RestoreCellFit(root.transform, cellSize);
            return;
        }

        ClipCellFromBottom(root.transform, cellSize, scaleY, cellBottom);
    }

    /// <summary>按液量比例自底裁切蒙版格（fill01：0~1）。</summary>
    public static void ClipCellFromBottom(Transform root, float cellSize, float fill01, float anchorY)
    {
        if (root == null || cellSize <= 0.0001f)
            return;

        float scaleY = Mathf.Clamp01(fill01);
        ClipChildFromBottom(root, BorderFrameChildName, cellSize, scaleY, anchorY);
        ClipChildFromBottom(root, ContentChildName, cellSize, scaleY, anchorY);
        ClipMaskFromBottom(root, cellSize, scaleY, anchorY);
    }

    /// <summary>恢复蒙版格满格 fit（液量 100%）。</summary>
    public static void RestoreCellFit(Transform root, float cellSize)
    {
        if (root == null)
            return;

        RestoreChildFit(root, BorderFrameChildName, cellSize);
        RestoreChildFit(root, ContentChildName, cellSize);
        RestoreMaskFit(root, cellSize);
    }

    private static void ApplyContentTint(SpriteRenderer content, bool useGrayscaleTint, Color grayscaleTintColor)
    {
        if (content == null)
            return;

        if (!useGrayscaleTint)
        {
            GrayscaleTintSprite.Clear(content);
            return;
        }

        if (grayscaleTintColor.a <= 0.0001f)
            grayscaleTintColor = GrayscaleTintSprite.DefaultWaterTint;

        GrayscaleTintSprite.Apply(content, grayscaleTintColor);
    }

    /// <summary>蒙版格动画内容层重新着色（换帧或重建后调用）。</summary>
    public static void ReapplyContentTint(
        SpriteRenderer root,
        bool useGrayscaleTint,
        Color grayscaleTintColor)
    {
        if (root == null)
            return;

        Transform content = root.transform.Find(ContentChildName);
        if (content == null)
            return;

        ApplyContentTint(content.GetComponent<SpriteRenderer>(), useGrayscaleTint, grayscaleTintColor);
    }

    /// <summary>棋盘区域蒙版：所有可见子层都需参与，否则顶部生成时会溢出上边框。</summary>
    public static void ApplyPlayfieldClip(SpriteRenderer root)
    {
        if (root == null)
            return;

        TetrisBoard.ApplyPlayfieldMask(root);

        Transform border = root.transform.Find(BorderFrameChildName);
        if (border != null)
        {
            SpriteRenderer borderSr = border.GetComponent<SpriteRenderer>();
            if (borderSr != null)
                TetrisBoard.ApplyPlayfieldMask(borderSr);
        }

        Transform content = root.transform.Find(ContentChildName);
        if (content != null)
        {
            SpriteRenderer contentSr = content.GetComponent<SpriteRenderer>();
            if (contentSr != null)
                TetrisBoard.ApplyPlayfieldMask(contentSr);
        }
    }

    /// <summary>整格高于棋盘顶边时隐藏蒙版格各层（仅作兜底；顶边裁剪请用 ApplyPlayfieldTopClip）。</summary>
    public static void UpdateOverflowVisibility(SpriteRenderer root, TetrisBoardBorder border, int gridY)
    {
        if (root == null || border == null)
            return;

        ApplyPlayfieldTopClip(root, border, border.CellSize);
    }

    private static void SetMaskedCellVisible(SpriteRenderer root, bool visible)
    {
        root.enabled = visible;

        Transform border = root.transform.Find(BorderFrameChildName);
        if (border != null)
        {
            SpriteRenderer borderSr = border.GetComponent<SpriteRenderer>();
            if (borderSr != null)
                borderSr.enabled = visible;
        }

        Transform content = root.transform.Find(ContentChildName);
        if (content != null)
        {
            SpriteRenderer contentSr = content.GetComponent<SpriteRenderer>();
            if (contentSr != null)
                contentSr.enabled = visible;
        }

        Transform mask = root.transform.Find(MaskChildName);
        if (mask != null)
            mask.gameObject.SetActive(visible);
    }

    /// <summary>根 sortingOrder 变化后，同步边框/蒙版/动画子层顺序。</summary>
    public static void RefreshSorting(SpriteRenderer root)
    {
        if (root == null)
            return;

        Transform content = root.transform.Find(ContentChildName);
        if (content == null)
            return;

        int order = root.sortingOrder;

        Transform border = root.transform.Find(BorderFrameChildName);
        if (border != null)
        {
            SpriteRenderer borderSr = border.GetComponent<SpriteRenderer>();
            if (borderSr != null)
                borderSr.sortingOrder = order + 3;
        }

        SpriteRenderer contentSr = content.GetComponent<SpriteRenderer>();
        if (contentSr != null)
            contentSr.sortingOrder = order + 1;

        Transform mask = root.transform.Find(MaskChildName);
        if (mask != null)
        {
            SpriteMask spriteMask = mask.GetComponent<SpriteMask>();
            if (spriteMask != null)
            {
                spriteMask.backSortingOrder = order + 1;
                spriteMask.frontSortingOrder = order + 2;
            }
        }
    }

    public static void Remove(SpriteRenderer root)
    {
        RemoveInternal(root, immediate: false);
    }

    /// <summary>立即拆除蒙版子物体（锁定转吞噬时用，避免延迟 Destroy 叠错贴图）。</summary>
    public static void RemoveImmediate(SpriteRenderer root)
    {
        RemoveInternal(root, immediate: true);
    }

    private static void RemoveInternal(SpriteRenderer root, bool immediate)
    {
        if (root == null)
            return;

        DestroyChild(root.transform, ContentChildName, immediate);
        DestroyChild(root.transform, MaskChildName, immediate);
        DestroyChild(root.transform, BorderFrameChildName, immediate);

        GifSpriteAnimator rootAnimator = root.GetComponent<GifSpriteAnimator>();
        if (rootAnimator != null)
            DestroyComponent(rootAnimator, immediate);

        MaskedCellPlayfieldClip clip = root.GetComponent<MaskedCellPlayfieldClip>();
        if (clip != null)
            DestroyComponent(clip, immediate);

        SpriteMask rootMask = root.GetComponent<SpriteMask>();
        if (rootMask != null)
            DestroyComponent(rootMask, immediate);

        root.transform.localScale = Vector3.one;
        root.color = Color.white;
    }

    private static void DestroyChild(Transform root, string childName, bool immediate)
    {
        Transform child = root.Find(childName);
        if (child == null)
            return;

        if (immediate && Application.isPlaying)
            Object.DestroyImmediate(child.gameObject);
        else
            Object.Destroy(child.gameObject);
    }

    private static void DestroyComponent(Object component, bool immediate)
    {
        if (component == null)
            return;

        if (immediate && Application.isPlaying)
            Object.DestroyImmediate(component);
        else
            Object.Destroy(component);
    }

    /// <summary>根节点下是否有序列帧蒙版内容（海晶灯/水等）。</summary>
    public static bool HasMaskedAnimation(SpriteRenderer root) =>
        root != null && root.transform.Find(ContentChildName) != null;

    /// <summary>读取锁定格当前显示的贴图（蒙版内容优先，其次根 sprite）。</summary>
    public static bool TryGetDisplaySprite(SpriteRenderer root, out Sprite sprite)
    {
        sprite = null;
        if (root == null)
            return false;

        Transform content = root.transform.Find(ContentChildName);
        if (content != null)
        {
            SpriteRenderer contentSr = content.GetComponent<SpriteRenderer>();
            if (contentSr != null && contentSr.sprite != null)
            {
                sprite = contentSr.sprite;
                return true;
            }
        }

        if (root.sprite != null)
        {
            sprite = root.sprite;
            return true;
        }

        Transform border = root.transform.Find(BorderFrameChildName);
        if (border != null)
        {
            SpriteRenderer borderSr = border.GetComponent<SpriteRenderer>();
            if (borderSr != null && borderSr.sprite != null)
            {
                sprite = borderSr.sprite;
                return true;
            }
        }

        return false;
    }

    /// <summary>蒙版格本地视觉尺寸（优先边框帧，其次动画内容/蒙版，最后 cellSize）。</summary>
    public static Vector2 GetCellVisualLocalSize(SpriteRenderer root, float cellSize)
    {
        if (root == null)
            return new Vector2(cellSize, cellSize);

        Transform border = root.transform.Find(BorderFrameChildName);
        if (border != null)
        {
            SpriteRenderer borderSr = border.GetComponent<SpriteRenderer>();
            if (borderSr != null && borderSr.sprite != null)
            {
                Vector3 size = borderSr.sprite.bounds.size;
                Vector3 scale = border.localScale;
                return new Vector2(size.x * scale.x, size.y * scale.y);
            }
        }

        Transform content = root.transform.Find(ContentChildName);
        if (content != null)
        {
            SpriteRenderer contentSr = content.GetComponent<SpriteRenderer>();
            if (contentSr != null && contentSr.sprite != null)
            {
                Vector3 size = contentSr.sprite.bounds.size;
                Vector3 scale = content.localScale;
                return new Vector2(size.x * scale.x, size.y * scale.y);
            }
        }

        Transform mask = root.transform.Find(MaskChildName);
        if (mask != null)
        {
            SpriteMask spriteMask = mask.GetComponent<SpriteMask>();
            if (spriteMask != null && spriteMask.sprite != null)
            {
                Vector3 size = spriteMask.sprite.bounds.size;
                Vector3 scale = mask.localScale;
                return new Vector2(size.x * scale.x, size.y * scale.y);
            }
        }

        if (root.sprite != null)
        {
            Vector3 size = root.sprite.bounds.size;
            Vector3 scale = root.transform.localScale;
            return new Vector2(size.x * scale.x, size.y * scale.y);
        }

        return new Vector2(cellSize, cellSize);
    }

    /// <summary>叠加层排序：高于蒙版格内所有子层。</summary>
    public static int GetTopOverlaySortOrder(SpriteRenderer root)
    {
        if (root == null)
            return 0;

        int order = root.sortingOrder;

        Transform border = root.transform.Find(BorderFrameChildName);
        if (border != null)
        {
            SpriteRenderer borderSr = border.GetComponent<SpriteRenderer>();
            if (borderSr != null)
                order = Mathf.Max(order, borderSr.sortingOrder);
        }

        Transform content = root.transform.Find(ContentChildName);
        if (content != null)
        {
            SpriteRenderer contentSr = content.GetComponent<SpriteRenderer>();
            if (contentSr != null)
                order = Mathf.Max(order, contentSr.sortingOrder);
        }

        Transform mask = root.transform.Find(MaskChildName);
        if (mask != null)
        {
            SpriteMask spriteMask = mask.GetComponent<SpriteMask>();
            if (spriteMask != null)
                order = Mathf.Max(order, spriteMask.frontSortingOrder);
        }

        return order + 1;
    }

    /// <summary>将子级叠加精灵缩放到与格子视觉同大（兼容根 sprite 为空的蒙版格）。</summary>
    public static void FitChildOverlayToCell(
        Transform overlayTransform,
        Sprite overlaySprite,
        SpriteRenderer hostCell,
        float cellSize)
    {
        if (overlayTransform == null || overlaySprite == null || hostCell == null || cellSize <= 0.0001f)
            return;

        Vector2 hostSize = GetCellVisualLocalSize(hostCell, cellSize);
        Vector3 overlaySize = overlaySprite.bounds.size;
        if (overlaySize.x <= 0.0001f || overlaySize.y <= 0.0001f)
            return;

        // 子物体 localScale 会叠乘父级缩放；hostSize 已含父 scale，此处需反除。
        Vector3 parentScale = hostCell.transform.localScale;
        float px = Mathf.Abs(parentScale.x) > 1e-6f ? parentScale.x : 1f;
        float py = Mathf.Abs(parentScale.y) > 1e-6f ? parentScale.y : 1f;

        overlayTransform.localScale = new Vector3(
            hostSize.x / overlaySize.x / px,
            hostSize.y / overlaySize.y / py,
            1f);
        overlayTransform.localPosition = GetCellVisualLocalCenter(hostCell);
    }

    /// <summary>格子视觉中心相对根 transform 的本地坐标（用于闪白等 overlay 对齐）。</summary>
    public static Vector3 GetCellVisualLocalCenter(SpriteRenderer root)
    {
        if (root == null)
            return Vector3.zero;

        Transform border = root.transform.Find(BorderFrameChildName);
        if (border != null)
        {
            SpriteRenderer borderSr = border.GetComponent<SpriteRenderer>();
            if (borderSr != null && borderSr.sprite != null)
                return border.localPosition;
        }

        Transform content = root.transform.Find(ContentChildName);
        if (content != null)
            return content.localPosition;

        if (root.sprite != null)
        {
            Vector3 center = root.sprite.bounds.center;
            Vector3 scale = root.transform.localScale;
            return new Vector3(center.x * scale.x, center.y * scale.y, 0f);
        }

        return Vector3.zero;
    }

    private static void ConfigureBorderChild(
        Transform root,
        Sprite borderSprite,
        Sprite maskSprite,
        int sortingOrder,
        float cellSize)
    {
        if (borderSprite == null || borderSprite == maskSprite)
        {
            Transform existing = root.Find(BorderFrameChildName);
            if (existing != null)
                Object.Destroy(existing.gameObject);
            return;
        }

        Transform borderTransform = root.Find(BorderFrameChildName);
        GameObject borderGo;
        if (borderTransform == null)
        {
            borderGo = new GameObject(BorderFrameChildName);
            borderGo.transform.SetParent(root, false);
        }
        else
        {
            borderGo = borderTransform.gameObject;
        }

        SpriteRenderer borderSr = borderGo.GetComponent<SpriteRenderer>();
        if (borderSr == null)
            borderSr = borderGo.AddComponent<SpriteRenderer>();

        borderSr.sprite = borderSprite;
        borderSr.enabled = true;
        borderSr.sortingOrder = sortingOrder + 3;
        borderGo.transform.localRotation = Quaternion.identity;
        TetrisBoard.FitToCellCentered(borderSr, cellSize);
        TetrisBoard.ApplyPlayfieldMask(borderSr);
    }

    private static void ConfigureMaskChild(Transform root, Sprite maskSprite, int sortingOrder, float cellSize)
    {
        Transform maskTransform = root.Find(MaskChildName);
        GameObject maskGo;
        if (maskTransform == null)
        {
            maskGo = new GameObject(MaskChildName);
            maskGo.transform.SetParent(root, false);
        }
        else
        {
            maskGo = maskTransform.gameObject;
        }

        SpriteMask spriteMask = maskGo.GetComponent<SpriteMask>();
        if (spriteMask == null)
            spriteMask = maskGo.AddComponent<SpriteMask>();

        spriteMask.sprite = maskSprite;
        spriteMask.alphaCutoff = 0.1f;
        spriteMask.isCustomRangeActive = true;
        spriteMask.backSortingOrder = sortingOrder + 1;
        spriteMask.frontSortingOrder = sortingOrder + 2;
        spriteMask.transform.localRotation = Quaternion.identity;

        TetrisBoard.FitTransformToCellCentered(spriteMask.transform, maskSprite, cellSize);
    }

    private static SpriteRenderer EnsureContentRenderer(Transform root)
    {
        Transform existing = root.Find(ContentChildName);
        GameObject contentGo;
        if (existing == null)
        {
            contentGo = new GameObject(ContentChildName);
            contentGo.transform.SetParent(root, false);
            contentGo.transform.localRotation = Quaternion.identity;
        }
        else
        {
            contentGo = existing.gameObject;
        }

        SpriteRenderer content = contentGo.GetComponent<SpriteRenderer>();
        if (content == null)
            content = contentGo.AddComponent<SpriteRenderer>();

        content.enabled = true;
        TetrisBoard.ApplyPlayfieldMask(content);
        return content;
    }

    private static int ComputePhase(int cellX, int cellY, int frameCount)
    {
        if (frameCount <= 1)
            return 0;

        int phase = cellX - cellY;
        phase %= frameCount;
        if (phase < 0)
            phase += frameCount;
        return phase;
    }

    private static Sprite GetDefaultSquareMaskSprite()
    {
        if (_defaultSquareMask != null)
            return _defaultSquareMask;

        Texture2D texture = Texture2D.whiteTexture;
        _defaultSquareMask = Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            texture.width);
        return _defaultSquareMask;
    }
}
