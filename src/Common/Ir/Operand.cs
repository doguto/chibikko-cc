namespace Chibikko.Common.Ir;

public abstract class Operand;

public class Variable(IrType type, string? name = null) : Operand
{
    public IrType Type { get; } = type;
    public string? Name { get; } = name;
    public bool IsTemporary => Name is null;
}

public abstract class Constant(IrType type) : Operand
{
    public IrType Type { get; } = type;
}

public class IntegerConstant(IrType type, long value) : Constant(type)
{
    public long Value { get; } = value;
}

public class FloatConstant(IrType type, double value) : Constant(type)
{
    public double Value { get; } = value;
}

public class FunctionRef(IrFunction function) : Operand
{
    public IrFunction Function { get; } = function;
}

// スタック上に確保するメモリ領域 (LLVM IR の alloca に相当)。配列など、Variable に収まらない値を置く
// 現れるのは GetStackObjectAddress の Source1 のみで、中身へのアクセスは Load / Store を経由する
// Variable ではないため、生存解析・レジスタ割り当ての対象にならない
public sealed class StackObject(int size, int alignment, string name) : Operand
{
    public int Size { get; } = size;
    public int Alignment { get; } = alignment;
    public string Name { get; } = name;
}
