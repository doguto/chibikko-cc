using Chibikko.Backend.Type;
using Chibikko.Common.Ir;

namespace Chibikko.Tests.Backend;

public class AssemblySuffixTests
{
    [Theory]
    [InlineData(IrType.I8, "movb", "%al", "addl", "%eax", "movsbl")]
    [InlineData(IrType.I16, "movw", "%ax", "addl", "%eax", "movswl")]
    [InlineData(IrType.I32, "movl", "%eax", "addl", "%eax", "movl")]
    [InlineData(IrType.I64, "movq", "%rax", "addq", "%rax", "movq")]
    public void InstructionAndRegister_HaveSameWidth(
        IrType type,
        string memoryInstruction,
        string memoryRegister,
        string operationInstruction,
        string operationRegister,
        string loadInstruction
    )
    {
        Assert.Equal(memoryInstruction, type.GetMemoryInstruction("mov"));
        Assert.Equal(memoryRegister, type.GetMemoryRegisterName(Register.rax));
        Assert.Equal(operationInstruction, type.GetOperationInstruction("add"));
        Assert.Equal(operationRegister, type.GetOperationRegisterName(Register.rax));
        Assert.Equal(loadInstruction, type.GetLoadInstruction());
    }
}
