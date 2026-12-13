namespace ZVec.NET;

/// <summary>
/// Defines the process-wide factory for initializing ZVec and opening vector collections.
/// </summary>
public interface IZvecFactory : IAsyncDisposable, IDisposable
{
    /// <summary>
    /// Returns true if this factory instance has been successfully initialized.
    /// </summary>
    bool IsInitialized { get; }

    /// <summary>
    /// Initializes the ZVec process-wide native state (first-init-wins).
    /// Subsequent calls from any thread are no-ops.
    /// </summary>
    void Initialize(ZVecOptions? options = null);

    /// <summary>
    /// Asynchronously initializes the ZVec process-wide native state.
    /// </summary>
    ValueTask InitializeAsync(ZVecOptions? options = null, CancellationToken ct = default);

    /// <summary>
    /// Shuts down the process-wide native state (idempotent).
    /// </summary>
    void Shutdown();

    /// <summary>
    /// Asynchronously shuts down the process-wide native state.
    /// </summary>
    ValueTask ShutdownAsync(CancellationToken ct = default);

    /// <summary>
    /// Creates a new collection and opens it.
    /// </summary>
    IZvecCollection CreateAndOpen(string path, ZVecCollectionSchema schema, ZVecCollectionOptions? options = null);

    /// <summary>
    /// Asynchronously creates a new collection and opens it.
    /// </summary>
    ValueTask<IZvecCollection> CreateAndOpenAsync(string path, ZVecCollectionSchema schema, ZVecCollectionOptions? options = null, CancellationToken ct = default);

    /// <summary>
    /// Opens an existing collection.
    /// </summary>
    /// <remarks>
    /// The opened collection’s <see cref="IZvecCollection.Schema"/> is loaded from on-disk
    /// metadata (<c>zvec_collection_get_schema</c>). That binding is required for scalar field
    /// unmarshalling on Fetch/Query; callers do not re-supply the create-time schema.
    /// </remarks>
    IZvecCollection Open(string path, ZVecCollectionOptions? options = null);

    /// <summary>
    /// Asynchronously opens an existing collection.
    /// </summary>
    /// <remarks>
    /// Same schema binding as <see cref="Open"/>: managed <see cref="IZvecCollection.Schema"/>
    /// is loaded from on-disk metadata for FieldTypeMap / unmarshalling.
    /// </remarks>
    ValueTask<IZvecCollection> OpenAsync(string path, ZVecCollectionOptions? options = null, CancellationToken ct = default);

    /// <summary>
    /// Opens an existing collection at <paramref name="path"/> if it has content; otherwise creates it.
    /// </summary>
    /// <remarks>
    /// Upstream has no native <c>open_or_create</c>. Empty directories left by a failed create are removed
    /// before create. Prefer this for restart-safe hosts; use <see cref="CreateAndOpen"/> /
    /// <see cref="Open"/> when you need strict create-only or open-only semantics.
    /// </remarks>
    IZvecCollection OpenOrCreate(string path, ZVecCollectionSchema schema, ZVecCollectionOptions? options = null);

    /// <summary>
    /// Asynchronously opens an existing collection or creates it when missing.
    /// </summary>
    ValueTask<IZvecCollection> OpenOrCreateAsync(
        string path,
        ZVecCollectionSchema schema,
        ZVecCollectionOptions? options = null,
        CancellationToken ct = default);

    /// <summary>
    /// Returns the native library version string (for example <c>v0.7.0</c>).
    /// Requires the factory to be initialized and the native library to be loaded.
    /// </summary>
    string GetNativeVersion();

    /// <summary>
    /// Returns required ABI metadata and, when the native library is loaded, the discovered version.
    /// </summary>
    ZVecNativeAbiInfo GetAbiInfo();

    /// <summary>
    /// Returns the DiskANN I/O backend selected by the native library for this process.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Calls <c>zvec_get_io_backend_type</c>, <c>zvec_get_io_backend_type_name</c>, and
    /// <c>zvec_get_io_backend_description</c>. The two strings are thread-local native buffers, so
    /// the SDK copies them into managed strings immediately. Requires the factory to be initialized.
    /// </para>
    /// <para>
    /// <b>0.9.0 interface upgrade:</b> this member has a throwing default implementation so custom
    /// <see cref="IZvecFactory"/> implementations written for 0.8.x keep compiling.
    /// </para>
    /// </remarks>
    ZVecIoBackendInfo GetIoBackendInfo() => throw new NotSupportedException(
        string.Format(ZVecDefaults.Errors.InterfaceMemberRequiresImplementation, nameof(GetIoBackendInfo)));
}
