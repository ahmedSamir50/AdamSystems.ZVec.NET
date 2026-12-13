using System.Runtime.InteropServices;
using FluentAssertions;
using ZVec.NET.Internal;

namespace ZVec.NET.Tests.Unit.Internal;

/// <summary>
/// Locks the upstream zvec v0.9.0 platform matrix that <see cref="ZVecPlatformRequirements"/>
/// implements. The explicit OS/arch matrix is asserted on every host; the current-process gate
/// is asserted consistently with that matrix.
/// </summary>
public class ZVecPlatformRequirementsTests
{
    [Theory]
    // Windows: RaBitQ is built for x64 only; ARM64 ships stubs.
    [InlineData(0, 0, true)]   // Windows x64
    [InlineData(0, 1, false)]  // Windows ARM64
    // Linux/macOS: x64 + ARM64.
    [InlineData(1, 0, true)]   // Linux x64
    [InlineData(1, 1, true)]   // Linux ARM64
    [InlineData(2, 0, true)]   // macOS x64
    [InlineData(2, 1, true)]   // macOS ARM64
    // Mobile: ARM64 only.
    [InlineData(3, 0, false)]  // Android x64
    [InlineData(3, 1, true)]   // Android ARM64
    [InlineData(4, 0, false)]  // iOS x64
    [InlineData(4, 1, true)]   // iOS ARM64
    // Unknown never claims support.
    [InlineData(5, 0, false)]
    [InlineData(5, 1, false)]
    [InlineData(5, 2, false)]
    public void IsRabitqSupported_MatchesUpstreamMatrix(int os, int arch, bool expected)
    {
        ZVecPlatformRequirements
            .IsRabitqSupported((ZVecPlatformOs)os, (ZVecPlatformArchitecture)arch)
            .Should().Be(expected);
    }

    [Theory]
    [InlineData(0, 0, true)]   // Windows x64
    [InlineData(0, 1, true)]   // Windows ARM64
    [InlineData(1, 0, true)]   // Linux x64
    [InlineData(1, 1, true)]   // Linux ARM64
    [InlineData(2, 0, true)]   // macOS x64
    [InlineData(2, 1, true)]   // macOS ARM64
    [InlineData(3, 0, true)]   // Android x64
    [InlineData(3, 1, true)]   // Android ARM64
    [InlineData(4, 0, true)]   // iOS x64
    [InlineData(4, 1, true)]   // iOS ARM64
    [InlineData(5, 0, false)]  // Unknown OS
    [InlineData(5, 1, false)]
    [InlineData(5, 2, false)]
    public void IsDiskAnnSupported_MatchesUpstreamMatrix(int os, int arch, bool expected)
    {
        ZVecPlatformRequirements
            .IsDiskAnnSupported((ZVecPlatformOs)os, (ZVecPlatformArchitecture)arch)
            .Should().Be(expected);
    }

    [Fact]
    public void ThrowIfUnsupported_Null_Throws()
    {
        var act = () => ZVecPlatformRequirements.ThrowIfUnsupported(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ThrowIfUnsupported_Hnsw_DoesNotThrow()
    {
        var act = () => ZVecPlatformRequirements.ThrowIfUnsupported(new ZVecHnswIndexParam());
        act.Should().NotThrow();
    }

    [Fact]
    public void ThrowIfUnsupported_Rabitq_MatchesCurrentPlatformMatrix()
    {
        var supported = ZVecPlatformRequirements.IsRabitqSupported(
            ZVecPlatformRequirements.CurrentOs,
            ZVecPlatformRequirements.CurrentArchitecture);

        var act = () => ZVecPlatformRequirements.ThrowIfUnsupported(new ZVecHnswRabitqIndexParam());

        if (supported)
        {
            act.Should().NotThrow();
        }
        else
        {
            act.Should().Throw<PlatformNotSupportedException>()
                .WithMessage(ZVecDefaults.Errors.RabitqUnsupportedPlatform);
        }
    }

    [Fact]
    public void ThrowIfUnsupported_IvfRabitq_MatchesCurrentPlatformMatrix()
    {
        var supported = ZVecPlatformRequirements.IsRabitqSupported(
            ZVecPlatformRequirements.CurrentOs,
            ZVecPlatformRequirements.CurrentArchitecture);

        var act = () => ZVecPlatformRequirements.ThrowIfUnsupported(new ZVecIvfRabitqIndexParam());

        if (supported)
        {
            act.Should().NotThrow();
        }
        else
        {
            act.Should().Throw<PlatformNotSupportedException>()
                .WithMessage(ZVecDefaults.Errors.RabitqUnsupportedPlatform);
        }
    }

    [Fact]
    public void ThrowIfUnsupported_DiskAnn_MatchesCurrentPlatformMatrix()
    {
        var supported = ZVecPlatformRequirements.IsDiskAnnSupported(
            ZVecPlatformRequirements.CurrentOs,
            ZVecPlatformRequirements.CurrentArchitecture);

        var act = () => ZVecPlatformRequirements.ThrowIfUnsupported(new ZVecDiskAnnIndexParam());

        if (supported)
        {
            act.Should().NotThrow();
        }
        else
        {
            act.Should().Throw<PlatformNotSupportedException>()
                .WithMessage(ZVecDefaults.Errors.DiskAnnRequires64BitPlatform);
        }
    }

    [Fact]
    public void NativeIndexParamBuilder_HnswRabitq_ThrowsCApiGap_WhenPlatformSupportsRabitq()
    {
        if (!ZVecPlatformRequirements.IsRabitqSupported(
                ZVecPlatformRequirements.CurrentOs,
                ZVecPlatformRequirements.CurrentArchitecture))
        {
            Assert.Skip("Current platform does not support RaBitQ; the C API gap cannot be asserted here.");
        }

        var act = () =>
        {
            using var _ = new NativeIndexParamBuilder(new ZVecHnswRabitqIndexParam());
        };
        act.Should().Throw<NotSupportedException>()
            .WithMessage(ZVecDefaults.Errors.NativeHnswRabitqParamsNotSupported);
    }

    [Fact]
    public void CurrentOs_AndArchitecture_AreKnownOnSupportedTestHosts()
    {
        ZVecPlatformRequirements.CurrentOs.Should().NotBe(ZVecPlatformOs.Unknown);
        ZVecPlatformRequirements.CurrentArchitecture.Should().NotBe(ZVecPlatformArchitecture.Unknown);
    }
}
