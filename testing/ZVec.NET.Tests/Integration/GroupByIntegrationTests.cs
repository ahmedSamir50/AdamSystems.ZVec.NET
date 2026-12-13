using FluentAssertions;
using ZVec.NET.Mapping;

namespace ZVec.NET.Tests.Integration;

/// <summary>
/// End-to-end coverage for the zvec v0.9.0 grouped-query C API
/// (<c>zvec_collection_group_by_query</c> + <c>zvec_group_results_free</c>).
/// </summary>
[Collection(nameof(NativeSessionCollection))]
public class GroupByIntegrationTests : IClassFixture<ZVecRealNativeFixture>, IDisposable
{
    private readonly ZVecRealNativeFixture _fixture;
    private readonly string _path;
    private IZvecFactory? _factory;

    public GroupByIntegrationTests(ZVecRealNativeFixture fixture)
    {
        _fixture = fixture;
        _path = Path.Combine(Path.GetTempPath(), $"zvec_group_by_{Guid.NewGuid():N}");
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
        Name = "group_by_it",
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

    private static ZVecDoc Doc(string id, string category, string title, float[] vector) =>
        ZVecDoc.Create(
            id,
            denseVectors: new Dictionary<string, ReadOnlyMemory<float>> { ["embedding"] = vector },
            fields: new Dictionary<string, object>
            {
                ["category"] = category,
                ["title"] = title
            });

    private static ZVecDoc[] SeedDocs() =>
    [
        Doc("a1", "a", "A one", [1f, 0f, 0f, 0f]),
        Doc("a2", "a", "A two", [0.9f, 0.1f, 0f, 0f]),
        Doc("b1", "b", "B one", [0f, 1f, 0f, 0f]),
        Doc("b2", "b", "B two", [0f, 0.9f, 0.1f, 0f]),
        Doc("c1", "c", "C one", [0f, 0f, 1f, 0f])
    ];

    private static ZVecGroupByQuery Query(
        IReadOnlyList<string>? outputFields = null,
        bool includeVector = false) =>
        new()
        {
            GroupByField = "category",
            GroupSize = 2,
            Topk = 3,
            IncludeVector = includeVector,
            OutputFields = outputFields,
            Query = new ZVecQuery
            {
                FieldName = "embedding",
                Vector = new float[] { 1f, 0f, 0f, 0f }
            }
        };

    [Fact]
    public void GroupBy_ReturnsGroupsAndPerGroupTopK()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(_path, Schema());
        col.Insert(SeedDocs()).IsSuccess.Should().BeTrue();

        var groups = col.QueryGroupBy(Query());

        groups.Select(g => g.GroupByValue).Should().BeEquivalentTo(["a", "b", "c"]);
        groups.Single(g => g.GroupByValue == "a").Docs.Select(d => d.Id)
            .Should().Equal(["a1", "a2"]);
        // b2 ([0, 0.9, 0.1, 0]) is closer to [1, 0, 0, 0] than b1 ([0, 1, 0, 0]).
        groups.Single(g => g.GroupByValue == "b").Docs.Select(d => d.Id)
            .Should().Equal(["b2", "b1"]);
        groups.Single(g => g.GroupByValue == "c").Docs.Should().ContainSingle()
            .Which.Id.Should().Be("c1");
    }

    [Fact]
    public void GroupBy_EmptyCollection_ReturnsEmpty()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(_path, Schema());

