using System.Diagnostics;
using System.Globalization;
using Chibikko.Common;
using Chibikko.Common.Ir;
using Chibikko.Common.Utility;
using Chibikko.Frontend.Type;

namespace Chibikko.Frontend;

public class IrGenerator
{
    // 関数 SymbolTable
    readonly Dictionary<string, IrFunction> functionsTable = new();

    public Ir Generate(TranslationUnit translationUnit)
    {
        Ir ir = new();
        foreach (var functionDeclaration in translationUnit.Functions)
        {
            // 関数呼び出しで不具合が生じないようにまず空の関数インスタンスを生成する.
            var returnType = functionDeclaration.ResolvedReturnType;
            IrType? irType = returnType == BuiltinType.Void ? null : returnType.ToIrType();
            IrFunction irFunction = new(functionDeclaration.Name.Text, irType);
            functionsTable[functionDeclaration.Name.Text] = irFunction;
            ir.Functions.Add(irFunction);
        }

        foreach (var functionDeclaration in translationUnit.Functions)
        {
            GenerateFunctionIr(functionsTable[functionDeclaration.Name.Text], functionDeclaration);
        }

        return ir;
    }

    void GenerateFunctionIr(IrFunction irFunction, FunctionDeclaration functionDeclaration)
    {
        FunctionContext context = new(irFunction);

        foreach (var parameter in functionDeclaration.Parameters)
        {
            var variable = new ValueObject(parameter.ResolvedType.ToIrType(), parameter.Name.Text);
            context.VariablesTable[parameter] = variable;
            irFunction.Parameters.Add(variable);
        }

        GenerateStatement(context, functionDeclaration.Body);
        if (context.CurrentBlock.Terminator is null)
        {
            Operand? value = irFunction.Name == "main" && irFunction.ReturnType is { } returnType ? new IntegerConstant(returnType, 0) : null;
            context.Terminate(new Return(value));
        }
    }

    void GenerateStatement(FunctionContext context, Statement statement)
    {
        switch (statement)
        {
            case Block block:
                foreach (var child in block.Statements)
                {
                    GenerateStatement(context, child);
                }
                break;
            case DeclarationStatement declaration:
                GenerateDeclaration(context, declaration);
                break;
            case ExpressionStatement { Expression: CallExpression call }:
                GenerateCall(context, call);
                break;
            case ExpressionStatement expressionStatement:
                GenerateExpression(context, expressionStatement.Expression);
                break;
            case ReturnStatement returnStatement:
                GenerateReturn(context, returnStatement);
                break;
            case IfStatement ifStatement:
                GenerateIf(context, ifStatement);
                break;
            case WhileStatement whileStatement:
                GenerateWhile(context, whileStatement);
                break;
            case ForStatement forStatement:
                GenerateFor(context, forStatement);
                break;
            default:
                throw new NotSupportedException($"Unsupported statement: {statement.GetType().Name}");
        }
    }

    void GenerateDeclaration(FunctionContext context, DeclarationStatement declaration)
    {
        // 配列は ValueObject ではなく ReferenceObject としてスタック上に確保する
        if (declaration.ResolvedType is ArrayType)
        {
            context.DeclareReferenceObject(declaration);
            return;
        }

        var variable = context.DeclareLocal(declaration);
        if (declaration.Initializer is null)
        {
            return;
        }

        var value = GenerateExpression(context, declaration.Initializer);
        context.Emit(new Quadruple { OperationType = OperationType.Assign, Destination = variable, Source1 = value });
    }

    void GenerateReturn(FunctionContext context, ReturnStatement returnStatement)
    {
        var value = returnStatement.Value is null ? null : GenerateExpression(context, returnStatement.Value);
        context.Terminate(new Return(value));
    }

    void GenerateIf(FunctionContext context, IfStatement ifStatement)
    {
        var thenBlock = context.NewBlock("if.then");
        var endBlock = context.NewBlock("if.end");
        var elseBlock = ifStatement.Else is null ? endBlock : context.NewBlock("if.else");

        var condition = GenerateExpression(context, ifStatement.Condition);
        context.EmitBranch(condition, thenBlock, elseBlock);

        context.SetInsertPoint(thenBlock);
        GenerateStatement(context, ifStatement.Then);
        context.EmitJump(endBlock);

        if (ifStatement.Else is not null)
        {
            context.SetInsertPoint(elseBlock);
            GenerateStatement(context, ifStatement.Else);
            context.EmitJump(endBlock);
        }

        context.SetInsertPoint(endBlock);
    }

