using System.Runtime.InteropServices;

namespace ZVec.NET.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct ZVecString
{
    public IntPtr Str;
    public nuint Len;
}

[StructLayout(LayoutKind.Sequential)]
internal struct ZVecFloatArray
{
    public IntPtr Data;
    public nuint Len;
}

[StructLayout(LayoutKind.Sequential)]
internal struct ZVecByteArray
{
    public IntPtr Data;
    public nuint Len;
}

[StructLayout(LayoutKind.Explicit)]
internal struct ZVecFieldValue
{
    [FieldOffset(0)] public bool BoolValue;
    [FieldOffset(0)] public int Int32Value;
    [FieldOffset(0)] public long Int64Value;
    [FieldOffset(0)] public uint Uint32Value;
    [FieldOffset(0)] public ulong Uint64Value;
    [FieldOffset(0)] public float FloatValue;
    [FieldOffset(0)] public double DoubleValue;
    [FieldOffset(0)] public ZVecString StringValue;
    [FieldOffset(0)] public ZVecFloatArray VectorValue;
    [FieldOffset(0)] public ZVecByteArray BinaryValue;
}

[StructLayout(LayoutKind.Sequential)]
internal struct ZVecWriteResultNative
{
    public int Code;
    public IntPtr Message;
}

/// <summary>
/// One native group of vector-search results (<c>zvec_group_result_t</c>).
/// </summary>
/// <remarks>
/// All members are owned by the result array. Release the whole array with
/// <c>zvec_group_results_free</c>; never free <see cref="Docs"/> (or individual documents)
/// separately.
/// </remarks>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeGroupResult
{
    /// <summary><c>char*</c> string representation of the grouping value.</summary>
    public IntPtr GroupByValue;

    /// <summary><c>zvec_doc_t**</c> documents ordered by vector similarity.</summary>
    public IntPtr Docs;

    /// <summary>Number of documents in this group.</summary>
    public nuint DocCount;
}

/// <summary>
/// IVF PQ configuration (<c>zvec_pq_quantizer_params_t</c>).
/// </summary>
/// <remarks>
/// Native layout is <c>int num_chunk; int num_bits; bool enable_rotate; bool fast_scan;
/// uint32_t opq_iter; uint32_t opq_pq_iter;</c>. C <c>bool</c> is one byte, so the two flags are
/// modelled as <see cref="byte"/> to stay blittable and AOT-safe.
/// </remarks>
[StructLayout(LayoutKind.Sequential)]
internal struct NativePqQuantizerParams
{
    /// <summary>Number of PQ chunks (native <c>int num_chunk</c>).</summary>
    public int NumChunk;

    /// <summary>Bits per chunk — 4 or 8 (native <c>int num_bits</c>).</summary>
    public int NumBits;

    /// <summary>Learned OPQ rotation flag (native <c>bool enable_rotate</c>; 0/1).</summary>
    public byte EnableRotate;

    /// <summary>FastScan flag (native <c>bool fast_scan</c>; 0/1). Requires 4-bit.</summary>
    public byte FastScan;

    /// <summary>OPQ training iterations (native <c>uint32_t opq_iter</c>).</summary>
    public uint OpqIter;

    /// <summary>Per-chunk PQ training iterations (native <c>uint32_t opq_pq_iter</c>).</summary>
    public uint OpqPqIter;
}

