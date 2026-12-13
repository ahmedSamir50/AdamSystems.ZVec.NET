namespace ZVec.NET;

/// <summary>IVF (Inverted File) index parameters.</summary>
public sealed class ZVecIvfIndexParam : ZVecIndexParam
{
    /// <summary>Distance metric type. Default is L2.</summary>
    public ZVecMetricType MetricType { get; init; } = ZVecDefaults.Ivf.MetricType;

    /// <summary>Number of centroids (clusters) to build. Default is 256.</summary>
    public int CentroidsNum { get; init; } = ZVecDefaults.Ivf.CentroidsNum;

    /// <summary>Alias for number of cluster lists. Default is 16.</summary>
    public int Nlist { get; init; } = ZVecDefaults.Ivf.Nlist;

    /// <summary>Number of cluster lists to probe during query time. Default is 8.</summary>
    public int Nprobe { get; init; } = ZVecDefaults.Ivf.Nprobe;

    /// <summary>Compression quantization type. Default is Undefined.</summary>
    public ZVecQuantizeType QuantizeType { get; init; } = ZVecDefaults.Ivf.QuantizeType;

    /// <summary>
    /// When true and <see cref="QuantizeType"/> is Int8 or Int4, apply random rotation before quantization.
    /// Not used for <see cref="ZVecQuantizeType.Pq"/> — configure OPQ on <see cref="PqParams"/> instead.
    /// </summary>
    public bool EnableRotate { get; init; } = ZVecDefaults.Quantizer.EnableRotate;

    /// <summary>
    /// Optional IVF Product Quantization (PQ4/PQ8 + FastScan + OPQ) configuration.
    /// Requires <see cref="QuantizeType"/> = <see cref="ZVecQuantizeType.Pq"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// When <c>null</c> and <see cref="QuantizeType"/> is <see cref="ZVecQuantizeType.Pq"/>, the SDK
    /// uses PQ8 defaults (8 chunks, 8 bits, OPQ off) with <c>EnableRotate</c> inherited from
    /// <see cref="EnableRotate"/>.
    /// </para>
    /// <para>
    /// <b>IVF-only:</b> PQ is rejected on HNSW/Flat/Vamana/DiskANN index parameters in 0.9.0;
    /// HNSW-PQ is not exposed by the zvec <c>v0.9.0</c> C API.
    /// </para>
    /// </remarks>
    public ZVecPqQuantizerParams? PqParams { get; init; }
}
