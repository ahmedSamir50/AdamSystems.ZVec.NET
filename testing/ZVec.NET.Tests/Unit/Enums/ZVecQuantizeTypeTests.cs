using FluentAssertions;

namespace ZVec.NET.Tests.Unit.Enums;

public class ZVecQuantizeTypeTests
{
    [Fact]
    public void ZVecQuantizeType_HasCorrectValues()
    {
        ((int)ZVecQuantizeType.Undefined).Should().Be(0);
        ((int)ZVecQuantizeType.Fp16).Should().Be(1);
        ((int)ZVecQuantizeType.Int8).Should().Be(2);
        ((int)ZVecQuantizeType.Int4).Should().Be(3);
        ((int)ZVecQuantizeType.Rabitq).Should().Be(4);
        ((int)ZVecQuantizeType.UniformUint7).Should().Be(5);
        ((int)ZVecQuantizeType.UniformUint8).Should().Be(6);
        ((int)ZVecQuantizeType.UniformUint4).Should().Be(7);
        ((int)ZVecQuantizeType.Pq).Should().Be(8);
    }
}
