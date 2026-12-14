using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// TNT 动画系统：激活体渲染、闪白、引信循环音、爆炸镜头。
/// 不负责触发判定与爆炸清格。
/// </summary>
public sealed class TntAnimationSystem
{
    private sealed class PrimedVisual
    {
        public Transform Transform;
        public SpriteRenderer Renderer;
        public SpriteRenderer FlashOverlay;
        public float FlashTimer;
        public bool Bright;
    }

    private readonly Dictionary<int, PrimedVisual> _visuals = new Dictionary<int, PrimedVisual>(8);
    private readonly List<int> _flashIdScratch = new List<int>(8);

    private readonly MonoBehaviour _host;
    private Transform _primedRoot;
    private AudioSource _primedLoopSource;
    private Coroutine _explodeZoomCo;
    private Camera _zoomCamera;
    private float _zoomRestOrtho;
    private float _zoomRestFov;
    private bool _zoomRestStored;
    private int _zoomAnimId;
    private int _lastSyncedPrimedCount = -1;
    private static Sprite _whiteFlashSprite;

    public TntAnimationSystem(MonoBehaviour host)
    {
        _host = host;
    }

    public bool HasVisual(int primedId) => _visuals.ContainsKey(primedId);

    public void CreatePrimedVisual(
        TntPrimedState state,
        Sprite sprite,
        SpriteRenderer existing,
        TntSpecialEffect effect,
        TetrisBoard board)
    {
        if (state == null || effect == null || board == null)
            return;

        EnsurePrimedRoot(board);
        SpriteRenderer sr = existing;
        if (sr == null)
        {
            var go = new GameObject("PrimedTnt");
            go.transform.SetParent(_primedRoot, false);
            sr = go.AddComponent<SpriteRenderer>();
        }
        else
        {
            sr.transform.SetParent(_primedRoot, false);
            sr.gameObject.name = "PrimedTnt";
        }

        if (sprite != null)
            sr.sprite = sprite;
        sr.color = Color.white;
        sr.sortingOrder = 80;
        sr.maskInteraction = SpriteMaskInteraction.None;
        if (board.Border != null)
            FitSprite(sr, board.Border.CellSize);

        var visual = new PrimedVisual
        {
            Transform = sr.transform,
            Renderer = sr,
            FlashOverlay = CreateFlashOverlay(sr),
            FlashTimer = 0f,
            Bright = false,
        };

        _visuals[state.Id] = visual;
        ApplyFlashVisual(visual, effect);
        SyncPrimedTransform(state, board);
    }

    public void SyncPrimedTransform(TntPrimedState state, TetrisBoard board)
    {
        if (state == null || board == null || board.Border == null)
            return;
        if (!_visuals.TryGetValue(state.Id, out PrimedVisual visual) || visual.Transform == null)
            return;

        visual.Transform.localPosition = board.Border.GridToLocal(state.GridX, state.GridY);
        if (visual.Renderer != null)
        {
            visual.Renderer.sortingOrder = 80 + Mathf.RoundToInt(20f - state.GridY);
            if (visual.FlashOverlay != null)
                visual.FlashOverlay.sortingOrder = visual.Renderer.sortingOrder + 1;
        }
    }

    /// <summary>
    /// 每显示帧只同步下落位置；闪白仍在逻辑 tick 中推进。
    /// </summary>
    public void TickDisplayFrame(
        IReadOnlyList<TntPrimedState> primedStates,
        TetrisBoard board)
    {
        if (board == null || _visuals.Count == 0 || primedStates == null)
            return;

        for (int i = 0; i < primedStates.Count; i++)
        {
            TntPrimedState state = primedStates[i];
            if (state != null)
                SyncPrimedTransform(state, board);
        }
    }

    public void TickFlashAll(float dt, TntSpecialEffect effect)
    {
        if (effect == null || _visuals.Count == 0)
            return;

        float fps = Mathf.Max(0.1f, effect.FlashesPerSecond);
        float halfPeriod = 0.5f / fps;

        _flashIdScratch.Clear();
        foreach (var pair in _visuals)
            _flashIdScratch.Add(pair.Key);

        for (int i = 0; i < _flashIdScratch.Count; i++)
        {
            if (!_visuals.TryGetValue(_flashIdScratch[i], out PrimedVisual visual) || visual == null)
                continue;

            visual.FlashTimer += dt;
            if (visual.FlashTimer < halfPeriod)
                continue;

            int steps = 0;
            while (visual.FlashTimer >= halfPeriod && steps < 4)
            {
                visual.FlashTimer -= halfPeriod;
                visual.Bright = !visual.Bright;
                steps++;
            }

            ApplyFlashVisual(visual, effect);
        }
    }

