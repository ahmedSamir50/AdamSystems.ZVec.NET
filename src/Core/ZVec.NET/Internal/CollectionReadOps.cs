using System.Runtime.InteropServices;
using ZVec.NET.Interop;
using ZVec.NET.Query;

namespace ZVec.NET.Internal;

/// <summary>Fetch, query, and stats native read paths.</summary>
internal sealed class CollectionReadOps
{
    private readonly CollectionNativeContext _ctx;

    public CollectionReadOps(CollectionNativeContext ctx) => _ctx = ctx;

    public ZVecCollectionStats GetStats()
    {
        _ctx.ThrowIfDisposed();
        nint handle = _ctx.DangerousHandle;

        _ctx.Gate.EnterRead();
        try
        {
            return GetStatsCore(handle);
        }
        finally
        {
            _ctx.Gate.ExitRead();
        }
    }

    public ZVecDoc? Fetch(string pk, bool includeVector = false) =>
        Fetch(pk, outputFields: null, includeVector);

    /// <summary>
    /// Fetches one document with an optional scalar-field projection.
    /// <c>null</c> returns all fields; an empty list throws (the C API maps <c>count == 0</c> to
    /// all fields on Fetch).
    /// </summary>
    public ZVecDoc? Fetch(string pk, IReadOnlyList<string>? outputFields, bool includeVector = false)
    {
        _ctx.ThrowIfDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(pk);
        ValidateOutputFields(outputFields, ZVecDefaults.Errors.OutputFieldsEmptyOnFetch, nameof(outputFields));

        var list = Fetch([pk], outputFields, includeVector);
        return list.Count > 0 ? list[0] : null;
    }

    /// <summary>
    /// Creates a snapshot iterator over all documents. The caller must dispose the iterator
    /// (which releases the read gate) before closing the collection.
    /// </summary>
    public ZVecDocIterator Iterate(ZVecIterateOptions? options = null)
    {
        _ctx.ThrowIfDisposed();
        _ctx.Gate.EnterRead();
        try
        {
            return ZVecDocIterator.Create(
                _ctx,
                _ctx.DangerousHandle,
                options ?? new ZVecIterateOptions(),
                gateHeld: true);
        }
        catch
        {
            _ctx.Gate.ExitRead();
            throw;
        }
    }

    public IReadOnlyList<ZVecDoc> Fetch(ReadOnlySpan<string> pks, bool includeVector = false) =>
        Fetch(pks, outputFields: null, includeVector);

    /// <summary>
    /// Fetches documents by primary key with an optional scalar-field projection.
    /// <c>null</c> returns all fields; an empty list throws (the C API maps <c>count == 0</c> to
    /// all fields on Fetch).
    /// </summary>
    public IReadOnlyList<ZVecDoc> Fetch(
        ReadOnlySpan<string> pks,
        IReadOnlyList<string>? outputFields,
        bool includeVector = false)
    {
        _ctx.ThrowIfDisposed();
        ValidateOutputFields(outputFields, ZVecDefaults.Errors.OutputFieldsEmptyOnFetch, nameof(outputFields));
        if (pks.IsEmpty) return [];

        _ctx.Gate.EnterRead();
        try
        {
            return FetchCore(pks, includeVector, outputFields);
        }
        finally
        {
            _ctx.Gate.ExitRead();
        }
    }

    public ValueTask<ZVecDoc?> FetchAsync(string pk, bool includeVector = false, CancellationToken ct = default) =>
        FetchAsync(pk, outputFields: null, includeVector, ct);

