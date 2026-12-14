using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 棋盘区域雪天视觉：在 TetrisBoardBorder 天气碰撞箱内降雪（不跟随摄像机）。
/// 贴图为程序生成的像素碎点/十字/小菱形（不嵌入正版资源）。
/// </summary>
[AddComponentMenu("Tetris/Board Snow Visual")]
[DisallowMultipleComponent]
public sealed class BoardSnowVisual : MonoBehaviour
{
    private const float DensityScale = 0.55f;
    private const int MaxFlakes = 280;
    private const int AtlasSize = 64;
    private const int FlakeCell = 8;

    [Header("雪花量与大小(可被 WeatherSnowRuntime 覆盖)")]
    [ChineseLabel("最大雪花数")]
    [SerializeField, Min(8)] private int maxFlakes = 120;

    [ChineseLabel("每秒生成基数")]
    [Tooltip("相对「密度参考宽度」的生成量；屏幕变宽时按比例增加，单位宽度密度不变")]
    [SerializeField, Min(0f)] private float spawnPerSecond = 40f;

    [ChineseLabel("密度参考宽度")]
    [Tooltip("世界单位；生成速率按 (天气范围宽/此值) 缩放，使单位宽度雪花密度恒定")]
    [SerializeField, Min(0.1f)] private float densityReferenceWidth = 10f;

    [ChineseLabel("粒子尺寸(世界)")]
    [Tooltip("未收到 Runtime 覆盖时使用：边长 = 粒子尺寸 × 尺寸倍率")]
    [SerializeField, Min(0.01f)] private float flakeWorldSize = 0.22f;

    [ChineseLabel("粒子尺寸倍率")]
    [SerializeField, Min(0.1f)] private float sizeMultiplier = 1.5f;

    [Header("运动")]
    [ChineseLabel("下落速度下限")]
    [SerializeField, Min(0.05f)] private float fallSpeedMin = 0.55f;

    [ChineseLabel("下落速度上限")]
    [SerializeField, Min(0.05f)] private float fallSpeedMax = 2.2f;

    [ChineseLabel("横向漂移上限")]
    [SerializeField, Min(0f)] private float driftSpeedMax = 0.45f;

    [ChineseLabel("远景尺寸比例")]
    [Tooltip("相对基准尺寸；越小越远")]
    [SerializeField, Range(0.15f, 1f)] private float farSizeScale = 0.35f;

    [ChineseLabel("近景尺寸比例")]
    [SerializeField, Range(1f, 3f)] private float nearSizeScale = 1.75f;

    [ChineseLabel("X旋转速度上限")]
    [Tooltip("度/秒；绕 X 轴随机初角 + 随机自转")]
    [SerializeField, Min(0f)] private float xSpinSpeedMax = 60f;

    [ChineseLabel("Y旋转速度上限")]
    [Tooltip("度/秒；绕 Y 轴随机初角 + 随机自转")]
    [SerializeField, Min(0f)] private float ySpinSpeedMax = 60f;

    [ChineseLabel("Z旋转速度上限")]
    [Tooltip("度/秒；绕 Z 轴随机初角 + 随机自转")]
    [SerializeField, Min(0f)] private float zSpinSpeedMax = 90f;

    [ChineseLabel("雪花颜色")]
    [SerializeField] private Color snowColor = new Color(0.95f, 0.97f, 1f, 0.92f);

    [ChineseLabel("排序")]
    [SerializeField] private int sortingOrder = 3;

    [Header("棋盘遮罩")]
    [ChineseLabel("棋盘减雪")]
    [Tooltip("开启后，落在棋盘区域内的雪花按下方比例显示，盘外不受影响")]
    [SerializeField] private bool boardSnowCullEnabled = true;

    [ChineseLabel("棋盘雪花可见比例")]
    [Tooltip("1=棋盘上全显示，0.5=只显示一半，0=棋盘上不显示雪花")]
    [SerializeField, Range(0f, 1f)] private float boardSnowVisibleRatio = 0.5f;

    [ChineseLabel("棋盘边框")]
    [SerializeField] private TetrisBoardBorder boardBorder;

    private float _snowLevel;
    private float _visualThreshold = WeatherSnowRuntime.DefaultVisualThreshold;
    private float _spawnAccum;
    private bool _hasSizeOverride;
    private float _sizeOverride = 0.33f;
    private float _amountScale = 1f;

