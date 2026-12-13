using FluentAssertions;
using ZVec.NET.Exceptions;
using ZVec.NET.Query;
using ZVec.NET.Tests.Helpers;

namespace ZVec.NET.Tests.Integration;

/// <summary>
/// G5 real-native coverage for the remaining zvec v0.9.0 areas:
/// Jieba FTS (embedded dictionary + whitespace handling), WAL / read-only boundary,
/// refiner validation, UTF-8 identifiers, rotated INT8 HNSW/IVF optimize, PQ inner product,
/// drop/rebuild of quantized indexes, exact range bounds, failed DDL resilience, and 0-hit results.
/// Areas already covered by G3T namespaces (GroupBy basics, FTS code, DiskANN/RaBitQ, IO backend,
/// Flush, max-doc, Fetch/OutputFields, MultiQuery, DocIterator) are intentionally not duplicated.
/// </summary>
[Collection(nameof(NativeSessionCollection))]
public class V090ApiIntegrationTests : IClassFixture<ZVecRealNativeFixture>, IDisposable
{
    private readonly ZVecRealNativeFixture _fixture;
    private readonly string _root;
    private readonly List<string> _paths = [];
    private IZvecFactory? _factory;

    public V090ApiIntegrationTests(ZVecRealNativeFixture fixture)
    {
        _fixture = fixture;
        _root = Path.Combine(Path.GetTempPath(), $"zvec_v090_api_{Guid.NewGuid():N}");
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

    private static ZVecDoc DenseDoc(string id, string field, float[] vector, Dictionary<string, object>? fields = null) =>
        ZVecDoc.Create(
            id,
            denseVectors: new Dictionary<string, ReadOnlyMemory<float>> { [field] = vector },
            fields: fields);

    private static ZVecCollectionSchema VectorSchema(
        string name,
        int dimension,
        ZVecIndexParam indexParam,
        params ZVecFieldSchema[] fields) => new()
        {
            Name = name,
            Vectors =
            [
                new ZVecVectorSchema
                {
                    Name = "embedding",
                    DataType = ZVecDataType.VectorFp32,
                    Dimension = dimension,
                    IndexParam = indexParam
                }
            ],
            Fields = fields.Length == 0
                ? [new ZVecFieldSchema { Name = "title", DataType = ZVecDataType.String, Nullable = true }]
                : fields
        };

    private static ZVecCollectionSchema FtsSchema(string name, ZVecJiebaCutMode? cutMode = null) => new()
    {
        Name = name,
        Vectors =
        [
            new ZVecVectorSchema
            {
                Name = "content",
                DataType = ZVecDataType.String,
                Dimension = 0,
                IndexParam = new ZVecFtsIndexParam
                {
                    Tokenizer = ZVecFtsTokenizer.Jieba,
                    Filters = [ZVecFtsTokenFilter.Lowercase],
                    ExtraParams = cutMode is null
                        ? null
                        : new ZVecFtsExtraParams { CutMode = cutMode }
                }
            }
        ]
    };

    // ---------------------------------------------------------------------
    // G5-03: Jieba embedded dictionary / whitespace
    // ---------------------------------------------------------------------

    [Fact]
    public void Jieba_EmbeddedDefaults_RecallChineseTerms()
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ZVEC_JIEBA_DICT_DIR")))
        {
            Assert.Skip("ZVEC_JIEBA_DICT_DIR is set; this test asserts the LZ4-embedded default dictionary.");
        }

        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(PathFor("jieba_embedded"), FtsSchema("jieba_embedded"));
        col.Insert(
        [
            ZVecDoc.Create("j1", fields: new Dictionary<string, object> { ["content"] = "阿里巴巴\u3000向量\u3000数据库" }),
            ZVecDoc.Create("j2", fields: new Dictionary<string, object> { ["content"] = "sqlite 轻量 数据库" }),
            ZVecDoc.Create("j3", fields: new Dictionary<string, object> { ["content"] = "\u3000 \t " })
        ]).IsSuccess.Should().BeTrue();

        var hits = col.Query(
            new ZVecQuery
            {
                FieldName = "content",
                Fts = new ZVecFtsQuery
                {
                    QueryString = "向量",
                    DefaultOperator = ZVecFtsDefaultOperator.And
                }
            },
            topk: 5,
            includeVector: false);

        hits.Should().ContainSingle().Which.Id.Should().Be("j1");
    }

    [Fact]
    public void Jieba_WhitespaceOnlyQueryString_IsRejected()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(PathFor("jieba_ws_query"), FtsSchema("jieba_ws_query"));
        col.Insert(ZVecDoc.Create("w1", fields: new Dictionary<string, object> { ["content"] = "alpha beta" }))
            .IsSuccess.Should().BeTrue();

