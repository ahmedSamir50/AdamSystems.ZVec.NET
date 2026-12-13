namespace ZVec.NET;

/// <summary>
/// Named SDK defaults aligned with native ZVec configurations.
/// Centralizes all default parameters for collection options, indices, and querying.
/// </summary>
public static class ZVecDefaults
{
    /// <summary>
    /// Mutable ABI gate overrides for tests. Defaults forward to <see cref="ZVecNativeAbi"/>.
    /// Production code should prefer <see cref="ZVecNativeAbi"/> constants.
    /// </summary>
    public static class Version
    {
        /// <summary>Minimum major version required by the ABI gate. Defaults to <see cref="ZVecNativeAbi.MinimumMajor"/>.</summary>
        public static int ExpectedMajor { get; set; } = ZVecNativeAbi.MinimumMajor;

        /// <summary>Minimum minor version required by the ABI gate. Defaults to <see cref="ZVecNativeAbi.MinimumMinor"/>.</summary>
        public static int ExpectedMinor { get; set; } = ZVecNativeAbi.MinimumMinor;

        /// <summary>Minimum patch version required by the ABI gate. Defaults to <see cref="ZVecNativeAbi.MinimumPatch"/>.</summary>
        public static int ExpectedPatch { get; set; } = ZVecNativeAbi.MinimumPatch;

        /// <summary>If true, bypasses the ABI version check during initialization.</summary>
        public static bool BypassAbiCheck { get; set; }
    }

    /// <summary>Default parameters for HNSW index.</summary>
    /// <remarks>
    /// <b>Intentional divergence from zvec <c>v0.9.0</c>:</b> upstream <c>constants.h</c> uses
    /// <c>M = 50</c> and <c>EfConstruction = 500</c>, while this SDK keeps <c>M = 16</c> and
    /// <c>EfConstruction = 200</c> for a lighter memory/build footprint on embedded, edge, and
    /// .NET hosts. <c>EfSearch = 300</c> matches upstream. Set <see cref="ZVecHnswIndexParam.M"/>
    /// and <see cref="ZVecHnswIndexParam.EfConstruction"/> explicitly for upstream-equivalent builds.
    /// </remarks>
    public static class Hnsw
    {
        /// <summary>Default metric type: Cosine similarity.</summary>
        public const ZVecMetricType MetricType = ZVecMetricType.Cosine;

        /// <summary>Default number of bi-directional links (M): 16 (intentional divergence; upstream 50).</summary>
        public const int M = 16;

        /// <summary>Default size of dynamic candidate list during construction: 200 (intentional divergence; upstream 500).</summary>
        public const int EfConstruction = 200;

        /// <summary>Default quantization type: Undefined (no quantization).</summary>
        public const ZVecQuantizeType QuantizeType = ZVecQuantizeType.Undefined;
    }

    /// <summary>Default parameters for HNSW with RaBitQ quantization index.</summary>
    /// <remarks>
    /// <b>Intentional divergence from zvec <c>v0.9.0</c>:</b> upstream <c>constants.h</c> uses
    /// <c>M = 50</c> and <c>EfConstruction = 500</c>, while this SDK keeps <c>M = 16</c> and
    /// <c>EfConstruction = 200</c> for a lighter memory/build footprint on embedded, edge, and
    /// .NET hosts. Set the properties explicitly for upstream-equivalent builds.
    /// </remarks>
    public static class HnswRabitq
    {
        /// <summary>Default metric type: Cosine similarity.</summary>
        public const ZVecMetricType MetricType = ZVecMetricType.Cosine;

        /// <summary>Default number of bi-directional links (M): 16 (intentional divergence; upstream 50).</summary>
        public const int M = 16;

        /// <summary>Default size of dynamic candidate list during construction: 200 (intentional divergence; upstream 500).</summary>
        public const int EfConstruction = 200;

        /// <summary>Default total bits for quantization: 7.</summary>
        public const int TotalBits = 7;

        /// <summary>Default number of clusters: 16.</summary>
        public const int NumClusters = 16;

        /// <summary>Default sample count: 0.</summary>
        public const int SampleCount = 0;
    }

    /// <summary>Default parameters for IVF + RaBitQ index.</summary>
    public static class IvfRabitq
    {
        /// <summary>Default metric type: L2.</summary>
        public const ZVecMetricType MetricType = ZVecMetricType.L2;

