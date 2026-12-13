namespace ZVec.NET;

/// <summary>
/// One group of vector-search results: the native grouping key plus its documents ordered by
/// vector similarity (untyped).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="GroupByValue"/> is the native string representation of the grouping field value.
/// The zvec <c>v0.9.0</c> C API stringifies numeric and boolean group keys; parse it when the
/// grouping field is not a string.
/// </para>
/// <para>
/// The managed SDK copies documents out of the native group array before freeing it, so
/// <see cref="Docs"/> remains valid after <c>QueryGroupBy</c> returns.
/// </para>
/// </remarks>
public sealed class ZVecGroupResult
{
    /// <summary>Native string representation of the grouping value.</summary>
    public required string GroupByValue { get; init; }

    /// <summary>Documents in this group, ordered by vector similarity.</summary>
    public IReadOnlyList<ZVecDoc> Docs { get; init; } = [];
}
