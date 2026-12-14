using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 雷暴视觉：天空闪白 + 仿 MC LightningBoltRenderer 落雷网格（纯视觉）。
/// 雷声由 <see cref="WeatherThunderRuntime"/> 播放。
/// </summary>
[AddComponentMenu("Tetris/Board Thunder Visual")]
[DisallowMultipleComponent]
public sealed class BoardThunderVisual : MonoBehaviour
{
    private const string FlashRootName = "ThunderSkyFlash";
    private const string BoltRootName = "ThunderBoltRoot";
    private const int MaxBolts = 4;

    /// <summary>仿 MC LightningBolt.START_LIFE（tick）。</summary>
    private const int McStartLife = 2;

    /// <summary>仿 MC：每段高度 16 格，共 8 段 = 128 格。</summary>
    private const float McSegmentBlocks = 16f;
    private const int McSegmentCount = 8;

    /// <summary>仿 MC 默认雷色（非彩虹模组）。</summary>
    private static readonly Color McBoltColor = new Color(0.45f, 0.45f, 0.5f, 0.3f);

    private const float McTickSeconds = 1f / 20f;

    [Header("天空闪白")]
    [ChineseLabel("启用天空闪白")]
    [Tooltip("关闭后落雷只显示闪电条，不再全屏闪白")]
    [SerializeField] private bool enableSkyFlash = true;

    [ChineseLabel("闪白峰值透明度")]
    [Tooltip("仿 MC skyFlashTime：life≥0 时天空发亮")]
    [SerializeField, Range(0f, 1f)] private float flashPeakAlpha = 0.72f;

    [ChineseLabel("闪白淡出(秒)")]
    [SerializeField, Min(0.05f)] private float flashFadeSeconds = 0.2f;

    [ChineseLabel("闪白排序")]
    [SerializeField] private int flashSortingOrder = 250;

    [Header("环境落雷节奏")]
    [Tooltip("雷暴可见期间随机间隔生成仿 MC 落雷实体；雷声在 WeatherThunderRuntime 上配置")]
    [ChineseLabel("间隔最短(秒)")]
    [SerializeField, Min(0.5f)] private float ambientIntervalMin = 4f;

    [ChineseLabel("间隔最长(秒)")]
    [SerializeField, Min(0.5f)] private float ambientIntervalMax = 14f;

    [ChineseLabel("首次落雷最短(秒)")]
    [SerializeField, Min(0f)] private float firstStrikeDelayMin = 0.35f;

    [ChineseLabel("首次落雷最长(秒)")]
    [SerializeField, Min(0f)] private float firstStrikeDelayMax = 1.5f;

    [Header("落雷视觉(MC)")]
    [ChineseLabel("启用闪电")]
    [SerializeField] private bool enableBoltVisual = true;

    [ChineseLabel("方块缩放")]
    [Tooltip("1 MC 方块 = 多少世界单位；≤0 则按视野高度自动套进 128 格")]
    [SerializeField] private float blockScaleOverride;

    [ChineseLabel("闪电排序")]
    [SerializeField] private int boltSortingOrder = 248;

    private SpriteRenderer _flash;
    private Transform _boltRoot;
    private Camera _camera;
    private float _flashRemain;
    private float _ambientRemain;
    private bool _wasThundering;
    private bool _debugChain;
    private float _mcTickAccum;
    private readonly List<McBolt> _bolts = new List<McBolt>(MaxBolts);
    private readonly Stack<McBolt> _boltPool = new Stack<McBolt>();

    private static Material _additiveMat;

    private sealed class McBolt
    {
        public GameObject Go;
        public MeshFilter Filter;
        public MeshRenderer Renderer;
        public Mesh Mesh;
        public long Seed;
        public int Life;
        public int Flashes;
        public float OriginX;
        public float OriginY;
        public float BlockScale;
        public bool Alive;
    }

    private bool SkyFlashActive => enableSkyFlash && MoreSettingsStore.ThunderSkyFlash;

