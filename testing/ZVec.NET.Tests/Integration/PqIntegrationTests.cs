using FluentAssertions;
using ZVec.NET.Internal;
using ZVec.NET.Interop;

namespace ZVec.NET.Tests.Integration;

/// <summary>
/// Real-native coverage for IVF Product Quantization (PQ4/PQ8): native parameter round-trip,
/// collection create + insert + query, and managed validation failures.
/// </summary>
[Collection(nameof(NativeSessionCollection))]
public class PqIntegrationTests : IClassFixture<ZVecRealNativeFixture>, IDisposable
{
    private readonly ZVecRealNativeFixture _fixture;
    private readonly string _root;
    private readonly List<string> _paths = [];
    private IZvecFactory? _factory;

    public PqIntegrationTests(ZVecRealNativeFixture fixture)
    {
        _fixture = fixture;
        _root = Path.Combine(Path.GetTempPath(), $"zvec_pq_{Guid.NewGuid():N}");
    }

    private IZvecFactory EnsureFactory()
    {
        _fixture.SkipIfNotAvailable();
        _factory ??= new ZVecFactory();
        _factory.Initialize();
        return _factory;
    }

    private static float[] Vector(int seed)
    {
        var v = new float[64];
        for (var i = 0; i < v.Length; i++)
            v[i] = (seed + i) * 0.01f;
        return v;
    }

    [Fact]
    public void Pq4_NativeParams_RoundTrip()
    {
        EnsureFactory();
        var param = new ZVecIvfIndexParam
        {
            CentroidsNum = 4,
            QuantizeType = ZVecQuantizeType.Pq,
            PqParams = new ZVecPqQuantizerParams
            {
                NumChunk = 8,
                NumBits = 4,
                FastScan = true,
                EnableRotate = true,
                OpqIter = 7,
                OpqPqIter = 3
            }
        };

        using var builder = new NativeIndexParamBuilder(param);
        var rc = NativeMethods.zvec_index_params_get_quantizer_pq(
            builder.Handle, out NativePqQuantizerParams pq);

        rc.Should().Be(0);
        pq.NumChunk.Should().Be(8);
        pq.NumBits.Should().Be(4);
        pq.FastScan.Should().Be(1);
        pq.EnableRotate.Should().Be(1);
        pq.OpqIter.Should().Be(7);
        pq.OpqPqIter.Should().Be(3);
    }

    [Fact]
    public void Pq8_WithoutPqParams_UsesDefaultsAndRoundTrips()
    {
        EnsureFactory();
        var param = new ZVecIvfIndexParam
        {
            CentroidsNum = 4,
            QuantizeType = ZVecQuantizeType.Pq
        };

        using var builder = new NativeIndexParamBuilder(param);
        var rc = NativeMethods.zvec_index_params_get_quantizer_pq(
            builder.Handle, out NativePqQuantizerParams pq);

        rc.Should().Be(0);
        pq.NumChunk.Should().Be(8);
        pq.NumBits.Should().Be(8);
        pq.FastScan.Should().Be(0);
        pq.EnableRotate.Should().Be(0);
        pq.OpqIter.Should().Be(5);
        pq.OpqPqIter.Should().Be(4);
    }

    [Theory]
    [InlineData(4, 8, false)]
    [InlineData(4, 8, true)]
    [InlineData(8, 8, false)]
    public void Pq_CreateInsertQuery_Succeeds(int numBits, int numChunk, bool fastScan)
    {
        var factory = EnsureFactory();
        var path = _root + $"_{numBits}_{fastScan}";
        _paths.Add(path);

        var schema = new ZVecCollectionSchema
        {
            Name = "pq_it",
            Vectors =
            [
                new ZVecVectorSchema
                {
                    Name = "embedding",
                    DataType = ZVecDataType.VectorFp32,
                    Dimension = 64,
                    IndexParam = new ZVecIvfIndexParam
                    {
                        CentroidsNum = 4,
                        QuantizeType = ZVecQuantizeType.Pq,
                        PqParams = new ZVecPqQuantizerParams
                        {
                            NumBits = numBits,
                            NumChunk = numChunk,
                            FastScan = fastScan
                        }
                    }
                }
            ]
        };

        using var col = factory.CreateAndOpen(path, schema);
        var docs = Enumerable.Range(1, 12)
            .Select(i => ZVecDoc.Create(
                $"pq{i}",
                denseVectors: new Dictionary<string, ReadOnlyMemory<float>>
                {
                    ["embedding"] = Vector(i)
                }))
            .ToArray();
        col.Insert(docs).IsSuccess.Should().BeTrue();

        var hits = col.Query(
            new ZVecQuery
            {
                FieldName = "embedding",
                Vector = Vector(1),
                QueryParams = new ZVecIvfQueryParams { Nprobe = 4 }
            },
            topk: 3,
            includeVector: false);

        hits.Should().NotBeEmpty();
        hits.Should().Contain(h => h.Id == "pq1");
    }

