using Chibikko.Common.Ir;

namespace Chibikko.Backend.RegisterAllocation;

public sealed class InterferenceGraphColorer
{
    public void Color(
        InterferenceGraph graph,
        int colorCount
    )
    {
        Dictionary<ValueObject, int> degrees = new(ReferenceEqualityComparer.Instance);
        HashSet<ValueObject> simplifyWorklist = new(ReferenceEqualityComparer.Instance);
        HashSet<ValueObject> spillWorklist = new(ReferenceEqualityComparer.Instance);

        foreach (var variable in graph.Variables)
        {
            degrees[variable] = graph.Neighbors(variable).Count;
            if (degrees[variable] < colorCount)
            {
                // 次数が K 未満の変数は隣接変数がどう塗られても必ず色が残るため、後回しにできる
                simplifyWorklist.Add(variable);
            }
            else
            {
                spillWorklist.Add(variable);
            }
        }

        HashSet<ValueObject> removed = new(ReferenceEqualityComparer.Instance);
        Stack<ValueObject> selectStack = new();

        // 外せる変数から順にグラフから外してスタックに積み、外せなければ Spill 候補を外す
        while (simplifyWorklist.Count > 0 || spillWorklist.Count > 0)
        {
            ValueObject node;
            if (simplifyWorklist.Count > 0)
            {
                node = simplifyWorklist.First();
                simplifyWorklist.Remove(node);
            }
            else
            {
                // 使用回数が少なく多くの変数と干渉するものほど、Spill したときの損失が小さい
                node = spillWorklist.MinBy(v => (double)graph.AccessCount(v) / degrees[v])!;
                spillWorklist.Remove(node);
            }

            removed.Add(node);
            selectStack.Push(node);

            // 削除されたノードに隣接するノードは次数が変わるので、再度次数を確認して調整する
            foreach (var neighbor in graph.Neighbors(node).Where(n => !removed.Contains(n)))
            {
                // 次数が K を下回った変数は外せるようになる
                if (degrees[neighbor]-- != colorCount) continue;

                spillWorklist.Remove(neighbor);
                simplifyWorklist.Add(neighbor);
            }
        }

        // 外した順の逆に塗る。Spill 候補も塗れるなら塗り、塗れなければ色を付けない
        while (selectStack.TryPop(out var node))
        {
            HashSet<int> taken = [];
            foreach (var neighbor in graph.Neighbors(node))
            {
                if (graph.TryGetColor(neighbor, out var color)) taken.Add(color);
            }

            var candidates = Enumerable.Range(0, colorCount).Where(c => !taken.Contains(c)).ToList();
            if (candidates.Count == 0) continue;

            // Partner と同じ色なら転送を省略できるため優先する
            int? preferred = null;
            foreach (var partner in graph.Partners(node))
            {
                if (graph.TryGetColor(partner, out var color) && candidates.Contains(color))
                {
                    preferred = color;
                    break;
                }
            }

            // Partner が未彩色なら、Partner が後で同じ色を選べるよう、Partner の隣接変数が使う色を避ける
            HashSet<int> partnerTaken = [];
            foreach (var partner in graph.Partners(node).Where(p => !graph.TryGetColor(p, out _)))
            {
                foreach (var neighbor in graph.Neighbors(partner))
                {
                    if (graph.TryGetColor(neighbor, out var color)) partnerTaken.Add(color);
                }
            }

            graph.Paint(node, preferred ?? candidates.FirstOrDefault(c => !partnerTaken.Contains(c), candidates[0]));
        }

        // 塗る順番の都合で Partner と色が分かれた変数は、隣接変数とぶつからなければ Partner の色に塗り替える
        // 同じ色の Partner が増えるときだけ塗り替えるため、必ず停止する
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var variable in graph.Variables)
            {
                if (!graph.TryGetColor(variable, out var color)) continue;

                var partnerColors = graph.Partners(variable)
                    .Select(p => graph.TryGetColor(p, out var c) ? c : -1)
                    .Where(c => c >= 0)
                    .ToList();
                var best = partnerColors
                    .Where(c => !graph.Neighbors(variable).Any(n => graph.TryGetColor(n, out var nc) && nc == c))
                    .GroupBy(c => c)
                    .MaxBy(g => g.Count());
                if (best is null || best.Count() <= partnerColors.Count(c => c == color)) continue;

                graph.Paint(variable, best.Key);
                changed = true;
            }
        }
    }
}