    private Transform _root;
    private Texture2D _atlasTex;
    private Sprite[] _flakeSprites;
    private Camera _camera;
    private bool _hasBoardBounds;
    private float _boardMinX;
    private float _boardMaxX;
    private float _boardMinY;
    private float _boardMaxY;

    private readonly List<Snowflake> _flakes = new List<Snowflake>(MaxFlakes);
    private readonly Stack<SpriteRenderer> _flakePool = new Stack<SpriteRenderer>();

    private struct Snowflake
    {
        public SpriteRenderer Renderer;
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Size;
        public float Phase;
        public float WobbleAmp;
        public float WobbleFreq;
        public float AngleX;
        public float AngleY;
        public float AngleZ;
        public float SpinX;
        public float SpinY;
        public float SpinZ;
        public float Depth;
        public int SpriteIndex;
        public float Alpha;
        public int SortOrder;
        /// <summary>0~1；落在棋盘内时仅当 &lt; 可见比例才显示。</summary>
        public float BoardCullRoll;
    }

    public void SetSnowLevel(float snowLevel, float visualThreshold)
    {
        _snowLevel = Mathf.Clamp01(snowLevel);
        _visualThreshold = Mathf.Clamp01(visualThreshold);
    }

    /// <summary>由 <see cref="WeatherSnowRuntime"/> 设置雪花世界边长。</summary>
    public void SetSnowflakeSize(float worldSize)
    {
        _hasSizeOverride = true;
        _sizeOverride = Mathf.Max(0.01f, worldSize);
    }

    /// <summary>由 <see cref="WeatherSnowRuntime"/> 设置雪花量倍率（1=默认）。</summary>
    public void SetSnowflakeAmount(float amountScale)
    {
        _amountScale = Mathf.Max(0f, amountScale);
    }

    /// <summary>由 <see cref="WeatherSnowRuntime"/> 设置棋盘内雪花可见比例。</summary>
    public void SetBoardSnowCull(bool enabled, float visibleRatio)
    {
        boardSnowCullEnabled = enabled;
        boardSnowVisibleRatio = Mathf.Clamp01(visibleRatio);
    }

    private void LateUpdate()
    {
        EnsureRoot();
        EnsureSprites();

        float intensity = EffectiveIntensity();
        if (intensity <= 0f)
            _spawnAccum = 0f;

        if (intensity <= 0f && _flakes.Count == 0)
            return;

        if (!TryGetScreenBoundsLocal(out float minX, out float maxX, out float minY, out float maxY))
            return;

        RefreshBoardBoundsLocal();

        float size = _hasSizeOverride
            ? _sizeOverride
            : flakeWorldSize * Mathf.Max(0.1f, sizeMultiplier);
        float margin = Mathf.Max(size * nearSizeScale * 2f, 0.4f);
        float spawnTop = maxY + margin;
        float despawnBottom = minY - margin;
        float despawnLeft = minX - margin;
        float despawnRight = maxX + margin;

        // 雪结束：只停生成新雪花，已有雪花继续飘落；下次雪再来时 intensity>0 会重新生成
        if (intensity > 0f)
        {
            float screenWidth = Mathf.Max(0.01f, maxX - minX);
            float widthFactor = screenWidth / Mathf.Max(0.1f, densityReferenceWidth);
            float amount = Mathf.Max(0f, _amountScale);
            float spawnRate = spawnPerSecond * DensityScale * intensity * widthFactor * amount;
            _spawnAccum += spawnRate * Time.deltaTime;
            int cap = Mathf.Min(Mathf.CeilToInt(maxFlakes * widthFactor * amount), MaxFlakes);
            int toSpawn = Mathf.Min(Mathf.FloorToInt(_spawnAccum), cap - _flakes.Count);
            _spawnAccum -= toSpawn;

            for (int i = 0; i < toSpawn; i++)
                SpawnFlake(minX, maxX, spawnTop, intensity, size);
        }

        float dt = Time.deltaTime;
        float boardRatio = Mathf.Clamp01(boardSnowVisibleRatio);
        for (int i = _flakes.Count - 1; i >= 0; i--)
        {
            Snowflake flake = _flakes[i];
            if (flake.Renderer == null)
            {
                _flakes.RemoveAt(i);
                continue;
            }

            flake.Phase += dt;
            flake.AngleX += flake.SpinX * dt;
            flake.AngleY += flake.SpinY * dt;
            flake.AngleZ += flake.SpinZ * dt;
            float wobble = Mathf.Sin(flake.Phase * flake.WobbleFreq) * flake.WobbleAmp;
            flake.X += (flake.Vx + wobble) * dt;
            flake.Y -= flake.Vy * dt;

            if (flake.Y <= despawnBottom || flake.X < despawnLeft || flake.X > despawnRight)
            {
                ReleaseFlake(flake.Renderer);
                _flakes.RemoveAt(i);
                continue;
            }

            bool hideOnBoard = boardSnowCullEnabled &&
                               _hasBoardBounds &&
                               IsInsideBoard(flake.X, flake.Y) &&
                               flake.BoardCullRoll >= boardRatio;
            ApplyFlakeTransform(flake, visible: !hideOnBoard);
            _flakes[i] = flake;
        }
    }

