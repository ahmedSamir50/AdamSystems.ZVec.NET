namespace ZVec.NET;

/// <summary>Per-collection open options (mmap, read-only, reader concurrency).</summary>
public sealed class ZVecCollectionOptions
{
    /// <summary>Whether to open the collection in read-only mode. Default is false.</summary>
    /// <remarks>
    /// <para>
    /// <b>WAL rule (zvec v0.9.0 #840):</b> a collection with pending WAL records must be opened
    /// <b>writable and closed</b> at least once before it can be opened with
    /// <see cref="ReadOnly"/> = <c>true</c>. Read-only open replays no WAL writes, so recovering
    /// first ensures the on-disk state is consistent.
    /// </para>
    /// <para>
    /// Typical pattern: open writable (default) after an unclean shutdown, then <c>Flush()</c> and
    /// close, then reopen with <c>ReadOnly = true</c> for query-only workers.
    /// </para>
    /// </remarks>
    public bool ReadOnly { get; init; } = ZVecDefaults.CollectionOptions.ReadOnly;

    /// <summary>Whether to enable memory-mapped files (mmap) for querying. Default is true.</summary>
    public bool EnableMmap { get; init; } = ZVecDefaults.CollectionOptions.EnableMmap;

    /// <summary>Maximum concurrent read calls allowed. 0 = unlimited (no managed throttle).</summary>
    public int MaxConcurrentReads { get; init; } = ZVecDefaults.Collection.MaxConcurrentReads;
}
