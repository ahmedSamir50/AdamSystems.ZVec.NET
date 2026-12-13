# CI helpers (Epic E21)

| Script | Purpose |
|--------|---------|
| `deploy-native.sh` / `deploy-native.ps1` | Copy a built `zvec_c_api` into `src/Core/ZVec.NET/runtimes/{rid}/native/` |
| `fetch-prebuilt-natives.ps1` / `.sh` | Hash-pinned upstream ZVec `v0.9.0` prebuilt fetch into `runtimes/` (11 prebuilt RIDs; `android-x64` excluded) |
| `zvec-prebuilt-tool.py` | Shared Python helper: manifest plan, single-member extraction, PE/ELF/Mach-O dependency + 16 KB alignment validation |
| `zvec-prebuilt.json` | Manifest: 10 upstream archives, 11 prebuilt RIDs, archive SHA-256, extract paths |
| `build-android.sh` | NDK CMake build (API 34) → `android-x64` (x86_64 emulators); `android-arm64` is consumed from upstream prebuilts |
| `validate-consumer.sh` | Clean `dotnet new` app + restore local `.nupkg` + create collection smoke |
| `simulate-pack.ps1` | **Mandatory local Pack-parity gate** before remote Pack/tag: verify/fetch 11 prebuilts + optional local `android-x64` → Win+Docker Linux managed (`ZVEC_REQUIRE_NATIVE=1`) → pack + `.nupkg` assertions → win-x64/linux-x64/linux-musl-x64 consumers (rc 0) |
| `assemble-pack-runtimes.sh` | Pack job assembly: clean `runtimes/*/native`, copy 12 artifact dirs, skip `SOFT_RIDS`, assert HARD (android-x64 can never be soft) |
| `check-nupkg.py` | Assert plain nupkg version/tag (`1.0.0-rc1`, no `+metadata`), native pin in release notes, 12 RID folders, snupkg, repository commit, 250 MiB cap |
| `deploy-native-artifact.sh` | Deploy one CI native artifact; fails fast on empty/wrong/truncated library |
| `resolve-mike-version.sh` | `docs.yml` mike version + `latest` alias resolution (tag `v1.0.0-rc1` → `1.0.0-rc1` + latest) |
| `docker-linux-managed.sh` | Helper for `simulate-pack.ps1` Linux managed suite (`sdk:10.0-noble` + SDK 8/9 AppHost packs; tests **net8.0** only) |
| `docker-linux-native.ps1` / `docker-linux-native.sh` | Local **linux-x64** `zvec_c_api` via `ubuntu:24.04`. On Windows use the `.ps1` (explicit `D:/…:/src` mount). Inner script strips `\r` from scripts/makefiles under `external/zvec` because host `core.autocrlf=true` otherwise breaks snowball (`perl\r`); Linux checkouts are already LF and do not need that. Build dir is container `/tmp` (object writes off the Windows mount); source stays mounted so nested git submodules still work for zvec’s thirdparty patches. |
| `verify-release-provenance.sh` | After a tag: assert Pack `head_sha` == tag commit, Pack `conclusion=success`, optional nuspec commit check (needs `gh` + git; no secrets) |

## Workflows

| Workflow | Typical triggers | Publishes to nuget.org? |
|----------|------------------|-------------------------|
| `build-managed.yml` | PRs (+ manual) | No — core + tests only (not samples) |
| `build-native-android-x64.yml` | Manual + `workflow_call` (pack) | No — source-builds the x86_64 Android RID |
| `pack.yml` | Manual `workflow_dispatch` only (+ `workflow_call`) | No (pack + smoke only) |
| `publish-nuget.yml` | tags `v*` + manual | **Yes** — nuget.org then GitHub Packages; commit must be on `release/*` |
| `docs.yml` | push to `main` / `release/*` (+ manual) | No |

Most native binaries are consumed from upstream ZVec `v0.9.0` prebuilt SDK
archives. `android-x64` is the one supplemental source-built RID (NDK) because
upstream does not publish an x86_64 Android archive; this preserves Windows/Intel
MAUI emulator support. The old Windows/iOS/Catalyst source-build patch pipeline
was removed for `1.0.0-rc1`.

**Linux teardown fix branch:** after changing init/teardown, run the full local matrix before opening a PR:

