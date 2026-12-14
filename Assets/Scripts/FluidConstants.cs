/// <summary>
/// 泰拉瑞亚式流体共用常量：每格液量 0~64，可不足整格。
/// </summary>
/// <remarks>
/// 模拟规则概要（实现见 FluidColumnRules / FluidCellStep）：
/// - 列内上层灌下层不算「整列仍可下落」；仅落点低于列底时禁止列底及以下横流。
/// - 列底待横流时暂停向列底以下漏出；列底可横流，列内上层仍可灌入列底。
/// - 与列底不连通、本格无法竖落的上层孤岛，不受列底横流优先阻挡，可就地横流。
/// </remarks>
public static class FluidConstants
{
    public const byte MaxAmount = 64;
    public const byte MinAmount = 1;
    public const byte HalfAmount = 32;

    /// <summary>熔岩-水反应：参与反应的液量下限（熔岩 / 接触水）。</summary>
    public const byte LavaWaterReactionMinAmount = 4;

    /// <summary>竖直下落单次剥离液量（半格）；InstantSettleAll 等瞬间结算用。</summary>
    public const byte FallChunkAmount = HalfAmount;

    /// <summary>逐步模拟时每步转移液量（与每步最大流量上限独立）。</summary>
    public const byte DefaultFlowAmountPerStep = 8;

    /// <summary>液量 ≥ 此值且本格已停稳时，流体格参与消行（预留流动误差；不要求全盘停流）。</summary>
    public const byte FullLineClearMin = 61;

    /// <summary>树叶吸水（遗留常量，当前逻辑未使用）。</summary>
    public const byte LeafFillCost = 25;
}
