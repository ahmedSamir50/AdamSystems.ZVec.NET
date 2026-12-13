using FluentAssertions;

namespace ZVec.NET.Tests.Unit.Enums;

public class ZVecIoBackendTypeTests
{
    [Fact]
    public void ZVecIoBackendType_HasNativeValues()
    {
        ((int)ZVecIoBackendType.Pread).Should().Be(0);
        ((int)ZVecIoBackendType.Libaio).Should().Be(1);
        ((int)ZVecIoBackendType.IoUring).Should().Be(2);
        ((int)ZVecIoBackendType.WindowsOverlapped).Should().Be(3);
    }
}
