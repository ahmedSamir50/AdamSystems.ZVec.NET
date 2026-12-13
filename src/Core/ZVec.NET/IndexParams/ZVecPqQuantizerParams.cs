namespace ZVec.NET;

/// <summary>
/// IVF Product Quantization (PQ4 / PQ8) parameters
/// (<c>zvec_pq_quantizer_params_t</c>).
/// </summary>
/// <remarks>
/// <para>
/// <b>IVF-only in 0.9.0.</b> Set <see cref="ZVecIvfIndexParam.QuantizeType"/> to
/// <see cref="ZVecQuantizeType.Pq"/> and assign this object to
/// <see cref="ZVecIvfIndexParam.PqParams"/>. HNSW-PQ is not exposed by the zvec <c>v0.9.0</c> C API;
/// Flat/Vamana/DiskANN reject PQ with <see cref="ArgumentException"/>.
/// </para>
/// <para>
/// <b>Native sequence:</b> the SDK calls <c>set_metric_type</c> → <c>set_quantize_type(PQ)</c> →
/// <c>set_quantizer_pq</c>. <c>set_quantizer_pq</c> replaces the whole quantizer struct but does not
/// set the quantize type, so <see cref="ZVecQuantizeType.Pq"/> is still required on the index.
/// </para>
/// <para>
/// <b>Validation:</b> <see cref="NumChunk"/> must be positive; <see cref="NumBits"/> must be 4 or 8;
/// <see cref="FastScan"/> requires 4-bit. Dimension divisibility by <see cref="NumChunk"/> is
/// enforced only for 4-bit PQ (PQ8 distributes the remainder across leading chunks). Native schema
/// validation additionally requires <see cref="NumChunk"/> ≤ the vector dimension and
/// <c>VECTOR_FP32</c> data; those two limits surface as native <c>InvalidArgument</c>.
/// </para>
/// </remarks>
public sealed class ZVecPqQuantizerParams
{
    /// <summary>Number of PQ chunks (sub-vectors). Must be positive. Default is 8.</summary>
    public int NumChunk { get; init; } = ZVecDefaults.Pq.NumChunk;

    /// <summary>Bits per chunk — 4 or 8. Default is 8.</summary>
    public int NumBits { get; init; } = ZVecDefaults.Pq.NumBits;

    /// <summary>
    /// Learned OPQ rotation. Default is false. When the IVF index sets
    /// <see cref="ZVecIvfIndexParam.EnableRotate"/> = true this must also be true.
    /// </summary>
    public bool EnableRotate { get; init; } = ZVecDefaults.Pq.EnableRotate;

    /// <summary>FastScan mode (PQ4 only). Requires <see cref="NumBits"/> = 4. Default is false.</summary>
    public bool FastScan { get; init; } = ZVecDefaults.Pq.FastScan;

    /// <summary>OPQ training iterations. Default is 5.</summary>
    public int OpqIter { get; init; } = ZVecDefaults.Pq.OpqIter;

    /// <summary>Per-chunk PQ training iterations. Default is 4.</summary>
    public int OpqPqIter { get; init; } = ZVecDefaults.Pq.OpqPqIter;
}