    public void SetDebugThunderChain(bool enabled) => _debugChain = enabled;

    public void SetThunderActive(bool thundering)
    {
        if (thundering && !_wasThundering)
        {
            float min = Mathf.Max(0f, firstStrikeDelayMin);
            float max = Mathf.Max(min, firstStrikeDelayMax);
            _ambientRemain = max <= 0f ? 0f : Random.Range(min, max);
            if (_debugChain)
                Debug.Log($"[ThunderChain/Visual] enter thundering, firstStrikeIn={_ambientRemain:F2}s enableBolt={enableBoltVisual}", this);
        }

        if (!thundering)
        {
            if (_debugChain && _wasThundering)
                Debug.Log("[ThunderChain/Visual] leave thundering", this);
            _flashRemain = 0f;
            ApplyFlashAlpha(0f);
            ClearBolts();
        }

        _wasThundering = thundering;
    }

    /// <returns>本帧应播放雷声的次数（环境落雷 + 闪电后续闪烁）。</returns>
    public int Tick(bool thundering, float dt)
    {
        EnsureFlash();
        EnsureBoltRoot();

        int sfxCount = 0;
        _mcTickAccum += dt;
        while (_mcTickAccum >= McTickSeconds)
        {
            _mcTickAccum -= McTickSeconds;
            sfxCount += TickMcBoltsOneStep();
        }

        if (_flashRemain > 0f && SkyFlashActive)
        {
            _flashRemain -= dt;
            float t = Mathf.Clamp01(_flashRemain / Mathf.Max(0.05f, flashFadeSeconds));
            ApplyFlashAlpha(flashPeakAlpha * t * t);
        }
        else if (!SkyFlashActive && _flashRemain > 0f)
        {
            _flashRemain = 0f;
            ApplyFlashAlpha(0f);
        }

        if (!thundering)
            return sfxCount;

        _ambientRemain -= dt;
        if (_ambientRemain > 0f)
            return sfxCount;

        if (_debugChain)
            Debug.Log($"[ThunderChain/Visual] ambient timer hit → TriggerAmbientStrike", this);

        TriggerAmbientStrike();
        _ambientRemain = RollAmbientInterval();
        sfxCount++;
        return sfxCount;
    }

    /// <summary>立刻生成仿 MC 落雷（雷声由 WeatherThunderRuntime 播放）。</summary>
    public void TriggerAmbientStrike()
    {
        EnsureFlash();
        EnsureBoltRoot();

        // 仿 MC：life≥0 时 skyFlashTime=2（可选；默认关闭避免闪屏）
        if (SkyFlashActive)
        {
            _flashRemain = Mathf.Max(McTickSeconds * 2f, flashFadeSeconds);
            ApplyFlashAlpha(flashPeakAlpha);
            if (_debugChain)
                Debug.Log($"[ThunderChain/Visual] sky flash alpha={flashPeakAlpha:F2}", this);
        }

        if (enableBoltVisual)
            SpawnMcBolt();
        else if (_debugChain)
            Debug.Log("[ThunderChain/Visual] enableBoltVisual=false，跳过闪电", this);
    }

    private float RollAmbientInterval()
    {
        float min = Mathf.Max(0.5f, ambientIntervalMin);
        float max = Mathf.Max(min, ambientIntervalMax);
        return Random.Range(min, max);
    }

    private void ApplyFlashAlpha(float alpha)
    {
        if (_flash == null)
            return;
        Color c = Color.white;
        c.a = Mathf.Clamp01(alpha);
        _flash.color = c;
        _flash.enabled = c.a > 0.001f;
    }

