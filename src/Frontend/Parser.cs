using Chibikko.Common;
using Chibikko.Frontend.Type;

namespace Chibikko.Frontend;

public sealed class Parser(Lexer lexer, SemanticAnalyzer semanticAnalyzer)
{
    readonly TokenStream tokens = new(lexer);
    readonly SemanticAnalyzer semanticAnalyzer = semanticAnalyzer;

    public TranslationUnit Parse() => TranslationUnit();

    // translationUnit ::= function*
    TranslationUnit TranslationUnit()
    {
        var functions = new List<FunctionDeclaration>();
        while (tokens.Peek().Kind is not TokenKind.EndOfFile)
        {
            functions.Add(Function());
        }
        return semanticAnalyzer.ActOnTranslationUnit(functions);
    }

    // function ::= type identifier "(" params? ")" block
    FunctionDeclaration Function()
    {
        var returnType = Type();
        var name = tokens.Expect(TokenKind.Identifier);
        tokens.Expect(TokenKind.LeftParen);
        List<ParameterDeclaration> parameters = tokens.Peek().Kind is TokenKind.RightParen ? [] : Parameters();
        tokens.Expect(TokenKind.RightParen);
        var signature = semanticAnalyzer.ActOnStartOfFunctionDefinition(returnType, name, parameters);
        return semanticAnalyzer.ActOnFinishFunctionBody(signature, Block());
    }

    // params ::= type identifier ("," type identifier)*
    List<ParameterDeclaration> Parameters()
    {
        var parameters = new List<ParameterDeclaration>();
        do
        {
            var type = Type();
            parameters.Add(semanticAnalyzer.ActOnParameterDeclaration(type, tokens.Expect(TokenKind.Identifier)));
        } while (TryConsume(TokenKind.Comma));
        return parameters;
    }

    // block ::= "{" statement* "}"
    Block Block()
    {
        tokens.Expect(TokenKind.LeftBrace);
        semanticAnalyzer.ActOnStartOfBlock();
        var statements = new List<Statement>();
        while (tokens.Peek().Kind is not TokenKind.RightBrace)
        {
            statements.Add(Statement());
        }
        tokens.Expect(TokenKind.RightBrace);
        return semanticAnalyzer.ActOnBlock(statements);
    }

    // statement ::= declaration ";"
    //             | "return" expression? ";"
    //             | expression ";"
    //             | ifStmt
    //             | "while" "(" expression ")" block
    //             | "for" "(" expression? ";" expression? ";" expression? ")" block
    Statement Statement()
    {
        var token = tokens.Peek();
        switch (token.Kind)
        {
            case TokenKind.IfKeyword:
                return IfStatement();

            case TokenKind.ReturnKeyword:
                {
                    tokens.Consume();
                    var value = tokens.Peek().Kind is TokenKind.Semicolon ? null : Expression();
                    tokens.Expect(TokenKind.Semicolon);
                    return semanticAnalyzer.ActOnReturnStatement(token, value);
                }

            case TokenKind.WhileKeyword:
                {
                    tokens.Consume();
                    tokens.Expect(TokenKind.LeftParen);
                    var condition = Expression();
                    tokens.Expect(TokenKind.RightParen);
                    return semanticAnalyzer.ActOnWhileStatement(token, condition, Block());
                }

            case TokenKind.ForKeyword:
                {
                    tokens.Consume();
                    tokens.Expect(TokenKind.LeftParen);
                    var initializer = OptionalExpression(TokenKind.Semicolon);
                    tokens.Expect(TokenKind.Semicolon);
                    var condition = OptionalExpression(TokenKind.Semicolon);
                    tokens.Expect(TokenKind.Semicolon);
                    var step = OptionalExpression(TokenKind.RightParen);
                    tokens.Expect(TokenKind.RightParen);
                    return semanticAnalyzer.ActOnForStatement(token, initializer, condition, step, Block());
                }
        }

        if (IsTypeKeyword(token.Kind))
        {
            var declaration = Declaration();
            tokens.Expect(TokenKind.Semicolon);
            return declaration;
        }

        var expression = Expression();
        tokens.Expect(TokenKind.Semicolon);
        return semanticAnalyzer.ActOnExpressionStatement(expression);
    }

    // ifStmt ::= "if" "(" expression ")" block ("else" (ifStmt | block))?
    Statement IfStatement()
    {
        var keyword = tokens.Expect(TokenKind.IfKeyword);
        tokens.Expect(TokenKind.LeftParen);
        var condition = Expression();
        tokens.Expect(TokenKind.RightParen);
        var then = Block();

        Statement? elseBranch = null;
        if (TryConsume(TokenKind.ElseKeyword))
        {
            elseBranch = tokens.Peek().Kind is TokenKind.IfKeyword ? IfStatement() : Block();
        }
        return semanticAnalyzer.ActOnIfStatement(keyword, condition, then, elseBranch);
    }

    // declaration ::= type identifier ("[" integer "]")* ("=" expression)?
    Statement Declaration()
    {
        var type = Type();
        var name = tokens.Expect(TokenKind.Identifier);
        List<Token> lengths = [];
        while (TryConsume(TokenKind.LeftBracket))
        {
            lengths.Add(tokens.Expect(TokenKind.IntegerLiteral));
            tokens.Expect(TokenKind.RightBracket);
        }
        var initializer = TryConsume(TokenKind.Assign) ? Expression() : null;
        return semanticAnalyzer.ActOnDeclarationStatement(
            type,
            name,
            lengths,
            initializer
        );
    }

