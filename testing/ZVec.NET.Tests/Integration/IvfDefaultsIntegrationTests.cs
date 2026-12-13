using FluentAssertions;
using ZVec.NET.Internal;
using ZVec.NET.Interop;

namespace ZVec.NET.Tests.Integration;

/// <summary>
/// G4T-02: real-native proof that 0.9.0 IVF defaults (1024 / 10 / false), the non-default
/// round-trip (777 / 3 / true), the <c>CentroidsNum</c> alias, and the changed Invert/Vamana/HNSW
/// defaults actually reach native index-param state. Also builds/queries a non-default IVF index.
/// </summary>
[Collection(nameof(NativeSessionCollection))]
public class IvfDefaultsIntegrationTests : IClassFixture<ZVecRealNativeFixture>, IDisposable
{
    private readonly ZVecRealNativeFixture _fixture;
    private readonly string _root;
    private readonly List<string> _paths = [];
    private IZvecFactory? _factory;

    public IvfDefaultsIntegrationTests(ZVecRealNativeFixture fixture)
    {
        _fixture = fixture;
        _root = Path.Combine(Path.GetTempPath(), $"zvec_ivf_defaults_{Guid.NewGuid():N}");
    }

    private IZvecFactory EnsureFactory()
    {
        _fixture.SkipIfNotAvailable();
        _factory ??= new ZVecFactory();
        _factory.Initialize();
        return _factory;
    }

    private static (int Nlist, int NIters, bool UseSoar) ReadIvf(nint handle)
    {
        var code = (ZVecErrorCode)NativeMethods.zvec_index_params_get_ivf_params(
            handle, out int nlist, out int niters, out bool useSoar);
        code.Should().Be(ZVecErrorCode.Ok);
        return (nlist, niters, useSoar);
    }

    [Fact]
    public void Ivf_Default_Params_Reach_Native()
    {
        EnsureFactory();
        using var builder = new NativeIndexParamBuilder(new ZVecIvfIndexParam());

        ReadIvf(builder.Handle).Should().Be((1024, 10, false));
    }

    [Fact]
    public void Ivf_NonDefault_Params_RoundTrip()
    {
        EnsureFactory();
        using var builder = new NativeIndexParamBuilder(new ZVecIvfIndexParam
        {
            Nlist = 777,
            NIters = 3,
            UseSoar = true
        });

        ReadIvf(builder.Handle).Should().Be((777, 3, true));
    }

    [Fact]
    public void CentroidsNum_Alias_Forwards_To_Native_Backing_Field()
    {
        EnsureFactory();
#pragma warning disable CS0618 // Alias forwarding is the behavior under test.
        var param = new ZVecIvfIndexParam { CentroidsNum = 512 };
        param.Nlist.Should().Be(512);
#pragma warning restore CS0618

        using var builder = new NativeIndexParamBuilder(param);
        ReadIvf(builder.Handle).Should().Be((512, 10, false));

        // Nlist (canonical) must also win when both are assigned in initializer order.
        using var canonical = new NativeIndexParamBuilder(new ZVecIvfIndexParam { Nlist = 999, NIters = 7 });
        ReadIvf(canonical.Handle).Should().Be((999, 7, false));
    }

    [Fact]
    public void Invert_Default_RangeOptimization_Reaches_Native()
    {
        EnsureFactory();
        using var builder = new NativeIndexParamBuilder(new ZVecInvertIndexParam());

        var code = (ZVecErrorCode)NativeMethods.zvec_index_params_get_invert_params(
            builder.Handle, out bool rangeOpt, out bool wildcard);
        code.Should().Be(ZVecErrorCode.Ok);
        rangeOpt.Should().BeTrue("the 0.9.0 default enables cached range bitmaps");
        wildcard.Should().BeFalse();

        using var off = new NativeIndexParamBuilder(new ZVecInvertIndexParam { EnableRangeOptimization = false });
        var offCode = (ZVecErrorCode)NativeMethods.zvec_index_params_get_invert_params(
            off.Handle, out bool offRange, out _);
        offCode.Should().Be(ZVecErrorCode.Ok);
        offRange.Should().BeFalse();
    }

    [Fact]
    public void Vamana_Default_TwoPassBuild_Reaches_Native()
    {
        EnsureFactory();
        using var builder = new NativeIndexParamBuilder(new ZVecVamanaIndexParam());
        NativeMethods.zvec_index_params_get_vamana_two_pass_build(builder.Handle).Should().BeTrue();

        using var off = new NativeIndexParamBuilder(new ZVecVamanaIndexParam { TwoPassBuild = false });
        NativeMethods.zvec_index_params_get_vamana_two_pass_build(off.Handle).Should().BeFalse();
    }

    [Fact]
    public void Hnsw_Default_M_And_EfConstruction_Reach_Native()
    {
        EnsureFactory();
        using var builder = new NativeIndexParamBuilder(new ZVecHnswIndexParam());
        NativeMethods.zvec_index_params_get_hnsw_m(builder.Handle).Should().Be(16);
        NativeMethods.zvec_index_params_get_hnsw_ef_construction(builder.Handle).Should().Be(200);

        using var upstream = new NativeIndexParamBuilder(
            new ZVecHnswIndexParam { M = 50, EfConstruction = 500 });
        NativeMethods.zvec_index_params_get_hnsw_m(upstream.Handle).Should().Be(50);
        NativeMethods.zvec_index_params_get_hnsw_ef_construction(upstream.Handle).Should().Be(500);
    }

    [Fact]
    public void Ivf_NonDefault_Build_Insert_Query_With_Default_Query_Nprobe()
    {
        var factory = EnsureFactory();
        var path = _root + "_e2e";
        _paths.Add(path);

        var schema = new ZVecCollectionSchema
        {
            Name = "ivf_defaults_e2e",
            Vectors =
            [
                new ZVecVectorSchema
                {
                    Name = "embedding",
                    DataType = ZVecDataType.VectorFp32,
                    Dimension = 4,
                    // Non-default NIters proves the builder forwards (Nlist, NIters, UseSoar).
                    IndexParam = new ZVecIvfIndexParam { Nlist = 16, NIters = 3, UseSoar = false }
                }
            ]
        };

        using var col = factory.CreateAndOpen(path, schema);
        var docs = new List<ZVecDoc>();
        for (var i = 0; i < 16; i++)
        {
            float[] vec = [i / 16f, (i + 1) / 16f, (i + 2) / 16f, (i + 3) / 16f];
            docs.Add(ZVecDoc.Create($"i{i}",
                denseVectors: new Dictionary<string, ReadOnlyMemory<float>> { ["embedding"] = vec }));
        }
        col.Insert(docs.ToArray()).IsSuccess.Should().BeTrue();

        // Default ZVecIvfQueryParams leaves Nprobe null -> ZVecDefaults.Query.IvfNprobe (10).
        var hits = col.Query(new ZVecQuery
        {
            FieldName = "embedding",
            Vector = new float[] { 0f, 1f / 16f, 2f / 16f, 3f / 16f },
            QueryParams = new ZVecIvfQueryParams()
        }, topk: 3, includeVector: false);

        hits.Should().NotBeEmpty("IVF built with nlist=16/n_iters=3 must answer queries with the default nprobe");
        hits.Should().OnlyContain(h => h.Id.StartsWith('i'));
    }

    public void Dispose()
    {
        _factory?.Shutdown();
        foreach (var p in _paths.Append(_root))
        {
            try
            {
                if (Directory.Exists(p))
                    Directory.Delete(p, recursive: true);
            }
            catch
            {
                // best-effort
            }
        }
    }
}
