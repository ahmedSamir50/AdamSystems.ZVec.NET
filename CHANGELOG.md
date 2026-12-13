# Changelog

All notable changes to ZVec.NET are documented in this file.

## [1.0.0-rc1] - 2026-12-13

Native pin: **zvec 0.9.0** (was 0.7.0). ABI floor: **0.9.0** (`ZVecNativeAbi.MinimumMinor = 9`).
Package version: **`1.0.0-rc1`** (NuGet `1.0.0-rc1`, git tag `v1.0.0-rc1`).
Stable **`1.0.0` / tag `v1.0.0` is reserved** for the future upstream ZVec `1.0.0` release. After that, SDK versions track upstream major.minor (`1.1.0`, `1.2.0`, …); SDK-only fixes use patch numbers (`1.1.1`, `1.1.2`, …). No `+zvec` build metadata.

Prepared and published 2026-12-13 from tag `v1.0.0-rc1` (Pack run `49085245838`) to nuget.org and GitHub Packages; docs deployed as `1.0.0-rc1` + `latest`.

### At a glance: 0.7.0 (`1.0.0-beta.6`) → `1.0.0-rc1`

This is the delta from the last 0.7.0-based package, not just from the previous beta:

- **Native:** ZVec `0.7.0` → `0.9.0`; ABI floor `0.9.0`; 12 shipped RIDs (11 prebuilt + source-built `android-x64`; `maccatalyst-arm64` dropped; `win-arm64` and musl RIDs added).
- **New search features:** grouped search (`ZVecGroupResult`/`ZVecGroupResult<T>`), IVF PQ4/PQ8 + FastScan + OPQ, Uniform UINT4/7/8, FTS `code` filter, metadata-only `VectorUint8`.
- **Projection/durability:** `OutputFields` on Query/GroupBy/Fetch, multi-query top-level `outputFields`, `Flush`/`FlushAsync`, `GetIoBackendInfo`, schema max-doc.
- **Defaults:** IVF `1024/10/10/false`, Invert range on, Vamana two-pass on; HNSW `16/200` intentionally kept.
- **Fixes/behavior:** single sparse-vector/one-item multi-query guards, DiskANN platform/docs corrected, stale error constants removed.
- **Interfaces:** `QueryGroupBy` return type changed (recompile) and additive members ship throwing default interface implementations.

### Migrating from `1.0.0-beta.x` → `1.0.0-rc1`

`1.0.0-rc1` is **release candidate 1** and the successor to the `1.0.0-beta.x` train; it wraps
upstream ZVec `v0.9.0` (native pin recorded in release notes, not in the package version). SemVer orders `1.0.0-rc1`
**above** every `1.0.0-beta.*`, so existing beta pins upgrade normally:

```bash
dotnet add package ZVec.NET --version 1.0.0-rc1
# while the RC is prerelease, `--prerelease` also resolves 1.0.0-rc1
```

**Deprecation (pending, nuget.org Portal):** all seven published `1.0.0-beta.*` versions will be
deprecated with a pointer to `1.0.0-rc1`:

`1.0.0-beta.2`, `1.0.0-beta.3`, `1.0.0-beta.3.1`, `1.0.0-beta.3.2`, `1.0.0-beta.4`,
`1.0.0-beta.5`, `1.0.0-beta.6`

### Rebuild existing indexes (native `0.9.0` behavior)

- **FTS / Jieba indexes:** whitespace-only tokens no longer match in any cut mode
  (`search`/`mix`/`full`/`hmm`); rebuild existing FTS indexes so phrase/BM25 positions reflect the
  fixed tokenizer.
- **Rotated INT8/INT4 indexes:** `optimize()` now rebuilds from raw FP32 vectors instead of reusing
  invalid rotated codes. Existing damaged indexes must be rebuilt.
- **IVF layouts:** effective defaults changed to `1024` lists / `10` iterations / `nprobe 10`;
  rebuild IVF indexes created with the old `256`-list defaults if you need the new clustering.

### Breaking & Interface Changes

- **`QueryGroupBy` return type (source + binary break):** `IZvecCollectionQueries.QueryGroupBy` /
  `QueryGroupByAsync` now return `IReadOnlyList<ZVecGroupResult>` (was the obsolete
  `IReadOnlyList<ZVecDoc>`, which always threw). Typed `IZvecCollection<T>.QueryGroupBy` /
  `QueryGroupByAsync` return `IReadOnlyList<ZVecGroupResult<T>>`. Recompile consumers against
  1.0.0-rc1; precompiled 0.8.x binaries must not be mixed with the 1.0.0-rc1 assembly.
