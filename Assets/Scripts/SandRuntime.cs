using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 沙子运行时：悬空沙格同帧一并脱离并并行下落动画；硬降时可立刻落地。
/// 扫描推迟到 LateUpdate，确保锁定后的消行先于沙子脱离。
/// </summary>
[AddComponentMenu("Tetris/Sand Runtime")]
public class SandRuntime : MonoBehaviour
{
    private TetrisBoard _board;
    private SandSpecialEffect _effect;
    private string _boundSandTag;
    private float _boundFallSpeed = 12f;
    private Transform _fallingRoot;
    private readonly List<FallingSand> _falling = new List<FallingSand>(32);
    private readonly List<Vector2Int> _scanScratch = new List<Vector2Int>(32);
    private readonly Dictionary<int, int> _columnNextFree = new Dictionary<int, int>(16);
    private bool _suppressScan;
    private bool _scanQueued;

    private sealed class FallingSand
    {
        public int X;
        public float GridY;
        public int LandY;
        public TetrisBoard.DetachedBoardCell Data;
        public SpriteRenderer Renderer;
    }

    /// <summary>是否有沙子正在下落动画中。</summary>
    public bool IsFalling => _falling.Count > 0;

    public static SandRuntime GetOrCreate(TetrisBoard board)
    {
        if (board == null)
            return null;

        var runtime = board.GetComponent<SandRuntime>();
        if (runtime == null)
            runtime = board.gameObject.AddComponent<SandRuntime>();
        runtime._board = board;
        return runtime;
    }

    public static SandRuntime Find(TetrisBoard board)
    {
        if (board == null)
            return null;
        return board.GetComponent<SandRuntime>();
    }

    public void BindEffect(SandSpecialEffect effect)
    {
        if (effect != null)
            _effect = effect;
    }

    /// <summary>无独立沙子效果时（如仙人掌底部），直接绑定沙子标签与下落速度。</summary>
    public void BindSandParams(string sandTag, float fallCellsPerSecond)
    {
        if (!string.IsNullOrWhiteSpace(sandTag))
            _boundSandTag = sandTag.Trim();
        _boundFallSpeed = Mathf.Max(0.1f, fallCellsPerSecond);
    }

    private bool HasSandBinding =>
        _effect != null || !string.IsNullOrEmpty(_boundSandTag);

    private string ResolvedSandTag =>
        _effect != null ? _effect.SandTag : _boundSandTag;

    private float ResolvedFallSpeed =>
        _effect != null ? _effect.FallCellsPerSecond : _boundFallSpeed;

    private void Awake()
    {
        if (_board == null)
            _board = GetComponent<TetrisBoard>();
    }

    private void Update()
    {
        if (_board == null || !HasSandBinding || _board.Border == null)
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

    /// <summary>排队扫描（LateUpdate 执行，避免抢在锁定消行之前脱离沙子）。</summary>
    public void ScanAndStartFalling()
    {
        if (_suppressScan || _board == null || !HasSandBinding)
            return;
        _scanQueued = true;
    }

    private void ExecuteScanAndStartFalling()
    {
        if (_suppressScan || _board == null || !HasSandBinding || _board.Border == null)
            return;

        bool detachedAny = false;
        DetachAllWillFall(ref detachedAny);
        AssignLandTargets();

        for (int i = 0; i < _falling.Count; i++)
            ApplyTransform(_falling[i]);

        if (!detachedAny)
            return;

        _suppressScan = true;
        _board.FinishBatchBoardEdit();
        _suppressScan = false;
    }

    /// <summary>
    /// 立刻将下落中的沙子（及连带悬空沙）全部落地写回棋盘，不播放剩余动画。
    /// 供硬降：先稳定沙子并消行，再结算硬降形状。
    /// </summary>
    public void InstantSettleAll()
    {
        if (_board == null || !HasSandBinding)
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

            PlaceAllFallingSilent();
            changed = true;

            // 落地后可能成行；消行后再检查是否还有悬空沙
            if (ClearLinesAfterSandSettled())
                continue;
        }

        if (!changed)
            return;

        NotifyBoardAfterSandEdit();
    }

