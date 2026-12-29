namespace Chibikko.Common.Ir;

public sealed class IrFunction(string name, IrType? returnType)
{
    public string Name { get; } = name;
    public IrType? ReturnType { get; } = returnType;
    public List<ValueObject> Parameters { get; } = [];
    public List<ValueObject> Locals { get; } = [];
    public List<ReferenceObject> ReferenceObjects { get; } = [];
    public List<BasicBlock> Blocks { get; } = [];
}