| Image | Gate |
|-------|------|
| `mcr.microsoft.com/dotnet/sdk:10.0-noble` | `docker-linux-managed.sh` (managed **net8.0**, `ZVEC_REQUIRE_NATIVE=1`) — matches GHA `ubuntu-latest` |
| `mcr.microsoft.com/dotnet/sdk:8.0-noble` | `validate-consumer.sh linux-x64` via `simulate-pack.ps1` step 6 |
| Newer rolling tag (e.g. `mcr.microsoft.com/dotnet/sdk:10.0`) | Re-run managed + consumer for forward compatibility |

```powershell
# From repo root (Windows host; Docker required for linux gates)
powershell -NoProfile -File build/ci/simulate-pack.ps1
# Pack-only quick check (prints SIMULATE_PACK_PARTIAL by design):
#   -SkipFetch -SkipWinManaged -SkipLinuxManaged -SkipConsumers
```

Linux consumer smoke uses normal `Environment.Exit(0)` after Shutdown (Windows may still use `TerminateProcess`).

**Ship:** PR CI → merge → **local `simulate-pack.ps1` green** → tag `v*` (maintainer) → Publish reuses **same-SHA** green Pack or Packs inline. Do not use remote Pack as the first discovery of managed/consumer failures.

**Local sim vs GHA**

| Gate | Local `simulate-pack.ps1` | Remote Pack |
|------|---------------------------|-------------|
| Win managed require_native (**net8.0**) | Yes | Yes |
| Linux managed require_native (Docker noble) | Yes | Yes |
| osx-arm64 managed | No (no local macOS in sim) | Yes |
| `dotnet pack` + nupkg natives | Yes | Yes |
| win + linux consumers (rc 0) | Yes | Yes |
| Soft RID natives (`win-arm64`) | No | Soft-fail |
| Trusted Publishing / nuget.org push | No | Publish only |

**Pack order:** fetch 11 prebuilt natives + source-build `android-x64` → managed (`require_native`) → pack (asserts 12 HARD RIDs; stamps `RepositoryCommit`) → consumers. Soft RIDs must not block Pack. **Managed tests = net8.0 only**; package still ships net8/net9/net10.

**Standalone managed** (PR): no native download; integration tests Skip if the RID binary is missing. Unit tests still gate the job.

Samples live under `samples/ZVec.NET.Samples.slnx` and are never built by these workflows.

## Prebuilt native fetch

