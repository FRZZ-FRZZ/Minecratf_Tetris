using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 下一个方块预览：在本物体下用格子 Sprite 显示即将出现的形状。
/// </summary>
public class NextPiecePreview : MonoBehaviour
{
    [Header("预览")]
    [ChineseLabel("格子大小")]
    [SerializeField, Min(0.01f)] private float cellSize = 0.5f;
    [ChineseLabel("排序基准")]
    [SerializeField] private int sortingOrderBase = 100;
    [ChineseLabel("按占用中心对齐")]
    [SerializeField] private bool centerOnOccupied = true;

    private readonly List<SpriteRenderer> _cells = new List<SpriteRenderer>();
    private Transform _root;
    private PieceShape _shown;

    public PieceShape ShownShape => _shown;

    private void Awake()
    {
        EnsureRoot();
    }

    public void Show(PieceShape shape)
    {
        EnsureRoot();
        Clear();

        if (shape == null)
            return;

        var display = shape.Clone();
        if (display.sourceLibrary != null)
            display.sourceLibrary.StampRuntimeMeta(display);

        display.EnsureCells();
        display.ClampPivot();
        CactusSpecialEffect.EnsureSandFoot(display);
        _shown = display;

        Sprite staticSprite = display.stampedSprite != null
            ? display.stampedSprite
            : SpritePathLoader.Load(display.spritePath);
        if (staticSprite == null)
            staticSprite = GetFallbackSprite();

        bool isFluid = PieceShape.TryGetFluidPieceKind(display, out _);
        bool animated = display.animatedFrames != null && display.animatedFrames.Length > 1;
        Sprite[] previewAnimFrames = display.animatedFrames;
        if (isFluid && (previewAnimFrames == null || previewAnimFrames.Length == 0))
            previewAnimFrames = new[] { staticSprite };

        bool useMaskedVisual = animated || (isFluid && previewAnimFrames != null && previewAnimFrames.Length > 0);

        GetOccupiedBounds(display, out int minX, out int maxX, out int minY, out int maxY);
        float centerX = centerOnOccupied ? (minX + maxX) * 0.5f : display.pivotX;
        float centerY = centerOnOccupied ? (minY + maxY) * 0.5f : display.pivotY;

        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!display.GetCell(lx, ly))
                    continue;

                var go = new GameObject($"Next_{lx}_{ly}");
                go.transform.SetParent(_root, false);
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = sortingOrderBase + (PieceShape.Size - ly);
                sr.maskInteraction = SpriteMaskInteraction.None;

                Vector3 anchor = new Vector3(
                    (lx - centerX) * cellSize,
                    (ly - centerY) * cellSize,
                    0f);

                if (useMaskedVisual)
                {
                    go.transform.localPosition = anchor;
                    MaskedSpriteCellVisual.Apply(
                        sr,
                        display.stampedSprite ?? staticSprite,
                        display.animatedMaskSprite ?? staticSprite,
                        previewAnimFrames,
                        display.animatedFps,
                        cellSize,
                        lx,
                        ly,
                        border: null,
                        display.useAnimatedGrayscaleTint,
                        display.animatedGrayscaleTintColor);
                    ClearPreviewPlayfieldMask(sr);
                }
                else
                {
                    sr.sprite = staticSprite;
                    TetrisBoard.FitToCellCenteredAt(sr, cellSize, anchor);
                }

