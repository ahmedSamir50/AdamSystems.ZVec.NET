namespace ZVec.NET;

/// <summary>Maps to <c>zvec::QuantizeType</c> in <c>type.h</c>.</summary>
/// <remarks>
/// <see cref="UniformUint7"/>, <see cref="UniformUint8"/>, <see cref="UniformUint4"/>, and
/// <see cref="Pq"/> are <c>type.h</c> values (5–8). They are not <c>c_api.h</c> macros, but
/// <c>zvec_index_params_set_quantize_type</c> casts the integer straight through, so these values
/// are accepted by the native library.
/// </remarks>
public enum ZVecQuantizeType
{
    Undefined = 0,
    Fp16 = 1,
    Int8 = 2,
    Int4 = 3,
    /// <summary>Defined in <c>type.h</c>; missing from <c>c_api.h</c> macros — value is 4.</summary>
    Rabitq = 4,

    /// <summary>Uniform UINT7 quantization (<c>type.h</c> value 5).</summary>
    UniformUint7 = 5,

    /// <summary>Uniform UINT8 quantization (<c>type.h</c> value 6).</summary>
    UniformUint8 = 6,

    /// <summary>Uniform UINT4 quantization (<c>type.h</c> value 7).</summary>
    UniformUint4 = 7,

    /// <summary>
    /// Product Quantization (<c>ZVEC_QUANTIZE_TYPE_PQ = 8</c>).
    /// </summary>
    /// <remarks>
    /// IVF-only in <c>0.9.0</c>: <see cref="ZVecIvfIndexParam.PqParams"/> is the only supported
    /// carrier. Setting <see cref="Pq"/> on HNSW, Flat, Vamana, or DiskANN index parameters throws
    /// <see cref="ArgumentException"/>; HNSW-PQ is not exposed by the <c>v0.9.0</c> C API.
    /// </remarks>
    Pq = 8
}
