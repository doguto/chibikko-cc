using Chibikko.Backend;
using Chibikko.Backend.RegisterAllocation;
using Chibikko.Common.Ir;

namespace Chibikko.Tests.Backend;

public class StackFrameTests
{
    [Fact]
    public void ReferenceObject_IsAlignedAndDoesNotOverlap()
    {
        var function = new IrFunction("main", null);
        var characters = new ReferenceObject(3, 1, "characters");
        var integers = new ReferenceObject(12, 4, "integers");
        function.ReferenceObjects.AddRange([characters, integers]);
        var block = new BasicBlock("entry");
        block.SetTerminator(new Return(null));
        function.Blocks.Add(block);

        var frame = new StackFramer().GenerateStackFrameInfo(function, new RegisterAllocator().Allocate(function));

        // characters は [-3, 0)。integers は -15 から 4 の倍数に切り下げて [-16, -4)
        Assert.Equal(-3, frame.GetStackOffset(characters));
        Assert.Equal(-16, frame.GetStackOffset(integers));
        Assert.Equal(16, frame.Size);
    }
}