        /// <summary>Default nlist (cluster count). Matches upstream <c>kDefaultIvfRabitqNlist</c>.</summary>
        public const int Nlist = 1024;

        /// <summary>Default RaBitQ total bits: 7.</summary>
        public const int TotalBits = 7;

        /// <summary>Default sample count: 0 (use all vectors).</summary>
        public const int SampleCount = 0;
    }

    /// <summary>
    /// Default parameters for IVF (Inverted File) index, aligned with zvec <c>v0.9.0</c>
    /// <c>constants.h</c> (<c>n_list = 1024</c>, <c>n_iters = 10</c>, <c>nprobe = 10</c>).
    /// </summary>
    public static class Ivf
    {
        /// <summary>Default metric type: L2 (Euclidean) distance.</summary>
        public const ZVecMetricType MetricType = ZVecMetricType.L2;

        /// <summary>Default nlist parameter (number of cluster units): 1024.</summary>
        public const int Nlist = 1024;

        /// <summary>
        /// Obsolete alias for <see cref="Nlist"/>. In 0.9.0 <c>Nlist</c> is the canonical value
        /// passed to <c>zvec_index_params_set_ivf_params</c>.
        /// </summary>
        [Obsolete("Use Nlist instead.")]
        public const int CentroidsNum = Nlist;

        /// <summary>Default nprobe parameter (number of clusters to query): 10.</summary>
        public const int Nprobe = 10;

        /// <summary>Default number of k-means training iterations: 10.</summary>
        public const int NIters = 10;

        /// <summary>Default SOAR (spilling) build mode: false.</summary>
        public const bool UseSoar = false;

        /// <summary>Default quantization type: Undefined.</summary>
        public const ZVecQuantizeType QuantizeType = ZVecQuantizeType.Undefined;
    }

    /// <summary>Default parameters for DiskANN index.</summary>
    public static class DiskAnn
    {
        /// <summary>Default metric type: L2 distance.</summary>
        public const ZVecMetricType MetricType = ZVecMetricType.L2;

        /// <summary>Default maximum out-degree of graph nodes: 100.</summary>
        public const int MaxDegree = 100;

        /// <summary>Default search list size during index construction: 50.</summary>
        public const int ListSize = 50;

        /// <summary>Default number of chunks for Product Quantization (PQ): 0.</summary>
        public const int PqChunkNum = 0;

        /// <summary>Default quantization type: Undefined.</summary>
        public const ZVecQuantizeType QuantizeType = ZVecQuantizeType.Undefined;
    }

    /// <summary>Default parameters for Vamana index.</summary>
    public static class Vamana
    {
        /// <summary>Default metric type: L2 distance.</summary>
        public const ZVecMetricType MetricType = ZVecMetricType.L2;

        /// <summary>Default maximum out-degree of graph nodes: 64.</summary>
        public const int MaxDegree = 64;

        /// <summary>Default search list size during search: 100.</summary>
        public const int SearchListSize = 100;

        /// <summary>Default scaling factor for search/construction: 1.2.</summary>
        public const float Alpha = 1.2f;

        /// <summary>Default quantization type: Undefined.</summary>
        public const ZVecQuantizeType QuantizeType = ZVecQuantizeType.Undefined;

        /// <summary>Default whether to saturate the search graph: false.</summary>
        public const bool SaturateGraph = false;

        /// <summary>Default whether to use contiguous memory layout: false.</summary>
        public const bool UseContiguousMemory = false;

        /// <summary>Default whether to use ID map: false.</summary>
        public const bool UseIdMap = false;

        /// <summary>Default Vamana two-pass graph build: enabled (zvec 0.7+ / <c>v0.9.0</c> default).</summary>
        public const bool TwoPassBuild = true;
    }

    /// <summary>Default parameters for Flat (brute-force) index.</summary>
    public static class Flat
    {
        /// <summary>Default metric type: L2 distance.</summary>
        public const ZVecMetricType MetricType = ZVecMetricType.L2;

        /// <summary>Default quantization type: Undefined.</summary>
        public const ZVecQuantizeType QuantizeType = ZVecQuantizeType.Undefined;
    }

    /// <summary>Default parameters for Inverted index (scalars).</summary>
    public static class Invert
    {
        /// <summary>Default whether to enable range optimization: true (cached scalar range bitmaps).</summary>
        public const bool EnableRangeOptimization = true;

