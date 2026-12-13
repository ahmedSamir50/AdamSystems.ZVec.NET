using System.Linq.Expressions;
using System.Reflection;
using FluentAssertions;
using ZVec.NET.Query;

namespace ZVec.NET.Tests.Unit.Compatibility;

/// <summary>
/// G4-06/B10: interface upgrades ship throwing default interface implementations (DIMs) so custom
/// 0.8.x implementations keep compiling, fail loudly at runtime, and can opt in by overriding.
/// Every legacy mock below deliberately implements only the pre-0.9.0 abstract surface.
/// </summary>
public class V090InterfaceDefaultsTests
{
    private static string Expected(string member) =>
        string.Format(ZVecDefaults.Errors.InterfaceMemberRequiresImplementation, member);

    [Fact]
    public void Ddl_Flush_Default_Throws_NotSupported()
    {
        IZvecCollectionDdl ddl = new LegacyDdlMock();

        var act = () => ddl.Flush();
        act.Should().Throw<NotSupportedException>().WithMessage(Expected(nameof(IZvecCollectionDdl.Flush)));

        var asyncAct = () => ddl.FlushAsync();
        asyncAct.Should().Throw<NotSupportedException>()
            .WithMessage(Expected(nameof(IZvecCollectionDdl.FlushAsync)));
    }

    [Fact]
    public void Factory_GetIoBackendInfo_Default_Throws_NotSupported()
    {
        IZvecFactory factory = new LegacyFactoryMock();

        var act = () => factory.GetIoBackendInfo();
        act.Should().Throw<NotSupportedException>()
            .WithMessage(Expected(nameof(IZvecFactory.GetIoBackendInfo)));
    }

    [Fact]
    public void Queries_ProjectionAndGroupByDefaults_Throw_NotSupported()
    {
        IZvecCollectionQueries queries = new LegacyQueriesMock();

        var fetchSingle = () => queries.Fetch("p1", ["f"]);
        fetchSingle.Should().Throw<NotSupportedException>().WithMessage(Expected(nameof(IZvecCollectionQueries.Fetch)));

        var fetchMany = () => queries.Fetch(new[] { "p1" }.AsSpan(), ["f"]);
        fetchMany.Should().Throw<NotSupportedException>().WithMessage(Expected(nameof(IZvecCollectionQueries.Fetch)));

        var fetchSingleAsync = () => queries.FetchAsync("p1", ["f"]);
        fetchSingleAsync.Should().Throw<NotSupportedException>()
            .WithMessage(Expected(nameof(IZvecCollectionQueries.FetchAsync)));

        var fetchManyAsync = () => queries.FetchAsync(new[] { "p1" }, ["f"]);
        fetchManyAsync.Should().Throw<NotSupportedException>()
            .WithMessage(Expected(nameof(IZvecCollectionQueries.FetchAsync)));

        var multi = () => queries.Query([new ZVecQuery { FieldName = "embedding" }], ["f"]);
        multi.Should().Throw<NotSupportedException>().WithMessage(Expected(nameof(IZvecCollectionQueries.Query)));

        var multiAsync = () => queries.QueryAsync([new ZVecQuery { FieldName = "embedding" }], ["f"]);
        multiAsync.Should().Throw<NotSupportedException>()
            .WithMessage(Expected(nameof(IZvecCollectionQueries.QueryAsync)));

        var groupBy = () => queries.QueryGroupBy(GroupByQuery());
        groupBy.Should().Throw<NotSupportedException>()
            .WithMessage(Expected(nameof(IZvecCollectionQueries.QueryGroupBy)));

        var groupByAsync = () => queries.QueryGroupByAsync(GroupByQuery());
        groupByAsync.Should().Throw<NotSupportedException>()
            .WithMessage(Expected(nameof(IZvecCollectionQueries.QueryGroupByAsync)));
    }

    private static ZVecGroupByQuery GroupByQuery() => new()
    {
        Query = new ZVecQuery { FieldName = "embedding" },
        GroupByField = "category"
    };

