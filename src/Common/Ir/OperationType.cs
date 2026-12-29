using System.Diagnostics;
using Chibikko.Frontend.Type;

namespace Chibikko.Common.Ir;

public enum OperationType
{
    Assign,

    Add,
    Subtract,
    Multiply,
    Divide,
    Negate,

    Equal,
    NotEqual,
    LessThan,
    LessThanOrEqual,
    GreaterThan,
    GreaterThanOrEqual,

    Param,              // 関数呼び出しの際には Parameter を Param で Call の前に宣言する
    Call,

    SignExtend,         // (SignExtend, destination:I64, source, _) 添字を I64 に符号拡張する

    GetReferencedAddress, // (GetReferencedAddress, destination:I64, referenceObject, _) ReferenceObject の先頭アドレス
    Load,               // (Load, destination, pointer, _) destination = *pointer (幅は destination の型)
    Store,              // (Store, _, pointer, value) *pointer = value (幅は value の型)
}

public static class OperationTypeExtension
{
    public static OperationType ToOperationType(this TokenKind kind) => kind switch
    {
        TokenKind.Plus => OperationType.Add,
        TokenKind.Minus => OperationType.Subtract,
        TokenKind.Star => OperationType.Multiply,
        TokenKind.Slash => OperationType.Divide,
        TokenKind.EqualEqual => OperationType.Equal,
        TokenKind.NotEqual => OperationType.NotEqual,
        TokenKind.Less => OperationType.LessThan,
        TokenKind.LessEqual => OperationType.LessThanOrEqual,
        TokenKind.Greater => OperationType.GreaterThan,
        TokenKind.GreaterEqual => OperationType.GreaterThanOrEqual,
        _ => throw new UnreachableException($"Unknown binary operator: {kind}"),
    };
}
