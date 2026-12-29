namespace Chibikko.Common.Ir;

public abstract class Operand;

public abstract class Variable(string? name) : Operand
{
    public string? Name { get; } = name;
    public abstract int Size { get; }
    public abstract int Alignment { get; }
}

// レジスタかスタックに置かれるスカラ値。生存解析・レジスタ割り当ての対象になる
public sealed class ValueObject(IrType type, string? name = null) : Variable(name)
{
    public IrType Type { get; } = type;
    public bool IsTemporary => Name is null;
    public override int Size => Type.GetWidth();
    public override int Alignment => Type.GetWidth();
}

// スタック上に確保するメモリ領域 (LLVM IR の alloca に相当)。配列など、ValueObject に収まらない値を置く
// 現れるのは GetReferencedAddress の Source1 のみで、中身へのアクセスは Load / Store を経由する
// 生存解析・レジスタ割り当ての対象にならない
public sealed class ReferenceObject(int size, int alignment, string name) : Variable(name)
{
    public override int Size { get; } = size;
    public override int Alignment { get; } = alignment;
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