    // expression ::= assign
    Expression Expression() => Assignment();

    // assign ::= equality ("=" assign)?
    Expression Assignment()
    {
        // 左辺を読んでから代入かを決める。左辺値かどうかは SemanticAnalyzer が検査する
        var target = Equality();
        if (tokens.Peek().Kind is not TokenKind.Assign) return target;

        var operatorToken = tokens.Consume();
        return semanticAnalyzer.ActOnAssignment(target, operatorToken, Assignment());
    }

    // equality ::= relational (("==" | "!=") relational)*
    Expression Equality() => LeftAssociative(Relational, TokenKind.EqualEqual, TokenKind.NotEqual);

    // relational ::= add (("<=" | ">=" | "<" | ">") add)*
    Expression Relational() => LeftAssociative(Additive, TokenKind.LessEqual, TokenKind.GreaterEqual, TokenKind.Less, TokenKind.Greater);

    // add ::= mul (("+" | "-") mul)*
    Expression Additive() => LeftAssociative(Multiplicative, TokenKind.Plus, TokenKind.Minus);

    // mul ::= unary (("*" | "/") unary)*
    Expression Multiplicative() => LeftAssociative(Unary, TokenKind.Star, TokenKind.Slash);

    // unary ::= ("+" | "-") unary | postfix
    Expression Unary()
    {
        var kind = tokens.Peek().Kind;
        if (kind is TokenKind.Plus or TokenKind.Minus)
        {
            var operatorToken = tokens.Consume();
            return semanticAnalyzer.ActOnUnaryOperator(operatorToken, Unary());
        }
        return Postfix();
    }

    // postfix ::= primary ("[" expression "]")*
    Expression Postfix()
    {
        var expression = Primary();
        while (tokens.Peek().Kind is TokenKind.LeftBracket)
        {
            var bracket = tokens.Consume();
            var index = Expression();
            tokens.Expect(TokenKind.RightBracket);
            expression = semanticAnalyzer.ActOnArraySubscript(expression, bracket, index);
        }
        return expression;
    }

    // primary ::= literal
    //           | identifier ("(" arguments? ")")?
    //           | "(" expression ")"
    Expression Primary()
    {
        var token = tokens.Peek();
        switch (token.Kind)
        {
            case TokenKind.IntegerLiteral:
            case TokenKind.FloatLiteral:
            case TokenKind.CharLiteral:
            case TokenKind.TrueKeyword:
            case TokenKind.FalseKeyword:
                return semanticAnalyzer.ActOnLiteral(tokens.Consume());

            case TokenKind.Identifier:
                {
                    tokens.Consume();
                    if (!TryConsume(TokenKind.LeftParen))
                    {
                        return semanticAnalyzer.ActOnDeclarationReference(token);
                    }
                    List<Expression> arguments = tokens.Peek().Kind is TokenKind.RightParen ? [] : Arguments();
                    tokens.Expect(TokenKind.RightParen);
                    return semanticAnalyzer.ActOnCall(token, arguments);
                }

            case TokenKind.LeftParen:
                {
                    tokens.Consume();
                    var expression = Expression();
                    tokens.Expect(TokenKind.RightParen);
                    return expression;
                }

            default:
                throw new CompileException($"expected expression, found {token.Kind}", token.Offset);
        }
    }

    // arguments ::= expression ("," expression)*
    List<Expression> Arguments()
    {
        var arguments = new List<Expression>();
        do
        {
            arguments.Add(Expression());
        } while (TryConsume(TokenKind.Comma));
        return arguments;
    }

    // type ::= "int" | "long" | "void" | "bool" | "char" | "float" | "double"
    Token Type()
    {
        var token = tokens.Peek();
        if (!IsTypeKeyword(token.Kind))
        {
            throw new CompileException($"expected type, found {token.Kind}", token.Offset);
        }
        return tokens.Consume();
    }

    // ---- 補助 ----

    // 左結合の二項演算: operand (operator operand)*
    Expression LeftAssociative(Func<Expression> parseOperand, params TokenKind[] operators)
    {
        var left = parseOperand();
        while (operators.Contains(tokens.Peek().Kind))
        {
            var operatorToken = tokens.Consume();
            left = semanticAnalyzer.ActOnBinaryOperator(operatorToken, left, parseOperand());
        }
        return left;
    }

    // for の各節のように、終端 Token が来たら省略とみなす式
    Expression? OptionalExpression(TokenKind terminator) =>
        tokens.Peek().Kind == terminator ? null : Expression();

    bool TryConsume(TokenKind kind)
    {
        if (tokens.Peek().Kind != kind)
        {
            return false;
        }
        tokens.Consume();
        return true;
    }

    static bool IsTypeKeyword(TokenKind kind) => kind is
        TokenKind.IntKeyword or TokenKind.LongKeyword or TokenKind.VoidKeyword or TokenKind.BoolKeyword
        or TokenKind.CharKeyword or TokenKind.FloatKeyword or TokenKind.DoubleKeyword;
}
