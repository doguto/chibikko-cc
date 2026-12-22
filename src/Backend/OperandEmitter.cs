using System.Text;
using Chibikko.Backend.Type;
using Chibikko.Common.Ir;
using Chibikko.Common.Utility;

namespace Chibikko.Backend;

sealed class OperandEmitter(StringBuilder code, FunctionCodegenContext context)
{
    // 定数は即値、変数は rbp 相対で読み込む。レジスタは型の演算幅の下位ビットのみ有効とする
    public void Load(Operand operand, Register register)
    {
        if (operand is Variable temp && GetAssignedRegister(temp) is { } source)
        {
            if (source != register) code.AppendNewIndentedLine($"movq {source.ToName()}, {register.ToName()}");
            return;
        }

        switch (operand)
        {
            case IntegerConstant constant:
                code.AppendNewIndentedLine($"movq ${constant.Value}, {register.ToName()}");
                break;
            case Variable variable:
                LoadVariableFromStack(variable, register);
                break;
            default:
                throw new NotSupportedException($"Unsupported Operand: {operand.GetType().Name}");
        }
    }

    // bp から offset 分ずらしたアドレスの内容をレジスタにコピーする
    // 4 byte 未満は 32bit に符号拡張して読み込む
    public void LoadVariableFromStack(Variable variable, Register register) =>
        LoadFromAddress($"{context.GetStackOffset(variable)}({Register.rbp.ToName()})", variable.Type, register);

    // address の内容を type の幅で読み込む。4 byte 未満は 32bit に符号拡張する
    public void LoadFromAddress(string address, IrType type, Register register)
    {
        var suffix = type.GetAssemblySuffix();
        var instruction = suffix is 'q' or 'l' ? $"mov{suffix}" : $"movs{suffix}l";
        code.AppendNewIndentedLine($"{instruction} {address}, {register.ToSized(type.GetOperationWidth()).ToName()}");
    }

    // レジスタ上の変数には 64bit のまま転送し、それ以外は変数の幅に合わせて rbp 相対で書き込む
    public void Store(Register source, Variable destination)
    {
        if (GetAssignedRegister(destination) is { } target)
        {
            if (source != target) code.AppendNewIndentedLine($"movq {source.ToName()}, {target.ToName()}");
            return;
        }
        StoreVariableToStack(source, destination);
    }

    public void StoreVariableToStack(Register source, Variable destination) =>
        StoreToAddress(source, destination.Type, $"{context.GetStackOffset(destination)}({Register.rbp.ToName()})");

    // レジスタの下位 type の幅を address に書き込む
    public void StoreToAddress(Register source, IrType type, string address)
    {
        code.AppendNewIndentedLine($"mov{type.GetAssemblySuffix()} {source.ToSized(type.GetWidth()).ToName()}, {address}");
    }

    public Register? GetAssignedRegister(Variable variable) =>
        context.Allocation.GetLocation(variable) is InRegister { Register: var register }
            ? register
            : null;

    public bool IsIn(Operand operand, Register register) =>
        operand is Variable variable && GetAssignedRegister(variable) == register;

    public string SourceOperand(Operand operand)
    {
        var width = GetIrType(operand).GetOperationWidth();
        switch (operand)
        {
            case IntegerConstant constant when constant.Value is >= int.MinValue and <= int.MaxValue:
                return $"${constant.Value}";
            case Variable variable when GetAssignedRegister(variable) is { } register:
                return register.ToSized(width).ToName();
            case Variable variable when variable.Type.GetWidth() == width:
                return $"{context.GetStackOffset(variable)}({Register.rbp.ToName()})";
            default:
                Load(operand, Register.rcx);
                return Register.rcx.ToSized(width).ToName();
        }
    }

    public static IrType GetIrType(Operand operand) => operand switch
    {
        Variable variable => variable.Type,
        Constant constant => constant.Type,
        _ => throw new NotSupportedException($"Unsupported Operand: {operand.GetType().Name}"),
    };
}
