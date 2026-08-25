using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 流体竖直下落纯视觉：逻辑格即时更新，临时液块自源格插值到目标格。
/// </summary>
[DisallowMultipleComponent]
public class FluidFallVisualCoordinator : MonoBehaviour
{
    [Header("下落动画")]
    [ChineseLabel("每格下落时长")]
    [SerializeField, Min(0.01f)] private float fallDurationPerCell = 0.16f;

    [ChineseLabel("下落曲线")]
    [SerializeField] private AnimationCurve fallCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    private TetrisBoard _board;
    private readonly List<FallEntry> _activeFalls = new List<FallEntry>(16);

    private struct FallEntry
    {
        public FluidKind Kind;
        public int ToX;
        public int ToY;
        public byte Amount;
        public GameObject Blob;
    }

    public void Bind(TetrisBoard board) => _board = board;

    /// <summary>飞向 (x,y) 且尚未落地的液量；仅用于横流互斥，不再从渲染液量中扣除。</summary>
    public int GetHiddenFallAmount(FluidKind kind, int x, int y)
    {
        int sum = 0;
        for (int i = 0; i < _activeFalls.Count; i++)
        {
            FallEntry entry = _activeFalls[i];
            if (entry.Kind == kind && entry.ToX == x && entry.ToY == y)
                sum += entry.Amount;
        }

        return sum;
    }

    public bool HasIncomingFallTarget(FluidKind kind, int x, int y) =>
        GetHiddenFallAmount(kind, x, y) > 0;

    public bool HasActiveFalls(FluidKind kind)
    {
        for (int i = 0; i < _activeFalls.Count; i++)
        {
            if (_activeFalls[i].Kind == kind)
                return true;
        }

        return false;
    }

    public bool HasAnyActiveFalls() => _activeFalls.Count > 0;

    public void BeginFall(
        FluidKind kind,
        int fromX,
        int fromY,
        int toX,
        int toY,
        byte amount,
        Color tint)
    {
        if (_board == null || amount == 0 || fromX != toX || fromY <= toY)
            return;

        // 逻辑液量已在 Transfer 中入账；目标格始终刷新，避免 hidden 扣光视觉液量导致渲染器反复销毁（闪烁）
        RefreshCell(kind, toX, toY);

        GameObject blob = CreateFallBlob(kind, fromX, fromY, amount, tint);
        if (blob == null)
        {
            RefreshCell(kind, toX, toY);
            return;
        }

        var entry = new FallEntry
        {
            Kind = kind,
            ToX = toX,
            ToY = toY,
            Amount = amount,
            Blob = blob,
        };
        _activeFalls.Add(entry);
        StartCoroutine(FallRoutine(entry, fromX, fromY, toX, toY));
    }

    public void CompleteAllImmediately()
    {
        StopAllCoroutines();

        for (int i = 0; i < _activeFalls.Count; i++)
        {
            FallEntry entry = _activeFalls[i];
            if (entry.Blob != null)
                Destroy(entry.Blob);
        }

        _activeFalls.Clear();
    }

    private IEnumerator FallRoutine(FallEntry entry, int fromX, int fromY, int toX, int toY)
    {
        TetrisBoardBorder border = _board != null ? _board.Border : null;
        if (border == null || entry.Blob == null)
        {
            FinishFall(entry);
            yield break;
        }

        Vector3 fromLocal = border.CellToLocal(fromX, fromY);
        Vector3 toLocal = border.CellToLocal(toX, toY);
        Transform blobTransform = entry.Blob.transform;
        blobTransform.localPosition = fromLocal;

        int cellDelta = fromY - toY;
        float duration = Mathf.Max(0.01f, fallDurationPerCell) * Mathf.Max(1, cellDelta);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (entry.Blob == null)
            {
                FinishFall(entry);
                yield break;
            }

            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float w = fallCurve != null && fallCurve.length > 0
                ? Mathf.Clamp01(fallCurve.Evaluate(t))
                : t;
            blobTransform.localPosition = Vector3.Lerp(fromLocal, toLocal, w);
            yield return null;
        }

        if (entry.Blob != null)
            blobTransform.localPosition = toLocal;

