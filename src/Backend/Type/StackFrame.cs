using Chibikko.Common.Ir;

namespace Chibikko.Backend.Type;

public class StackFrame
{
    public const int MemoryArgumentsOffset = 16;
    public const int ReturnAddressOffset = 8;
    public const int PreviousBasePointerOffset = 0;
    public const int Alignment = 16;

    public required List<StackPiece> MemoryArguments { get; init; }
    public required List<StackPiece> RegisterParameters { get; init; }
    public required List<StackPiece> LocalVariables { get; init; }
    public required List<StackPiece> ReferenceObjects { get; init; }
    public required List<StackPiece> TemporaryVariables { get; init; }
    public List<Register> SavedRegisters { get; init; } = [];

    public int SavedRegisterOffset(int index) => PreviousBasePointerOffset - 8 * (index + 1);

    public int Size
    {
        get
        {
            var size = -Layout().Bottom;
            return (size + Alignment - 1) / Alignment * Alignment;
        }
    }

    StackLayout? layout;

    public int GetStackOffset(Variable owner)
    {
        if (!Layout().Offsets.TryGetValue(owner, out var offset))
        {
            throw new InvalidOperationException($"not found in stack frame: {owner.Name ?? "<temporary>"}");
        }
        return offset;
    }

    StackLayout Layout()
    {
        if (layout is not null) return layout;

        Dictionary<Variable, int> offsets = new(ReferenceEqualityComparer.Instance);

        var above = MemoryArgumentsOffset;
        foreach (var piece in MemoryArguments)
        {
            offsets[piece.Owner] = above;
            above += 8;
        }

        var below = PreviousBasePointerOffset - 8 * SavedRegisters.Count;
        foreach (var piece in RegisterParameters.Concat(LocalVariables).Concat(ReferenceObjects).Concat(TemporaryVariables))
        {
            // 下に伸ばしてから、アライメントの倍数に切り下げる
            below -= piece.Size;
            below = -((-below + piece.Alignment - 1) / piece.Alignment * piece.Alignment);
            offsets[piece.Owner] = below;
        }

        layout = new StackLayout(offsets, below);
        return layout;
    }
}

public record StackLayout(Dictionary<Variable, int> Offsets, int Bottom);

// スタック上に置く 1 つの領域
public record StackPiece(Variable Owner)
{
    public int Size => Owner.Size;
    public int Alignment => Owner.Alignment;
}
