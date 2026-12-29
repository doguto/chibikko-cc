using Chibikko.Backend;
using Chibikko.Common.Ir;

namespace Chibikko.Tests.Backend;

public class CodeGeneratorTests
{
    // 命令列を 1 ブロックの関数にして、アセンブリの各行を返す
    static List<string> Emit(List<ReferenceObject> referenceObjects, List<Quadruple> instructions, Operand? returnValue = null)
    {
        var function = new IrFunction("main", null);
        function.ReferenceObjects.AddRange(referenceObjects);
        function.Locals.AddRange(instructions.Select(q => q.DefinedVariable).OfType<ValueObject>().Distinct());

        var block = new BasicBlock("entry");
        block.Instructions.AddRange(instructions);
        block.SetTerminator(new Return(returnValue));
        function.Blocks.Add(block);

        var ir = new Ir();
        ir.Functions.Add(function);
        return new CodeGenerator().Emit(ir).Split('\n').Select(line => line.Trim()).ToList();
    }

    [Fact]
    public void GetReferencedAddress_EmitsLeaq()
    {
        var referenceObject = new ReferenceObject(12, 4, "a");
        var address = new ValueObject(IrType.I64);

        var lines = Emit(
            [referenceObject],
            [new Quadruple { OperationType = OperationType.GetReferencedAddress, Destination = address, Source1 = referenceObject }],
            address);

        Assert.Contains("leaq -12(%rbp), %r10", lines);
    }

    [Theory]
    [InlineData(IrType.I8, "movb $5, (%r10)", "movsbl (%r10), %r10d")]
    [InlineData(IrType.I32, "movl $5, (%r10)", "movl (%r10), %r10d")]
    [InlineData(IrType.I64, "movq $5, (%r10)", "movq (%r10), %r10")]
    public void StoreAndLoad_UseWidthOfValue(IrType type, string expectedStore, string expectedLoad)
    {
        var referenceObject = new ReferenceObject(8, 8, "a");
        var address = new ValueObject(IrType.I64);
        var loaded = new ValueObject(type);

        var lines = Emit(
            [referenceObject],
            [
                new Quadruple { OperationType = OperationType.GetReferencedAddress, Destination = address, Source1 = referenceObject },
                new Quadruple { OperationType = OperationType.Store, Source1 = address, Source2 = new IntegerConstant(type, 5) },
                new Quadruple { OperationType = OperationType.Load, Destination = loaded, Source1 = address },
            ],
            loaded);

        Assert.Contains(expectedStore, lines);
        Assert.Contains(expectedLoad, lines);
    }

    [Fact]
    public void SignExtend_EmitsMovslq()
    {
        var index = new ValueObject(IrType.I32);
        var extended = new ValueObject(IrType.I64);

        var lines = Emit(
            [],
            [
                new Quadruple { OperationType = OperationType.Assign, Destination = index, Source1 = new IntegerConstant(IrType.I32, -1) },
                new Quadruple { OperationType = OperationType.SignExtend, Destination = extended, Source1 = index },
            ],
            extended);

        Assert.Contains("movslq %r10d, %r10", lines);
    }
}
