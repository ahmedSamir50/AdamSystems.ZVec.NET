using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;

namespace ZVec.NET;

/// <summary>
/// Typed façade over <see cref="IZvecCollection"/> for a mapped document type <typeparamref name="T"/>.
/// </summary>
/// <typeparam name="T">Concrete document class mapped via <c>ZVec.NET.Mapping</c>.</typeparam>
public interface IZvecCollection<
    [DynamicallyAccessedMembers(
        DynamicallyAccessedMemberTypes.PublicProperties |
        DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T
> : IDisposable, IAsyncDisposable where T : class, new()
{
    /// <summary>Underlying untyped collection (escape hatch).</summary>
    IZvecCollection Untyped { get; }

    /// <inheritdoc cref="IZvecCollectionLifecycle.Path"/>
    string Path { get; }

    /// <inheritdoc cref="IZvecCollectionLifecycle.Schema"/>
    ZVecCollectionSchema? Schema { get; }

    /// <inheritdoc cref="IZvecCollectionLifecycle.Options"/>
    ZVecCollectionOptions Options { get; }

    /// <inheritdoc cref="IZvecCollectionQueries.Stats"/>
    ZVecCollectionStats Stats { get; }

    /// <inheritdoc cref="IZvecCollectionLifecycle.Destroy"/>
    void Destroy();

    /// <inheritdoc cref="IZvecCollectionLifecycle.DestroyAsync"/>
    ValueTask DestroyAsync(CancellationToken ct = default);

    ZVecStatus Insert(T record);
    ZVecStatus Insert(IReadOnlyList<T> records);
    ValueTask<ZVecStatus> InsertAsync(T record, CancellationToken ct = default);
    ValueTask<ZVecStatus> InsertAsync(IReadOnlyList<T> records, CancellationToken ct = default);

    ZVecStatus Update(T record);
    ValueTask<ZVecStatus> UpdateAsync(T record, CancellationToken ct = default);

    ZVecStatus Upsert(T record);
    ValueTask<ZVecStatus> UpsertAsync(T record, CancellationToken ct = default);

    ZVecStatus Delete(string id);
    ZVecStatus DeleteByFilter(Expression<Func<T, bool>> filter);
    ValueTask<ZVecStatus> DeleteAsync(string id, CancellationToken ct = default);
    ValueTask<ZVecStatus> DeleteByFilterAsync(Expression<Func<T, bool>> filter, CancellationToken ct = default);

    T? Fetch(string id, bool includeVector = false);
    ValueTask<T?> FetchAsync(string id, bool includeVector = false, CancellationToken ct = default);

    /// <summary>Snapshot iterator mapped to <typeparamref name="T"/>.</summary>
    IEnumerable<T> Iterate(ZVecIterateOptions? options = null);

    IReadOnlyList<ZVecHit<T>> Query(
        Expression<Func<T, ReadOnlyMemory<float>>> vectorProperty,
        ReadOnlyMemory<float> queryVector,
        int topK = 10,
        Expression<Func<T, bool>>? filter = null,
        bool includeVector = true);

    ValueTask<IReadOnlyList<ZVecHit<T>>> QueryAsync(
        Expression<Func<T, ReadOnlyMemory<float>>> vectorProperty,
        ReadOnlyMemory<float> queryVector,
        int topK = 10,
        Expression<Func<T, bool>>? filter = null,
        bool includeVector = true,
        CancellationToken ct = default);

    /// <summary>
    /// Grouped vector search mapped to <typeparamref name="T"/> (untyped
    /// <see cref="ZVecGroupByQuery"/> input, AOT-safe).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each <see cref="ZVecGroupResult{T}.Hits"/> entry maps the document through the typed ODM and
    /// keeps its native score. <see cref="ZVecGroupResult{T}.GroupByValue"/> is native-stringified.
    /// </para>
    /// <para>
    /// <b>0.9.0 interface upgrade (source break):</b> the return type changed from
    /// <c>IReadOnlyList&lt;ZVecDoc&gt;</c> to <c>IReadOnlyList&lt;ZVecGroupResult&lt;T&gt;&gt;</c>.
    /// This throwing default implementation keeps legacy implementations compiling; override it.
    /// </para>
    /// </remarks>
    IReadOnlyList<ZVecGroupResult<T>> QueryGroupBy(ZVecGroupByQuery groupQuery) =>
        throw new NotSupportedException(
            string.Format(ZVecDefaults.Errors.InterfaceMemberRequiresImplementation, nameof(QueryGroupBy)));

    /// <inheritdoc cref="QueryGroupBy(ZVecGroupByQuery)"/>
    ValueTask<IReadOnlyList<ZVecGroupResult<T>>> QueryGroupByAsync(ZVecGroupByQuery groupQuery, CancellationToken ct = default) =>
        throw new NotSupportedException(
            string.Format(ZVecDefaults.Errors.InterfaceMemberRequiresImplementation, nameof(QueryGroupByAsync)));

    void AddColumn<TProp>(Expression<Func<T, TProp>> property, string? defaultExpression = null);
    ValueTask AddColumnAsync<TProp>(Expression<Func<T, TProp>> property, string? defaultExpression = null, CancellationToken ct = default);

    void DropColumn<TProp>(Expression<Func<T, TProp>> property);
    ValueTask DropColumnAsync<TProp>(Expression<Func<T, TProp>> property, CancellationToken ct = default);

    void AlterColumn<TProp>(Expression<Func<T, TProp>> property, string? newName = null, ZVecFieldSchema? newSchema = null);
    ValueTask AlterColumnAsync<TProp>(Expression<Func<T, TProp>> property, string? newName = null, ZVecFieldSchema? newSchema = null, CancellationToken ct = default);

    void CreateIndex<TProp>(Expression<Func<T, TProp>> property, ZVecIndexParam indexParam);
    ValueTask CreateIndexAsync<TProp>(Expression<Func<T, TProp>> property, ZVecIndexParam indexParam, CancellationToken ct = default);

    void DropIndex<TProp>(Expression<Func<T, TProp>> property);
    ValueTask DropIndexAsync<TProp>(Expression<Func<T, TProp>> property, CancellationToken ct = default);

    /// <summary>
    /// Adds scalar columns present on <typeparamref name="T"/> but missing from the live schema.
    /// Never drops or alters columns. Vector columns cannot be added this way.
    /// </summary>
    /// <remarks>
    /// Native <c>add_column</c> accepts nullable basic numeric types only; added columns are forced
    /// nullable with a numeric default expression. Put string/array fields in the create-time schema.
    /// </remarks>
    void EnsureSchema();

    /// <inheritdoc cref="EnsureSchema"/>
    ValueTask EnsureSchemaAsync(CancellationToken ct = default);

    void Optimize();
    ValueTask OptimizeAsync(CancellationToken ct = default);

    /// <inheritdoc cref="IZvecCollectionDdl.Flush"/>
    /// <remarks><b>0.9.0 interface upgrade:</b> throws <see cref="NotSupportedException"/> by default.</remarks>
    void Flush() => throw new NotSupportedException(
        string.Format(ZVecDefaults.Errors.InterfaceMemberRequiresImplementation, nameof(Flush)));

    /// <inheritdoc cref="IZvecCollectionDdl.FlushAsync"/>
    /// <remarks><b>0.9.0 interface upgrade:</b> throws <see cref="NotSupportedException"/> by default.</remarks>
    ValueTask FlushAsync(CancellationToken ct = default) => throw new NotSupportedException(
        string.Format(ZVecDefaults.Errors.InterfaceMemberRequiresImplementation, nameof(FlushAsync)));
}
