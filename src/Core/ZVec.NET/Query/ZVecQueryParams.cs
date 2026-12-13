namespace ZVec.NET;

/// <summary>Index-specific search parameters (ef_search, nprobe, etc.). Subclass per index family.</summary>
/// <remarks>
/// Maps to typed <c>zvec_query_params_*</c> create/set APIs. Upstream removed
/// <c>QueryParams::set_type()</c>; ZVec.NET never P/Invokes a type setter.
/// </remarks>
public abstract class ZVecQueryParams
{
}

/// <summary>HNSW index search parameters.</summary>
public sealed class ZVecHnswQueryParams : ZVecQueryParams
{
    /// <summary>Size of search candidate list during query execution. Larger increases recall but reduces performance.</summary>
    public int? EfSearch { get; init; }

    /// <summary>Optional search radius. When set, results outside the radius are excluded.</summary>
    public float? Radius { get; init; }

    /// <summary>When true, use linear (brute-force) search instead of the HNSW graph.</summary>
    public bool? IsLinear { get; init; }

    /// <summary>When true, apply the index refiner during search.</summary>
    public bool? IsUsingRefiner { get; init; }
}

/// <summary>IVF index search parameters.</summary>
/// <remarks>
/// <see cref="Radius"/> and <see cref="IsLinear"/> map to
/// <c>zvec_query_params_ivf_set_radius</c> / <c>zvec_query_params_ivf_set_is_linear</c> (the C
/// constructor does not take them). <see cref="ScaleFactor"/> is applied after create via
/// <c>zvec_query_params_ivf_set_scale_factor</c>.
/// </remarks>
public sealed class ZVecIvfQueryParams : ZVecQueryParams
{
    /// <summary>Number of cluster lists to probe during search.</summary>
    public int? Nprobe { get; init; }

    /// <summary>Optional search radius.</summary>
    public float? Radius { get; init; }

    /// <summary>When true, use linear search within probed lists.</summary>
    public bool? IsLinear { get; init; }

    /// <summary>When true, apply the index refiner during search.</summary>
    public bool? IsUsingRefiner { get; init; }

    /// <summary>Scale factor passed to native IVF query params. Default is <see cref="ZVecDefaults.Query.IvfScaleFactor"/>.</summary>
    public float? ScaleFactor { get; init; }
}

/// <summary>IVF + RaBitQ index search parameters.</summary>
public sealed class ZVecIvfRabitqQueryParams : ZVecQueryParams
{
    /// <summary>Number of cluster lists to probe during search.</summary>
    public int? Nprobe { get; init; }

    /// <summary>Optional search radius.</summary>
    public float? Radius { get; init; }

    /// <summary>When true, use linear search within probed lists.</summary>
    public bool? IsLinear { get; init; }

    /// <summary>When true, apply the index refiner during search.</summary>
    public bool? IsUsingRefiner { get; init; }

    /// <summary>Scale factor for IVF-RaBitQ query params. Default is <see cref="ZVecDefaults.Query.IvfRabitqScaleFactor"/>.</summary>
    public float? ScaleFactor { get; init; }
}

/// <summary>Flat (brute-force) index search parameters.</summary>
public sealed class ZVecFlatQueryParams : ZVecQueryParams
{
    /// <summary>Optional search radius.</summary>
    public float? Radius { get; init; }

    /// <summary>When true, force linear search mode.</summary>
    public bool? IsLinear { get; init; }

    /// <summary>When true, apply the index refiner during search.</summary>
    public bool? IsUsingRefiner { get; init; }

    /// <summary>Scale factor for Flat query params. Default is <see cref="ZVecDefaults.Query.FlatScaleFactor"/>.</summary>
    public float? ScaleFactor { get; init; }
}

/// <summary>Vamana index search parameters.</summary>
public sealed class ZVecVamanaQueryParams : ZVecQueryParams
{
    /// <summary>Search-time candidate list size (ef_search).</summary>
    public int? EfSearch { get; init; }

    /// <summary>Optional search radius.</summary>
    public float? Radius { get; init; }

    /// <summary>When true, use linear search.</summary>
    public bool? IsLinear { get; init; }

    /// <summary>When true, apply the index refiner during search.</summary>
    public bool? IsUsingRefiner { get; init; }
}

/// <summary>DiskANN index search parameters.</summary>
/// <remarks>
/// <para>
/// Supported on every 64-bit Windows, Linux, macOS, Android, and iOS target (x64 or ARM64).
/// </para>
/// <para>
/// <see cref="ListSize"/>, <see cref="Radius"/>, <see cref="IsLinear"/>, and
/// <see cref="IsUsingRefiner"/> are exported by the zvec <c>v0.9.0</c> C API and are bound here.
/// <c>DiskAnnQueryParam.scale_factor</c> is <b>C++/Python-only</b> and is not exported by the
/// <c>v0.9.0</c> C API, so it is intentionally absent.
/// </para>
/// </remarks>
public sealed class ZVecDiskAnnQueryParams : ZVecQueryParams
{
    /// <summary>Search frontier / list size. Default is <see cref="ZVecDefaults.Query.DiskAnnListSize"/>.</summary>
    public int? ListSize { get; init; }

    /// <summary>Optional search radius.</summary>
    public float? Radius { get; init; }

    /// <summary>When true, use linear search.</summary>
    public bool? IsLinear { get; init; }

    /// <summary>When true, apply the index refiner during search.</summary>
    public bool? IsUsingRefiner { get; init; }
}
