using Chibikko.Common;

namespace Chibikko.Tests.Common;

public class TypeTests
{
    [Fact]
    public void PointerType_IsUniquePerPointee()
    {
        Assert.Same(PointerType.GetOrCreate(BuiltinType.Int), PointerType.GetOrCreate(BuiltinType.Int));
        Assert.NotSame(PointerType.GetOrCreate(BuiltinType.Int), PointerType.GetOrCreate(BuiltinType.Char));
    }

    [Fact]
    public void ArrayType_IsUniquePerElementAndLength()
    {
        Assert.Same(ArrayType.GetOrCreate(BuiltinType.Int, 3), ArrayType.GetOrCreate(BuiltinType.Int, 3));
        Assert.NotSame(ArrayType.GetOrCreate(BuiltinType.Int, 3), ArrayType.GetOrCreate(BuiltinType.Int, 4));
    }

    [Fact]
    public void ArrayType_SizeAndAlignmentFollowElement()
    {
        var matrix = ArrayType.GetOrCreate(ArrayType.GetOrCreate(BuiltinType.Int, 3), 2);

        Assert.Equal(24, matrix.Size);
        Assert.Equal(4, matrix.Alignment);
    }

    [Fact]
    public void PointerType_Is8Bytes()
    {
        var pointer = PointerType.GetOrCreate(BuiltinType.Char);

        Assert.Equal(8, pointer.Size);
        Assert.Equal(8, pointer.Alignment);
    }

    [Fact]
    public void ToString_UsesCSpelling()
    {
        Assert.Equal("int[2][3]", ArrayType.GetOrCreate(ArrayType.GetOrCreate(BuiltinType.Int, 3), 2).ToString());
        Assert.Equal("int[3]*", PointerType.GetOrCreate(ArrayType.GetOrCreate(BuiltinType.Int, 3)).ToString());
        Assert.Equal("char*", PointerType.GetOrCreate(BuiltinType.Char).ToString());
    }
}