    [Fact]
    public void Typed_FlushAndGroupByDefaults_Throw_NotSupported()
    {
        IZvecCollection<LegacyDoc> typed = new LegacyTypedCollectionMock();

        var flush = () => typed.Flush();
        flush.Should().Throw<NotSupportedException>().WithMessage(Expected("Flush"));

        var flushAsync = () => typed.FlushAsync();
        flushAsync.Should().Throw<NotSupportedException>().WithMessage(Expected("FlushAsync"));

        var groupBy = () => typed.QueryGroupBy(GroupByQuery());
        groupBy.Should().Throw<NotSupportedException>().WithMessage(Expected("QueryGroupBy"));

        var groupByAsync = () => typed.QueryGroupByAsync(GroupByQuery());
        groupByAsync.Should().Throw<NotSupportedException>().WithMessage(Expected("QueryGroupByAsync"));
    }

    [Fact]
    public async Task LegacyReturnTypeMember_Coexists_With_Dim()
    {
        // A 0.8.x mock that still declares the old QueryGroupBy return type compiles; the
        // interface call resolves to the throwing DIM instead of silently using the old method.
        var legacyQueries = new LegacyQueriesMock();
        legacyQueries.QueryGroupBy(GroupByQuery()).Should().BeEmpty();
        legacyQueries.QueryGroupByAsync(GroupByQuery()).Result.Should().BeEmpty();

        IZvecCollectionQueries viaInterface = legacyQueries;
        var act = () => viaInterface.QueryGroupBy(GroupByQuery());
        act.Should().Throw<NotSupportedException>()
            .WithMessage(Expected(nameof(IZvecCollectionQueries.QueryGroupBy)));

        var asyncAct = async () => await viaInterface.QueryGroupByAsync(GroupByQuery());
        await asyncAct.Should().ThrowAsync<NotSupportedException>()
            .WithMessage(Expected(nameof(IZvecCollectionQueries.QueryGroupByAsync)));

        var legacyTyped = new LegacyTypedCollectionMock();
        legacyTyped.QueryGroupBy(GroupByQuery()).Should().BeEmpty();

        IZvecCollection<LegacyDoc> viaTypedInterface = legacyTyped;
        var typedAct = () => viaTypedInterface.QueryGroupBy(GroupByQuery());
        typedAct.Should().Throw<NotSupportedException>().WithMessage(Expected("QueryGroupBy"));
    }

    [Fact]
    public void DefaultInterfaceMembers_Are_Not_Abstract()
    {
        // Structural guard: if any DIM loses its body the legacy mocks above stop compiling,
        // and this list documents the exact members that keep source compatibility.
        AssertDefault(typeof(IZvecCollectionDdl), nameof(IZvecCollectionDdl.Flush));
        AssertDefault(typeof(IZvecCollectionDdl), nameof(IZvecCollectionDdl.FlushAsync));
        AssertDefault(typeof(IZvecFactory), nameof(IZvecFactory.GetIoBackendInfo));
        AssertDefault(typeof(IZvecCollectionQueries), nameof(IZvecCollectionQueries.QueryGroupBy));
        AssertDefault(typeof(IZvecCollectionQueries), nameof(IZvecCollectionQueries.QueryGroupByAsync));
        AssertDefault(typeof(IZvecCollection<LegacyDoc>), "Flush");
        AssertDefault(typeof(IZvecCollection<LegacyDoc>), "FlushAsync");
        AssertDefault(typeof(IZvecCollection<LegacyDoc>), "QueryGroupBy");
        AssertDefault(typeof(IZvecCollection<LegacyDoc>), "QueryGroupByAsync");
    }

    [Fact]
    public void RealImplementation_Overrides_Are_Still_Used()
    {
        // The DIMs must not shadow real overrides.
        var recording = new ZVec.NET.Tests.Helpers.RecordingCollection();
        IZvecCollectionDdl ddl = recording;
        ddl.Flush();
        ddl.FlushAsync().IsCompletedSuccessfully.Should().BeTrue();
        recording.FlushCalls.Should().Be(2);

        IZvecCollectionQueries queries = recording;
        queries.Fetch("p1", ["f"]).Should().BeNull();
        recording.FetchProjections.Should().ContainSingle()
            .Which.OutputFields.Should().Equal("f");
    }