    void GenerateWhile(FunctionContext context, WhileStatement whileStatement)
    {
        var conditionBlock = context.NewBlock("while.condition");
        var bodyBlock = context.NewBlock("while.body");
        var endBlock = context.NewBlock("while.end");

        context.EmitJump(conditionBlock);

        context.SetInsertPoint(conditionBlock);
        var condition = GenerateExpression(context, whileStatement.Condition);
        context.EmitBranch(condition, bodyBlock, endBlock);

        context.SetInsertPoint(bodyBlock);
        GenerateStatement(context, whileStatement.Body);
        context.EmitJump(conditionBlock);

        context.SetInsertPoint(endBlock);
    }

    void GenerateFor(FunctionContext context, ForStatement forStatement)
    {
        var conditionBlock = context.NewBlock("for.condition");
        var bodyBlock = context.NewBlock("for.body");
        var stepBlock = context.NewBlock("for.step");
        var endBlock = context.NewBlock("for.end");

        if (forStatement.Initializer is not null)
        {
            GenerateExpression(context, forStatement.Initializer);
        }
        context.EmitJump(conditionBlock);

        context.SetInsertPoint(conditionBlock);
        if (forStatement.Condition is not null)
        {
            var condition = GenerateExpression(context, forStatement.Condition);
            context.EmitBranch(condition, bodyBlock, endBlock);
        }
        else
        {
            context.EmitJump(bodyBlock);
        }

        context.SetInsertPoint(bodyBlock);
        GenerateStatement(context, forStatement.Body);
        context.EmitJump(stepBlock);

        context.SetInsertPoint(stepBlock);
        if (forStatement.Step is not null)
        {
            GenerateExpression(context, forStatement.Step);
        }
        context.EmitJump(conditionBlock);

        context.SetInsertPoint(endBlock);
    }

    Operand GenerateExpression(FunctionContext context, Expression expression)
    {
        return expression switch
        {
            LiteralExpression literal => GenerateLiteral(literal),
            DeclarationReferenceExpression reference => (ValueObject)context.VariablesTable[reference.Declaration!],
            CallExpression call => GenerateCall(context, call) ?? throw new InvalidOperationException($"void call used as value: {call.Callee.Text}"),
            UnaryExpression unary => GenerateUnary(context, unary),
            BinaryExpression binary => GenerateBinary(context, binary),
            AssignmentExpression assignment => GenerateAssignment(context, assignment),
            ArraySubscriptExpression subscript => GenerateLoad(context, subscript),
            ImplicitCastExpression { Kind: CastKind.ArrayToPointerDecay } cast => GenerateAddress(context, cast.Operand),
            ImplicitCastExpression cast => throw new NotSupportedException($"ImplicitCastExpression is not supported: {cast.Kind} ({cast.Operand.Type} -> {cast.Type})"),
            _ => throw new NotSupportedException($"Unsupported expression: {expression.GetType().Name}"),
        };
    }

    static Constant GenerateLiteral(LiteralExpression literal)
    {
        var token = literal.Token;
        var type = literal.Type.ToIrType();
        return token.Kind switch
        {
            TokenKind.IntegerLiteral => new IntegerConstant(type, long.Parse(token.Text.TrimEnd('l', 'L'), CultureInfo.InvariantCulture)),
            TokenKind.FloatLiteral => new FloatConstant(type, double.Parse(token.Text.TrimEnd('f', 'F'), CultureInfo.InvariantCulture)),
            TokenKind.CharLiteral => new IntegerConstant(type, LiteralUtility.ParseCharLiteral(token.Text)),
            TokenKind.TrueKeyword => new IntegerConstant(type, 1),
            TokenKind.FalseKeyword => new IntegerConstant(type, 0),
            _ => throw new UnreachableException($"Unknown literal: {token.Kind}"),
        };
    }

    Operand? GenerateCall(FunctionContext context, CallExpression call)
    {
        var arguments = call.Arguments.Select(argument => GenerateExpression(context, argument)).ToList();
        foreach (var argument in arguments)
        {
            context.Emit(new Quadruple { OperationType = OperationType.Param, Source1 = argument });
        }

        var function = functionsTable[call.Function!.Name.Text];
        var result = function.ReturnType is { } returnType ? context.NewTemporary(returnType) : null;
        context.Emit(new Quadruple
        {
            OperationType = OperationType.Call,
            Destination = result,
            Source1 = new FunctionRef(function),
        });
        return result;
    }

