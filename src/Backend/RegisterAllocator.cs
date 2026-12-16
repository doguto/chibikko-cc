using Chibikko.Backend.Type;
using Chibikko.Common.Ir;

namespace Chibikko.Backend;

// 関数全体の干渉グラフを彩色し、各変数に関数を通して 1 つの置き場所を割り当てる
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
        var liveness = LivenessAnalysis.Analyze(function);
        Dictionary<Variable, HashSet<Variable>> graph = new(ReferenceEqualityComparer.Instance);
        Dictionary<Variable, List<Variable>> partners = new(ReferenceEqualityComparer.Instance);
        Dictionary<Variable, int> costs = new(ReferenceEqualityComparer.Instance);
        HashSet<Variable> crossesCall = new(ReferenceEqualityComparer.Instance);

        void Touch(Variable variable)
        {
            if (graph.ContainsKey(variable)) return;
            graph[variable] = new(ReferenceEqualityComparer.Instance);
            partners[variable] = [];
            costs[variable] = 0;
        }

        void Interfere(Variable left, Variable right)
        {
            if (left == right) return;
            Touch(left);
            Touch(right);
            graph[left].Add(right);
            graph[right].Add(left);
        }

        // 引数はプロローグで一斉に書き込まれるため、入口で生存する変数と互いに干渉させる
        HashSet<Variable> entry = new(liveness.In(function.Blocks[0]), ReferenceEqualityComparer.Instance);
        entry.UnionWith(function.Parameters);
        foreach (var left in entry)
        {
            Touch(left);
            foreach (var right in entry) Interfere(left, right);
        }

        foreach (var block in function.Blocks)
        {
            // Call は Param で積んだ変数を Call 時点の置き場所から読むため、Param から Call まで生存させる
            List<Variable> arguments = [];
            foreach (var quadruple in block.Instructions)
            {
                var live = liveness.Out(quadruple);
                foreach (var use in quadruple.UsedVariables)
                {
                    Touch(use);
                    costs[use]++;
                }

                if (quadruple.OperationType == OperationType.Call)
                {
                    crossesCall.UnionWith(live.Where(v => v != quadruple.DefinedVariable));
                    arguments.Clear();
                }

                if (quadruple.DefinedVariable is { } def)
                {
                    Touch(def);
                    costs[def]++;
                    foreach (var other in live.Concat(arguments)) Interfere(def, other);
                    if (quadruple.OperationType != OperationType.Call && quadruple.Source1 is Variable source)
                    {
                        Touch(source);
                        partners[def].Add(source);
                        partners[source].Add(def);
                    }
                }

                if (quadruple.OperationType == OperationType.Param) arguments.AddRange(quadruple.UsedVariables);
            }

            foreach (var use in block.Terminator?.Uses ?? [])
            {
                Touch(use);
                costs[use]++;
            }
        }

        var allocatable = callerSavedRegisters.Concat(calleeSavedRegisters).ToList();
        HashSet<Variable> removed = new(ReferenceEqualityComparer.Instance);
        Stack<Variable> order = new();
        int Degree(Variable variable) => graph[variable].Count(n => !removed.Contains(n));

        while (removed.Count < graph.Count)
        {
            var remaining = graph.Keys.Where(v => !removed.Contains(v)).ToList();
            var next = remaining.FirstOrDefault(v => Degree(v) < allocatable.Count)
                ?? remaining.MinBy(v => (double)costs[v] / Degree(v))!;
            removed.Add(next);
            order.Push(next);
        }

        Dictionary<Variable, Register> colors = new(ReferenceEqualityComparer.Instance);
        while (order.TryPop(out var variable))
        {
            var taken = graph[variable].Where(colors.ContainsKey).Select(n => colors[n]).ToHashSet();
            var candidates = (crossesCall.Contains(variable) ? calleeSavedRegisters : allocatable)
                .Where(r => !taken.Contains(r))
                .ToList();
            if (candidates.Count == 0) continue;

            var preferred = partners[variable]
                .Where(colors.ContainsKey)
                .Select(p => colors[p])
                .Cast<Register?>()
                .FirstOrDefault(r => candidates.Contains(r!.Value));
            colors[variable] = preferred ?? candidates[0];
        }

        Dictionary<Variable, Location> locations = new(ReferenceEqualityComparer.Instance);
        foreach (var variable in graph.Keys)
        {
            locations[variable] = colors.TryGetValue(variable, out var register)
                ? new InRegister(register)
                : new OnStack();
        }

        return new AllocationResult(
            locations,
            colors.Values.ToHashSet(),
            new HashSet<Variable>(
                graph.Keys.Where(v => v.IsTemporary && !colors.ContainsKey(v)),
                ReferenceEqualityComparer.Instance
            )
        );
    }
}
