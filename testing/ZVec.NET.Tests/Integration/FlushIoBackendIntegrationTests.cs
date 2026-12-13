using FluentAssertions;
using ZVec.NET.Internal;
using ZVec.NET.Interop;

namespace ZVec.NET.Tests.Integration;

/// <summary>
/// Real-native coverage for 0.9.0 durability (Flush), DiskANN I/O diagnostics, schema
/// max-doc-count persistence, and VECTOR_UINT8 schema metadata.
/// </summary>
[Collection(nameof(NativeSessionCollection))]
public class FlushIoBackendIntegrationTests : IClassFixture<ZVecRealNativeFixture>, IDisposable
{
    private readonly ZVecRealNativeFixture _fixture;
    private readonly string _root;
    private readonly List<string> _paths = [];
    private IZvecFactory? _factory;

    public FlushIoBackendIntegrationTests(ZVecRealNativeFixture fixture)
    {
        _fixture = fixture;
        _root = Path.Combine(Path.GetTempPath(), $"zvec_flush_io_{Guid.NewGuid():N}");
    }

    private IZvecFactory EnsureFactory()
    {
        _fixture.SkipIfNotAvailable();
        _factory ??= new ZVecFactory();
        _factory.Initialize();
        return _factory;
    }

    private static ZVecCollectionSchema Schema(int maxDocCount = ZVecDefaults.Collection.MaxDocCountPerSegment) => new()
    {
        Name = "flush_schema",
        MaxDocCountPerSegment = maxDocCount,
        Vectors =
        [
            new ZVecVectorSchema
            {
                Name = "embedding",
                DataType = ZVecDataType.VectorFp32,
                Dimension = 4,
                IndexParam = new ZVecFlatIndexParam()
            }
        ],
        Fields =
        [
            new ZVecFieldSchema { Name = "title", DataType = ZVecDataType.String }
        ]
    };

    private static ZVecDoc Doc(string id) =>
        ZVecDoc.Create(
            id,
            denseVectors: new Dictionary<string, ReadOnlyMemory<float>>
            {
                ["embedding"] = new float[] { 1f, 0f, 0f, 0f }
            },
            fields: new Dictionary<string, object> { ["title"] = "T" });

    [Fact]
    public void Flush_PersistsWritesForReadOnlyReopen()
    {
        var factory = EnsureFactory();
        var path = _root + "_flush";
        _paths.Add(path);

        using (var col = factory.CreateAndOpen(path, Schema()))
        {
            col.Insert(Doc("f1")).IsSuccess.Should().BeTrue();
            col.Flush();
        }

        using var reopened = factory.Open(
            path,
            new ZVecCollectionOptions { ReadOnly = true });
        var doc = reopened.Fetch("f1", includeVector: false);

        doc.Should().NotBeNull();
        doc!.Fields["title"].Should().Be("T");
    }

    [Fact]
    public async Task FlushAsync_PersistsWrites_AndHonorsCancellation()
    {
        var factory = EnsureFactory();
        var path = _root + "_flush_async";
        _paths.Add(path);

        using (var col = factory.CreateAndOpen(path, Schema()))
        {
            col.Insert(Doc("f2")).IsSuccess.Should().BeTrue();
            await col.FlushAsync();

            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var act = async () => await col.FlushAsync(cts.Token);
            await act.Should().ThrowAsync<OperationCanceledException>();
        }

        using var reopened = factory.Open(path);
        reopened.Fetch("f2", includeVector: false).Should().NotBeNull();
    }

    [Fact]
    public async Task Flush_AfterDispose_ThrowsObjectDisposedException()
    {
        var factory = EnsureFactory();
        var path = _root + "_flush_disposed";
        _paths.Add(path);

        var col = factory.CreateAndOpen(path, Schema());
        col.Dispose();

        var act = () => col.Flush();
        act.Should().Throw<ObjectDisposedException>();

        var actAsync = async () => await col.FlushAsync();
        await actAsync.Should().ThrowAsync<ObjectDisposedException>();
    }

    [Fact]
    public void GetIoBackendInfo_ReturnsSelectedBackend()
    {
        var factory = EnsureFactory();

        var info = factory.GetIoBackendInfo();

        Enum.IsDefined(info.BackendType).Should().BeTrue();
        info.BackendName.Should().NotBeNullOrWhiteSpace();
        info.Description.Should().NotBeNullOrWhiteSpace();
        if (OperatingSystem.IsWindows())
            info.BackendType.Should().Be(ZVecIoBackendType.WindowsOverlapped);
        else if (OperatingSystem.IsLinux())
            info.BackendType.Should().BeOneOf(
                ZVecIoBackendType.IoUring,
                ZVecIoBackendType.Libaio,
                ZVecIoBackendType.Pread);
        else if (OperatingSystem.IsMacOS())
            info.BackendType.Should().Be(ZVecIoBackendType.Pread);
    }