        /// <summary>Default whether to enable extended wildcard search: false.</summary>
        public const bool EnableExtendedWildcard = false;
    }

    /// <summary>Default parameters for Full-Text Search (FTS) index.</summary>
    public static class Fts
    {
        /// <summary>Default FTS tokenizer: Standard.</summary>
        public const ZVecFtsTokenizer Tokenizer = ZVecFtsTokenizer.Standard;

        /// <summary>Default FTS token filters: Lowercase.</summary>
        public static readonly IReadOnlyList<ZVecFtsTokenFilter> Filters = [ZVecFtsTokenFilter.Lowercase];
    }

    /// <summary>Default parameters for Collection schemas.</summary>
    public static class Collection
    {
        /// <summary>Native minimum for <c>max_doc_count_per_segment</c> (1000).</summary>
        public const int MinDocCountPerSegment = 1000;

        /// <summary>Default maximum documents per segment: 10,000,000.</summary>
        public const int MaxDocCountPerSegment = 10_000_000;

        /// <summary>Default maximum concurrent reads: 0 (unlimited).</summary>
        public const int MaxConcurrentReads = 0;
    }

    /// <summary>Default options for Collections.</summary>
    public static class CollectionOptions
    {
        /// <summary>Default read-only setting: false.</summary>
        public const bool ReadOnly = false;

        /// <summary>Default whether memory-mapped files (mmap) are enabled: true.</summary>
        public const bool EnableMmap = true;
    }

    /// <summary>Default parameters for Querying.</summary>
    public static class Query
    {
        /// <summary>Default group size for grouped queries: 1.</summary>
        public const int GroupSize = 1;

        /// <summary>Default top-K retrieval limit: 10.</summary>
        public const int Topk = 10;

        /// <summary>Default HNSW ef_search when not specified on <see cref="ZVecHnswQueryParams"/>.</summary>
        public const int HnswEfSearch = 300;

        /// <summary>Default IVF nprobe when not specified on <see cref="ZVecIvfQueryParams"/>.</summary>
        public const int IvfNprobe = Ivf.Nprobe;

        /// <summary>Default IVF-RaBitQ nprobe when not specified on <see cref="ZVecIvfRabitqQueryParams"/>.</summary>
        public const int IvfRabitqNprobe = 10;

        /// <summary>Default IVF-RaBitQ query scale factor.</summary>
        public const float IvfRabitqScaleFactor = 10.0f;

        /// <summary>Default IVF scale factor passed to native query params.</summary>
        public const float IvfScaleFactor = 10.0f;

        /// <summary>Default FTS operator: Or.</summary>
        public const ZVecFtsDefaultOperator DefaultOperator = ZVecFtsDefaultOperator.Or;

        /// <summary>Default Flat query scale factor.</summary>
        public const float FlatScaleFactor = 10.0f;

        /// <summary>Default Vamana ef_search when not specified on <see cref="ZVecVamanaQueryParams"/>.</summary>
        public const int VamanaEfSearch = 200;

        /// <summary>Default DiskANN search list size when not specified on <see cref="ZVecDiskAnnQueryParams"/>.</summary>
        public const int DiskAnnListSize = 300;
    }

    /// <summary>Default parameters for INT8/INT4 quantizer options on index params.</summary>
    public static class Quantizer
    {
        /// <summary>Default quantizer random rotation (INT8/INT4): disabled.</summary>
        public const bool EnableRotate = false;
    }

    /// <summary>
    /// Default parameters for IVF Product Quantization (PQ4/PQ8), aligned with zvec
    /// <c>v0.9.0</c> <c>QuantizerParam</c> defaults (8 / 8 / false / false / 5 / 4).
    /// </summary>
    /// <remarks>
    /// PQ is IVF-only in 0.9.0; see <see cref="ZVecPqQuantizerParams"/> and
    /// <see cref="ZVecIvfIndexParam.PqParams"/>.
    /// </remarks>
    public static class Pq
    {
        /// <summary>Default number of PQ chunks (sub-vectors): 8.</summary>
        public const int NumChunk = 8;

        /// <summary>Default bits per chunk (PQ8): 8.</summary>
        public const int NumBits = 8;

