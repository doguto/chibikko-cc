using Chibikko.Common;

namespace Chibikko.Tests.Common;

public class TypeTests
{
    [Fact]
    public void PointerType_IsUniquePerPointee()
    {
        Assert.Same(PointerType.To(BuiltinType.Int), PointerType.To(BuiltinType.Int));
        Assert.NotSame(PointerType.To(BuiltinType.Int), PointerType.To(BuiltinType.Char));
    }

    [Fact]
    public void ArrayType_IsUniquePerElementAndLength()
    {
        Assert.Same(ArrayType.Of(BuiltinType.Int, 3), ArrayType.Of(BuiltinType.Int, 3));
        Assert.NotSame(ArrayType.Of(BuiltinType.Int, 3), ArrayType.Of(BuiltinType.Int, 4));
    }

    [Fact]
    public void ArrayType_SizeAndAlignmentFollowElement()
    {
        var matrix = ArrayType.Of(ArrayType.Of(BuiltinType.Int, 3), 2);

        Assert.Equal(24, matrix.Size);
        Assert.Equal(4, matrix.Alignment);
    }

    [Fact]
    public void PointerType_Is8Bytes()
    {
        var pointer = PointerType.To(BuiltinType.Char);

        Assert.Equal(8, pointer.Size);
        Assert.Equal(8, pointer.Alignment);
    }

    [Fact]
    public void ToString_UsesCSpelling()
    {
        Assert.Equal("int[2][3]", ArrayType.Of(ArrayType.Of(BuiltinType.Int, 3), 2).ToString());
        Assert.Equal("int[3]*", PointerType.To(ArrayType.Of(BuiltinType.Int, 3)).ToString());
        Assert.Equal("char*", PointerType.To(BuiltinType.Char).ToString());
    }
}
