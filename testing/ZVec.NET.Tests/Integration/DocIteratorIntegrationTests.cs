using FluentAssertions;

namespace ZVec.NET.Tests.Integration;

/// <summary>
/// Lifecycle and option-combination coverage for <see cref="ZVecDocIterator"/> after the 0.9.0
/// options/null-vs-empty changes.
/// </summary>
[Collection(nameof(NativeSessionCollection))]
public class DocIteratorIntegrationTests : IClassFixture<ZVecRealNativeFixture>, IDisposable
{
    private readonly ZVecRealNativeFixture _fixture;
    private readonly string _path;
    private IZvecFactory? _factory;

    public DocIteratorIntegrationTests(ZVecRealNativeFixture fixture)
    {
        _fixture = fixture;
        _path = Path.Combine(Path.GetTempPath(), $"zvec_iterator_{Guid.NewGuid():N}");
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
        Name = "iterator_it",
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

    private IZvecCollection Seed()
    {
        var col = EnsureFactory().CreateAndOpen(_path, Schema());
        col.Insert(
        [
            ZVecDoc.Create("i1",
                denseVectors: new Dictionary<string, ReadOnlyMemory<float>>
                {
                    ["embedding"] = new float[] { 1f, 0f, 0f, 0f }
                },
                fields: new Dictionary<string, object>
                {
                    ["title"] = "One",
                    ["category"] = "a"
                }),
            ZVecDoc.Create("i2",
                denseVectors: new Dictionary<string, ReadOnlyMemory<float>>
                {
                    ["embedding"] = new float[] { 0f, 1f, 0f, 0f }
                },
                fields: new Dictionary<string, object>
                {
                    ["title"] = "Two",
                    ["category"] = "b"
                })
        ]).IsSuccess.Should().BeTrue();
        return col;
    }

    [Fact]
    public void Iterate_EmptyCollection_ReturnsNoDocuments()
    {
        using var col = EnsureFactory().CreateAndOpen(_path, Schema());

        using var iterator = col.Iterate();

        iterator.MoveNext().Should().BeFalse();
    }

    [Fact]
    public void Iterate_EmptyProjection_WithVectors_ReturnsVectorsAndNoScalars()
    {
        using var col = Seed();

        using var iterator = col.Iterate(new ZVecIterateOptions
        {
            OutputFields = [],
            IncludeVector = true
        });

        var docs = iterator.ToList();

        docs.Should().HaveCount(2);
        docs.Should().OnlyContain(d => d.Fields.Count == 0);
        docs.Should().OnlyContain(d => d.DenseVectors.ContainsKey("embedding"));
    }

    [Fact]
    public void Iterate_Lifecycle_CurrentResetAndDoubleDispose()
    {
        using var col = Seed();
        var iterator = col.Iterate();

        var before = () => _ = iterator.Current;
        before.Should().Throw<InvalidOperationException>();

        while (iterator.MoveNext()) { }

        var after = () => _ = iterator.Current;
        after.Should().Throw<InvalidOperationException>();

        var reset = () => iterator.Reset();
        reset.Should().Throw<NotSupportedException>();

        iterator.Dispose();
        iterator.Dispose();

        var moveAfterDispose = () => iterator.MoveNext();
        moveAfterDispose.Should().Throw<ObjectDisposedException>();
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
