using Chibikko.Backend;
using Chibikko.Common.Ir;

namespace Chibikko.Tests.Backend;

public class CodeGeneratorTests
{
    // 命令列を 1 ブロックの関数にして、アセンブリの各行を返す
    static List<string> Emit(List<StackObject> stackObjects, List<Quadruple> instructions, Operand? returnValue = null)
    {
        var function = new IrFunction("main", null);
        function.StackObjects.AddRange(stackObjects);
        function.Locals.AddRange(instructions.Select(q => q.DefinedVariable).OfType<Variable>().Distinct());

        var block = new BasicBlock("entry");
        block.Instructions.AddRange(instructions);
        block.SetTerminator(new Return(returnValue));
        function.Blocks.Add(block);

        var ir = new Ir();
        ir.Functions.Add(function);
        return new CodeGenerator().Emit(ir).Split('\n').Select(line => line.Trim()).ToList();
    }

    [Fact]
    public void GetStackObjectAddress_EmitsLeaq()
    {
        var stackObject = new StackObject(12, 4, "a");
        var address = new Variable(IrType.I64);

        var lines = Emit(
            [stackObject],
            [new Quadruple { OperationType = OperationType.GetStackObjectAddress, Destination = address, Source1 = stackObject }],
            address);

        Assert.Contains("leaq -12(%rbp), %r10", lines);
    }
}
