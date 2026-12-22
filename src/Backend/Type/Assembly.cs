using Chibikko.Common.Ir;

namespace Chibikko.Backend.Type;

/// <summary>
/// 命令のサフィックス (b, w, l, q) と、それに対応する幅のレジスタ名を IrType から決める。
/// サフィックスとレジスタの幅は一致している必要があるため、Memory 同士・Operation 同士を組で使う。
/// </summary>
public static class AssemblySuffix
{
    // ---- メモリ上の幅: 型の大きさのまま読み書きする ----

    // 例: I8 の "mov" は movb
    public static string GetMemoryInstruction(this IrType type, string mnemonic) =>
        $"{mnemonic}{GetSuffix(type.GetWidth())}";

    // 例: I8 の rax は %al
    public static string GetMemoryRegisterName(this IrType type, Register register) =>
        register.ToSized(type.GetWidth()).ToName();

    // ---- 演算の幅: 4 byte 未満の整数は C の整数昇格に合わせて 32bit で演算する ----

    public static int GetOperationWidth(this IrType type) => type.GetWidth() == 8 ? 8 : 4;

    // 例: I8 の "add" は addl
    public static string GetOperationInstruction(this IrType type, string mnemonic) =>
        $"{mnemonic}{GetSuffix(type.GetOperationWidth())}";

    // 例: I8 の rax は %eax
    public static string GetOperationRegisterName(this IrType type, Register register) =>
        register.ToSized(type.GetOperationWidth()).ToName();

    // ---- メモリ上の幅から演算の幅への読み込み ----

    // 幅が同じなら mov、4 byte 未満は符号拡張する movs を使う。例: I32 は movl、I8 は movsbl
    // 読み込み先のレジスタ名は GetOperationRegisterName で得る
    public static string GetLoadInstruction(this IrType type)
    {
        if (type.GetWidth() == type.GetOperationWidth())
        {
            return type.GetMemoryInstruction("mov");
        }
        return $"movs{GetSuffix(type.GetWidth())}{GetSuffix(type.GetOperationWidth())}";
    }

    // https://gondow.github.io/linux-x86-64-programming/x86-list.html#%E5%91%BD%E4%BB%A4%E3%82%B5%E3%83%95%E3%82%A3%E3%83%83%E3%82%AF%E3%82%B9
    static char GetSuffix(int width) => width switch
    {
        1 => 'b',
        2 => 'w',
        4 => 'l',
        8 => 'q',
        _ => throw new NotSupportedException($"Unsupported width: {width}"),
    };
}
