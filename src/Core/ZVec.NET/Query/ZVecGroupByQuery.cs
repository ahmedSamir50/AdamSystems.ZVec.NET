namespace ZVec.NET;

/// <summary>Group-by query wrapping a base <see cref="ZVecQuery"/>.</summary>
public sealed class ZVecGroupByQuery
{
    /// <summary>The underlying vector, FTS, or ID search query.</summary>
    public required ZVecQuery Query { get; init; }

    /// <summary>The scalar field name to group results by.</summary>
    public required string GroupByField { get; init; }

    /// <summary>Maximum number of documents to return per group. Default is 1.</summary>
    public int GroupSize { get; init; } = ZVecDefaults.Query.GroupSize;

    /// <summary>Number of groups to return (Top-K groups). Default is 10.</summary>
    public int Topk { get; init; } = ZVecDefaults.Query.Topk;

    /// <summary>Optional scalar filter expression applied before grouping.</summary>
    public string? Filter { get; init; }

    /// <summary>
    /// Optional scalar-field projection for each grouped document. <c>null</c> (default) returns all
    /// fields.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A non-empty subset (for example <c>["title"]</c>) projects only those scalar fields. When
    /// <c>null</c>, the inner <see cref="Query"/>'s <see cref="ZVecQuery.OutputFields"/> is used if
    /// set.
    /// </para>
    /// <para>
    /// An empty <c>[]</c> throws <see cref="ArgumentException"/>: the zvec <c>v0.9.0</c> C API maps
    /// <c>count == 0</c> to <c>std::nullopt</c> (all fields) on group-by, so "0 scalar fields" cannot
    /// be expressed here. Use <see cref="ZVecIterateOptions.OutputFields"/> (DocIterator) or a
    /// multi-query for IDs/scores only.
    /// </para>
    /// </remarks>
    public IReadOnlyList<string>? OutputFields { get; init; }

    /// <summary>Whether grouped documents include vector fields. Default is true.</summary>
    public bool IncludeVector { get; init; } = true;
}
