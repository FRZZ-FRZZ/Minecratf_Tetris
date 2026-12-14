using UnityEngine;

/// <summary>
/// 湿反光材质模块：整板反光平面（方块作 SpriteMask）。
/// 弱/强两档强度各一套已湿层 + 显现层；只由蒙版范围区分格点。
/// </summary>
[DisallowMultipleComponent]
public sealed class RainWetBoardMaterial : MonoBehaviour
{
    public const string SettledWeakRootName = "RainWetBoardSettled";
    public const string SettledStrongRootName = "RainWetBoardSettledStrong";
    public const string AppearWeakRootName = "RainWetBoardAppear";
    public const string AppearStrongRootName = "RainWetBoardAppearStrong";

    // 兼容旧常量名（弱反光）
    public const string SettledRootName = SettledWeakRootName;
    public const string AppearRootName = AppearWeakRootName;

    public const int SettledWeakSortingOrder = 210;
    public const int SettledWeakMaskBack = 209;
    public const int SettledWeakMaskFront = 211;

    public const int SettledStrongSortingOrder = 214;
    public const int SettledStrongMaskBack = 213;
    public const int SettledStrongMaskFront = 215;

    public const int AppearWeakSortingOrder = 220;
    public const int AppearWeakMaskBack = 219;
    public const int AppearWeakMaskFront = 221;

    public const int AppearStrongSortingOrder = 224;
    public const int AppearStrongMaskBack = 223;
    public const int AppearStrongMaskFront = 225;

    public const int SettledSortingOrder = SettledWeakSortingOrder;
    public const int SettledMaskBack = SettledWeakMaskBack;
    public const int SettledMaskFront = SettledWeakMaskFront;
    public const int AppearSortingOrder = AppearWeakSortingOrder;
    public const int AppearMaskBack = AppearWeakMaskBack;
    public const int AppearMaskFront = AppearWeakMaskFront;

    private static readonly int RevealProgressId = Shader.PropertyToID("_RevealProgress");
    private static readonly int BoardCellsId = Shader.PropertyToID("_BoardCells");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

    private static Sprite _quadSprite;

    private TetrisBoardBorder _border;
    private Material _template;
    private WeatherRuntime _weather;

    private Transform _settledWeakRoot;
    private SpriteRenderer _settledWeakRenderer;
    private Material _settledWeakMaterial;

    private Transform _settledStrongRoot;
    private SpriteRenderer _settledStrongRenderer;
    private Material _settledStrongMaterial;

    private Transform _appearWeakRoot;
    private SpriteRenderer _appearWeakRenderer;
    private Material _appearWeakMaterial;

    private Transform _appearStrongRoot;
    private SpriteRenderer _appearStrongRenderer;
    private Material _appearStrongMaterial;

    private bool _settledVisible;
    private float _appearReveal;
    private bool _appearLayerActive;
    private float _weakIntensity = 0.25f;
    private float _strongIntensity = 0.85f;
    private float _weatherIntensityScale = 1f;
    private bool _boardSeedReady;

    public bool IsAppearPlaying => _appearLayerActive;
    public Material AppearRuntimeMaterial => _appearWeakMaterial;

    public void Bind(TetrisBoardBorder border, Material template, WeatherRuntime weather = null)
    {
        bool templateChanged = template != null && template != _template;
        _border = border;
        _weather = weather;
        if (template != null)
            _template = template;
        else if (_template == null)
            _template = RainWetReflectAssets.ResolveDefaultTemplate();

        EnsurePlanes();
        if (_settledWeakMaterial == null || _settledStrongMaterial == null ||
            _appearWeakMaterial == null || _appearStrongMaterial == null || templateChanged)
            RebuildMaterials();

        CacheIntensities();
        ApplyNoiseFromWeather(_weather);
        AssignMaterialsToRenderers();
        ApplySettledIntensities();
        if (_appearLayerActive)
            PushAppearReveal();
        else
            ForceAppearRevealZeroOnMaterial();
        RefreshLayout();
        SyncSettledVisible();
        SyncAppearVisible();
    }

