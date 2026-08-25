using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// TNT 运行时：监测锁定 TNT、激活飞出、闪烁、爆炸与连锁。
/// </summary>
[AddComponentMenu("Tetris/Tnt Runtime")]
public class TntRuntime : MonoBehaviour
{
    private TetrisBoard _board;
    private TntSpecialEffect _effect;
    private float _monitorTimer;
    private readonly List<PrimedTnt> _primed = new List<PrimedTnt>();
    private Transform _primedRoot;
    private bool _exploding;
    private bool _batchDetach;
    private AudioSource _primedLoopSource;
    private Coroutine _explodeZoomCo;
    private Camera _zoomCamera;
    private float _zoomRestOrtho;
    private float _zoomRestFov;
    private bool _zoomRestStored;
    private int _zoomAnimId;
    private int _blastScoreBlocks;
    private readonly List<Vector2Int> _blastOffsetScratch = new List<Vector2Int>(64);

    private static readonly Vector2Int[] Neighbor4 =
    {
        new Vector2Int(0, 1),
        new Vector2Int(0, -1),
        new Vector2Int(1, 0),
        new Vector2Int(-1, 0),
    };

    private sealed class PrimedTnt
    {
        public Transform Transform;
        public SpriteRenderer Renderer;
        public SpriteRenderer FlashOverlay;
        public float GridX;
        public float GridY;
        public float VelX;
        public float VelY;
        public float FuseLeft;
        public float FlashTimer;
        public bool Bright;
    }

    public static TntRuntime GetOrCreate(TetrisBoard board)
    {
        if (board == null)
            return null;

        var runtime = board.GetComponent<TntRuntime>();
        if (runtime == null)
            runtime = board.gameObject.AddComponent<TntRuntime>();
        runtime._board = board;
        return runtime;
    }

    public void BindEffect(TntSpecialEffect effect)
    {
        if (effect != null)
            _effect = effect;
    }

    private void Awake()
    {
        if (_board == null)
            _board = GetComponent<TetrisBoard>();
    }

    private void Update()
    {
        if (_board == null || _effect == null || _board.Border == null)
            return;

        float dt = Time.deltaTime;
        TickMonitor(dt);
        TickPrimed(dt);
        SyncPrimedSfx();
    }

    private void OnDisable()
    {
        StopPrimedSfx();
        StopExplodeZoom(restore: true);
    }

    private void OnDestroy()
    {
        StopPrimedSfx();
        StopExplodeZoom(restore: true);
    }

    public void SyncIdleFromBoard()
    {
        if (_board == null || _exploding)
            return;

        bool anyOccupied = false;
        int w = _board.Width;
        int h = _board.Height;
        for (int x = 0; x < w && !anyOccupied; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (!_board.IsOccupied(x, y))
                    continue;
                anyOccupied = true;
                break;
            }
        }

