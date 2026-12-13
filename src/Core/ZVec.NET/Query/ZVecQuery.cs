namespace ZVec.NET;

/// <summary>Single-field vector, FTS, or ID search query.</summary>
public sealed class ZVecQuery
{
    /// <summary>The name of the target schema field (vector or FTS column) to query against.</summary>
    public required string FieldName { get; init; }

    /// <summary>Optional dense vector query representation (zero-copy).</summary>
    public ReadOnlyMemory<float>? Vector { get; init; }

    /// <summary>Optional sparse vector query representation as {dimension_index: weight}.</summary>
    /// <remarks>
    /// Sparse vectors are bound only on native sub-queries in the zvec <c>v0.9.0</c> C API, and a
    /// multi-query requires at least two sub-queries. A single <see cref="ZVecQuery"/> carrying
    /// <see cref="SparseVector"/> is therefore rejected with <see cref="NotSupportedException"/>.
    /// Use <c>Query(IReadOnlyList&lt;ZVecQuery&gt;, ...)</c> with at least two sub-queries (for
    /// example dense + sparse) instead.
    /// </remarks>
    public IReadOnlyDictionary<int, float>? SparseVector { get; init; }

    /// <summary>Optional document ID to search for similar documents based on an existing document.</summary>
    public string? DocumentId { get; init; }

    /// <summary>Optional Full-Text Search (FTS) sub-query.</summary>
    public ZVecFtsQuery? Fts { get; init; }

    /// <summary>Optional index-specific search parameters (e.g. ef_search, nprobe). Prefer typed subclasses over dictionaries.</summary>
    public ZVecQueryParams? QueryParams { get; init; }

    /// <summary>
    /// Optional scalar-field projection for results. <c>null</c> (default) returns all fields.
    /// </summary>
    /// <remarks>
    /// <para>
    /// For a single-vector <see cref="IZvecCollectionQueries.Query(ZVecQuery, int, string?, bool)"/>
    /// call (and for Fetch), an empty <c>[]</c> throws <see cref="ArgumentException"/>: the zvec
    /// <c>v0.9.0</c> C API maps <c>count == 0</c> to <c>std::nullopt</c> (all fields). Pass
    /// <c>null</c> for all fields or a non-empty subset; use a multi-query or DocIterator for
    /// IDs/scores only.
    /// </para>
    /// <para>
    /// For multi-query, the top-level <c>outputFields</c> argument takes precedence. When it is
    /// <c>null</c>, non-null projections on sub-queries must agree across all sub-queries;
    /// otherwise <see cref="ArgumentException"/> is thrown.
    /// </para>
    /// </remarks>
    public IReadOnlyList<string>? OutputFields { get; init; }
}