    /// <summary>
    /// Asynchronously fetches one document with an optional scalar-field projection.
    /// </summary>
    public ValueTask<ZVecDoc?> FetchAsync(
        string pk,
        IReadOnlyList<string>? outputFields,
        bool includeVector = false,
        CancellationToken ct = default)
    {
        _ctx.ThrowIfDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(pk);
        ValidateOutputFields(outputFields, ZVecDefaults.Errors.OutputFieldsEmptyOnFetch, nameof(outputFields));
        ct.ThrowIfCancellationRequested();
        if (!_ctx.Gate.NeedsAsyncWaitForRead)
            return new ValueTask<ZVecDoc?>(Fetch(pk, outputFields, includeVector));
        return FetchSingleAsyncCore(pk, outputFields, includeVector, ct);
    }

    private async ValueTask<ZVecDoc?> FetchSingleAsyncCore(
        string pk,
        IReadOnlyList<string>? outputFields,
        bool includeVector,
        CancellationToken ct)
    {
        var list = await FetchAsyncCore([pk], outputFields, includeVector, ct).ConfigureAwait(false);
        return list.Count > 0 ? list[0] : null;
    }

    public ValueTask<IReadOnlyList<ZVecDoc>> FetchAsync(
        IReadOnlyList<string> pks,
        bool includeVector = false,
        CancellationToken ct = default) =>
        FetchAsync(pks, outputFields: null, includeVector, ct);

    /// <summary>
    /// Asynchronously fetches documents by primary key with an optional scalar-field projection.
    /// </summary>
    public ValueTask<IReadOnlyList<ZVecDoc>> FetchAsync(
        IReadOnlyList<string> pks,
        IReadOnlyList<string>? outputFields,
        bool includeVector = false,
        CancellationToken ct = default)
    {
        _ctx.ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(pks);
        ValidateOutputFields(outputFields, ZVecDefaults.Errors.OutputFieldsEmptyOnFetch, nameof(outputFields));
        ct.ThrowIfCancellationRequested();
        if (pks.Count == 0) return new ValueTask<IReadOnlyList<ZVecDoc>>([]);
        if (!_ctx.Gate.NeedsAsyncWaitForRead)
        {
            if (pks is string[] arr) return new ValueTask<IReadOnlyList<ZVecDoc>>(Fetch(arr, outputFields, includeVector));
            return new ValueTask<IReadOnlyList<ZVecDoc>>(Fetch(pks.ToArray(), outputFields, includeVector));
        }

        var copy = pks is string[] a ? a : pks.ToArray();
        return FetchAsyncCore(copy, outputFields, includeVector, ct);
    }

    private async ValueTask<IReadOnlyList<ZVecDoc>> FetchAsyncCore(
        string[] pks,
        IReadOnlyList<string>? outputFields,
        bool includeVector,
        CancellationToken ct)
    {
        await _ctx.Gate.EnterReadAsync(ct).ConfigureAwait(false);
        try
        {
            return FetchCore(pks, includeVector, outputFields);
        }
        finally
        {
            _ctx.Gate.ExitRead();
        }
    }

    /// <summary>
    /// Resolves <see cref="ZVecQuery.DocumentId"/> into a vector query via Fetch.
    /// Callers must invoke this <b>before</b> taking the outer query read gate to avoid nested EnterRead.
    /// </summary>
    public ZVecQuery PrepareQuery(ZVecQuery query)
    {
        if (string.IsNullOrWhiteSpace(query.DocumentId))
            return query;

        if (query.Vector.HasValue || query.SparseVector is { Count: > 0 } || query.Fts != null)
            throw new ArgumentException(ZVecDefaults.Errors.QueryDocumentIdConflict, nameof(query));

        var doc = Fetch(query.DocumentId, includeVector: true);
        return BuildQueryFromFetchedDocument(query, doc);
    }