- **Additive interface members:** `IZvecCollectionDdl.Flush`/`FlushAsync`,
  `IZvecFactory.GetIoBackendInfo`, projection `Fetch`/`FetchAsync` and multi-query
  `Query`/`QueryAsync` overloads (top-level `outputFields`), and typed
  `IZvecCollection<T>.Flush`/`FlushAsync`/`QueryGroupBy`/`QueryGroupByAsync` ship **throwing
  default interface implementations** (`net8.0+`). Custom implementations written for 0.8.x keep
  compiling; calling an unimplemented member throws `NotSupportedException` naming the member.
- **`ZVecIvfIndexParam.CentroidsNum` is `[Obsolete]`:** use `Nlist`. Both forward to the same
  single backing field; `ZVecDefaults.Ivf.CentroidsNum` is likewise an obsolete alias of
  `ZVecDefaults.Ivf.Nlist`.
- **RID drop:** `maccatalyst-arm64` is no longer shipped (upstream `v0.9.0` publishes no Mac
  Catalyst archive). `android-x64` remains, source-built.
- **Removed unused error constants:** `ZVecDefaults.Errors.WriteLockReentrancyNotSupported`,
  `CollectionAlreadyDestroyed`, `NameRequired`, `UnsupportedCompareOp`, and
  `FilterLikePatternRequired` had no consumer and were removed. Use the live surface-specific
  constants (`DestroyAfterDispose`, `FilterFieldNameRequired`, `UnsupportedWhereCompareOp`, …).

### Changed — defaults aligned with zvec `0.9.0`

| Area | 0.8.x | 1.0.0-rc1 |
|------|-------|-------|
| IVF effective build lists (0.8.x passed `CentroidsNum`) | `256` | **`1024`** |
| IVF `NIters` | hardcoded `0` | **`10`** |
| IVF `Nprobe` (index default and `ZVecDefaults.Query.IvfNprobe`) | `8` | **`10`** |
| IVF `UseSoar` | hardcoded `false` | `false` (now configurable) |
| Invert `EnableRangeOptimization` | `false` | **`true`** |
| Vamana `TwoPassBuild` | `false` | **`true`** (`kDefaultVamanaTwoPassBuild`) |
| PQ defaults | `8/8/false/false/5/4` (hardcoded) | **`ZVecDefaults.Pq` = `8/8/false/false/5/4`** |

- **Effective IVF build delta:** `256 → 1024` lists and `0 → 10` k-means iterations; query
  `nprobe` `8 → 10`. `NativeIndexParamBuilder` now passes `(Nlist, NIters, UseSoar)` instead of
  `(CentroidsNum, 0, false)`.
- **HNSW / HNSW-RaBitQ — intentional divergence:** `M = 16`, `EfConstruction = 200` are kept
  (upstream `constants.h` uses `50` / `500`) for a lighter memory/build footprint on embedded,
  edge, and .NET hosts. Query `EfSearch = 300` matches upstream. Set `M`/`EfConstruction`
  explicitly for upstream-equivalent builds.
- `ZVecNativeAbi` minimum → `0.9.0`; native pin → `v0.9.0`.

### Added — 1.0.0-rc1 surface

- **12 RIDs:** 11 hash-pinned upstream `v0.9.0` prebuilts + source-built `android-x64`
  (NDK r26d). New: `win-arm64`, `linux-musl-x64`, `linux-musl-arm64`.
- **Grouped search:** `zvec_collection_group_by_query`, `ZVecGroupResult` / `ZVecGroupResult<T>`.
- **IVF PQ4/PQ8 + FastScan + OPQ:** `ZVecPqQuantizerParams`, `ZVecIvfIndexParam.PqParams`
  (IVF-only; HNSW-PQ is not exposed by the C API).
- **Durability / diagnostics:** `Flush`/`FlushAsync`, `GetIoBackendInfo`.
- **Projection:** `OutputFields` on `ZVecQuery`/`ZVecGroupByQuery`, top-level multi-query
  `outputFields`, projection `Fetch` overloads.
- **Schema:** `max_doc_count_per_segment` (native `[1000, int.MaxValue]`).
- Enums: `VectorUint8 = 28` (metadata-only), `PQ = 8`, `UniformUint7/8/4 = 5/6/7`,
  FTS `code` filter = `3`, `ZVecIoBackendType` 0–3.

### Fixed