    Operand GenerateUnary(FunctionContext context, UnaryExpression unary)
    {
        var operand = GenerateExpression(context, unary.Operand);
        if (unary.Operator.Kind is TokenKind.Plus)
        {
            return operand;
        }

        var result = context.NewTemporary(unary.Type.ToIrType());
        context.Emit(new Quadruple { OperationType = OperationType.Negate, Destination = result, Source1 = operand });
        return result;
    }

    Operand GenerateBinary(FunctionContext context, BinaryExpression binary)
    {
        var left = GenerateExpression(context, binary.Left);
        var right = GenerateExpression(context, binary.Right);
        var result = context.NewTemporary(binary.Type.ToIrType());
        context.Emit(new Quadruple
        {
            OperationType = binary.Operator.Kind.ToOperationType(),
            Destination = result,
            Source1 = left,
            Source2 = right,
        });
        return result;
    }

    // 左辺値のアドレスを I64 で返す
    Operand GenerateAddress(FunctionContext context, Expression expression)
    {
        switch (expression)
        {
            case DeclarationReferenceExpression reference:
                {
                    var address = context.NewTemporary(IrType.I64);
                    context.Emit(new Quadruple
                    {
                        OperationType = OperationType.GetReferencedAddress,
                        Destination = address,
                        Source1 = (ReferenceObject)context.VariablesTable[reference.Declaration!],
                    });
                    return address;
                }
            case ArraySubscriptExpression subscript:
                {
                    // &base[index] = base + index * sizeof(要素)
                    var @base = GenerateExpression(context, subscript.Base);
                    var index = GenerateSignExtendedIndex(context, GenerateExpression(context, subscript.Index));
                    var offset = context.NewTemporary(IrType.I64);
                    context.Emit(new Quadruple
                    {
                        OperationType = OperationType.Multiply,
                        Destination = offset,
                        Source1 = index,
                        Source2 = new IntegerConstant(IrType.I64, subscript.Type.Size),
                    });
                    var address = context.NewTemporary(IrType.I64);
                    context.Emit(new Quadruple
                    {
                        OperationType = OperationType.Add,
                        Destination = address,
                        Source1 = @base,
                        Source2 = offset,
                    });
                    return address;
                }
            default:
                throw new UnreachableException($"Expression has no address: {expression.GetType().Name}");
        }
    }

    // ポインタ (I64) に足すため、添字を I64 にそろえる。定数はその場で I64 の定数にする
    static Operand GenerateSignExtendedIndex(FunctionContext context, Operand index)
    {
        if (index is IntegerConstant constant) return new IntegerConstant(IrType.I64, constant.Value);
        if (GetOperandType(index) == IrType.I64) return index;

        var extended = context.NewTemporary(IrType.I64);
        context.Emit(new Quadruple { OperationType = OperationType.SignExtend, Destination = extended, Source1 = index });
        return extended;
    }

    static IrType GetOperandType(Operand operand) => operand switch
    {
        ValueObject variable => variable.Type,
        Constant constant => constant.Type,
        _ => throw new UnreachableException($"Operand has no type: {operand.GetType().Name}"),
    };

    Operand GenerateLoad(FunctionContext context, ArraySubscriptExpression subscript)
    {
        var address = GenerateAddress(context, subscript);
        var result = context.NewTemporary(subscript.Type.ToIrType());
        context.Emit(new Quadruple { OperationType = OperationType.Load, Destination = result, Source1 = address });
        return result;
    }

    Operand GenerateAssignment(FunctionContext context, AssignmentExpression assignment)
    {
        if (assignment.Target is ArraySubscriptExpression subscript)
        {
            var address = GenerateAddress(context, subscript);
            var stored = GenerateExpression(context, assignment.Value);
            context.Emit(new Quadruple { OperationType = OperationType.Store, Source1 = address, Source2 = stored });
            return stored;
        }

        var target = (ValueObject)context.VariablesTable[((DeclarationReferenceExpression)assignment.Target).Declaration!];
        var value = GenerateExpression(context, assignment.Value);
        context.Emit(new Quadruple { OperationType = OperationType.Assign, Destination = target, Source1 = value });
        return target;
    }
}
