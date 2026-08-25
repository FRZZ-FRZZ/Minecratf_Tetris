using UnityEngine;

/// <summary>
/// 液体格动画每帧会 Fit 满格，此组件在 LateUpdate 按当前液量重新裁切 Y 高度（可半格）。
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public class LiquidCellVisualDriver : MonoBehaviour
{
    private SpriteRenderer _root;
    private float _cellSize;
    private float _fill01;
    private TetrisBoardBorder _border;

    public void Configure(
        SpriteRenderer root,
        float cellSize,
        float fill01,
        TetrisBoardBorder border,
        TetrisBoard board = null,
        int cellX = -1,
        int cellY = -1,
        FluidKind fluidKind = FluidKind.Water)
    {
        _root = root != null ? root : GetComponent<SpriteRenderer>();
        _cellSize = cellSize;
        _fill01 = Mathf.Clamp01(fill01);
        _border = border;
    }

    private void LateUpdate()
    {
        if (_root == null || _cellSize <= 0.0001f)
            return;

        // 仅用 Refresh 时写入的 fill01；不在此每帧读 simulation，避免液量 tick 变化导致裁切抽搐。
        if (_fill01 <= 0.0001f)
            return;

        WaterLiquidVisual.ApplyLiquidFillClip(_root, _cellSize, _fill01, _border);
    }
}
