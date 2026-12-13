using FluentAssertions;
using ZVec.NET.Internal;

namespace ZVec.NET.Tests.Unit.Internal;

/// <summary>
/// G5-02 edge branches for the N10/F1 PQ rules that the G3T suite
/// (<see cref="ZVecPqValidationTests"/>) does not already cover: null guards,
/// rotation inherited in the opposite direction, PQ-without-params divisibility,
/// and both <see cref="ZVecCollectionSchemaBuilder.AddVector"/> overloads.
/// </summary>
public class ZVecPqValidationEdgeTests
{
    [Fact]
    public void Resolve_NullIvf_Throws()
    {
        var act = () => ZVecPqValidation.Resolve(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ValidateShape_NullPq_Throws()
    {
        var act = () => ZVecPqValidation.ValidateShape(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Resolve_IndexRotationOff_PqRotationOn_ReturnsPqParams()
    {
        // N10 rule 3 only rejects index=true/pq=false; the reverse direction is valid
        // and the PqParams value wins.
        var pq = new ZVecPqQuantizerParams
        {
            NumChunk = 4,
            NumBits = 8,
            EnableRotate = true
        };
        var ivf = new ZVecIvfIndexParam
        {
            QuantizeType = ZVecQuantizeType.Pq,
            PqParams = pq,
            EnableRotate = false
        };

        ZVecPqValidation.Resolve(ivf).Should().BeSameAs(pq);
    }

    [Fact]
    public void ValidateForDimension_NullIndexParam_IsNoOp()
    {
        var act = () => ZVecPqValidation.ValidateForDimension(7, null);

        act.Should().NotThrow();
    }

    [Fact]
    public void ValidateForDimension_NonPqIvf_IsNoOp()
    {
        var ivf = new ZVecIvfIndexParam
        {
            QuantizeType = ZVecQuantizeType.Int8,
            PqParams = null
        };

        var act = () => ZVecPqValidation.ValidateForDimension(7, ivf);

        act.Should().NotThrow();
    }

    [Fact]
    public void ValidateForDimension_PqWithoutParams_UsesDefaultPq8AndSkipsDivisibility()
    {
        // Rule 2 resolves default PQ (8 chunks / 8 bits); PQ8 accepts non-divisible dimensions.
        var ivf = new ZVecIvfIndexParam { QuantizeType = ZVecQuantizeType.Pq };

        var act = () => ZVecPqValidation.ValidateForDimension(7, ivf);

        act.Should().NotThrow();
    }

    [Fact]
    public void ValidateForDimension_PqWithoutParams_DefaultPq8AcceptsNonDivisibleChunkCount()
    {
        // 10 is not divisible by 8, but defaults are 8-bit PQ where divisibility is not required.
        var ivf = new ZVecIvfIndexParam { QuantizeType = ZVecQuantizeType.Pq };

        var act = () => ZVecPqValidation.ValidateForDimension(10, ivf);

        act.Should().NotThrow();
    }

    [Fact]
    public void SchemaBuilder_AddVectorObject_Pq8DimensionNotDivisible_IsAccepted()
    {
        // F1 requires the PQ8 acceptance rule on BOTH AddVector overloads. The string
        // overload is covered by SchemaBuilder_AddVector_Pq8DimensionNotDivisible_IsAccepted.
        var builder = new ZVecCollectionSchemaBuilder("test");
        var vector = new ZVecVectorSchema
        {
            Name = "vec",
            DataType = ZVecDataType.VectorFp32,
            Dimension = 10,
            IndexParam = new ZVecIvfIndexParam
            {
                QuantizeType = ZVecQuantizeType.Pq,
                PqParams = new ZVecPqQuantizerParams { NumBits = 8, NumChunk = 3 }
            }
        };

        var act = () => builder.AddVector(vector);

        act.Should().NotThrow();
    }

    [Fact]
    public void SchemaBuilder_AddVectorObject_PqOnNonIvf_Throws()
    {
        var builder = new ZVecCollectionSchemaBuilder("test");
        var vector = new ZVecVectorSchema
        {
            Name = "vec",
            DataType = ZVecDataType.VectorFp32,
            Dimension = 8,
            IndexParam = new ZVecFlatIndexParam { QuantizeType = ZVecQuantizeType.Pq }
        };

        var act = () => builder.AddVector(vector);

        act.Should().Throw<ArgumentException>()
            .WithMessage($"*{ZVecDefaults.Errors.PqOnlyOnIvf}*");
    }

    [Fact]
    public void SchemaBuilder_AddVectorObject_Pq4WithoutParams_DefaultPq8IsAccepted()
    {
        // No PqParams means default PQ8 (bits=8), so the PQ4 divisibility gate must not fire.
        var builder = new ZVecCollectionSchemaBuilder("test");
        var vector = new ZVecVectorSchema
        {
            Name = "vec",
            DataType = ZVecDataType.VectorFp32,
            Dimension = 10,
            IndexParam = new ZVecIvfIndexParam { QuantizeType = ZVecQuantizeType.Pq }
        };

        var act = () => builder.AddVector(vector);

        act.Should().NotThrow();
    }
}
