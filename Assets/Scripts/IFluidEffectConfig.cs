/// <summary>
/// 流体特殊效果配置（模拟步数、流量等）。
/// 运行时调度与每步流量以 <see cref="FluidRuntime"/> Inspector 为准，本接口主要用于绑定流体种类。
/// </summary>
public interface IFluidEffectConfig
{
    FluidKind FluidKind { get; }

    int StepsPerTick { get; }

    /// <summary>每步最大流量（上限，Inspector：每步最大流量）。</summary>
    byte FlowRatePerStep { get; }

    /// <summary>每步流动量（单步实际转移量，Inspector：每步流动量）。</summary>
    byte FlowAmountPerStep { get; }
}
