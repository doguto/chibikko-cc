using Chibikko.Common.Ir;
using Chibikko.Frontend;
using Chibikko.Optimizer;

namespace Chibikko.Tests.Optimizer;

public class CommonSubexpressionEliminationTests
{
    static IrFunction Optimize(string source, string name)
    {
        var ir = new FrontendPipeline().Run(source);
        new CommonSubexpressionElimination().Run(ir);
        return ir.Functions.Single(f => f.Name == name);
    }

    static BasicBlock Optimize(string body) =>
        Optimize($"int f(int a, int b, int c, int d) {{ {body} }}", "f").Blocks[0];

    static int Count(BasicBlock block, OperationType operationType) =>
        block.Instructions.Count(q => q.OperationType == operationType);

    static Quadruple AssignTo(BasicBlock block, string name) =>
        block.Instructions.Last(q => q.Destination is ValueObject { Name: var n } && n == name);

    static Quadruple Definition(BasicBlock block, ValueObject variable) =>
        block.Instructions.Single(q => ReferenceEquals(q.Destination, variable));

    [Fact]
    public void SameExpression_IsReplacedWithCopy()
    {
        var block = Optimize("a = b + c; b = a - d; c = b + c; d = a - d; return 0;");

        Assert.Equal(1, Count(block, OperationType.Subtract));
        Assert.Equal(2, Count(block, OperationType.Add));

        var copy = (ValueObject)AssignTo(block, "d").Source1!;
        var source = (ValueObject)Definition(block, copy).Source1!;
        var subtract = block.Instructions.Single(q => q.OperationType == OperationType.Subtract);
        Assert.Same(subtract.Destination, source);
    }

    [Fact]
    public void ExpressionWithRedefinedOperand_IsNotEliminated()
    {
        var block = Optimize("a = b + c; b = b - d; c = c + d; int e = b + c; return e;");

        Assert.Equal(3, Count(block, OperationType.Add));
        Assert.Equal(1, Count(block, OperationType.Subtract));
    }

    [Fact]
    public void CommutativeOperands_AreMatched()
    {
        var block = Optimize("c = b + c; int u = b * c; int s = b + c; int e = c + b; a = b * c; return u + s + e;");

        Assert.Equal(1, Count(block, OperationType.Multiply));
        Assert.Equal(4, Count(block, OperationType.Add));
    }

    [Fact]
    public void NonCommutativeOperands_AreNotMatched()
    {
        var block = Optimize("int x = a - b; int y = b - a; return x + y;");

        Assert.Equal(2, Count(block, OperationType.Subtract));
    }

    [Fact]
    public void CallResult_IsNotShared()
    {
        var block = Optimize("int g() { return 1; } int main() { int x = g(); int y = g(); return x + y; }", "main").Blocks[0];

        Assert.Equal(2, Count(block, OperationType.Call));
    }

    [Fact]
    public void ExpressionOverCallResults_IsNotShared()
    {
        var block = Optimize("int g() { return 1; } int main() { int x = g() + 1; int y = g() + 1; return x + y; }", "main").Blocks[0];

        Assert.Equal(3, Count(block, OperationType.Add));
    }

    [Fact]
    public void ExpressionAcrossBlocks_IsNotEliminated()
    {
        var function = Optimize("int f(int a, int b) { int x = a + b; if (x > 0) { a = 0; } return a + b; }", "f");

        Assert.Equal(2, function.Blocks.Sum(b => Count(b, OperationType.Add)));
    }

    // ソースからはまだ作れない命令列を直接最適化する
    static BasicBlock Optimize(List<Quadruple> instructions)
    {
        var block = new BasicBlock("entry");
        block.Instructions.AddRange(instructions);
        var function = new IrFunction("f", null);
        function.Blocks.Add(block);
        var ir = new Ir();
        ir.Functions.Add(function);
        new CommonSubexpressionElimination().Run(ir);
        return block;
    }

    static Quadruple CreateReferenceObjectAddress(ReferenceObject referenceObject) => new()
    {
        OperationType = OperationType.GetReferencedAddress,
        Destination = new ValueObject(IrType.I64),
        Source1 = referenceObject,
    };

    [Fact]
    public void GetReferencedAddress_IsSharedPerReferenceObject()
    {
        var a = new ReferenceObject(12, 4, "a");
        var b = new ReferenceObject(12, 4, "b");

        var block = Optimize([CreateReferenceObjectAddress(a), CreateReferenceObjectAddress(a), CreateReferenceObjectAddress(b)]);

        Assert.Equal(
            [OperationType.GetReferencedAddress, OperationType.Assign, OperationType.GetReferencedAddress],
            block.Instructions.Select(q => q.OperationType));
    }

    [Fact]
    public void Load_IsNotSharedAcrossStore()
    {
        var address = CreateReferenceObjectAddress(new ReferenceObject(4, 4, "a"));
        Quadruple Load() => new()
        {
            OperationType = OperationType.Load,
            Destination = new ValueObject(IrType.I32),
            Source1 = address.Destination,
        };
        Quadruple Store(long value) => new()
        {
            OperationType = OperationType.Store,
            Source1 = address.Destination,
            Source2 = new IntegerConstant(IrType.I32, value),
        };

        var block = Optimize([address, Store(1), Load(), Store(2), Load()]);

        Assert.Equal(
            [OperationType.GetReferencedAddress, OperationType.Store, OperationType.Load, OperationType.Store, OperationType.Load],
            block.Instructions.Select(q => q.OperationType));
    }
}
