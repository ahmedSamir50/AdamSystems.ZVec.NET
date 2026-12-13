using FluentAssertions;

namespace ZVec.NET.Tests.Integration;

/// <summary>
/// Real-native coverage for the 0.9.0 <c>output_fields</c> projections across Fetch, single Query,
/// multi-query, and the null-vs-empty rules of each C API surface.
/// </summary>
[Collection(nameof(NativeSessionCollection))]
public class OutputFieldsIntegrationTests : IClassFixture<ZVecRealNativeFixture>, IDisposable
{
    private readonly ZVecRealNativeFixture _fixture;
    private readonly string _path;
    private IZvecFactory? _factory;

    public OutputFieldsIntegrationTests(ZVecRealNativeFixture fixture)
    {
        _fixture = fixture;
        _path = Path.Combine(Path.GetTempPath(), $"zvec_output_fields_{Guid.NewGuid():N}");
    }

    private IZvecFactory EnsureFactory()
    {
        _fixture.SkipIfNotAvailable();
        _factory ??= new ZVecFactory();
        _factory.Initialize();
        return _factory;
    }

    private static ZVecCollectionSchema Schema() => new()
    {
        Name = "projection_it",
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
            new ZVecFieldSchema { Name = "title", DataType = ZVecDataType.String },
            new ZVecFieldSchema { Name = "category", DataType = ZVecDataType.String }
        ]
    };

    private static ZVecDoc Doc(string id) =>
        ZVecDoc.Create(
            id,
            denseVectors: new Dictionary<string, ReadOnlyMemory<float>>
            {
                ["embedding"] = new float[] { 1f, 0f, 0f, 0f }
            },
            fields: new Dictionary<string, object>
            {
                ["title"] = "Title " + id,
                ["category"] = "cat"
            });

    private IZvecCollection Seed()
    {
        var col = EnsureFactory().CreateAndOpen(_path, Schema());
        col.Insert([Doc("p1"), Doc("p2")]).IsSuccess.Should().BeTrue();
        return col;
    }

    [Fact]
    public void Fetch_WithProjection_ReturnsOnlyRequestedFields()
    {
        using var col = Seed();

        var doc = col.Fetch("p1", outputFields: ["title"], includeVector: false);

        doc.Should().NotBeNull();
        doc!.Fields.Should().ContainKey("title");
        doc.Fields.Should().NotContainKey("category");
    }

    [Fact]
    public void Fetch_WithNullProjection_ReturnsAllFields()
    {
        using var col = Seed();

        var doc = col.Fetch("p1", outputFields: null, includeVector: false);

        doc.Should().NotBeNull();
        doc!.Fields.Should().ContainKeys("title", "category");
    }

    [Fact]
    public void Fetch_WithEmptyProjection_Throws()
    {
        using var col = Seed();

        var act = () => col.Fetch("p1", outputFields: [], includeVector: false);

        act.Should().Throw<ArgumentException>()
            .WithMessage($"*{ZVecDefaults.Errors.OutputFieldsEmptyOnFetch}*");
    }

    [Fact]
    public void FetchBatch_WithProjection_ReturnsOnlyRequestedFields()
    {
        using var col = Seed();

        var docs = col.Fetch(new[] { "p1", "p2" }, outputFields: ["title"], includeVector: false);

        docs.Should().HaveCount(2);
        docs.Should().OnlyContain(d =>
            d.Fields.ContainsKey("title") && !d.Fields.ContainsKey("category"));
    }

    [Fact]
    public void FetchBatch_WithEmptyProjection_Throws()
    {
        using var col = Seed();

        var act = () => col.Fetch(new[] { "p1" }, outputFields: [], includeVector: false);

        act.Should().Throw<ArgumentException>()
            .WithMessage($"*{ZVecDefaults.Errors.OutputFieldsEmptyOnFetch}*");
    }

    [Fact]
    public async Task FetchAsync_WithProjection_AndEmptyProjection()
    {
        using var col = Seed();

        var doc = await col.FetchAsync("p1", outputFields: ["title"], includeVector: false);
        doc.Should().NotBeNull();
        doc!.Fields.Should().ContainKey("title");
        doc.Fields.Should().NotContainKey("category");

        var batch = await col.FetchAsync(new[] { "p1", "p2" }, outputFields: ["category"], includeVector: false);
        batch.Should().OnlyContain(d =>
            d.Fields.ContainsKey("category") && !d.Fields.ContainsKey("title"));

        var act = async () => await col.FetchAsync("p1", outputFields: [], includeVector: false);
        await act.Should().ThrowAsync<ArgumentException>();

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var cancelled = async () =>
            await col.FetchAsync("p1", outputFields: ["title"], includeVector: false, ct: cts.Token);
        await cancelled.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public void SingleQuery_WithProjection_ReturnsOnlyRequestedFields()
    {
        using var col = Seed();

        var hits = col.Query(
            new ZVecQuery
            {
                FieldName = "embedding",
                Vector = new float[] { 1f, 0f, 0f, 0f },
                OutputFields = ["title"]
            },
            topk: 2,
            includeVector: false);

        hits.Should().NotBeEmpty();
        hits.Should().OnlyContain(d =>
            d.Fields.ContainsKey("title") && !d.Fields.ContainsKey("category"));
    }

    [Fact]
    public void SingleQuery_WithNullProjection_ReturnsAllFields()
    {
        using var col = Seed();

        var hits = col.Query(
            new ZVecQuery
            {
                FieldName = "embedding",
                Vector = new float[] { 1f, 0f, 0f, 0f }
            },
            topk: 2,
            includeVector: false);

        hits.Should().NotBeEmpty();
        hits.Should().OnlyContain(d =>
            d.Fields.ContainsKey("title") && d.Fields.ContainsKey("category"));
    }

    [Fact]
    public void SingleQuery_WithEmptyProjection_Throws()
    {
        using var col = Seed();

        var act = () => col.Query(
            new ZVecQuery
            {
                FieldName = "embedding",
                Vector = new float[] { 1f, 0f, 0f, 0f },
                OutputFields = []
            },
            topk: 1,
            includeVector: false);

        act.Should().Throw<ArgumentException>()
            .WithMessage($"*{ZVecDefaults.Errors.OutputFieldsEmptyOnQuery}*");
    }

    [Fact]
    public void MultiQuery_WithProjection_ReturnsOnlyRequestedFields()
    {
        using var col = Seed();
        var queries = new List<ZVecQuery>
        {
            new() { FieldName = "embedding", Vector = new float[] { 1f, 0f, 0f, 0f } },
            new() { FieldName = "embedding", Vector = new float[] { 0f, 1f, 0f, 0f } }
        };

        var hits = col.Query(queries, outputFields: ["title"], topk: 2, includeVector: false);

        hits.Should().NotBeEmpty();
        hits.Should().OnlyContain(d =>
            d.Fields.ContainsKey("title") && !d.Fields.ContainsKey("category"));
    }

    [Fact]
    public void MultiQuery_WithEmptyProjection_ReturnsIdsOnly()
    {
        using var col = Seed();
        var queries = new List<ZVecQuery>
        {
            new() { FieldName = "embedding", Vector = new float[] { 1f, 0f, 0f, 0f } },
            new() { FieldName = "embedding", Vector = new float[] { 0f, 1f, 0f, 0f } }
        };

        var hits = col.Query(queries, outputFields: [], topk: 2, includeVector: false);

        hits.Should().NotBeEmpty();
        hits.Should().OnlyContain(d => d.Fields.Count == 0);
    }

    [Fact]
    public void MultiQuery_TopLevelProjection_WinsOverSubQueryProjections()
    {
        using var col = Seed();
        var queries = new List<ZVecQuery>
        {
            new()
            {
                FieldName = "embedding",
                Vector = new float[] { 1f, 0f, 0f, 0f },
                OutputFields = ["title"]
            },
            new()
            {
                FieldName = "embedding",
                Vector = new float[] { 0f, 1f, 0f, 0f },
                OutputFields = ["title"]
            }
        };

        var hits = col.Query(queries, outputFields: ["category"], topk: 2, includeVector: false);

        hits.Should().NotBeEmpty();
        hits.Should().OnlyContain(d =>
            d.Fields.ContainsKey("category") && !d.Fields.ContainsKey("title"));
    }

    [Fact]
    public void MultiQuery_IdenticalSubQueryProjections_AreUsedWhenTopLevelIsNull()
    {
        using var col = Seed();
        var queries = new List<ZVecQuery>
        {
            new()
            {
                FieldName = "embedding",
                Vector = new float[] { 1f, 0f, 0f, 0f },
                OutputFields = ["title"]
            },
            new()
            {
                FieldName = "embedding",
                Vector = new float[] { 0f, 1f, 0f, 0f },
                OutputFields = ["title"]
            }
        };

        var hits = col.Query(queries, outputFields: null, topk: 2, includeVector: false);

        hits.Should().NotBeEmpty();
        hits.Should().OnlyContain(d =>
            d.Fields.ContainsKey("title") && !d.Fields.ContainsKey("category"));
    }

    [Fact]
    public void MultiQuery_ConflictingSubQueryProjections_Throw()
    {
        using var col = Seed();
        var queries = new List<ZVecQuery>
        {
            new()
            {
                FieldName = "embedding",
                Vector = new float[] { 1f, 0f, 0f, 0f },
                OutputFields = ["title"]
            },
            new()
            {
                FieldName = "embedding",
                Vector = new float[] { 1f, 0f, 0f, 0f },
                OutputFields = ["category"]
            }
        };

        var act = () => col.Query(queries, topk: 2, includeVector: false);

        act.Should().Throw<ArgumentException>()
            .WithMessage($"*{ZVecDefaults.Errors.OutputFieldsConflictInMultiQuery}*");
    }

    [Fact]
    public void MultiQuery_IncludeVector_ControlsVectors()
    {
        using var col = Seed();
        var queries = new List<ZVecQuery>
        {
            new() { FieldName = "embedding", Vector = new float[] { 1f, 0f, 0f, 0f } },
            new() { FieldName = "embedding", Vector = new float[] { 0f, 1f, 0f, 0f } }
        };

        var without = col.Query(queries, topk: 2, includeVector: false);
        without.Should().OnlyContain(d => d.DenseVectors.Count == 0);

        var with = col.Query(queries, topk: 2, includeVector: true);
        with.Should().OnlyContain(d => d.DenseVectors.ContainsKey("embedding"));
    }

    [Fact]
    public void Iterate_ProjectionAndIncludeVector_AreApplied()
    {
        using var col = Seed();

        var all = col.Iterate().ToList();
        all.Should().HaveCount(2);
        all.Should().OnlyContain(d => d.DenseVectors.ContainsKey("embedding"));
        all.Should().OnlyContain(d => d.Fields.ContainsKey("category"));

        var projected = col.Iterate(new ZVecIterateOptions
        {
            OutputFields = ["title"],
            IncludeVector = false
        }).ToList();
        projected.Should().OnlyContain(d =>
            d.Fields.ContainsKey("title") &&
            !d.Fields.ContainsKey("category") &&
            d.DenseVectors.Count == 0);

        var idsOnly = col.Iterate(new ZVecIterateOptions
        {
            OutputFields = [],
            IncludeVector = false
        }).ToList();
        idsOnly.Should().HaveCount(2);
        idsOnly.Should().OnlyContain(d => d.Fields.Count == 0);
    }

    [Fact]
    public async Task MultiQueryAsync_WithProjection_ReturnsOnlyRequestedFields()
    {
        using var col = Seed();
        var queries = new List<ZVecQuery>
        {
            new() { FieldName = "embedding", Vector = new float[] { 1f, 0f, 0f, 0f } },
            new() { FieldName = "embedding", Vector = new float[] { 0f, 1f, 0f, 0f } }
        };

        var hits = await col.QueryAsync(queries, outputFields: ["category"], topk: 2, includeVector: false);

        hits.Should().NotBeEmpty();
        hits.Should().OnlyContain(d =>
            d.Fields.ContainsKey("category") && !d.Fields.ContainsKey("title"));
    }

    public void Dispose()
    {
        _factory?.Dispose();
        if (Directory.Exists(_path))
        {
            try { Directory.Delete(_path, true); }
            catch { /* best effort */ }
        }
    }
}
