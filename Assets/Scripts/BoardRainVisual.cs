using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 棋盘区域雨视觉：在 TetrisBoardBorder 天气碰撞箱内生成雨滴（不跟随摄像机）。
/// 雨滴落到范围外后直接回收，无落地溅射。
/// </summary>
[AddComponentMenu("Tetris/Board Rain Visual")]
[DisallowMultipleComponent]
public sealed class BoardRainVisual : MonoBehaviour
{
    /// <summary>相对初版环带雨的生成量缩放。</summary>
    private const float DensityScale = 0.5f;

    private const int MaxDrops = 256;

    [Header("雨柱")]
    [ChineseLabel("最大雨滴数")]
    [SerializeField, Min(8)] private int maxDrops = 90;

    [ChineseLabel("每秒生成基数")]
    [SerializeField, Min(0f)] private float spawnPerSecond = 55f;

    [ChineseLabel("下落速度下限")]
    [SerializeField, Min(0.1f)] private float fallSpeedMin = 7f;

    [ChineseLabel("下落速度上限")]
    [SerializeField, Min(0.1f)] private float fallSpeedMax = 12f;

    [ChineseLabel("雨滴颜色")]
    [SerializeField] private Color rainColor = new Color(0.65f, 0.75f, 0.95f, 0.55f);

    [ChineseLabel("雷暴雨滴颜色")]
    [SerializeField] private Color thunderRainColor = new Color(0.45f, 0.52f, 0.68f, 0.7f);

    [ChineseLabel("雷暴密度倍率")]
    [SerializeField, Min(1f)] private float thunderDensityMul = 1.45f;

    [ChineseLabel("雨滴宽(世界)")]
    [SerializeField, Min(0.001f)] private float dropWidth = 0.04f;

    [ChineseLabel("雨滴长(世界)")]
    [SerializeField, Min(0.01f)] private float dropLength = 0.45f;

    [ChineseLabel("排序")]
    [SerializeField] private int sortingOrder = 2;

    private float _rainLevel;
    private float _visualThreshold = WeatherRainRuntime.DefaultVisualThreshold;
    /// <summary>仿 MC 有效雷等级 0~1（已含 × rainLevel）。</summary>
    private float _thunderFactor;
    private float _spawnAccum;

    private Transform _root;
    private Sprite _dropSprite;
    private Camera _camera;

    private readonly List<RainDrop> _drops = new List<RainDrop>(MaxDrops);
    private readonly Stack<SpriteRenderer> _dropPool = new Stack<SpriteRenderer>();

    private struct RainDrop
    {
        public SpriteRenderer Renderer;
        public float X;
        public float Y;
        public float Speed;
        public float Alpha;
    }

    public void SetRainLevel(float rainLevel, float visualThreshold, float thunderFactor = 0f)
    {
        _rainLevel = Mathf.Clamp01(rainLevel);
        _visualThreshold = Mathf.Clamp01(visualThreshold);
        _thunderFactor = Mathf.Clamp01(thunderFactor);
    }

    private void LateUpdate()
    {
        EnsureRoot();
        EnsureSprites();

        float intensity = EffectiveIntensity();
        if (intensity <= 0f)
        {
            ClearAllVisuals();
            return;
        }

        if (!TryGetScreenBoundsLocal(out float minX, out float maxX, out float minY, out float maxY))
            return;

        float margin = Mathf.Max(dropLength, 0.5f);
        float spawnTop = maxY + margin;
        float despawnBottom = minY - margin;

        float thunderBoost = Mathf.Lerp(1f, thunderDensityMul, _thunderFactor);
        float spawnRate = spawnPerSecond * DensityScale * intensity * thunderBoost;
        _spawnAccum += spawnRate * Time.deltaTime;
        int cap = Mathf.Min(maxDrops, MaxDrops);
        int toSpawn = Mathf.Min(Mathf.FloorToInt(_spawnAccum), cap - _drops.Count);
        _spawnAccum -= toSpawn;

        for (int i = 0; i < toSpawn; i++)
            SpawnDrop(minX, maxX, spawnTop, intensity);

        float dt = Time.deltaTime;
        for (int i = _drops.Count - 1; i >= 0; i--)
        {
            RainDrop drop = _drops[i];
            if (drop.Renderer == null)
            {
                _drops.RemoveAt(i);
                continue;
            }

            drop.Y -= drop.Speed * dt;

            if (drop.Y <= despawnBottom)
            {
                ReleaseDrop(drop.Renderer);
                _drops.RemoveAt(i);
                continue;
            }

            ApplyDropTransform(drop);
            _drops[i] = drop;
        }
    }

