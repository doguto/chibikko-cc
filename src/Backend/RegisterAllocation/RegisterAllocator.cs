using Chibikko.Backend.Type;
using Chibikko.Common.Ir;

namespace Chibikko.Backend.RegisterAllocation;

// 干渉グラフを彩色し、その色ごとに 1 つのレジスタを対応付ける
public sealed class RegisterAllocator(
    IReadOnlyList<Register> callerSavedRegisters,
    IReadOnlyList<Register> calleeSavedRegisters
)
{
    public RegisterAllocator() : this(
        RegisterGroup.CallerSavedAllocatableRegisters(),
        RegisterGroup.CalleeSavedAllocatableRegisters()
    )
    {
    }

    public AllocationResult Allocate(IrFunction function)
    {
        var graph = new InterferenceGraphBuilder().Build(function);
        new InterferenceGraphColorer().Color(graph, callerSavedRegisters.Count + calleeSavedRegisters.Count);

        Dictionary<int, List<ValueObject>> colorClasses = [];
        foreach (var variable in graph.Variables)
        {
            if (!graph.TryGetColor(variable, out var color)) continue;
            if (!colorClasses.TryGetValue(color, out var members)) colorClasses[color] = members = [];
            members.Add(variable);
        }

        // Call をまたぐ変数を含む色は callee-saved が必要になるため、その変数の使用回数が多い色から先に callee-saved を割り当てる
        Dictionary<int, Register> registers = [];
        Queue<Register> calleeSaved = new(calleeSavedRegisters);
        var needsCalleeSaved = colorClasses
            .Select(c => (Color: c.Key, Cost: c.Value.Where(graph.IsLiveAcrossCall).Sum(graph.AccessCount)))
            .Where(c => c.Cost > 0)
            .OrderByDescending(c => c.Cost)
            .Select(c => c.Color);
        foreach (var color in needsCalleeSaved)
        {
            if (!calleeSaved.TryDequeue(out var register)) break;
            registers[color] = register;
        }

        // 残りの色には caller-saved を優先して割り当てる。色の数はレジスタの総数以下なので必ず足りる
        Queue<Register> rest = new(callerSavedRegisters.Concat(calleeSaved));
        foreach (var color in colorClasses.Keys.Where(c => !registers.ContainsKey(c)).Order())
        {
            registers[color] = rest.Dequeue();
        }

        Dictionary<ValueObject, Location> locations = new(ReferenceEqualityComparer.Instance);
        foreach (var variable in graph.Variables)
        {
            // callee-saved を割り当てられなかった色で Call をまたぐ変数は、Call で値が壊れるためスタックに置く
            locations[variable] = graph.TryGetColor(variable, out var color)
                && !(graph.IsLiveAcrossCall(variable) && !calleeSavedRegisters.Contains(registers[color]))
                    ? new InRegister(registers[color])
                    : new OnStack();
        }

        return new AllocationResult(
            locations,
            locations.Values.OfType<InRegister>().Select(l => l.Register).ToHashSet(),
            new HashSet<ValueObject>(
                locations.Where(l => l.Key.IsTemporary && l.Value is OnStack).Select(l => l.Key),
                ReferenceEqualityComparer.Instance
            )
        );
    }
}
