using Chibikko.Common.Ir;
using Chibikko.Frontend;

namespace Chibikko.Tests.Frontend;

public class IrGeneratorTests
{
    static IrFunction Main(string body) =>
        new FrontendPipeline().Run($"int main() {{ {body} }}").Functions.Single();

    static List<Quadruple> Instructions(IrFunction function) =>
        function.Blocks.SelectMany(b => b.Instructions).ToList();

    [Fact]
    public void ArrayDeclaration_IsReferenceObject()
    {
        var function = Main("int a[3]; char m[2][5]; return 0;");

        Assert.Collection(
            function.ReferenceObjects,
            a => Assert.Equal((12, 4, "a"), (a.Size, a.Alignment, a.Name)),
            m => Assert.Equal((10, 1, "m"), (m.Size, m.Alignment, m.Name)));
        Assert.DoesNotContain(function.Locals, v => v.Name is "a" or "m");
    }

    [Fact]
    public void SubscriptRead_ComputesAddressAndLoads()
    {
        var function = Main("int a[3]; return a[2];");
        var instructions = Instructions(function);

        Assert.Equal(
            [OperationType.GetReferencedAddress, OperationType.Multiply, OperationType.Add, OperationType.Load],
            instructions.Select(q => q.OperationType));
        Assert.Same(function.ReferenceObjects[0], instructions[0].Source1);

        // 定数の添字は I64 の定数になり、要素サイズを掛ける
        var multiply = instructions[1];
        Assert.Equal((IrType.I64, 2L), (((IntegerConstant)multiply.Source1!).Type, ((IntegerConstant)multiply.Source1!).Value));
        Assert.Equal(4L, ((IntegerConstant)multiply.Source2!).Value);

        Assert.Equal(IrType.I32, ((ValueObject)instructions[3].Destination!).Type);
    }

    [Fact]
    public void VariableSubscript_IsSignExtended()
    {
        var function = Main("int a[3]; int i = 1; return a[i];");
        var signExtend = Assert.Single(Instructions(function), q => q.OperationType == OperationType.SignExtend);

        Assert.Equal("i", ((ValueObject)signExtend.Source1!).Name);
        Assert.Equal(IrType.I64, ((ValueObject)signExtend.Destination!).Type);
    }

    [Fact]
    public void SubscriptAssignment_Stores()
    {
        var function = Main("int a[3]; a[1] = 5; return 0;");
        var store = Assert.Single(Instructions(function), q => q.OperationType == OperationType.Store);

        Assert.Null(store.Destination);
        Assert.Equal(IrType.I64, ((ValueObject)store.Source1!).Type);
        Assert.Equal(5L, ((IntegerConstant)store.Source2!).Value);
    }

    [Fact]
    public void MultidimensionalSubscript_ScalesByRowSize()
    {
        var function = Main("int m[2][3]; return m[1][2];");
        var scales = Instructions(function)
            .Where(q => q.OperationType == OperationType.Multiply)
            .Select(q => ((IntegerConstant)q.Source2!).Value);

        // 外側は sizeof(int[3])、内側は sizeof(int)
        Assert.Equal([12L, 4L], scales);
    }
}