        /// <summary>Default OPQ learned rotation: disabled.</summary>
        public const bool EnableRotate = false;

        /// <summary>Default FastScan mode (PQ4-only): disabled.</summary>
        public const bool FastScan = false;

        /// <summary>Default OPQ training iterations: 5.</summary>
        public const int OpqIter = 5;

        /// <summary>Default per-chunk PQ training iterations: 4.</summary>
        public const int OpqPqIter = 4;
    }

    /// <summary>Filter expression tokens and formatting characters for <c>ZVecFilterBuilder</c>.</summary>
    public static class Filter
    {
        /// <summary>Logical AND keyword.</summary>
        public const string And = "AND";

        /// <summary>Logical OR keyword.</summary>
        public const string Or = "OR";

        /// <summary>Logical NOT keyword.</summary>
        public const string Not = "NOT";

        /// <summary>IN membership keyword.</summary>
        public const string In = "IN";

        /// <summary>LIKE pattern keyword.</summary>
        public const string Like = "LIKE";

        /// <summary>CONTAIN_ANY array-intersection keyword.</summary>
        public const string ContainAny = "CONTAIN_ANY";

        /// <summary>CONTAIN_ALL array-subset keyword.</summary>
        public const string ContainAll = "CONTAIN_ALL";

        /// <summary>Equality operator.</summary>
        public const string Eq = "=";

        /// <summary>Inequality operator.</summary>
        public const string Ne = "!=";

        /// <summary>Greater-than operator.</summary>
        public const string Gt = ">";

        /// <summary>Less-than operator.</summary>
        public const string Lt = "<";

        /// <summary>Greater-than-or-equal operator.</summary>
        public const string Ge = ">=";

        /// <summary>Less-than-or-equal operator.</summary>
        public const string Le = "<=";

        /// <summary>Boolean true literal.</summary>
        public const string True = "true";

        /// <summary>Boolean false literal.</summary>
        public const string False = "false";

        /// <summary>Null literal.</summary>
        public const string Null = "null";

        /// <summary>Space separator between tokens.</summary>
        public const string Space = " ";

        /// <summary>Comma separator between list values.</summary>
        public const string Comma = ",";

        /// <summary>Comma followed by space between list values.</summary>
        public const string CommaSpace = ", ";

        /// <summary>Opening parenthesis.</summary>
        public const string OpenParen = "(";

        /// <summary>Closing parenthesis.</summary>
        public const string CloseParen = ")";

        /// <summary>Opening square bracket.</summary>
        public const string OpenBracket = "[";

        /// <summary>Closing square bracket.</summary>
        public const string CloseBracket = "]";

        /// <summary>Double-quote character used to delimit string literals.</summary>
        public const char DoubleQuote = '"';

        /// <summary>Single-quote character that must be escaped inside string literals.</summary>
        public const char SingleQuote = '\'';

        /// <summary>Backslash escape character.</summary>
        public const char Backslash = '\\';

        /// <summary>IS NULL predicate keyword.</summary>
        public const string IsNull = "IS NULL";

        /// <summary>IS NOT NULL predicate keyword.</summary>
        public const string IsNotNull = "IS NOT NULL";

        /// <summary>
        /// Allowed filter field-name pattern: letter/underscore start, then alphanumerics/underscores.
        /// </summary>
        public const string FieldNamePattern = "^[A-Za-z_][A-Za-z0-9_]*$";

        /// <summary>Debugger/ToString prefix for filter builders.</summary>
        public const string BuilderToStringPrefix = "ZVecFilterBuilder: ";
    }

    /// <summary>Default parameters for Reranking.</summary>
    public static class Rerank
    {
        /// <summary>Default rank constant for RRF reranking: 60.</summary>
        public const int RankConstant = 60;
    }

    /// <summary>Default options for process-wide initialization.</summary>
    public static class GlobalOptions
    {
        /// <summary>Default log type: Console.</summary>
        public const ZVecLogType LogType = ZVecLogType.Console;

        /// <summary>Default log level: Warn.</summary>
        public const ZVecLogLevel LogLevel = ZVecLogLevel.Warn;

        /// <summary>Default query threads: -1 (auto).</summary>
        public const int QueryThreads = -1;

        /// <summary>Default max concurrent native calls: 0 (unlimited).</summary>
        public const int MaxConcurrentNativeCalls = 0;

