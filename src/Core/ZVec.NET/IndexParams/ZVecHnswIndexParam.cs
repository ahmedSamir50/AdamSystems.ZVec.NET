namespace ZVec.NET;

/// <summary>HNSW index parameters. Maps to <c>zvec_index_params_hnsw_*</c>.</summary>
/// <remarks>
/// <b>Intentional divergence from zvec <c>v0.9.0</c>:</b> this SDK keeps <c>M = 16</c> and
/// <c>EfConstruction = 200</c> (upstream <c>constants.h</c> uses 50 / 500) for a lighter
/// memory/build footprint on embedded, edge, and .NET hosts. Query <c>EfSearch = 300</c> matches
/// upstream. Set <see cref="M"/> and <see cref="EfConstruction"/> explicitly for
/// upstream-equivalent builds.
/// </remarks>
public sealed class ZVecHnswIndexParam : ZVecIndexParam
{
    /// <summary>Distance metric type. Default is Cosine.</summary>
    public ZVecMetricType MetricType { get; init; } = ZVecDefaults.Hnsw.MetricType;

    /// <summary>Number of bi-directional links (M) connected to each new element. Default is 16 (upstream 50).</summary>
    public int M { get; init; } = ZVecDefaults.Hnsw.M;

    /// <summary>Size of search list during construction. Bigger is more accurate but slower. Default is 200 (upstream 500).</summary>
    public int EfConstruction { get; init; } = ZVecDefaults.Hnsw.EfConstruction;

    /// <summary>Compression quantization type. Default is Undefined.</summary>
    public ZVecQuantizeType QuantizeType { get; init; } = ZVecDefaults.Hnsw.QuantizeType;

    /// <summary>
    /// When true and <see cref="QuantizeType"/> is Int8 or Int4, apply random rotation before quantization
    /// to reduce error (upstream <c>zvec_index_params_set_quantizer_enable_rotate</c>).
    /// </summary>
    public bool EnableRotate { get; init; } = ZVecDefaults.Quantizer.EnableRotate;
}
