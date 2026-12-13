using System.Runtime.InteropServices;

namespace ZVec.NET.Interop;

/// <summary>
/// Provides P/Invoke declarations for the zvec_c_api library.
/// Ensure all signatures map precisely to the corresponding C API declarations in c_api.h.
/// </summary>
internal static partial class NativeMethods
{
    internal const string LibraryName = "zvec_c_api";



    // =========================================================================
    // Version APIs
    // =========================================================================

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_get_version();

    internal static string GetVersionString()
    {
        IntPtr ptr = zvec_get_version();
        return Marshal.PtrToStringUTF8(ptr) ?? string.Empty;
    }

    [LibraryImport(LibraryName)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool zvec_check_version(int major, int minor, int patch);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_get_version_major();

    [LibraryImport(LibraryName)]
    internal static partial int zvec_get_version_minor();

    [LibraryImport(LibraryName)]
    internal static partial int zvec_get_version_patch();

    // =========================================================================
    // DiskANN I/O Backend Diagnostics
    // =========================================================================

    /// <summary>
    /// Current DiskANN I/O backend (<c>zvec_io_backend_type_t</c>, a <c>uint32_t</c>).
    /// </summary>
    [LibraryImport(LibraryName)]
    internal static partial uint zvec_get_io_backend_type();

    /// <summary>
    /// Human-readable backend name for <paramref name="type"/>.
    /// </summary>
    /// <remarks>
    /// Returns a <b>thread-local</b> <c>const char*</c> valid only until the next call on this
    /// thread. Copy it immediately with <see cref="Marshal.PtrToStringUTF8(IntPtr)"/>; never cache
    /// the pointer.
    /// </remarks>
    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_get_io_backend_type_name(uint type);

    /// <summary>
    /// Human-readable description of the current backend.
    /// </summary>
    /// <remarks>
    /// Returns a <b>thread-local</b> <c>const char*</c> valid only until the next call on this
    /// thread. Copy it immediately with <see cref="Marshal.PtrToStringUTF8(IntPtr)"/>; never cache
    /// the pointer.
    /// </remarks>
    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_get_io_backend_description();

    // =========================================================================
    // Init & Error Retrieval
    // =========================================================================

    [LibraryImport(LibraryName)]
    internal static partial int zvec_initialize(IntPtr configData);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_config_data_create();

    [LibraryImport(LibraryName)]
    internal static partial void zvec_config_data_destroy(IntPtr config);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_config_data_set_memory_limit(IntPtr config, ulong memoryLimitBytes);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_config_data_set_log_config(IntPtr config, IntPtr logConfig);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_config_data_set_query_thread_count(IntPtr config, uint threadCount);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_config_log_create_console(int level);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_config_log_create_file(
        int level,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string dir,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string basename,
        uint fileSize,
        uint overdueDays);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_config_log_destroy(IntPtr config);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_shutdown();

    [LibraryImport(LibraryName)]
    internal static partial int zvec_get_last_error(out IntPtr errorMsg);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_get_last_error_details(IntPtr errorDetails);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_free(IntPtr ptr);

    // =========================================================================
    // Collection Lifecycle & Options
    // =========================================================================

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_create_and_open(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string path,
        IntPtr schema,
        IntPtr collectionOptions,
        out IntPtr outCollection);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_open(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string path,
        IntPtr collectionOptions,
        out IntPtr outCollection);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_close(IntPtr collection);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_destroy(IntPtr collection);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_collection_schema_destroy(IntPtr schema);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_collection_schema_create(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_schema_add_field(IntPtr schema, IntPtr fieldSchema);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_get_schema(IntPtr collection, out IntPtr schema);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_collection_schema_get_name(IntPtr schema);

    [LibraryImport(LibraryName)]
    internal static partial ulong zvec_collection_schema_get_max_doc_count_per_segment(IntPtr schema);

    /// <summary>
    /// Sets the maximum document count per segment. Native validates
    /// <c>[MAX_DOC_COUNT_PER_SEGMENT_MIN_THRESHOLD (1000), INT32_MAX]</c>.
    /// </summary>
    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_schema_set_max_doc_count_per_segment(
        IntPtr schema,
        ulong maxDocCount);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_schema_get_forward_fields(
        IntPtr schema,
        out IntPtr fields,
        out nuint count);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_schema_get_vector_fields(
        IntPtr schema,
        out IntPtr fields,
        out nuint count);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_field_schema_get_name(IntPtr fieldSchema);

    [LibraryImport(LibraryName)]
    internal static partial uint zvec_field_schema_get_data_type(IntPtr fieldSchema);

    [LibraryImport(LibraryName)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool zvec_field_schema_is_nullable(IntPtr fieldSchema);

    [LibraryImport(LibraryName)]
    internal static partial uint zvec_field_schema_get_dimension(IntPtr fieldSchema);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_collection_options_create();

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_options_set_read_only(
        IntPtr options,
        [MarshalAs(UnmanagedType.U1)] bool readOnly);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_options_set_enable_mmap(
        IntPtr options,
        [MarshalAs(UnmanagedType.U1)] bool enableMmap);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_get_stats(
        IntPtr collection,
        out IntPtr stats);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_collection_stats_destroy(IntPtr stats);

    [LibraryImport(LibraryName)]
    internal static partial ulong zvec_collection_stats_get_doc_count(IntPtr stats);

    [LibraryImport(LibraryName)]
    internal static partial nuint zvec_collection_stats_get_index_count(IntPtr stats);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_collection_stats_get_index_name(IntPtr stats, nuint index);

    [LibraryImport(LibraryName)]
    internal static partial float zvec_collection_stats_get_index_completeness(IntPtr stats, nuint index);

    // =========================================================================
    // CRUD Operations (DML)
    // =========================================================================

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_insert(
        IntPtr collection,
        IntPtr docs, // zvec_doc_t**
        nuint docCount,
        out nuint successCount,
        out nuint errorCount);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_insert_with_results(
        IntPtr collection,
        IntPtr docs, // zvec_doc_t**
        nuint docCount,
        out IntPtr results, // zvec_write_result_t**
        out nuint resultCount);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_update(
        IntPtr collection,
        IntPtr docs,
        nuint docCount,
        out nuint successCount,
        out nuint errorCount);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_update_with_results(
        IntPtr collection,
        IntPtr docs,
        nuint docCount,
        out IntPtr results,
        out nuint resultCount);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_upsert(
        IntPtr collection,
        IntPtr docs,
        nuint docCount,
        out nuint successCount,
        out nuint errorCount);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_upsert_with_results(
        IntPtr collection,
        IntPtr docs,
        nuint docCount,
        out IntPtr results,
        out nuint resultCount);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_delete(
        IntPtr collection,
        IntPtr primaryKeys, // char**
        nuint keyCount,
        out nuint successCount,
        out nuint errorCount);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_delete_with_results(
        IntPtr collection,
        IntPtr primaryKeys,
        nuint keyCount,
        out IntPtr results,
        out nuint resultCount);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_delete_by_filter(
        IntPtr collection,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filter);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_fetch(
        IntPtr collection,
        IntPtr primaryKeys, // char**
        nuint keyCount,
        IntPtr outputFields, // char**
        nuint outputFieldCount,
        [MarshalAs(UnmanagedType.U1)] bool includeVector,
        out IntPtr documents, // zvec_doc_t***
        out nuint foundCount);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_write_results_free(IntPtr results, nuint resultCount);

    // =========================================================================
    // Query Operations (DQL)
    // =========================================================================

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_query(
        IntPtr collection,
        IntPtr query, // zvec_vector_query_t*
        out IntPtr results, // zvec_doc_t***
        out nuint resultCount);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_multi_query(
        IntPtr collection,
        IntPtr multiQuery,
        out IntPtr results,
        out nuint resultCount);

    /// <summary>
    /// Grouped vector search. <paramref name="results"/> is an owned
    /// <c>zvec_group_result_t[]</c>; release it with <see cref="zvec_group_results_free"/>
    /// (which frees each group's documents and grouping value).
    /// </summary>
    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_group_by_query(
        IntPtr collection,
        IntPtr query, // zvec_group_by_vector_query_t*
        out IntPtr results, // zvec_group_result_t**
        out nuint resultCount);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_multi_query_destroy(IntPtr query);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_multi_query_create();

    [LibraryImport(LibraryName)]
    internal static partial int zvec_multi_query_add_sub_query(IntPtr query, IntPtr subQuery);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_multi_query_set_topk(IntPtr query, int topk);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_multi_query_set_filter(IntPtr query, [MarshalAs(UnmanagedType.LPUTF8Str)] string filter);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_multi_query_set_rerank_rrf(IntPtr query, int rankConstant);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_multi_query_set_rerank_weighted(IntPtr query, IntPtr weights, nuint weightCount);

    /// <summary>
    /// Sets whether multi-query results include vector data.
    /// </summary>
    [LibraryImport(LibraryName)]
    internal static partial int zvec_multi_query_set_include_vector(
        IntPtr query,
        [MarshalAs(UnmanagedType.U1)] bool include);

    /// <summary>
    /// Sets the scalar fields projected by a multi-query.
    /// </summary>
    /// <remarks>
    /// Unlike single-query surfaces, the C API honours <c>fields != NULL &amp;&amp; count == 0</c>
    /// as "0 scalar fields" (IDs + scores only).
    /// </remarks>
    [LibraryImport(LibraryName)]
    internal static partial int zvec_multi_query_set_output_fields(
        IntPtr query,
        IntPtr fields, // const char**
        nuint count);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_sub_query_create();

    [LibraryImport(LibraryName)]
    internal static partial void zvec_sub_query_destroy(IntPtr query);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_sub_query_set_field_name(IntPtr query, [MarshalAs(UnmanagedType.LPUTF8Str)] string fieldName);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_sub_query_set_query_vector(IntPtr query, IntPtr data, nuint size);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_sub_query_set_fts(IntPtr query, IntPtr fts);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_sub_query_set_fts_params(IntPtr query, IntPtr paramsPtr);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_docs_free(IntPtr documents, nuint count);

    /// <summary>
    /// Frees a <c>zvec_group_result_t[]</c> returned by
    /// <see cref="zvec_collection_group_by_query"/>. Frees every group's <c>group_by_value</c>
    /// and every group's <c>docs</c> via <c>zvec_docs_free</c>.
    /// </summary>
    [LibraryImport(LibraryName)]
    internal static partial void zvec_group_results_free(IntPtr results, nuint resultCount);

    // =========================================================================
    // DDL Operations
    // =========================================================================

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_add_column(
        IntPtr collection,
        IntPtr fieldSchema,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? expression);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_drop_column(
        IntPtr collection,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string columnName);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_alter_column(
        IntPtr collection,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string oldName,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? newName,
        IntPtr newSchema);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_create_index(
        IntPtr collection,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string columnName,
        IntPtr indexParam);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_drop_index(
        IntPtr collection,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string columnName);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_optimize(
        IntPtr collection);

    /// <summary>
    /// Flushes pending writes and WAL records to durable storage
    /// (<c>zvec_collection_flush</c>).
    /// </summary>
    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_flush(IntPtr collection);

    // =========================================================================
    // Doc Builder (zvec_doc_t)
    // =========================================================================

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_doc_create();

    [LibraryImport(LibraryName)]
    internal static partial void zvec_doc_destroy(IntPtr doc);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_doc_set_pk(
        IntPtr doc,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string pk);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_doc_set_score(IntPtr doc, float score);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_doc_add_field_by_value(
        IntPtr doc,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string fieldName,
        int dataType, // zvec_data_type_t
        IntPtr value,          // const void* value — raw typed payload
        nuint valueSize);      // size_t value_size — byte size of value

    [LibraryImport(LibraryName)]
    internal static partial int zvec_doc_get_field_value_pointer(
        IntPtr doc,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string fieldName,
        int dataType,
        out IntPtr value,        // const void** — points into document-owned memory, do NOT free
        out nuint valueSize);    // size_t* — byte count of the returned buffer

    /// <summary>
    /// Allocates a copy of the field value. Required for sparse vectors
    /// (pointer accessor does not support SPARSE_VECTOR_*). Caller frees with <c>zvec_free</c>.
    /// Sparse FP32 layout: <c>[nnz:size_t][uint32 indices…][float values…]</c>.
    /// </summary>
    [LibraryImport(LibraryName)]
    internal static partial int zvec_doc_get_field_value_copy(
        IntPtr doc,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string fieldName,
        int dataType,
        out IntPtr value,
        out nuint valueSize);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_doc_get_field_names(
        IntPtr doc,
        out IntPtr fieldNames, // char***
        out nuint count);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_free_str_array(IntPtr array, nuint count);

    // =========================================================================
    // Query Builder (zvec_vector_query_t)
    // =========================================================================

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_vector_query_create();

    [LibraryImport(LibraryName)]
    internal static partial void zvec_vector_query_destroy(IntPtr query);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_vector_query_set_topk(IntPtr query, int topk);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_vector_query_set_field_name(
        IntPtr query,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string fieldName);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_vector_query_set_query_vector(
        IntPtr query,
        IntPtr data,
        nuint size);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_vector_query_set_filter(
        IntPtr query,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filter);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_vector_query_set_include_vector(
        IntPtr query,
        [MarshalAs(UnmanagedType.U1)] bool include);

    /// <summary>
    /// Sets the scalar fields projected by a single-vector query.
    /// </summary>
    /// <remarks>
    /// The C API treats <c>null</c>/<c>count == 0</c> as <c>std::nullopt</c> (all fields), so an
    /// empty projection cannot express "0 scalar fields" on this surface.
    /// </remarks>
    [LibraryImport(LibraryName)]
    internal static partial int zvec_vector_query_set_output_fields(
        IntPtr query,
        IntPtr fields, // const char**
        nuint count);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_sub_query_set_sparse_vector(
        IntPtr query,
        IntPtr indices,
        IntPtr values,
        nuint count);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_fts_create();

    [LibraryImport(LibraryName)]
    internal static partial void zvec_fts_destroy(IntPtr fts);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_fts_set_query_string(IntPtr fts, [MarshalAs(UnmanagedType.LPUTF8Str)] string queryString);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_fts_set_match_string(IntPtr fts, [MarshalAs(UnmanagedType.LPUTF8Str)] string matchString);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_vector_query_set_fts(IntPtr query, IntPtr fts);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_query_params_fts_create([MarshalAs(UnmanagedType.LPUTF8Str)] string defaultOperator);

    /// <summary>
    /// Destroy FTS query params when still owned by the caller.
    /// Do not call after a successful <c>set_fts_params</c> (ownership transferred).
    /// </summary>
    [LibraryImport(LibraryName)]
    internal static partial void zvec_query_params_fts_destroy(IntPtr paramsPtr);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_vector_query_set_fts_params(IntPtr query, IntPtr paramsPtr);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_query_params_hnsw_create(
        int ef,
        float radius,
        [MarshalAs(UnmanagedType.U1)] bool isLinear,
        [MarshalAs(UnmanagedType.U1)] bool isUsingRefiner);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_query_params_hnsw_destroy(IntPtr paramsPtr);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_hnsw_set_ef(IntPtr paramsPtr, int ef);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_vector_query_set_hnsw_params(IntPtr query, IntPtr hnswParams);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_query_params_ivf_create(
        int nprobe,
        [MarshalAs(UnmanagedType.U1)] bool isUsingRefiner,
        float scaleFactor);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_query_params_ivf_destroy(IntPtr paramsPtr);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_ivf_set_nprobe(IntPtr paramsPtr, int nprobe);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_ivf_set_radius(IntPtr paramsPtr, float radius);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_ivf_set_is_linear(IntPtr paramsPtr, [MarshalAs(UnmanagedType.U1)] bool isLinear);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_ivf_set_is_using_refiner(IntPtr paramsPtr, [MarshalAs(UnmanagedType.U1)] bool isUsingRefiner);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_ivf_set_scale_factor(IntPtr paramsPtr, float scaleFactor);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_vector_query_set_ivf_params(IntPtr query, IntPtr ivfParams);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_query_params_ivf_rabitq_create(
        int nprobe,
        float radius,
        [MarshalAs(UnmanagedType.U1)] bool isLinear,
        [MarshalAs(UnmanagedType.U1)] bool isUsingRefiner);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_query_params_ivf_rabitq_destroy(IntPtr paramsPtr);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_ivf_rabitq_set_scale_factor(IntPtr paramsPtr, float scaleFactor);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_vector_query_set_ivf_rabitq_params(IntPtr query, IntPtr ivfRabitqParams);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_sub_query_set_ivf_rabitq_params(IntPtr query, IntPtr ivfRabitqParams);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_group_by_vector_query_set_ivf_rabitq_params(IntPtr query, IntPtr ivfRabitqParams);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_hnsw_set_radius(IntPtr paramsPtr, float radius);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_hnsw_set_is_linear(IntPtr paramsPtr, [MarshalAs(UnmanagedType.U1)] bool isLinear);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_hnsw_set_is_using_refiner(IntPtr paramsPtr, [MarshalAs(UnmanagedType.U1)] bool isUsingRefiner);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_query_params_flat_create(
        [MarshalAs(UnmanagedType.U1)] bool isUsingRefiner,
        float scaleFactor);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_query_params_flat_destroy(IntPtr paramsPtr);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_flat_set_radius(IntPtr paramsPtr, float radius);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_flat_set_is_linear(IntPtr paramsPtr, [MarshalAs(UnmanagedType.U1)] bool isLinear);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_flat_set_is_using_refiner(IntPtr paramsPtr, [MarshalAs(UnmanagedType.U1)] bool isUsingRefiner);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_flat_set_scale_factor(IntPtr paramsPtr, float scaleFactor);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_vector_query_set_flat_params(IntPtr query, IntPtr flatParams);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_query_params_vamana_create(
        int efSearch,
        float radius,
        [MarshalAs(UnmanagedType.U1)] bool isLinear,
        [MarshalAs(UnmanagedType.U1)] bool isUsingRefiner);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_query_params_vamana_destroy(IntPtr paramsPtr);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_vamana_set_ef_search(IntPtr paramsPtr, int efSearch);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_vamana_set_radius(IntPtr paramsPtr, float radius);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_vamana_set_is_linear(IntPtr paramsPtr, [MarshalAs(UnmanagedType.U1)] bool isLinear);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_vamana_set_is_using_refiner(IntPtr paramsPtr, [MarshalAs(UnmanagedType.U1)] bool isUsingRefiner);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_vector_query_set_vamana_params(IntPtr query, IntPtr vamanaParams);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_query_params_diskann_create(int listSize);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_query_params_diskann_destroy(IntPtr paramsPtr);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_diskann_set_list_size(IntPtr paramsPtr, int listSize);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_diskann_set_radius(IntPtr paramsPtr, float radius);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_diskann_set_is_linear(IntPtr paramsPtr, [MarshalAs(UnmanagedType.U1)] bool isLinear);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_query_params_diskann_set_is_using_refiner(IntPtr paramsPtr, [MarshalAs(UnmanagedType.U1)] bool isUsingRefiner);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_vector_query_set_diskann_params(IntPtr query, IntPtr diskannParams);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_sub_query_set_hnsw_params(IntPtr query, IntPtr hnswParams);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_sub_query_set_ivf_params(IntPtr query, IntPtr ivfParams);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_sub_query_set_flat_params(IntPtr query, IntPtr flatParams);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_sub_query_set_vamana_params(IntPtr query, IntPtr vamanaParams);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_sub_query_set_diskann_params(IntPtr query, IntPtr diskannParams);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_group_by_vector_query_create();

    [LibraryImport(LibraryName)]
    internal static partial void zvec_group_by_vector_query_destroy(IntPtr query);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_group_by_vector_query_set_field_name(
        IntPtr query,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string fieldName);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_group_by_vector_query_set_group_by_field_name(
        IntPtr query,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string fieldName);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_group_by_vector_query_set_group_count(IntPtr query, uint groupCount);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_group_by_vector_query_set_topk_per_group(IntPtr query, uint topkPerGroup);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_group_by_vector_query_set_query_vector(IntPtr query, IntPtr data, nuint size);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_group_by_vector_query_set_filter(
        IntPtr query,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filter);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_group_by_vector_query_set_include_vector(
        IntPtr query,
        [MarshalAs(UnmanagedType.U1)] bool include);

    /// <summary>
    /// Sets the scalar fields projected by a group-by query.
    /// </summary>
    /// <remarks>
    /// The C API treats <c>null</c>/<c>count == 0</c> as <c>std::nullopt</c> (all fields), so an
    /// empty projection cannot express "0 scalar fields" on this surface.
    /// </remarks>
    [LibraryImport(LibraryName)]
    internal static partial int zvec_group_by_vector_query_set_output_fields(
        IntPtr query,
        IntPtr fields, // const char**
        nuint count);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_group_by_vector_query_set_hnsw_params(IntPtr query, IntPtr hnswParams);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_group_by_vector_query_set_ivf_params(IntPtr query, IntPtr ivfParams);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_group_by_vector_query_set_flat_params(IntPtr query, IntPtr flatParams);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_group_by_vector_query_set_vamana_params(IntPtr query, IntPtr vamanaParams);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_group_by_vector_query_set_diskann_params(IntPtr query, IntPtr diskannParams);

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_doc_get_pk_copy(IntPtr doc);

    [LibraryImport(LibraryName)]
    internal static partial float zvec_doc_get_score(IntPtr doc);

    // =========================================================================
    // String Array (zvec_string_array_t)
    // =========================================================================

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_string_array_create(nuint count);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_string_array_add(
        IntPtr array,
        nuint idx,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string str);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_string_array_destroy(IntPtr array);

    // =========================================================================
    // Index Params (zvec_index_params_t)
    // =========================================================================

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_index_params_create(int indexType);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_index_params_destroy(IntPtr paramsPtr);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_set_metric_type(IntPtr paramsPtr, int metricType);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_set_quantize_type(IntPtr paramsPtr, int quantizeType);

    /// <summary>
    /// Sets the IVF PQ configuration (<c>zvec_index_params_set_quantizer_pq</c>).
    /// </summary>
    /// <remarks>
    /// This replaces the whole <c>QuantizerParam</c>; it does <b>not</b> set the quantize type.
    /// Always call <c>set_quantize_type(PQ)</c> first, and never call
    /// <c>set_quantizer_enable_rotate</c> for PQ.
    /// </remarks>
    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_set_quantizer_pq(
        IntPtr paramsPtr,
        in NativePqQuantizerParams pq);

    /// <summary>
    /// Reads the IVF PQ configuration. Returns <c>INVALID_ARGUMENT</c> for null/non-IVF params.
    /// </summary>
    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_get_quantizer_pq(
        IntPtr paramsPtr,
        out NativePqQuantizerParams pq);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_set_quantizer_enable_rotate(
        IntPtr paramsPtr,
        [MarshalAs(UnmanagedType.U1)] bool enableRotate);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_set_hnsw_params(IntPtr paramsPtr, int m, int efConstruction);

    /// <summary>Reads HNSW M (<c>zvec_index_params_get_hnsw_m</c>). Returns 0 for non-HNSW params.</summary>
    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_get_hnsw_m(IntPtr paramsPtr);

    /// <summary>Reads HNSW ef_construction (<c>zvec_index_params_get_hnsw_ef_construction</c>).</summary>
    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_get_hnsw_ef_construction(IntPtr paramsPtr);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_set_vamana_params(
        IntPtr paramsPtr, 
        int maxDegree, 
        int searchListSize, 
        float alpha, 
        [MarshalAs(UnmanagedType.U1)] bool saturateGraph, 
        [MarshalAs(UnmanagedType.U1)] bool useContiguousMemory);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_set_diskann_params(IntPtr paramsPtr, int maxDegree, int listSize, int pqChunkNum);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_set_ivf_params(IntPtr paramsPtr, int nList, int nIters, [MarshalAs(UnmanagedType.U1)] bool useSoar);

    /// <summary>
    /// Reads IVF build parameters (<c>zvec_index_params_get_ivf_params</c>): n_list, n_iters,
    /// use_soar. Used to verify the managed defaults/aliases reach native state.
    /// </summary>
    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_get_ivf_params(
        IntPtr paramsPtr,
        out int nList,
        out int nIters,
        [MarshalAs(UnmanagedType.U1)] out bool useSoar);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_set_ivf_rabitq_params(
        IntPtr paramsPtr,
        int nlist,
        int totalBits,
        int sampleCount);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_set_vamana_two_pass_build(
        IntPtr paramsPtr,
        [MarshalAs(UnmanagedType.U1)] bool twoPassBuild);

    /// <summary>Reads Vamana <c>two_pass_build</c> (<c>zvec_index_params_get_vamana_two_pass_build</c>).</summary>
    [LibraryImport(LibraryName)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool zvec_index_params_get_vamana_two_pass_build(IntPtr paramsPtr);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_set_invert_params(IntPtr paramsPtr, [MarshalAs(UnmanagedType.U1)] bool enableRangeOpt, [MarshalAs(UnmanagedType.U1)] bool enableWildcard);

    /// <summary>
    /// Reads invert parameters (<c>zvec_index_params_get_invert_params</c>): range optimization and
    /// extended wildcard flags.
    /// </summary>
    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_get_invert_params(
        IntPtr paramsPtr,
        [MarshalAs(UnmanagedType.U1)] out bool enableRangeOpt,
        [MarshalAs(UnmanagedType.U1)] out bool enableWildcard);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_index_params_set_fts_params(
        IntPtr paramsPtr, 
        [MarshalAs(UnmanagedType.LPUTF8Str)] string tokenizerName,
        IntPtr filters,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? extraParams);

    // =========================================================================
    // Field Schema (zvec_field_schema_t)
    // =========================================================================

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_field_schema_create(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string name,
        int dataType,
        [MarshalAs(UnmanagedType.U1)] bool nullable,
        uint dimension);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_field_schema_destroy(IntPtr schemaPtr);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_field_schema_set_index_params(IntPtr schemaPtr, IntPtr indexParamsPtr);

    // =========================================================================
    // Document Iterator (full collection traversal)
    // =========================================================================

    [LibraryImport(LibraryName)]
    internal static partial IntPtr zvec_iterator_options_create();

    [LibraryImport(LibraryName)]
    internal static partial void zvec_iterator_options_destroy(IntPtr options);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_iterator_options_set_output_fields(
        IntPtr options,
        IntPtr outputFields,
        nuint count);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_iterator_options_set_include_vector(
        IntPtr options,
        [MarshalAs(UnmanagedType.U1)] bool include);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_collection_create_iterator(
        IntPtr collection,
        IntPtr options,
        out IntPtr outIter);

    [LibraryImport(LibraryName)]
    internal static partial int zvec_doc_iterator_next(IntPtr iter, out IntPtr outDoc);

    [LibraryImport(LibraryName)]
    internal static partial void zvec_doc_iterator_close(IntPtr iter);

}