        /// <summary>Configuration section name for ZVec options binding.</summary>
        public const string ConfigurationSection = "ZVec";
    }

    /// <summary>Centralized error message strings.</summary>
    public static class Errors
    {
        /// <summary>Message shown when a collection operation is attempted before the factory is initialized.</summary>
        public const string FactoryNotInitialized = "ZVecFactory is not initialized. Call Initialize() or InitializeAsync() first.";        
        /// <summary>Message shown when Destroy is called after Dispose has already closed the handle.</summary>
        public const string DestroyAfterDispose =
            "Cannot destroy a collection that has already been disposed (closed). Dispose closes the handle without deleting on-disk data; Destroy must be called instead of Dispose when deletion is required.";

        /// <summary>Message shown when the native library fails to allocate a document.</summary>
        public const string NativeDocCreateFailed = "Failed to create native document (zvec_doc_create returned null).";

        /// <summary>Message shown when an unsupported data type is passed to a scalar field.</summary>
        public const string NativeDataTypeNotSupported = "Data type {0} is not supported for scalar fields.";

        /// <summary>
        /// Message shown when <see cref="ZVecDataType.VectorUint8"/> vector data is requested while
        /// unmarshalling a document. Field metadata create/read is supported; doc insert/query and
        /// vector index params are not.
        /// </summary>
        public const string VectorUint8NotSupported =
            "ZVecDataType.VectorUint8 (VECTOR_UINT8 = 28) is metadata-only in 0.9.0: native's dense-vector range is VECTOR_BINARY32..VECTOR_INT16, so it cannot carry a vector index param, and managed insert/query marshalling is float-only. Query with includeVector: false (scalar fields still work) or use a float vector type.";

        /// <summary>Message shown when the native library fails to allocate a vector query.</summary>
        public const string NativeQueryCreateFailed = "Failed to create native vector query (zvec_vector_query_create returned null).";

        /// <summary>Message shown when the native library fails to allocate index parameters.</summary>
        public const string NativeIndexParamsCreateFailed = "Failed to create native index parameters (zvec_index_params_create returned null).";

        /// <summary>Shown when <see cref="ZVecIvfIndexParam.PqParams"/> is set without <c>QuantizeType = Pq</c>.</summary>
        public const string PqParamsRequirePqQuantizeType =
            "ZVecIvfIndexParam.PqParams requires QuantizeType = ZVecQuantizeType.Pq.";

        /// <summary>Shown when <see cref="ZVecQuantizeType.Pq"/> is used on a non-IVF index.</summary>
        public const string PqOnlyOnIvf =
            "ZVecQuantizeType.Pq is IVF-only in 0.9.0 (use ZVecIvfIndexParam.PqParams). HNSW-PQ is not exposed by the zvec v0.9.0 C API; Flat, Vamana, and DiskANN also reject PQ.";

        /// <summary>Shown when the IVF index enables rotation but <see cref="ZVecPqQuantizerParams.EnableRotate"/> is false.</summary>
        public const string PqRotateConflict =
            "PqParams.EnableRotate cannot be false when the IVF index sets EnableRotate = true. Enable OPQ on PqParams or disable rotation on the index.";

        /// <summary>Shown when <see cref="ZVecPqQuantizerParams.NumChunk"/> is not strictly positive.</summary>
        public const string PqNumChunkMustBePositive = "PqParams.NumChunk must be strictly positive.";

        /// <summary>Shown when <see cref="ZVecPqQuantizerParams.NumBits"/> is not 4 or 8.</summary>
        public const string PqNumBitsInvalid = "PqParams.NumBits must be 4 or 8.";

        /// <summary>Shown when <see cref="ZVecPqQuantizerParams.FastScan"/> is requested for PQ8.</summary>
        public const string PqFastScanRequires4Bits = "PqParams.FastScan requires NumBits = 4 (FastScan is PQ4-only).";

        /// <summary>Shown when PQ4 chunking does not divide the vector dimension. Args: dimension, numChunk.</summary>
        public const string PqDimensionNotDivisible =
            "PQ4 requires the vector dimension ({0}) to be divisible by PqParams.NumChunk ({1}). PQ8 accepts any positive NumChunk.";

        /// <summary>Message shown when the native library fails to allocate field schema.</summary>
        public const string NativeFieldSchemaCreateFailed = "Failed to create native field schema (zvec_field_schema_create returned null).";

