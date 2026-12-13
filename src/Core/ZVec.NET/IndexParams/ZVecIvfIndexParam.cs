namespace ZVec.NET;

/// <summary>IVF (Inverted File) index parameters.</summary>
/// <remarks>
/// <para>
/// <b>0.9.0 defaults:</b> <see cref="Nlist"/> = 1024, <see cref="NIters"/> = 10,
/// <see cref="UseSoar"/> = false, <see cref="Nprobe"/> = 10. The upgrade from 0.8.x changes the
/// effective native build from 256 lists / 0 iterations to 1024 lists / 10 iterations.
/// </para>
/// <para>
/// <see cref="Nlist"/> is the canonical value passed to
/// <c>zvec_index_params_set_ivf_params</c>. <see cref="CentroidsNum"/> is an obsolete alias that
/// reads and writes the same backing field.
/// </para>
/// </remarks>
public sealed class ZVecIvfIndexParam : ZVecIndexParam
{
    private int _nlist = ZVecDefaults.Ivf.Nlist;

    /// <summary>Distance metric type. Default is L2.</summary>
    public ZVecMetricType MetricType { get; init; } = ZVecDefaults.Ivf.MetricType;

    /// <summary>Number of cluster lists to build (native <c>n_list</c>). Default is 1024.</summary>
    public int Nlist
    {
        get => _nlist;
        init => _nlist = value;
    }

    /// <summary>
    /// Obsolete alias for <see cref="Nlist"/>; forwards to the same backing field.
    /// </summary>
    [Obsolete("Use Nlist instead.")]
    public int CentroidsNum
    {
        get => _nlist;
        init => _nlist = value;
    }

    /// <summary>Number of clusters to probe during query time. Default is 10.</summary>
    public int Nprobe { get; init; } = ZVecDefaults.Ivf.Nprobe;

    /// <summary>Number of k-means training iterations (native <c>n_iters</c>). Default is 10.</summary>
    public int NIters { get; init; } = ZVecDefaults.Ivf.NIters;

    /// <summary>Whether to use SOAR (spilling) build mode (native <c>use_soar</c>). Default is false.</summary>
    public bool UseSoar { get; init; } = ZVecDefaults.Ivf.UseSoar;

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
    /// uses <see cref="ZVecDefaults.Pq"/> defaults (8 chunks, 8 bits, OPQ off) with
    /// <c>EnableRotate</c> inherited from <see cref="EnableRotate"/>.
    /// </para>
    /// <para>
    /// <b>IVF-only:</b> PQ is rejected on HNSW/Flat/Vamana/DiskANN index parameters in 0.9.0;
    /// HNSW-PQ is not exposed by the zvec <c>v0.9.0</c> C API.
    /// </para>
    /// </remarks>
    public ZVecPqQuantizerParams? PqParams { get; init; }
}
