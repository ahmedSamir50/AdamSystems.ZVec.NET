using FluentAssertions;
using ZVec.NET.Exceptions;

namespace ZVec.NET.Tests.Integration;

/// <summary>
/// G5-04 negative matrix. The G3T negatives (empty projections, PQ non-IVF, VectorUint8 vector
/// requests) remain in their own suites and are re-run by the G5 full pass; this file adds only
/// the 0.9.0 identifier/dimension/query-parameter negatives and the managed multi-query guards.
/// </summary>
[Collection(nameof(NativeSessionCollection))]
public class V090NegativeIntegrationTests : IClassFixture<ZVecRealNativeFixture>, IDisposable
{
    private readonly ZVecRealNativeFixture _fixture;
    private readonly string _root;
    private readonly List<string> _paths = [];
    private IZvecFactory? _factory;

    public V090NegativeIntegrationTests(ZVecRealNativeFixture fixture)
    {
        _fixture = fixture;
        _root = Path.Combine(Path.GetTempPath(), $"zvec_v090_negative_{Guid.NewGuid():N}");
    }

    private IZvecFactory EnsureFactory()
    {
        _fixture.SkipIfNotAvailable();
        _factory ??= new ZVecFactory();
        _factory.Initialize();
        return _factory;
    }

    private string PathFor(string suffix)
    {
        var path = _root + "_" + suffix;
        _paths.Add(path);
        return path;
    }

    private static float[] Vec(int seed, int dimension)
    {
        var vector = new float[dimension];
        for (var i = 0; i < dimension; i++)
            vector[i] = ((seed * 13 + i * 7) % 97) / 97f;
        return vector;
    }

    private static ZVecCollectionSchema FlatSchema(string name, int dimension = 4) => new()
    {
        Name = name,
        Vectors =
        [
            new ZVecVectorSchema
            {
                Name = "embedding",
                DataType = ZVecDataType.VectorFp32,
                Dimension = dimension,
                IndexParam = new ZVecFlatIndexParam()
            }
        ],
        Fields = [new ZVecFieldSchema { Name = "title", DataType = ZVecDataType.String, Nullable = true }]
    };

    private static ZVecDoc DenseDoc(string id, int dimension = 4) =>
        ZVecDoc.Create(
            id,
            denseVectors: new Dictionary<string, ReadOnlyMemory<float>>
            {
                ["embedding"] = Vec(1, dimension)
            });

    // ---------------------------------------------------------------------
    // Identifier / dimension negatives (native validation, F8 + schema limits)
    // ---------------------------------------------------------------------

    [Fact]
    public void Insert_DocIdExceeds1024Bytes_ThrowsInvalidArgument()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(PathFor("doc_id_limit"), FlatSchema("doc_id_limit"));

        var act = () => col.Insert(DenseDoc(new string('x', 1025)));

