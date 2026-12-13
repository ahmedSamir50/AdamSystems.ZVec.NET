namespace ZVec.NET;

/// <summary>Schema evolution (DDL) surface for a ZVec collection.</summary>
public interface IZvecCollectionDdl
{
    void AddColumn(ZVecFieldSchema field, string? defaultExpression = null);
    void DropColumn(string columnName);
    void AlterColumn(string columnName, string? newName = null, ZVecFieldSchema? newSchema = null);
    void CreateIndex(string columnName, ZVecIndexParam indexParam);
    void DropIndex(string columnName);
    void Optimize();

    /// <summary>
    /// Flushes pending writes and WAL records to durable storage
    /// (<c>zvec_collection_flush</c>).
    /// </summary>
    /// <remarks>
    /// Native flushes pending write buffers / WAL so a subsequent read-only open sees all committed
    /// data. Prefer this over closing when you need a durable checkpoint mid-session.
    /// </remarks>
    void Flush();

    ValueTask AddColumnAsync(ZVecFieldSchema field, string? defaultExpression = null, CancellationToken ct = default);
    ValueTask DropColumnAsync(string columnName, CancellationToken ct = default);
    ValueTask AlterColumnAsync(string columnName, string? newName = null, ZVecFieldSchema? newSchema = null, CancellationToken ct = default);
    ValueTask CreateIndexAsync(string columnName, ZVecIndexParam indexParam, CancellationToken ct = default);
    ValueTask DropIndexAsync(string columnName, CancellationToken ct = default);
    ValueTask OptimizeAsync(CancellationToken ct = default);

    /// <summary>Asynchronously flushes pending writes and WAL records to durable storage.</summary>
    ValueTask FlushAsync(CancellationToken ct = default);
}