    public void ApplyNoiseFromWeather(WeatherRuntime weather)
    {
        if (weather != null)
            _weather = weather;
        if (_weather == null)
            return;
        _weather.ApplyNoiseConfigToMaterial(_settledWeakMaterial);
        _weather.ApplyNoiseConfigToMaterial(_settledStrongMaterial);
        _weather.ApplyNoiseConfigToMaterial(_appearWeakMaterial);
        _weather.ApplyNoiseConfigToMaterial(_appearStrongMaterial);
    }

    public void SetSettledVisible(bool visible)
    {
        _settledVisible = visible;
        CacheIntensities();
        ApplySettledIntensities();
        SyncSettledVisible();
    }

    /// <summary>随雨强缩放湿反光材质强度（退出时渐弱用）。</summary>
    public void SetWeatherIntensityScale(float scale01)
    {
        float s = Mathf.Clamp01(scale01);
        if (Mathf.Abs(s - _weatherIntensityScale) < 0.0001f)
            return;
        _weatherIntensityScale = s;
        ApplySettledIntensities();
        if (_appearLayerActive)
            PushAppearReveal();
    }

    /// <summary>
    /// 整场雨共用一个种子：已湿层与显现层、强弱档一致。
    /// </summary>
    public void EnsureBoardSeed()
    {
        if (_boardSeedReady)
        {
            PushBoardSeedToMaterials();
            return;
        }

        float seed = UnityEngine.Random.Range(0f, 1000f);
        SetSeedOnAll(seed);
        _boardSeedReady = true;
    }

    public void SyncAppearSeedToSettled()
    {
        EnsureBoardSeed();
        PushBoardSeedToMaterials();
    }

    public void ClearBoardSeed()
    {
        _boardSeedReady = false;
    }

    public void SetAppearReveal(float reveal)
    {
        _appearReveal = Mathf.Clamp01(reveal);
        PushAppearReveal();
        SyncAppearVisible();
    }

    public void ForceResetAppearLayer()
    {
        _appearLayerActive = false;
        _appearReveal = 0f;
        DisableAppearRenderer(_appearWeakRenderer, _appearWeakMaterial);
        DisableAppearRenderer(_appearStrongRenderer, _appearStrongMaterial);
        ForceAppearRevealZeroOnMaterial();
        if (_appearWeakRoot != null)
            _appearWeakRoot.gameObject.SetActive(false);
        if (_appearStrongRoot != null)
            _appearStrongRoot.gameObject.SetActive(false);
    }

    public bool BeginAppearLayer()
    {
        EnsurePlanes();
        if (_appearWeakMaterial == null || _appearStrongMaterial == null)
            RebuildMaterials();
        CacheIntensities();

        ForceResetAppearLayer();
        AssignMaterialsToRenderers();
        ForceAppearRevealZeroOnMaterial();

        _appearLayerActive = true;
        _appearReveal = 0f;
        EnsureBoardSeed();

        ApplyNoiseFromWeather(_weather);
        CacheIntensities();
        ForceAppearRevealZeroOnMaterial();

        PrepareAppearRenderer(_appearWeakRenderer, _appearWeakMaterial);
        PrepareAppearRenderer(_appearStrongRenderer, _appearStrongMaterial);

        PushBoardCells();
        PushAppearReveal();
        SyncAppearVisible();
        return true;
    }

    public void EndAppearLayer() => ForceResetAppearLayer();

    public void CancelAppear() => EndAppearLayer();

    public void HideAll()
    {
        CancelAppear();
        _settledVisible = false;
        _weatherIntensityScale = 1f;
        ClearBoardSeed();
        SyncSettledVisible();
        SyncAppearVisible();
    }

    private void LateUpdate()
    {
        if (_border == null)
            return;
        if (_settledVisible || _appearLayerActive || _appearReveal > 0.001f)
            RefreshLayout();
    }

