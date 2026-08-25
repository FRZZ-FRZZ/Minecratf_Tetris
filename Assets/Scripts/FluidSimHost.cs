/// <summary>FluidSimulator 向子模块暴露的上下文与回调。</summary>
internal interface IFluidSimHost
{
    TetrisBoard Board { get; }

    FluidKind Kind { get; }

    byte StepMoveCap { get; }

    byte FlowAmountPerStep { get; }

    void MarkPending(int x, int y);

    void MarkVisual(int x, int y);
}
