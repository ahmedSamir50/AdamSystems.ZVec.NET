using ZVec.NET.Query;

namespace ZVec.NET;

/// <summary>Fetch, query, and stats surface for a ZVec collection.</summary>
/// <remarks>
/// Async methods are cancellation-aware wrappers around synchronous native calls.
/// Queries that set <see cref="ZVecQuery.DocumentId"/> perform an extra Fetch before search.
/// Pass <c>includeVector: false</c> on Query to skip copying result vectors (lower latency/alloc).
/// </remarks>
public interface IZvecCollectionQueries
{
    /// <summary>Live collection statistics from the native store.</summary>
    ZVecCollectionStats Stats { get; }

    /// <summary>Refreshes and returns collection statistics from the native store.</summary>
    ZVecCollectionStats GetStats();

    ZVecDoc? Fetch(string pk, bool includeVector = false);

    /// <summary>
    /// Fetches one document with an optional scalar-field projection.
    /// </summary>
    /// <param name="pk">Primary key.</param>
    /// <param name="outputFields">
    /// Scalar fields to return. <c>null</c> returns all fields; an empty list throws
    /// <see cref="ArgumentException"/> because the native C API maps <c>count == 0</c> to all fields
    /// on Fetch.
    /// </param>
    /// <param name="includeVector">Whether to copy vector fields.</param>
    ZVecDoc? Fetch(string pk, IReadOnlyList<string>? outputFields, bool includeVector = false);

    IReadOnlyList<ZVecDoc> Fetch(ReadOnlySpan<string> pks, bool includeVector = false);

    /// <summary>
    /// Fetches documents by primary key with an optional scalar-field projection.
    /// <c>null</c> returns all fields; an empty list throws (native maps <c>count == 0</c> to all
    /// fields on Fetch).
    /// </summary>
    IReadOnlyList<ZVecDoc> Fetch(ReadOnlySpan<string> pks, IReadOnlyList<string>? outputFields, bool includeVector = false);

    ValueTask<ZVecDoc?> FetchAsync(string pk, bool includeVector = false, CancellationToken ct = default);

    /// <summary>Asynchronously fetches one document with an optional scalar-field projection.</summary>
    ValueTask<ZVecDoc?> FetchAsync(string pk, IReadOnlyList<string>? outputFields, bool includeVector = false, CancellationToken ct = default);

    ValueTask<IReadOnlyList<ZVecDoc>> FetchAsync(IReadOnlyList<string> pks, bool includeVector = false, CancellationToken ct = default);

    /// <summary>Asynchronously fetches documents by primary key with an optional scalar-field projection.</summary>
    ValueTask<IReadOnlyList<ZVecDoc>> FetchAsync(IReadOnlyList<string> pks, IReadOnlyList<string>? outputFields, bool includeVector = false, CancellationToken ct = default);

    IReadOnlyList<ZVecDoc> Query(ZVecQuery query, int topk = 10, string? filter = null, bool includeVector = true);
    IReadOnlyList<ZVecDoc> Query(ZVecQuery query, int topk, ZVecFilterBuilder filter, bool includeVector = true);
    /// <remarks>
    /// Multi-query defaults <c>includeVector</c> to <c>false</c> (matching native). Mixed vector+FTS
    /// sub-queries cannot include dense vectors because the FTS result batch has no vector column.
    /// </remarks>
    IReadOnlyList<ZVecDoc> Query(IReadOnlyList<ZVecQuery> queries, int topk = 10, ZVecReranker? reranker = null, string? filter = null, bool includeVector = false);

    /// <summary>
    /// Multi-query with an explicit top-level scalar-field projection.
    /// </summary>
    /// <remarks>
    /// A non-null value wins over sub-query projections. <c>null</c> skips the native setter
    /// (all fields) unless every sub-query carries the same non-null
    /// <see cref="ZVecQuery.OutputFields"/>, which is then used. An empty list yields IDs/scores
    /// only on multi-query. Conflicting sub-query projections throw
    /// <see cref="ArgumentException"/> when no top-level value is supplied.
    /// </remarks>
    IReadOnlyList<ZVecDoc> Query(IReadOnlyList<ZVecQuery> queries, IReadOnlyList<string>? outputFields, int topk = 10, ZVecReranker? reranker = null, string? filter = null, bool includeVector = false);

    IReadOnlyList<ZVecDoc> Query(IReadOnlyList<ZVecQuery> queries, int topk, ZVecReranker? reranker, ZVecFilterBuilder filter, bool includeVector = false);
    ValueTask<IReadOnlyList<ZVecDoc>> QueryAsync(ZVecQuery query, int topk = 10, string? filter = null, bool includeVector = true, CancellationToken ct = default);
    ValueTask<IReadOnlyList<ZVecDoc>> QueryAsync(ZVecQuery query, int topk, ZVecFilterBuilder filter, bool includeVector = true, CancellationToken ct = default);
    ValueTask<IReadOnlyList<ZVecDoc>> QueryAsync(IReadOnlyList<ZVecQuery> queries, int topk = 10, ZVecReranker? reranker = null, string? filter = null, bool includeVector = false, CancellationToken ct = default);

    /// <summary>Multi-query with an explicit top-level scalar-field projection.</summary>
    /// <remarks>Same projection/conflict rules as the synchronous overload.</remarks>
    ValueTask<IReadOnlyList<ZVecDoc>> QueryAsync(IReadOnlyList<ZVecQuery> queries, IReadOnlyList<string>? outputFields, int topk = 10, ZVecReranker? reranker = null, string? filter = null, bool includeVector = false, CancellationToken ct = default);

    ValueTask<IReadOnlyList<ZVecDoc>> QueryAsync(IReadOnlyList<ZVecQuery> queries, int topk, ZVecReranker? reranker, ZVecFilterBuilder filter, bool includeVector = false, CancellationToken ct = default);

    /// <summary>
    /// Streams all documents using a snapshot iterator. Dispose the returned iterator before closing the collection.
    /// </summary>
    ZVecDocIterator Iterate(ZVecIterateOptions? options = null);

    /// <summary>
    /// Vector similarity search grouped by a scalar field (<c>zvec_collection_group_by_query</c>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="ZVecGroupResult.GroupByValue"/> is the native string representation of the
    /// grouping value; numeric and boolean group keys are stringified by native.
    /// </para>
    /// <para>
    /// See <see cref="ZVecGroupByQuery.OutputFields"/> and
    /// <see cref="ZVecGroupByQuery.IncludeVector"/> for projection rules. A single native
    /// <c>zvec_group_results_free</c> releases every group's documents and grouping value.
    /// </para>
    /// </remarks>
    IReadOnlyList<ZVecGroupResult> QueryGroupBy(ZVecGroupByQuery groupQuery);

    /// <summary>Asynchronous grouped vector search (cancellation-aware native call).</summary>
    ValueTask<IReadOnlyList<ZVecGroupResult>> QueryGroupByAsync(ZVecGroupByQuery groupQuery, CancellationToken ct = default);
}
