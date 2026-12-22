using Chibikko.Backend.Type;
using Chibikko.Common.Ir;

namespace Chibikko.Backend;

public class StackFramer
{
    public StackFrame GenerateStackFrameInfo(IrFunction irFunction, AllocationResult allocation)
    {
        var registerCount = RegisterGroup.IntArgumentRegisters().Count;
        List<StackPiece> parameters = irFunction.Parameters.Select(x => StackPiece.CreateFromVariable(x)).ToList();
        List<StackPiece> registerParameters = parameters.Take(registerCount).ToList();
        List<StackPiece> memoryArguments = parameters.Skip(registerCount).ToList();
        List<StackPiece> localVariables = irFunction.Locals.Where(x => !x.IsTemporary).Select(x => StackPiece.CreateFromVariable(x)).ToList();
        List<StackPiece> temporaryVariables = irFunction.Locals
            .Where(x => x.IsTemporary && allocation.SpilledTemps.Contains(x))
            .Select(x => StackPiece.CreateFromVariable(x))
            .ToList();
        List<StackPiece> stackObjects = irFunction.StackObjects.Select(StackPiece.CreateFromStackObject).ToList();

        StackFrame stackFrame = new()
        {
            MemoryArguments = memoryArguments,
            RegisterParameters = registerParameters,
            LocalVariables = localVariables,
            StackObjects = stackObjects,
            TemporaryVariables = temporaryVariables,
            SavedRegisters = RegisterGroup.CalleeSavedAllocatableRegisters().Where(allocation.UsedRegisters.Contains).ToList()
        };

        return stackFrame;
    }

}
