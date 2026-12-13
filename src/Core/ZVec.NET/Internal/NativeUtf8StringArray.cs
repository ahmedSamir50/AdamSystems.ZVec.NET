using System.Runtime.InteropServices;

namespace ZVec.NET.Internal;

/// <summary>
/// Owns pinned UTF-8 buffers backing a native <c>const char**</c> array for the duration of one
/// P/Invoke call. Dispose immediately after the call returns.
/// </summary>
internal sealed class NativeUtf8StringArray : IDisposable
{
    private readonly List<GCHandle> _handles = [];
    private readonly nint[] _ptrs;
    private bool _disposed;

    public NativeUtf8StringArray(IReadOnlyList<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        _ptrs = new nint[values.Count];
        for (int i = 0; i < values.Count; i++)
        {
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(values[i] + "\0");
            var bytesHandle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            _handles.Add(bytesHandle);
            _ptrs[i] = bytesHandle.AddrOfPinnedObject();
        }

        if (_ptrs.Length > 0)
        {
            // Pin the pointer array itself so the native side sees a stable nint**.
            var arrayHandle = GCHandle.Alloc(_ptrs, GCHandleType.Pinned);
            _handles.Add(arrayHandle);
        }
        else
        {
            // Native surfaces that distinguish "all fields" (null) from "0 scalar fields"
            // (non-null array + count 0) require a non-null pointer even for an empty projection.
            var emptyHandle = GCHandle.Alloc(new nint[1], GCHandleType.Pinned);
            _handles.Add(emptyHandle);
        }
    }

    /// <summary>
    /// Pointer to the <c>nint[]</c> of UTF-8 pointers. Never <see cref="IntPtr.Zero"/>; when
    /// <see cref="Count"/> is 0 it points at a one-element dummy array.
    /// </summary>
    public nint Pointer => _handles[^1].AddrOfPinnedObject();

    /// <summary>Number of strings.</summary>
    public nuint Count => (nuint)_ptrs.Length;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        foreach (var handle in _handles)
        {
            if (handle.IsAllocated)
                handle.Free();
        }

        _handles.Clear();
    }
}