    private static void ApplyFlashVisual(PrimedVisual visual, TntSpecialEffect effect)
    {
        if (visual == null || visual.FlashOverlay == null || effect == null)
            return;

        float alpha = visual.Bright
            ? Mathf.Clamp01(effect.BrightMultiplier - 1f)
            : 0f;
        bool show = alpha > 0.001f;
        if (visual.FlashOverlay.enabled != show)
            visual.FlashOverlay.enabled = show;
        if (show)
            visual.FlashOverlay.color = new Color(1f, 1f, 1f, alpha);
    }

    public void DestroyPrimedVisual(int primedId)
    {
        if (!_visuals.TryGetValue(primedId, out PrimedVisual visual))
            return;

        _visuals.Remove(primedId);
        if (visual != null && visual.Transform != null)
        {
            visual.Transform.gameObject.SetActive(false);
            Object.Destroy(visual.Transform.gameObject);
        }
    }

    public void PlayExplodeFeedback(TntSpecialEffect effect, ref bool playedZoom)
    {
        if (effect == null)
            return;

        effect.PlayExplodeSfx();
        if (playedZoom)
            return;

        PlayExplodeCameraZoom(effect);
        playedZoom = true;
    }

    public void SyncPrimedSfx(int aliveCount, bool force = false)
    {
        if (!force && aliveCount == _lastSyncedPrimedCount)
            return;

        _lastSyncedPrimedCount = aliveCount;
        if (aliveCount > 0)
            StartPrimedSfxIfNeeded();
        else
            StopPrimedSfx();
    }

    public void StopPrimedSfx()
    {
        if (_primedLoopSource == null)
            return;
        if (_primedLoopSource.isPlaying)
            _primedLoopSource.Stop();
        _primedLoopSource.clip = null;
        _lastSyncedPrimedCount = 0;
    }

    public void StopExplodeZoom(bool restore)
    {
        _zoomAnimId++;
        if (_host != null && _explodeZoomCo != null)
        {
            _host.StopCoroutine(_explodeZoomCo);
            _explodeZoomCo = null;
        }

        if (restore && _zoomRestStored && _zoomCamera != null)
        {
            if (_zoomCamera.orthographic)
                _zoomCamera.orthographicSize = _zoomRestOrtho;
            else
                _zoomCamera.fieldOfView = _zoomRestFov;
        }

        _zoomRestStored = false;
    }

