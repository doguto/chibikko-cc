using Chibikko.Backend.Type;
using Chibikko.Common.Ir;

namespace Chibikko.Backend;

sealed class FunctionCodegenContext(
    IrFunction function,
    StackFrame frame,
    AllocationResult allocation,
    StackFrameTable frames
)
{
    public IrFunction Function { get; } = function;
    public StackFrame Frame { get; } = frame;
    public AllocationResult Allocation { get; } = allocation;
    public StackFrameTable Frames { get; } = frames;
    public Queue<Operand> PendingArguments { get; } = new();

    public int GetStackOffset(Variable variable) => Frame.GetStackOffset(variable);

    public StackFrame GetStackFrame(IrFunction callee) => Frames.Get(callee);
}
