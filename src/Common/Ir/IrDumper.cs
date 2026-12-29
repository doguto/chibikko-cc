using System.Globalization;
using System.Text;

namespace Chibikko.Common.Ir;

public static class IrDumper
{
    public static string Dump(Ir ir)
    {
        var builder = new StringBuilder();
        DumpFunctionTable(builder, ir);
        foreach (var function in ir.Functions)
        {
            builder.AppendLine();
            DumpFunction(builder, function);
        }
        return builder.ToString();
    }

    static void DumpFunctionTable(StringBuilder builder, Ir ir)
    {
        builder.AppendLine("function_table:");
        foreach (var function in ir.Functions)
        {
            var parameters = string.Join(", ", function.Parameters.Select(p => $"{p.Name}: {p.Type}"));
            builder.AppendLine($"  @{function.Name}({parameters}) -> {ReturnTypeName(function)}");
        }
    }

    static void DumpFunction(StringBuilder builder, IrFunction function)
    {
        var names = new Names();
        foreach (var variable in function.Parameters.Concat(function.Locals))
        {
            names.GetName(variable);
        }

        var parameters = string.Join(", ", function.Parameters.Select(p => $"{names.GetName(p)}: {p.Type}"));
        builder.AppendLine($"function @{function.Name}({parameters}) -> {ReturnTypeName(function)}");

        builder.AppendLine("  variable_table:");
        foreach (var variable in function.Parameters)
        {
            builder.AppendLine($"    {names.GetName(variable),-6} {variable.Type,-4} parameter");
        }
        foreach (var variable in function.Locals)
        {
            var kind = variable.Name is null ? "temporary" : "local";
            builder.AppendLine($"    {names.GetName(variable),-6} {variable.Type,-4} {kind}");
        }

        builder.AppendLine("  stack_objects:");
        foreach (var referenceObject in function.ReferenceObjects)
        {
            builder.AppendLine($"    {names.GetName(referenceObject),-6} size={referenceObject.Size} alignment={referenceObject.Alignment}");
        }

        var liveness = LivenessAnalysis.Analyze(function);
        var variables = function.Parameters.Concat(function.Locals).ToList();
        string LiveText(IReadOnlySet<ValueObject> live) =>
            string.Join(", ", variables.Where(live.Contains).Select(v => names.GetName(v)));

        builder.AppendLine("  body:");
        var rows = function.Blocks.SelectMany(b => b.Instructions).Select(q => QuadrupleFields(q, names)).ToList();
        var widths = Enumerable.Range(0, 3)
            .Select(i => rows.Select(row => row[i].Length).DefaultIfEmpty(0).Max() + 1)
            .ToArray();
        foreach (var block in function.Blocks)
        {
            var predecessors = block.Predecessors.Count == 0 ? "" : $"  ; predecessors = {string.Join(", ", block.Predecessors.Select(p => p.Name))}";
            builder.AppendLine($"  {block.Name}:{predecessors}");
            builder.AppendLine($"    ; live-in = {{{LiveText(liveness.In(block))}}}");
            foreach (var quadruple in block.Instructions)
            {
                var row = QuadrupleFields(quadruple, names);
                var aligned = Enumerable.Range(0, 3).Select(i => (row[i] + ",").PadRight(widths[i]));
                builder.AppendLine($"    ({string.Join(" ", aligned)} {row[3]})");
            }
            builder.AppendLine($"    {TerminatorText(block.Terminator, names)}");
            builder.AppendLine($"    ; live-out = {{{LiveText(liveness.Out(block))}}}");
        }
    }

    static string TerminatorText(Terminator? terminator, Names names) => terminator switch
    {
        Jump jump => $"jump {jump.Target.Name}",
        Branch branch => $"branch {names.GetName(branch.Condition)}, {branch.Then.Name}, {branch.Else.Name}",
        Return { Value: { } value } => $"return {names.GetName(value)}",
        Return => "return",
        null => "<no terminator>",
        _ => throw new NotSupportedException($"Unsupported terminator: {terminator.GetType().Name}"),
    };

    static string ReturnTypeName(IrFunction function) => function.ReturnType?.ToString() ?? "void";

    static string[] QuadrupleFields(Quadruple quadruple, Names names)
    {
        string GetNameOrPlaceholder(Operand? operand) => operand is null ? "_" : names.GetName(operand);

        return [quadruple.OperationType.ToString(), GetNameOrPlaceholder(quadruple.Destination), GetNameOrPlaceholder(quadruple.Source1), GetNameOrPlaceholder(quadruple.Source2)];
    }

    sealed class Names
    {
        readonly Dictionary<Operand, string> names = new(ReferenceEqualityComparer.Instance);
        int variableCount;
        int referenceObjectCount;

        public string GetName(Operand operand) => operand switch
        {
            ValueObject variable => names.TryGetValue(variable, out var name) ? name : names[variable] = CreateVariableName(variable),
            ReferenceObject referenceObject => names.TryGetValue(referenceObject, out var name) ? name : names[referenceObject] = $"#{referenceObjectCount++}.{referenceObject.Name}",
            IntegerConstant constant => $"{constant.Value}:{constant.Type}",
            FloatConstant constant => $"{constant.Value.ToString("R", CultureInfo.InvariantCulture)}:{constant.Type}",
            FunctionRef function => $"@{function.Function.Name}",
            _ => throw new NotSupportedException($"Unsupported operand: {operand.GetType().Name}"),
        };

        string CreateVariableName(ValueObject variable)
        {
            var id = variableCount++;
            return variable.Name is null ? $"%{id}" : $"%{id}.{variable.Name}";
        }
    }
}
