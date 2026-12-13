namespace ZVec.NET;

/// <summary>
/// One group of vector-search results mapped to a document type (typed ODM).
/// </summary>
/// <typeparam name="T">Mapped document type.</typeparam>
/// <remarks>
/// Mirrors <see cref="ZVecHit{T}"/>: each document is mapped to <typeparamref name="T"/> and keeps
/// its native relevance score. <see cref="GroupByValue"/> is the native string representation of
/// the grouping field value (numeric/boolean keys are stringified by native).
/// </remarks>
public sealed class ZVecGroupResult<T> where T : class
{
    /// <summary>Native string representation of the grouping value.</summary>
    public required string GroupByValue { get; init; }

    /// <summary>Mapped hits in this group, ordered by vector similarity.</summary>
    public IReadOnlyList<ZVecHit<T>> Hits { get; init; } = [];
}
