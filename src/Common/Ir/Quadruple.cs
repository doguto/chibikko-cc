namespace Chibikko.Common.Ir;

public class Quadruple
{
    public OperationType OperationType { get; init; }
    public Operand? Destination { get; init; }
    public Operand? Source1 { get; init; }
    public Operand? Source2 { get; init; }

    // 定数等は除き、 ValueObject 型のみを取り出す
    public IEnumerable<ValueObject> UsedVariables => new[] { Source1, Source2 }.OfType<ValueObject>();

    public ValueObject? DefinedVariable => Destination as ValueObject;
}
