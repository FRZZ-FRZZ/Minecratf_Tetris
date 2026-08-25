using UnityEngine;

/// <summary>
/// TNT 爆炸范围：以中心为原点的可编辑相对格表（切比雪夫半宽 = extent）。
/// </summary>
[System.Serializable]
public class TntBlastShape
{
    [SerializeField, Min(0)] private int extent = 2;

    [SerializeField] private bool[] cells;

    [SerializeField] private bool initialized;

    public int Extent => Mathf.Max(0, extent);

    public int Side => Extent * 2 + 1;

    public bool IsInitialized => initialized;

    public bool ContainsOffset(int dx, int dy)
    {
        int e = Extent;
        if (dx < -e || dx > e || dy < -e || dy > e)
            return false;
        EnsureSize();
        int i = Index(dx, dy);
        return cells != null && i >= 0 && i < cells.Length && cells[i];
    }

    /// <summary>
    /// 爆炸表锚点格：实体所在格向下取整（小跳不会带动整张表）。
    /// </summary>
    public static void GetAnchorCell(float originX, float originY, out int ox, out int oy)
    {
        ox = Mathf.FloorToInt(originX + 1e-4f);
        oy = Mathf.FloorToInt(originY + 1e-4f);
    }

    public bool ContainsCell(float originX, float originY, int cellX, int cellY)
    {
        GetAnchorCell(originX, originY, out int ox, out int oy);
        return ContainsOffset(cellX - ox, cellY - oy);
    }

    public bool ContainsPoint(float originX, float originY, float pointX, float pointY)
    {
        GetAnchorCell(originX, originY, out int ox, out int oy);
        GetAnchorCell(pointX, pointY, out int px, out int py);
        return ContainsOffset(px - ox, py - oy);
    }

    /// <summary>收集已勾选偏移（快照，避免遍历中改表）。</summary>
    public void CollectMarkedOffsets(System.Collections.Generic.List<Vector2Int> into)
    {
        if (into == null)
            return;
        into.Clear();
        EnsureSize();
        int e = Extent;
        for (int dy = -e; dy <= e; dy++)
        {
            for (int dx = -e; dx <= e; dx++)
            {
                if (ContainsOffset(dx, dy))
                    into.Add(new Vector2Int(dx, dy));
            }
        }
    }

    public void ForEachMarkedOffset(System.Action<int, int> action)
    {
        if (action == null)
            return;
        EnsureSize();
        int e = Extent;
        for (int dy = -e; dy <= e; dy++)
        {
            for (int dx = -e; dx <= e; dx++)
            {
                if (ContainsOffset(dx, dy))
                    action(dx, dy);
            }
        }
    }

    /// <summary>
    /// 仅在表完全不存在时建默认表（只留中心）。
    /// 已有 cells 数据时绝不清空——避免 OnValidate 把你勾的范围洗掉。
    /// </summary>
    public void EnsureInitialized(int legacyRadius)
    {
        if (cells != null && cells.Length > 0)
        {
            EnsureSize();
            initialized = true;
            return;
        }

        int radius = Mathf.Max(0, legacyRadius);
        if (radius > 0)
            extent = radius;
        EnsureSize();
        initialized = true;
    }

    public void EnsureSize()
    {
        int e = Extent;
        int side = e * 2 + 1;
        int len = side * side;
        if (cells != null && cells.Length == len)
        {
            cells[Index(0, 0)] = true;
            return;
        }

        var next = new bool[len];
        int oldE = 0;
        bool hadOld = false;
        if (cells != null && cells.Length > 0)
        {
            int oldSide = Mathf.RoundToInt(Mathf.Sqrt(cells.Length));
            if (oldSide * oldSide == cells.Length && oldSide > 0)
            {
                oldE = (oldSide - 1) / 2;
                hadOld = true;
            }
        }

        for (int dy = -e; dy <= e; dy++)
        {
            for (int dx = -e; dx <= e; dx++)
            {
                bool value = dx == 0 && dy == 0;
                if (hadOld && Mathf.Abs(dx) <= oldE && Mathf.Abs(dy) <= oldE)
                {
                    int oldSide = oldE * 2 + 1;
                    int oldIndex = (dy + oldE) * oldSide + (dx + oldE);
                    if (oldIndex >= 0 && oldIndex < cells.Length)
                        value = cells[oldIndex] || value;
                }

                next[(dy + e) * side + (dx + e)] = value;
            }
        }

        cells = next;
        cells[Index(0, 0)] = true;
    }

    public void FillChebyshev()
    {
        int e = Extent;
        int side = e * 2 + 1;
        cells = new bool[side * side];
        for (int dy = -e; dy <= e; dy++)
        {
            for (int dx = -e; dx <= e; dx++)
                cells[(dy + e) * side + (dx + e)] =
                    Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) <= e;
        }

        initialized = true;
    }

    public void ClearAllButCenter()
    {
        EnsureSize();
        for (int i = 0; i < cells.Length; i++)
            cells[i] = false;
        cells[Index(0, 0)] = true;
        initialized = true;
    }

    public int CountMarked()
    {
        EnsureSize();
        int n = 0;
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i])
                n++;
        }

        return n;
    }

    private int Index(int dx, int dy) => (dy + Extent) * Side + (dx + Extent);
}
