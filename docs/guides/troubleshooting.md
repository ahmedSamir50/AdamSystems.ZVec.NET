# Troubleshooting

| Symptom | Likely cause / fix |
|---------|-------------------|
| `DllNotFoundException` / native load failure | Host RID not in the nupkg, or local `runtimes/{rid}/native/` is empty. See [RIDs](rids.md). Build/deploy natives per [CONTRIBUTING.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/CONTRIBUTING.md). |
| `ZVecAbiMismatchException` | Native ABI below floor or major mismatch. Use the package whose release notes pin the matching `zvec_c_api` version. |
| Create fails: path already exists | Use `factory.Open` / `OpenMode = OpenOnly`, or `factory.OpenOrCreate` / default DI `OpenOrCreate`. |
| Linux process exit 139 on stop | Fixed in the current line (log-config ownership). `1.0.0-rc1` includes the fix; ensure factory `Shutdown` / DI host stop. |
| `PlatformNotSupportedException` (RaBitQ) | Native builds RaBitQ only for Windows x64, Linux/macOS x64+ARM64, and Android/iOS ARM64. Windows ARM64, Android/iOS x64, and 32-bit processes ship stubs. |
| `PlatformNotSupportedException` (DiskANN) | DiskANN requires a 64-bit Windows/Linux/macOS/Android/iOS process (x64 or ARM64); 32-bit is blocked. |
| Expression filter throws | Method calls / unsupported shapes — use `ZVecFilterBuilder` or `products.Untyped`. |
| Empty scalars after Open | Schema should load from on-disk metadata; if an old broken folder remains, delete the collection path once and recreate. |
| Samples won’t run | Need .NET 10 SDK + local native for your RID; see [samples/README.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/samples/README.md). |
| IL2070/IL2091/IL3050 warnings during AOT publish | `1.0.0-rc1` is AOT-clean: the `net10.0`/`win-x64` `PublishAot=true` gate publishes with **0** such warnings. Warnings from your own code mean missing `[DynamicallyAccessedMembers]` annotations; consumer POCOs need none for typed ODM. |
| `NotSupportedException` (HNSW-RaBitQ create / `VectorUint8` vectors) | C API gaps: `zvec_index_params_create` has no `HNSW_RABITQ` constructor, and native DML has no `VECTOR_UINT8` field path. Group-by is supported since 0.9.0 — [Native API coverage](../reference/native-api-coverage.md). |
| `ZVecNativeException` `InvalidArgument` on a read-only collection | The collection was opened with `ZVecCollectionOptions.ReadOnly = true`; native rejects writes with "is opened in read-only mode". Open writable, flush/close, then reopen read-only (WAL rule B5) — [Collection lifecycle](di.md). |
| `NotSupportedException` for a single sparse-vector query | Sparse vectors are bound only on native sub-queries, and multi-query requires **at least two** sub-queries. Pass dense + sparse (or two sparse) sub-queries to `Query(IReadOnlyList<ZVecQuery>, ...)`; a one-item list throws `ArgumentException` — [Hybrid search](hybrid-fts.md). |
| `ZVecNativeException` `InvalidArgument` for an identifier | Native limits: document id ≤ 1024 UTF-8 bytes; collection name 1–256 UTF-8 bytes; field names are ASCII `[A-Za-z0-9_-]`, ≤ 64 bytes, and cannot be reserved `_zvec_*` names. Shorten/rename the identifier. |
| DiskANN env vars rejected on macOS | `ZVEC_DISKANN_READ_CACHE_MIB` must be an integer in `[0, 1024]`; `ZVEC_DISKANN_READ_WORKERS` in `[1, 32]`. These are startup-only macOS knobs; unset or fix them and restart — [DiskANN env vars](../concepts/diskann.md). |
| DiskANN paging slow on macOS | Tune the macOS read path with `ZVEC_DISKANN_READ_CACHE_MIB` (MiB, default **32**, `0` disables the cache) and `ZVEC_DISKANN_READ_WORKERS` (default **12**). Read at indexer creation; Windows/Linux ignore them — [DiskANN](../concepts/diskann.md). |
