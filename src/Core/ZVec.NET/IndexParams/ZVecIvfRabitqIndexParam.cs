namespace ZVec.NET;

/// <summary>
/// IVF + RaBitQ index parameters. Maps to <c>IndexType::IVF_RABITQ = 7</c> in <c>type.h</c>.
/// </summary>
/// <remarks>
/// Supported on Windows x64, Linux/macOS x64 and ARM64, and Android/iOS ARM64 via the official
/// C API (<c>zvec_index_params_create(IVF_RABITQ)</c>). Windows ARM64, Android/iOS x64, and
/// 32-bit platforms ship stub libraries and are rejected with
/// <see cref="PlatformNotSupportedException"/>.
/// </remarks>
public sealed class ZVecIvfRabitqIndexParam : ZVecIndexParam
{
    /// <summary>Distance metric type. Default is L2.</summary>
    public ZVecMetricType MetricType { get; init; } = ZVecDefaults.IvfRabitq.MetricType;

    /// <summary>Number of cluster lists (nlist). Default follows upstream IVF-RaBitQ.</summary>
    public int Nlist { get; init; } = ZVecDefaults.IvfRabitq.Nlist;

    /// <summary>Total bits for RaBitQ quantization. Default is 7.</summary>
    public int TotalBits { get; init; } = ZVecDefaults.IvfRabitq.TotalBits;

    /// <summary>Sample count for training; 0 means use all vectors.</summary>
    public int SampleCount { get; init; } = ZVecDefaults.IvfRabitq.SampleCount;
}
