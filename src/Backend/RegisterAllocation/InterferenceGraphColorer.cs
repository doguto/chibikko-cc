using Chibikko.Common.Ir;

namespace Chibikko.Backend.RegisterAllocation;

public sealed class InterferenceGraphColorer
{
    public void Color(
        InterferenceGraph graph,
        int colorCount
    )
    {
        HashSet<Variable> removed = new(ReferenceEqualityComparer.Instance);
        Stack<Variable> order = new();

        while (removed.Count < graph.Count)
        {
            var remainingVariables = graph.Variables.Where(v => !removed.Contains(v)).ToList();
            var nextRemovableVariable = remainingVariables.FirstOrDefault(v => Degree(graph, removed, v) < colorCount)
                ?? remainingVariables.MinBy(v => (double)graph.AccessCount(v) / Degree(graph, removed, v))!;

            removed.Add(nextRemovableVariable);
            order.Push(nextRemovableVariable);
        }

        while (order.TryPop(out var variable))
        {
            HashSet<int> taken = [];
            foreach (var neighbor in graph.Neighbors(variable))
            {
                if (graph.TryGetColor(neighbor, out var color)) taken.Add(color);
            }

            var candidates = Enumerable.Range(0, colorCount).Where(c => !taken.Contains(c)).ToList();
            if (candidates.Count == 0) continue;

            int? preferred = null;
            foreach (var partner in graph.Partners(variable))
            {
                if (graph.TryGetColor(partner, out var color) && candidates.Contains(color))
                {
                    preferred = color;
                    break;
                }
            }

            graph.Paint(variable, preferred ?? candidates[0]);
        }
    }

    static int Degree(
        InterferenceGraph graph,
        HashSet<Variable> removed,
        Variable variable
    )
    {
        return graph.Neighbors(variable).Count(n => !removed.Contains(n));
    }
}