- **Single sparse-vector queries now fail fast with actionable guidance.** zvec `v0.9.0` binds
  sparse vectors only on sub-queries, and native multi-query requires at least two sub-queries.
  `Query(ZVecQuery, ...)` with `SparseVector` now throws `NotSupportedException`
  (`ZVecDefaults.Errors.SparseVectorRequiresMultiQuery`) instead of the confusing native
  `MultiQuery requires at least 2 sub-queries, got 1` error. A one-item multi-query list throws
  `ArgumentException` (`MultiQueryRequiresAtLeastTwo`). Use dense + sparse (or two sparse)
  sub-queries.
- **DiskANN docs corrected:** supported on every 64-bit Windows/Linux/macOS/Android/iOS target
  (not Linux-only), plus macOS read tuning via `ZVEC_DISKANN_READ_CACHE_MIB` and
  `ZVEC_DISKANN_READ_WORKERS`.
- **Native AOT is warning-free:** the `net10.0` / `win-x64` / `PublishAot=true` gate publishes with
  **0** IL2070/IL2091/IL3050 warnings. Fixes: DI configuration binding now uses key + typed parsing
  instead of `OptionsBuilder.Bind` (IL2026/IL3050); expression-filter values are evaluated with an
  AOT-safe constant evaluator instead of `Expression.Lambda(...).Compile()` (IL3050); the
  `ZVecTypeModel` cache builds directly instead of through a reflection delegate (IL2111). A real
  AOT publish also creates, inserts, flushes, and queries a collection successfully.
- **Docs:** native API coverage regenerated for `v0.9.0` — **208/380** `ZVEC_EXPORT` functions bound,
  **0** orphan imports, 172 intentionally unbound; header-parity tests assert 208/208 names/arity.

### Native archives (SHA-256, verified before extraction)

`build/ci/zvec-prebuilt.json` pins these upstream `v0.9.0` archives; the fetch scripts verify the
archive digest **before** extraction and then check PE/ELF/Mach-O dependencies plus Android 16 KB
`PT_LOAD` alignment:

| Archive | SHA-256 |
|---|---|
| `zvec-sdk-windows-amd64.zip` | `9133bca703ed61d2d3a1578faae12286584898c18eb4220c40d429ce399e8c19` |
| `zvec-sdk-windows-arm64.zip` | `17200580200b9b9b3aa755f09ca53f1488f15280ef1966a2becb3a1885aeba0c` |
| `zvec-sdk-linux-amd64.tar.gz` | `0cd86dc933617d0e7936f9119bbcba70bbe2462a840263ae97a8a65b651c1689` |
| `zvec-sdk-linux-arm64.tar.gz` | `70c33edbf4226153506e937d578f1165a98b968ba6278a6aed4ab4523fd9c519` |
| `zvec-sdk-linux-musl-amd64.tar.gz` | `fe29ff3d4c7d6ee1a71408decfc07661bcfde8eaccc22f9126e4387c06529fdd` |
| `zvec-sdk-linux-musl-arm64.tar.gz` | `8343032520068fded1117cb531716041adf1e40378e274a0db299b814b47f184` |
| `zvec-sdk-osx-amd64.tar.gz` | `7588311f544663babf14200bd95521e32474099d6d58ad88226c651d34a5d39f` |
| `zvec-sdk-osx-arm64.tar.gz` | `c2ebce22a65a4abe11b8e4003d746bfa88e4ba5f3f94b8f5675dea3c5e4482f8` |
| `zvec-sdk-android-arm64.tar.gz` | `e24f6a1c860f3a380c27168ef295326e0f643575e1bd93418318f43da3fc5c3f` |
| `zvec-sdk-ios.zip` (device + simulator) | `5c256345b47f9f989386c4898f063ee33dc64f2fc1ff14bd30e91a684c8647a6` |

`android-x64` has no upstream archive; it is source-built with NDK r26d/API 34.

**Attribution:** upstream `v0.9.0` SDK archives ship `include/` + `lib/` only (no `LICENSE`/`NOTICE`).
ZVec.NET is Apache-2.0 and the repository [`NOTICE`](NOTICE) records upstream attribution; the
missing upstream notice files are flagged for legal review.

### Planned (post-1.0.0)

- Restrict `V070ApiIntegrationTests` IVF-RaBitQ skip to **Linux x64** (Linux ARM64 currently can run then hit the RaBitQ Arm gate)
- Optional CI minutes: Pack-only native workflows **only if** `workflow_dispatch` (or `try_*` inputs) stay usable, and `docs.yml` still deploys on `v*` so mike `latest` follows the tag

### Changed — packaging/tests

- Managed tests (CI + `simulate-pack` / Docker) run on **net8.0** only; package still ships `net8.0` / `net9.0` / `net10.0`

