using UnityEngine;

/// <summary>流体格渲染（水柱连续液面、熔岩单格 fill）及水-火交互。</summary>
public partial class TetrisBoard
{
    public byte GetFluidVisualDisplayAmount(FluidKind kind, int x, int y) =>
        GetFluidAmount(kind, x, y);

    public float GetWaterColumnVisualFill01(int x, int y) =>
        FluidWaterColumnVisual.GetFill01(this, x, y);

    public void RefreshFluidCellVisual(FluidKind kind, int x, int y)
    {
        if (kind == FluidKind.Water)
        {
            RefreshLiquidCellVisual(x, y);
            return;
        }

        if (!IsInside(x, y) || boardBorder == null)
            return;

        if (IsWaterCapableOccupiedCell(x, y))
        {
            ClearFluidSilent(kind, x, y);
            return;
        }

        SpriteRenderer[,] renderers = GetFluidRendererArray(kind);
        byte amount = GetFluidVisualDisplayAmount(kind, x, y);
        if (renderers == null || amount < FluidConstants.MinAmount)
        {
            if (renderers != null && renderers[x, y] != null)
            {
                Destroy(renderers[x, y].gameObject);
                renderers[x, y] = null;
            }

            return;
        }

        if (_lavaEffect == null)
            return;

        EnsureLavaRoot();
        Color tint = ResolveLavaTint(x, y);
        float fill01 = amount / (float)FluidConstants.MaxAmount;
        Vector3 cellLocal = boardBorder.CellToLocal(x, y);
        int order = 64 - y;

        renderers[x, y] = LavaLiquidVisual.ApplyOrUpdate(
            _lavaRoot,
            cellLocal,
            order,
            _lavaEffect,
            tint,
            fill01,
            boardBorder,
            x,
            y,
            boardBorder.CellSize,
            renderers[x, y],
            this);
    }

    public void AdoptFluidCellRenderer(FluidKind kind, int x, int y, SpriteRenderer adoptVisual)
    {
        if (!IsInside(x, y) || adoptVisual == null || boardBorder == null)
            return;

        if (kind == FluidKind.Water)
            EnsureLiquidRoot();
        else
            EnsureLavaRoot();

        Transform fluidRoot = kind == FluidKind.Water ? _liquidRoot : _lavaRoot;
        SpriteRenderer[,] renderers = GetFluidRendererArray(kind);
        if (renderers == null)
            return;

        if (renderers[x, y] != null && renderers[x, y] != adoptVisual)
            Destroy(renderers[x, y].gameObject);

        string prefix = kind == FluidKind.Water
            ? WaterLiquidVisual.LiquidRootPrefix
            : LavaLiquidVisual.LiquidRootPrefix;
        adoptVisual.gameObject.name = $"{prefix}_{x}_{y}";
        adoptVisual.transform.SetParent(fluidRoot, false);
        adoptVisual.transform.localPosition = boardBorder.CellToLocal(x, y);
        adoptVisual.sortingOrder = kind == FluidKind.Water && IsLeafCell(x, y) ? 63 - y : 64 - y;
        adoptVisual.enabled = true;
        renderers[x, y] = adoptVisual;

        byte amount = GetFluidAmount(kind, x, y);
        if (amount < FluidConstants.MinAmount)
            return;

        float fill01 = kind == FluidKind.Water
            ? GetWaterColumnVisualFill01(x, y)
            : amount / (float)FluidConstants.MaxAmount;
        float cellSize = boardBorder.CellSize;

        if (WaterLiquidVisual.HasLiquidVisual(adoptVisual))
        {
            MaskedSpriteCellVisual.RefreshSorting(adoptVisual);
            WaterLiquidVisual.EnsureFillDriver(
                adoptVisual,
                cellSize,
                fill01,
                boardBorder,
                this,
                x,
                y,
                kind);
            WaterLiquidVisual.ApplyLiquidFillClip(adoptVisual, cellSize, fill01, boardBorder);
            return;
        }

        RefreshFluidCellVisual(kind, x, y);
    }