    private static void AssertDefault(Type interfaceType, string memberName)
    {
        var candidates = interfaceType
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => m.Name == memberName)
            .ToList();
        candidates.Should().NotBeEmpty($"{interfaceType.Name}.{memberName} must exist");
        candidates.Should().Contain(m => !m.IsAbstract,
            $"{interfaceType.Name}.{memberName} must ship a default implementation");
    }

    private sealed class LegacyDoc
    {
        public string Id { get; set; } = string.Empty;
    }

    /// <summary>Implements only the 0.8.x DDL surface; Flush/FlushAsync come from the DIMs.</summary>
    private sealed class LegacyDdlMock : IZvecCollectionDdl
    {
        public void AddColumn(ZVecFieldSchema field, string? defaultExpression = null) { }
        public void DropColumn(string columnName) { }
        public void AlterColumn(string columnName, string? newName = null, ZVecFieldSchema? newSchema = null) { }
        public void CreateIndex(string columnName, ZVecIndexParam indexParam) { }
        public void DropIndex(string columnName) { }
        public void Optimize() { }

        public ValueTask AddColumnAsync(ZVecFieldSchema field, string? defaultExpression = null, CancellationToken ct = default)
            => ValueTask.CompletedTask;
        public ValueTask DropColumnAsync(string columnName, CancellationToken ct = default) => ValueTask.CompletedTask;
        public ValueTask AlterColumnAsync(string columnName, string? newName = null, ZVecFieldSchema? newSchema = null, CancellationToken ct = default)
            => ValueTask.CompletedTask;
        public ValueTask CreateIndexAsync(string columnName, ZVecIndexParam indexParam, CancellationToken ct = default)
            => ValueTask.CompletedTask;
        public ValueTask DropIndexAsync(string columnName, CancellationToken ct = default) => ValueTask.CompletedTask;
        public ValueTask OptimizeAsync(CancellationToken ct = default) => ValueTask.CompletedTask;
    }

    /// <summary>Implements only the 0.8.x factory surface; GetIoBackendInfo comes from the DIM.</summary>
    private sealed class LegacyFactoryMock : IZvecFactory
    {
        public bool IsInitialized => false;

        public void Initialize(ZVecOptions? options = null) { }
        public ValueTask InitializeAsync(ZVecOptions? options = null, CancellationToken ct = default) => ValueTask.CompletedTask;
        public void Shutdown() { }
        public ValueTask ShutdownAsync(CancellationToken ct = default) => ValueTask.CompletedTask;

        public IZvecCollection CreateAndOpen(string path, ZVecCollectionSchema schema, ZVecCollectionOptions? options = null) =>
            throw new NotImplementedException();
        public ValueTask<IZvecCollection> CreateAndOpenAsync(string path, ZVecCollectionSchema schema, ZVecCollectionOptions? options = null, CancellationToken ct = default) =>
            throw new NotImplementedException();
        public IZvecCollection Open(string path, ZVecCollectionOptions? options = null) =>
            throw new NotImplementedException();
        public ValueTask<IZvecCollection> OpenAsync(string path, ZVecCollectionOptions? options = null, CancellationToken ct = default) =>
            throw new NotImplementedException();
        public IZvecCollection OpenOrCreate(string path, ZVecCollectionSchema schema, ZVecCollectionOptions? options = null) =>
            throw new NotImplementedException();
        public ValueTask<IZvecCollection> OpenOrCreateAsync(string path, ZVecCollectionSchema schema, ZVecCollectionOptions? options = null, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public string GetNativeVersion() => "0.9.0";
        public ZVecNativeAbiInfo GetAbiInfo() => new("0.9.0", 0, null, null, false);

        public void Dispose() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>Implements only the 0.8.x query surface; 0.9.0 projection/group-by overloads are DIMs.</summary>
    private sealed class LegacyQueriesMock : IZvecCollectionQueries
    {
        public ZVecCollectionStats Stats => new();
        public ZVecCollectionStats GetStats() => Stats;

        public ZVecDoc? Fetch(string pk, bool includeVector = false) => null;
        public IReadOnlyList<ZVecDoc> Fetch(ReadOnlySpan<string> pks, bool includeVector = false) => [];
        public ValueTask<ZVecDoc?> FetchAsync(string pk, bool includeVector = false, CancellationToken ct = default) =>
            new((ZVecDoc?)null);
        public ValueTask<IReadOnlyList<ZVecDoc>> FetchAsync(IReadOnlyList<string> pks, bool includeVector = false, CancellationToken ct = default) =>
            new((IReadOnlyList<ZVecDoc>)[]);

        public IReadOnlyList<ZVecDoc> Query(ZVecQuery query, int topk = 10, string? filter = null, bool includeVector = true) => [];
        public IReadOnlyList<ZVecDoc> Query(ZVecQuery query, int topk, ZVecFilterBuilder filter, bool includeVector = true) => [];
        public IReadOnlyList<ZVecDoc> Query(IReadOnlyList<ZVecQuery> queries, int topk = 10, ZVecReranker? reranker = null, string? filter = null, bool includeVector = false) => [];
        public IReadOnlyList<ZVecDoc> Query(IReadOnlyList<ZVecQuery> queries, int topk, ZVecReranker? reranker, ZVecFilterBuilder filter, bool includeVector = false) => [];

        public ValueTask<IReadOnlyList<ZVecDoc>> QueryAsync(ZVecQuery query, int topk = 10, string? filter = null, bool includeVector = true, CancellationToken ct = default) =>
            new((IReadOnlyList<ZVecDoc>)[]);
        public ValueTask<IReadOnlyList<ZVecDoc>> QueryAsync(ZVecQuery query, int topk, ZVecFilterBuilder filter, bool includeVector = true, CancellationToken ct = default) =>
            new((IReadOnlyList<ZVecDoc>)[]);
        public ValueTask<IReadOnlyList<ZVecDoc>> QueryAsync(IReadOnlyList<ZVecQuery> queries, int topk = 10, ZVecReranker? reranker = null, string? filter = null, bool includeVector = false, CancellationToken ct = default) =>
            new((IReadOnlyList<ZVecDoc>)[]);
        public ValueTask<IReadOnlyList<ZVecDoc>> QueryAsync(IReadOnlyList<ZVecQuery> queries, int topk, ZVecReranker? reranker, ZVecFilterBuilder filter, bool includeVector = false, CancellationToken ct = default) =>
            new((IReadOnlyList<ZVecDoc>)[]);

        public ZVecDocIterator Iterate(ZVecIterateOptions? options = null) => throw new NotImplementedException();

        /// <summary>Legacy 0.8.x signatures that coexist with the 0.9.0 DIMs (source-compat proof).</summary>
        public IReadOnlyList<ZVecDoc> QueryGroupBy(ZVecGroupByQuery groupQuery) => [];

        public ValueTask<IReadOnlyList<ZVecDoc>> QueryGroupByAsync(
            ZVecGroupByQuery groupQuery,
            CancellationToken ct = default) =>
            new((IReadOnlyList<ZVecDoc>)[]);
    }

    /// <summary>Implements only the 0.8.x typed surface; typed Flush/GroupBy come from the DIMs.</summary>
    private sealed class LegacyTypedCollectionMock : IZvecCollection<LegacyDoc>
    {
        public IZvecCollection Untyped => throw new NotImplementedException();
        public string Path => "/tmp/legacy";
        public ZVecCollectionSchema? Schema => null;
        public ZVecCollectionOptions Options { get; } = new();
        public ZVecCollectionStats Stats => new();

        public void Destroy() { }
        public ValueTask DestroyAsync(CancellationToken ct = default) => ValueTask.CompletedTask;

        public ZVecStatus Insert(LegacyDoc record) => Ok();
        public ZVecStatus Insert(IReadOnlyList<LegacyDoc> records) => Ok();
        public ValueTask<ZVecStatus> InsertAsync(LegacyDoc record, CancellationToken ct = default) => new(Ok());
        public ValueTask<ZVecStatus> InsertAsync(IReadOnlyList<LegacyDoc> records, CancellationToken ct = default) => new(Ok());

        public ZVecStatus Update(LegacyDoc record) => Ok();
        public ValueTask<ZVecStatus> UpdateAsync(LegacyDoc record, CancellationToken ct = default) => new(Ok());
        public ZVecStatus Upsert(LegacyDoc record) => Ok();
        public ValueTask<ZVecStatus> UpsertAsync(LegacyDoc record, CancellationToken ct = default) => new(Ok());

        public ZVecStatus Delete(string id) => Ok();
        public ZVecStatus DeleteByFilter(Expression<Func<LegacyDoc, bool>> filter) => Ok();
        public ValueTask<ZVecStatus> DeleteAsync(string id, CancellationToken ct = default) => new(Ok());
        public ValueTask<ZVecStatus> DeleteByFilterAsync(Expression<Func<LegacyDoc, bool>> filter, CancellationToken ct = default) => new(Ok());

        public LegacyDoc? Fetch(string id, bool includeVector = false) => null;
        public ValueTask<LegacyDoc?> FetchAsync(string id, bool includeVector = false, CancellationToken ct = default) =>
            new((LegacyDoc?)null);

        public IEnumerable<LegacyDoc> Iterate(ZVecIterateOptions? options = null) => [];

        public IReadOnlyList<ZVecHit<LegacyDoc>> Query(
            Expression<Func<LegacyDoc, ReadOnlyMemory<float>>> vectorProperty,
            ReadOnlyMemory<float> queryVector,
            int topK = 10,
            Expression<Func<LegacyDoc, bool>>? filter = null,
            bool includeVector = true) => [];

        public ValueTask<IReadOnlyList<ZVecHit<LegacyDoc>>> QueryAsync(
            Expression<Func<LegacyDoc, ReadOnlyMemory<float>>> vectorProperty,
            ReadOnlyMemory<float> queryVector,
            int topK = 10,
            Expression<Func<LegacyDoc, bool>>? filter = null,
            bool includeVector = true,
            CancellationToken ct = default) => new((IReadOnlyList<ZVecHit<LegacyDoc>>)[]);

        public void AddColumn<TProp>(Expression<Func<LegacyDoc, TProp>> property, string? defaultExpression = null) { }
        public ValueTask AddColumnAsync<TProp>(Expression<Func<LegacyDoc, TProp>> property, string? defaultExpression = null, CancellationToken ct = default)
            => ValueTask.CompletedTask;
        public void DropColumn<TProp>(Expression<Func<LegacyDoc, TProp>> property) { }
        public ValueTask DropColumnAsync<TProp>(Expression<Func<LegacyDoc, TProp>> property, CancellationToken ct = default)
            => ValueTask.CompletedTask;
        public void AlterColumn<TProp>(Expression<Func<LegacyDoc, TProp>> property, string? newName = null, ZVecFieldSchema? newSchema = null) { }
        public ValueTask AlterColumnAsync<TProp>(Expression<Func<LegacyDoc, TProp>> property, string? newName = null, ZVecFieldSchema? newSchema = null, CancellationToken ct = default)
            => ValueTask.CompletedTask;
        public void CreateIndex<TProp>(Expression<Func<LegacyDoc, TProp>> property, ZVecIndexParam indexParam) { }
        public ValueTask CreateIndexAsync<TProp>(Expression<Func<LegacyDoc, TProp>> property, ZVecIndexParam indexParam, CancellationToken ct = default)
            => ValueTask.CompletedTask;
        public void DropIndex<TProp>(Expression<Func<LegacyDoc, TProp>> property) { }
        public ValueTask DropIndexAsync<TProp>(Expression<Func<LegacyDoc, TProp>> property, CancellationToken ct = default)
            => ValueTask.CompletedTask;

        public void EnsureSchema() { }
        public ValueTask EnsureSchemaAsync(CancellationToken ct = default) => ValueTask.CompletedTask;
        public void Optimize() { }
        public ValueTask OptimizeAsync(CancellationToken ct = default) => ValueTask.CompletedTask;

        public void Dispose() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        /// <summary>Legacy 0.8.x typed signature that coexists with the 0.9.0 DIM.</summary>
        public IReadOnlyList<ZVecDoc> QueryGroupBy(ZVecGroupByQuery groupQuery) => [];

        private static ZVecStatus Ok() => new() { Code = ZVecErrorCode.Ok };
    }
}
