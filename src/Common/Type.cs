using System.Diagnostics;

namespace Chibikko.Common;

public enum BuiltinKind
{
    Void,
    Bool,
    Char,
    Int,
    Long,
    Float,
    Double,
}

/// <summary>
/// C の型。Clang の ASTContext と同様に型ごとのインスタンスは 1 つだけなので、参照の比較で同一判定できる。
/// </summary>
public abstract class CType
{
    public abstract int Size { get; }
    public abstract int Alignment { get; }
}

/// <summary>
/// C の組み込み型。
/// </summary>
public sealed class BuiltinType : CType
{
    public static readonly BuiltinType Void = new(BuiltinKind.Void, "void");
    public static readonly BuiltinType Bool = new(BuiltinKind.Bool, "bool");
    public static readonly BuiltinType Char = new(BuiltinKind.Char, "char");
    public static readonly BuiltinType Int = new(BuiltinKind.Int, "int");
    public static readonly BuiltinType Long = new(BuiltinKind.Long, "long");
    public static readonly BuiltinType Float = new(BuiltinKind.Float, "float");
    public static readonly BuiltinType Double = new(BuiltinKind.Double, "double");

    public BuiltinKind Kind { get; }
    public string Name { get; }

    BuiltinType(BuiltinKind kind, string name)
    {
        Kind = kind;
        Name = name;
    }

    public bool IsInteger => Kind is BuiltinKind.Bool or BuiltinKind.Char or BuiltinKind.Int or BuiltinKind.Long;
    public bool IsFloating => Kind is BuiltinKind.Float or BuiltinKind.Double;
    public bool IsArithmetic => IsInteger || IsFloating;

    public override int Size => Kind switch
    {
        BuiltinKind.Void => 0,
        BuiltinKind.Bool or BuiltinKind.Char => 1,
        BuiltinKind.Int or BuiltinKind.Float => 4,
        BuiltinKind.Long or BuiltinKind.Double => 8,
        _ => throw new UnreachableException($"Unknown BuiltinKind: {Kind}"),
    };

    public override int Alignment => Size;

    public override string ToString() => Name;

    // 整数拡張: int より小さい整数型は int として計算する
    public static BuiltinType Promote(BuiltinType type) =>
        type.Kind is BuiltinKind.Bool or BuiltinKind.Char ? Int : type;

    // 通常算術変換: 二項演算の両辺をそろえる型を決める
    public static BuiltinType UsualArithmeticConversion(BuiltinType left, BuiltinType right)
    {
        if (left == Double || right == Double)
        {
            return Double;
        }
        if (left == Float || right == Float)
        {
            return Float;
        }
        if (Promote(left) == Long || Promote(right) == Long)
        {
            return Long;
        }
        return Int;
    }
}

/// <summary>
/// ポインタ型。Clang の ASTContext::getPointerType と同様に、指す先の型ごとにインスタンスを 1 つにする。
/// </summary>
public sealed class PointerType : CType
{
    static readonly Dictionary<CType, PointerType> Cache = new(ReferenceEqualityComparer.Instance);

    public CType Pointee { get; }

    PointerType(CType pointee)
    {
        Pointee = pointee;
    }

    public static PointerType GetOrCreate(CType pointee)
    {
        lock (Cache)
        {
            if (!Cache.TryGetValue(pointee, out var type))
            {
                type = new PointerType(pointee);
                Cache[pointee] = type;
            }
            return type;
        }
    }

    public override int Size => 8;
    public override int Alignment => 8;

    public override string ToString() => $"{Pointee}*";
}

/// <summary>
/// 要素数が定数の配列型。Clang の ASTContext::getConstantArrayType と同様に、(要素型, 要素数) ごとにインスタンスを 1 つにする。
/// int a[2][3] は ArrayType(ArrayType(int, 3), 2) になる。
/// </summary>
public sealed class ArrayType : CType
{
    static readonly Dictionary<(CType Element, int Length), ArrayType> Cache = new();

    public CType Element { get; }
    public int Length { get; }

    ArrayType(CType element, int length)
    {
        Element = element;
        Length = length;
    }

    public static ArrayType GetOrCreate(CType element, int length)
    {
        lock (Cache)
        {
            if (!Cache.TryGetValue((element, length), out var type))
            {
                type = new ArrayType(element, length);
                Cache[(element, length)] = type;
            }
            return type;
        }
    }

    public override int Size => Element.Size * Length;
    public override int Alignment => Element.Alignment;

    // int[2][3] のように、外側の次元から順に並べる
    public override string ToString()
    {
        var element = Element;
        var dimensions = $"[{Length}]";
        while (element is ArrayType inner)
        {
            dimensions += $"[{inner.Length}]";
            element = inner.Element;
        }
        return $"{element}{dimensions}";
    }
}