    [Theory]
    [InlineData(ZVecQuantizeType.UniformUint7)]
    [InlineData(ZVecQuantizeType.UniformUint8)]
    [InlineData(ZVecQuantizeType.UniformUint4)]
    public void UniformQuantize_CreateInsertQuery_Succeeds(ZVecQuantizeType quantizeType)
    {
        var factory = EnsureFactory();
        var path = _root + $"_uniform_{quantizeType}";
        _paths.Add(path);

        var schema = new ZVecCollectionSchema
        {
            Name = "uniform_it",
            Vectors =
            [
                new ZVecVectorSchema
                {
                    Name = "embedding",
                    DataType = ZVecDataType.VectorFp32,
                    Dimension = 64,
                    IndexParam = new ZVecHnswIndexParam
                    {
                        MetricType = ZVecMetricType.L2,
                        M = 8,
                        EfConstruction = 64,
                        QuantizeType = quantizeType
                    }
                }
            ]
        };

        using var col = factory.CreateAndOpen(path, schema);
        col.Insert(Enumerable.Range(1, 12)
            .Select(i => ZVecDoc.Create(
                $"u{i}",
                denseVectors: new Dictionary<string, ReadOnlyMemory<float>>
                {
                    ["embedding"] = Vector(i)
                }))
            .ToArray()).IsSuccess.Should().BeTrue();

        var hits = col.Query(
            new ZVecQuery
            {
                FieldName = "embedding",
                Vector = Vector(1),
                QueryParams = new ZVecHnswQueryParams { EfSearch = 64 }
            },
            topk: 3,
            includeVector: false);

        hits.Should().NotBeEmpty();
        hits.Should().Contain(h => h.Id == "u1");
    }

    [Fact]
    public void Pq_OnHnsw_ThrowsBeforeNative()
    {
        EnsureFactory();
        var act = () =>
        {
            using var _ = new NativeIndexParamBuilder(
                new ZVecHnswIndexParam { QuantizeType = ZVecQuantizeType.Pq });
        };

        act.Should().Throw<ArgumentException>()
            .WithMessage($"*{ZVecDefaults.Errors.PqOnlyOnIvf}*");
    }

    [Fact]
    public void Pq4_DimensionNotDivisible_IsRejected()
    {
        var act = () => new ZVecCollectionSchemaBuilder("bad")
            .AddVector(
                "embedding",
                ZVecDataType.VectorFp32,
                10,
                new ZVecIvfIndexParam
                {
                    QuantizeType = ZVecQuantizeType.Pq,
                    PqParams = new ZVecPqQuantizerParams { NumBits = 4, NumChunk = 3 }
                })
            .Build();

        act.Should().Throw<ArgumentException>()
            .WithMessage("*PQ4 requires*10*3*");
    }

    [Fact]
    public async Task CreateIndex_Pq4DimensionNotDivisible_IsRejectedBeforeNative()
    {
        var factory = EnsureFactory();
        var path = _root + "_create_index_pq";
        _paths.Add(path);

        var schema = new ZVecCollectionSchema
        {
            Name = "pq_create_index",
            Vectors =
            [
                new ZVecVectorSchema
                {
                    Name = "embedding",
                    DataType = ZVecDataType.VectorFp32,
                    Dimension = 10,
                    IndexParam = new ZVecFlatIndexParam()
                }
            ]
        };

        using var col = factory.CreateAndOpen(path, schema);
        var pq = new ZVecIvfIndexParam
        {
            CentroidsNum = 4,
            QuantizeType = ZVecQuantizeType.Pq,
            PqParams = new ZVecPqQuantizerParams { NumBits = 4, NumChunk = 3 }
        };

        var act = () => col.CreateIndex("embedding", pq);
        act.Should().Throw<ArgumentException>()
            .WithMessage("*PQ4 requires*10*3*");

        var actAsync = async () => await col.CreateIndexAsync("embedding", pq);
        await actAsync.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public void Pq8_NumChunkGreaterThanDimension_IsRejectedByNativeSchema()
    {
        var factory = EnsureFactory();
        var path = _root + "_pq_chunk_gt_dim";
        _paths.Add(path);

        var schema = new ZVecCollectionSchema
        {
            Name = "pq_chunk_gt_dim",
            Vectors =
            [
                new ZVecVectorSchema
                {
                    Name = "embedding",
                    DataType = ZVecDataType.VectorFp32,
                    Dimension = 8,
                    IndexParam = new ZVecIvfIndexParam
                    {
                        CentroidsNum = 4,
                        QuantizeType = ZVecQuantizeType.Pq,
                        PqParams = new ZVecPqQuantizerParams { NumBits = 8, NumChunk = 16 }
                    }
                }
            ]
        };

        var act = () => factory.CreateAndOpen(path, schema);

        act.Should().Throw<ZVec.NET.Exceptions.ZVecNativeException>()
            .Which.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);
    }

    [Fact]
    public void PqParams_WithoutPqQuantizeType_IsRejected()
    {
        EnsureFactory();
        var act = () =>
        {
            using var _ = new NativeIndexParamBuilder(
                new ZVecIvfIndexParam
                {
                    CentroidsNum = 4,
                    QuantizeType = ZVecQuantizeType.Int8,
                    PqParams = new ZVecPqQuantizerParams()
                });
        };

        act.Should().Throw<ArgumentException>()
            .WithMessage($"*{ZVecDefaults.Errors.PqParamsRequirePqQuantizeType}*");
    }

    [Fact]
    public void FastScan_With8Bits_IsRejected()
    {
        EnsureFactory();
        var act = () =>
        {
            using var _ = new NativeIndexParamBuilder(
                new ZVecIvfIndexParam
                {
                    CentroidsNum = 4,
                    QuantizeType = ZVecQuantizeType.Pq,
                    PqParams = new ZVecPqQuantizerParams
                    {
                        NumBits = 8,
                        NumChunk = 8,
                        FastScan = true
                    }
                });
        };

        act.Should().Throw<ArgumentException>()
            .WithMessage($"*{ZVecDefaults.Errors.PqFastScanRequires4Bits}*");
    }

    public void Dispose()
    {
        _factory?.Dispose();
        foreach (var path in _paths.Append(_root))
        {
            if (!Directory.Exists(path)) continue;
            try { Directory.Delete(path, recursive: true); }
            catch { /* best effort */ }
        }
    }
}