    private float EffectiveIntensity()
    {
        if (_snowLevel <= _visualThreshold)
            return 0f;

        return Mathf.InverseLerp(_visualThreshold, 1f, _snowLevel);
    }

    private void SpawnFlake(float minX, float maxX, float spawnTop, float intensity, float size)
    {
        SpriteRenderer sr = RentFlake();
        int spriteIndex = Random.Range(0, _flakeSprites.Length);
        float depth = Mathf.Pow(Random.value, 0.65f);
        float scale = Mathf.Lerp(farSizeScale, nearSizeScale, depth);
        float alphaMul = Mathf.Lerp(0.35f, 1f, depth);
        int order = sortingOrder + Mathf.RoundToInt(depth * 8f) - 4;
        float worldSize = size * scale;
        float alpha = snowColor.a * (0.55f + 0.45f * intensity) * alphaMul;
        var flake = new Snowflake
        {
            Renderer = sr,
            X = Random.Range(minX, maxX),
            Y = spawnTop + Random.Range(0f, size * 3f),
            Vx = Random.Range(-driftSpeedMax, driftSpeedMax) * Mathf.Lerp(0.2f, 0.55f, depth),
            Vy = Mathf.Lerp(fallSpeedMin, fallSpeedMax, depth) * (0.85f + 0.3f * intensity),
            Size = worldSize,
            Phase = Random.Range(0f, Mathf.PI * 2f),
            WobbleAmp = Random.Range(0.08f, 0.35f) * Mathf.Lerp(0.5f, 1.2f, depth),
            WobbleFreq = Random.Range(0.6f, 1.8f),
            AngleX = Random.Range(0f, 360f),
            AngleY = Random.Range(0f, 360f),
            AngleZ = Random.Range(0f, 360f),
            SpinX = Random.Range(-xSpinSpeedMax, xSpinSpeedMax),
            SpinY = Random.Range(-ySpinSpeedMax, ySpinSpeedMax),
            SpinZ = Random.Range(-zSpinSpeedMax, zSpinSpeedMax),
            Depth = depth,
            SpriteIndex = spriteIndex,
            Alpha = alpha,
            SortOrder = order,
            BoardCullRoll = Random.value
        };
        ApplyFlakeTransform(flake, visible: true);
        _flakes.Add(flake);
    }

    private void ApplyFlakeTransform(Snowflake flake, bool visible)
    {
        var t = flake.Renderer.transform;
        t.localPosition = new Vector3(flake.X, flake.Y, 0f);
        t.localRotation = Quaternion.Euler(flake.AngleX, flake.AngleY, flake.AngleZ);
        t.localScale = new Vector3(flake.Size, flake.Size, 1f);

        int si = Mathf.Clamp(flake.SpriteIndex, 0, _flakeSprites.Length - 1);
        flake.Renderer.sprite = _flakeSprites[si];
        flake.Renderer.sortingOrder = flake.SortOrder;
        Color c = snowColor;
        c.a = flake.Alpha;
        flake.Renderer.color = c;
        flake.Renderer.enabled = visible;
    }

