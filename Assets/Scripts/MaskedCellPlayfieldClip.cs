using UnityEngine;



/// <summary>

/// 蒙版格顶边裁剪：按格子本地 Y 裁切，兼容下落/移动插值。

/// </summary>

[DisallowMultipleComponent]

public sealed class MaskedCellPlayfieldClip : MonoBehaviour

{

    private TetrisBoardBorder _border;

    private float _cellSize;

    private SpriteRenderer _root;



    public void Configure(TetrisBoardBorder border, float cellSize)

    {

        _border = border;

        _cellSize = cellSize;

        _root = GetComponent<SpriteRenderer>();

    }



    private void LateUpdate()
    {
        if (_root == null)
            _root = GetComponent<SpriteRenderer>();

        if (_border == null || _root == null || _cellSize <= 0.0001f)
            return;

        // 液体格由 LiquidCellVisualDriver 按液量裁切，避免本组件覆盖半格液面
        if (GetComponent<LiquidCellVisualDriver>() != null)
            return;

        MaskedSpriteCellVisual.ApplyPlayfieldTopClip(_root, _border, _cellSize);
    }

}