    public async ValueTask<ZVecQuery> PrepareQueryAsync(ZVecQuery query, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query.DocumentId))
            return query;

        if (query.Vector.HasValue || query.SparseVector is { Count: > 0 } || query.Fts != null)
            throw new ArgumentException(ZVecDefaults.Errors.QueryDocumentIdConflict, nameof(query));

        var doc = await FetchAsync(query.DocumentId, includeVector: true, ct).ConfigureAwait(false);
        return BuildQueryFromFetchedDocument(query, doc);
    }

    private static ZVecQuery BuildQueryFromFetchedDocument(ZVecQuery query, ZVecDoc? doc)
    {
        if (doc is null)
            throw new KeyNotFoundException(string.Format(ZVecDefaults.Errors.QueryDocumentNotFound, query.DocumentId));

        if (doc.DenseVectors.TryGetValue(query.FieldName, out var dense))
        {
            return new ZVecQuery
            {
                FieldName = query.FieldName,
                Vector = dense,
                Fts = query.Fts,
                QueryParams = query.QueryParams,
                OutputFields = query.OutputFields
            };
        }

        if (doc.SparseVectors.TryGetValue(query.FieldName, out var sparse))
        {
            return new ZVecQuery
            {
                FieldName = query.FieldName,
                SparseVector = sparse,
                Fts = query.Fts,
                QueryParams = query.QueryParams,
                OutputFields = query.OutputFields
            };
        }

        throw new ArgumentException(
            string.Format(ZVecDefaults.Errors.QueryFieldNotOnDocument, query.FieldName, query.DocumentId),
            nameof(query));
    }

    public IReadOnlyList<ZVecDoc> Query(
        ZVecQuery query,
        int topk = 10,
        string? filter = null,
        bool includeVector = true)
    {
        _ctx.ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(query);
        ValidateSingleQueryOutputFields(query);

        query = PrepareQuery(query);
        ThrowIfSingleSparseQuery(query);

        nint handle = _ctx.DangerousHandle;
        _ctx.Gate.EnterRead();
        try
        {
            return QuerySingleCore(handle, query, topk, filter, includeVector);
        }
        finally
        {
            _ctx.Gate.ExitRead();
        }
    }

    public ValueTask<IReadOnlyList<ZVecDoc>> QueryAsync(
        ZVecQuery query,
        int topk = 10,
        string? filter = null,
        bool includeVector = true,
        CancellationToken ct = default)
    {
        _ctx.ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(query);
        ValidateSingleQueryOutputFields(query);
        if (ct.IsCancellationRequested) return ValueTask.FromCanceled<IReadOnlyList<ZVecDoc>>(ct);
        if (!_ctx.Gate.NeedsAsyncWaitForRead && string.IsNullOrWhiteSpace(query.DocumentId))
        {
            try
            {
                return new ValueTask<IReadOnlyList<ZVecDoc>>(Query(query, topk, filter, includeVector));
            }
            catch (Exception ex)
            {
                return ValueTask.FromException<IReadOnlyList<ZVecDoc>>(ex);
            }
        }

        return QueryAsyncCore(query, topk, filter, includeVector, ct);
    }

    private async ValueTask<IReadOnlyList<ZVecDoc>> QueryAsyncCore(
        ZVecQuery query,
        int topk,
        string? filter,
        bool includeVector,
        CancellationToken ct)
    {
        query = await PrepareQueryAsync(query, ct).ConfigureAwait(false);
        ThrowIfSingleSparseQuery(query);

        nint handle = _ctx.DangerousHandle;
        await _ctx.Gate.EnterReadAsync(ct).ConfigureAwait(false);
        try
        {
            return QuerySingleCore(handle, query, topk, filter, includeVector);
        }
        finally
        {
            _ctx.Gate.ExitRead();
        }
    }

    public IReadOnlyList<ZVecDoc> Query(
        IReadOnlyList<ZVecQuery> queries,
        int topk = 10,
        ZVecReranker? reranker = null,
        string? filter = null,
        bool includeVector = false) =>
        Query(queries, outputFields: null, topk, reranker, filter, includeVector);

    /// <summary>
    /// Multi-query with an explicit top-level scalar-field projection.
    /// </summary>
    /// <remarks>
    /// <paramref name="outputFields"/> <c>null</c> skips the native setter (all fields) unless every
    /// sub-query carries the same non-null projection, which is then used. An empty list means
    /// "0 scalar fields" (IDs + scores only) on multi-query. Sub-query projections that conflict
    /// with each other or with <paramref name="outputFields"/> throw <see cref="ArgumentException"/>.
    /// </remarks>
    public IReadOnlyList<ZVecDoc> Query(
        IReadOnlyList<ZVecQuery> queries,
        IReadOnlyList<string>? outputFields,
        int topk = 10,
        ZVecReranker? reranker = null,
        string? filter = null,
        bool includeVector = false)
    {
        _ctx.ThrowIfDisposed();
        if (queries is null || queries.Count == 0) return [];
        ThrowIfTooFewSubQueries(queries);

        var resolvedOutputFields = ResolveMultiQueryOutputFields(queries, outputFields);

        var prepared = new ZVecQuery[queries.Count];
        for (int i = 0; i < queries.Count; i++)
            prepared[i] = PrepareQuery(queries[i]);

        return QueryPrepared(prepared, topk, reranker, filter, includeVector, resolvedOutputFields);
    }

    public ValueTask<IReadOnlyList<ZVecDoc>> QueryAsync(
        IReadOnlyList<ZVecQuery> queries,
        int topk = 10,
        ZVecReranker? reranker = null,
        string? filter = null,
        bool includeVector = false,
        CancellationToken ct = default) =>
        QueryAsync(queries, outputFields: null, topk, reranker, filter, includeVector, ct);

    /// <summary>
    /// Multi-query with an explicit top-level scalar-field projection (see the synchronous overload
    /// for projection/conflict rules).
    /// </summary>
    public ValueTask<IReadOnlyList<ZVecDoc>> QueryAsync(
        IReadOnlyList<ZVecQuery> queries,
        IReadOnlyList<string>? outputFields,
        int topk = 10,
        ZVecReranker? reranker = null,
        string? filter = null,
        bool includeVector = false,
        CancellationToken ct = default)
    {
        _ctx.ThrowIfDisposed();
        if (queries is null || queries.Count == 0)
            return new ValueTask<IReadOnlyList<ZVecDoc>>([]);
        if (ct.IsCancellationRequested) return ValueTask.FromCanceled<IReadOnlyList<ZVecDoc>>(ct);
        ThrowIfTooFewSubQueries(queries);

        var resolvedOutputFields = ResolveMultiQueryOutputFields(queries, outputFields);

        bool needsPrepareAsync = false;
        for (int i = 0; i < queries.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(queries[i].DocumentId))
            {
                needsPrepareAsync = true;
                break;
            }
        }

        if (!_ctx.Gate.NeedsAsyncWaitForRead && !needsPrepareAsync)
        {
            try
            {
                return new ValueTask<IReadOnlyList<ZVecDoc>>(
                    Query(queries, resolvedOutputFields, topk, reranker, filter, includeVector));
            }
            catch (Exception ex)
            {
                return ValueTask.FromException<IReadOnlyList<ZVecDoc>>(ex);
            }
        }

        return QueryMultiAsyncCore(queries, resolvedOutputFields, topk, reranker, filter, includeVector, ct);
    }

    private async ValueTask<IReadOnlyList<ZVecDoc>> QueryMultiAsyncCore(
        IReadOnlyList<ZVecQuery> queries,
        IReadOnlyList<string>? outputFields,
        int topk,
        ZVecReranker? reranker,
        string? filter,
        bool includeVector,
        CancellationToken ct)
    {
        var prepared = new ZVecQuery[queries.Count];
        for (int i = 0; i < queries.Count; i++)
            prepared[i] = await PrepareQueryAsync(queries[i], ct).ConfigureAwait(false);

        return await QueryPreparedAsync(prepared, topk, reranker, filter, includeVector, outputFields, ct).ConfigureAwait(false);
    }

    private IReadOnlyList<ZVecDoc> QueryPrepared(
        IReadOnlyList<ZVecQuery> prepared,
        int topk,
        ZVecReranker? reranker,
        string? filter,
        bool includeVector,
        IReadOnlyList<string>? outputFields)
    {
        nint handle = _ctx.DangerousHandle;
        _ctx.Gate.EnterRead();
        try
        {
            return QueryMultiCore(handle, prepared, topk, reranker, filter, includeVector, outputFields);
        }
        finally
        {
            _ctx.Gate.ExitRead();
        }
    }

    private async ValueTask<IReadOnlyList<ZVecDoc>> QueryPreparedAsync(
        IReadOnlyList<ZVecQuery> prepared,
        int topk,
        ZVecReranker? reranker,
        string? filter,
        bool includeVector,
        IReadOnlyList<string>? outputFields,
        CancellationToken ct)
    {
        nint handle = _ctx.DangerousHandle;
        await _ctx.Gate.EnterReadAsync(ct).ConfigureAwait(false);
        try
        {
            return QueryMultiCore(handle, prepared, topk, reranker, filter, includeVector, outputFields);
        }
        finally
        {
            _ctx.Gate.ExitRead();
        }
    }

    private IReadOnlyList<ZVecDoc> QuerySingleCore(
        nint handle,
        ZVecQuery query,
        int topk,
        string? filter,
        bool includeVector)
    {
        using var builder = new NativeQueryBuilder(query, topk, filter, includeVector);

        int rc = NativeMethods.zvec_collection_query(
            handle,
            builder.Handle,
            out nint resultsPtr,
            out nuint resultCount);

        ZVecError.ThrowIfFailed((ZVecErrorCode)rc, nameof(Query));
        return _ctx.UnmarshalDocs(resultsPtr, resultCount, includeVector);
    }

    private IReadOnlyList<ZVecDoc> QueryMultiCore(
        nint handle,
        IReadOnlyList<ZVecQuery> prepared,
        int topk,
        ZVecReranker? reranker,
        string? filter,
        bool includeVector,
        IReadOnlyList<string>? outputFields)
    {
        using var builder = new NativeMultiQueryBuilder(
            prepared, topk, reranker, filter, includeVector, outputFields);
        int rc = NativeMethods.zvec_collection_multi_query(
            handle,
            builder.Handle,
            out nint resultsPtr,
            out nuint resultCount);

        ZVecError.ThrowIfFailed((ZVecErrorCode)rc, nameof(Query));
        return _ctx.UnmarshalDocs(resultsPtr, resultCount, includeVector);
    }

    /// <summary>
    /// Executes a grouped vector search. Native owns every group's documents and grouping value;
    /// this method copies them and frees the group array exactly once.
    /// </summary>
    public IReadOnlyList<ZVecGroupResult> QueryGroupBy(ZVecGroupByQuery groupQuery)
    {
        _ctx.ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(groupQuery);

        nint handle = _ctx.DangerousHandle;
        _ctx.Gate.EnterRead();
        try
        {
            return QueryGroupByCore(handle, groupQuery);
        }
        finally
        {
            _ctx.Gate.ExitRead();
        }
    }

    public ValueTask<IReadOnlyList<ZVecGroupResult>> QueryGroupByAsync(
        ZVecGroupByQuery groupQuery,
        CancellationToken ct = default)
    {
        _ctx.ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(groupQuery);
        if (ct.IsCancellationRequested)
            return ValueTask.FromCanceled<IReadOnlyList<ZVecGroupResult>>(ct);

        if (!_ctx.Gate.NeedsAsyncWaitForRead)
        {
            try
            {
                return new ValueTask<IReadOnlyList<ZVecGroupResult>>(QueryGroupBy(groupQuery));
            }
            catch (Exception ex)
            {
                return ValueTask.FromException<IReadOnlyList<ZVecGroupResult>>(ex);
            }
        }

        return QueryGroupByAsyncCore(groupQuery, ct);
    }

    private async ValueTask<IReadOnlyList<ZVecGroupResult>> QueryGroupByAsyncCore(
        ZVecGroupByQuery groupQuery,
        CancellationToken ct)
    {
        nint handle = _ctx.DangerousHandle;
        await _ctx.Gate.EnterReadAsync(ct).ConfigureAwait(false);
        try
        {
            return QueryGroupByCore(handle, groupQuery);
        }
        finally
        {
            _ctx.Gate.ExitRead();
        }
    }

    private IReadOnlyList<ZVecGroupResult> QueryGroupByCore(nint handle, ZVecGroupByQuery groupQuery)
    {
        using var builder = new NativeGroupByQueryBuilder(groupQuery);

        int rc = NativeMethods.zvec_collection_group_by_query(
            handle,
            builder.Handle,
            out nint resultsPtr,
            out nuint resultCount);

        try
        {
            ZVecError.ThrowIfFailed((ZVecErrorCode)rc, nameof(QueryGroupBy));
            return UnmarshalGroupResults(resultsPtr, resultCount, groupQuery.IncludeVector);
        }
        finally
        {
            // Single free for the whole array: this frees every group's grouping value and docs.
            // Documents were copied by UnmarshalDocsBorrowed (never zvec_docs_free per group).
            NativeMethods.zvec_group_results_free(resultsPtr, resultCount);
        }
    }

    private unsafe IReadOnlyList<ZVecGroupResult> UnmarshalGroupResults(
        nint resultsPtr,
        nuint count,
        bool includeVector)
    {
        if (resultsPtr == IntPtr.Zero || count == 0) return [];

        int structSize = Marshal.SizeOf<NativeGroupResult>();
        var groups = new List<ZVecGroupResult>((int)count);
        for (int i = 0; i < (int)count; i++)
        {
            var native = Marshal.PtrToStructure<NativeGroupResult>(IntPtr.Add(resultsPtr, i * structSize));
            string groupByValue = native.GroupByValue != IntPtr.Zero
                ? Marshal.PtrToStringUTF8(native.GroupByValue) ?? string.Empty
                : string.Empty;

            groups.Add(new ZVecGroupResult
            {
                GroupByValue = groupByValue,
                Docs = _ctx.UnmarshalDocsBorrowed(native.Docs, native.DocCount, includeVector)
            });
        }

        return groups;
    }

    private static void ValidateOutputFields(
        IReadOnlyList<string>? outputFields,
        string error,
        string paramName)
    {
        if (outputFields is { Count: 0 })
            throw new ArgumentException(error, paramName);
    }

    private static void ValidateSingleQueryOutputFields(ZVecQuery query)
    {
        if (query.OutputFields is { Count: 0 })
            throw new ArgumentException(ZVecDefaults.Errors.OutputFieldsEmptyOnQuery, nameof(query));
    }

    private static IReadOnlyList<string>? ResolveMultiQueryOutputFields(
        IReadOnlyList<ZVecQuery> queries,
        IReadOnlyList<string>? outputFields)
    {
        // An explicit top-level projection wins; per-sub-query OutputFields are only consulted
        // when the caller did not pass one (they are metadata, not forwarded per sub-query).
        if (outputFields is not null)
            return outputFields;

        IReadOnlyList<string>? resolved = null;
        foreach (var query in queries)
        {
            var subFields = query.OutputFields;
            if (subFields is null)
                continue;

            if (resolved is null)
            {
                resolved = subFields;
                continue;
            }

            if (!SequenceEqual(resolved, subFields))
                throw new ArgumentException(ZVecDefaults.Errors.OutputFieldsConflictInMultiQuery, nameof(outputFields));
        }

        return resolved;
    }

    private static bool SequenceEqual(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        if (ReferenceEquals(left, right)) return true;
        if (left.Count != right.Count) return false;
        for (int i = 0; i < left.Count; i++)
        {
            if (!string.Equals(left[i], right[i], StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    private ZVecCollectionStats GetStatsCore(nint handle)
    {
        int rc = NativeMethods.zvec_collection_get_stats(handle, out nint statsPtr);
        ZVecError.ThrowIfFailed((ZVecErrorCode)rc, nameof(GetStats));

        try
        {
            ulong docCount = NativeMethods.zvec_collection_stats_get_doc_count(statsPtr);
            nuint indexCount = NativeMethods.zvec_collection_stats_get_index_count(statsPtr);
            var completeness = new Dictionary<string, float>((int)indexCount);

            for (nuint i = 0; i < indexCount; i++)
            {
                nint namePtr = NativeMethods.zvec_collection_stats_get_index_name(statsPtr, i);
                string name = namePtr != IntPtr.Zero
                    ? Marshal.PtrToStringUTF8(namePtr) ?? string.Empty
                    : string.Empty;
                completeness[name] = NativeMethods.zvec_collection_stats_get_index_completeness(statsPtr, i);
            }

            return new ZVecCollectionStats
            {
                DocCount = (long)docCount,
                IndexCompleteness = completeness
            };
        }
        finally
        {
            NativeMethods.zvec_collection_stats_destroy(statsPtr);
        }
    }

    /// <summary>
    /// Sparse vectors are bound only on native sub-queries, and multi-query requires at least two
    /// sub-queries in zvec v0.9.0 (<c>CollectionImpl::query_unsafe</c>), so a single sparse query
    /// has no native representation. Fail with actionable guidance instead of a confusing
    /// <c>MultiQuery requires at least 2 sub-queries, got 1</c> native error.
    /// </summary>
    private static void ThrowIfSingleSparseQuery(ZVecQuery query)
    {
        if (query.SparseVector is { Count: > 0 })
            throw new NotSupportedException(ZVecDefaults.Errors.SparseVectorRequiresMultiQuery);
    }

    private static void ThrowIfTooFewSubQueries(IReadOnlyList<ZVecQuery> queries)
    {
        if (queries.Count == 1)
        {
            throw new ArgumentException(
                ZVecDefaults.Errors.MultiQueryRequiresAtLeastTwo,
                nameof(queries));
        }
    }

    private unsafe IReadOnlyList<ZVecDoc> FetchCore(
        ReadOnlySpan<string> pks,
        bool includeVector,
        IReadOnlyList<string>? outputFields)
    {
        nint handle = _ctx.DangerousHandle;
        using var fieldArray = outputFields is not null ? new NativeUtf8StringArray(outputFields) : null;

        var utf8Pks = new byte[pks.Length][];
        nint[] ptrs = new nint[pks.Length];
        var handles = new GCHandle[pks.Length];

        try
        {
            for (int i = 0; i < pks.Length; i++)
            {
                utf8Pks[i] = System.Text.Encoding.UTF8.GetBytes(pks[i] + "\0");
                handles[i] = GCHandle.Alloc(utf8Pks[i], GCHandleType.Pinned);
                ptrs[i] = handles[i].AddrOfPinnedObject();
            }

            fixed (nint* p = ptrs)
            {
                var rc = NativeMethods.zvec_collection_fetch(
                    handle,
                    (nint)p,
                    (nuint)pks.Length,
                    fieldArray?.Pointer ?? IntPtr.Zero,
                    fieldArray?.Count ?? 0,
                    includeVector,
                    out nint docsPtr,
                    out nuint docsCount);
                ZVecError.ThrowIfFailed((ZVecErrorCode)rc, nameof(Fetch));
                return _ctx.UnmarshalDocs(docsPtr, docsCount, includeVector);
            }
        }
        finally
        {
            foreach (var h in handles) if (h.IsAllocated) h.Free();
        }
    }
}
