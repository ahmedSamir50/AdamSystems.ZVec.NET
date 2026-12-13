using BenchmarkDotNet.Attributes;
using ZVec.NET.Query;

namespace ZVec.NET.Benchmarks;

/// <summary>
/// 0.9.0 feature/performance benchmarks: read-only projection/no-vector HNSW, sealed inverted
/// range filtering, Fetch projection, GroupBy, Jieba FTS, IVF and Vamana query paths.
/// Uses smaller corpora than the primary 10k/768 suite so short jobs stay cheap; compare only
/// within one run (same machine/runtime), never against upstream C++/Python numbers.
/// </summary>
[MemoryDiagnoser]
[RankColumn]
public class V090PerformanceBench
{
    private const int Dimension = 128;
    private const int DocCount = 2_000;
    private const int SmallDocCount = 1_000;
    private const int FtsDocCount = 300;

    private ZVecFactory _factory = null!;
    private IZvecCollection _hnsw = null!;
    private IZvecCollection _ivf = null!;
    private IZvecCollection _vamana = null!;
    private IZvecCollection _fts = null!;
    private ZVecQuery _denseQuery = null!;
    private ZVecQuery _ivfQuery = null!;
    private ZVecQuery _vamanaQuery = null!;
    private ZVecQuery _ftsQuery = null!;
    private ZVecGroupByQuery _groupByQuery = null!;
    private string _rangeFilter = null!;
    private string _categoryFilter = null!;
    private string[] _fetchKeys = null!;
    private readonly string _root = Path.Combine(
        Path.GetTempPath(), $"zvec_bench_v090_{Guid.NewGuid():N}");

