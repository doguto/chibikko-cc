using Chibikko.Common.Ir;

namespace Chibikko.Backend.RegisterAllocation;

public sealed class InterferenceGraph
{
    readonly Dictionary<ValueObject, HashSet<ValueObject>> neighbors = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<ValueObject, List<ValueObject>> partners = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<ValueObject, int> accessCounts = new(ReferenceEqualityComparer.Instance);
    readonly HashSet<ValueObject> liveAcrossCall = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<ValueObject, int> colors = new(ReferenceEqualityComparer.Instance);

    public IEnumerable<ValueObject> Variables => neighbors.Keys;

    public int Count => neighbors.Count;

    public IReadOnlySet<ValueObject> Neighbors(ValueObject variable) => neighbors[variable];

    public IReadOnlyList<ValueObject> Partners(ValueObject variable) => partners[variable];

    public int AccessCount(ValueObject variable) => accessCounts[variable];

    public bool IsLiveAcrossCall(ValueObject variable) => liveAcrossCall.Contains(variable);

    public bool TryGetColor(
        ValueObject variable,
        out int color
    ) => colors.TryGetValue(variable, out color);

    public void Paint(
        ValueObject variable,
        int color
    )
    {
        colors[variable] = color;
    }

    public void AddNode(ValueObject variable)
    {
        if (neighbors.ContainsKey(variable)) return;
        neighbors[variable] = new(ReferenceEqualityComparer.Instance);
        partners[variable] = [];
        accessCounts[variable] = 0;
    }

    public void AddEdge(
        ValueObject left,
        ValueObject right
    )
    {
        if (left == right) return;
        AddNode(left);
        AddNode(right);
        neighbors[left].Add(right);
        neighbors[right].Add(left);
    }

    public void AddPartner(
        ValueObject destination,
        ValueObject source
    )
    {
        AddNode(destination);
        AddNode(source);
        partners[destination].Add(source);
        partners[source].Add(destination);
    }

    public void CountAccess(ValueObject variable)
    {
        AddNode(variable);
        accessCounts[variable]++;
    }

    public void MarkLiveAcrossCall(ValueObject variable)
    {
        AddNode(variable);
        liveAcrossCall.Add(variable);
    }
}
