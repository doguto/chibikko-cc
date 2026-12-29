using Chibikko.Backend;
using Chibikko.Backend.RegisterAllocation;
using Chibikko.Backend.Type;
using Chibikko.Common.Ir;
using Chibikko.Frontend;

namespace Chibikko.Tests.Backend;

public class RegisterAllocatorTests
{
    static IrFunction Function(string source, string name = "main") =>
        new FrontendPipeline().Run(source).Functions.Single(f => f.Name == name);

    static IrFunction Main(string body) => Function($"int main() {{ {body} }}");

    static Quadruple Find(IrFunction function, OperationType operationType) =>
        function.Blocks.SelectMany(b => b.Instructions).Single(q => q.OperationType == operationType);

    static ValueObject Named(IrFunction function, string name) =>
        function.Parameters.Concat(function.Locals).Single(v => v.Name == name);

    [Fact]
    public void Temporary_IsAssignedCallerSavedRegister()
    {
        var function = Main("return 1 + 2;");
        var result = new RegisterAllocator().Allocate(function);

        var t = (ValueObject)Find(function, OperationType.Add).Destination!;

        Assert.Equal(new InRegister(Register.r10), result.GetLocation(t));
        Assert.Equal([Register.r10], result.UsedRegisters);
        Assert.Empty(result.SpilledTemps);
    }

    [Fact]
    public void InterferingVariables_GetDistinctRegisters()
    {
        var function = Main("int a = 1; int b = 2; return a * b + a;");
        var result = new RegisterAllocator().Allocate(function);

        var a = Assert.IsType<InRegister>(result.GetLocation(Named(function, "a")));
        var b = Assert.IsType<InRegister>(result.GetLocation(Named(function, "b")));

        Assert.NotEqual(a, b);
    }

    [Fact]
    public void NamedVariable_StaysInRegisterAcrossBlocks()
    {
        var function = Main("int i = 0; int s = 0; while (i < 9) { i = i + 1; s = s + i; } return s;");
        var result = new RegisterAllocator().Allocate(function);

        Assert.IsType<InRegister>(result.GetLocation(Named(function, "i")));
        Assert.IsType<InRegister>(result.GetLocation(Named(function, "s")));
    }

    [Fact]
    public void Destination_SharesRegisterWithSource1_WhenSource1Dies()
    {
        var function = Main("return (1 + 2) * 3;");
        var result = new RegisterAllocator().Allocate(function);

        var multiply = Find(function, OperationType.Multiply);

        Assert.Equal(result.GetLocation((ValueObject)multiply.Source1!), result.GetLocation((ValueObject)multiply.Destination!));
    }

    [Fact]
    public void VariableLiveAcrossCall_UsesCalleeSaved()
    {
        var function = Function("int g(int x) { return x; } int main() { int a = 1; int c = g(2); return a + c; }");
        var result = new RegisterAllocator().Allocate(function);

        var a = Assert.IsType<InRegister>(result.GetLocation(Named(function, "a")));

        Assert.Contains(a.Register, RegisterGroup.CalleeSavedAllocatableRegisters());
    }

    [Fact]
    public void Variable_IsPlacedOnStack_WhenNoRegisterIsFree()
    {
        var function = Main("return (1 + 2) * (1 - 2);");
        var result = new RegisterAllocator([], [Register.rbx]).Allocate(function);

        var t1 = (ValueObject)Find(function, OperationType.Add).Destination!;
        var t2 = (ValueObject)Find(function, OperationType.Subtract).Destination!;
        var locations = new[] { result.GetLocation(t1), result.GetLocation(t2) };

        Assert.Single(locations.OfType<InRegister>());
        Assert.Single(locations.OfType<OnStack>());
        Assert.Single(result.SpilledTemps);
    }

    [Fact]
    public void ParamOperands_KeepDistinctLocationsUntilCall()
    {
        var function = Function("int f(int x, int y) { return x + y; } int main() { int a = 1; return f(a + 1, a + 2); }");
        var result = new RegisterAllocator().Allocate(function);

        var locations = function.Blocks
            .SelectMany(b => b.Instructions)
            .Where(q => q.OperationType == OperationType.Param)
            .Select(q => result.GetLocation((ValueObject)q.Source1!))
            .ToList();

        Assert.All(locations, l => Assert.IsType<InRegister>(l));
        Assert.Equal(locations.Count, locations.Distinct().Count());
    }

    [Fact]
    public void Parameters_GetDistinctLocations_EvenIfDead()
    {
        var function = Function("int f(int x, int y) { return y; } int main() { return f(1, 2); }", "f");
        var result = new RegisterAllocator().Allocate(function);

        var x = result.GetLocation(Named(function, "x"));
        var y = result.GetLocation(Named(function, "y"));

        Assert.False(x is InRegister && x == y);
    }
}
