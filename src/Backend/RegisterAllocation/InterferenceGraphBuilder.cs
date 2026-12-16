using Chibikko.Common.Ir;

namespace Chibikko.Backend.RegisterAllocation;

public sealed class InterferenceGraphBuilder
{
    public InterferenceGraph Build(IrFunction function)
    {
        InterferenceGraph graph = new();
        var liveness = LivenessAnalysis.Analyze(function);

        // 引数はプロローグで一斉に書き込まれるため、入口で生存する変数と互いに干渉させる
        HashSet<Variable> entry = new(liveness.In(function.Blocks[0]), ReferenceEqualityComparer.Instance);
        entry.UnionWith(function.Parameters);
        foreach (var left in entry)
        {
            graph.AddNode(left);
            foreach (var right in entry) graph.AddEdge(left, right);
        }

        foreach (var block in function.Blocks)
        {
            // Call は Param で積んだ変数を Call 時点の置き場所から読むため、Param から Call まで生存させる
            List<Variable> arguments = [];
            foreach (var quadruple in block.Instructions)
            {
                var live = liveness.Out(quadruple);
                foreach (var use in quadruple.Uses) graph.CountAccess(use);

                if (quadruple.OperationType == OperationType.Call)
                {
                    foreach (var variable in live.Where(v => v != quadruple.Def)) graph.MarkLiveAcrossCall(variable);
                    arguments.Clear();
                }

                if (quadruple.Def is { } def)
                {
                    graph.CountAccess(def);
                    foreach (var other in live.Concat(arguments)) graph.AddEdge(def, other);
                    if (quadruple.OperationType != OperationType.Call && quadruple.Source1 is Variable source)
                    {
                        graph.AddPartner(def, source);
                    }
                }

                if (quadruple.OperationType == OperationType.Param) arguments.AddRange(quadruple.Uses);
            }

            foreach (var use in block.Terminator?.Uses ?? []) graph.CountAccess(use);
        }

        return graph;
    }
}
