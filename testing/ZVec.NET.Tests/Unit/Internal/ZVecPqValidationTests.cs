using FluentAssertions;
using ZVec.NET.Internal;

namespace ZVec.NET.Tests.Unit.Internal;

/// <summary>
/// Locks the managed PQ rules that mirror native <c>QuantizerParam::validate()</c> and the
/// <c>zvec_index_params_set_quantizer_pq</c> contract. These run before any native call.
/// </summary>
public class ZVecPqValidationTests
{
    private static ZVecIvfIndexParam Ivf(
        ZVecQuantizeType quantize = ZVecQuantizeType.Pq,
        ZVecPqQuantizerParams? pq = null,
        bool enableRotate = false) =>
        new()
        {
            QuantizeType = quantize,
            PqParams = pq,
            EnableRotate = enableRotate
        };

    [Fact]
    public void Resolve_NonPqWithoutParams_ReturnsNull()
    {
        ZVecPqValidation.Resolve(Ivf(ZVecQuantizeType.Int8)).Should().BeNull();
    }

    [Fact]
    public void Resolve_PqWithoutParams_UsesDefaultsAndInheritsRotation()
    {
        var pq = ZVecPqValidation.Resolve(Ivf(enableRotate: true));

        pq.Should().NotBeNull();
        pq!.NumChunk.Should().Be(8);
        pq.NumBits.Should().Be(8);
        pq.EnableRotate.Should().BeTrue();
        pq.FastScan.Should().BeFalse();
    }

    [Fact]
    public void Resolve_ParamsWithoutPqQuantizeType_Throws()
    {
        var act = () => ZVecPqValidation.Resolve(
            Ivf(ZVecQuantizeType.Int8, new ZVecPqQuantizerParams()));
        act.Should().Throw<ArgumentException>()
            .WithMessage($"*{ZVecDefaults.Errors.PqParamsRequirePqQuantizeType}*");
    }

    [Fact]
    public void Resolve_IndexRotationNotReflectedInPq_Throws()
    {
        var act = () => ZVecPqValidation.Resolve(
            Ivf(pq: new ZVecPqQuantizerParams { EnableRotate = false }, enableRotate: true));
        act.Should().Throw<ArgumentException>()
            .WithMessage($"*{ZVecDefaults.Errors.PqRotateConflict}*");
    }

    [Fact]
    public void Resolve_IndexAndPqRotationBothTrue_ReturnsParams()
    {
        var pq = new ZVecPqQuantizerParams
        {
            NumChunk = 2,
            NumBits = 4,
            EnableRotate = true,
            FastScan = true
        };

        ZVecPqValidation.Resolve(Ivf(pq: pq, enableRotate: true)).Should().BeSameAs(pq);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ValidateShape_NonPositiveNumChunk_Throws(int numChunk)
    {
        var act = () => ZVecPqValidation.ValidateShape(
            new ZVecPqQuantizerParams { NumChunk = numChunk });
        act.Should().Throw<ArgumentException>()
            .WithMessage($"*{ZVecDefaults.Errors.PqNumChunkMustBePositive}*");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(16)]
    public void ValidateShape_NumBitsOtherThan4Or8_Throws(int numBits)
    {
        var act = () => ZVecPqValidation.ValidateShape(
            new ZVecPqQuantizerParams { NumBits = numBits });
        act.Should().Throw<ArgumentException>()
            .WithMessage($"*{ZVecDefaults.Errors.PqNumBitsInvalid}*");
    }

    [Fact]
    public void ValidateShape_FastScanWith8Bits_Throws()
    {
        var act = () => ZVecPqValidation.ValidateShape(
            new ZVecPqQuantizerParams { NumBits = 8, FastScan = true });
        act.Should().Throw<ArgumentException>()
            .WithMessage($"*{ZVecDefaults.Errors.PqFastScanRequires4Bits}*");
    }

    [Theory]
    [InlineData(4, 8, false)]
    [InlineData(4, 8, true)]
    [InlineData(8, 8, false)]
    public void ValidateShape_ValidCombinations_DoNotThrow(int numBits, int numChunk, bool fastScan)
    {
        var act = () => ZVecPqValidation.ValidateShape(
            new ZVecPqQuantizerParams { NumBits = numBits, NumChunk = numChunk, FastScan = fastScan });
        act.Should().NotThrow();
    }

    [Fact]
    public void ValidateForDimension_Pq4NotDivisible_Throws()
    {
        var ivf = Ivf(pq: new ZVecPqQuantizerParams { NumBits = 4, NumChunk = 3 });

        var act = () => ZVecPqValidation.ValidateForDimension(8, ivf);
        act.Should().Throw<ArgumentException>()
            .WithMessage("*PQ4 requires*8*3*");
    }

    [Fact]
    public void ValidateForDimension_Pq4Divisible_DoesNotThrow()
    {
        var ivf = Ivf(pq: new ZVecPqQuantizerParams { NumBits = 4, NumChunk = 2 });

        var act = () => ZVecPqValidation.ValidateForDimension(8, ivf);
        act.Should().NotThrow();
    }

    [Fact]
    public void ValidateForDimension_Pq8IgnoresDivisibility()
    {
        var ivf = Ivf(pq: new ZVecPqQuantizerParams { NumBits = 8, NumChunk = 3 });

        var act = () => ZVecPqValidation.ValidateForDimension(8, ivf);
        act.Should().NotThrow();
    }

    [Fact]
    public void ValidateForDimension_NonIvf_DoesNotThrow()
    {
        var hnsw = new ZVecHnswIndexParam { QuantizeType = ZVecQuantizeType.Int8 };

        var act = () => ZVecPqValidation.ValidateForDimension(7, hnsw);
        act.Should().NotThrow();
    }

    [Fact]
    public void ThrowIfPqOnNonIvf_PqOnNonIvf_Throws()
    {
        ZVecIndexParam[] cases =
        [
            new ZVecHnswIndexParam { QuantizeType = ZVecQuantizeType.Pq },
            new ZVecFlatIndexParam { QuantizeType = ZVecQuantizeType.Pq },
            new ZVecVamanaIndexParam { QuantizeType = ZVecQuantizeType.Pq },
            new ZVecDiskAnnIndexParam { QuantizeType = ZVecQuantizeType.Pq }
        ];

        foreach (var param in cases)
        {
            var act = () => ZVecPqValidation.ThrowIfPqOnNonIvf(param);
            act.Should().Throw<ArgumentException>(
                $"{param.GetType().Name} must reject PQ")
                .WithMessage($"*{ZVecDefaults.Errors.PqOnlyOnIvf}*");
        }
    }

    [Fact]
    public void ThrowIfPqOnNonIvf_IvfPq_DoesNotThrow()
    {
        var act = () => ZVecPqValidation.ThrowIfPqOnNonIvf(Ivf());
        act.Should().NotThrow();
    }

    [Fact]
    public void ThrowIfPqOnNonIvf_NonPqQuantize_DoesNotThrow()
    {
        var act = () => ZVecPqValidation.ThrowIfPqOnNonIvf(
            new ZVecHnswIndexParam { QuantizeType = ZVecQuantizeType.Int8 });
        act.Should().NotThrow();
    }

    [Fact]
    public void ThrowIfPqOnNonIvf_Null_Throws()
    {
        var act = () => ZVecPqValidation.ThrowIfPqOnNonIvf(null!);
        act.Should().Throw<ArgumentNullException>();
    }
}
