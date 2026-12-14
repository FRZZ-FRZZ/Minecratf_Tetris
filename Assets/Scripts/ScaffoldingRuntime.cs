using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 脚手架运行时：左右与下方均无支撑时同帧脱离并下落；硬降时可立刻落地。
/// </summary>
[AddComponentMenu("Tetris/Scaffolding Runtime")]
public class ScaffoldingRuntime : MonoBehaviour
{
    private TetrisBoard _board;
    private ScaffoldingSpecialEffect _effect;
    private Transform _fallingRoot;
    private readonly List<FallingScaffolding> _falling = new List<FallingScaffolding>(32);
    private readonly List<Vector2Int> _scanScratch = new List<Vector2Int>(32);
    private readonly Dictionary<int, int> _columnNextFree = new Dictionary<int, int>(16);
    private bool _suppressScan;
    private bool _scanQueued;

    private sealed class FallingScaffolding
    {
        public int X;
        public float GridY;
        public int LandY;
        public TetrisBoard.DetachedBoardCell Data;
        public SpriteRenderer Renderer;
    }

    public bool IsFalling => _falling.Count > 0;

    public static ScaffoldingRuntime GetOrCreate(TetrisBoard board)
    {
        if (board == null)
            return null;

        var runtime = board.GetComponent<ScaffoldingRuntime>();
        if (runtime == null)
            runtime = board.gameObject.AddComponent<ScaffoldingRuntime>();
        runtime._board = board;
        return runtime;
    }

    public static ScaffoldingRuntime Find(TetrisBoard board)
    {
        if (board == null)
            return null;
        return board.GetComponent<ScaffoldingRuntime>();
    }

    public void BindEffect(ScaffoldingSpecialEffect effect)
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

        for (int i = 0; i < _falling.Count; i++)
            ApplyTransform(_falling[i]);

        if (!detachedAny)
            return;

        _suppressScan = true;
        _board.FinishBatchBoardEdit();
        _suppressScan = false;
    }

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

            PlaceAllFallingSilent();
            changed = true;

            if (ClearLinesAfterSettled())
                continue;
        }

        if (!changed)
            return;

        NotifyBoardAfterEdit();
    }

    private void DetachAllWillFall(ref bool changed)
    {
        if (_board == null || _effect == null || _board.Border == null)
            return;

        string tag = _effect.ScaffoldingTag;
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
            _falling.Add(new FallingScaffolding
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
            FallingScaffolding piece = _falling[i];
            if (piece == null)
                continue;

            int landY = ResolveLandY(piece);
            piece.GridY = landY;
            if (!_board.TryPlaceDetachedCell(piece.X, landY, piece.Data, piece.Renderer))
                DestroyFallingVisual(piece);
        }

        _falling.Clear();
    }

    private void TickFalling(float dt)
    {
        if (_falling.Count == 0 || _effect == null)
            return;

        AssignLandTargets();
        float speed = _effect.FallCellsPerSecond;
        bool anyAlive = false;
        bool anyMoving = false;

        for (int i = 0; i < _falling.Count; i++)
        {
            FallingScaffolding piece = _falling[i];
            if (piece == null)
                continue;

            anyAlive = true;
            int landY = piece.LandY;
            piece.GridY -= speed * dt;
            if (piece.GridY <= landY)
                piece.GridY = landY;
            else
                anyMoving = true;

            ApplyTransform(piece);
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
            FallingScaffolding piece = _falling[i];
            if (piece == null)
                continue;

            int landY = ResolveLandY(piece);
            piece.GridY = landY;
            ApplyTransform(piece);
            if (!_board.TryPlaceDetachedCell(piece.X, landY, piece.Data, piece.Renderer))
                DestroyFallingVisual(piece);
        }

        _falling.Clear();

        ClearLinesAfterSettled();
        NotifyBoardAfterEdit();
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
        if (cleared > 0)
            AchievementSystem.Instance?.NotifyScaffoldingCollapseLineCleared();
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
    /// 会下落：正下方无方块、左右均无方块；盘底视为有支撑；下方脚手架链式悬空也会下落。
    /// </summary>
    private bool WillFall(int x, int y, string tag)
    {
        if (_board == null || !_board.HasEffectTag(x, y, tag))
            return false;
        // 硫吞噬后仍 retain 脚手架标签，不可当作悬空脚手架下落
        if (_board.IsSulfurAlreadyDevouredCell(x, y))
            return false;

        return !_board.IsScaffoldingStable(x, y, tag);
    }

    private void AssignLandTargets()
    {
        if (_board == null || _falling.Count == 0)
            return;

        _columnNextFree.Clear();

        var order = new List<FallingScaffolding>(_falling);
        order.Sort((a, b) =>
        {
            int cy = a.GridY.CompareTo(b.GridY);
            return cy != 0 ? cy : a.X.CompareTo(b.X);
        });

        for (int i = 0; i < order.Count; i++)
        {
            FallingScaffolding piece = order[i];
            if (piece == null)
                continue;

            int fromY = Mathf.Max(0, Mathf.CeilToInt(piece.GridY - 0.0001f));
            int landY = _board.FindFallLandY(piece.X, fromY);

            if (_columnNextFree.TryGetValue(piece.X, out int reserved))
                landY = Mathf.Max(landY, reserved);

            while (landY < _board.Height &&
                   _board.IsOccupied(piece.X, landY) &&
                   !_board.IsFire(piece.X, landY))
                landY++;

            if (landY >= _board.Height)
                landY = Mathf.Max(0, _board.Height - 1);

            piece.LandY = landY;
            _columnNextFree[piece.X] = landY + 1;
        }
    }

    private int ResolveLandY(FallingScaffolding piece)
    {
        if (piece == null || _board == null)
            return 0;

        int landY = piece.LandY;
        if (landY < 0)
            landY = 0;

        while (landY < _board.Height &&
               _board.IsOccupied(piece.X, landY) &&
               !_board.IsFire(piece.X, landY))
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
            var go = new GameObject("FallingScaffolding");
            go.transform.SetParent(_fallingRoot, false);
            sr = go.AddComponent<SpriteRenderer>();
            if (data.BaseSprite != null)
                sr.sprite = data.BaseSprite;
        }
        else
        {
            sr.transform.SetParent(_fallingRoot, false);
            sr.gameObject.name = "FallingScaffolding";
        }

        TetrisBoard.StripBurnOverlayFromRenderer(sr);
        sr.enabled = true;
        sr.sortingOrder = 70;
        sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        if (_board.Border != null)
            TetrisBoard.FitToCell(sr, _board.Border.CellSize);
        return sr;
    }

    private void ApplyTransform(FallingScaffolding piece)
    {
        if (piece?.Renderer == null || _board?.Border == null)
            return;

        piece.Renderer.transform.localPosition =
            _board.Border.GridToLocal(piece.X, piece.GridY);
        piece.Renderer.sortingOrder = 70;
    }

    private static void DestroyFallingVisual(FallingScaffolding piece)
    {
        if (piece?.Renderer != null)
            Object.Destroy(piece.Renderer.gameObject);
    }

    private void EnsureFallingRoot()
    {
        if (_fallingRoot != null)
            return;

        Transform parent = _board != null && _board.Border != null
            ? _board.Border.transform
            : transform;
        var existing = parent.Find("FallingScaffolding");
        _fallingRoot = existing != null
            ? existing
            : new GameObject("FallingScaffolding").transform;
        _fallingRoot.SetParent(parent, false);
        _fallingRoot.localPosition = Vector3.zero;
        _fallingRoot.localRotation = Quaternion.identity;
        _fallingRoot.localScale = Vector3.one;
    }
}
