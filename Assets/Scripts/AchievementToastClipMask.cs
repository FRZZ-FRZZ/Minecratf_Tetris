using UnityEngine;

/// <summary>
/// 成就弹窗剪贴蒙版：尺寸跟随 Background，仅影响同排序范围内的其他弹窗精灵。
/// </summary>
[DisallowMultipleComponent]
public class AchievementToastClipMask : MonoBehaviour
{
    private const string MaskObjectName = "ClipMask";

    private static Sprite _unitMaskSprite;

    private SpriteMask _mask;
    private SpriteRenderer _background;

    public Bounds WorldBounds =>
        _mask != null && _mask.sprite != null ? _mask.bounds : default;

    public void Configure(SpriteRenderer background, int sortingOrderBack, int sortingOrderFront)
    {
        _background = background;
        EnsureMaskObject();
        RebuildFromBackground(sortingOrderBack, sortingOrderFront);
    }

    private void EnsureMaskObject()
    {
        if (_background == null)
            return;

        Transform backgroundTransform = _background.transform;
        Transform maskTransform = backgroundTransform.Find(MaskObjectName);
        if (maskTransform != null)
            _mask = maskTransform.GetComponent<SpriteMask>();

        if (_mask != null)
            return;

        var maskGo = new GameObject(MaskObjectName);
        maskGo.transform.SetParent(backgroundTransform, false);
        _mask = maskGo.AddComponent<SpriteMask>();
    }

    private void RebuildFromBackground(int sortingOrderBack, int sortingOrderFront)
    {
        if (_mask == null || _background == null || _background.sprite == null)
            return;

        _mask.sprite = GetUnitMaskSprite();
        _mask.alphaCutoff = 0.1f;
        _mask.isCustomRangeActive = true;
        _mask.frontSortingLayerID = _background.sortingLayerID;
        _mask.backSortingLayerID = _background.sortingLayerID;
        _mask.frontSortingOrder = sortingOrderFront;
        _mask.backSortingOrder = sortingOrderBack;

        Transform maskTransform = _mask.transform;
        maskTransform.localPosition = Vector3.zero;
        maskTransform.localRotation = Quaternion.identity;

        Vector3 maskSpriteSize = _mask.sprite.bounds.size;
        Vector3 bgScale = _background.transform.localScale;
        Vector3 bgSpriteSize = _background.sprite.bounds.size;
        maskTransform.localScale = new Vector3(
            maskSpriteSize.x > 1e-4f ? bgSpriteSize.x * bgScale.x / maskSpriteSize.x : 1f,
            maskSpriteSize.y > 1e-4f ? bgSpriteSize.y * bgScale.y / maskSpriteSize.y : 1f,
            1f);
    }

    private static Sprite GetUnitMaskSprite()
    {
        if (_unitMaskSprite != null)
            return _unitMaskSprite;

        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.SetPixel(0, 0, Color.white);
        texture.Apply(false, true);
        _unitMaskSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
        return _unitMaskSprite;
    }
}