        FinishFall(entry);
    }

    private void FinishFall(FallEntry entry)
    {
        for (int i = _activeFalls.Count - 1; i >= 0; i--)
        {
            if (_activeFalls[i].Blob != entry.Blob)
                continue;

            _activeFalls.RemoveAt(i);
            break;
        }

        if (entry.Blob != null)
            Destroy(entry.Blob);

        RefreshCell(entry.Kind, entry.ToX, entry.ToY);
    }

    private GameObject CreateFallBlob(FluidKind kind, int cellX, int cellY, byte amount, Color tint)
    {
        if (_board == null || _board.Border == null)
            return null;

        Transform root = _board.GetFluidCellsRoot(kind);
        if (root == null)
            return null;

        float cellSize = _board.Border.CellSize;
        if (cellSize <= 0.0001f)
            return null;

        float fill01 = QuantizeFallFill01(amount);
        if (fill01 <= 0.0001f)
            return null;

        var go = new GameObject("FluidFallBlob");
        go.transform.SetParent(root, false);
        go.transform.localPosition = _board.Border.CellToLocal(cellX, cellY);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = kind == FluidKind.Water ? 65 - cellY : 66 - cellY;

        if (!TryApplyBlobVisual(kind, sr, tint, fill01, cellSize, cellX, cellY))
        {
            Destroy(go);
            return null;
        }

        return go;
    }

    private bool TryApplyBlobVisual(
        FluidKind kind,
        SpriteRenderer sr,
        Color tint,
        float fill01,
        float cellSize,
        int cellX,
        int cellY)
    {
        TetrisBoardBorder border = _board.Border;

        if (kind == FluidKind.Water)
        {
            WaterSpecialEffect effect = _board.GetWaterEffect();
            if (effect == null ||
                !effect.TryGetUnderlayAnimation(
                    out Sprite[] frames,
                    out float fps,
                    out Sprite maskSprite,
                    out _))
                return false;

            if (frames == null || frames.Length == 0)
                return false;

            MaskedSpriteCellVisual.Apply(
                sr,
                null,
                maskSprite,
                frames,
                fps,
                cellSize,
                cellX,
                cellY,
                border,
                effect.UseGrayscaleTint,
                tint);
            WaterLiquidVisual.EnsureFillDriver(sr, cellSize, fill01, border, _board, cellX, cellY, kind);
            WaterLiquidVisual.ApplyLiquidFillClip(sr, cellSize, fill01, null);
            return true;
        }

        LavaSpecialEffect lavaEffect = _board.GetLavaEffect();
        if (lavaEffect == null ||
            !lavaEffect.TryGetFluidAnimation(
                out Sprite[] lavaFrames,
                out float lavaFps,
                out Sprite lavaMask,
                out _))
            return false;

        if (lavaFrames == null || lavaFrames.Length == 0)
            return false;

        MaskedSpriteCellVisual.Apply(
            sr,
            null,
            lavaMask,
            lavaFrames,
            lavaFps,
            cellSize,
            cellX,
            cellY,
            border,
            lavaEffect.UseGrayscaleTint,
            tint);
        WaterLiquidVisual.EnsureFillDriver(sr, cellSize, fill01, border, _board, cellX, cellY, kind);
        WaterLiquidVisual.ApplyLiquidFillClip(sr, cellSize, fill01, null);
        return true;
    }

    private void RefreshCell(FluidKind kind, int x, int y)
    {
        if (_board == null)
            return;

        if (kind == FluidKind.Water)
            _board.RefreshLiquidCellVisual(x, y);
        else
            _board.RefreshFluidCellVisual(kind, x, y);
    }

    /// <summary>下落液块按 1/4、1/2、3/4、满格档位显示，更像整块落下。</summary>
    private static float QuantizeFallFill01(byte amount)
    {
        float fill01 = amount / (float)FluidConstants.MaxAmount;
        if (fill01 >= 0.96f)
            return 1f;
        if (fill01 >= 0.72f)
            return 0.75f;
        if (fill01 >= 0.46f)
            return 0.5f;
        if (fill01 >= 0.22f)
            return 0.25f;
        return fill01;
    }
}
