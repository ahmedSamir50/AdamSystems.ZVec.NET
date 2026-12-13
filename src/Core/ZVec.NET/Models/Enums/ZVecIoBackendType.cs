namespace ZVec.NET;

/// <summary>
/// DiskANN I/O backend selected by the native library
/// (<c>zvec_io_backend_type_t</c> / <c>ZVEC_IO_BACKEND_TYPE_*</c>).
/// </summary>
/// <remarks>
/// Linux selects the first usable backend in this order: io_uring, libaio, then synchronous pread.
/// macOS ARM64 uses synchronous pread. Windows uses unbuffered overlapped I/O with a per-context
/// completion port.
/// </remarks>
public enum ZVecIoBackendType
{
    /// <summary>Synchronous <c>pread()</c>; no async I/O.</summary>
    Pread = 0,

    /// <summary>libaio loaded at runtime via <c>dlopen()</c>.</summary>
    Libaio = 1,

    /// <summary>io_uring via raw Linux kernel syscalls (zero dependency).</summary>
    IoUring = 2,

    /// <summary>Windows overlapped I/O using a per-context IOCP.</summary>
    WindowsOverlapped = 3
}