                _cells.Add(sr);
            }
        }

        if (display.sandFootLocalY != null)
        {
            Sprite sandSprite = CactusSpecialEffect.ResolveSandSprite(display, staticSprite);
            int n = Mathf.Min(display.sandFootLocalY.Length, PieceShape.Size);
            for (int lx = 0; lx < n; lx++)
            {
                int ly = display.sandFootLocalY[lx];
                if (ly == int.MinValue)
                    continue;

                var go = new GameObject($"NextSand_{lx}_{ly}");
                go.transform.SetParent(_root, false);
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = sortingOrderBase + (PieceShape.Size - ly);
                sr.maskInteraction = SpriteMaskInteraction.None;
                sr.sprite = sandSprite;

                Vector3 anchor = new Vector3(
                    (lx - centerX) * cellSize,
                    (ly - centerY) * cellSize,
                    0f);
                TetrisBoard.FitToCellCenteredAt(sr, cellSize, anchor);
                _cells.Add(sr);
            }
        }
    }

    public void Clear()
    {
        for (int i = 0; i < _cells.Count; i++)
        {
            if (_cells[i] != null)
                Destroy(_cells[i].gameObject);
        }

        _cells.Clear();
        _shown = null;
    }

    /// <summary>群系切换时就地更新预览水色与 tintId（不重建格子）。</summary>
    public void ApplyWaterBiomeTint(Color color, string tintId)
    {
        if (_shown == null)
            return;

        if (!string.Equals(_shown.effectId, PieceShape.EffectWater, System.StringComparison.Ordinal) &&
            (_shown.sourceLibrary == null || !_shown.sourceLibrary.TryGetEffect<WaterSpecialEffect>(out _)))
            return;

        _shown.animatedGrayscaleTintColor = color;
        _shown.animatedGrayscaleTintId = tintId;
        _shown.useAnimatedGrayscaleTint = true;

        for (int i = 0; i < _cells.Count; i++)
        {
            SpriteRenderer root = _cells[i];
            if (root == null)
                continue;

            Transform content = root.transform.Find(MaskedSpriteCellVisual.ContentChildName);
            if (content == null)
                continue;

            SpriteRenderer contentSr = content.GetComponent<SpriteRenderer>();
            if (contentSr != null)
                GrayscaleTintSprite.Apply(contentSr, color);
        }
    }

    private void EnsureRoot()
    {
        if (_root != null)
            return;

        Transform existing = transform.Find("NextPieceRoot");
        _root = existing != null
            ? existing
            : new GameObject("NextPieceRoot").transform;
        _root.SetParent(transform, false);
        _root.localPosition = Vector3.zero;
        _root.localRotation = Quaternion.identity;
        _root.localScale = Vector3.one;
    }

    private static void GetOccupiedBounds(
        PieceShape shape,
        out int minX,
        out int maxX,
        out int minY,
        out int maxY)
    {
        minX = int.MaxValue;
        maxX = int.MinValue;
        minY = int.MaxValue;
        maxY = int.MinValue;

        shape.EnsureCells();
        for (int x = 0; x < PieceShape.Size; x++)
        {
            for (int y = 0; y < PieceShape.Size; y++)
            {
                if (!shape.GetCell(x, y))
                    continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }

        if (shape.sandFootLocalY != null)
        {
            int n = Mathf.Min(shape.sandFootLocalY.Length, PieceShape.Size);
            for (int x = 0; x < n; x++)
            {
                int foot = shape.sandFootLocalY[x];
                if (foot == int.MinValue)
                    continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (foot < minY) minY = foot;
                if (foot > maxY) maxY = foot;
            }
        }

        if (minX == int.MaxValue)
        {
            minX = maxX = minY = maxY = 0;
        }
    }

    private static void ClearPreviewPlayfieldMask(SpriteRenderer root)
    {
        if (root == null)
            return;

        root.maskInteraction = SpriteMaskInteraction.None;

        Transform border = root.transform.Find(MaskedSpriteCellVisual.BorderFrameChildName);
        if (border != null)
        {
            SpriteRenderer borderSr = border.GetComponent<SpriteRenderer>();
            if (borderSr != null)
                borderSr.maskInteraction = SpriteMaskInteraction.None;
        }

        Transform content = root.transform.Find(MaskedSpriteCellVisual.ContentChildName);
        if (content != null)
        {
            SpriteRenderer contentSr = content.GetComponent<SpriteRenderer>();
            if (contentSr != null)
                contentSr.maskInteraction = SpriteMaskInteraction.None;
        }
    }

    private static Sprite _fallbackSprite;

    private static Sprite GetFallbackSprite()
    {
        if (_fallbackSprite != null)
            return _fallbackSprite;

        var texture = Texture2D.whiteTexture;
        _fallbackSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            texture.width);
        return _fallbackSprite;
    }
}
