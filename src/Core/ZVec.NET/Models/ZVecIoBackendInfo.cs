namespace ZVec.NET;

/// <summary>
/// DiskANN I/O backend diagnostics for the current process
/// (<c>zvec_get_io_backend_*</c>).
/// </summary>
/// <remarks>
/// The native library selects the backend once per process: io_uring → libaio → pread on Linux,
/// pread on macOS ARM64, overlapped I/O (IOCP) on Windows. <see cref="BackendName"/> and
/// <see cref="Description"/> are copied from thread-local native strings at call time and are safe
/// to retain.
/// </remarks>
public sealed class ZVecIoBackendInfo
{
    /// <summary>Backend type code selected by native.</summary>
    public required ZVecIoBackendType BackendType { get; init; }

    /// <summary>
    /// Short backend name (<c>io_uring</c>, <c>libaio</c>, <c>pread</c>,
    /// <c>windows_overlapped</c>, or <c>unknown</c>).
    /// </summary>
    public required string BackendName { get; init; }

    /// <summary>Human-readable description of the selected backend.</summary>
    public required string Description { get; init; }
}