    [GlobalSetup]
    public void Setup()
    {
        if (!BenchmarkEnvironment.TryInitialize(out _factory))
            return;

        _denseQuery = new ZVecQuery
        {
            FieldName = BenchmarkEnvironment.VectorField,
            Vector = CreateVector(1),
            OutputFields = [BenchmarkEnvironment.ContentField]
        };
        _ivfQuery = new ZVecQuery
        {
            FieldName = BenchmarkEnvironment.VectorField,
            Vector = CreateVector(1),
            QueryParams = new ZVecIvfQueryParams { Nprobe = 8 }
        };
        _vamanaQuery = new ZVecQuery
        {
            FieldName = BenchmarkEnvironment.VectorField,
            Vector = CreateVector(1),
            QueryParams = new ZVecVamanaQueryParams { EfSearch = 64 }
        };
        _ftsQuery = new ZVecQuery
        {
            FieldName = "content",
            Fts = new ZVecFtsQuery
            {
                QueryString = "数据库",
                DefaultOperator = ZVecFtsDefaultOperator.Or
            }
        };
        _groupByQuery = new ZVecGroupByQuery
        {
            GroupByField = "category",
            GroupSize = 3,
            Topk = 10,
            IncludeVector = false,
            Query = new ZVecQuery
            {
                FieldName = BenchmarkEnvironment.VectorField,
                Vector = CreateVector(1)
            }
        };
        _rangeFilter = ZVecFilterBuilder.Create()
            .Where("rank", ZVecCompareOp.Ge, DocCount / 2)
            .Build();
        _categoryFilter = ZVecFilterBuilder.Create()
            .Where("category", ZVecCompareOp.Eq, "keep")
            .Build();
        _fetchKeys = Enumerable.Range(0, 32).Select(i => $"seed_{i:D5}").ToArray();

        _hnsw = _factory.CreateAndOpen(
            Path.Combine(_root, "hnsw"),
            DenseSchema("v090_hnsw", new ZVecHnswIndexParam()));
        SeedDense(_hnsw, DocCount);
        _hnsw.Optimize();

        _ivf = _factory.CreateAndOpen(
            Path.Combine(_root, "ivf"),
            DenseSchema("v090_ivf", new ZVecIvfIndexParam { Nlist = 16, NIters = 3 }));
        SeedDense(_ivf, SmallDocCount);

        _vamana = _factory.CreateAndOpen(
            Path.Combine(_root, "vamana"),
            DenseSchema("v090_vamana", new ZVecVamanaIndexParam { MaxDegree = 32, SearchListSize = 64 }));
        SeedDense(_vamana, SmallDocCount);

        _fts = _factory.CreateAndOpen(
            Path.Combine(_root, "fts"),
            new ZVecCollectionSchema
            {
                Name = "v090_fts",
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
                            Filters = [ZVecFtsTokenFilter.Lowercase]
                        }
                    }
                ]
            });
        SeedFts(_fts, FtsDocCount);

        // Warm every path once so JIT/OS cache effects do not dominate the first iteration.
        _ = _hnsw.Query(_denseQuery, topk: ZVecDefaults.Query.Topk, includeVector: false);
        _ = _hnsw.Query(_denseQuery, topk: ZVecDefaults.Query.Topk, includeVector: true);
        _ = _ivf.Query(_ivfQuery, topk: ZVecDefaults.Query.Topk, includeVector: false);
        _ = _vamana.Query(_vamanaQuery, topk: ZVecDefaults.Query.Topk, includeVector: false);
        _ = _fts.Query(_ftsQuery, topk: ZVecDefaults.Query.Topk, includeVector: false);
        _ = _hnsw.QueryGroupBy(_groupByQuery);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        Destroy(_hnsw);
        Destroy(_ivf);
        Destroy(_vamana);
        Destroy(_fts);
        _factory?.Shutdown();
        TryDelete(_root);
    }

    /// <summary>P4 / read-only projection: HNSW search with a narrow scalar projection and no vectors.</summary>
    [Benchmark(Baseline = true)]
    public IReadOnlyList<ZVecDoc> Hnsw_Query_NoVector_Projected()
    {
        if (!_factory.IsInitialized)
            return [];

        return _hnsw.Query(_denseQuery, topk: ZVecDefaults.Query.Topk, includeVector: false);
    }

    /// <summary>P4 baseline: all scalar fields, still no result vectors.</summary>
    [Benchmark]
    public IReadOnlyList<ZVecDoc> Hnsw_Query_NoVector_AllFields()
    {
        if (!_factory.IsInitialized)
            return [];

        return _hnsw.Query(
            new ZVecQuery { FieldName = BenchmarkEnvironment.VectorField, Vector = CreateVector(1) },
            topk: ZVecDefaults.Query.Topk,
            includeVector: false);
    }

    /// <summary>Full materialization path for contrast with the no-vector rows.</summary>
    [Benchmark]
    public IReadOnlyList<ZVecDoc> Hnsw_Query_WithVectors()
    {
        if (!_factory.IsInitialized)
            return [];

        return _hnsw.Query(_denseQuery, topk: ZVecDefaults.Query.Topk, includeVector: true);
    }

    /// <summary>P2: filtered HNSW (sealed inverted category predicate).</summary>
    [Benchmark]
    public IReadOnlyList<ZVecDoc> Hnsw_Query_Filtered()
    {
        if (!_factory.IsInitialized)
            return [];

        return _hnsw.Query(
            _denseQuery,
            topk: ZVecDefaults.Query.Topk,
            filter: _categoryFilter,
            includeVector: false);
    }

    /// <summary>P1: cached range bitmap on the sealed inverted <c>rank</c> field.</summary>
    [Benchmark]
    public IReadOnlyList<ZVecDoc> Invert_SealedRange()
    {
        if (!_factory.IsInitialized)
            return [];

        return _hnsw.Query(
            _denseQuery,
            topk: ZVecDefaults.Query.Topk,
            filter: _rangeFilter,
            includeVector: false);
    }

    /// <summary>P7: batch Fetch with scalar-only projection.</summary>
    [Benchmark]
    public IReadOnlyList<ZVecDoc> Fetch_Batch_Projected()
    {
        if (!_factory.IsInitialized)
            return [];

        return _hnsw.Fetch(_fetchKeys, outputFields: [BenchmarkEnvironment.ContentField], includeVector: false);
    }

    /// <summary>Grouped vector search on a sealed HNSW collection.</summary>
    [Benchmark]
    public IReadOnlyList<ZVecGroupResult> GroupBy_Hnsw()
    {
        if (!_factory.IsInitialized)
            return [];

        return _hnsw.QueryGroupBy(_groupByQuery);
    }

    /// <summary>P8: Jieba FTS query using the embedded dictionary.</summary>
    [Benchmark]
    public IReadOnlyList<ZVecDoc> JiebaFts_Query()
    {
        if (!_factory.IsInitialized)
            return [];

        return _fts.Query(_ftsQuery, topk: ZVecDefaults.Query.Topk, includeVector: false);
    }

    /// <summary>P5: IVF query (workspace reuse / mmap prefetch inherited from native 0.9.0).</summary>
    [Benchmark]
    public IReadOnlyList<ZVecDoc> Ivf_Query_NoVector()
    {
        if (!_factory.IsInitialized)
            return [];

        return _ivf.Query(_ivfQuery, topk: ZVecDefaults.Query.Topk, includeVector: false);
    }

    /// <summary>P6: Vamana query on the two-pass default build.</summary>
    [Benchmark]
    public IReadOnlyList<ZVecDoc> Vamana_Query_NoVector()
    {
        if (!_factory.IsInitialized)
            return [];

        return _vamana.Query(_vamanaQuery, topk: ZVecDefaults.Query.Topk, includeVector: false);
    }

    private static ZVecCollectionSchema DenseSchema(string name, ZVecIndexParam index) => new()
    {
        Name = name,
        Fields =
        [
            new ZVecFieldSchema { Name = BenchmarkEnvironment.ContentField, DataType = ZVecDataType.String },
            new ZVecFieldSchema { Name = "category", DataType = ZVecDataType.String, IndexParam = new ZVecInvertIndexParam() },
            new ZVecFieldSchema { Name = "rank", DataType = ZVecDataType.Int32, IndexParam = new ZVecInvertIndexParam() }
        ],
        Vectors =
        [
            new ZVecVectorSchema
            {
                Name = BenchmarkEnvironment.VectorField,
                DataType = ZVecDataType.VectorFp32,
                Dimension = Dimension,
                IndexParam = index
            }
        ]
    };

    private static void SeedDense(IZvecCollection collection, int count)
    {
        const int chunkSize = 500;
        for (var offset = 0; offset < count; offset += chunkSize)
        {
            var n = Math.Min(chunkSize, count - offset);
            var docs = new ZVecDoc[n];
            for (var i = 0; i < n; i++)
            {
                var id = offset + i;
                docs[i] = ZVecDoc.Create(
                    $"seed_{id:D5}",
                    denseVectors: new Dictionary<string, ReadOnlyMemory<float>>
                    {
                        [BenchmarkEnvironment.VectorField] = CreateVector(id)
                    },
                    fields: new Dictionary<string, object>
                    {
                        [BenchmarkEnvironment.ContentField] = $"seed document {id}",
                        ["category"] = id % 2 == 0 ? "keep" : "drop",
                        ["rank"] = id
                    });
            }

            collection.Insert(docs);
        }
    }

    private static void SeedFts(IZvecCollection collection, int count)
    {
        const int chunkSize = 100;
        for (var offset = 0; offset < count; offset += chunkSize)
        {
            var n = Math.Min(chunkSize, count - offset);
            var docs = new ZVecDoc[n];
            for (var i = 0; i < n; i++)
            {
                var id = offset + i;
                docs[i] = ZVecDoc.Create(
                    $"fts_{id:D4}",
                    fields: new Dictionary<string, object>
                    {
                        ["content"] = $"阿里巴巴 向量 数据库 文档 {id} 分类 {id % 10}"
                    });
            }

            collection.Insert(docs);
        }
    }

    private static float[] CreateVector(int seed)
    {
        var vector = new float[Dimension];
        for (var i = 0; i < vector.Length; i++)
            vector[i] = ((seed * 31 + i * 17) % 251) / 251f;
        return vector;
    }

    private static void Destroy(IZvecCollection? collection)
    {
        try { collection?.Destroy(); }
        catch { /* benchmark cleanup */ }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, true);
        }
        catch { /* benchmark cleanup */ }
    }
}