        if (!anyOccupied && _primed.Count > 0)
            ClearAllPrimed();
        SyncPrimedSfx();
    }

    /// <summary>测试用：激活棋盘上全部闲置 TNT。</summary>
    public void ActivateAllIdleTnt(float fuseSeconds)
    {
        if (_board == null || _effect == null || _exploding)
            return;

        int w = _board.Width;
        int h = _board.Height;
        var toActivate = new List<Vector2Int>();
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_board.HasEffectTag(x, y, PieceShape.EffectTnt))
                    toActivate.Add(new Vector2Int(x, y));
            }
        }

        if (toActivate.Count == 0)
            return;

        _batchDetach = true;
        for (int i = 0; i < toActivate.Count; i++)
            ActivateFromBoard(toActivate[i].x, toActivate[i].y, fuseSeconds, notify: false);
        _batchDetach = false;
        _board.FinishBatchBoardEdit();
        SyncPrimedSfx();
    }

    private void TickMonitor(float dt)
    {
        if (_exploding)
            return;

        _monitorTimer += dt;
        float interval = Mathf.Max(0.05f, _effect.MonitorInterval);
        if (_monitorTimer < interval)
            return;
        _monitorTimer = 0f;

        int w = _board.Width;
        int h = _board.Height;
        var toActivate = new List<Vector2Int>();
        var claimed = new HashSet<Vector2Int>();

        // 以火/红石为源：每个触发源只点亮相邻最近的一颗 TNT（每颗 TNT 独立）
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (!IsTriggerCell(x, y))
                    continue;
                if (!TryFindNearestAdjacentTnt(x, y, out int tx, out int ty))
                    continue;

                var cell = new Vector2Int(tx, ty);
                if (!claimed.Add(cell))
                    continue;
                toActivate.Add(cell);
            }
        }

        if (toActivate.Count == 0)
            return;

        _batchDetach = true;
        for (int i = 0; i < toActivate.Count; i++)
            ActivateFromBoard(toActivate[i].x, toActivate[i].y, _effect.TagFuseSeconds, notify: false);
        _batchDetach = false;
        _board.FinishBatchBoardEdit();
        SyncPrimedSfx();
    }

    private bool IsTriggerCell(int x, int y) =>
        _board.HasEffectTag(x, y, _effect.FireTag) ||
        _board.HasEffectTag(x, y, _effect.RedstoneTag) ||
        _board.IsBurning(x, y);

    /// <summary>在触发源四邻中找最近的一颗 TNT；距离相同时优先更低、更左。</summary>
    private bool TryFindNearestAdjacentTnt(int x, int y, out int tx, out int ty)
    {
        tx = 0;
        ty = 0;
        bool found = false;
        int bestDist = int.MaxValue;

        for (int i = 0; i < Neighbor4.Length; i++)
        {
            int nx = x + Neighbor4[i].x;
            int ny = y + Neighbor4[i].y;
            if (!_board.HasEffectTag(nx, ny, PieceShape.EffectTnt))
                continue;

            int dist = Mathf.Abs(Neighbor4[i].x) + Mathf.Abs(Neighbor4[i].y);
            bool better = !found ||
                          dist < bestDist ||
                          (dist == bestDist && (ny < ty || (ny == ty && nx < tx)));
            if (!better)
                continue;

            found = true;
            bestDist = dist;
            tx = nx;
            ty = ny;
        }

        return found;
    }

    public void ActivateFromBoard(int x, int y, float fuseSeconds, bool notify = true)
    {
        if (_board == null || _effect == null)
            return;
        if (!_board.HasEffectTag(x, y, PieceShape.EffectTnt))
            return;

        if (!_board.TryDetachCell(x, y, out Sprite sprite, out SpriteRenderer sr))
            return;

        _primed.Add(CreatePrimed(x, y, sprite, sr, fuseSeconds));
        if (notify && !_batchDetach)
            _board.FinishBatchBoardEdit();
        if (!_batchDetach)
            SyncPrimedSfx();
    }

    private void ActivateOrShortenInBlast(int ox, int oy, TntBlastShape shape)
    {
        float fuse = Random.Range(_effect.ChainFuseMin, _effect.ChainFuseMax);

        int w = _board.Width;
        int h = _board.Height;
        var toActivate = new List<Vector2Int>();

        shape.CollectMarkedOffsets(_blastOffsetScratch);
        for (int i = 0; i < _blastOffsetScratch.Count; i++)
        {
            int x = ox + _blastOffsetScratch[i].x;
            int y = oy + _blastOffsetScratch[i].y;
            if (x < 0 || x >= w || y < 0 || y >= h)
                continue;
            if (!_board.HasEffectTag(x, y, PieceShape.EffectTnt))
                continue;
            toActivate.Add(new Vector2Int(x, y));
        }

        _batchDetach = true;
        for (int i = 0; i < toActivate.Count; i++)
            ActivateFromBoard(toActivate[i].x, toActivate[i].y, fuse, notify: false);
        _batchDetach = false;
        SyncPrimedSfx();

        for (int i = 0; i < _primed.Count; i++)
        {
            PrimedTnt p = _primed[i];
            if (p == null)
                continue;

            TntBlastShape.GetAnchorCell(p.GridX, p.GridY, out int px, out int py);
            if (!shape.ContainsOffset(px - ox, py - oy))
                continue;
            if (p.FuseLeft > fuse)
                p.FuseLeft = fuse;
        }
    }

    private PrimedTnt CreatePrimed(
        float cellX,
        float cellY,
        Sprite sprite,
        SpriteRenderer existing,
        float fuse)
    {
        EnsurePrimedRoot();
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
        if (_board.Border != null)
            FitSprite(sr, _board.Border.CellSize);

        SpriteRenderer flashOverlay = CreateFlashOverlay(sr);

        float dir = Random.value < 0.5f ? -1f : 1f;
        var primed = new PrimedTnt
        {
            Transform = sr.transform,
            Renderer = sr,
            FlashOverlay = flashOverlay,
            GridX = cellX,
            GridY = cellY,
            VelX = dir * _effect.ActivateHorizontalSpeed,
            VelY = _effect.ActivateVerticalSpeed,
            FuseLeft = Mathf.Max(0.01f, fuse),
            FlashTimer = 0f,
            Bright = false,
        };

        ApplyFlashVisual(primed);
        ApplyPrimedTransform(primed);
        return primed;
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
        // 子物体用宿主贴图本地尺寸铺满，避免再乘一层格子缩放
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

    private void TickPrimed(float dt)
    {
        // 先统一推进；爆炸会改列表（连锁激活 / BoardChanged 清盘），不能边遍历边按旧 index 爆炸
        for (int i = _primed.Count - 1; i >= 0; i--)
        {
            PrimedTnt p = _primed[i];
            if (p == null || p.Transform == null)
            {
                _primed.RemoveAt(i);
                continue;
            }

            TickFlash(p, dt);
            TickMotion(p, dt);
            p.FuseLeft -= dt;
        }

        // 反复找出引信已尽的一颗并爆炸，直到本帧没有可爆的
        while (true)
        {
            int explodeIndex = -1;
            for (int i = 0; i < _primed.Count; i++)
            {
                PrimedTnt p = _primed[i];
                if (p == null || p.Transform == null)
                    continue;
                if (p.FuseLeft > 0f)
                    continue;
                explodeIndex = i;
                break;
            }

            if (explodeIndex < 0)
                break;

            ExplodeAt(explodeIndex);
        }
    }

    private void TickFlash(PrimedTnt p, float dt)
    {
        float fps = Mathf.Max(0.1f, _effect.FlashesPerSecond);
        float halfPeriod = 0.5f / fps;
        p.FlashTimer += dt;
        if (p.FlashTimer < halfPeriod)
            return;

        p.FlashTimer -= halfPeriod;
        p.Bright = !p.Bright;
        ApplyFlashVisual(p);
    }

    /// <summary>原贴图始终保持正常亮度；亮相叠白色闪白，不压暗。</summary>
    private void ApplyFlashVisual(PrimedTnt p)
    {
        if (p.Renderer != null)
            p.Renderer.color = Color.white;

        if (p.FlashOverlay == null)
            return;

        float alpha = 0f;
        if (p.Bright)
            alpha = Mathf.Clamp01((_effect.BrightMultiplier - 1f)); // 100% → alpha 1
        p.FlashOverlay.color = new Color(1f, 1f, 1f, alpha);
        p.FlashOverlay.enabled = alpha > 0.001f;
        p.FlashOverlay.sortingOrder = p.Renderer != null ? p.Renderer.sortingOrder + 1 : 81;
    }

    private void TickMotion(PrimedTnt p, float dt)
    {
        // 冲量快速衰减，只造成短暂弹跳/挪动，不是持续 4 格/秒飞行
        float drag = Mathf.Max(0f, _effect.ImpulseDrag);
        if (drag > 0f)
        {
            float damp = Mathf.Exp(-drag * dt);
            p.VelX *= damp;
            if (p.VelY > 0f)
                p.VelY *= damp;
        }

        if (Mathf.Abs(p.VelX) < 0.02f)
            p.VelX = 0f;

        p.VelY -= _effect.Gravity * dt;

        float tryX = p.GridX + p.VelX * dt;
        if (OccupiesBlocked(tryX, p.GridY))
            p.VelX = 0f;
        else
            p.GridX = tryX;

        float tryY = p.GridY + p.VelY * dt;
        if (OccupiesBlocked(p.GridX, tryY))
        {
            if (p.VelY < 0f)
            {
                // 落到固体顶面：实体 AABB 为 [gx,gx+1]×[gy,gy+1]，顶面即整数格
                p.GridY = ResolveGroundY(p.GridX, p.GridY, tryY);
                p.VelX = 0f;
            }
            else if (p.VelY > 0f)
            {
                p.GridY = ResolveCeilingY(p.GridX, p.GridY, tryY);
            }

            p.VelY = 0f;
        }
        else
        {
            p.GridY = tryY;
        }

        p.GridX = Mathf.Clamp(p.GridX, 0f, Mathf.Max(0f, _board.Width - 1));
        p.GridY = Mathf.Clamp(p.GridY, 0f, Mathf.Max(0f, _board.Height - 1));
        ApplyPrimedTransform(p);
    }

    /// <summary>
    /// 激活 TNT 按 1×1 格 AABB 占位（与格子贴图对齐），重叠任意固体或越界即阻挡。
    /// 避免只用 RoundToInt 单点采样导致半格嵌入邻块。
    /// </summary>
    private bool OccupiesBlocked(float gridX, float gridY)
    {
        const float eps = 1e-4f;
        int x0 = Mathf.FloorToInt(gridX + eps);
        int x1 = Mathf.FloorToInt(gridX + 1f - eps);
        int y0 = Mathf.FloorToInt(gridY + eps);
        int y1 = Mathf.FloorToInt(gridY + 1f - eps);

        for (int x = x0; x <= x1; x++)
        {
            for (int y = y0; y <= y1; y++)
            {
                if (x < 0 || x >= _board.Width || y < 0 || y >= _board.Height)
                    return true;
                if (_board.BlocksCollision(x, y))
                    return true;
            }
        }

        return false;
    }

    private float ResolveGroundY(float gridX, float fromY, float tryY)
    {
        // 从尝试位置向上推到不嵌入的最高合法整数格面
        float y = Mathf.Max(0f, Mathf.Floor(tryY + 1e-4f));
        if (y < fromY)
            y = Mathf.Floor(fromY + 1e-4f);

        int guard = 0;
        while (OccupiesBlocked(gridX, y) && y < _board.Height && guard++ < 32)
            y += 1f;

        return Mathf.Clamp(y, 0f, Mathf.Max(0f, _board.Height - 1));
    }

    private float ResolveCeilingY(float gridX, float fromY, float tryY)
    {
        float y = Mathf.Min(fromY, Mathf.Ceil(tryY + 1e-4f) - 1e-4f);
        int guard = 0;
        while (OccupiesBlocked(gridX, y) && y > 0f && guard++ < 32)
            y -= 1f;
        return Mathf.Max(0f, y);
    }

    private void ExplodeAt(int primedIndex)
    {
        if (primedIndex < 0 || primedIndex >= _primed.Count)
            return;

        PrimedTnt p = _primed[primedIndex];
        _primed.RemoveAt(primedIndex);

        if (p == null || _effect == null || _board == null)
            return;

        _exploding = true;
        try
        {
            TntBlastShape shape = _effect.BlastShape;
            // 爆炸中心用当前所在整格（含下落落地后），不是激活时的旧位置
            float originY = p.GridY + _effect.BlastOriginYOffset;
            TntBlastShape.GetAnchorCell(p.GridX, originY, out int ox, out int oy);

            // 仅在爆炸瞬间判定：浸没在水/熔岩中则不破坏方块、不连锁引爆其它 TNT
            bool canBlast = !_board.OverlapsFluid(p.GridX, p.GridY);

            _effect.PlayExplodeSfx();
            PlayExplodeCameraZoom();

            _blastScoreBlocks = 0;
            shape.CollectMarkedOffsets(_blastOffsetScratch);
            int w = _board.Width;
            int h = _board.Height;

            if (canBlast)
            {
                for (int i = 0; i < _blastOffsetScratch.Count; i++)
                {
                    int x = ox + _blastOffsetScratch[i].x;
                    int y = oy + _blastOffsetScratch[i].y;
                    if (x < 0 || x >= w || y < 0 || y >= h)
                        continue;
                    if (_board.HasEffectTag(x, y, PieceShape.EffectTnt))
                        continue;
                    ClearBlastCell(x, y);
                }

                ActivateOrShortenInBlast(ox, oy, shape);

                GameController game = Object.FindObjectOfType<GameController>();
                if (game != null)
                {
                    game.ClearActiveCellsInBlast((x, y) => shape.ContainsOffset(x - ox, y - oy));
                    if (_blastScoreBlocks > 0)
                        game.AddClearedBlockScore(_blastScoreBlocks);
                }
            }

            _board.FinishBatchBoardEdit();
            AchievementSystem.Instance?.NotifyTntExploded();
        }
        finally
        {
            _exploding = false;
            if (p.Transform != null)
                Destroy(p.Transform.gameObject);
            SyncPrimedSfx();
        }
    }

    /// <summary>炸掉一格占用（跳过免疫库；传送门仅清爆炸范围内的格，不计分）。</summary>
    private void ClearBlastCell(int x, int y)
    {
        if (!_board.IsOccupied(x, y))
            return;
        if (_effect != null && _effect.IsExplosionImmuneCell(_board, x, y))
            return;

        if (_board.IsPortalFill(x, y))
        {
            // 爆炸范围内命中 → 打碎该连通门整片；范围外其它门不动
            _board.BreakPortalRegionContaining(x, y);
            return;
        }

        // 与消行一致：火焰不计
        if (_board.CountsForLineClear(x, y))
            _blastScoreBlocks++;

        _board.ClearCellSilent(x, y);
    }

    private void ApplyPrimedTransform(PrimedTnt p)
    {
        if (p.Transform == null || _board.Border == null)
            return;
        p.Transform.localPosition = _board.Border.GridToLocal(p.GridX, p.GridY);
        if (p.Renderer != null)
        {
            p.Renderer.sortingOrder = 80 + Mathf.RoundToInt(20f - p.GridY);
            if (p.FlashOverlay != null)
                p.FlashOverlay.sortingOrder = p.Renderer.sortingOrder + 1;
        }
    }

    private void EnsurePrimedRoot()
    {
        if (_primedRoot != null)
            return;
        Transform parent = _board != null && _board.Border != null
            ? _board.Border.transform
            : transform;
        var existing = parent.Find("PrimedTntRoot");
        _primedRoot = existing != null
            ? existing
            : new GameObject("PrimedTntRoot").transform;
        _primedRoot.SetParent(parent, false);
        _primedRoot.localPosition = Vector3.zero;
        _primedRoot.localRotation = Quaternion.identity;
        _primedRoot.localScale = Vector3.one;
    }

    private void ClearAllPrimed()
    {
        for (int i = 0; i < _primed.Count; i++)
        {
            if (_primed[i] != null && _primed[i].Transform != null)
                Destroy(_primed[i].Transform.gameObject);
        }

        _primed.Clear();
        StopPrimedSfx();
    }

    private int CountAlivePrimed()
    {
        int n = 0;
        for (int i = 0; i < _primed.Count; i++)
        {
            if (_primed[i] != null && _primed[i].Transform != null)
                n++;
        }

        return n;
    }

    /// <summary>有激活 TNT 时循环播放；全部消失时立刻停。</summary>
    private void SyncPrimedSfx()
    {
        if (CountAlivePrimed() > 0)
            StartPrimedSfxIfNeeded();
        else
            StopPrimedSfx();
    }

    private void StartPrimedSfxIfNeeded()
    {
        if (_effect == null)
            return;

        EnsurePrimedLoopSource();
        if (_primedLoopSource == null)
            return;
        if (_primedLoopSource.isPlaying)
            return;

        AudioClip clip = _effect.PickPrimedSfx();
        if (clip == null)
            return;

        if (clip.loadState != AudioDataLoadState.Loaded)
            clip.LoadAudioData();

        _primedLoopSource.clip = clip;
        _primedLoopSource.loop = true;
        _primedLoopSource.Play();
    }

    private void StopPrimedSfx()
    {
        if (_primedLoopSource == null)
            return;
        if (_primedLoopSource.isPlaying)
            _primedLoopSource.Stop();
        _primedLoopSource.clip = null;
    }

    /// <summary>爆炸：快速曲线拉远，再缓慢曲线复原。</summary>
    private void PlayExplodeCameraZoom()
    {
        if (_effect == null)
            return;

        float zoomOut = _effect.ExplodeZoomOut;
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
            StopCoroutine(_explodeZoomCo);

        int id = ++_zoomAnimId;
        _explodeZoomCo = StartCoroutine(ExplodeZoomRoutine(
            id,
            zoomOut,
            _effect.ExplodeZoomOutSeconds,
            _effect.ExplodeZoomRestoreSeconds));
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

        // 快速拉远：EaseOutCubic（起速快，末端减速到峰值）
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

        // 缓慢复原：EaseInOutSmooth（更匀、更长）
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

    private void StopExplodeZoom(bool restore)
    {
        _zoomAnimId++;
        if (_explodeZoomCo != null)
        {
            StopCoroutine(_explodeZoomCo);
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

    private void EnsurePrimedLoopSource()
    {
        if (_primedLoopSource != null)
            return;

        Transform existing = transform.Find("TntPrimedSfx");
        if (existing != null)
            _primedLoopSource = existing.GetComponent<AudioSource>();

        if (_primedLoopSource == null)
        {
            var go = new GameObject("TntPrimedSfx");
            go.transform.SetParent(transform, false);
            _primedLoopSource = go.AddComponent<AudioSource>();
        }

        _primedLoopSource.playOnAwake = false;
        _primedLoopSource.loop = true;
        _primedLoopSource.spatialBlend = 0f;
        _primedLoopSource.volume = 1f;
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

    private static Sprite _whiteFlashSprite;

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
