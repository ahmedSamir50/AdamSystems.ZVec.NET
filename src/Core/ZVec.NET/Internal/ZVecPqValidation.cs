using System.Globalization;

namespace ZVec.NET.Internal;

/// <summary>
/// Deterministic managed validation for IVF Product Quantization
/// (<see cref="ZVecQuantizeType.Pq"/>, <see cref="ZVecPqQuantizerParams"/>).
/// </summary>
/// <remarks>
/// Rules mirror the zvec <c>v0.9.0</c> native <c>QuantizerParam::validate()</c> and the
/// <c>zvec_index_params_set_quantizer_pq</c> contract. They run before any native call so failures
/// are <see cref="ArgumentException"/> rather than native error codes.
/// </remarks>
internal static class ZVecPqValidation
{
    /// <summary>
    /// Rejects <see cref="ZVecQuantizeType.Pq"/> on non-IVF index parameters (HNSW/Flat/Vamana/DiskANN).
    /// </summary>
    public static void ThrowIfPqOnNonIvf(ZVecIndexParam param)
    {
        ArgumentNullException.ThrowIfNull(param);

        if (param is ZVecHnswIndexParam { QuantizeType: ZVecQuantizeType.Pq }
            or ZVecFlatIndexParam { QuantizeType: ZVecQuantizeType.Pq }
            or ZVecVamanaIndexParam { QuantizeType: ZVecQuantizeType.Pq }
            or ZVecDiskAnnIndexParam { QuantizeType: ZVecQuantizeType.Pq })
        {
            throw new ArgumentException(ZVecDefaults.Errors.PqOnlyOnIvf, nameof(param));
        }
    }

    /// <summary>
    /// Resolves the effective PQ configuration for an IVF index, enforcing the
    /// PqParams/QuantizeType/rotation rules. Returns <c>null</c> when PQ is not configured.
    /// </summary>
    public static ZVecPqQuantizerParams? Resolve(ZVecIvfIndexParam ivf)
    {
        ArgumentNullException.ThrowIfNull(ivf);

        if (ivf.PqParams is null)
        {
            // Rule 2: PQ without explicit params uses defaults; rotation follows the index flag.
            return ivf.QuantizeType == ZVecQuantizeType.Pq
                ? new ZVecPqQuantizerParams { EnableRotate = ivf.EnableRotate }
                : null;
        }

        // Rule 1: PqParams without PQ quantize type is a configuration error.
        if (ivf.QuantizeType != ZVecQuantizeType.Pq)
        {
            throw new ArgumentException(
                ZVecDefaults.Errors.PqParamsRequirePqQuantizeType,
                nameof(ivf.PqParams));
        }

        // Rule 3: index rotation cannot be silently dropped.
        if (ivf.EnableRotate && !ivf.PqParams.EnableRotate)
        {
            throw new ArgumentException(
                ZVecDefaults.Errors.PqRotateConflict,
                nameof(ivf.PqParams));
        }

        ValidateShape(ivf.PqParams);
        return ivf.PqParams;
    }

    /// <summary>Validates NumChunk/NumBits/FastScan for the given PQ configuration.</summary>
    public static void ValidateShape(ZVecPqQuantizerParams pq)
    {
        ArgumentNullException.ThrowIfNull(pq);

        if (pq.NumChunk <= 0)
            throw new ArgumentException(ZVecDefaults.Errors.PqNumChunkMustBePositive, nameof(pq));

        if (pq.NumBits is not (4 or 8))
            throw new ArgumentException(ZVecDefaults.Errors.PqNumBitsInvalid, nameof(pq));

        if (pq.FastScan && pq.NumBits != 4)
            throw new ArgumentException(ZVecDefaults.Errors.PqFastScanRequires4Bits, nameof(pq));
    }

    /// <summary>
    /// Validates PQ4 dimension divisibility when <paramref name="indexParam"/> is IVF with PQ.
    /// PQ8 accepts any positive NumChunk (remainder distributed across leading chunks).
    /// </summary>
    public static void ValidateForDimension(int dimension, ZVecIndexParam? indexParam)
    {
        if (indexParam is not ZVecIvfIndexParam ivf)
            return;

        var pq = Resolve(ivf);
        if (pq is null || pq.NumBits != 4)
            return;

        if (dimension % pq.NumChunk != 0)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    ZVecDefaults.Errors.PqDimensionNotDivisible,
                    dimension,
                    pq.NumChunk),
                nameof(dimension));
        }
    }
}