    private void RefreshBoardBoundsLocal()
    {
        _hasBoardBounds = false;
        if (boardBorder == null)
            boardBorder = GetComponent<TetrisBoardBorder>() ?? FindObjectOfType<TetrisBoardBorder>();
        if (boardBorder == null)
            return;

        float halfW = boardBorder.Width * boardBorder.CellSize * 0.5f;
        float halfH = boardBorder.Height * boardBorder.CellSize * 0.5f;
        Transform borderTf = boardBorder.transform;
        Vector3 bl = transform.InverseTransformPoint(borderTf.TransformPoint(new Vector3(-halfW, -halfH, 0f)));
        Vector3 tr = transform.InverseTransformPoint(borderTf.TransformPoint(new Vector3(halfW, halfH, 0f)));
        _boardMinX = Mathf.Min(bl.x, tr.x);
        _boardMaxX = Mathf.Max(bl.x, tr.x);
        _boardMinY = Mathf.Min(bl.y, tr.y);
        _boardMaxY = Mathf.Max(bl.y, tr.y);
        _hasBoardBounds = _boardMaxX > _boardMinX && _boardMaxY > _boardMinY;
    }

    private bool IsInsideBoard(float x, float y) =>
        x >= _boardMinX && x <= _boardMaxX && y >= _boardMinY && y <= _boardMaxY;

    private bool TryGetScreenBoundsLocal(out float minX, out float maxX, out float minY, out float maxY)
    {
        minX = maxX = minY = maxY = 0f;

        if (WeatherRuntime.PreferCameraSpawnBounds && TryGetCameraBoundsLocal(out minX, out maxX, out minY, out maxY))
            return true;

        if (boardBorder == null)
            boardBorder = GetComponent<TetrisBoardBorder>() ?? FindObjectOfType<TetrisBoardBorder>();
        if (boardBorder != null &&
            boardBorder.TryGetWeatherSpawnBoundsLocal(transform, out minX, out maxX, out minY, out maxY))
            return true;

        return TryGetCameraBoundsLocal(out minX, out maxX, out minY, out maxY);
    }

    private bool TryGetCameraBoundsLocal(out float minX, out float maxX, out float minY, out float maxY)
    {
        minX = maxX = minY = maxY = 0f;
        Camera cam = ResolveCamera();
        if (cam == null)
            return false;

        Transform space = transform;
        float z = space.position.z;
        Vector3 bl = space.InverseTransformPoint(cam.ViewportToWorldPoint(new Vector3(0f, 0f, GetCamDepth(cam, z))));
        Vector3 tr = space.InverseTransformPoint(cam.ViewportToWorldPoint(new Vector3(1f, 1f, GetCamDepth(cam, z))));
        minX = Mathf.Min(bl.x, tr.x);
        maxX = Mathf.Max(bl.x, tr.x);
        minY = Mathf.Min(bl.y, tr.y);
        maxY = Mathf.Max(bl.y, tr.y);
        return maxX > minX && maxY > minY;
    }

    private static float GetCamDepth(Camera cam, float worldZ)
    {
        if (cam.orthographic)
            return Mathf.Abs(cam.transform.position.z - worldZ);

        return Mathf.Max(0.1f, Mathf.Abs(cam.transform.position.z - worldZ));
    }

    private Camera ResolveCamera()
    {
        if (_camera != null)
            return _camera;

        _camera = Camera.main;
        if (_camera == null)
            _camera = FindObjectOfType<Camera>();
        return _camera;
    }

    private void ClearAllVisuals()
    {
        for (int i = 0; i < _flakes.Count; i++)
        {
            if (_flakes[i].Renderer != null)
                ReleaseFlake(_flakes[i].Renderer);
        }
        _flakes.Clear();
        _spawnAccum = 0f;
    }

    private void EnsureRoot()
    {
        if (_root != null)
            return;

        Transform existing = transform.Find("SnowVisualRoot");
        if (existing != null)
        {
            _root = existing;
            return;
        }

        var go = new GameObject("SnowVisualRoot");
        go.transform.SetParent(transform, false);
        _root = go.transform;
    }

    private void EnsureSprites()
    {
        if (_flakeSprites != null && _flakeSprites.Length > 0)
            return;

        _atlasTex = CreateWeatherSnowAtlas(AtlasSize);
        int cells = AtlasSize / FlakeCell;
        _flakeSprites = new Sprite[cells * cells];
        int index = 0;
        for (int cy = 0; cy < cells; cy++)
        {
            for (int cx = 0; cx < cells; cx++)
            {
                var rect = new Rect(cx * FlakeCell, cy * FlakeCell, FlakeCell, FlakeCell);
                _flakeSprites[index++] = Sprite.Create(
                    _atlasTex,
                    rect,
                    new Vector2(0.5f, 0.5f),
                    FlakeCell,
                    0,
                    SpriteMeshType.FullRect);
            }
        }
    }

