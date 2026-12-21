using Chibikko.Common;

namespace Chibikko.Frontend.Type;

// translationUnit ::= function*
public sealed record TranslationUnit(List<FunctionDeclaration> Functions);

// function ::= type identifier "(" params? ")" block
public sealed record FunctionDeclaration(Token ReturnType, Token Name, List<ParameterDeclaration> Parameters, Block Body)
{
    public required CType ResolvedReturnType { get; init; }
}

public interface IVariableDeclaration
{
    Token Type { get; }
    Token Name { get; }
    CType ResolvedType { get; }
}

// params ::= type identifier ("," type identifier)*
public sealed record ParameterDeclaration(Token Type, Token Name) : IVariableDeclaration
{
    public required CType ResolvedType { get; init; }
}

// == 文 ==

public abstract record Statement;

// block ::= "{" statement* "}"
// Clang の CompoundStmt に相当する
public sealed record Block(List<Statement> Statements) : Statement;

// declaration ::= type identifier ("[" integer "]")* ("=" expression)? ";"
public sealed record DeclarationStatement(Token Type, Token Name, Expression? Initializer) : Statement, IVariableDeclaration
{
    public required CType ResolvedType { get; init; }
}

// "return" expression? ";"
public sealed record ReturnStatement(Token Keyword, Expression? Value) : Statement;

// expression ";"
public sealed record ExpressionStatement(Expression Expression) : Statement;

// ifStmt ::= "if" "(" expression ")" block ("else" (ifStmt | block))?
// Else は Block か、else if の場合は IfStatement
public sealed record IfStatement(Token Keyword, Expression Condition, Block Then, Statement? Else) : Statement;

// "while" "(" expression ")" block
public sealed record WhileStatement(Token Keyword, Expression Condition, Block Body) : Statement;

// "for" "(" expression? ";" expression? ";" expression? ")" block
public sealed record ForStatement(Token Keyword, Expression? Initializer, Expression? Condition, Expression? Step, Block Body) : Statement;

// == 式 ==

public abstract record Expression
{
    public required CType Type { get; init; }
    public virtual bool IsAddressable => false;
}

// primary ::= literal
// 整数・浮動小数点・文字・真偽値。種別は Token.Kind で区別する
public sealed record LiteralExpression(Token Token) : Expression;

// primary ::= identifier
// 変数の参照
public sealed record DeclarationReferenceExpression(Token Name) : Expression
{
    public IVariableDeclaration? Declaration { get; init; }
    public override bool IsAddressable => true;
}

// primary ::= identifier "(" arguments? ")"
// arguments ::= expression ("," expression)*
public sealed record CallExpression(Token Callee, List<Expression> Arguments) : Expression
{
    public FunctionDeclaration? Function { get; init; }
}

// postfix ::= primary "[" expression "]"
// Base は decay 済みのポインタ型、Index は変換しない整数型
public sealed record ArraySubscriptExpression(Expression Base, Token Bracket, Expression Index) : Expression
{
    public override bool IsAddressable => true;
}

// unary ::= ("+" | "-") unary
public sealed record UnaryExpression(Token Operator, Expression Operand) : Expression;

// equality ::= relational (("==" | "!=") relational)*
// relational ::= add (("<=" | ">=" | "<" | ">") add)*
// add ::= mul (("+" | "-") mul)*
// mul ::= unary (("*" | "/") unary)*
public sealed record BinaryExpression(Token Operator, Expression Left, Expression Right) : Expression;

// assign ::= equality "=" assign
public sealed record AssignmentExpression(Expression Target, Token Operator, Expression Value) : Expression;

// Sema が挿入する暗黙の型変換。変換先は Type
public sealed record ImplicitCastExpression(CastKind Kind, Expression Operand) : Expression;

// 暗黙の型変換の種類。Clang の CK_* に倣う
public enum CastKind
{
    ArrayToPointerDecay,  // int[3] → int*
    IntegralCast,         // int → long など
    IntegralToBoolean,    // int → bool
    IntegralToFloating,   // int → double など
    FloatingToIntegral,   // double → int など
    FloatingCast,         // float → double など
}
