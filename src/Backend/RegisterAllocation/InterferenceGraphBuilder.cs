using Chibikko.Common.Ir;

namespace Chibikko.Backend.RegisterAllocation;

public sealed class InterferenceGraphBuilder
{
    public InterferenceGraph Build(IrFunction function)
    {
        InterferenceGraph graph = new();
        var liveness = LivenessAnalysis.Analyze(function);

        // 引数はプロローグで一斉に書き込まれるため、入口で生存する変数と互いに干渉させる
        HashSet<ValueObject> entry = new(liveness.In(function.Blocks[0]), ReferenceEqualityComparer.Instance);
        entry.UnionWith(function.Parameters);
        foreach (var left in entry)
        {
            graph.AddNode(left);
            foreach (var right in entry)
            {
                graph.AddEdge(left, right);
            }
        }

        foreach (var block in function.Blocks)
        {
            // Call は Param で積んだ変数を Call 時点の置き場所から読むため、Param から Call まで生存させる
            List<ValueObject> arguments = [];
            foreach (var quadruple in block.Instructions)
            {
                // Spill のコスト見積もりのために、使用回数を記録する
                foreach (var use in quadruple.UsedVariables)
                {
                    graph.CountAccess(use);
                }

                var survivingVariables = liveness.Out(quadruple);
                if (quadruple.OperationType == OperationType.Call)
                {
                    // 関数の返り値を保存する変数以外で Call 命令の後も生存している変数は、 Call をまたいで生存する変数として記録する
                    // これらには優先して callee-saved のレジスタを割り当てる
                    foreach (var variable in survivingVariables.Where(v => v != quadruple.DefinedVariable))
                    {
                        graph.MarkLiveAcrossCall(variable);
                    }
                    arguments.Clear();
                }

                if (quadruple.DefinedVariable is { } def)
                {
                    graph.CountAccess(def);
                    foreach (var other in survivingVariables.Concat(arguments))
                    {
                        // 今定義した変数とその時点で生存している変数とで辺を結ぶ
                        graph.AddEdge(def, other);
                    }

                    // Source1 を演算先へ転送してから演算する命令は、同じレジスタなら転送を省略できる
                    if (quadruple.OperationType is OperationType.Assign
                            or OperationType.Add
                            or OperationType.Subtract
                            or OperationType.Multiply
                            or OperationType.Negate
                        && quadruple.Source1 is ValueObject source)
                    {
                        graph.AddPartner(def, source);
                    }
                }

                if (quadruple.OperationType == OperationType.Param) arguments.AddRange(quadruple.UsedVariables);
            }

            foreach (var use in block.Terminator?.Uses ?? [])
            {
                graph.CountAccess(use);
            }
        }

        return graph;
    }
}