    private SpriteRenderer CreateFlashOverlay(SpriteRenderer host)
    {
        if (host == null)
            return null;

        var go = new GameObject("TntFlashWhite");
        go.transform.SetParent(host.transform, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        var osr = go.AddComponent<SpriteRenderer>();
        osr.sprite = GetWhiteFlashSprite();
        osr.color = new Color(1f, 1f, 1f, 0f);
        osr.sortingOrder = host.sortingOrder + 1;
        osr.maskInteraction = SpriteMaskInteraction.None;
        if (host.sprite != null && osr.sprite != null)
        {
            Vector3 hostSize = host.sprite.bounds.size;
            Vector3 whiteSize = osr.sprite.bounds.size;
            if (whiteSize.x > 1e-4f && whiteSize.y > 1e-4f)
            {
                osr.transform.localScale = new Vector3(
                    hostSize.x / whiteSize.x,
                    hostSize.y / whiteSize.y,
                    1f);
            }
        }

        return osr;
    }

    private void EnsurePrimedRoot(TetrisBoard board)
    {
        if (_primedRoot != null)
            return;

        Transform parent = board != null && board.Border != null
            ? board.Border.transform
            : (_host != null ? _host.transform : null);
        if (parent == null)
            return;

        var existing = parent.Find("PrimedTntRoot");
        _primedRoot = existing != null
            ? existing
            : new GameObject("PrimedTntRoot").transform;
        _primedRoot.SetParent(parent, false);
        _primedRoot.localPosition = Vector3.zero;
        _primedRoot.localRotation = Quaternion.identity;
        _primedRoot.localScale = Vector3.one;
    }

    private void StartPrimedSfxIfNeeded()
    {
        TntSpecialEffect effect = ResolveBoundEffect();
        if (effect == null)
            return;

        EnsurePrimedLoopSource();
        if (_primedLoopSource == null)
            return;
        if (_primedLoopSource.isPlaying)
            return;

        AudioClip clip = effect.PickPrimedSfx();
        if (clip == null)
            return;

        if (clip.loadState != AudioDataLoadState.Loaded)
            clip.LoadAudioData();

        _primedLoopSource.clip = clip;
        _primedLoopSource.loop = true;
        _primedLoopSource.Play();
    }

    private TntSpecialEffect _cachedEffectForSfx;

    public void BindEffect(TntSpecialEffect effect)
    {
        if (effect != null)
            _cachedEffectForSfx = effect;
    }

    private TntSpecialEffect ResolveBoundEffect() => _cachedEffectForSfx;

    private void EnsurePrimedLoopSource()
    {
        if (_primedLoopSource != null || _host == null)
            return;

        Transform existing = _host.transform.Find("TntPrimedSfx");
        if (existing != null)
            _primedLoopSource = existing.GetComponent<AudioSource>();

        if (_primedLoopSource == null)
        {
            var go = new GameObject("TntPrimedSfx");
            go.transform.SetParent(_host.transform, false);
            _primedLoopSource = go.AddComponent<AudioSource>();
        }

        _primedLoopSource.playOnAwake = false;
        _primedLoopSource.loop = true;
        _primedLoopSource.spatialBlend = 0f;
        _primedLoopSource.volume = 1f;
    }

    private void PlayExplodeCameraZoom(TntSpecialEffect effect)
    {
        if (effect == null || _host == null)
            return;

        float zoomOut = effect.ExplodeZoomOut;
        if (zoomOut <= 0.0001f)
            return;

        Camera cam = _zoomCamera != null ? _zoomCamera : Camera.main;
        if (cam == null)
            return;
        _zoomCamera = cam;

        if (!_zoomRestStored)
        {
            _zoomRestOrtho = cam.orthographicSize;
            _zoomRestFov = cam.fieldOfView;
            _zoomRestStored = true;
        }

        if (_explodeZoomCo != null)
            _host.StopCoroutine(_explodeZoomCo);

        int id = ++_zoomAnimId;
        _explodeZoomCo = _host.StartCoroutine(ExplodeZoomRoutine(
            id,
            zoomOut,
            effect.ExplodeZoomOutSeconds,
            effect.ExplodeZoomRestoreSeconds));
    }

    private IEnumerator ExplodeZoomRoutine(
        int id,
        float zoomOut,
        float zoomOutSeconds,
        float restoreSeconds)
    {
        Camera cam = _zoomCamera;
        if (cam == null || !_zoomRestStored)
        {
            _explodeZoomCo = null;
            yield break;
        }

        float peakOrtho = _zoomRestOrtho + zoomOut;
        float peakFov = _zoomRestFov + zoomOut;
        float fromOrtho = cam.orthographicSize;
        float fromFov = cam.fieldOfView;

        float outDur = Mathf.Max(0.01f, zoomOutSeconds);
        float elapsed = 0f;
        while (elapsed < outDur)
        {
            if (id != _zoomAnimId)
                yield break;

            elapsed += Time.deltaTime;
            float w = EaseOutCubic(Mathf.Clamp01(elapsed / outDur));
            if (cam.orthographic)
                cam.orthographicSize = Mathf.Lerp(fromOrtho, peakOrtho, w);
            else
                cam.fieldOfView = Mathf.Lerp(fromFov, peakFov, w);
            yield return null;
        }

        if (id != _zoomAnimId)
            yield break;

        if (cam.orthographic)
            cam.orthographicSize = peakOrtho;
        else
            cam.fieldOfView = peakFov;

        float backDur = Mathf.Max(0.05f, restoreSeconds);
        elapsed = 0f;
        while (elapsed < backDur)
        {
            if (id != _zoomAnimId)
                yield break;

            elapsed += Time.deltaTime;
            float w = EaseInOutSmooth(Mathf.Clamp01(elapsed / backDur));
            if (cam.orthographic)
                cam.orthographicSize = Mathf.Lerp(peakOrtho, _zoomRestOrtho, w);
            else
                cam.fieldOfView = Mathf.Lerp(peakFov, _zoomRestFov, w);
            yield return null;
        }

        if (id != _zoomAnimId)
            yield break;

        if (cam.orthographic)
            cam.orthographicSize = _zoomRestOrtho;
        else
            cam.fieldOfView = _zoomRestFov;

        _zoomRestStored = false;
        _explodeZoomCo = null;
    }

    private static float EaseOutCubic(float u)
    {
        u = Mathf.Clamp01(u);
        return 1f - Mathf.Pow(1f - u, 3f);
    }

    private static float EaseInOutSmooth(float u)
    {
        u = Mathf.Clamp01(u);
        return u * u * (3f - 2f * u);
    }

    private static void FitSprite(SpriteRenderer sr, float cellSize)
    {
        if (sr == null || sr.sprite == null || cellSize <= 0.0001f)
            return;
        Vector3 size = sr.sprite.bounds.size;
        if (size.x < 0.0001f || size.y < 0.0001f)
            return;
        sr.transform.localScale = new Vector3(cellSize / size.x, cellSize / size.y, 1f);
    }

    private static Sprite GetWhiteFlashSprite()
    {
        if (_whiteFlashSprite != null)
            return _whiteFlashSprite;

        var texture = Texture2D.whiteTexture;
        _whiteFlashSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            texture.width);
        return _whiteFlashSprite;
    }
}