        /// <summary>Message shown when the native library fails to allocate collection schema.</summary>
        public const string NativeCollectionSchemaCreateFailed = "Failed to create native collection schema (zvec_collection_schema_create returned null).";

        /// <summary>Message shown when the native library fails to allocate collection options.</summary>
        public const string NativeCollectionOptionsCreateFailed = "Failed to create native collection options (zvec_collection_options_create returned null).";

        /// <summary>Message shown when trying to register a collection via DI without a path.</summary>
        public const string CollectionPathRequired = "Collection path must be provided.";
        public const string CollectionSchemaRequired = "Collection schema must be provided when Create is true.";

        /// <summary>
        /// Message shown when a 0.9.0 interface member is not overridden by a custom implementation.
        /// The member ships with a throwing default interface implementation for source compatibility.
        /// </summary>
        public const string InterfaceMemberRequiresImplementation =
            "Interface member '{0}' requires an explicit implementation. ZVec.NET 0.9.0 added this member with a throwing default interface implementation so existing custom implementations keep compiling; override it on your implementation to use it.";

        /// <summary>Message shown when the native library fails to allocate a multi-query.</summary>
        public const string NativeMultiQueryCreateFailed = "Failed to create native multi-query.";

        /// <summary>Message shown when the native library fails to allocate a sub-query.</summary>
        public const string NativeSubQueryCreateFailed = "Failed to create native sub-query.";

        /// <summary>Message shown when the native library fails to allocate an FTS query handle.</summary>
        public const string NativeFtsQueryCreateFailed = "Failed to create native FTS query handle.";

        /// <summary>
        /// Official <c>c_api</c> does not construct <c>HnswRabitqIndexParams</c>
        /// (<c>zvec_index_params_create(HNSW_RABITQ)</c> falls through to Flat) and has no
        /// RaBitQ setter exports. Python uses the C++ binding path.
        /// </summary>
        public const string NativeHnswRabitqParamsNotSupported =
            "HNSW-RaBitQ index params are not supported via the official C API: zvec_index_params_create has no HNSW_RABITQ case (would create Flat) and there are no set_hnsw_rabitq_* exports. Use HNSW/Flat/IVF until upstream fixes c_api, or use Python's C++ bindings.";

        /// <summary>Message shown when the native library fails to allocate iterator options.</summary>
        public const string NativeIteratorOptionsCreateFailed = "Failed to create native iterator options.";

        /// <summary>Message shown when the native library fails to allocate a document iterator.</summary>
        public const string NativeIteratorCreateFailed = "Failed to create native document iterator.";

        /// <summary>Message shown when the native library fails to allocate a group-by vector query.</summary>
        public const string NativeGroupByQueryCreateFailed = "Failed to create native group-by vector query.";

        /// <summary>Message shown when <see cref="ZVecQuery.DocumentId"/> conflicts with other query inputs. Arg: parameter name.</summary>
        public const string QueryDocumentIdConflict =
            "DocumentId cannot be combined with Vector, SparseVector, or Fts on the same query.";

        /// <summary>
        /// Message shown when an empty <c>[]</c> output-fields projection is passed to a single-vector query.
        /// </summary>
        public const string OutputFieldsEmptyOnQuery =
            "An empty output-fields list cannot express '0 scalar fields' on a single-vector query: the zvec v0.9.0 C API maps count == 0 to all fields. Pass null for all fields, a non-empty subset, or use MultiQuery/DocIterator for IDs and scores only.";

        /// <summary>
        /// Message shown when an empty <c>[]</c> output-fields projection is passed to a group-by query.
        /// </summary>
        public const string OutputFieldsEmptyOnGroupBy =
            "An empty output-fields list cannot express '0 scalar fields' on a group-by query: the zvec v0.9.0 C API maps count == 0 to all fields. Pass null for all fields or a non-empty subset.";

        /// <summary>
        /// Message shown when an empty <c>[]</c> output-fields projection is passed to Fetch.
        /// </summary>
        public const string OutputFieldsEmptyOnFetch =
            "An empty output-fields list cannot express '0 scalar fields' on Fetch: the zvec v0.9.0 C API maps count == 0 to all fields. Pass null for all fields or a non-empty subset.";

