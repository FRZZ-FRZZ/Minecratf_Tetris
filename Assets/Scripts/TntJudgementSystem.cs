using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// TNT 判定系统：触发监测、引信、位移碰撞、爆炸清格与连锁。
/// 不负责闪白/贴图/镜头等表现。
/// </summary>
public sealed class TntJudgementSystem
{
    private static readonly Vector2Int[] Neighbor4 =
    {
        new Vector2Int(0, 1),
        new Vector2Int(0, -1),
        new Vector2Int(1, 0),
        new Vector2Int(-1, 0),
    };

    private readonly List<TntPrimedState> _primed = new List<TntPrimedState>(8);
    private readonly List<Vector2Int> _blastOffsetScratch = new List<Vector2Int>(64);
    private readonly List<Vector2Int> _monitorActivateScratch = new List<Vector2Int>(16);
    private readonly List<Vector2Int> _chainActivateScratch = new List<Vector2Int>(16);
    private readonly HashSet<Vector2Int> _monitorClaimedScratch = new HashSet<Vector2Int>();

    private TetrisBoard _board;
    private TntSpecialEffect _effect;
    private float _monitorTimer;
    private bool _exploding;
    private bool _batchDetach;
    private int _nextPrimedId = 1;
    private int _blastScoreBlocks;
    private GameController _cachedGameController;

    public IReadOnlyList<TntPrimedState> PrimedStates => _primed;
    public bool IsExploding => _exploding;
    public int PrimedCount => _primed.Count;

    public void Bind(TetrisBoard board, TntSpecialEffect effect)
    {
        _board = board;
        if (effect != null)
            _effect = effect;
    }

    public void SimulationTick(
        float dt,
        TntAnimationSystem animation,
        out int explodedCount)
    {
        explodedCount = 0;
        if (_board == null || _effect == null || _board.Border == null || animation == null)
            return;

        TickMonitor(dt, animation);
        TickPrimedLogic(dt, animation, out explodedCount);
    }

    /// <summary>
    /// 每显示帧：支撑/重叠帧检测 + 下落物理（不依赖消行事件唤醒）。
    /// </summary>
    public void TickDisplayMotion(float dt, TntAnimationSystem animation)
    {
        if (_board == null || _effect == null || _board.Border == null || animation == null)
            return;
        if (_exploding || _primed.Count == 0)
            return;

        for (int i = _primed.Count - 1; i >= 0; i--)
        {
            TntPrimedState p = _primed[i];
            if (p == null)
            {
                _primed.RemoveAt(i);
                continue;
            }

            if (!animation.HasVisual(p.Id))
            {
                _primed.RemoveAt(i);
                continue;
            }

            TickMotion(p, dt);
        }
    }