    private void OnDestroy()
    {
        DestroyMaterial(ref _settledWeakMaterial);
        DestroyMaterial(ref _settledStrongMaterial);
        DestroyMaterial(ref _appearWeakMaterial);
        DestroyMaterial(ref _appearStrongMaterial);
    }

    private void EnsurePlanes()
    {
        if (_border == null)
            return;
        EnsurePlane(ref _settledWeakRoot, ref _settledWeakRenderer, SettledWeakRootName, SettledWeakSortingOrder);
        EnsurePlane(ref _settledStrongRoot, ref _settledStrongRenderer, SettledStrongRootName, SettledStrongSortingOrder);
        EnsurePlane(ref _appearWeakRoot, ref _appearWeakRenderer, AppearWeakRootName, AppearWeakSortingOrder);
        EnsurePlane(ref _appearStrongRoot, ref _appearStrongRenderer, AppearStrongRootName, AppearStrongSortingOrder);
    }

    private void EnsurePlane(
        ref Transform root,
        ref SpriteRenderer renderer,
        string rootName,
        int sortingOrder)
    {
        if (root == null)
        {
            Transform existing = _border.transform.Find(rootName);
            if (existing != null)
                root = existing;
            else
            {
                var go = new GameObject(rootName);
                go.transform.SetParent(_border.transform, false);
                root = go.transform;
            }
        }

        if (renderer == null)
        {
            renderer = root.GetComponent<SpriteRenderer>();
            if (renderer == null)
                renderer = root.gameObject.AddComponent<SpriteRenderer>();
            renderer.enabled = false;
        }

        renderer.sprite = GetQuadSprite();
        renderer.drawMode = SpriteDrawMode.Simple;
        renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        renderer.sortingOrder = sortingOrder;
        renderer.color = Color.white;
    }

    private void RebuildMaterials()
    {
        DestroyMaterial(ref _settledWeakMaterial);
        DestroyMaterial(ref _settledStrongMaterial);
        DestroyMaterial(ref _appearWeakMaterial);
        DestroyMaterial(ref _appearStrongMaterial);

        Material template = _template != null ? _template : RainWetReflectAssets.ResolveDefaultTemplate();
        if (template == null)
        {
            Shader shader = Shader.Find(RainWetReflectAssets.ShaderName);
            if (shader == null)
                return;
            _settledWeakMaterial = new Material(shader) { name = "RainWet Settled Weak" };
            _settledStrongMaterial = new Material(shader) { name = "RainWet Settled Strong" };
            _appearWeakMaterial = new Material(shader) { name = "RainWet Appear Weak" };
            _appearStrongMaterial = new Material(shader) { name = "RainWet Appear Strong" };
        }
        else
        {
            _settledWeakMaterial = new Material(template) { name = $"{template.name} Settled Weak" };
            _settledStrongMaterial = new Material(template) { name = $"{template.name} Settled Strong" };
            _appearWeakMaterial = new Material(template) { name = $"{template.name} Appear Weak" };
            _appearStrongMaterial = new Material(template) { name = $"{template.name} Appear Strong" };
        }

        _settledWeakMaterial.SetFloat(RevealProgressId, 1f);
        _settledStrongMaterial.SetFloat(RevealProgressId, 1f);
        _appearWeakMaterial.SetFloat(RevealProgressId, 0f);
        _appearStrongMaterial.SetFloat(RevealProgressId, 0f);
        _boardSeedReady = false;
        PushBoardCells();
        ApplyNoiseFromWeather(_weather);
        CacheIntensities();
        ApplySettledIntensities();
        EnsureBoardSeed();
        AssignMaterialsToRenderers();
    }

    private void CacheIntensities()
    {
        if (_weather != null)
        {
            _weakIntensity = _weather.WetWeakReflectIntensity;
            _strongIntensity = _weather.WetStrongReflectIntensity;
        }
        else if (_template != null && _template.HasProperty(IntensityId))
        {
            float t = Mathf.Max(0f, _template.GetFloat(IntensityId));
            _strongIntensity = t > 0.0001f ? t : 0.85f;
            _weakIntensity = _strongIntensity * 0.3f;
        }

        if (_strongIntensity <= 0.0001f)
            _strongIntensity = 0.85f;
        if (_weakIntensity < 0f)
            _weakIntensity = 0f;
    }

