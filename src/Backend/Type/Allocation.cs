using Chibikko.Common.Ir;

namespace Chibikko.Backend.Type;

public abstract record Location;

public sealed record InRegister(Register Register) : Location;

public sealed record OnStack : Location;

public sealed class AllocationResult(
    IReadOnlyDictionary<Variable, Location> locations,
    IReadOnlySet<Register> usedRegisters,
    IReadOnlySet<Variable> spilledTemps
)
{
    public IReadOnlySet<Register> UsedRegisters { get; } = usedRegisters;
    public IReadOnlySet<Variable> SpilledTemps { get; } = spilledTemps;

    public Location GetLocation(Variable variable) => locations.GetValueOrDefault(variable) ?? new OnStack();
}