    public void RefreshAllFluidVisuals(FluidKind kind)
    {
        if (kind == FluidKind.Water)
        {
            RefreshAllLiquidVisuals();
            return;
        }

        if (!_initialized || boardBorder == null)
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
                RefreshFluidCellVisual(kind, x, y);
        }
    }

    public void ClearLiquidSilent(int x, int y)
    {
        if (!IsInside(x, y))
            return;

        bool hadPool = _liquidAmount != null &&
                       _liquidAmount[x, y] >= WaterRuntime.MinLiquid;

        if (_liquidAmount != null)
            _liquidAmount[x, y] = 0;

        if (_leafFillProgress != null)
            _leafFillProgress[x, y] = 0;

        if (_liquidRenderers != null && _liquidRenderers[x, y] != null)
        {
            GameObject go = _liquidRenderers[x, y].gameObject;
            go.SetActive(false);
            Destroy(go);
            _liquidRenderers[x, y] = null;
        }

        if (_waterUnderlayTints != null &&
            (_containsWater == null || !_containsWater[x, y]))
        {
            _waterUnderlayTints[x, y] = default;
        }

        SyncLeafCombustibleFlag(x, y);

        if (hadPool)
            FluidRuntime.Find(this)?.EnqueueFluidColumnAbove(FluidKind.Water, x, y);
    }

    public void RefreshLiquidCellVisual(int x, int y)
    {
        if (!IsInside(x, y) || _liquidAmount == null || _liquidRenderers == null || boardBorder == null)
            return;

        int segmentBottom;
        int segmentTop;

        if (IsWaterContainingCell(x, y))
        {
            segmentBottom = FluidWaterColumnVisual.FindSegmentBottom(this, x, y);
            segmentTop = FluidWaterColumnVisual.FindSegmentTop(this, x, y);
        }
        else
        {
            int baseY = FluidWaterColumnVisual.FindSegmentBottom(this, x, y) - 1;
            segmentBottom = baseY + 1;
            segmentTop = FluidWaterColumnVisual.FindSegmentTop(this, x, segmentBottom);
            if (segmentTop < segmentBottom)
            {
                ClearLiquidCellRenderer(x, y);
                return;
            }
        }

        for (int ty = segmentBottom; ty <= segmentTop; ty++)
            RefreshLiquidCellVisualCore(x, ty);

        if (!IsWaterContainingCell(x, y))
            ClearLiquidCellRenderer(x, y);
    }

    public void RefreshAllLiquidVisuals()
    {
        if (!_initialized || boardBorder == null || _liquidAmount == null)
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
                RefreshLiquidCellVisual(x, y);
        }
    }

    /// <summary>将场上所有水体（液体格与含水底层）统一为指定水色并刷新视觉。</summary>
    public void ApplyGlobalWaterTint(Color tint)
    {
        if (!_initialized || boardBorder == null || _waterUnderlayTints == null)
            return;

        if (tint.a <= 0.0001f)
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool hasLiquid = GetFluidAmount(FluidKind.Water, x, y) >= FluidConstants.MinAmount;
                bool hasFilled = _containsWater != null && _containsWater[x, y];
                if (!hasLiquid && !hasFilled)
                    continue;

                _waterUnderlayTints[x, y] = tint;
                if (hasFilled)
                    ApplyWaterFilledVisual(x, y, tint);
            }
        }

        RefreshAllLiquidVisuals();
    }

    private bool IsWaterContainingCell(int x, int y) =>
        IsInside(x, y) &&
        GetFluidAmount(FluidKind.Water, x, y) >= FluidConstants.MinAmount;

    private void ClearLiquidCellRenderer(int x, int y)
    {
        if (_liquidRenderers == null || _liquidRenderers[x, y] == null)
            return;

        Destroy(_liquidRenderers[x, y].gameObject);
        _liquidRenderers[x, y] = null;
    }

    private void RefreshLiquidCellVisualCore(int x, int y)
    {
        if (!IsInside(x, y) || _liquidAmount == null || _liquidRenderers == null || boardBorder == null)
            return;

        byte amount = GetFluidAmount(FluidKind.Water, x, y);
        if (amount < WaterRuntime.MinLiquid || _waterEffect == null)
        {
            ClearLiquidCellRenderer(x, y);
            return;
        }

        EnsureLiquidRoot();
        Color tint = ResolveWaterUnderlayTint(x, y);
        float fill01 = GetWaterColumnVisualFill01(x, y);
        Vector3 cellLocal = boardBorder.CellToLocal(x, y);
        int order = IsLeafCell(x, y) ? 63 - y : 64 - y;

        _liquidRenderers[x, y] = WaterLiquidVisual.ApplyOrUpdate(
            _liquidRoot,
            cellLocal,
            order,
            _waterEffect,
            tint,
            fill01,
            boardBorder,
            x,
            y,
            boardBorder.CellSize,
            _liquidRenderers[x, y],
            this);
    }

    private void TryExtinguishBurningByWater(int x, int y)
    {
        if (!IsInside(x, y) || !IsBurning(x, y))
            return;
        if (GetLiquidAmount(x, y) == 0)
            return;

        Extinguish(x, y);
        if (_combustible != null && IsLeafCell(x, y))
            _combustible[x, y] = false;
    }

    private void ClearFireCellByWater(int x, int y)
    {
        MarkNetherrackDousedIfFireAboveNetherrack(x, y);

        int belowY = y - 1;
        if (IsInside(x, belowY) && IsBurning(x, belowY))
        {
            Extinguish(x, belowY);
            if (_combustible != null && IsLeafCell(x, belowY))
                _combustible[x, belowY] = false;
        }

        ClearCellContentSilent(x, y);
    }

    private void TryExtinguishBurningLeafBelowByWaterAbove(int x, int y)
    {
        if (!IsInside(x, y) || GetLiquidAmount(x, y) == 0)
            return;

        int belowY = y - 1;
        if (!IsInside(x, belowY) || !IsLeafCell(x, belowY) || !IsBurning(x, belowY))
            return;

        Extinguish(x, belowY);
        if (_combustible != null)
            _combustible[x, belowY] = false;
    }

    private void SyncLeafCombustibleFlag(int x, int y)
    {
        if (!IsInside(x, y) || _combustible == null || !IsLeafCell(x, y))
            return;

        _combustible[x, y] = GetLiquidAmount(x, y) < WaterRuntime.MinLiquid;
    }
}