    public void SyncIdleFromBoard(TntAnimationSystem animation)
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
            ClearAllPrimed(animation);
        else
            WakePrimedAfterBoardChange();
    }

    /// <summary>
    /// 盘面突变时立刻处理重叠（下落支撑改由每帧检测，此处不再清 Settled）。
    /// </summary>
    public void WakePrimedAfterBoardChange()
    {
        if (_board == null || _exploding || _primed.Count == 0)
            return;

        for (int i = 0; i < _primed.Count; i++)
        {
            TntPrimedState p = _primed[i];
            if (p == null)
                continue;

            if (OccupiesBlocked(p.GridX, p.GridY))
            {
                p.GridY = ResolveGroundY(p.GridX, p.GridY, p.GridY);
                p.Settled = false;
            }
        }
    }

    public void ActivateAllIdleTnt(float fuseSeconds, TntAnimationSystem animation)
    {
        if (_board == null || _effect == null || _exploding || animation == null)
            return;

        int w = _board.Width;
        int h = _board.Height;
        _monitorActivateScratch.Clear();
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_board.HasEffectTag(x, y, PieceShape.EffectTnt))
                    _monitorActivateScratch.Add(new Vector2Int(x, y));
            }
        }

        if (_monitorActivateScratch.Count == 0)
            return;

        _batchDetach = true;
        for (int i = 0; i < _monitorActivateScratch.Count; i++)
            ActivateFromBoard(
                _monitorActivateScratch[i].x,
                _monitorActivateScratch[i].y,
                fuseSeconds,
                animation,
                notify: false);
        _batchDetach = false;
        _board.FinishBatchBoardEdit();
        animation.SyncPrimedSfx(CountAlivePrimed(), force: true);
    }

    public void ActivateFromBoard(
        int x,
        int y,
        float fuseSeconds,
        TntAnimationSystem animation,
        bool notify = true)
    {
        if (_board == null || _effect == null || animation == null)
            return;
        if (!_board.HasEffectTag(x, y, PieceShape.EffectTnt))
            return;

        if (!_board.TryDetachCell(x, y, out Sprite sprite, out SpriteRenderer sr))
            return;

        TntPrimedState state = CreatePrimedState(x, y, fuseSeconds);
        _primed.Add(state);
        animation.CreatePrimedVisual(state, sprite, sr, _effect, _board);

        if (notify && !_batchDetach)
            _board.FinishBatchBoardEdit();
        if (!_batchDetach)
            animation.SyncPrimedSfx(CountAlivePrimed());
    }

    public void ClearAllPrimed(TntAnimationSystem animation)
    {
        if (animation != null)
        {
            for (int i = 0; i < _primed.Count; i++)
            {
                if (_primed[i] != null)
                    animation.DestroyPrimedVisual(_primed[i].Id);
            }

            animation.StopPrimedSfx();
            animation.SyncPrimedSfx(0, force: true);
        }

        _primed.Clear();
    }

    private void TickMonitor(float dt, TntAnimationSystem animation)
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
        _monitorActivateScratch.Clear();
        _monitorClaimedScratch.Clear();

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (!IsTriggerCell(x, y))
                    continue;
                if (!TryFindNearestAdjacentTnt(x, y, out int tx, out int ty))
                    continue;

                var cell = new Vector2Int(tx, ty);
                if (!_monitorClaimedScratch.Add(cell))
                    continue;
                _monitorActivateScratch.Add(cell);
            }
        }

        if (_monitorActivateScratch.Count == 0)
            return;

        _batchDetach = true;
        for (int i = 0; i < _monitorActivateScratch.Count; i++)
            ActivateFromBoard(
                _monitorActivateScratch[i].x,
                _monitorActivateScratch[i].y,
                _effect.TagFuseSeconds,
                animation,
                notify: false);
        _batchDetach = false;
        _board.FinishBatchBoardEdit(skipIdleFluidFullVisualRefresh: true);
        animation.SyncPrimedSfx(CountAlivePrimed());
    }

    private void TickPrimedLogic(float dt, TntAnimationSystem animation, out int explodedCount)
    {
        explodedCount = 0;
        bool anyReadyToExplode = false;

        for (int i = _primed.Count - 1; i >= 0; i--)
        {
            TntPrimedState p = _primed[i];
            if (p == null)
            {
                _primed.RemoveAt(i);
                continue;
            }

            if (!animation.HasVisual(p.Id))
            {
                _primed.RemoveAt(i);
                continue;
            }

            // 下落在 TickDisplayMotion 中按显示帧推进；此处只走引信/爆炸
            p.FuseLeft -= dt;
            if (p.FuseLeft <= 0f)
                anyReadyToExplode = true;
        }

        // 闪白跟逻辑 tick（与改显示帧推进前一致），避免按刷新率累计显得变快
        animation.TickFlashAll(dt, _effect);

        if (!anyReadyToExplode)
            return;

        int totalScoreBlocks = 0;
        bool playedZoom = false;
        GameController game = null;

        _board.BeginSilentClearBatch();
        try
        {
            while (true)
            {
                int explodeIndex = FindNextReadyExplodeIndex();
                if (explodeIndex < 0)
                    break;

                if (game == null)
                    game = ResolveGameController();

                ExplodeAt(explodeIndex, game, animation, ref playedZoom, ref totalScoreBlocks);
                explodedCount++;
            }
        }
        finally
        {
            _board.EndSilentClearBatch();
        }

        if (explodedCount <= 0)
            return;

        if (game != null && totalScoreBlocks > 0)
            game.AddClearedBlockScore(totalScoreBlocks);

        _board.FinishBatchBoardEdit(skipIdleFluidFullVisualRefresh: true);
        AchievementSystem.Instance?.NotifyTntExploded(explodedCount);
        animation.SyncPrimedSfx(CountAlivePrimed(), force: true);
    }

    private int FindNextReadyExplodeIndex()
    {
        for (int i = 0; i < _primed.Count; i++)
        {
            TntPrimedState p = _primed[i];
            if (p == null)
                continue;
            if (p.FuseLeft > 0f)
                continue;
            return i;
        }

        return -1;
    }

    private TntPrimedState CreatePrimedState(float cellX, float cellY, float fuse)
    {
        float dir = Random.value < 0.5f ? -1f : 1f;
        return new TntPrimedState
        {
            Id = _nextPrimedId++,
            GridX = cellX,
            GridY = cellY,
            VelX = dir * _effect.ActivateHorizontalSpeed,
            VelY = _effect.ActivateVerticalSpeed,
            FuseLeft = Mathf.Max(0.01f, fuse),
            Settled = false,
        };
    }

    private void ActivateOrShortenInBlast(int ox, int oy, TntBlastShape shape, TntAnimationSystem animation)
    {
        float fuse = Random.Range(_effect.ChainFuseMin, _effect.ChainFuseMax);

        int w = _board.Width;
        int h = _board.Height;
        _chainActivateScratch.Clear();

        shape.CollectMarkedOffsets(_blastOffsetScratch);
        for (int i = 0; i < _blastOffsetScratch.Count; i++)
        {
            int x = ox + _blastOffsetScratch[i].x;
            int y = oy + _blastOffsetScratch[i].y;
            if (x < 0 || x >= w || y < 0 || y >= h)
                continue;
            if (!_board.HasEffectTag(x, y, PieceShape.EffectTnt))
                continue;
            _chainActivateScratch.Add(new Vector2Int(x, y));
        }

        _batchDetach = true;
        for (int i = 0; i < _chainActivateScratch.Count; i++)
            ActivateFromBoard(
                _chainActivateScratch[i].x,
                _chainActivateScratch[i].y,
                fuse,
                animation,
                notify: false);
        _batchDetach = false;
        animation.SyncPrimedSfx(CountAlivePrimed(), force: true);

        for (int i = 0; i < _primed.Count; i++)
        {
            TntPrimedState p = _primed[i];
            if (p == null)
                continue;

            TntBlastShape.GetAnchorCell(p.GridX, p.GridY, out int px, out int py);
            if (!shape.ContainsOffset(px - ox, py - oy))
                continue;
            if (p.FuseLeft > fuse)
                p.FuseLeft = fuse;
        }
    }

    private void TickMotion(TntPrimedState p, float dt)
    {
        // —— 帧检测：重叠 / 支撑（每显示帧，不依赖 BoardChanged）——
        if (OccupiesBlocked(p.GridX, p.GridY))
        {
            p.GridY = ResolveGroundY(p.GridX, p.GridY, p.GridY);
            p.Settled = false;
        }

        bool supported = HasSupportBelow(p.GridX, p.GridY);
        if (!supported)
            p.Settled = false;
        else if (p.Settled)
            return;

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

        if (Mathf.Abs(p.VelX) < 0.02f &&
            Mathf.Abs(p.VelY) < 0.02f &&
            HasSupportBelow(p.GridX, p.GridY))
        {
            p.VelX = 0f;
            p.VelY = 0f;
            p.Settled = true;
        }
    }

    /// <summary>TNT 占格底边正下方是否有碰撞支撑（不含自身占格）。</summary>
    private bool HasSupportBelow(float gridX, float gridY)
    {
        const float eps = 1e-4f;
        int x0 = Mathf.FloorToInt(gridX + eps);
        int x1 = Mathf.FloorToInt(gridX + 1f - eps);
        int bodyBottom = Mathf.FloorToInt(gridY + eps);
        int supportY = bodyBottom - 1;
        if (supportY < 0)
            return true;

        for (int x = x0; x <= x1; x++)
        {
            if (x < 0 || x >= _board.Width || supportY >= _board.Height)
                return true;
            if (_board.BlocksCollision(x, supportY))
                return true;
        }

        return false;
    }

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

    private void ExplodeAt(
        int primedIndex,
        GameController game,
        TntAnimationSystem animation,
        ref bool playedZoom,
        ref int totalScoreBlocks)
    {
        if (primedIndex < 0 || primedIndex >= _primed.Count)
            return;

        TntPrimedState p = _primed[primedIndex];
        _primed.RemoveAt(primedIndex);

        if (p == null || _effect == null || _board == null)
            return;

        _exploding = true;
        try
        {
            TntBlastShape shape = _effect.BlastShape;
            float originY = p.GridY + _effect.BlastOriginYOffset;
            TntBlastShape.GetAnchorCell(p.GridX, originY, out int ox, out int oy);

            // 水中 TNT：无破坏、无连锁；岩浆中仍可破坏并引爆其它 TNT
            bool canBlast = !_board.OverlapsWater(p.GridX, p.GridY);

            animation.PlayExplodeFeedback(_effect, ref playedZoom);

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

                ActivateOrShortenInBlast(ox, oy, shape, animation);

                if (game != null)
                    game.ClearActiveCellsInBlast(
                        (x, y) => shape.ContainsOffset(x - ox, y - oy),
                        _effect);
            }

            totalScoreBlocks += _blastScoreBlocks;
        }
        finally
        {
            _exploding = false;
            animation.DestroyPrimedVisual(p.Id);
        }
    }

    private void ClearBlastCell(int x, int y)
    {
        if (!_board.IsOccupied(x, y))
            return;
        if (_effect != null && _effect.IsExplosionImmuneCell(_board, x, y))
            return;

        if (_board.IsPortalFill(x, y))
        {
            _board.BreakPortalRegionContaining(x, y);
            return;
        }

        if (_board.CountsForLineClear(x, y))
            _blastScoreBlocks++;

        _board.ClearCellSilent(x, y);
    }

    private bool IsTriggerCell(int x, int y) =>
        _board.HasEffectTag(x, y, _effect.FireTag) ||
        _board.HasEffectTag(x, y, _effect.RedstoneTag) ||
        _board.IsBurning(x, y);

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

    private int CountAlivePrimed() => _primed.Count;

    private GameController ResolveGameController()
    {
        if (_cachedGameController != null)
            return _cachedGameController;

        _cachedGameController = Object.FindObjectOfType<GameController>();
        return _cachedGameController;
    }
}
