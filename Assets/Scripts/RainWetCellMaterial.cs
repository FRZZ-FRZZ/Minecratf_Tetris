using UnityEngine;

/// <summary>
/// 湿反光材质模块：锁定格作为整板反光的 SpriteMask（不画本格 overlay）。
/// 强/弱反光通过不同 sorting 蒙版范围切入对应平面。
/// </summary>
[DisallowMultipleComponent]
public sealed class RainWetCellMaterial : MonoBehaviour
{
    public const string MaskChildName = "RainWetCellMask";

    private SpriteMask _mask;
    private SpriteRenderer _host;
    private float _cellSize = 1f;
    private bool _active;
    private bool _appearing;
    private bool _settled;
    private bool _strong;

    public bool IsActive => _active;
    public bool IsAppearing => _appearing;
    public bool IsSettled => _settled;
    /// <summary>是否强反光；未标记则为弱反光。</summary>
    public bool IsStrongReflect => _strong;

    public void ShowAppearing(SpriteRenderer host, float cellSize, bool strongReflect = false)
    {
        if (host == null || cellSize <= 0.0001f)
            return;

        _host = host;
        _cellSize = cellSize;
        _active = true;
        _appearing = true;
        _settled = false;
        _strong = strongReflect;
        EnsureMask();
        ApplyCurrentMaskRange();
        RefreshMaskTransform();
        SetMaskEnabled(true);
        DestroyLegacyOverlay();
    }

    public void ShowSettled(SpriteRenderer host, float cellSize, bool strongReflect = false)
    {
        if (host == null || cellSize <= 0.0001f)
            return;

        _host = host;
        _cellSize = cellSize;
        _active = true;
        _appearing = false;
        _settled = true;
        _strong = strongReflect;
        EnsureMask();
        ApplyCurrentMaskRange();
        RefreshMaskTransform();
        SetMaskEnabled(true);
        DestroyLegacyOverlay();
    }

    public void Hide()
    {
        _active = false;
        _appearing = false;
        _settled = false;
        _strong = false;
        SetMaskEnabled(false);
        DestroyLegacyOverlay();
    }

    private void LateUpdate()
    {
        if (!_active || _mask == null || _host == null || !_mask.enabled)
            return;
        ApplyCurrentMaskRange();
        RefreshMaskTransform();
    }

    private void ApplyCurrentMaskRange()
    {
        if (_appearing)
        {
            if (_strong)
                ApplyMaskRange(RainWetBoardMaterial.AppearStrongMaskBack, RainWetBoardMaterial.AppearStrongMaskFront);
            else
                ApplyMaskRange(RainWetBoardMaterial.AppearWeakMaskBack, RainWetBoardMaterial.AppearWeakMaskFront);
        }
        else if (_settled)
        {
            if (_strong)
                ApplyMaskRange(RainWetBoardMaterial.SettledStrongMaskBack, RainWetBoardMaterial.SettledStrongMaskFront);
            else
                ApplyMaskRange(RainWetBoardMaterial.SettledWeakMaskBack, RainWetBoardMaterial.SettledWeakMaskFront);
        }
    }

    private void EnsureMask()
    {
        if (_host == null)
            return;

        if (_mask != null)
            return;

        Transform existing = _host.transform.Find(MaskChildName);
        GameObject go;
        if (existing != null)
            go = existing.gameObject;
        else
        {
            go = new GameObject(MaskChildName);
            go.transform.SetParent(_host.transform, false);
        }

        _mask = go.GetComponent<SpriteMask>();
        if (_mask == null)
            _mask = go.AddComponent<SpriteMask>();

        _mask.alphaCutoff = 0.1f;
        _mask.isCustomRangeActive = true;
        int layerId = SortingLayer.NameToID("Default");
        _mask.frontSortingLayerID = layerId;
        _mask.backSortingLayerID = layerId;
    }

    private void ApplyMaskRange(int back, int front)
    {
        if (_mask == null)
            return;
        _mask.isCustomRangeActive = true;
        _mask.backSortingOrder = back;
        _mask.frontSortingOrder = front;
    }

    private void SetMaskEnabled(bool enabled)
    {
        if (_mask == null)
            return;
        _mask.enabled = enabled;
        _mask.gameObject.SetActive(enabled);
    }

    private void RefreshMaskTransform()
    {
        if (_mask == null || _host == null)
            return;

        if (_host.sprite != null)
        {
            _mask.sprite = _host.sprite;
            _mask.transform.localScale = Vector3.one;
            _mask.transform.localRotation = Quaternion.identity;
            _mask.transform.localPosition = Vector3.zero;
            return;
        }

        Transform maskShape = _host.transform.Find(MaskedSpriteCellVisual.MaskChildName);
        if (maskShape != null)
        {
            Sprite shapeSprite = null;
            var existingMask = maskShape.GetComponent<SpriteMask>();
            if (existingMask != null)
                shapeSprite = existingMask.sprite;
            if (shapeSprite == null)
            {
                var shapeSr = maskShape.GetComponent<SpriteRenderer>();
                if (shapeSr != null)
                    shapeSprite = shapeSr.sprite;
            }

            if (shapeSprite != null)
            {
                _mask.sprite = shapeSprite;
                _mask.transform.localPosition = maskShape.localPosition;
                _mask.transform.localRotation = maskShape.localRotation;
                _mask.transform.localScale = maskShape.localScale;
                return;
            }
        }

        Sprite fallback = GetWhiteSprite();
        _mask.sprite = fallback;
        MaskedSpriteCellVisual.FitChildOverlayToCell(
            _mask.transform,
            fallback,
            _host,
            _cellSize);
    }

    private void DestroyLegacyOverlay()
    {
        if (_host == null)
            return;
        Transform legacy = _host.transform.Find("RainWetMaterialOverlay");
        if (legacy != null)
            Destroy(legacy.gameObject);
        Transform legacyAppear = _host.transform.Find("RainWetReflectAppear");
        if (legacyAppear != null)
            Destroy(legacyAppear.gameObject);
    }

    private static Sprite _white;

    private static Sprite GetWhiteSprite()
    {
        if (_white != null)
            return _white;
        var tex = Texture2D.whiteTexture;
        _white = Sprite.Create(
            tex,
            new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f),
            tex.width);
        return _white;
    }
}
