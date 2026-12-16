using Chibikko.Common.Ir;

namespace Chibikko.Backend.RegisterAllocation;

public sealed class InterferenceGraph
{
    readonly Dictionary<Variable, HashSet<Variable>> neighbors = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<Variable, List<Variable>> partners = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<Variable, int> accessCounts = new(ReferenceEqualityComparer.Instance);
    readonly HashSet<Variable> liveAcrossCall = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<Variable, int> colors = new(ReferenceEqualityComparer.Instance);

    public IEnumerable<Variable> Variables => neighbors.Keys;

    public int Count => neighbors.Count;

    public IReadOnlySet<Variable> Neighbors(Variable variable) => neighbors[variable];

    public IReadOnlyList<Variable> Partners(Variable variable) => partners[variable];

    public int AccessCount(Variable variable) => accessCounts[variable];

    public bool IsLiveAcrossCall(Variable variable) => liveAcrossCall.Contains(variable);

    public bool TryGetColor(
        Variable variable,
        out int color
    ) => colors.TryGetValue(variable, out color);

    public void Paint(
        Variable variable,
        int color
    )
    {
        colors[variable] = color;
    }

    public void AddNode(Variable variable)
    {
        if (neighbors.ContainsKey(variable)) return;
        neighbors[variable] = new(ReferenceEqualityComparer.Instance);
        partners[variable] = [];
        accessCounts[variable] = 0;
    }

    public void AddEdge(
        Variable left,
        Variable right
    )
    {
        if (left == right) return;
        AddNode(left);
        AddNode(right);
        neighbors[left].Add(right);
        neighbors[right].Add(left);
    }

    public void AddPartner(
        Variable destination,
        Variable source
    )
    {
        AddNode(destination);
        AddNode(source);
        partners[destination].Add(source);
        partners[source].Add(destination);
    }

    public void CountAccess(Variable variable)
    {
        AddNode(variable);
        accessCounts[variable]++;
    }

    public void MarkLiveAcrossCall(Variable variable)
    {
        AddNode(variable);
        liveAcrossCall.Add(variable);
    }
}
