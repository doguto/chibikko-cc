using Chibikko.Common.Ir;
using Chibikko.Frontend;

namespace Chibikko.Tests.Common;

public class LivenessAnalysisTests
{
    static (IrFunction Function, Liveness Liveness) Analyze(string source, string name = "main")
    {
        var function = new FrontendPipeline().Run(source).Functions.Single(f => f.Name == name);
        return (function, LivenessAnalysis.Analyze(function));
    }

    static ValueObject Named(IrFunction function, string name) =>
        function.Parameters.Concat(function.Locals).Single(v => v.Name == name);

    [Fact]
    public void LoopVariable_IsLiveAroundBackEdge()
    {
        var (function, liveness) = Analyze("int main() { int i = 0; int s = 0; while (i < 3) { s = s + i; i = i + 1; } return s; }");
        var i = Named(function, "i");
        var s = Named(function, "s");
        var condition = function.Blocks.Single(b => b.Name == "while.condition");

        Assert.Contains(i, liveness.In(condition));
        Assert.Contains(s, liveness.In(condition));
        Assert.Contains(i, liveness.Out(function.Blocks[0]));
        Assert.DoesNotContain(i, liveness.In(function.Blocks[0]));
    }

    [Fact]
    public void VariableNotUsedLater_IsDeadOnExit()
    {
        var (function, liveness) = Analyze("int main() { int a = 1; int b = a + 2; if (b < 3) { b = 4; } return b; }");
        var a = Named(function, "a");

        Assert.All(function.Blocks, block => Assert.DoesNotContain(a, liveness.Out(block)));
    }

    [Fact]
    public void Temporaries_AreNotLiveAcrossBlocks()
    {
        var (function, liveness) = Analyze("int main() { int i = 0; while (i * 2 < 3) { i = i + 1; } return i; }");

        Assert.All(
            function.Blocks,
            block => Assert.DoesNotContain(liveness.In(block), v => v.IsTemporary)
        );
    }

    [Fact]
    public void InstructionLiveOut_ExcludesVariableAfterLastUse()
    {
        var (function, liveness) = Analyze("int main() { int a = 1; int b = 2; int c = a + b; return c; }");
        var entry = function.Blocks[0];
        var add = entry.Instructions.Single(q => q.OperationType == OperationType.Add);
        var a = Named(function, "a");
        var t = (ValueObject)add.Destination!;

        Assert.DoesNotContain(a, liveness.Out(add));
        Assert.Contains(t, liveness.Out(add));
    }

    [Fact]
    public void Parameter_IsLiveOnEntryWhenUsed()
    {
        var (function, liveness) = Analyze("int f(int x) { return x + 1; } int main() { return f(1); }", "f");

        Assert.Contains(function.Parameters[0], liveness.In(function.Blocks[0]));
    }

    [Fact]
    public void StoreOperands_AreLiveUntilStore()
    {
        var address = new ValueObject(IrType.I64);
        var value = new ValueObject(IrType.I32);
        var referenceObject = new ReferenceObject(4, 4, "a");
        var getAddress = new Quadruple { OperationType = OperationType.GetReferencedAddress, Destination = address, Source1 = referenceObject };
        var assign = new Quadruple { OperationType = OperationType.Assign, Destination = value, Source1 = new IntegerConstant(IrType.I32, 1) };
        var store = new Quadruple { OperationType = OperationType.Store, Source1 = address, Source2 = value };

        var function = new IrFunction("f", null);
        var block = new BasicBlock("entry");
        block.Instructions.AddRange([getAddress, assign, store]);
        block.SetTerminator(new Return(null));
        function.Blocks.Add(block);
        var liveness = LivenessAnalysis.Analyze(function);

        Assert.Equal(new HashSet<ValueObject> { address, value }, liveness.Out(assign));
        Assert.Empty(liveness.Out(store));
    }
}