        /// <summary>
        /// Message shown when multi-query sub-queries carry conflicting <see cref="ZVecQuery.OutputFields"/>
        /// projections.
        /// </summary>
        public const string OutputFieldsConflictInMultiQuery =
            "Sub-queries of a multi-query carry conflicting OutputFields projections. Pass a single outputFields argument to Query/QueryAsync, or use identical OutputFields on every sub-query (null = all fields).";

        /// <summary>Message shown when a document id referenced by a query was not found. Arg: document id.</summary>
        public const string QueryDocumentNotFound = "Document '{0}' was not found.";

        /// <summary>
        /// Message shown when a single <see cref="ZVecQuery"/> carries
        /// <see cref="ZVecQuery.SparseVector"/>. Sparse vectors are only exposed on native sub-queries,
        /// and zvec <c>v0.9.0</c> multi-query requires at least two sub-queries.
        /// </summary>
        public const string SparseVectorRequiresMultiQuery =
            "A single sparse-vector query is not expressible in the zvec v0.9.0 C API: sparse vectors are bound only on sub-queries, and multi-query requires at least two sub-queries. Pass a dense + sparse (or two sparse) sub-query list to Query(IReadOnlyList<ZVecQuery>, ...), or query a dense field.";

        /// <summary>
        /// Message shown when a multi-query receives fewer than two sub-queries (native
        /// <c>CollectionImpl::query_unsafe</c> rejects <c>queries.size() &lt; 2</c>).
        /// </summary>
        public const string MultiQueryRequiresAtLeastTwo =
            "A multi-query requires at least two sub-queries (zvec v0.9.0 native rejects queries.size() < 2). Add another sub-query, or call the single-query Query/QueryAsync overload for one query.";

        /// <summary>Message shown when a query field is missing on a fetched document. Args: field name, document id.</summary>
        public const string QueryFieldNotOnDocument =
            "Field '{0}' was not found on document '{1}'.";

        /// <summary>Message shown when an unsupported <see cref="ZVecQueryParams"/> subclass is supplied.</summary>
        public const string UnsupportedQueryParamsType =
            "Query parameter type '{0}' is not supported by the native query builder.";

        /// <summary>Message shown when a vector dimension is not strictly positive.</summary>
        public const string VectorDimensionMustBePositive = "Vector dimension must be strictly positive.";

        /// <summary>Message shown when max document count per segment is outside [1000, int.MaxValue].</summary>
        public const string MaxDocCountPerSegmentOutOfRange =
            "Max document count per segment must be in the range [1000, 2147483647] (native MAX_DOC_COUNT_PER_SEGMENT_MIN_THRESHOLD = 1000).";

        /// <summary>Message shown when a filter field name is null, empty, or whitespace.</summary>
        public const string FilterFieldNameRequired = "Filter field name cannot be empty or whitespace.";

        /// <summary>Message shown when an IN/CONTAIN values array is null.</summary>
        public const string FilterValuesRequired = "Values cannot be null.";

        /// <summary>Message shown when Not() cannot rewrite an expression into a native-supported form.</summary>
        public const string FilterNotUnsupported =
            "Unary NOT is not supported by the native ZVec filter engine. Use !=, NOT IN, or NOT CONTAIN_* forms, or pass a simple comparison/In/Contain expression to Not().";

        /// <summary>Message shown when a filter field name fails the identifier allowlist.</summary>
        public const string FilterFieldNameInvalid =
            "Filter field name '{0}' is invalid. Field names must match pattern: letter or underscore, then letters, digits, or underscores.";

        /// <summary>Message shown when And/Or receives an empty right-hand filter.</summary>
        public const string FilterEmptyRightOperand = "The right-hand filter expression cannot be empty.";

        /// <summary>Message shown when Where() receives a non-relational compare operator.</summary>
        public const string UnsupportedWhereCompareOp =
            "Compare operator {0} cannot be used with Where(). Use dedicated Like/In/ContainAny/ContainAll/IsNull/IsNotNull methods.";

        /// <summary>Message shown when WeightedReranker weights are invalid.</summary>
        public const string RerankerWeightsInvalid =
            "Weighted reranker weights must be non-null, non-empty, and match the number of sub-queries.";

