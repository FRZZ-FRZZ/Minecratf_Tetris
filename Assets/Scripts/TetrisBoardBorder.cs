using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 用 LineRenderer 绘制游戏区外围轮廓，以及内部格子网格（可开关）。
/// 默认内部区域：宽 10 格 × 高 20 格；格数与格子大小可在 Inspector 中调整。
/// </summary>
[RequireComponent(typeof(LineRenderer))]
[ExecuteAlways]
public class TetrisBoardBorder : MonoBehaviour
{
    [Header("网格")]
    [ChineseLabel("宽度（格）")]
    [SerializeField, Min(1)] private int width = 10;
    [ChineseLabel("高度（格）")]
    [SerializeField, Min(1)] private int height = 20;
    [ChineseLabel("格子大小")]
    [SerializeField, Min(0.01f)] private float cellSize = 1f;
    [ChineseLabel("显示网格")]
    [SerializeField] private bool showGrid = true;
    [ChineseLabel("启用网格蒙版")]
    [SerializeField] private bool enablePlayfieldMask = true;

    [Header("线条")]
    [ChineseLabel("边框线宽")]
    [SerializeField] private float lineWidth = 0.05f;
    [ChineseLabel("边框颜色")]
    [SerializeField] private Color lineColor = Color.white;
    [ChineseLabel("网格线宽")]
    [SerializeField, Min(0.001f)] private float gridLineWidth = 0.02f;
    [ChineseLabel("网格颜色")]
    [SerializeField] private Color gridColor = new Color(1f, 1f, 1f, 0.35f);

    public int Width => width;
    public int Height => height;
    public float CellSize => cellSize;

    /// <summary>格子中心的本地坐标。格子 (0,0) 为游戏区左下角。</summary>
    public Vector3 CellToLocal(int cellX, int cellY) =>
        GridToLocal(cellX, cellY);

    /// <summary>
    /// 网格坐标（可小数，动画插值用）→ 边框本地坐标。
    /// 与 CellToLocal 同一套公式，保证视觉与网格绑定。
    /// </summary>
    public Vector3 GridToLocal(float gridX, float gridY)
    {
        float halfW = width * cellSize * 0.5f;
        float halfH = height * cellSize * 0.5f;
        return new Vector3(
            -halfW + (gridX + 0.5f) * cellSize,
            -halfH + (gridY + 0.5f) * cellSize,
            0f);
    }

    /// <summary>边框本地坐标 → 网格坐标（可小数）。</summary>
    public void LocalToGrid(Vector3 local, out float gridX, out float gridY)
    {
        float halfW = width * cellSize * 0.5f;
        float halfH = height * cellSize * 0.5f;
        gridX = (local.x + halfW) / cellSize - 0.5f;
        gridY = (local.y + halfH) / cellSize - 0.5f;
    }

    private LineRenderer _borderLine;
    private Transform _gridRoot;
    private SpriteMask _playfieldMask;
    private static Sprite _maskSprite;
    private readonly List<LineRenderer> _gridLines = new List<LineRenderer>();
    private bool _rebuildQueued;

    private void OnEnable()
    {
        EnsureRenderers();
        Rebuild();
    }

    private void OnDisable()
    {
        _rebuildQueued = false;
    }

    private void OnValidate()
    {
        // OnValidate 中不能 new GameObject / AddComponent，延后到编辑器安全时机
        QueueRebuild();
    }