## [1.0.0-beta.6] - 2026-08-27

Native pin: **zvec 0.7.0** (was 0.6.0).

### Added

- **IVF-RaBitQ**: `ZVecIvfRabitqIndexParam`, `ZVecIvfRabitqQueryParams`, ODM mapping for `[ZVecVector(Index = ZVecIndexType.IvfRabitq)]`
- **DocIterator**: `IZvecCollectionQueries.Iterate` / `IZvecCollection<T>.Iterate` returning disposable `ZVecDocIterator` (snapshot semantics)
- **FTS ngram**: `ZVecFtsTokenizer.Ngram`, `ZVecFtsExtraParams` keys `ngram_min`, `ngram_max`, `token_chars`
- **Vamana two-pass build**: `ZVecVamanaIndexParam.TwoPassBuild`

### Changed

- `ZVecNativeAbi` minimum → **0.7.0**
- DiskANN platform gate: Linux (any arch) + macOS ARM64 (Windows still blocked)
- CI/version: `-DOVERRIDE_GIT_DESCRIBE=v0.7.0` replaces the 0.6.0 version-fallback patch

### Upgrade

- **Required from ≤`1.0.0-beta.5.x`.** ABI floor is now `0.7.0`; packages with `+zvec.0.6.0` natives are incompatible with this managed assembly and vice versa.

### Known limitations (unchanged)

- HNSW-RaBitQ index **create** still throws `NotSupportedException` (C API gap)
- `QueryGroupBy` / `QueryGroupByAsync` execute still throws (no `zvec_collection_group_by_query` export)

## [1.0.0-beta.5] - 2026-08-11

Native pin unchanged: **zvec 0.6.0**.

### Added

- **Native AOT / IL Trimming compatible**: all typed ODM public APIs (`IZvecCollection<T>`, `ZVecCollection<T>`, `ZVecMapper`, `ZVecTypeModel`, `ZVecCollectionSchemaBuilder.From<T>()`, `ZVecExpressionFilter.Translate<T>()`, `AddZVecCollection<T>()`) annotated with `[DynamicallyAccessedMembers]`
- `<IsAotCompatible>true</IsAotCompatible>` and `<EnableTrimAnalyzer>true</EnableTrimAnalyzer>` in csproj for build-time verification

### Impact

- **Zero breaking changes**: annotations are additive metadata
- **Typed ODM constraint**: `IZvecCollection<T>` / `ZVecCollection<T>` now require `where T : class, new()` (already required at runtime for `Fetch` / `Query` deserialization)
- **Consumer POCOs do not need annotations** — the SDK preserves required members
- Consumers can now `dotnet publish -c Release /p:PublishAot=true` with **zero IL2070/IL2091 warnings**

## [1.0.0-beta.4] - 2026-07-29

Native pin: **zvec 0.6.0** (was 0.5.1).

### Migration

- **Upgrade required from ≤`1.0.0-beta.3.x`.** ABI floor is now `0.6.0`; packages with `+zvec.0.5.1` natives are incompatible with this managed assembly and vice versa.
- Prefer `dotnet add package ZVec.NET --version 1.0.0-beta.4` (or latest beta.4+).

### Added

- `EnableRotate` on Flat/HNSW/IVF/Vamana/DiskANN index params (INT8/INT4 random rotation)
- `ZVecFlatQueryParams`, `ZVecVamanaQueryParams`, `ZVecDiskAnnQueryParams`
- Extended `ZVecHnswQueryParams` / `ZVecIvfQueryParams` (`Radius`, `IsLinear`, `IsUsingRefiner`, IVF `ScaleFactor`)
- Multi-query sub-queries honor per-query `QueryParams`
- Internal `NativeGroupByQueryBuilder` for `zvec_group_by_vector_query_*` parity (execution still blocked)
- Honest `NotSupportedException` for HNSW-RaBitQ index create via C API (upstream `zvec_index_params_create` has no `HNSW_RABITQ` case)

### Changed

- Native submodule pin → official `v0.6.0`
- `ZVecNativeAbi` minimum → `0.6.0`
- DiskANN messaging: Linux-only; libaio optional (upstream dlopen + pread fallback)
- FTS index builder uses `ZVecNativeStrings` for tokenizer/filter literals
- CI version-fallback patch retargeted to `0.6.0`

### Fixed / inherited from upstream 0.6.0

- FTS, collection DDL, DiskANN I/O, IVF, and related native fixes ship with the rebuilt `zvec_c_api`
- Group-by execution blocked: Python reaches C++ `Collection::GroupByQuery` via pybind; official `c_api.h` has builders only (no `zvec_collection_group_by_query`)