        /// <summary>Message shown when native library load fails (format: RID, hint).</summary>
        public const string NativeLibraryLoadFailed =
            "Failed to load zvec_c_api native library for RID '{0}'. Ensure runtimes/{0}/native contains the binary, or set the library path. {1}";

        /// <summary>Hint appended to native load failures.</summary>
        public const string NativeLibraryLoadHint =
            "See CONTRIBUTING.md and README (Native RIDs). Ensure runtimes/{rid}/native has zvec_c_api for your platform, or restore the ZVec.NET NuGet with matching native assets.";

        /// <summary>
        /// Platform gate: RaBitQ indexes are only built for Windows x64, Linux/macOS x64+ARM64,
        /// and Android/iOS ARM64. Windows ARM64, Android/iOS x64, and 32-bit platforms ship stubs.
        /// </summary>
        public const string RabitqUnsupportedPlatform =
            "RaBitQ indexes (HNSW-RaBitQ and IVF-RaBitQ) are not supported on this platform. Native zvec v0.9.0 builds RaBitQ only for Windows x64, Linux/macOS x64 and ARM64, and Android/iOS ARM64; Windows ARM64, Android/iOS x64, and 32-bit platforms ship stub libraries.";

        /// <summary>
        /// Platform gate: DiskANN is supported on any 64-bit Windows/Linux/macOS/Android/iOS
        /// target (x64 or ARM64).
        /// </summary>
        public const string DiskAnnRequires64BitPlatform =
            "DiskANN requires a 64-bit Windows, Linux, macOS, Android, or iOS process (x64 or ARM64).";

        /// <summary>ABI mismatch message format: requires &gt;= min with major == requiredMajor. Args: minVersion, requiredMajor, foundVersion.</summary>
        public const string AbiMismatchRequiresMinSameMajor =
            "ZVec ABI version mismatch. Requires native library version >= '{0}' with major == {1}, but found: '{2}'. Please update your native binaries.";

        /// <summary>Typed mapping: document type has no identity property. Arg: type name.</summary>
        public const string MappingIdRequired =
            "Type '{0}' must declare exactly one identity: a property named Id/ID or marked with [ZVecId].";

        /// <summary>Typed mapping: multiple identity properties. Arg: type name.</summary>
        public const string MappingDuplicateId =
            "Type '{0}' has more than one identity property ([ZVecId] or Id/ID convention).";

        /// <summary>Typed mapping: vector property missing dimension. Args: type name, property name.</summary>
        public const string MappingVectorDimensionRequired =
            "Vector property '{1}' on type '{0}' requires a positive Dimension via [ZVecVector].";

        /// <summary>Typed mapping: unsupported CLR type for a scalar field. Args: type name, property name, clr type.</summary>
        public const string MappingUnsupportedFieldType =
            "Property '{1}' on type '{0}' has unsupported scalar type '{2}' for ZVec field mapping.";

        /// <summary>Typed mapping: expression does not resolve to a mapped property. Arg: type name.</summary>
        public const string MappingMemberExpressionRequired =
            "Expression must be a property access on '{0}' (for example p => p.Category).";

        /// <summary>Typed mapping: property is not part of the mapped model. Args: type name, property name.</summary>
        public const string MappingUnknownProperty =
            "Property '{1}' is not mapped on type '{0}'.";

        /// <summary>Typed mapping: schema mismatch between CLR type and native collection. Args: type name, detail.</summary>
        public const string MappingSchemaMismatch =
            "Schema for type '{0}' does not match the open collection: {1}";

        /// <summary>Typed mapping: EnsureSchema cannot add vector columns. Args: type name, vector storage name.</summary>
        public const string MappingEnsureSchemaCannotAddVector =
            "EnsureSchema cannot add vector column '{1}' for type '{0}'. Recreate the collection or use a schema that already includes the vector.";

        /// <summary>Typed mapping: AddColumn supports scalar fields only. Args: type name, property name.</summary>
        public const string MappingAddColumnScalarsOnly =
            "AddColumn via typed API supports scalar fields only. Property '{1}' on '{0}' is a vector.";

        /// <summary>Typed expression filter: unsupported expression node. Arg: node description.</summary>
        public const string MappingExpressionUnsupported =
            "Unsupported filter expression: {0}. Supported: ==, !=, &lt;, &lt;=, &gt;, &gt;=, &amp;&amp;, ||, !, null checks, and string equality.";
    }
}