`zvec-prebuilt.json` maps **10 upstream `v0.9.0` archives → 11 prebuilt RIDs**
with the archive SHA-256 and the exact member to extract. `android-x64` is
intentionally absent: it is source-built (see [RID ship gate](#rid-ship-gate)).
Do not add it to the manifest or look for an upstream x64 Android archive (none
exists).

```powershell
# Windows PowerShell 5.1+ — all 11 prebuilt RIDs (~360 MB first run, cached after)
powershell -NoProfile -File build/ci/fetch-prebuilt-natives.ps1 -Rids all

# Subset + SOFT RIDs (warn/skip instead of failing the run)
powershell -NoProfile -File build/ci/fetch-prebuilt-natives.ps1 -Rids win-x64,linux-x64 -SoftRids win-arm64

# Long form also works for non-PowerShell call sites
powershell -NoProfile -File build/ci/fetch-prebuilt-natives.ps1 --rids all --soft-rids win-arm64,linux-musl-arm64
```

```bash
# Linux / macOS / Git Bash — same args and semantics
./build/ci/fetch-prebuilt-natives.sh --rids all
./build/ci/fetch-prebuilt-natives.sh --rids linux-x64,linux-arm64 --soft-rids linux-musl-arm64
```

| Argument | PowerShell | Bash | Meaning |
|---|---|---|---|
| RIDs | `-Rids all` / `-Rids rid1,rid2` | `--rids all` / `--rids rid1,rid2` | `all` (default) or a manifest subset |
| SOFT RIDs | `-SoftRids` / `--soft-rids` | `--soft-rids` | Failure warns + skips, exit 0; also `SOFT_RIDS` env |
| Force re-download | `-ForceDownload` | `--force` | Ignore cache and download again |
| Cache root | `-CacheDir` | `--cache-dir` | Default `_prebuilt_cache/` (gitignored) |
| Runtimes root | `-RuntimesRoot` | `--runtimes-root` | Default `src/Core/ZVec.NET/runtimes/` |
| Manifest | `-ManifestPath` | `--manifest` | Default `build/ci/zvec-prebuilt.json` |
| Python | `-Python` | `PYTHON` env | Python 3.8+ for extraction + validation |

Behavior:

- Archives are cached in `_prebuilt_cache/v0.9.0/`; the iOS zip is downloaded
  once and reused for `ios-arm64` + `iossimulator-arm64`.
- The **archive** SHA-256 is verified **before** extraction; a mismatch is a
  hard error (exit 1) and extraction is refused. `android-x64` can never be a
  SOFT RID.
- `runtimes/{rid}/native/` is cleaned before extracting, so stale `0.7.0`
  binaries cannot leak into the package. Only `zvec_c_api.{dll,so,dylib}` is
  extracted (ZIP `\` vs `/` is normalized, tar members are matched exactly).
- Validation uses `build/ci/zvec-prebuilt-tool.py` (no `readelf`/`objdump`
  required):
  - PE imports: no `zvec.dll` / `zvec_core.dll` / `zvec_ailego.dll`; static CRT
    is reported.
  - ELF `DT_NEEDED`: no `libzvec.so` / `libzvec_core.so` / `libzvec_ailego.so`.
  - Mach-O `LC_LOAD_DYLIB`: no `libzvec[ _core|_ailego].dylib`.
  - `android-arm64`: every ELF `PT_LOAD` `p_align >= 16384` (Android 15 16 KB).
  - Expected format/machine per RID guards against wrong-archive extraction.
  - The bash script additionally cross-checks `readelf -d` / `otool -L` when
    present; a host without them reports `SKIPPED` and relies on the Python
    validator (never a silent pass).
- NOTICE/LICENSE members are listed (and copied to
  `_prebuilt_cache/v0.9.0/licenses/`). Upstream `v0.9.0` archives ship
  `include/` + `lib/` only — a missing license file is reported as a warning,
  not a failure.
- Exit codes: `0` success (including SOFT skips), `1` non-SOFT failure,
  `2` usage/manifest/Python error.

`android-x64` remains the single source-built RID, produced by
`build/ci/build-android.sh` (NDK r26d, API 34) and consumed by
`.github/workflows/build-native-android-x64.yml`; it is staged with
`deploy-native.sh`, never fetched from an upstream archive.

## RID ship gate

Consumer-facing matrix: [README.md — Native RIDs](../../README.md#native-rids-nuget-runtimes).

`1.0.0-rc1` ships **12 RIDs**: 11 prebuilt from upstream ZVec `v0.9.0` SDK archives
plus a source-built `android-x64`:

| RID | Notes |
|-----|-------|
| `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `linux-musl-x64`, `linux-musl-arm64`, `osx-x64`, `osx-arm64` | Desktop / server prebuilts |
| `android-arm64` | Android prebuilt (16 KB ELF `PT_LOAD` alignment required) |
| `android-x64` | **Source-built** via NDK (x86_64 Android emulators) |
| `ios-arm64`, `iossimulator-arm64` | iOS device + simulator prebuilts |

`maccatalyst-arm64` is **no longer shipped** in `1.0.0-rc1` (upstream has no
archive; consumer-breaking upgrade note). `android-x64` remains supported and
is the only supplemental source-built RID; Windows/Intel MAUI emulator users
are not dropped.

## Branch / tag cheat sheet

```text
development  → daily PRs
main         → stable trunk (cut releases from here)
release/1.0  → 1.0.x maintenance (hotfixes + tags)
tag v1.0.0-rc1  → nuget.org + GitHub Packages (Version 1.0.0-rc1; Publish requires same-SHA green Pack or Packs inline)
                 → docs mike 1.0.0-rc1 + latest
# stable v1.0.0 / 1.0.0 is reserved for upstream zvec 1.0.0 (no +metadata)
```

**GitHub Packages:** Publish dual-pushes `.nupkg` (not `.snupkg`) to `nuget.pkg.github.com/{owner}`. Primary install remains nuget.org; optional consumers need a PAT with `read:packages` — see [CONTRIBUTING.md](../../CONTRIBUTING.md).

Full policy: [CONTRIBUTING.md](../../CONTRIBUTING.md) → Branching & releases.

**Local win-x64:** prefer `src/Native/ZVec.Native/_build_and_deploy.bat` (unchanged).
