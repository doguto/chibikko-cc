using Chibikko.Common.Ir;

namespace Chibikko.Backend.Type;

public abstract record Location;

public sealed record InRegister(Register Register) : Location;

public sealed record OnStack : Location;

public sealed class AllocationResult(
    IReadOnlyDictionary<ValueObject, Location> locations,
    IReadOnlySet<Register> usedRegisters,
    IReadOnlySet<ValueObject> spilledTemps
)
{
    public IReadOnlySet<Register> UsedRegisters { get; } = usedRegisters;
    public IReadOnlySet<ValueObject> SpilledTemps { get; } = spilledTemps;

    public Location GetLocation(ValueObject variable) => locations.GetValueOrDefault(variable) ?? new OnStack();
}