    private void QueueRebuild()
    {
        if (_rebuildQueued)
            return;

        _rebuildQueued = true;

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.EditorApplication.delayCall += FlushRebuild;
            return;
        }
#endif
        // 运行时下一帧处理也可以，这里直接尝试（OnValidate 仅编辑器常见）
        FlushRebuild();
    }

    private void FlushRebuild()
    {
        _rebuildQueued = false;
        if (this == null)
            return;

        EnsureRenderers();
        Rebuild();
    }

    public void Rebuild()
    {
        if (_borderLine == null)
            return;

        float worldWidth = width * cellSize;
        float worldHeight = height * cellSize;
        float halfW = worldWidth * 0.5f;
        float halfH = worldHeight * 0.5f;

        // 边框线宽居中绘制，向外扩半个线宽，使边框在网格外侧
        float borderOutset = lineWidth * 0.5f;
        RebuildBorder(halfW + borderOutset, halfH + borderOutset);
        RebuildGrid(halfW, halfH);
        RebuildPlayfieldMask(worldWidth, worldHeight);
    }

    private void RebuildPlayfieldMask(float worldWidth, float worldHeight)
    {
        EnsurePlayfieldMask();
        if (_playfieldMask == null)
            return;

        _playfieldMask.gameObject.SetActive(enablePlayfieldMask);
        if (!enablePlayfieldMask)
            return;

        _playfieldMask.sprite = GetMaskSprite();
        _playfieldMask.alphaCutoff = 0.1f;
        _playfieldMask.isCustomRangeActive = true;
        _playfieldMask.frontSortingOrder = 200;
        _playfieldMask.backSortingOrder = -200;
        int defaultLayerId = SortingLayer.NameToID("Default");
        _playfieldMask.frontSortingLayerID = defaultLayerId;
        _playfieldMask.backSortingLayerID = defaultLayerId;

        _playfieldMask.transform.localPosition = Vector3.zero;
        _playfieldMask.transform.localRotation = Quaternion.identity;

        Vector3 spriteSize = _playfieldMask.sprite != null
            ? _playfieldMask.sprite.bounds.size
            : Vector3.one;
        float sx = spriteSize.x > 1e-4f ? worldWidth / spriteSize.x : worldWidth;
        float sy = spriteSize.y > 1e-4f ? worldHeight / spriteSize.y : worldHeight;
        _playfieldMask.transform.localScale = new Vector3(sx, sy, 1f);
    }

    private void EnsurePlayfieldMask()
    {
        if (_playfieldMask != null)
            return;

        Transform existing = transform.Find("PlayfieldMask");
        if (existing != null)
        {
            _playfieldMask = existing.GetComponent<SpriteMask>();
            if (_playfieldMask == null)
                _playfieldMask = existing.gameObject.AddComponent<SpriteMask>();
            return;
        }

        var go = new GameObject("PlayfieldMask");
        go.transform.SetParent(transform, false);
        _playfieldMask = go.AddComponent<SpriteMask>();
    }

    private static Sprite GetMaskSprite()
    {
        if (_maskSprite != null)
            return _maskSprite;

        var texture = Texture2D.whiteTexture;
        _maskSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            texture.width);
        return _maskSprite;
    }

    private void RebuildBorder(float halfW, float halfH)
    {
        EnsureMaterial(_borderLine);

        _borderLine.useWorldSpace = false;
        _borderLine.loop = true;
        _borderLine.positionCount = 4;
        _borderLine.startWidth = lineWidth;
        _borderLine.endWidth = lineWidth;
        _borderLine.startColor = lineColor;
        _borderLine.endColor = lineColor;
        _borderLine.sortingOrder = 10;

        _borderLine.SetPosition(0, new Vector3(-halfW, -halfH, 0f));
        _borderLine.SetPosition(1, new Vector3(halfW, -halfH, 0f));
        _borderLine.SetPosition(2, new Vector3(halfW, halfH, 0f));
        _borderLine.SetPosition(3, new Vector3(-halfW, halfH, 0f));
    }

    private void RebuildGrid(float halfW, float halfH)
    {
        if (_gridRoot == null)
            return;

        _gridRoot.gameObject.SetActive(showGrid);
        if (!showGrid)
            return;

        int verticalCount = Mathf.Max(0, width - 1);
        int horizontalCount = Mathf.Max(0, height - 1);
        int needed = verticalCount + horizontalCount;

        EnsureGridLineCount(needed);

        int index = 0;
        for (int i = 1; i < width; i++)
        {
            float x = -halfW + i * cellSize;
            SetGridSegment(_gridLines[index++],
                new Vector3(x, -halfH, 0f),
                new Vector3(x, halfH, 0f));
        }

        for (int j = 1; j < height; j++)
        {
            float y = -halfH + j * cellSize;
            SetGridSegment(_gridLines[index++],
                new Vector3(-halfW, y, 0f),
                new Vector3(halfW, y, 0f));
        }
    }

    private void SetGridSegment(LineRenderer line, Vector3 a, Vector3 b)
    {
        EnsureMaterial(line);
        line.useWorldSpace = false;
        line.loop = false;
        line.positionCount = 2;
        line.startWidth = gridLineWidth;
        line.endWidth = gridLineWidth;
        line.startColor = gridColor;
        line.endColor = gridColor;
        line.sortingOrder = 9;
        line.SetPosition(0, a);
        line.SetPosition(1, b);
    }

    private void EnsureGridLineCount(int needed)
    {
        while (_gridLines.Count < needed)
        {
            var go = new GameObject($"GridLine_{_gridLines.Count}");
            go.transform.SetParent(_gridRoot, false);
            var lr = go.AddComponent<LineRenderer>();
            _gridLines.Add(lr);
        }

        for (int i = 0; i < _gridLines.Count; i++)
        {
            if (_gridLines[i] != null)
                _gridLines[i].gameObject.SetActive(i < needed);
        }
    }

    private void EnsureRenderers()
    {
        if (_borderLine == null)
            _borderLine = GetComponent<LineRenderer>();

        if (_gridRoot == null)
        {
            _gridRoot = transform.Find("CellGrid");
            if (_gridRoot == null)
            {
                var go = new GameObject("CellGrid");
                go.transform.SetParent(transform, false);
                _gridRoot = go.transform;
            }
        }

        _gridLines.Clear();
        for (int i = 0; i < _gridRoot.childCount; i++)
        {
            var lr = _gridRoot.GetChild(i).GetComponent<LineRenderer>();
            if (lr != null)
                _gridLines.Add(lr);
        }
    }

    private static void EnsureMaterial(LineRenderer lineRenderer)
    {
        if (lineRenderer == null)
            return;

        Material current = lineRenderer.sharedMaterial;
        if (current != null && current.shader != null && current.shader.name != "Hidden/InternalErrorShader")
            return;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Unlit/Color");
        if (shader == null)
            return;

        lineRenderer.sharedMaterial = new Material(shader);
    }
}