    private void ApplySettledIntensities()
    {
        float scale = Mathf.Clamp01(_weatherIntensityScale);
        if (_settledWeakMaterial != null)
        {
            _settledWeakMaterial.SetFloat(RevealProgressId, 1f);
            _settledWeakMaterial.SetFloat(IntensityId, _weakIntensity * scale);
        }
        if (_settledStrongMaterial != null)
        {
            _settledStrongMaterial.SetFloat(RevealProgressId, 1f);
            _settledStrongMaterial.SetFloat(IntensityId, _strongIntensity * scale);
        }
    }

    private void AssignMaterialsToRenderers()
    {
        AssignOne(_settledWeakRenderer, _settledWeakMaterial);
        AssignOne(_settledStrongRenderer, _settledStrongMaterial);
        AssignOne(_appearWeakRenderer, _appearWeakMaterial);
        AssignOne(_appearStrongRenderer, _appearStrongMaterial);
    }

    private static void AssignOne(SpriteRenderer renderer, Material material)
    {
        if (renderer == null || material == null)
            return;
        renderer.sharedMaterial = material;
        renderer.SetPropertyBlock(null);
        renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
    }

    private void ForceAppearRevealZeroOnMaterial()
    {
        _appearReveal = 0f;
        float scale = Mathf.Clamp01(_weatherIntensityScale);
        if (_appearWeakMaterial != null)
        {
            _appearWeakMaterial.SetFloat(RevealProgressId, 0f);
            _appearWeakMaterial.SetFloat(IntensityId, _weakIntensity * scale);
        }
        if (_appearStrongMaterial != null)
        {
            _appearStrongMaterial.SetFloat(RevealProgressId, 0f);
            _appearStrongMaterial.SetFloat(IntensityId, _strongIntensity * scale);
        }
        if (_appearWeakRenderer != null)
            _appearWeakRenderer.SetPropertyBlock(null);
        if (_appearStrongRenderer != null)
            _appearStrongRenderer.SetPropertyBlock(null);
    }

    private void RefreshLayout()
    {
        FitPlane(_settledWeakRenderer);
        FitPlane(_settledStrongRenderer);
        FitPlane(_appearWeakRenderer);
        FitPlane(_appearStrongRenderer);
        if (_settledWeakRenderer != null)
            _settledWeakRenderer.sortingOrder = SettledWeakSortingOrder;
        if (_settledStrongRenderer != null)
            _settledStrongRenderer.sortingOrder = SettledStrongSortingOrder;
        if (_appearWeakRenderer != null)
            _appearWeakRenderer.sortingOrder = AppearWeakSortingOrder;
        if (_appearStrongRenderer != null)
            _appearStrongRenderer.sortingOrder = AppearStrongSortingOrder;
        PushBoardCells();
    }

    private void FitPlane(SpriteRenderer renderer)
    {
        if (_border == null || renderer == null)
            return;

        float w = _border.Width * _border.CellSize;
        float h = _border.Height * _border.CellSize;
        Sprite sprite = renderer.sprite;
        Vector3 size = sprite != null ? sprite.bounds.size : Vector3.one;
        float sx = size.x > 1e-4f ? w / size.x : w;
        float sy = size.y > 1e-4f ? h / size.y : h;
        renderer.transform.localPosition = Vector3.zero;
        renderer.transform.localRotation = Quaternion.identity;
        renderer.transform.localScale = new Vector3(sx, sy, 1f);
    }

    private void PushBoardCells()
    {
        if (_border == null)
            return;
        var cells = new Vector4(_border.Width, _border.Height, 0f, 0f);
        SetBoardCells(_settledWeakMaterial, cells);
        SetBoardCells(_settledStrongMaterial, cells);
        SetBoardCells(_appearWeakMaterial, cells);
        SetBoardCells(_appearStrongMaterial, cells);
    }

