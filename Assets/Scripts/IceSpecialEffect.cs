using UnityEngine;

/// <summary>
/// 冰块：以自身为中心 3×3 内出现火焰或岩浆时，在随机时长后融化成满格流体水；
/// 热源离开则取消计时。关闭流体系统时本效果不生效。
/// 创建：Tools → Tetris → 特殊效果 → 冰块
/// </summary>
public class IceSpecialEffect : PieceEffect
{
    [Header("标签")]
    [ChineseLabel("冰块标签")]
    [SerializeField] private string iceTag = "冰";

    [Header("融化")]
    [ChineseLabel("融化最短(秒)")]
    [SerializeField, Min(0.1f)] private float meltSecondsMin = 2f;

    [ChineseLabel("融化最长(秒)")]
    [SerializeField, Min(0.1f)] private float meltSecondsMax = 5f;

    [ChineseLabel("检测范围半宽")]
    [Tooltip("1 = 以自身为中心的 3×3")]
    [SerializeField, Min(1)] private int heatCheckHalfExtent = 1;

    public override string EffectId =>
        string.IsNullOrWhiteSpace(iceTag) ? "冰" : iceTag.Trim();

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public string IceTag => EffectId;

    public float MeltSecondsMin => Mathf.Max(0.1f, meltSecondsMin);

    public float MeltSecondsMax => Mathf.Max(MeltSecondsMin, meltSecondsMax);

    public int HeatCheckHalfExtent => Mathf.Max(1, heatCheckHalfExtent);

    public float RollMeltDuration() =>
        Random.Range(MeltSecondsMin, MeltSecondsMax);

    public override void OnAfterBoardChanged(TetrisBoard board)
    {
        if (board == null)
            return;

        IceMeltRuntime runtime = IceMeltRuntime.GetOrCreate(board);
        runtime.BindEffect(this);
        runtime.RefreshHeatWatch();
    }

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(iceTag))
            iceTag = "冰";
        if (meltSecondsMin < 0.1f)
            meltSecondsMin = 0.1f;
        if (meltSecondsMax < meltSecondsMin)
            meltSecondsMax = meltSecondsMin;
        if (heatCheckHalfExtent < 1)
            heatCheckHalfExtent = 1;
    }
}
