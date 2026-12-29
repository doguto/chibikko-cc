using Chibikko.Common.Ir;
using Chibikko.Optimizer.Dag;

namespace Chibikko.Optimizer;

public sealed class CommonSubexpressionElimination : IOptimizationPass
{
    public void Run(Ir ir)
    {
        foreach (var block in ir.Functions.SelectMany(f => f.Blocks))
        {
            var dag = new BasicBlockDag();
            var instructions = block.Instructions
                .Select(q => Rewrite(dag, q))
                .OfType<Quadruple>()
                .ToList();

            block.Instructions.Clear();
            block.Instructions.AddRange(instructions);
        }
    }

    static Quadruple? Rewrite(BasicBlockDag dag, Quadruple quadruple)
    {
        // Store は Destination を持たず、メモリを書き換える副作用があるので何も定義しない
        if (quadruple.OperationType is OperationType.Param or OperationType.Store) return quadruple;

        // Load は間に Store があると同じアドレスでも値が変わるため、共通化しない
        if (quadruple.OperationType is OperationType.Call or OperationType.Load)
        {
            if (quadruple.Destination is ValueObject result) dag.Define(result, dag.Opaque(quadruple));
            return quadruple;
        }

        var destination = (ValueObject)quadruple.Destination!;
        if (quadruple.OperationType is OperationType.Assign)
        {
            dag.Define(destination, dag.GetOrCreateNode(quadruple.Source1!));
            return quadruple;
        }

        var node = dag.Interior(
            quadruple.OperationType,
            quadruple.Source1 is { } source1 ? dag.GetOrCreateNode(source1) : null,
            quadruple.Source2 is { } source2 ? dag.GetOrCreateNode(source2) : null
        );
        var holder = dag.Holder(node);
        dag.Define(destination, node);

        if (holder is null) return quadruple;
        if (ReferenceEquals(holder, destination)) return null;
        return new Quadruple
        {
            OperationType = OperationType.Assign,
            Destination = destination,
            Source1 = holder,
        };
    }
}