    private void DetachAllWillFall(ref bool changed)
    {
        if (_board == null || !HasSandBinding || _board.Border == null)
            return;

        string tag = ResolvedSandTag;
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
            _falling.Add(new FallingSand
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
        _falling.Sort((a, b) =>
        {
            int cy = a.GridY.CompareTo(b.GridY);
            return cy != 0 ? cy : a.X.CompareTo(b.X);
        });

        for (int i = 0; i < _falling.Count; i++)
        {
            FallingSand sand = _falling[i];
            if (sand == null)
                continue;

            int landY = ResolveLandY(sand);
            sand.GridY = landY;
            if (!_board.TryPlaceDetachedCell(sand.X, landY, sand.Data, sand.Renderer))
                DestroyFallingVisual(sand);
        }

        _falling.Clear();
    }

    private void TickFalling(float dt)
    {
        if (_falling.Count == 0 || !HasSandBinding)
            return;

        AssignLandTargets();
        float speed = ResolvedFallSpeed;
        bool anyAlive = false;
        bool anyMoving = false;

        for (int i = 0; i < _falling.Count; i++)
        {
            FallingSand sand = _falling[i];
            if (sand == null)
                continue;

            anyAlive = true;
            int landY = sand.LandY;
            sand.GridY -= speed * dt;
            if (sand.GridY <= landY)
                sand.GridY = landY;
            else
                anyMoving = true;

            ApplyTransform(sand);
        }

        if (!anyAlive)
        {
            _falling.Clear();
            return;
        }

        if (!anyMoving)
            SettleAllReached();
    }

    private void SettleAllReached()
    {
        if (_falling.Count == 0 || _board == null)
            return;

        _falling.Sort((a, b) =>
        {
            int cy = a.LandY.CompareTo(b.LandY);
            return cy != 0 ? cy : a.X.CompareTo(b.X);
        });

        for (int i = 0; i < _falling.Count; i++)
        {
            FallingSand sand = _falling[i];
            if (sand == null)
                continue;

            int landY = ResolveLandY(sand);
            sand.GridY = landY;
            ApplyTransform(sand);
            if (!_board.TryPlaceDetachedCell(sand.X, landY, sand.Data, sand.Renderer))
                DestroyFallingVisual(sand);
        }

        _falling.Clear();

        ClearLinesAfterSandSettled();
        NotifyBoardAfterSandEdit();
        ScanAndStartFalling();
    }

    /// <summary>沙子写回后尝试消行；返回是否消掉了行。</summary>
    private bool ClearLinesAfterSandSettled()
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
        if (cleared > 0)
            AchievementSystem.Instance?.NotifySandFallLineCleared();
        return cleared > 0;
    }

    private void NotifyBoardAfterSandEdit()
    {
        if (_board == null)
            return;

        _suppressScan = true;
        _board.FinishBatchBoardEdit();
        _suppressScan = false;
    }

    /// <summary>
    /// 会下落：正下方为空/火焰/未吞噬硫格，或下方是同样会下落的沙子；
    /// 盘底 / 非沙占用（固体/玻璃/树叶等）为稳固支撑；火焰与未吞噬硫格不算支撑（落入硫格并吞噬）。
    /// </summary>
    private bool WillFall(int x, int y, string tag)
    {
        if (_board == null || !_board.HasEffectTag(x, y, tag))
            return false;
        // 硫吞噬后仍 retain 沙子标签，不可当作沙子下落
        if (_board.IsSulfurAlreadyDevouredCell(x, y))
            return false;

        int belowY = y - 1;
        if (belowY < 0)
            return false;

        // 与活动块锁定一致：未吞噬硫格可被覆盖，不托住沙子
        if (_board.IsDevourableSulfurLandingCell(x, belowY))
            return true;

        if (!_board.IsSandSupportCell(x, belowY))
            return true;

        if (_board.HasEffectTag(x, belowY, tag))
            return WillFall(x, belowY, tag);

        return false;
    }

    private void AssignLandTargets()
    {
        if (_board == null || _falling.Count == 0)
            return;

        _columnNextFree.Clear();

        // 每列仅最高的一粒可落入未吞噬硫格；其余粒不沉入硫，叠在硫/已占格上方。
        var sulfurSinkByColumn = new Dictionary<int, FallingSand>(16);
        for (int i = 0; i < _falling.Count; i++)
        {
            FallingSand sand = _falling[i];
            if (sand == null || !WouldLandOnDevourableSulfur(sand))
                continue;

            if (!sulfurSinkByColumn.TryGetValue(sand.X, out FallingSand current) ||
                sand.GridY > current.GridY)
                sulfurSinkByColumn[sand.X] = sand;
        }

        // 先安置各列「进硫」粒，预留下方占用
        foreach (KeyValuePair<int, FallingSand> pair in sulfurSinkByColumn)
        {
            FallingSand sand = pair.Value;
            int fromY = Mathf.Max(0, Mathf.CeilToInt(sand.GridY - 0.0001f));
            int landY = _board.FindFallLandY(sand.X, fromY);
            landY = SinkLandYIntoDevourableSulfur(sand.X, landY);

            if (landY >= _board.Height)
                landY = Mathf.Max(0, _board.Height - 1);

            sand.LandY = landY;
            _columnNextFree[sand.X] = landY + 1;
        }

        // 其余粒自下而上叠落，不再沉入硫
        var order = new List<FallingSand>(_falling.Count);
        for (int i = 0; i < _falling.Count; i++)
        {
            FallingSand sand = _falling[i];
            if (sand == null)
                continue;
            if (sulfurSinkByColumn.TryGetValue(sand.X, out FallingSand sinker) &&
                ReferenceEquals(sinker, sand))
                continue;
            order.Add(sand);
        }

        order.Sort((a, b) =>
        {
            int cy = a.GridY.CompareTo(b.GridY);
            return cy != 0 ? cy : a.X.CompareTo(b.X);
        });

        for (int i = 0; i < order.Count; i++)
        {
            FallingSand sand = order[i];
            int fromY = Mathf.Max(0, Mathf.CeilToInt(sand.GridY - 0.0001f));
            int landY = _board.FindFallLandY(sand.X, fromY);
            // 非进硫粒：停在硫上方，不调用 Sink

            if (_columnNextFree.TryGetValue(sand.X, out int reserved))
                landY = Mathf.Max(landY, reserved);

            while (landY < _board.Height &&
                   ((_board.IsOccupied(sand.X, landY) &&
                     !_board.IsFire(sand.X, landY)) ||
                    _board.IsDevourableSulfurLandingCell(sand.X, landY)))
                landY++;

            if (landY >= _board.Height)
                landY = Mathf.Max(0, _board.Height - 1);

            sand.LandY = landY;
            _columnNextFree[sand.X] = landY + 1;
        }
    }

