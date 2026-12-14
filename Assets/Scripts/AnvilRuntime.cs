using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 铁砧运行时：悬空或下方有可砸穿方块时脱离下落；路径上清除非铁砧/非基岩；
/// 硬降锁定时可整列砸穿并立刻落到列底。
/// </summary>
[AddComponentMenu("Tetris/Anvil Runtime")]
public class AnvilRuntime : MonoBehaviour
{
    private TetrisBoard _board;
    private AnvilSpecialEffect _effect;
    private Transform _fallingRoot;
    private readonly List<FallingAnvil> _falling = new List<FallingAnvil>(32);
    private readonly List<Vector2Int> _scanScratch = new List<Vector2Int>(32);
    private readonly Dictionary<int, int> _columnNextFree = new Dictionary<int, int>(16);
    private bool _suppressScan;
    private bool _scanQueued;
    private bool _smashSessionActive;
    private int _smashSessionClearCount;
    private bool _smashSessionLandedOnIndestructible;

    private sealed class FallingAnvil
    {
        public int X;
        public float GridY;
        public int LandY;
        public TetrisBoard.DetachedBoardCell Data;
        public SpriteRenderer Renderer;
    }

    public bool IsFalling => _falling.Count > 0;

    public static AnvilRuntime GetOrCreate(TetrisBoard board)
    {
        if (board == null)
            return null;

        var runtime = board.GetComponent<AnvilRuntime>();
        if (runtime == null)
            runtime = board.gameObject.AddComponent<AnvilRuntime>();
        runtime._board = board;
        return runtime;
    }

    public static AnvilRuntime Find(TetrisBoard board)
    {
        if (board == null)
            return null;
        return board.GetComponent<AnvilRuntime>();
    }

    public void BindEffect(AnvilSpecialEffect effect)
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

