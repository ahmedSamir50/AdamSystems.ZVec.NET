using System.Reflection;
using FluentAssertions;

namespace ZVec.NET.Tests.Unit.IndexParams;

/// <summary>
/// G4-01/G4-02/G4-03: literal 0.9.0 default alignment with zvec <c>v0.9.0</c> <c>constants.h</c>,
/// the intentional HNSW divergence, and the IVF <c>Nlist</c>/<c>CentroidsNum</c> alias.
/// These assertions use literals on purpose (not <c>ZVecDefaults.X.Should().Be(ZVecDefaults.X)</c>).
/// </summary>
public class ZVecDefaultsAlignmentTests
{
    [Fact]
    public void Ivf_Defaults_Match_V090_Constants()
    {
        ZVecDefaults.Ivf.MetricType.Should().Be(ZVecMetricType.L2);
        ZVecDefaults.Ivf.Nlist.Should().Be(1024, "zvec v0.9.0 kDefaultIvfNumLists = 1024");
        ZVecDefaults.Ivf.Nprobe.Should().Be(10, "zvec v0.9.0 kDefaultIvfNumProbes = 10");
        ZVecDefaults.Ivf.NIters.Should().Be(10, "zvec v0.9.0 kDefaultIvfNumIterations = 10");
        ZVecDefaults.Ivf.UseSoar.Should().BeFalse("SOAR remains opt-in");
        ZVecDefaults.Ivf.QuantizeType.Should().Be(ZVecQuantizeType.Undefined);

        // Query defaults follow the IVF index default.
        ZVecDefaults.Query.IvfNprobe.Should().Be(10);
        ZVecDefaults.Query.IvfScaleFactor.Should().Be(10.0f);
    }

    [Fact]
    public void Invert_EnableRangeOptimization_Defaults_On()
    {
        ZVecDefaults.Invert.EnableRangeOptimization.Should().BeTrue(
            "zvec v0.9.0 enables cached scalar range bitmaps by default");
        ZVecDefaults.Invert.EnableExtendedWildcard.Should().BeFalse();
        new ZVecInvertIndexParam().EnableRangeOptimization.Should().BeTrue();
    }

    [Fact]
    public void Vamana_TwoPassBuild_Defaults_On()
    {
        ZVecDefaults.Vamana.TwoPassBuild.Should().BeTrue(
            "zvec v0.9.0 kDefaultVamanaTwoPassBuild = true");
        new ZVecVamanaIndexParam().TwoPassBuild.Should().BeTrue();

        // Explicit override must still win.
        new ZVecVamanaIndexParam { TwoPassBuild = false }.TwoPassBuild.Should().BeFalse();
    }

    [Fact]
    public void Pq_Defaults_Match_QuantizerParam()
    {
        ZVecDefaults.Pq.NumChunk.Should().Be(8);
        ZVecDefaults.Pq.NumBits.Should().Be(8);
        ZVecDefaults.Pq.EnableRotate.Should().BeFalse();
        ZVecDefaults.Pq.FastScan.Should().BeFalse();
        ZVecDefaults.Pq.OpqIter.Should().Be(5);
        ZVecDefaults.Pq.OpqPqIter.Should().Be(4);
    }

    [Fact]
    public void ZVecPqQuantizerParams_Uses_PqDefaults()
    {
        var pq = new ZVecPqQuantizerParams();
        pq.NumChunk.Should().Be(8);
        pq.NumBits.Should().Be(8);
        pq.EnableRotate.Should().BeFalse();
        pq.FastScan.Should().BeFalse();
        pq.OpqIter.Should().Be(5);
        pq.OpqPqIter.Should().Be(4);

        var custom = new ZVecPqQuantizerParams
        {
            NumChunk = 16,
            NumBits = 4,
            EnableRotate = true,
            FastScan = true,
            OpqIter = 9,
            OpqPqIter = 2
        };
        custom.NumChunk.Should().Be(16);
        custom.NumBits.Should().Be(4);
        custom.EnableRotate.Should().BeTrue();
        custom.FastScan.Should().BeTrue();
        custom.OpqIter.Should().Be(9);
        custom.OpqPqIter.Should().Be(2);
    }

    [Fact]
    public void Hnsw_And_HnswRabitq_Keep_Intentional_16_200_Divergence()
    {
        // Intentional divergence from upstream 50/500; documented in code, README, and CHANGELOG.
        ZVecDefaults.Hnsw.M.Should().Be(16);
        ZVecDefaults.Hnsw.EfConstruction.Should().Be(200);
        ZVecDefaults.HnswRabitq.M.Should().Be(16);
        ZVecDefaults.HnswRabitq.EfConstruction.Should().Be(200);

        // Query ef_search matches upstream.
        ZVecDefaults.Query.HnswEfSearch.Should().Be(300);

        var hnsw = new ZVecHnswIndexParam();
        hnsw.M.Should().Be(16);
        hnsw.EfConstruction.Should().Be(200);

        var rabitq = new ZVecHnswRabitqIndexParam();
        rabitq.M.Should().Be(16);
        rabitq.EfConstruction.Should().Be(200);

        // Explicit override for upstream-equivalent builds.
        new ZVecHnswIndexParam { M = 50, EfConstruction = 500 }.M.Should().Be(50);
        new ZVecHnswRabitqIndexParam { M = 50, EfConstruction = 500 }.EfConstruction.Should().Be(500);
    }

    [Fact]
    public void Ivf_CentroidsNum_Is_Obsolete_Alias_Of_Nlist()
    {
        const string expectedMessage = "Use Nlist instead.";

        var defaultsField = typeof(ZVecDefaults.Ivf).GetField(
            "CentroidsNum", BindingFlags.Public | BindingFlags.Static);
        defaultsField.Should().NotBeNull();
        var defaultsObsolete = defaultsField!.GetCustomAttribute<ObsoleteAttribute>();
        defaultsObsolete.Should().NotBeNull();
        defaultsObsolete!.Message.Should().Be(expectedMessage);

        var property = typeof(ZVecIvfIndexParam).GetProperty("CentroidsNum");
        property.Should().NotBeNull();
        var propertyObsolete = property!.GetCustomAttribute<ObsoleteAttribute>();
        propertyObsolete.Should().NotBeNull();
        propertyObsolete!.Message.Should().Be(expectedMessage);

#pragma warning disable CS0618 // Aliases asserted on purpose.
        ZVecDefaults.Ivf.CentroidsNum.Should().Be(1024);
        ZVecDefaults.Ivf.CentroidsNum.Should().Be(ZVecDefaults.Ivf.Nlist);
#pragma warning restore CS0618
    }

    [Fact]
    public void IvfIndexParam_Nlist_And_CentroidsNum_Share_One_Backing_Field()
    {
#pragma warning disable CS0618 // Aliases asserted on purpose.
        // Setting the alias updates Nlist.
        new ZVecIvfIndexParam { CentroidsNum = 777 }.Nlist.Should().Be(777);

        // Setting Nlist updates the alias.
        new ZVecIvfIndexParam { Nlist = 777 }.CentroidsNum.Should().Be(777);

        // Initializer order is source order; both write the same field, last wins.
        var lastWins = new ZVecIvfIndexParam { CentroidsNum = 300, Nlist = 700 };
        lastWins.Nlist.Should().Be(700);
        lastWins.CentroidsNum.Should().Be(700);

        var aliasLastWins = new ZVecIvfIndexParam { Nlist = 300, CentroidsNum = 700 };
        aliasLastWins.Nlist.Should().Be(700);
#pragma warning restore CS0618
    }
}
