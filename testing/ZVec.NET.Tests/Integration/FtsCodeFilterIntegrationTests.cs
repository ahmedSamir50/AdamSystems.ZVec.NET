using FluentAssertions;
using ZVec.NET.Exceptions;

namespace ZVec.NET.Tests.Integration;

/// <summary>
/// Real-native coverage for the 0.9.0 <c>code</c> FTS token filter and its phrase-query restriction.
/// </summary>
[Collection(nameof(NativeSessionCollection))]
public class FtsCodeFilterIntegrationTests : IClassFixture<ZVecRealNativeFixture>, IDisposable
{
    private readonly ZVecRealNativeFixture _fixture;
    private readonly string _path;
    private IZvecFactory? _factory;

    public FtsCodeFilterIntegrationTests(ZVecRealNativeFixture fixture)
    {
        _fixture = fixture;
        _path = Path.Combine(Path.GetTempPath(), $"zvec_fts_code_{Guid.NewGuid():N}");
    }

    private IZvecCollection EnsureCollection()
    {
        _fixture.SkipIfNotAvailable();
        if (_factory is null)
        {
            _factory = new ZVecFactory();
            _factory.Initialize();
        }

        if (File.Exists(_path) || Directory.Exists(_path))
            return _factory.Open(_path);

        var schema = new ZVecCollectionSchema
        {
            Name = "fts_code",
            Vectors =
            [
                new ZVecVectorSchema
                {
                    Name = "content",
                    DataType = ZVecDataType.String,
                    Dimension = 0,
                    IndexParam = new ZVecFtsIndexParam
                    {
                        Tokenizer = ZVecFtsTokenizer.Standard,
                        Filters = [ZVecFtsTokenFilter.Code, ZVecFtsTokenFilter.Lowercase]
                    }
                }
            ]
        };

        var col = _factory.CreateAndOpen(_path, schema);
        col.Insert(
        [
            ZVecDoc.Create("c1", fields: new Dictionary<string, object> { ["content"] = "getHTTP_response" }),
            ZVecDoc.Create("c2", fields: new Dictionary<string, object> { ["content"] = "plain words here" })
        ]).IsSuccess.Should().BeTrue();
        return col;
    }

    [Fact]
    public void CodeFilter_SplitsIdentifiers_AndRecallsParts()
    {
        using var col = EnsureCollection();

        var hits = col.Query(
            new ZVecQuery
            {
                FieldName = "content",
                Fts = new ZVecFtsQuery
                {
                    QueryString = "http",
                    DefaultOperator = ZVecFtsDefaultOperator.Or
                }
            },
            topk: 5,
            includeVector: false);

        hits.Should().Contain(h => h.Id == "c1");
        hits.Should().NotContain(h => h.Id == "c2");
    }

    [Fact]
    public void CodeFilter_PhraseQuery_IsRejectedByNative()
    {
        using var col = EnsureCollection();

        var act = () => col.Query(
            new ZVecQuery
            {
                FieldName = "content",
                Fts = new ZVecFtsQuery
                {
                    QueryString = "\"getHTTP response\"",
                    DefaultOperator = ZVecFtsDefaultOperator.And
                }
            },
            topk: 5,
            includeVector: false);

        act.Should().Throw<ZVecNativeException>()
            .Which.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);
    }

    [Fact]
    public void CodeFilter_Field_RoundTripsAsStringField()
    {
        EnsureCollection().Dispose();

        using var reopened = _factory!.Open(_path);
        var content = reopened.Schema!.Fields.Single(f => f.Name == "content");

        content.DataType.Should().Be(ZVecDataType.String);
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