        var ex = act.Should().Throw<ZVecNativeException>().Which;
        ex.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);
        ex.NativeErrorMessage.Should().Contain("exceeds 1024 bytes");
    }

    [Fact]
    public void Insert_EmptyDocId_ThrowsArgumentException()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(PathFor("empty_doc_id"), FlatSchema("empty_doc_id"));

        var act = () => col.Insert(DenseDoc(" "));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CreateAndOpen_CollectionNameExceeds256Bytes_ThrowsInvalidArgument()
    {
        var factory = EnsureFactory();

        var act = () => factory.CreateAndOpen(
            PathFor("collection_name_limit"),
            FlatSchema(new string('n', 257)));

        var ex = act.Should().Throw<ZVecNativeException>().Which;
        ex.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);
        ex.NativeErrorMessage.Should().Contain("exceeds 256 bytes");
    }

    [Fact]
    public void CreateAndOpen_NonAsciiFieldName_ThrowsInvalidArgument()
    {
        var factory = EnsureFactory();
        var schema = new ZVecCollectionSchema
        {
            Name = "non_ascii_field",
            Vectors =
            [
                new ZVecVectorSchema
                {
                    Name = "embedding",
                    DataType = ZVecDataType.VectorFp32,
                    Dimension = 4,
                    IndexParam = new ZVecFlatIndexParam()
                }
            ],
            Fields = [new ZVecFieldSchema { Name = "标题", DataType = ZVecDataType.String }]
        };

        var act = () => factory.CreateAndOpen(PathFor("non_ascii_field"), schema);

        var ex = act.Should().Throw<ZVecNativeException>().Which;
        ex.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);
        ex.NativeErrorMessage.Should().Contain("non-ASCII");
    }

    [Fact]
    public void CreateAndOpen_ReservedFieldName_ThrowsInvalidArgument()
    {
        var factory = EnsureFactory();
        var schema = new ZVecCollectionSchema
        {
            Name = "reserved_field",
            Vectors =
            [
                new ZVecVectorSchema
                {
                    Name = "embedding",
                    DataType = ZVecDataType.VectorFp32,
                    Dimension = 4,
                    IndexParam = new ZVecFlatIndexParam()
                }
            ],
            Fields = [new ZVecFieldSchema { Name = "_zvec_score", DataType = ZVecDataType.String }]
        };

        var act = () => factory.CreateAndOpen(PathFor("reserved_field"), schema);

        var ex = act.Should().Throw<ZVecNativeException>().Which;
        ex.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);
        ex.NativeErrorMessage.Should().Contain("reserved");
    }

    [Fact]
    public void CreateAndOpen_ZeroDimensionVector_ThrowsInvalidArgument()
    {
        var factory = EnsureFactory();
        var schema = new ZVecCollectionSchema
        {
            Name = "zero_dim",
            Vectors =
            [
                new ZVecVectorSchema
                {
                    Name = "embedding",
                    DataType = ZVecDataType.VectorFp32,
                    Dimension = 0,
                    IndexParam = new ZVecFlatIndexParam()
                }
            ]
        };

        var act = () => factory.CreateAndOpen(PathFor("zero_dim"), schema);

        act.Should().Throw<ZVecNativeException>()
            .Which.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);
    }

    // ---------------------------------------------------------------------
    // Query-parameter negatives
    // ---------------------------------------------------------------------

    [Fact]
    public void Query_TopkOutsideNativeRange_ThrowsInvalidArgument()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(PathFor("topk_range"), FlatSchema("topk_range"));
        col.Insert(DenseDoc("t1")).IsSuccess.Should().BeTrue();

        var query = new ZVecQuery { FieldName = "embedding", Vector = Vec(1, 4) };

        foreach (var topk in new[] { -1, 100_001 })
        {
            var act = () => col.Query(query, topk: topk, includeVector: false);

            var ex = act.Should().Throw<ZVecNativeException>().Which;
            ex.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);
            ex.NativeErrorMessage.Should().Contain("topk must be in [0, 100000]");
        }
    }

    [Fact]
    public void Fetch_BlankKey_ThrowsArgumentException()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(PathFor("blank_fetch"), FlatSchema("blank_fetch"));

        var act = () => col.Fetch("   ", includeVector: false);

        act.Should().Throw<ArgumentException>();
    }

    // ---------------------------------------------------------------------
    // Managed multi-query guards (native requires >= 2 sub-queries; sparse is sub-query only)
    // ---------------------------------------------------------------------

    [Fact]
    public async Task SingleSparseVectorQuery_ThrowsActionableNotSupported()
    {
        var factory = EnsureFactory();
        var schema = new ZVecCollectionSchema
        {
            Name = "single_sparse",
            Vectors =
            [
                new ZVecVectorSchema
                {
                    Name = "sparse",
                    DataType = ZVecDataType.SparseVectorFp32,
                    Dimension = 64,
                    IndexParam = new ZVecFlatIndexParam { MetricType = ZVecMetricType.Ip }
                }
            ]
        };

        using var col = factory.CreateAndOpen(PathFor("single_sparse"), schema);
        col.Insert(ZVecDoc.Create(
            "s1",
            sparseVectors: new Dictionary<string, IReadOnlyDictionary<int, float>>
            {
                ["sparse"] = new Dictionary<int, float> { [1] = 1f, [5] = 2f }
            })).IsSuccess.Should().BeTrue();

        var query = new ZVecQuery
        {
            FieldName = "sparse",
            SparseVector = new Dictionary<int, float> { [1] = 1f, [5] = 2f }
        };

        var act = () => col.Query(query, topk: 1, includeVector: false);
        act.Should().Throw<NotSupportedException>()
            .WithMessage($"*{ZVecDefaults.Errors.SparseVectorRequiresMultiQuery}*");

        var actAsync = async () => await col.QueryAsync(
            query,
            topk: 1,
            includeVector: false,
            ct: TestContext.Current.CancellationToken);
        await actAsync.Should().ThrowAsync<NotSupportedException>()
            .WithMessage($"*{ZVecDefaults.Errors.SparseVectorRequiresMultiQuery}*");
    }

    [Fact]
    public async Task MultiQuery_WithOneSubQuery_ThrowsActionableArgumentException()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(PathFor("single_subquery"), FlatSchema("single_subquery"));
        col.Insert(DenseDoc("m1")).IsSuccess.Should().BeTrue();

        var subQueries = new[] { new ZVecQuery { FieldName = "embedding", Vector = Vec(1, 4) } };

        var act = () => col.Query(subQueries, topk: 1, includeVector: false);
        act.Should().Throw<ArgumentException>()
            .WithMessage($"*{ZVecDefaults.Errors.MultiQueryRequiresAtLeastTwo}*");

        var actAsync = async () => await col.QueryAsync(
            subQueries,
            topk: 1,
            includeVector: false,
            ct: TestContext.Current.CancellationToken);
        await actAsync.Should().ThrowAsync<ArgumentException>()
            .WithMessage($"*{ZVecDefaults.Errors.MultiQueryRequiresAtLeastTwo}*");
    }

    // ---------------------------------------------------------------------
    // F1 / IN-2: PQ8 non-divisible dimension is accepted by CreateIndex (real native)
    // ---------------------------------------------------------------------

    [Fact]
    public void CreateIndex_Pq8NonDivisibleDimension_IsAcceptedAndQueryable()
    {
        var factory = EnsureFactory();
        var path = PathFor("create_index_pq8");
        using var col = factory.CreateAndOpen(path, FlatSchema("create_index_pq8", dimension: 10));
        col.Insert(Enumerable.Range(1, 5)
            .Select(i => ZVecDoc.Create(
                $"c{i}",
                denseVectors: new Dictionary<string, ReadOnlyMemory<float>>
                {
                    ["embedding"] = Vec(i, 10)
                }))
            .ToArray()).IsSuccess.Should().BeTrue();

        col.DropIndex("embedding");

        var pq8 = new ZVecIvfIndexParam
        {
            Nlist = 2,
            NIters = 2,
            QuantizeType = ZVecQuantizeType.Pq,
            PqParams = new ZVecPqQuantizerParams { NumBits = 8, NumChunk = 3 }
        };

        var act = () => col.CreateIndex("embedding", pq8);
        act.Should().NotThrow();

        var hits = col.Query(
            new ZVecQuery
            {
                FieldName = "embedding",
                Vector = Vec(1, 10),
                QueryParams = new ZVecIvfQueryParams { Nprobe = 2 }
            },
            topk: 3,
            includeVector: false);

        hits.Should().NotBeEmpty();
        hits.Should().Contain(h => h.Id == "c1");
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