        if (_falling.Count > 0)
            TickFalling(Time.deltaTime);
    }

    private void LateUpdate()
    {
        if (GameplayClock.Instance != null && GameplayClock.Instance.IsDriving)
            return;

        PostBoardTick();
    }

    public void PostBoardTick()
    {
        if (!_scanQueued || _suppressScan)
            return;

        _scanQueued = false;
        ExecuteScanAndStartFalling();
    }

    public void ScanAndStartFalling()
    {
        if (_suppressScan || _board == null || _effect == null)
            return;
        _scanQueued = true;
    }

    private void ExecuteScanAndStartFalling()
    {
        if (_suppressScan || _board == null || _effect == null || _board.Border == null)
            return;

        bool detachedAny = false;
        DetachAllWillFall(ref detachedAny);
        AssignLandTargets();
        ClearSmashPathsForFalling();

        for (int i = 0; i < _falling.Count; i++)
            ApplyTransform(_falling[i]);

        if (!detachedAny)
            return;

        _suppressScan = true;
        _board.FinishBatchBoardEdit();
        _suppressScan = false;
    }

    /// <summary>立刻落地写回（硬降其它块前先稳定铁砧）。</summary>
    public void InstantSettleAll()
    {
        if (_board == null || _effect == null)
            return;

        _scanQueued = false;
        bool changed = false;
        int guard = 0;
        while (guard++ < 256)
        {
            if (_falling.Count == 0)
                DetachAllWillFall(ref changed);

            if (_falling.Count == 0)
                break;

            AssignLandTargets();
            ClearSmashPathsForFalling();
            PlaceAllFallingSilent();
            changed = true;

            if (ClearLinesAfterSettled())
                continue;
        }

        EndSmashSessionAndNotify();

        if (!changed)
            return;

        NotifyBoardAfterEdit();
    }

    /// <summary>
    /// 硬降锁定铁砧：清除所占各列可砸穿方块，该列全部铁砧叠落到列底。
    /// </summary>
    public void ApplyHardDropColumnSmash(PieceShape lockedShape, int originX, int originY)
    {
        if (_board == null || _effect == null || lockedShape == null || _board.Border == null)
            return;
        if (!AnvilSpecialEffect.IsAnvilShape(lockedShape))
            return;

        string tag = _effect.AnvilTag;
        if (string.IsNullOrEmpty(tag))
            return;

        var columns = new HashSet<int>();
        lockedShape.EnsureCells();
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!lockedShape.GetCell(lx, ly))
                    continue;
                columns.Add(originX + lx);
            }
        }

        if (columns.Count == 0)
            return;

        BeginSmashSession();
        bool changed = false;
        foreach (int x in columns)
        {
            if (SmashColumnToBottom(x, tag))
                changed = true;
        }

        EndSmashSessionAndNotify();

        if (!changed)
            return;

        _suppressScan = true;
        if (ClearLinesAfterSettled())
        {
            // 消行后可能还有悬空铁砧
        }

        _board.FinishBatchBoardEdit();
        _suppressScan = false;
        ScanAndStartFalling();
    }

    private bool SmashColumnToBottom(int x, string tag)
    {
        if (_board == null || !_board.IsInside(x, 0))
            return false;

        int h = _board.Height;
        var anvils = new List<TetrisBoard.DetachedBoardCell>(8);
        var renderers = new List<SpriteRenderer>(8);
        bool changed = false;

        // 从上往下：可破坏则清除；遇到基岩/屏障则停在其上方，不再处理更低格
        int landBase = 0;
        for (int y = h - 1; y >= 0; y--)
        {
            if (IsIndestructibleSupport(x, y))
            {
                landBase = y + 1;
                break;
            }

            if (_board.HasEffectTag(x, y, tag))
            {
                if (_board.TryDetachCellFull(x, y, out TetrisBoard.DetachedBoardCell data, out SpriteRenderer sr))
                {
                    // 自上而下收集，插入头部，使下方铁砧先落地叠放
                    anvils.Insert(0, data);
                    renderers.Insert(0, PrepareFallingRenderer(sr, data));
                    changed = true;
                }

                continue;
            }

            if (CanSmashCell(x, y, tag))
            {
                SmashClearCell(x, y);
                changed = true;
            }
        }

        if (anvils.Count == 0)
            return changed;

        int placeY = Mathf.Clamp(landBase, 0, h);
        for (int i = 0; i < anvils.Count; i++)
        {
            while (placeY < h && IsUnsmashableSupport(x, placeY, tag))
                placeY++;

            if (placeY >= h)
            {
                DestroyFallingVisual(renderers[i]);
                continue;
            }

            if (_board.IsFire(x, placeY) ||
                (_board.GetCellKind(x, placeY) != BoardCellKind.Empty && CanSmashCell(x, placeY, tag)))
                SmashClearCell(x, placeY);

            if (!_board.TryPlaceDetachedCell(x, placeY, anvils[i], renderers[i]))
                DestroyFallingVisual(renderers[i]);
            else
                NoteLandedOnIndestructible(x, placeY);

            placeY++;
            changed = true;
        }

        return changed;
    }

    private void DetachAllWillFall(ref bool changed)
    {
        if (_board == null || _effect == null || _board.Border == null)
            return;

        string tag = _effect.AnvilTag;
        if (string.IsNullOrEmpty(tag))
            return;

        _scanScratch.Clear();
        int w = _board.Width;
        int h = _board.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!WillFall(x, y, tag))
                    continue;
                _scanScratch.Add(new Vector2Int(x, y));
            }
        }

        if (_scanScratch.Count == 0)
            return;

        BeginSmashSession();

        _scanScratch.Sort((a, b) =>
        {
            int cy = a.y.CompareTo(b.y);
            return cy != 0 ? cy : a.x.CompareTo(b.x);
        });

        EnsureFallingRoot();
        for (int i = 0; i < _scanScratch.Count; i++)
        {
            Vector2Int cell = _scanScratch[i];
            if (!_board.TryDetachCellFull(
                    cell.x,
                    cell.y,
                    out TetrisBoard.DetachedBoardCell data,
                    out SpriteRenderer sr))
                continue;

            sr = PrepareFallingRenderer(sr, data);
            _falling.Add(new FallingAnvil
            {
                X = cell.x,
                GridY = cell.y,
                LandY = cell.y,
                Data = data,
                Renderer = sr,
            });
            changed = true;
        }
    }

    private void PlaceAllFallingSilent()
    {
        if (_falling.Count == 0 || _board == null)
            return;

        AssignLandTargets();
        ClearSmashPathsForFalling();
        _falling.Sort((a, b) =>
        {
            int cy = a.GridY.CompareTo(b.GridY);
            return cy != 0 ? cy : a.X.CompareTo(b.X);
        });

        for (int i = 0; i < _falling.Count; i++)
        {
            FallingAnvil anvil = _falling[i];
            if (anvil == null)
                continue;

            int landY = ResolveLandY(anvil);
            anvil.GridY = landY;
            if (!_board.TryPlaceDetachedCell(anvil.X, landY, anvil.Data, anvil.Renderer))
                DestroyFallingVisual(anvil);
            else
                NoteLandedOnIndestructible(anvil.X, landY);
        }

        _falling.Clear();
    }

    private void TickFalling(float dt)
    {
        if (_falling.Count == 0 || _effect == null)
            return;

        AssignLandTargets();
        ClearSmashPathsForFalling();
        float speed = _effect.FallCellsPerSecond;
        bool anyAlive = false;
        bool anyMoving = false;

        for (int i = 0; i < _falling.Count; i++)
        {
            FallingAnvil anvil = _falling[i];
            if (anvil == null)
                continue;

            anyAlive = true;
            int landY = anvil.LandY;
            anvil.GridY -= speed * dt;
            if (anvil.GridY <= landY)
                anvil.GridY = landY;
            else
                anyMoving = true;

            ApplyTransform(anvil);
        }

        if (!anyAlive)
        {
            _falling.Clear();
            EndSmashSessionAndNotify();
            return;
        }

        if (!anyMoving)
            SettleAllReached();
    }

    private void SettleAllReached()
    {
        if (_falling.Count == 0 || _board == null)
            return;

        AssignLandTargets();
        ClearSmashPathsForFalling();

        _falling.Sort((a, b) =>
        {
            int cy = a.LandY.CompareTo(b.LandY);
            return cy != 0 ? cy : a.X.CompareTo(b.X);
        });

        for (int i = 0; i < _falling.Count; i++)
        {
            FallingAnvil anvil = _falling[i];
            if (anvil == null)
                continue;

            int landY = ResolveLandY(anvil);
            anvil.GridY = landY;
            ApplyTransform(anvil);
            if (!_board.TryPlaceDetachedCell(anvil.X, landY, anvil.Data, anvil.Renderer))
                DestroyFallingVisual(anvil);
            else
                NoteLandedOnIndestructible(anvil.X, landY);
        }

        _falling.Clear();
        ClearLinesAfterSettled();
        NotifyBoardAfterEdit();
        EndSmashSessionAndNotify();
        ScanAndStartFalling();
    }

    private bool ClearLinesAfterSettled()
    {
        if (_board == null)
            return false;

        _suppressScan = true;
        int cleared = 0;
        GameController game = Object.FindObjectOfType<GameController>();
        if (game != null)
            cleared = game.ClearFullLinesWithRewards();
        else
        {
            cleared = _board.ClearFullLines(out bool clearedUniqueRow);
            if (clearedUniqueRow)
                AchievementSystem.Instance?.NotifyUniqueLineCleared();
        }
        _suppressScan = false;
        return cleared > 0;
    }

    private void NotifyBoardAfterEdit()
    {
        if (_board == null)
            return;

        _suppressScan = true;
        _board.FinishBatchBoardEdit();
        _suppressScan = false;
    }

    /// <summary>
    /// 会下落：下方不是稳固支撑（盘底 / 不会再落的铁砧 / 基岩 / 屏障），
    /// 或下方是可砸穿方块 / 空格 / 火焰 / 会一并下落的铁砧。
    /// </summary>
    private bool WillFall(int x, int y, string tag)
    {
        if (_board == null || !_board.HasEffectTag(x, y, tag))
            return false;

        int belowY = y - 1;
        if (belowY < 0)
            return false;

        if (IsIndestructibleSupport(x, belowY))
            return false;

        if (_board.HasEffectTag(x, belowY, tag))
            return WillFall(x, belowY, tag);

        // 空、火、或任意非铁砧占用 → 下落（下落时砸穿）
        return true;
    }

    private void AssignLandTargets()
    {
        if (_board == null || _falling.Count == 0 || _effect == null)
            return;

        string tag = _effect.AnvilTag;
        _columnNextFree.Clear();

        var order = new List<FallingAnvil>(_falling.Count);
        for (int i = 0; i < _falling.Count; i++)
        {
            if (_falling[i] != null)
                order.Add(_falling[i]);
        }

        order.Sort((a, b) =>
        {
            int cy = a.GridY.CompareTo(b.GridY);
            return cy != 0 ? cy : a.X.CompareTo(b.X);
        });

        for (int i = 0; i < order.Count; i++)
        {
            FallingAnvil anvil = order[i];
            int fromY = Mathf.Max(0, Mathf.CeilToInt(anvil.GridY - 0.0001f));
            int landY = FindAnvilLandY(anvil.X, fromY, tag);

            if (_columnNextFree.TryGetValue(anvil.X, out int reserved))
                landY = Mathf.Max(landY, reserved);

            while (landY < _board.Height && IsBlockedForLanding(anvil.X, landY, tag))
                landY++;

            if (landY >= _board.Height)
                landY = Mathf.Max(0, _board.Height - 1);

            anvil.LandY = landY;
            _columnNextFree[anvil.X] = landY + 1;
        }
    }

    /// <summary>
    /// 从 startY 向下找落点：可砸穿则继续下探；正下方是基岩/屏障/稳固铁砧则停在上方。
    /// </summary>
    private int FindAnvilLandY(int x, int startY, string tag)
    {
        if (_board == null || !_board.IsInside(x, 0))
            return 0;

        int y = Mathf.Clamp(startY, 0, _board.Height - 1);
        while (y > 0)
        {
            int below = y - 1;
            if (IsIndestructibleSupport(x, below))
                return y;

            if (_board.HasEffectTag(x, below, tag))
            {
                if (WillFall(x, below, tag))
                {
                    y--;
                    continue;
                }

                return y;
            }

            y--;
        }

        return 0;
    }

    private bool IsBlockedForLanding(int x, int y, string tag)
    {
        if (_board == null || !_board.IsInside(x, y))
            return true;

        if (IsIndestructibleSupport(x, y) || _board.HasEffectTag(x, y, tag))
            return true;

        // 可砸穿格会在落地前清掉，不算最终阻挡
        if (CanSmashCell(x, y, tag))
            return false;

        if (_board.GetCellKind(x, y) == BoardCellKind.Empty || _board.IsFire(x, y))
            return false;

        return _board.IsOccupied(x, y);
    }

    private void ClearSmashPathsForFalling()
    {
        if (_board == null || _effect == null || _falling.Count == 0)
            return;

        string tag = _effect.AnvilTag;
        for (int i = 0; i < _falling.Count; i++)
        {
            FallingAnvil anvil = _falling[i];
            if (anvil == null)
                continue;

            int fromY = Mathf.Max(0, Mathf.CeilToInt(anvil.GridY - 0.0001f));
            int landY = anvil.LandY;
            ClearSmashablesTopDown(anvil.X, fromY, landY, tag);
        }
    }

    /// <summary>从上往下清除路径上可破坏格；碰到基岩/屏障则停止（不碰坚固块及其下方）。</summary>
    private void ClearSmashablesTopDown(int x, int fromY, int landY, string tag)
    {
        if (_board == null)
            return;

        int hi = Mathf.Max(fromY, landY);
        int lo = Mathf.Min(fromY, landY);
        for (int y = hi; y >= lo; y--)
        {
            if (IsIndestructibleSupport(x, y))
                break;

            if (!CanSmashCell(x, y, tag))
                continue;

            SmashClearCell(x, y);
        }
    }

    private void SmashClearCell(int x, int y)
    {
        if (_board == null)
            return;

        _board.ClearCellSilent(x, y);
        if (_smashSessionActive)
            _smashSessionClearCount++;
    }

    private void BeginSmashSession()
    {
        if (_smashSessionActive)
            return;

        _smashSessionActive = true;
        _smashSessionClearCount = 0;
        _smashSessionLandedOnIndestructible = false;
    }

    private void EndSmashSessionAndNotify()
    {
        if (!_smashSessionActive)
            return;

        int cleared = _smashSessionClearCount;
        bool landedOnIndestructible = _smashSessionLandedOnIndestructible;
        _smashSessionActive = false;
        _smashSessionClearCount = 0;
        _smashSessionLandedOnIndestructible = false;

        if (cleared > 0)
            AchievementSystem.Instance?.NotifyAnvilSmashFall(cleared);
        if (landedOnIndestructible)
            AchievementSystem.Instance?.NotifyAnvilLandedOnIndestructible();
    }

    private void NoteLandedOnIndestructible(int x, int landY)
    {
        if (_board == null || landY <= 0)
            return;
        if (!IsIndestructibleSupport(x, landY - 1))
            return;

        if (_smashSessionActive)
            _smashSessionLandedOnIndestructible = true;
        else
            AchievementSystem.Instance?.NotifyAnvilLandedOnIndestructible();
    }

    /// <summary>场上已落地、正压在基岩/屏障上的铁砧（软降锁定等）。</summary>
    public void NotifyRestingAnvilsOnIndestructible()
    {
        if (_board == null || _effect == null || _board.Border == null)
            return;

        string tag = _effect.AnvilTag;
        if (string.IsNullOrEmpty(tag))
            return;

        int w = _board.Width;
        int h = _board.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!_board.HasEffectTag(x, y, tag))
                    continue;
                if (y <= 0 || !IsIndestructibleSupport(x, y - 1))
                    continue;
                if (WillFall(x, y, tag))
                    continue;

                AchievementSystem.Instance?.NotifyAnvilLandedOnIndestructible();
                return;
            }
        }
    }

    private bool CanSmashCell(int x, int y, string tag)
    {
        if (_board == null || !_board.IsInside(x, y))
            return false;
        if (_board.GetCellKind(x, y) == BoardCellKind.Empty)
            return false;
        if (IsIndestructibleSupport(x, y))
            return false;
        if (HasIndestructibleSupportAbove(x, y))
            return false;
        if (_board.HasEffectTag(x, y, tag))
            return false;
        return true;
    }

    private bool IsUnsmashableSupport(int x, int y, string tag)
    {
        if (_board == null || !_board.IsInside(x, y))
            return false;
        return IsIndestructibleSupport(x, y) || _board.HasEffectTag(x, y, tag);
    }

    private bool IsIndestructibleSupport(int x, int y) =>
        _board != null && _board.IsAnvilIndestructibleSupport(x, y);

    private bool HasIndestructibleSupportAbove(int x, int y)
    {
        if (_board == null)
            return false;

        int h = _board.Height;
        for (int ay = y + 1; ay < h; ay++)
        {
            if (IsIndestructibleSupport(x, ay))
                return true;
        }

        return false;
    }

    private int ResolveLandY(FallingAnvil anvil)
    {
        if (anvil == null || _board == null || _effect == null)
            return 0;

        string tag = _effect.AnvilTag;
        int landY = anvil.LandY;
        if (landY < 0)
            landY = 0;

        while (landY < _board.Height && IsBlockedForLanding(anvil.X, landY, tag))
            landY++;

        if (landY >= _board.Height)
            landY = Mathf.Max(0, _board.Height - 1);

        return landY;
    }

    private SpriteRenderer PrepareFallingRenderer(
        SpriteRenderer sr,
        TetrisBoard.DetachedBoardCell data)
    {
        EnsureFallingRoot();
        if (sr == null)
        {
            var go = new GameObject("FallingAnvil");
            go.transform.SetParent(_fallingRoot, false);
            sr = go.AddComponent<SpriteRenderer>();
            if (data.BaseSprite != null)
                sr.sprite = data.BaseSprite;
        }
        else
        {
            sr.transform.SetParent(_fallingRoot, false);
            sr.gameObject.name = "FallingAnvil";
        }

        sr.enabled = true;
        sr.sortingOrder = 72;
        sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        if (_board.Border != null)
            TetrisBoard.FitToCell(sr, _board.Border.CellSize);
        return sr;
    }

    private void ApplyTransform(FallingAnvil anvil)
    {
        if (anvil == null || anvil.Renderer == null || _board == null || _board.Border == null)
            return;

        Vector3 local = _board.Border.GridToLocal(anvil.X, anvil.GridY);
        anvil.Renderer.transform.localPosition = local;
    }

    private void DestroyFallingVisual(FallingAnvil anvil)
    {
        if (anvil == null)
            return;
        DestroyFallingVisual(anvil.Renderer);
        anvil.Renderer = null;
    }

    private static void DestroyFallingVisual(SpriteRenderer sr)
    {
        if (sr == null)
            return;
        Object.Destroy(sr.gameObject);
    }

    private void EnsureFallingRoot()
    {
        if (_fallingRoot != null || _board == null)
            return;

        Transform parent = _board.Border != null ? _board.Border.transform : _board.transform;
        var existing = parent.Find("FallingAnvils");
        _fallingRoot = existing != null
            ? existing
            : new GameObject("FallingAnvils").transform;
        _fallingRoot.SetParent(parent, false);
        _fallingRoot.localPosition = Vector3.zero;
        _fallingRoot.localRotation = Quaternion.identity;
        _fallingRoot.localScale = Vector3.one;
    }
}
