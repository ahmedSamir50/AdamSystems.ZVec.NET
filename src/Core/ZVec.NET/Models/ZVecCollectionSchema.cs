namespace ZVec.NET;

/// <summary>Collection schema: name, scalar fields, vector fields, segment sizing.</summary>
public sealed class ZVecCollectionSchema
{
    /// <summary>The name of the collection.</summary>
    public required string Name { get; init; }

    /// <summary>List of scalar field schemas inside the collection.</summary>
    public IReadOnlyList<ZVecFieldSchema> Fields { get; init; } = [];

    /// <summary>List of vector field schemas inside the collection.</summary>
    public IReadOnlyList<ZVecVectorSchema> Vectors { get; init; } = [];

    /// <summary>Maximum document count allowed per segment before rolling over. Default is 10,000,000.</summary>
    /// <remarks>
    /// Valid range is <c>[1000, int.MaxValue]</c> (native
    /// <c>MAX_DOC_COUNT_PER_SEGMENT_MIN_THRESHOLD = 1000</c>). Use
    /// <see cref="ZVecCollectionSchemaBuilder.WithMaxDocCountPerSegment"/> for validated input.
    /// </remarks>
    public int MaxDocCountPerSegment { get; init; } = ZVecDefaults.Collection.MaxDocCountPerSegment;
}
