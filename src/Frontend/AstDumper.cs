using System.Text;
using Chibikko.Frontend.Type;

namespace Chibikko.Frontend;

public static class AstDumper
{
    public static string Dump(TranslationUnit unit)
    {
        var builder = new StringBuilder();
        builder.AppendLine("TranslationUnit");
        DumpChildren(builder, "", [.. unit.Functions.Select(f => (Node)new Ast(f))]);
        return builder.ToString();
    }

    abstract record Node;
    sealed record Ast(object Value) : Node;
    sealed record Group(string Header, List<Node> Children) : Node;

    static void DumpChildren(StringBuilder builder, string indent, List<Node> children)
    {
        for (var i = 0; i < children.Count; i++)
        {
            var last = i == children.Count - 1;
            builder.Append(indent).Append(last ? "`-" : "|-");
            DumpNode(builder, indent + (last ? "  " : "| "), children[i]);
        }
    }

    static void DumpNode(StringBuilder builder, string indent, Node node)
    {
        var (header, children) = node switch
        {
            Group group => (group.Header, group.Children),
            Ast ast => Describe(ast.Value),
            _ => throw new NotSupportedException($"Unsupported node: {node.GetType().Name}"),
        };
        builder.AppendLine(header);
        DumpChildren(builder, indent, children);
    }

    static (string Header, List<Node> Children) Describe(object value) => value switch
    {
        FunctionDeclaration f => (
            $"FunctionDeclaration {f.Name.Text} '{f.ResolvedReturnType} ({string.Join(", ", f.Parameters.Select(p => p.ResolvedType))})'",
            [.. f.Parameters.Select(p => new Ast(p)), new Ast(f.Body)]),
        ParameterDeclaration p => ($"ParameterDeclaration {p.Name.Text} '{p.ResolvedType}'", []),

        Block b => ("Block", [.. b.Statements.Select(s => new Ast(s))]),
        DeclarationStatement d => ($"DeclarationStatement {d.Name.Text} '{d.ResolvedType}'", Children(d.Initializer)),
        ReturnStatement r => ("ReturnStatement", Children(r.Value)),
        ExpressionStatement e => ("ExpressionStatement", Children(e.Expression)),
        IfStatement i => ("IfStatement", [new Ast(i.Condition), new Ast(i.Then), .. Children(i.Else)]),
        WhileStatement w => ("WhileStatement", [new Ast(w.Condition), new Ast(w.Body)]),
        ForStatement f => ("ForStatement", [
            Optional("Initializer", f.Initializer),
            Optional("Condition", f.Condition),
            Optional("Step", f.Step),
            new Ast(f.Body)]),

        LiteralExpression l => ($"{LiteralName(l.Token.Kind)} '{l.Type}' {l.Token.Text}", []),
        DeclarationReferenceExpression r => ($"DeclarationReferenceExpression '{r.Type}' {r.Name.Text}", []),
        CallExpression c => ($"CallExpression '{c.Type}' {c.Callee.Text}", [.. c.Arguments.Select(a => new Ast(a))]),
        UnaryExpression u => ($"UnaryExpression '{u.Type}' '{u.Operator.Text}'", [new Ast(u.Operand)]),
        BinaryExpression b => ($"BinaryExpression '{b.Type}' '{b.Operator.Text}'", [new Ast(b.Left), new Ast(b.Right)]),
        AssignmentExpression a => ($"AssignmentExpression '{a.Type}' '{a.Operator.Text}'", [new Ast(a.Target), new Ast(a.Value)]),
        ImplicitCastExpression c => ($"ImplicitCastExpression '{c.Type}' <{c.Kind}>", [new Ast(c.Operand)]),
        ArraySubscriptExpression s => ($"ArraySubscriptExpression '{s.Type}' lvalue", [new Ast(s.Base), new Ast(s.Index)]),

        _ => throw new NotSupportedException($"Unsupported AST node: {value.GetType().Name}"),
    };

    static List<Node> Children(object? value) => value is null ? [] : [new Ast(value)];

    static Node Optional(string label, Expression? expression) =>
        new Group(expression is null ? $"{label}: <null>" : $"{label}:", Children(expression));

    static string LiteralName(TokenKind kind) => kind switch
    {
        TokenKind.IntegerLiteral => "IntegerLiteral",
        TokenKind.FloatLiteral => "FloatingLiteral",
        TokenKind.CharLiteral => "CharacterLiteral",
        TokenKind.TrueKeyword or TokenKind.FalseKeyword => "BoolLiteral",
        _ => $"Literal({kind})",
    };
}
