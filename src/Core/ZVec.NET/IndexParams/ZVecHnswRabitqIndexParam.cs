namespace ZVec.NET;

/// <summary>
/// HNSW + RaBitQ. Maps to <c>IndexType::HNSW_RABITQ = 4</c> in <c>type.h</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Intentional divergence from zvec <c>v0.9.0</c>:</b> this SDK keeps <c>M = 16</c> and
/// <c>EfConstruction = 200</c> (upstream <c>constants.h</c> uses 50 / 500) for a lighter
/// memory/build footprint on embedded, edge, and .NET hosts. Set <see cref="M"/> and
/// <see cref="EfConstruction"/> explicitly for upstream-equivalent builds.
/// </para>
/// <para>
/// <b>Platform requirement:</b> native zvec <c>v0.9.0</c> builds RaBitQ for Windows x64,
/// Linux/macOS x64 and ARM64, and Android/iOS ARM64 only. Windows ARM64, Android/iOS x64, and
/// 32-bit platforms ship stub libraries.
/// </para>
/// <para>
/// The SDK throws <see cref="PlatformNotSupportedException"/> on unsupported OS/architecture
/// combinations before calling native APIs.
/// </para>
/// <para>
/// <b>C API gap:</b> official <c>zvec_index_params_create</c> does not construct
/// <c>HnswRabitqIndexParams</c> (no <c>HNSW_RABITQ</c> case), and there are no
/// <c>set_hnsw_rabitq_*</c> exports. Creating this index type via the managed SDK throws
/// <see cref="NotSupportedException"/> until upstream fixes the C API. Python uses the C++ binding path.
/// </para>
/// </remarks>
public sealed class ZVecHnswRabitqIndexParam : ZVecIndexParam
{
    /// <summary>Distance metric type. Default is Cosine.</summary>
    public ZVecMetricType MetricType { get; init; } = ZVecDefaults.HnswRabitq.MetricType;

    /// <summary>Number of bi-directional links (M) connected to each new element. Default is 16 (upstream 50).</summary>
    public int M { get; init; } = ZVecDefaults.HnswRabitq.M;

    /// <summary>Size of search list during construction. Default is 200 (upstream 500).</summary>
    public int EfConstruction { get; init; } = ZVecDefaults.HnswRabitq.EfConstruction;

    /// <summary>Total bits for RaBitQ quantization. Default is 7.</summary>
    public int TotalBits { get; init; } = ZVecDefaults.HnswRabitq.TotalBits;

    /// <summary>Number of cluster groups for quantization lookup. Default is 16.</summary>
    public int NumClusters { get; init; } = ZVecDefaults.HnswRabitq.NumClusters;

    /// <summary>Number of samples to extract during cluster training. 0 = auto. Default is 0.</summary>
    public int SampleCount { get; init; } = ZVecDefaults.HnswRabitq.SampleCount;
}