    private static void SetBoardCells(Material mat, Vector4 cells)
    {
        if (mat != null)
            mat.SetVector(BoardCellsId, cells);
    }

    private void SetSeedOnAll(float seed)
    {
        if (_settledWeakMaterial != null)
            _settledWeakMaterial.SetFloat(SeedId, seed);
        if (_settledStrongMaterial != null)
            _settledStrongMaterial.SetFloat(SeedId, seed);
        if (_appearWeakMaterial != null)
            _appearWeakMaterial.SetFloat(SeedId, seed);
        if (_appearStrongMaterial != null)
            _appearStrongMaterial.SetFloat(SeedId, seed);
    }

    private void PushBoardSeedToMaterials()
    {
        Material src = _appearWeakMaterial != null ? _appearWeakMaterial : _settledWeakMaterial;
        if (src == null)
            return;
        SetSeedOnAll(src.GetFloat(SeedId));
    }

    private void PushAppearReveal()
    {
        float reveal = Mathf.Clamp01(_appearReveal);
        float scale = Mathf.Clamp01(_weatherIntensityScale);
        if (_appearWeakMaterial != null)
        {
            _appearWeakMaterial.SetFloat(RevealProgressId, reveal);
            _appearWeakMaterial.SetFloat(IntensityId, _weakIntensity * scale);
        }
        if (_appearStrongMaterial != null)
        {
            _appearStrongMaterial.SetFloat(RevealProgressId, reveal);
            _appearStrongMaterial.SetFloat(IntensityId, _strongIntensity * scale);
        }

        PushAppearRenderer(_appearWeakRenderer, _appearWeakMaterial);
        PushAppearRenderer(_appearStrongRenderer, _appearStrongMaterial);
    }

    private static void PushAppearRenderer(SpriteRenderer renderer, Material material)
    {
        if (renderer == null)
            return;
        if (material != null && renderer.sharedMaterial != material)
            renderer.sharedMaterial = material;
        renderer.SetPropertyBlock(null);
        renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
    }

    private static void PrepareAppearRenderer(SpriteRenderer renderer, Material material)
    {
        if (renderer == null)
            return;
        if (material != null)
            renderer.sharedMaterial = material;
        renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        renderer.SetPropertyBlock(null);
    }

    private static void DisableAppearRenderer(SpriteRenderer renderer, Material material)
    {
        if (renderer == null)
            return;
        renderer.enabled = false;
        renderer.SetPropertyBlock(null);
        if (material != null)
            renderer.sharedMaterial = material;
        renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
    }

    private void SyncSettledVisible()
    {
        bool show = _settledVisible;
        SyncOneVisible(_settledWeakRoot, _settledWeakRenderer, show);
        SyncOneVisible(_settledStrongRoot, _settledStrongRenderer, show);
    }

    private void SyncAppearVisible()
    {
        bool show = _appearLayerActive && _appearReveal > 0.001f;
        if (show)
            PushAppearReveal();
        SyncOneVisible(_appearWeakRoot, _appearWeakRenderer, show);
        SyncOneVisible(_appearStrongRoot, _appearStrongRenderer, show);
    }

    private static void SyncOneVisible(Transform root, SpriteRenderer renderer, bool show)
    {
        if (root != null)
            root.gameObject.SetActive(show);
        if (renderer == null)
            return;
        renderer.enabled = show;
        if (show)
            renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
    }

    private static void DestroyMaterial(ref Material mat)
    {
        if (mat == null)
            return;
        Destroy(mat);
        mat = null;
    }

    private static Sprite GetQuadSprite()
    {
        if (_quadSprite != null)
            return _quadSprite;
        var tex = Texture2D.whiteTexture;
        _quadSprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f),
            tex.width);
        return _quadSprite;
    }
}
