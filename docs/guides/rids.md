# Native RIDs

Managed TFMs are `net8.0` / `net9.0` / `net10.0`. Natives ship under `runtimes/{rid}/native/`.

`1.0.0-rc1` ships **12 RIDs**: **11 prebuilt** upstream ZVec `v0.9.0` SDK archives (hash-pinned in `build/ci/zvec-prebuilt.json`) plus a **source-built `android-x64`**. Engineering detail: [build/ci/README.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/build/ci/README.md#rid-ship-gate).

## Shipped in `1.0.0-rc1` (native `v0.9.0`)

| RID | Native file | Source | Status |
|-----|-------------|--------|--------|
| `win-x64` | `zvec_c_api.dll` | Upstream prebuilt | Ship |
| `win-arm64` | `zvec_c_api.dll` | Upstream prebuilt | Ship (**new in `1.0.0-rc1`**) |
| `linux-x64` | `libzvec_c_api.so` | Upstream prebuilt | Ship |
| `linux-arm64` | `libzvec_c_api.so` | Upstream prebuilt | Ship |
| `linux-musl-x64` | `libzvec_c_api.so` | Upstream prebuilt | Ship (**new in `1.0.0-rc1`**) |
| `linux-musl-arm64` | `libzvec_c_api.so` | Upstream prebuilt | Ship (**new in `1.0.0-rc1`**) |
| `osx-x64` | `libzvec_c_api.dylib` | Upstream prebuilt | Ship |
| `osx-arm64` | `libzvec_c_api.dylib` | Upstream prebuilt | Ship |
| `android-arm64` | `libzvec_c_api.so` | Upstream prebuilt | Ship (16 KB `PT_LOAD` verified) |
| `android-x64` | `libzvec_c_api.so` | **Source-built** (NDK r26d, API 34) | Ship (x86_64 emulators) |
| `ios-arm64` | `libzvec_c_api.dylib` | Upstream prebuilt | Ship |
| `iossimulator-arm64` | `libzvec_c_api.dylib` | Upstream prebuilt | Ship |

## Dropped in `1.0.0-rc1`

| RID | Why |
|-----|-----|
| `maccatalyst-arm64` | Upstream `v0.9.0` publishes no Mac Catalyst archive. This is the only consumer-breaking RID change; MAUI Mac Catalyst hosts must stay on the last `1.0.0-beta.x` package that shipped it (`1.0.0-beta.6`) or ship their own native binary. |

## License / NOTICE attribution

All **10 upstream `v0.9.0` SDK archives** (11 prebuilt RIDs; iOS device + simulator share one zip)
were inspected with:

```bash
python build/ci/zvec-prebuilt-tool.py licenses --archive _prebuilt_cache/v0.9.0/<archive>
```

Result: **none of the archives contains a `LICENSE` or `NOTICE` file** — they ship `include/` and
`lib/` only. ZVec.NET is **Apache-2.0**, redistributes those binaries under the upstream Apache-2.0
terms, and packs the repository [`NOTICE`](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/NOTICE)
(which credits Alibaba ZVec contributors and notes the upstream third-party terms). The source-built
`android-x64` is built from the same pinned submodule and is covered by the same notice.

> **Legal review flag:** because the upstream archives carry no notice file, confirm third-party
> attribution requirements before public publication. No upstream notice/license text was found to
> copy into the package.

## Feature limits (not RID packaging)

| Item | Why |
|------|-----|
| **Blazor WebAssembly** | No native `zvec_c_api` RID |
| **HNSW-RaBitQ on Windows ARM64 / Android-iOS x64 / 32-bit** | Upstream builds RaBitQ for Windows x64, Linux/macOS x64+ARM64, and Android/iOS ARM64; stubs elsewhere. SDK throws `PlatformNotSupportedException` |
| **DiskANN on 32-bit** | DiskANN requires a 64-bit Windows/Linux/macOS/Android/iOS process; libaio/io_uring are optional (pread fallback). Same SDK gate |

See [Concepts](../concepts/index.md) for index types and [Troubleshooting](troubleshooting.md) for load failures.
