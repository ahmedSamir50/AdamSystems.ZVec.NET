# Native RIDs

Managed TFMs are `net8.0` / `net9.0` / `net10.0`. Natives ship under `runtimes/{rid}/native/`.

`0.9.0` ships **12 RIDs**: **11 prebuilt** upstream ZVec `v0.9.0` SDK archives (hash-pinned in `build/ci/zvec-prebuilt.json`) plus a **source-built `android-x64`**. Engineering detail: [build/ci/README.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/build/ci/README.md#rid-ship-gate).

## Shipped in `0.9.0`

| RID | Native file | Source | Status |
|-----|-------------|--------|--------|
| `win-x64` | `zvec_c_api.dll` | Upstream prebuilt | Ship |
| `win-arm64` | `zvec_c_api.dll` | Upstream prebuilt | Ship (**new in 0.9.0**) |
| `linux-x64` | `libzvec_c_api.so` | Upstream prebuilt | Ship |
| `linux-arm64` | `libzvec_c_api.so` | Upstream prebuilt | Ship |
| `linux-musl-x64` | `libzvec_c_api.so` | Upstream prebuilt | Ship (**new in 0.9.0**) |
| `linux-musl-arm64` | `libzvec_c_api.so` | Upstream prebuilt | Ship (**new in 0.9.0**) |
| `osx-x64` | `libzvec_c_api.dylib` | Upstream prebuilt | Ship |
| `osx-arm64` | `libzvec_c_api.dylib` | Upstream prebuilt | Ship |
| `android-arm64` | `libzvec_c_api.so` | Upstream prebuilt | Ship |
| `android-x64` | `libzvec_c_api.so` | **Source-built** (NDK r26d, API 34) | Ship (x86_64 emulators) |
| `ios-arm64` | `libzvec_c_api.dylib` | Upstream prebuilt | Ship |
| `iossimulator-arm64` | `libzvec_c_api.dylib` | Upstream prebuilt | Ship |

## Dropped in `0.9.0`

| RID | Why |
|-----|-----|
| `maccatalyst-arm64` | Upstream `v0.9.0` publishes no Mac Catalyst archive. This is the only consumer-breaking RID change; MAUI Mac Catalyst hosts must stay on `1.0.0-beta.x` or ship their own native binary. |

## Feature limits (not RID packaging)

| Item | Why |
|------|-----|
| **Blazor WebAssembly** | No native `zvec_c_api` RID |
| **HNSW-RaBitQ on Windows ARM64 / Android-iOS x64 / 32-bit** | Upstream builds RaBitQ for Windows x64, Linux/macOS x64+ARM64, and Android/iOS ARM64; stubs elsewhere. SDK throws `PlatformNotSupportedException` |
| **DiskANN on 32-bit** | DiskANN requires a 64-bit Windows/Linux/macOS/Android/iOS process; libaio/io_uring are optional (pread fallback). Same SDK gate |

See [Concepts](../concepts/index.md) for index types and [Troubleshooting](troubleshooting.md) for load failures.