    private SpriteRenderer RentFlake()
    {
        SpriteRenderer sr = _flakePool.Count > 0
            ? _flakePool.Pop()
            : CreateRenderer("WeatherSnowflake", _flakeSprites[0]);
        sr.gameObject.SetActive(true);
        sr.enabled = true;
        sr.sortingOrder = sortingOrder;
        return sr;
    }

    private void ReleaseFlake(SpriteRenderer sr)
    {
        if (sr == null)
            return;
        sr.gameObject.SetActive(false);
        _flakePool.Push(sr);
    }

    private SpriteRenderer CreateRenderer(string name, Sprite sprite)
    {
        var go = new GameObject(name);
        go.transform.SetParent(_root, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.maskInteraction = SpriteMaskInteraction.None;
        sr.sortingOrder = sortingOrder;
        return sr;
    }

    /// <summary>
    /// 程序生成近似 MC <c>environment/snow.png</c>：黑底上的 1px 点、十字、小菱形像素簇。
    /// </summary>
    private static Texture2D CreateWeatherSnowAtlas(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new Color32(0, 0, 0, 0);

        int cells = size / FlakeCell;
        var rng = new System.Random(0x5E0F1A7E);
        for (int cy = 0; cy < cells; cy++)
        {
            for (int cx = 0; cx < cells; cx++)
            {
                int ox = cx * FlakeCell;
                int oy = cy * FlakeCell;
                int style = (cx + cy * 3) % 5;
                DrawFlakePattern(pixels, size, ox, oy, style, rng);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static void DrawFlakePattern(Color32[] pixels, int stride, int ox, int oy, int style, System.Random rng)
    {
        void Put(int lx, int ly, byte a)
        {
            if (lx < 0 || ly < 0 || lx >= FlakeCell || ly >= FlakeCell)
                return;
            int i = (oy + ly) * stride + (ox + lx);
            pixels[i] = new Color32(255, 255, 255, a);
        }

        int cx = FlakeCell / 2;
        int cy = FlakeCell / 2;

        switch (style)
        {
            case 0:
                Put(cx, cy, 255);
                if (rng.NextDouble() > 0.55)
                    Put(cx + rng.Next(-2, 3), cy + rng.Next(-2, 3), 200);
                break;
            case 1:
                Put(cx, cy, 255);
                Put(cx - 1, cy, 255);
                Put(cx + 1, cy, 255);
                Put(cx, cy - 1, 255);
                Put(cx, cy + 1, 255);
                break;
            case 2:
                Put(cx, cy, 255);
                Put(cx - 1, cy - 1, 220);
                Put(cx + 1, cy - 1, 220);
                Put(cx - 1, cy + 1, 220);
                Put(cx + 1, cy + 1, 220);
                break;
            case 3:
                Put(cx, cy, 255);
                Put(cx + 1, cy, 255);
                Put(cx, cy + 1, 255);
                Put(cx + 1, cy + 1, 240);
                break;
            default:
                Put(cx, cy, 255);
                Put(cx - 2, cy + 1, 210);
                Put(cx + 2, cy - 1, 210);
                break;
        }
    }

    private void OnDisable()
    {
        ClearAllVisuals();
    }

    private void OnValidate()
    {
        fallSpeedMax = Mathf.Max(fallSpeedMin, fallSpeedMax);
        sizeMultiplier = Mathf.Max(0.1f, sizeMultiplier);
        flakeWorldSize = Mathf.Max(0.01f, flakeWorldSize);
        densityReferenceWidth = Mathf.Max(0.1f, densityReferenceWidth);
        farSizeScale = Mathf.Clamp(farSizeScale, 0.15f, 1f);
        nearSizeScale = Mathf.Max(1f, nearSizeScale);
        xSpinSpeedMax = Mathf.Max(0f, xSpinSpeedMax);
        ySpinSpeedMax = Mathf.Max(0f, ySpinSpeedMax);
        zSpinSpeedMax = Mathf.Max(0f, zSpinSpeedMax);
        boardSnowVisibleRatio = Mathf.Clamp01(boardSnowVisibleRatio);
    }
}
