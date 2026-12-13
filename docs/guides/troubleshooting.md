# Troubleshooting

| Symptom | Likely cause / fix |
|---------|-------------------|
| `DllNotFoundException` / native load failure | Host RID not in the nupkg, or local `runtimes/{rid}/native/` is empty. See [RIDs](rids.md). Build/deploy natives per [CONTRIBUTING.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/CONTRIBUTING.md). |
| `ZVecAbiMismatchException` | Native ABI below floor or major mismatch. Use a package whose `+zvec.*` pin matches the shipped `zvec_c_api`. |
| Create fails: path already exists | Use `factory.Open` / `OpenMode = OpenOnly`, or `factory.OpenOrCreate` / default DI `OpenOrCreate`. |
| Linux process exit 139 on stop | Fixed in **`1.0.0-beta.3.2`** (log-config ownership). Upgrade to ≥beta.4; ensure factory `Shutdown` / DI host stop. |
| `PlatformNotSupportedException` (RaBitQ) | Native builds RaBitQ only for Windows x64, Linux/macOS x64+ARM64, and Android/iOS ARM64. Windows ARM64, Android/iOS x64, and 32-bit processes ship stubs. |
| `PlatformNotSupportedException` (DiskANN) | DiskANN requires a 64-bit Windows/Linux/macOS/Android/iOS process (x64 or ARM64); 32-bit is blocked. |
| Expression filter throws | Method calls / unsupported shapes — use `ZVecFilterBuilder` or `products.Untyped`. |
| Empty scalars after Open | Schema should load from on-disk metadata; if an old broken folder remains, delete the collection path once and recreate. |
| Samples won’t run | Need .NET 10 SDK + local native for your RID; see [samples/README.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/samples/README.md). |
| IL2070/IL2091 warnings during AOT publish | Fixed in **`1.0.0-beta.5`** — SDK now uses `[DynamicallyAccessedMembers]`. Upgrade package. Consumer POCOs need no annotations. |
| `NotSupportedException` (HNSW-RaBitQ create / `VectorUint8` vectors) | C API gaps: `zvec_index_params_create` has no `HNSW_RABITQ` constructor, and native DML has no `VECTOR_UINT8` field path. Group-by is supported since 0.9.0 — [Native API coverage](../reference/native-api-coverage.md). |