### Known limitations

- `QueryGroupBy` / `QueryGroupByAsync` remain `[Obsolete]` and throw `NotSupportedException`
- HNSW-RaBitQ index create via official C API is unsupported until upstream adds a `HNSW_RABITQ` create/set path (managed SDK throws)

## [1.0.0-beta.3.2] - 2026-07-28

Native pin unchanged: **zvec 0.5.1**.

### Fixed

- Linux teardown SIGSEGV (exit 139): stop double-freeing log config after `zvec_config_data_set_log_config` transfers ownership ([alibaba/zvec#619](https://github.com/alibaba/zvec/issues/619))
- Restore native collection close/shutdown on Linux (`ZVecNativeTeardownPolicy.Auto` no longer suppresses teardown)
- Linux consumer smoke uses normal `Environment.Exit(0)` after Shutdown (Windows still uses `TerminateProcess` where needed)
- Apple host `protoc` path pollution in `build-ios.sh` (stdout → exit 127)
- Mac Catalyst RocksDB ARM CRC link via CI patch (`HAS_ARMV8_CRC` for Darwin+macabi)

### Changed

- Pack-required natives: add `linux-arm64`, `osx-x64`, `android-arm64`, `android-x64`, `ios-arm64`, `iossimulator-arm64` (HARD CI + Pack assert)
- Soft CI only: `win-arm64` ([alibaba/zvec#622](https://github.com/alibaba/zvec/issues/622)); `maccatalyst-arm64` (included in Pack [30311588652](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/actions/runs/30311588652); soft until next HARD promote)
- Desktop optional RIDs build on native runners (`ubuntu-24.04-arm`, `macos-15-intel`)
- Pack requires desktop + hard-mobile workflow success; asserts HARD RID folders

## [1.0.0-beta.3.1] - 2026-07-26

Native pin unchanged: **zvec 0.5.1**.

### Changed

- Root `LICENSE` is the standard Apache-2.0 text (GitHub license detection)
- Publish NuGet refuses Pack artifacts unless Pack `head_sha` equals the tag commit and Pack concluded **success** (no cross-SHA publish)
- Tag push alone can Pack via `workflow_call` when no same-SHA green Pack exists
- Packed nupkg stamps `RepositoryCommit` from the pack commit for provenance
- Maintainer docs: mandatory local `simulate-pack.ps1` before remote Pack/tag

### Fixed

- Consumer smoke HardExit after Shutdown on Windows (`TerminateProcess`) as well as Linux (`_exit`) so Pack consumer does not AV on `Environment.Exit`

## [1.0.0-beta.3] - 2026-07-26

Native pin unchanged: **zvec 0.5.1**.

### Added

- `IZvecFactory.OpenOrCreate` / `OpenOrCreateAsync` — restart-safe open-or-create (upstream has no native `open_or_create`)
- `ZVecCollectionOpenMode` (`CreateOnly`, `OpenOnly`, `OpenOrCreate`) for DI; **default `OpenOrCreate`**
- `ZVecNativeTeardownPolicy` (`Auto`, `AlwaysCall`, `Suppress`) on `ZVecOptions`
- Root `NOTICE` for Apache-2.0 / upstream attribution

### Changed

- DI no longer requires flipping `Create = false` on second run; obsolete `bool Create` shim maps to CreateOnly / OpenOnly
- Samples use SDK `OpenOrCreate` instead of a samples-only helper implementation
- License: **Apache-2.0** (was incorrectly documented as MIT; upstream zvec is Apache-2.0)
- Consumer smoke calls Dispose/Shutdown under Linux Auto teardown mitigation; Linux smoke then `_exit(0)` to avoid glibc atexit SIGSEGV after suppress

### Fixed

- Linux host stop crashing with exit **139** (SIGSEGV on `zvec_collection_close` / `zvec_shutdown`): Auto policy skips those native calls on Linux so the process exits 0
  - Tracked upstream: https://github.com/alibaba/zvec/issues/619
  - Temporary; removal checklist documented in README (superseded by **1.0.0-beta.3.2** ownership fix)

### Known limitations (Linux teardown workaround)

- Possible skipped final native flush; native handles leaked until process exit
- Same-process dispose then reopen of the same path is fragile — prefer a singleton for process lifetime
- Prefer one `Initialize` per process on Linux

## [1.0.0-beta.2] - 2026-07-18

Initial public beta wrapping ZVec C++ 0.5.1. Shipped natives: win-x64, linux-x64, osx-arm64, android-arm64, android-x64.