        col.QueryGroupBy(Query()).Should().BeEmpty();
    }

    [Fact]
    public void GroupBy_Filter_ExcludesGroups()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(_path, Schema());
        col.Insert(SeedDocs()).IsSuccess.Should().BeTrue();

        var gq = new ZVecGroupByQuery
        {
            GroupByField = "category",
            GroupSize = 1,
            Topk = 3,
            IncludeVector = false,
            Filter = "category = \"b\"",
            Query = new ZVecQuery
            {
                FieldName = "embedding",
                Vector = new float[] { 1f, 0f, 0f, 0f }
            }
        };

        var groups = col.QueryGroupBy(gq);

        groups.Should().ContainSingle().Which.GroupByValue.Should().Be("b");
    }

    [Fact]
    public void GroupBy_OutputFields_ProjectsScalarFields()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(_path, Schema());
        col.Insert(SeedDocs()).IsSuccess.Should().BeTrue();

        var groups = col.QueryGroupBy(Query(outputFields: ["title"]));

        groups.SelectMany(g => g.Docs).Should().OnlyContain(d =>
            d.Fields.ContainsKey("title") && !d.Fields.ContainsKey("category"));
        groups.Single(g => g.GroupByValue == "a").Docs[0].Fields["title"].Should().Be("A one");
    }

    [Fact]
    public void GroupBy_IncludeVector_ControlsDenseVectors()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(_path, Schema());
        col.Insert(SeedDocs()).IsSuccess.Should().BeTrue();

        var without = col.QueryGroupBy(Query(includeVector: false));
        without.SelectMany(g => g.Docs).Should().OnlyContain(d => d.DenseVectors.Count == 0);

        var with = col.QueryGroupBy(Query(includeVector: true));
        with.SelectMany(g => g.Docs).Should().OnlyContain(d => d.DenseVectors.ContainsKey("embedding"));
    }

    [Fact]
    public void GroupBy_InnerQueryOutputFields_UsedWhenGroupQueryHasNone()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(_path, Schema());
        col.Insert(SeedDocs()).IsSuccess.Should().BeTrue();

        var gq = Query();
        gq = new ZVecGroupByQuery
        {
            GroupByField = gq.GroupByField,
            GroupSize = gq.GroupSize,
            Topk = gq.Topk,
            IncludeVector = false,
            Query = new ZVecQuery
            {
                FieldName = "embedding",
                Vector = new float[] { 1f, 0f, 0f, 0f },
                OutputFields = ["category"]
            }
        };

        var groups = col.QueryGroupBy(gq);

        groups.SelectMany(g => g.Docs).Should().OnlyContain(d =>
            d.Fields.ContainsKey("category") && !d.Fields.ContainsKey("title"));
    }

    [Fact]
    public async Task GroupByAsync_ReturnsSameGroups_AndHonorsCancellation()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(_path, Schema());
        col.Insert(SeedDocs()).IsSuccess.Should().BeTrue();

        var groups = await col.QueryGroupByAsync(Query());
        groups.Should().HaveCount(3);

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var act = async () => await col.QueryGroupByAsync(Query(), cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public void GroupBy_SurvivesReopen()
    {
        var factory = EnsureFactory();
        using (var col = factory.CreateAndOpen(_path, Schema()))
        {
            col.Insert(SeedDocs()).IsSuccess.Should().BeTrue();
        }

        using var reopened = factory.Open(_path);
        var groups = reopened.QueryGroupBy(Query());

        groups.Should().HaveCount(3);
        groups.SelectMany(g => g.Docs).Select(d => d.Id)
            .Should().BeEquivalentTo(["a1", "a2", "b1", "b2", "c1"]);
    }

    [Fact]
    public void GroupBy_Repeated100Times_DoesNotLeakOrCorrupt()
    {
        var factory = EnsureFactory();
        using var col = factory.CreateAndOpen(_path, Schema());
        col.Insert(SeedDocs()).IsSuccess.Should().BeTrue();

        for (var i = 0; i < 100; i++)
        {
            var groups = col.QueryGroupBy(Query(includeVector: i % 2 == 0));
            groups.Should().HaveCount(3);
            groups.Sum(g => g.Docs.Count).Should().Be(5);
        }
    }

    [Fact]
    public void GroupBy_TypedCollection_MapsRecordsAndScores()
    {
        var factory = EnsureFactory();
        var schema = ZVecCollectionSchemaBuilder.From<Product>().Build();
        using var untyped = factory.CreateAndOpen(_path, schema);
        var typed = new ZVecCollection<Product>(untyped);
        typed.Insert(
        [
            new Product
            {
                Id = "p1",
                Title = "One",
                Category = "a",
                Embedding = new float[] { 1f, 0f, 0f, 0f }
            },
            new Product
            {
                Id = "p2",
                Title = "Two",
                Category = "a",
                Embedding = new float[] { 0.8f, 0.2f, 0f, 0f }
            }
        ]).IsSuccess.Should().BeTrue();

        var vectorName = typed.Schema!.Vectors.Single().Name;
        var groupField = typed.Schema.Fields.Single(f =>
            string.Equals(f.Name, "Category", StringComparison.OrdinalIgnoreCase)).Name;
        var groups = typed.QueryGroupBy(new ZVecGroupByQuery
        {
            GroupByField = groupField,
            GroupSize = 2,
            Topk = 3,
            IncludeVector = false,
            Query = new ZVecQuery
            {
                FieldName = vectorName,
                Vector = new float[] { 1f, 0f, 0f, 0f }
            }
        });

        groups.Should().ContainSingle().Which.GroupByValue.Should().Be("a");
        groups[0].Hits.Select(h => h.Record.Id).Should().Equal(["p1", "p2"]);
        groups[0].Hits.Select(h => h.Record.Title).Should().Equal(["One", "Two"]);
    }

    [Fact]
    public async Task TypedCollection_GroupByAsync_AndFlush_DelegateToUntyped()
    {
        var factory = EnsureFactory();
        var schema = ZVecCollectionSchemaBuilder.From<Product>().Build();
        using var untyped = factory.CreateAndOpen(_path, schema);
        var typed = new ZVecCollection<Product>(untyped);
        typed.Insert(
        [
            new Product
            {
                Id = "p1",
                Title = "One",
                Category = "a",
                Embedding = new float[] { 1f, 0f, 0f, 0f }
            }
        ]).IsSuccess.Should().BeTrue();

        typed.Flush();
        await typed.FlushAsync();

        var vectorName = typed.Schema!.Vectors.Single().Name;
        var groupField = typed.Schema.Fields.Single(f =>
            string.Equals(f.Name, "Category", StringComparison.OrdinalIgnoreCase)).Name;
        var groups = await typed.QueryGroupByAsync(new ZVecGroupByQuery
        {
            GroupByField = groupField,
            GroupSize = 1,
            Topk = 1,
            IncludeVector = false,
            Query = new ZVecQuery
            {
                FieldName = vectorName,
                Vector = new float[] { 1f, 0f, 0f, 0f }
            }
        });

        groups.Should().ContainSingle();
        groups[0].Hits.Should().ContainSingle().Which.Record.Id.Should().Be("p1");
    }

    private sealed class Product
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string Category { get; set; } = "";

        [ZVecVector(4)]
        public ReadOnlyMemory<float> Embedding { get; set; }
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