    private void EnsureFlash()
    {
        if (_flash != null)
            return;

        Transform existing = transform.Find(FlashRootName);
        GameObject go = existing != null
            ? existing.gameObject
            : new GameObject(FlashRootName);
        if (existing == null)
            go.transform.SetParent(transform, false);

        _flash = go.GetComponent<SpriteRenderer>();
        if (_flash == null)
            _flash = go.AddComponent<SpriteRenderer>();

        _flash.sprite = GetWhiteSprite();
        _flash.sortingOrder = flashSortingOrder;
        _flash.maskInteraction = SpriteMaskInteraction.None;
        _flash.color = new Color(1f, 1f, 1f, 0f);
        _flash.enabled = false;
        FitFlashToCamera();
    }

    private void LateUpdate()
    {
        if (_flash != null && _flash.enabled)
            FitFlashToCamera();
    }

    private void FitFlashToCamera()
    {
        if (_flash == null || _flash.sprite == null)
            return;

        // 闪白始终铺满摄像机视野，不受天气碰撞箱限制
        if (!TryGetCameraBoundsLocal(out float minX, out float maxX, out float minY, out float maxY))
            return;

        float w = maxX - minX;
        float h = maxY - minY;
        Vector3 size = _flash.sprite.bounds.size;
        if (size.x < 1e-4f || size.y < 1e-4f)
            return;

        _flash.transform.localPosition = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, 0f);
        _flash.transform.localScale = new Vector3(
            w / size.x * 1.05f,
            h / size.y * 1.05f,
            1f);
    }

    private void EnsureBoltRoot()
    {
        if (_boltRoot != null)
            return;

        Transform existing = transform.Find(BoltRootName);
        if (existing != null)
            _boltRoot = existing;
        else
        {
            var go = new GameObject(BoltRootName);
            go.transform.SetParent(transform, false);
            _boltRoot = go.transform;
        }
    }

    private void SpawnMcBolt()
    {
        // 落雷仍限制在天气碰撞箱内
        if (!TryGetWeatherBoundsLocal(out float minX, out float maxX, out float minY, out float maxY))
        {
            if (_debugChain)
                Debug.LogWarning("[ThunderChain/Visual] SpawnBolt FAIL: TryGetWeatherBoundsLocal=false", this);
            return;
        }

        while (_bolts.Count >= MaxBolts)
            ReleaseBoltAt(0);

        float viewH = maxY - minY;
        float blockScale = blockScaleOverride > 1e-4f
            ? blockScaleOverride
            : viewH / (McSegmentCount * McSegmentBlocks);

        // 仿 MC：实体在地面，闪电向上 128 格
        float originX = Random.Range(minX + (maxX - minX) * 0.15f, maxX - (maxX - minX) * 0.15f);
        float originY = Mathf.Lerp(minY, maxY, Random.Range(0.08f, 0.35f));

        McBolt bolt = RentBolt();
        bolt.Seed = NextSeed();
        bolt.Life = McStartLife;
        bolt.Flashes = Random.Range(1, 4); // nextInt(3)+1
        bolt.OriginX = originX;
        bolt.OriginY = originY;
        bolt.BlockScale = blockScale;
        bolt.Alive = true;
        bolt.Go.SetActive(true);
        RebuildMcBoltMesh(bolt);
        _bolts.Add(bolt);

        if (_debugChain)
            Debug.Log(
                $"[ThunderChain/Visual] SpawnMcBolt seed={bolt.Seed} flashes={bolt.Flashes} life={bolt.Life} origin=({originX:F2},{originY:F2}) blockScale={blockScale:F4} verts={(bolt.Mesh != null ? bolt.Mesh.vertexCount : 0)}",
                this);
    }

    /// <returns>本步发生的后续闪烁次数（需补播雷声）。</returns>
    private int TickMcBoltsOneStep()
    {
        int reflashSfx = 0;
        for (int i = _bolts.Count - 1; i >= 0; i--)
        {
            McBolt bolt = _bolts[i];
            if (bolt == null || !bolt.Alive)
            {
                _bolts.RemoveAt(i);
                continue;
            }

            // 仿 MC LightningBolt.tick
            bolt.Life--;
            if (bolt.Life < 0)
            {
                if (bolt.Flashes == 0)
                {
                    ReleaseBolt(bolt);
                    _bolts.RemoveAt(i);
                    continue;
                }

                // life < -random.nextInt(10) 才进入下一闪
                if (bolt.Life < -Random.Range(0, 10))
                {
                    bolt.Flashes--;
                    bolt.Life = 1;
                    bolt.Seed = NextSeed();
                    RebuildMcBoltMesh(bolt);
                    reflashSfx++;
                    if (_debugChain)
                        Debug.Log($"[ThunderChain/Visual] bolt reflash seed={bolt.Seed} flashesLeft={bolt.Flashes} → SFX", this);
                }
            }

            // life≥0：可选天空闪白
            if (bolt.Life >= 0)
            {
                if (SkyFlashActive)
                {
                    _flashRemain = Mathf.Max(_flashRemain, McTickSeconds * 2f);
                    ApplyFlashAlpha(flashPeakAlpha);
                }
                if (bolt.Go != null && !bolt.Go.activeSelf)
                    bolt.Go.SetActive(true);
            }
            else if (bolt.Go != null)
            {
                // 暗帧：隐藏网格（闪烁间隔）
                bolt.Go.SetActive(false);
            }
        }

        return reflashSfx;
    }

    /// <summary>
    /// 仿 MC LightningBoltRenderer.render：8 段水平抖动 + 4 层厚度 + 主枝/分叉，颜色 0.45/0.45/0.5 α0.3。
    /// 正投影到 XY（正交俯视 -Z 时可见 X/Y；Z 偏移并入 X 以保留截面厚度）。
    /// </summary>
    private void RebuildMcBoltMesh(McBolt bolt)
    {
        EnsureAdditiveMaterial();
        var verts = new List<Vector3>(512);
        var cols = new List<Color>(512);
        var tris = new List<int>(768);

        float[] baseX = new float[McSegmentCount];
        float[] baseZ = new float[McSegmentCount];
        float f = 0f;
        float f1 = 0f;
        var rngTree = new System.Random(HashSeed(bolt.Seed));
        for (int i = McSegmentCount - 1; i >= 0; --i)
        {
            baseX[i] = f;
            baseZ[i] = f1;
            f += rngTree.Next(11) - 5;
            f1 += rngTree.Next(11) - 5;
        }

        float s = bolt.BlockScale;
        Color c = McBoltColor;

        for (int layer = 0; layer < 4; ++layer)
        {
            var rng = new System.Random(HashSeed(bolt.Seed));
            for (int branch = 0; branch < 3; ++branch)
            {
                int topSeg = McSegmentCount - 1;
                int bottomSeg = 0;
                if (branch > 0)
                {
                    topSeg = McSegmentCount - 1 - branch;
                    bottomSeg = topSeg - 2;
                }

                float x = baseX[topSeg] - f;
                float z = baseZ[topSeg] - f1;

                for (int seg = topSeg; seg >= bottomSeg; --seg)
                {
                    float prevX = x;
                    float prevZ = z;
                    if (branch == 0)
                    {
                        x += rng.Next(11) - 5;
                        z += rng.Next(11) - 5;
                    }
                    else
                    {
                        x += rng.Next(31) - 15;
                        z += rng.Next(31) - 15;
                    }

                    float w1 = 0.1f + layer * 0.2f;
                    if (branch == 0)
                        w1 *= seg * 0.1f + 1f;

                    float w0 = 0.1f + layer * 0.2f;
                    if (branch == 0)
                        w0 *= (seg - 1) * 0.1f + 1f;

                    // 四侧面（仿 quad×4）；Z 并入 X，使正交相机也能看到截面
                    AddMcQuad(verts, cols, tris, bolt.OriginX, bolt.OriginY, s,
                        x, z, seg, prevX, prevZ, c, w1, w0, false, false, true, false);
                    AddMcQuad(verts, cols, tris, bolt.OriginX, bolt.OriginY, s,
                        x, z, seg, prevX, prevZ, c, w1, w0, true, false, true, true);
                    AddMcQuad(verts, cols, tris, bolt.OriginX, bolt.OriginY, s,
                        x, z, seg, prevX, prevZ, c, w1, w0, true, true, false, true);
                    AddMcQuad(verts, cols, tris, bolt.OriginX, bolt.OriginY, s,
                        x, z, seg, prevX, prevZ, c, w1, w0, false, true, false, false);
                }
            }
        }

        Mesh mesh = bolt.Mesh;
        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetColors(cols);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        bolt.Filter.sharedMesh = mesh;
        bolt.Renderer.sharedMaterial = _additiveMat;
        bolt.Renderer.sortingOrder = boltSortingOrder;
    }

    private static void AddMcQuad(
        List<Vector3> verts,
        List<Color> cols,
        List<int> tris,
        float originX,
        float originY,
        float blockScale,
        float x1,
        float z1,
        int ySeg,
        float x2,
        float z2,
        Color color,
        float width1,
        float width2,
        bool p1,
        bool p2,
        bool p3,
        bool p4)
    {
        int i0 = verts.Count;
        verts.Add(McVertex(originX, originY, blockScale, x1, z1, ySeg, width2, p1, p2));
        verts.Add(McVertex(originX, originY, blockScale, x2, z2, ySeg + 1, width1, p1, p2));
        verts.Add(McVertex(originX, originY, blockScale, x2, z2, ySeg + 1, width1, p3, p4));
        verts.Add(McVertex(originX, originY, blockScale, x1, z1, ySeg, width2, p3, p4));
        cols.Add(color);
        cols.Add(color);
        cols.Add(color);
        cols.Add(color);
        tris.Add(i0);
        tris.Add(i0 + 1);
        tris.Add(i0 + 2);
        tris.Add(i0);
        tris.Add(i0 + 2);
        tris.Add(i0 + 3);
    }

    private static Vector3 McVertex(
        float originX,
        float originY,
        float blockScale,
        float x,
        float z,
        int ySeg,
        float width,
        bool shiftEast,
        bool shiftSouth)
    {
        float ox = (shiftEast ? width : -width);
        float oz = (shiftSouth ? width : -width);
        // 正交相机：把 XZ 截面投到屏幕 X（X+Z），Y 为高度
        float lx = originX + (x + ox + oz) * blockScale;
        float ly = originY + ySeg * McSegmentBlocks * blockScale;
        return new Vector3(lx, ly, 0f);
    }

    private McBolt RentBolt()
    {
        EnsureBoltRoot();
        if (_boltPool.Count > 0)
        {
            McBolt pooled = _boltPool.Pop();
            if (pooled != null && pooled.Go != null)
                return pooled;
        }

        var go = new GameObject("McLightningBolt");
        go.transform.SetParent(_boltRoot, false);
        var filter = go.AddComponent<MeshFilter>();
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        var mesh = new Mesh { name = "McLightningBoltMesh" };
        mesh.MarkDynamic();
        filter.sharedMesh = mesh;
        return new McBolt
        {
            Go = go,
            Filter = filter,
            Renderer = renderer,
            Mesh = mesh
        };
    }

    private void ReleaseBolt(McBolt bolt)
    {
        if (bolt == null)
            return;
        bolt.Alive = false;
        if (bolt.Go != null)
            bolt.Go.SetActive(false);
        if (bolt.Mesh != null)
            bolt.Mesh.Clear();
        _boltPool.Push(bolt);
    }

    private void ReleaseBoltAt(int index)
    {
        if (index < 0 || index >= _bolts.Count)
            return;
        ReleaseBolt(_bolts[index]);
        _bolts.RemoveAt(index);
    }

    private void ClearBolts()
    {
        for (int i = 0; i < _bolts.Count; i++)
            ReleaseBolt(_bolts[i]);
        _bolts.Clear();
    }

    private static void EnsureAdditiveMaterial()
    {
        if (_additiveMat != null)
            return;

        // MC RenderType.lightning() ≈ 加法混合、无贴图
        Shader shader = Shader.Find("Particles/Additive");
        if (shader == null)
            shader = Shader.Find("Legacy Shaders/Particles/Additive");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        _additiveMat = new Material(shader)
        {
            name = "McLightningAdditive",
            hideFlags = HideFlags.HideAndDontSave,
            color = Color.white
        };
        if (_additiveMat.HasProperty("_TintColor"))
            _additiveMat.SetColor("_TintColor", Color.white);
        // 双面，避免正交下部分截面被剔掉
        _additiveMat.SetInt("_Cull", (int)CullMode.Off);
        if (_additiveMat.HasProperty("_ZWrite"))
            _additiveMat.SetInt("_ZWrite", 0);
    }

    private static long NextSeed()
    {
        // 仿 MC random.nextLong()
        unchecked
        {
            return ((long)Random.Range(int.MinValue, int.MaxValue) << 32)
                   ^ (uint)Random.Range(int.MinValue, int.MaxValue);
        }
    }

    private static int HashSeed(long seed)
    {
        unchecked
        {
            return (int)(seed ^ (seed >> 32));
        }
    }

    /// <summary>落雷生成范围：开屏跟摄像机，对局用天气碰撞箱。</summary>
    private bool TryGetWeatherBoundsLocal(out float minX, out float maxX, out float minY, out float maxY)
    {
        minX = maxX = minY = maxY = 0f;

        if (WeatherRuntime.PreferCameraSpawnBounds && TryGetCameraBoundsLocal(out minX, out maxX, out minY, out maxY))
            return true;

        var border = GetComponent<TetrisBoardBorder>() ?? FindObjectOfType<TetrisBoardBorder>();
        if (border != null && border.TryGetWeatherSpawnBoundsLocal(transform, out minX, out maxX, out minY, out maxY))
            return true;

        return TryGetCameraBoundsLocal(out minX, out maxX, out minY, out maxY);
    }

    /// <summary>天空闪白范围：始终跟随摄像机全屏。</summary>
    private bool TryGetCameraBoundsLocal(out float minX, out float maxX, out float minY, out float maxY)
    {
        minX = maxX = minY = maxY = 0f;
        Camera cam = ResolveCamera();
        if (cam == null)
            return false;

        Transform space = transform;
        float z = space.position.z;
        float depth = cam.orthographic
            ? Mathf.Abs(cam.transform.position.z - z)
            : Mathf.Max(0.1f, Mathf.Abs(cam.transform.position.z - z));
        Vector3 bl = space.InverseTransformPoint(cam.ViewportToWorldPoint(new Vector3(0f, 0f, depth)));
        Vector3 tr = space.InverseTransformPoint(cam.ViewportToWorldPoint(new Vector3(1f, 1f, depth)));
        minX = Mathf.Min(bl.x, tr.x);
        maxX = Mathf.Max(bl.x, tr.x);
        minY = Mathf.Min(bl.y, tr.y);
        maxY = Mathf.Max(bl.y, tr.y);
        return maxX > minX && maxY > minY;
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

    private void OnValidate()
    {
        ambientIntervalMin = Mathf.Max(0.5f, ambientIntervalMin);
        ambientIntervalMax = Mathf.Max(ambientIntervalMin, ambientIntervalMax);
        firstStrikeDelayMin = Mathf.Max(0f, firstStrikeDelayMin);
        firstStrikeDelayMax = Mathf.Max(firstStrikeDelayMin, firstStrikeDelayMax);
        flashFadeSeconds = Mathf.Max(0.05f, flashFadeSeconds);
    }

    private void OnDisable()
    {
        _flashRemain = 0f;
        ApplyFlashAlpha(0f);
        ClearBolts();
        _wasThundering = false;
    }
}