    [Fact]
    public void GetIoBackendInfo_BeforeInitialize_Throws()
    {
        var factory = new ZVecFactory();

        var act = () => factory.GetIoBackendInfo();

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{ZVecDefaults.Errors.FactoryNotInitialized}*");
    }

    [Fact]
    public void MaxDocCount_IsPersistedAndReadBack()
    {
        var factory = EnsureFactory();
        var path = _root + "_maxdoc";
        _paths.Add(path);

        using (var col = factory.CreateAndOpen(path, Schema(maxDocCount: 1000)))
        {
            col.Schema!.MaxDocCountPerSegment.Should().Be(1000);
            col.Insert(Doc("m1")).IsSuccess.Should().BeTrue();
        }

        using var reopened = factory.Open(path);
        reopened.Schema!.MaxDocCountPerSegment.Should().Be(1000);
    }

    [Fact]
    public void VectorUint8_SchemaMetadata_RoundTripsWithoutVectorIndex()
    {
        var factory = EnsureFactory();
        var path = _root + "_uint8";
        _paths.Add(path);

        // zvec v0.9.0's C++ schema classifies DataType 28 outside its dense-vector range
        // (VECTOR_BINARY32..VECTOR_INT16), so VECTOR_UINT8 cannot carry a vector index param.
        // It can still be persisted and read back as field metadata.
        var schema = new ZVecCollectionSchema
        {
            Name = "uint8_schema",
            Vectors =
            [
                new ZVecVectorSchema
                {
                    Name = "codes",
                    DataType = ZVecDataType.VectorUint8,
                    Dimension = 4
                }
            ],
            Fields =
            [
                new ZVecFieldSchema { Name = "title", DataType = ZVecDataType.String }
            ]
        };

        using (var col = factory.CreateAndOpen(path, schema))
        {
            col.Schema!.Vectors.Should().ContainSingle()
                .Which.DataType.Should().Be(ZVecDataType.VectorUint8);
        }

        using var reopened = factory.Open(path);
        var codes = reopened.Schema!.Fields.Single(f => f.Name == "codes");
        codes.DataType.Should().Be(ZVecDataType.VectorUint8);
    }

    [Fact]
    public unsafe void VectorUint8_Unmarshal_VectorRequestThrows_ScalarProjectionSkips()
    {
        _fixture.SkipIfNotAvailable();

        nint doc = NativeMethods.zvec_doc_create();
        doc.Should().NotBe(IntPtr.Zero);
        try
        {
            NativeMethods.zvec_doc_set_pk(doc, "u1");
            // Native DML cannot add a VECTOR_UINT8 field (no case in zvec_doc_add_field_by_value).
            // Add a float vector under the same name, then declare it as VECTOR_UINT8 in the field
            // map to exercise the defensive unmarshaller branch.
            float[] payload = [1f, 2f, 3f, 4f];
            fixed (float* p = payload)
            {
                NativeMethods.zvec_doc_add_field_by_value(
                        doc,
                        "codes",
                        (int)ZVecDataType.VectorFp32,
                        (IntPtr)p,
                        (nuint)(payload.Length * sizeof(float)))
                    .Should().Be(0);
            }

            var map = new Dictionary<string, ZVecDataType>
            {
                ["codes"] = ZVecDataType.VectorUint8
            };

            var act = () => NativeDocUnmarshaller.Unmarshal(doc, map, includeVector: true);
            act.Should().Throw<NotSupportedException>()
                .WithMessage($"*{ZVecDefaults.Errors.VectorUint8NotSupported}*");

            var scalar = NativeDocUnmarshaller.Unmarshal(doc, map, includeVector: false);
            scalar.Id.Should().Be("u1");
            scalar.DenseVectors.Should().BeEmpty();
        }
        finally
        {
            NativeMethods.zvec_doc_destroy(doc);
        }
    }

    [Fact]
    public void VectorUint8_WithVectorIndexParam_IsRejectedByNativeSchema()
    {
        var factory = EnsureFactory();
        var path = _root + "_uint8_index";
        _paths.Add(path);

        var schema = new ZVecCollectionSchema
        {
            Name = "uint8_index_schema",
            Vectors =
            [
                new ZVecVectorSchema
                {
                    Name = "codes",
                    DataType = ZVecDataType.VectorUint8,
                    Dimension = 4,
                    IndexParam = new ZVecFlatIndexParam()
                }
            ]
        };

        var act = () => factory.CreateAndOpen(path, schema);

        act.Should().Throw<ZVec.NET.Exceptions.ZVecNativeException>()
            .Which.ErrorCode.Should().Be(ZVecErrorCode.InvalidArgument);
    }

    public void Dispose()
    {
        _factory?.Dispose();
        foreach (var path in _paths.Append(_root))
        {
            if (!Directory.Exists(path)) continue;
            try { Directory.Delete(path, recursive: true); }
            catch { /* best effort */ }
        }
    }
}