    /// <summary>若按现行 FindFall+沉硫，该粒会落在未吞噬硫格上。</summary>
    private bool WouldLandOnDevourableSulfur(FallingSand sand)
    {
        if (sand == null || _board == null)
            return false;

        int fromY = Mathf.Max(0, Mathf.CeilToInt(sand.GridY - 0.0001f));
        int landY = _board.FindFallLandY(sand.X, fromY);
        landY = SinkLandYIntoDevourableSulfur(sand.X, landY);
        return _board.IsDevourableSulfurLandingCell(sand.X, landY);
    }

    private int ResolveLandY(FallingSand sand)
    {
        if (sand == null || _board == null)
            return 0;

        int landY = sand.LandY;
        if (landY < 0)
            landY = 0;

        // LandY 已在 AssignLandTargets 定案：仅进硫粒的 LandY 落在未吞噬硫格上。
        bool allowSulfur = _board.IsDevourableSulfurLandingCell(sand.X, landY);
        while (landY < _board.Height)
        {
            bool onSulfur = _board.IsDevourableSulfurLandingCell(sand.X, landY);
            if (!allowSulfur && onSulfur)
            {
                landY++;
                continue;
            }

            if (_board.IsOccupied(sand.X, landY) &&
                !_board.IsFire(sand.X, landY) &&
                !onSulfur)
            {
                landY++;
                continue;
            }

            break;
        }

        if (landY >= _board.Height)
            landY = Mathf.Max(0, _board.Height - 1);

        return landY;
    }

    /// <summary>
    /// FindFallLandY 把未吞噬硫格当支撑停在其上方；沙子应像活动块锁定一样落入该硫格。
    /// </summary>
    private int SinkLandYIntoDevourableSulfur(int x, int landY)
    {
        if (_board == null || landY <= 0)
            return landY;

        int belowY = landY - 1;
        if (_board.IsDevourableSulfurLandingCell(x, belowY))
            return belowY;

        return landY;
    }

    private SpriteRenderer PrepareFallingRenderer(
        SpriteRenderer sr,
        TetrisBoard.DetachedBoardCell data)
    {
        EnsureFallingRoot();
        if (sr == null)
        {
            var go = new GameObject("FallingSand");
            go.transform.SetParent(_fallingRoot, false);
            sr = go.AddComponent<SpriteRenderer>();
            if (data.BaseSprite != null)
                sr.sprite = data.BaseSprite;
        }
        else
        {
            sr.transform.SetParent(_fallingRoot, false);
            sr.gameObject.name = "FallingSand";
        }

        sr.enabled = true;
        sr.sortingOrder = 70;
        sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        if (_board.Border != null)
            TetrisBoard.FitToCell(sr, _board.Border.CellSize);
        return sr;
    }

    private void ApplyTransform(FallingSand sand)
    {
        if (sand?.Renderer == null || _board?.Border == null)
            return;

        sand.Renderer.transform.localPosition =
            _board.Border.GridToLocal(sand.X, sand.GridY);
        sand.Renderer.sortingOrder = 70;
    }

    private static void DestroyFallingVisual(FallingSand sand)
    {
        if (sand?.Renderer != null)
            Object.Destroy(sand.Renderer.gameObject);
    }

    private void EnsureFallingRoot()
    {
        if (_fallingRoot != null)
            return;

        Transform parent = _board != null && _board.Border != null
            ? _board.Border.transform
            : transform;
        var existing = parent.Find("FallingSand");
        _fallingRoot = existing != null
            ? existing
            : new GameObject("FallingSand").transform;
        _fallingRoot.SetParent(parent, false);
        _fallingRoot.localPosition = Vector3.zero;
        _fallingRoot.localRotation = Quaternion.identity;
        _fallingRoot.localScale = Vector3.one;
    }
}