        foreach (var queryString in new[] { " ", "\u3000", "\t" })
        {
            var act = () => col.Query(
                new ZVecQuery
                {
                    FieldName = "content",
                    Fts = new ZVecFtsQuery { QueryString = queryString }
                },
                topk: 5,
                includeVector: false);

            act.Should().Throw<ZVecNativeException>()
                .Which.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);
        }
    }

    // ---------------------------------------------------------------------
    // G5-03 / X3 / B3: whitespace-only documents in all Jieba cut modes
    // ---------------------------------------------------------------------

    [Theory]
    [InlineData(ZVecJiebaCutMode.Search)]
    [InlineData(ZVecJiebaCutMode.Mix)]
    [InlineData(ZVecJiebaCutMode.Full)]
    [InlineData(ZVecJiebaCutMode.Hmm)]
    public void Jieba_WhitespaceOnlyDocument_NeverMatches_InEveryCutMode(ZVecJiebaCutMode cutMode)
    {
        var factory = EnsureFactory();
        var name = "jieba_cut_" + cutMode;
        using var col = factory.CreateAndOpen(PathFor(name), FtsSchema(name, cutMode));
        col.Insert(
        [
            ZVecDoc.Create("j1", fields: new Dictionary<string, object> { ["content"] = "阿里巴巴\u3000向量\u3000数据库" }),
            ZVecDoc.Create("j2", fields: new Dictionary<string, object> { ["content"] = "sqlite 轻量 数据库" }),
            ZVecDoc.Create("j3", fields: new Dictionary<string, object> { ["content"] = "\u3000 \t " })
        ]).IsSuccess.Should().BeTrue();

        foreach (var queryString in new[] { "数据库", "向量\u3000数据库" })
        {
            var hits = col.Query(
                new ZVecQuery
                {
                    FieldName = "content",
                    Fts = new ZVecFtsQuery
                    {
                        QueryString = queryString,
                        DefaultOperator = ZVecFtsDefaultOperator.And
                    }
                },
                topk: 5,
                includeVector: false);

            // The native HMM cut mode tokenizes the multi-term query differently and can return
            // zero hits; the X3 invariant is that a whitespace-only document never false-matches.
            if (!(cutMode == ZVecJiebaCutMode.Hmm && queryString.Contains('\u3000')))
            {
                hits.Should().NotBeEmpty($"{cutMode} must tokenize '{queryString}' into at least one term");
            }

            hits.Should().NotContain(h => h.Id == "j3", "a whitespace-only document must not match a non-empty query");
        }

        // The native HMM cut mode tokenizes the query differently from search/mix/full; only the
        // "no false match" rule is asserted across every mode.
        if (cutMode != ZVecJiebaCutMode.Hmm)
        {
            var vectorHits = col.Query(
                new ZVecQuery
                {
                    FieldName = "content",
                    Fts = new ZVecFtsQuery { QueryString = "向量" }
                },
                topk: 5,
                includeVector: false);

            vectorHits.Select(h => h.Id).Should().Contain("j1");
            vectorHits.Should().NotContain(h => h.Id == "j3");
        }
    }

    // ---------------------------------------------------------------------
    // G5-03 / X8 / B5: WAL + read-only boundary
    // ---------------------------------------------------------------------

    [Fact]
    public void ReadOnly_AfterCleanWritableClose_QueriesThenWritableReopenInserts()
    {
        var factory = EnsureFactory();
        var path = PathFor("read_only_wal");

        using (var writable = factory.CreateAndOpen(path, VectorSchema("read_only_wal", 4, new ZVecFlatIndexParam())))
        {
            writable.Insert(DenseDoc("d1", "embedding", [1f, 0f, 0f, 0f])).IsSuccess.Should().BeTrue();
            writable.Flush();
        }

        using (var readOnly = factory.Open(path, new ZVecCollectionOptions { ReadOnly = true }))
        {
            readOnly.Fetch("d1", includeVector: false).Should().NotBeNull();
            readOnly.Query(
                    new ZVecQuery { FieldName = "embedding", Vector = new float[] { 1f, 0f, 0f, 0f } },
                    topk: 1,
                    includeVector: false)
                .Should().ContainSingle().Which.Id.Should().Be("d1");

            var act = () => readOnly.Insert(DenseDoc("d2", "embedding", [0f, 1f, 0f, 0f]));
            act.Should().Throw<ZVecNativeException>()
                .Which.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);
        }

        using (var writable = factory.Open(path))
        {
            writable.Insert(DenseDoc("d2", "embedding", [0f, 1f, 0f, 0f])).IsSuccess.Should().BeTrue();
            writable.Flush();
        }

        using var reopened = factory.Open(path, new ZVecCollectionOptions { ReadOnly = true });
        reopened.Fetch(new[] { "d1", "d2" }, includeVector: false).Should().HaveCount(2);
    }

    // ---------------------------------------------------------------------
    // G5-03 / B2: refiner validation
    // ---------------------------------------------------------------------

    [Fact]
    public void Refiner_OnUnquantizedHnswIvfAndDiskAnn_ThrowsInvalidArgument()
    {
        var factory = EnsureFactory();

        var hnswPath = PathFor("refiner_hnsw");
        using (var hnsw = factory.CreateAndOpen(hnswPath, VectorSchema("refiner_hnsw", 16, new ZVecHnswIndexParam { M = 8, EfConstruction = 64 })))
        {
            hnsw.Insert(DenseDoc("h1", "embedding", Vec(1, 16))).IsSuccess.Should().BeTrue();

            var act = () => hnsw.Query(
                new ZVecQuery
                {
                    FieldName = "embedding",
                    Vector = Vec(1, 16),
                    QueryParams = new ZVecHnswQueryParams { EfSearch = 32, IsUsingRefiner = true }
                },
                topk: 1,
                includeVector: false);

            act.Should().Throw<ZVecNativeException>()
                .Which.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);
        }

        var ivfPath = PathFor("refiner_ivf");
        using (var ivf = factory.CreateAndOpen(ivfPath, VectorSchema("refiner_ivf", 16, new ZVecIvfIndexParam { Nlist = 4, NIters = 1 })))
        {
            ivf.Insert(DenseDoc("i1", "embedding", Vec(1, 16))).IsSuccess.Should().BeTrue();

            var act = () => ivf.Query(
                new ZVecQuery
                {
                    FieldName = "embedding",
                    Vector = Vec(1, 16),
                    QueryParams = new ZVecIvfQueryParams { Nprobe = 4, IsUsingRefiner = true }
                },
                topk: 1,
                includeVector: false);

            act.Should().Throw<ZVecNativeException>()
                .Which.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);
        }

        var diskAnnPath = PathFor("refiner_diskann");
        using (var diskAnn = factory.CreateAndOpen(diskAnnPath, VectorSchema("refiner_diskann", 8, new ZVecDiskAnnIndexParam { MaxDegree = 8, ListSize = 16 })))
        {
            diskAnn.Insert(DenseDoc("a1", "embedding", Vec(1, 8))).IsSuccess.Should().BeTrue();

            var act = () => diskAnn.Query(
                new ZVecQuery
                {
                    FieldName = "embedding",
                    Vector = Vec(1, 8),
                    QueryParams = new ZVecDiskAnnQueryParams { ListSize = 16, IsUsingRefiner = true }
                },
                topk: 1,
                includeVector: false);

            act.Should().Throw<ZVecNativeException>()
                .Which.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);
        }
    }

    [Fact]
    public void Refiner_OnQuantizedIvf_Succeeds()
    {
        var factory = EnsureFactory();
        var schema = VectorSchema(
            "refiner_ivf_int8",
            32,
            new ZVecIvfIndexParam
            {
                Nlist = 4,
                NIters = 2,
                QuantizeType = ZVecQuantizeType.Int8
            });

        using var col = factory.CreateAndOpen(PathFor("refiner_ivf_int8"), schema);
        col.Insert(Enumerable.Range(1, 20)
            .Select(i => DenseDoc($"i{i}", "embedding", Vec(i, 32)))
            .ToArray()).IsSuccess.Should().BeTrue();

        var hits = col.Query(
            new ZVecQuery
            {
                FieldName = "embedding",
                Vector = Vec(1, 32),
                QueryParams = new ZVecIvfQueryParams { Nprobe = 4, IsUsingRefiner = true }
            },
            topk: 3,
            includeVector: false);

        hits.Should().NotBeEmpty();
        hits.Should().Contain(h => h.Id == "i1");
    }

    // ---------------------------------------------------------------------
    // G5-05 / F8: UTF-8 identifiers
    // ---------------------------------------------------------------------

    [Fact]
    public void Utf8Identifiers_1024ByteDocId_AndUnicodeCollectionName_Succeed()
    {
        var factory = EnsureFactory();
        var path = PathFor("utf8");
        var longId = new string('x', 1024);
        var collectionName = "zvec_向量库_λ_" + Guid.NewGuid().ToString("N")[..8];

        using (var col = factory.CreateAndOpen(
                   path,
                   VectorSchema(collectionName, 4, new ZVecFlatIndexParam())))
        {
            col.Schema!.Name.Should().Be(collectionName);
            col.Insert(DenseDoc(longId, "embedding", [1f, 0f, 0f, 0f])).IsSuccess.Should().BeTrue();

            var fetched = col.Fetch(longId, includeVector: false);
            fetched.Should().NotBeNull();
            fetched!.Id.Should().Be(longId);
            fetched.Id.Length.Should().Be(1024);

            var hits = col.Query(
                new ZVecQuery { FieldName = "embedding", Vector = new float[] { 1f, 0f, 0f, 0f } },
                topk: 1,
                includeVector: false);

            hits.Should().ContainSingle().Which.Id.Should().Be(longId);
        }

        using var reopened = factory.Open(path);
        reopened.Fetch(longId, includeVector: false).Should().NotBeNull();
    }

    // ---------------------------------------------------------------------
    // X1 / B4: rotated INT8 optimize
    // ---------------------------------------------------------------------

    [Fact]
    public void RotatedInt8Hnsw_InsertOptimizeQuery_Recalls()
    {
        var factory = EnsureFactory();
        var schema = VectorSchema(
            "rotated_hnsw",
            32,
            new ZVecHnswIndexParam
            {
                M = 8,
                EfConstruction = 64,
                QuantizeType = ZVecQuantizeType.Int8,
                EnableRotate = true
            });

        using var col = factory.CreateAndOpen(PathFor("rotated_hnsw"), schema);
        col.Insert(Enumerable.Range(1, 24)
            .Select(i => DenseDoc($"r{i}", "embedding", Vec(i, 32)))
            .ToArray()).IsSuccess.Should().BeTrue();

        col.Optimize();

        var hits = col.Query(
            new ZVecQuery
            {
                FieldName = "embedding",
                Vector = Vec(1, 32),
                QueryParams = new ZVecHnswQueryParams { EfSearch = 64 }
            },
            topk: 3,
            includeVector: false);

        hits.Should().NotBeEmpty();
        hits.Should().Contain(h => h.Id == "r1");
    }

    [Fact]
    public void RotatedInt8Ivf_InsertOptimizeQuery_Recalls()
    {
        var factory = EnsureFactory();
        var schema = VectorSchema(
            "rotated_ivf",
            32,
            new ZVecIvfIndexParam
            {
                Nlist = 4,
                NIters = 3,
                QuantizeType = ZVecQuantizeType.Int8,
                EnableRotate = true
            });

        using var col = factory.CreateAndOpen(PathFor("rotated_ivf"), schema);
        col.Insert(Enumerable.Range(1, 24)
            .Select(i => DenseDoc($"r{i}", "embedding", Vec(i, 32)))
            .ToArray()).IsSuccess.Should().BeTrue();

        col.Optimize();

        var hits = col.Query(
            new ZVecQuery
            {
                FieldName = "embedding",
                Vector = Vec(1, 32),
                QueryParams = new ZVecIvfQueryParams { Nprobe = 4 }
            },
            topk: 3,
            includeVector: false);

        hits.Should().NotBeEmpty();
        hits.Should().Contain(h => h.Id == "r1");
    }

    // ---------------------------------------------------------------------
    // X2: IVF-PQ inner product + radius filtering
    // ---------------------------------------------------------------------

    [Fact]
    public void IvfPq_InnerProduct_ReturnsSimilarityScores_AndRadiusFilters()
    {
        var factory = EnsureFactory();
        var schema = VectorSchema(
            "pq_ip",
            64,
            new ZVecIvfIndexParam
            {
                Nlist = 2,
                NIters = 2,
                MetricType = ZVecMetricType.Ip,
                QuantizeType = ZVecQuantizeType.Pq,
                PqParams = new ZVecPqQuantizerParams { NumBits = 8, NumChunk = 8 }
            });

        using var col = factory.CreateAndOpen(PathFor("pq_ip"), schema);
        col.Insert(Enumerable.Range(1, 8)
            .Select(i => DenseDoc($"p{i}", "embedding", Vec(i, 64)))
            .ToArray()).IsSuccess.Should().BeTrue();

        var all = col.Query(
            new ZVecQuery
            {
                FieldName = "embedding",
                Vector = Vec(1, 64),
                QueryParams = new ZVecIvfQueryParams { Nprobe = 2 }
            },
            topk: 8,
            includeVector: false);

        all.Should().HaveCount(8);
        all[0].Id.Should().Be("p1");
        // IP scores are similarities: descending (higher is closer), not normalized to distances.
        for (var i = 1; i < all.Count; i++)
            all[i - 1].Score.Should().BeGreaterThanOrEqualTo(all[i].Score);

        var filtered = col.Query(
            new ZVecQuery
            {
                FieldName = "embedding",
                Vector = Vec(1, 64),
                QueryParams = new ZVecIvfQueryParams { Nprobe = 2, Radius = 16f }
            },
            topk: 8,
            includeVector: false);

        filtered.Select(h => h.Id).Should().BeEquivalentTo(["p1", "p8", "p2"]);
        filtered.Should().OnlyContain(h => h.Score >= 16f);
    }

    // ---------------------------------------------------------------------
    // X4: reopen grouped query + concurrent iterators
    // ---------------------------------------------------------------------

    [Fact]
    public async Task ReopenGroupBy_AndConcurrentIterators_Succeed()
    {
        var factory = EnsureFactory();
        var path = PathFor("reopen_iterate");
        var schema = new ZVecCollectionSchema
        {
            Name = "reopen_iterate",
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
            Fields =
            [
                new ZVecFieldSchema { Name = "category", DataType = ZVecDataType.String },
                new ZVecFieldSchema { Name = "title", DataType = ZVecDataType.String }
            ]
        };

        using (var seed = factory.CreateAndOpen(path, schema))
        {
            seed.Insert(Enumerable.Range(0, 10)
                .Select(i => DenseDoc(
                    $"d{i}",
                    "embedding",
                    [i % 2 == 0 ? 1f : 0f, i % 2 == 0 ? 0f : 1f, 0f, 0f],
                    new Dictionary<string, object>
                    {
                        ["category"] = i % 2 == 0 ? "even" : "odd",
                        ["title"] = "D" + i
                    }))
                .ToArray()).IsSuccess.Should().BeTrue();
        }

        using var reopened = factory.Open(path);
        var groups = reopened.QueryGroupBy(new ZVecGroupByQuery
        {
            GroupByField = "category",
            GroupSize = 5,
            Topk = 2,
            IncludeVector = false,
            Query = new ZVecQuery { FieldName = "embedding", Vector = new float[] { 1f, 0f, 0f, 0f } }
        });

        groups.Should().HaveCount(2);
        groups.Select(g => g.GroupByValue).Should().BeEquivalentTo(["even", "odd"]);

        var token = TestContext.Current.CancellationToken;
        await ConcurrencyTestHelper.VerifyNoDeadlock(async ct =>
        {
            await ConcurrencyTestHelper.RunConcurrently(6, (workerId, _) =>
            {
                var ids = new List<string>();
                using var iterator = reopened.Iterate(new ZVecIterateOptions { IncludeVector = false });
                while (iterator.MoveNext())
                    ids.Add(iterator.Current.Id);

                ids.Should().HaveCount(10);
                ids.Should().OnlyHaveUniqueItems();
                ids.Should().Contain("d0");
                ids.Should().Contain("d9");
                return Task.CompletedTask;
            }, ct);
        }, TimeSpan.FromSeconds(30), token);
    }

    // ---------------------------------------------------------------------
    // X5: drop a quantized index
    // ---------------------------------------------------------------------

    [Fact]
    public void DropQuantizedIndex_CollectionRemainsHealthyAndQueryable()
    {
        var factory = EnsureFactory();
        var schema = VectorSchema(
            "drop_quantized",
            16,
            new ZVecHnswIndexParam
            {
                M = 8,
                EfConstruction = 64,
                QuantizeType = ZVecQuantizeType.Int8,
                EnableRotate = true
            });

        using var col = factory.CreateAndOpen(PathFor("drop_quantized"), schema);
        col.Insert(Enumerable.Range(1, 12)
            .Select(i => DenseDoc($"q{i}", "embedding", Vec(i, 16)))
            .ToArray()).IsSuccess.Should().BeTrue();
        col.Optimize();

        col.Query(
            new ZVecQuery { FieldName = "embedding", Vector = Vec(1, 16) },
            topk: 1,
            includeVector: false).Should().ContainSingle().Which.Id.Should().Be("q1");

        col.DropIndex("embedding");

        col.Insert(DenseDoc("q13", "embedding", Vec(13, 16))).IsSuccess.Should().BeTrue();
        col.Query(
            new ZVecQuery { FieldName = "embedding", Vector = Vec(1, 16) },
            topk: 1,
            includeVector: false).Should().ContainSingle().Which.Id.Should().Be("q1");

        col.CreateIndex("embedding", new ZVecFlatIndexParam());

        var hits = col.Query(
            new ZVecQuery { FieldName = "embedding", Vector = Vec(13, 16) },
            topk: 1,
            includeVector: false);
        hits.Should().ContainSingle().Which.Id.Should().Be("q13");

        col.Fetch("q13", includeVector: false).Should().NotBeNull();
        col.Stats.DocCount.Should().Be(13);
    }

    // ---------------------------------------------------------------------
    // X6: IVF Nprobe override + sparse HNSW multi-query
    // ---------------------------------------------------------------------

    [Fact]
    public void IvfQueryParams_NprobeOverride_IsForwardedAndRecalls()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(
            PathFor("ivf_nprobe"),
            VectorSchema("ivf_nprobe", 32, new ZVecIvfIndexParam { Nlist = 4, NIters = 2 }));

        col.Insert(Enumerable.Range(1, 40)
            .Select(i => DenseDoc($"n{i}", "embedding", Vec(i, 32)))
            .ToArray()).IsSuccess.Should().BeTrue();

        foreach (var nprobe in new[] { 1, 2, 4 })
        {
            var hits = col.Query(
                new ZVecQuery
                {
                    FieldName = "embedding",
                    Vector = Vec(1, 32),
                    QueryParams = new ZVecIvfQueryParams { Nprobe = nprobe }
                },
                topk: 5,
                includeVector: false);

            hits.Should().NotBeEmpty("Nprobe={0} must be accepted by native", nprobe);
            hits.Should().Contain(h => h.Id == "n1");
        }
    }

    [Fact]
    public void SparseHnsw_SubQueryInMultiQuery_RecallsAndForwardsEfSearch()
    {
        var factory = EnsureFactory();
        var schema = new ZVecCollectionSchema
        {
            Name = "sparse_hnsw",
            Vectors =
            [
                new ZVecVectorSchema
                {
                    Name = "dense",
                    DataType = ZVecDataType.VectorFp32,
                    Dimension = 8,
                    IndexParam = new ZVecHnswIndexParam { M = 8, EfConstruction = 64 }
                },
                new ZVecVectorSchema
                {
                    Name = "sparse",
                    DataType = ZVecDataType.SparseVectorFp32,
                    Dimension = 64,
                    IndexParam = new ZVecHnswIndexParam { MetricType = ZVecMetricType.Ip }
                }
            ],
            Fields = [new ZVecFieldSchema { Name = "title", DataType = ZVecDataType.String }]
        };

        using var col = factory.CreateAndOpen(PathFor("sparse_hnsw"), schema);
        col.Insert(
        [
            ZVecDoc.Create("s1",
                denseVectors: new Dictionary<string, ReadOnlyMemory<float>> { ["dense"] = Vec(1, 8) },
                sparseVectors: new Dictionary<string, IReadOnlyDictionary<int, float>>
                {
                    ["sparse"] = new Dictionary<int, float> { [1] = 1f, [5] = 2f }
                },
                fields: new Dictionary<string, object> { ["title"] = "one" }),
            ZVecDoc.Create("s2",
                denseVectors: new Dictionary<string, ReadOnlyMemory<float>> { ["dense"] = Vec(2, 8) },
                sparseVectors: new Dictionary<string, IReadOnlyDictionary<int, float>>
                {
                    ["sparse"] = new Dictionary<int, float> { [2] = 1f, [7] = 0.5f }
                },
                fields: new Dictionary<string, object> { ["title"] = "two" }),
            ZVecDoc.Create("s3",
                denseVectors: new Dictionary<string, ReadOnlyMemory<float>> { ["dense"] = Vec(3, 8) },
                sparseVectors: new Dictionary<string, IReadOnlyDictionary<int, float>>
                {
                    ["sparse"] = new Dictionary<int, float> { [1] = 0.9f, [5] = 1.8f }
                },
                fields: new Dictionary<string, object> { ["title"] = "three" })
        ]).IsSuccess.Should().BeTrue();

        var hits = col.Query(
        [
            new ZVecQuery
            {
                FieldName = "dense",
                Vector = Vec(1, 8),
                QueryParams = new ZVecHnswQueryParams { EfSearch = 32 }
            },
            new ZVecQuery
            {
                FieldName = "sparse",
                SparseVector = new Dictionary<int, float> { [1] = 1f, [5] = 2f },
                QueryParams = new ZVecHnswQueryParams { EfSearch = 32 }
            }
        ], topk: 3, reranker: new ZVecRrfReranker { TopN = 3 }, includeVector: false);

        hits.Should().NotBeEmpty();
        hits.Should().Contain(h => h.Id == "s1");
    }

    // ---------------------------------------------------------------------
    // X9: exact FLOAT/DOUBLE bounds + failed DDL resilience
    // ---------------------------------------------------------------------

    [Fact]
    public void ExactFloatAndDoubleBounds_AndFailedDdl_LeaveCollectionUsable()
    {
        var factory = EnsureFactory();
        var schema = new ZVecCollectionSchema
        {
            Name = "bounds",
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
            Fields =
            [
                new ZVecFieldSchema { Name = "score_f", DataType = ZVecDataType.Float, IndexParam = new ZVecInvertIndexParam() },
                new ZVecFieldSchema { Name = "score_d", DataType = ZVecDataType.Double, IndexParam = new ZVecInvertIndexParam() }
            ]
        };

        using var col = factory.CreateAndOpen(PathFor("bounds"), schema);
        col.Insert(
        [
            DenseDoc("b1", "embedding", Vec(1, 4), new Dictionary<string, object> { ["score_f"] = 1.5f, ["score_d"] = 1.5d }),
            DenseDoc("b2", "embedding", Vec(1, 4), new Dictionary<string, object> { ["score_f"] = 1.5001f, ["score_d"] = 1.5001d }),
            DenseDoc("b3", "embedding", Vec(1, 4), new Dictionary<string, object> { ["score_f"] = 2.5f, ["score_d"] = 2.5d })
        ]).IsSuccess.Should().BeTrue();
        col.Optimize();

        foreach (var field in new[] { "score_f", "score_d" })
        {
            var greater = col.Query(
                new ZVecQuery { FieldName = "embedding", Vector = Vec(1, 4) },
                topk: 5,
                filter: ZVecFilterBuilder.Create().Where(field, ZVecCompareOp.Gt, 1.5).Build(),
                includeVector: false);
            greater.Select(h => h.Id).Should().BeEquivalentTo(["b2", "b3"], "{0} > 1.5 excludes the exact 1.5 bound", field);

            var greaterOrEqual = col.Query(
                new ZVecQuery { FieldName = "embedding", Vector = Vec(1, 4) },
                topk: 5,
                filter: ZVecFilterBuilder.Create().Where(field, ZVecCompareOp.Ge, 1.5).Build(),
                includeVector: false);
            greaterOrEqual.Select(h => h.Id).Should().BeEquivalentTo(["b1", "b2", "b3"], "{0} >= 1.5 includes the exact bound", field);
        }

        // Failed DDL must not corrupt the collection.
        var duplicate = () => col.AddColumn(new ZVecFieldSchema { Name = "score_f", DataType = ZVecDataType.String });
        duplicate.Should().Throw<ZVecNativeException>()
            .Which.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);

        var missingIndex = () => col.CreateIndex("missing_field", new ZVecFlatIndexParam());
        missingIndex.Should().Throw<ZVecNativeException>()
            .Which.ErrorCode.Should().Be(ZVecErrorCode.NotFound);

        var missingDrop = () => col.DropColumn("missing_field");
        missingDrop.Should().Throw<ZVecNativeException>()
            .Which.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);

        col.Query(
                new ZVecQuery { FieldName = "embedding", Vector = Vec(1, 4) },
                topk: 5,
                includeVector: false)
            .Should().HaveCount(3);
    }

    [Fact]
    public void FailedSchemaCreate_DoesNotPoisonFactory()
    {
        var factory = EnsureFactory();
        var badPath = PathFor("failed_schema");
        var badSchema = VectorSchema(
            "failed_schema",
            8,
            new ZVecIvfIndexParam
            {
                Nlist = 4,
                QuantizeType = ZVecQuantizeType.Pq,
                PqParams = new ZVecPqQuantizerParams { NumBits = 8, NumChunk = 16 }
            });

        var act = () => factory.CreateAndOpen(badPath, badSchema);
        act.Should().Throw<ZVecNativeException>()
            .Which.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);

        using var healthy = factory.CreateAndOpen(
            PathFor("healthy_after_failed_schema"),
            VectorSchema("healthy_after_failed_schema", 8, new ZVecFlatIndexParam()));
        healthy.Insert(DenseDoc("ok", "embedding", Vec(1, 8))).IsSuccess.Should().BeTrue();
        healthy.Query(
                new ZVecQuery { FieldName = "embedding", Vector = Vec(1, 8) },
                topk: 1,
                includeVector: false)
            .Should().ContainSingle().Which.Id.Should().Be("ok");
    }

    // ---------------------------------------------------------------------
    // X10 / G5-03: 0-hit results
    // ---------------------------------------------------------------------

    [Fact]
    public void ZeroHitQueryMultiQueryGroupByAndFetch_ReturnEmpty()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(
            PathFor("zero_hit"),
            VectorSchema("zero_hit", 4, new ZVecFlatIndexParam()));

        var dense = new ZVecQuery { FieldName = "embedding", Vector = new float[] { 1f, 0f, 0f, 0f } };
        col.Query(dense, topk: 5, includeVector: false).Should().BeEmpty();
        col.Query([dense, new ZVecQuery { FieldName = "embedding", Vector = new float[] { 0f, 1f, 0f, 0f } }],
                topk: 5,
                includeVector: false)
            .Should().BeEmpty();
        col.QueryGroupBy(new ZVecGroupByQuery
        {
            GroupByField = "title",
            GroupSize = 2,
            Topk = 2,
            IncludeVector = false,
            Query = dense
        }).Should().BeEmpty();
        col.Fetch("missing", includeVector: false).Should().BeNull();
        col.Fetch(new[] { "missing-a", "missing-b" }, includeVector: false).Should().BeEmpty();

        col.Insert(
        [
            DenseDoc("z1", "embedding", [1f, 0f, 0f, 0f], new Dictionary<string, object> { ["title"] = "one" }),
            DenseDoc("z2", "embedding", [0f, 1f, 0f, 0f], new Dictionary<string, object> { ["title"] = "two" })
        ]).IsSuccess.Should().BeTrue();

        var filtered = col.Query(
            dense,
            topk: 5,
            filter: ZVecFilterBuilder.Create().Where("title", ZVecCompareOp.Eq, "nope").Build(),
            includeVector: false);
        filtered.Should().BeEmpty();
    }

    // ---------------------------------------------------------------------
    // G5-09 P2/P3 evidence: concurrent filtered HNSW + IS NULL / NOT IN / LIKE
    // ---------------------------------------------------------------------

    [Fact]
    public async Task ConcurrentFilteredHnswQueries_ReturnOnlyMatchingDocs()
    {
        var factory = EnsureFactory();
        var schema = new ZVecCollectionSchema
        {
            Name = "filtered_hnsw",
            Vectors =
            [
                new ZVecVectorSchema
                {
                    Name = "embedding",
                    DataType = ZVecDataType.VectorFp32,
                    Dimension = 8,
                    IndexParam = new ZVecHnswIndexParam { M = 8, EfConstruction = 64 }
                }
            ],
            Fields = [new ZVecFieldSchema { Name = "category", DataType = ZVecDataType.String }]
        };

        using var col = factory.CreateAndOpen(PathFor("filtered_hnsw"), schema);
        col.Insert(Enumerable.Range(0, 100)
            .Select(i => DenseDoc(
                $"f{i}",
                "embedding",
                Vec(i + 1, 8),
                new Dictionary<string, object> { ["category"] = i % 2 == 0 ? "keep" : "drop" }))
            .ToArray()).IsSuccess.Should().BeTrue();
        col.Optimize();

        var filter = ZVecFilterBuilder.Create().Where("category", ZVecCompareOp.Eq, "keep").Build();
        var token = TestContext.Current.CancellationToken;
        await ConcurrencyTestHelper.VerifyNoDeadlock(async ct =>
        {
            await ConcurrencyTestHelper.RunConcurrently(8, (workerId, _) =>
            {
                for (var i = 0; i < 10; i++)
                {
                    var hits = col.Query(
                        new ZVecQuery { FieldName = "embedding", Vector = Vec(workerId + 1, 8) },
                        topk: 5,
                        filter: filter,
                        includeVector: false);

                    hits.Should().NotBeEmpty();
                    hits.Should().OnlyContain(h => h.Id.StartsWith("f", StringComparison.Ordinal));
                    foreach (var hit in hits)
                        (int.Parse(hit.Id[1..]) % 2).Should().Be(0);
                }

                return Task.CompletedTask;
            }, ct);
        }, TimeSpan.FromSeconds(30), token);
    }

    [Fact]
    public void FilterBuilder_IsNullNotInAndLike_OnRealNative()
    {
        var factory = EnsureFactory();
        var schema = new ZVecCollectionSchema
        {
            Name = "filter_ops",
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
            Fields =
            [
                new ZVecFieldSchema { Name = "title", DataType = ZVecDataType.String, Nullable = true, IndexParam = new ZVecInvertIndexParam() },
                new ZVecFieldSchema { Name = "category", DataType = ZVecDataType.String, IndexParam = new ZVecInvertIndexParam() }
            ]
        };

        using var col = factory.CreateAndOpen(PathFor("filter_ops"), schema);
        col.Insert(
        [
            DenseDoc("n1", "embedding", Vec(1, 4), new Dictionary<string, object> { ["title"] = "Alpha", ["category"] = "x" }),
            DenseDoc("n2", "embedding", Vec(1, 4), new Dictionary<string, object> { ["category"] = "y" }),
            DenseDoc("n3", "embedding", Vec(1, 4), new Dictionary<string, object> { ["title"] = "Bravo", ["category"] = "x" })
        ]).IsSuccess.Should().BeTrue();

        var query = new ZVecQuery { FieldName = "embedding", Vector = Vec(1, 4) };

        col.Query(query, topk: 5,
                filter: ZVecFilterBuilder.Create().IsNull("title").Build(),
                includeVector: false)
            .Select(h => h.Id).Should().BeEquivalentTo(["n2"]);

        col.Query(query, topk: 5,
                filter: ZVecFilterBuilder.Create().IsNotNull("title").Build(),
                includeVector: false)
            .Select(h => h.Id).Should().BeEquivalentTo(["n1", "n3"]);

        col.Query(query, topk: 5,
                filter: ZVecFilterBuilder.Create().Not(b => b.In("category", "x")).Build(),
                includeVector: false)
            .Select(h => h.Id).Should().BeEquivalentTo(["n2"]);

        col.Query(query, topk: 5,
                filter: ZVecFilterBuilder.Create().Like("title", "Al%").Build(),
                includeVector: false)
            .Select(h => h.Id).Should().BeEquivalentTo(["n1"]);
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