    private float EffectiveIntensity()
    {
        if (_rainLevel <= _visualThreshold)
            return 0f;

        return Mathf.InverseLerp(_visualThreshold, 1f, _rainLevel);
    }

    private void SpawnDrop(float minX, float maxX, float spawnTop, float intensity)
    {
        SpriteRenderer sr = RentDrop();
        Color tint = Color.Lerp(rainColor, thunderRainColor, _thunderFactor);
        float speed = Mathf.Lerp(fallSpeedMin, fallSpeedMax, Random.value)
            * (0.85f + 0.3f * intensity)
            * Mathf.Lerp(1f, 1.15f, _thunderFactor);
        var drop = new RainDrop
        {
            Renderer = sr,
            X = Random.Range(minX, maxX),
            Y = spawnTop + Random.Range(0f, dropLength * 2f),
            Speed = speed,
            Alpha = tint.a * (0.45f + 0.55f * intensity)
        };
        ApplyDropTransform(drop);
        _drops.Add(drop);
    }

    private bool TryGetScreenBoundsLocal(out float minX, out float maxX, out float minY, out float maxY)
    {
        minX = maxX = minY = maxY = 0f;

        // 开屏期间摄像机还不在游戏位：用视野生成，才能在开屏动画里看到雨
        if (WeatherRuntime.PreferCameraSpawnBounds && TryGetCameraBoundsLocal(out minX, out maxX, out minY, out maxY))
            return true;

        var border = GetComponent<TetrisBoardBorder>() ?? FindObjectOfType<TetrisBoardBorder>();
        if (border != null && border.TryGetWeatherSpawnBoundsLocal(transform, out minX, out maxX, out minY, out maxY))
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

    private void ApplyDropTransform(RainDrop drop)
    {
        var t = drop.Renderer.transform;
        t.localPosition = new Vector3(drop.X, drop.Y, 0f);
        t.localRotation = Quaternion.identity;
        t.localScale = new Vector3(dropWidth, dropLength, 1f);
        Color c = Color.Lerp(rainColor, thunderRainColor, _thunderFactor);
        c.a = drop.Alpha;
        drop.Renderer.color = c;
    }

    private void ClearAllVisuals()
    {
        for (int i = 0; i < _drops.Count; i++)
        {
            if (_drops[i].Renderer != null)
                ReleaseDrop(_drops[i].Renderer);
        }
        _drops.Clear();
        _spawnAccum = 0f;
    }

    private void EnsureRoot()
    {
        if (_root != null)
            return;

        Transform existing = transform.Find("RainVisualRoot");
        if (existing != null)
        {
            _root = existing;
            return;
        }

        var go = new GameObject("RainVisualRoot");
        go.transform.SetParent(transform, false);
        _root = go.transform;
    }

    private void EnsureSprites()
    {
        if (_dropSprite == null)
            _dropSprite = CreateSoftSprite(2, 8);
    }

    private SpriteRenderer RentDrop()
    {
        SpriteRenderer sr = _dropPool.Count > 0 ? _dropPool.Pop() : CreateRenderer("RainDrop", _dropSprite);
        sr.gameObject.SetActive(true);
        sr.sprite = _dropSprite;
        sr.sortingOrder = sortingOrder;
        return sr;
    }

    private void ReleaseDrop(SpriteRenderer sr)
    {
        if (sr == null)
            return;
        sr.gameObject.SetActive(false);
        _dropPool.Push(sr);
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

    private static Sprite CreateSoftSprite(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[w * h];
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float rx = Mathf.Max(0.5f, w * 0.5f);
        float ry = Mathf.Max(0.5f, h * 0.5f);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = (x - cx) / rx;
                float ny = (y - cy) / ry;
                float d = nx * nx + ny * ny;
                byte a = d >= 1f ? (byte)0 : (byte)Mathf.Clamp(Mathf.RoundToInt((1f - d) * 255f), 0, 255);
                pixels[y * w + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), Mathf.Max(w, h));
    }

    private void OnDisable()
    {
        ClearAllVisuals();
    }
}
