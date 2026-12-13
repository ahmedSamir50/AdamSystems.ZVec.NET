# Contributing to ZVec.NET

First off, thank you for considering contributing to ZVec.NET! Our goal is to bring the blazing fast performance of Alibaba's ZVec to the .NET ecosystem, and community support makes that possible.

## Repository Architecture

This repository contains two main components:
1. **ZVec.NET (C#):** The managed .NET SDK — DI-first (`IZvecFactory` / `IZvecCollection`), async APIs, zero-allocation vector paths.
2. **ZVec.Native (C++):** CMake wrapper that builds Alibaba's official fat C API (`zvec_c_api`) from the `external/zvec` submodule.

Native code lives at `src/Native/ZVec.Native` (header: `external/zvec/src/include/zvec/c_api.h`). Windows build steps: [`src/Native/ZVec.Native/steps.md`](src/Native/ZVec.Native/steps.md).

Design details (Factory/Builder, DI, LINQ-on-results, concurrency gates): [`ZVec.NET-Project-Plan.md`](ZVec.NET-Project-Plan.md) §§3, 7, 8.4.

## Local Development Setup

Because this project relies on a native C++ engine, you cannot simply press "Run" in Visual Studio immediately. You must initialize the C++ submodules first.

1. **Clone the repository with submodules:**
   If you already cloned the repo normally, run:
   `git submodule update --init --recursive`
   *(This downloads the upstream Alibaba C++ code into `src/Native/ZVec.Native/external/zvec`.)*

2. **C++ Compilation:**
   Ensure you have CMake and a C++ compiler (Visual Studio 2026 with C++ Desktop Development workload, or GCC/Clang on Linux/macOS) installed. On Windows, follow [`src/Native/ZVec.Native/steps.md`](src/Native/ZVec.Native/steps.md) (Ninja + Scoop tools: `ninja`, `make`, `mingw`, `perl`). Quick path from Developer PowerShell for VS 2026:

   ```powershell
   cd src\Native\ZVec.Native
   .\_configure_ninja.bat
   .\_build_ninja.bat
   ```

   The DLL is written under `src/Native/ZVec.Native/build\` (e.g. `build\external\zvec\bin\zvec_c_api.dll`).

3. **Deploy win-x64 into runtimes (local):** use `src/Native/ZVec.Native/_build_and_deploy.bat` (or copy the DLL to `src/Core/ZVec.NET/runtimes/win-x64/native/`).
4. **Other RIDs / mobile:** see `build/ci/` (`build-android.sh`, `build-ios.sh`, `deploy-native.sh`) and GitHub Actions workflows. MAUI embeds matching natives via `samples/ZVec.NET.Samples.Maui/ZVec.Native.targets`.

## Branching & releases

### Topology

```mermaid
flowchart LR
  feat[feature branches]
  dev[development]
  mainNode[main]
  rel["release/1.0"]
  tagNode["tag v1.0.0-rc1"]

  feat --> dev
  dev -->|"PR merge"| mainNode
  mainNode -->|"cut release line"| rel
  rel -->|"tag for nuget.org"| tagNode
  rel -->|"merge backfixes"| mainNode
  mainNode -->|"merge"| dev
```

Hotfixes land on `release/1.0` via PR (same branch train) — see Hotfix section below; not shown as a self-loop (GitHub Mermaid).

| Branch | Role | Parent / cut from |
|--------|------|-------------------|
| **`development`** | Integration / daily work; PRs land here | — |
| **`main`** | Stable trunk after PR from `development` | Receives merges from `development` |
| **`release/1.0`** | Maintenance line for all **1.0.x** (alpha → RTM → patches) | **Cut from `main`** |
| Future | `release/1.1`, `release/2.0`, … | Each cut from `main` when that train starts |

**Default locked:** parent of every `release/*` is **`main`**, not `development`. Hotfixes go on `release/1.0`, then merge back to `main` and `development` when the fix still applies upstream.

Naming: long-lived **`release/1.0`** (not one branch per patch). Patch/prerelease bumps are **tags** on that branch (`v1.0.0-alpha.2`, `v1.0.0`, `v1.0.1`).

### Critical: branch name ≠ NuGet version

There is **no** git branch `release/1.0.0-rc1`. Contributors never “pull the version string as a branch.”

| Concept | Example | Where it lives |
|---------|---------|----------------|
| Git branch (train) | `release/1.0` | Git |
| Git tag (one ship) | `v1.0.0-rc1` | Git |
| NuGet / csproj Version | `1.0.0-rc1` | `ZVec.NET.csproj` + README |
| ZVec native pin | `zvec 0.9.0` | `PackageReleaseNotes` + README |

Do **not** append `+zvec.*` build metadata: it triggers NuGet.org’s SemVer 2.0 warning. Do **not** put TFM or branch names into the version string.

### Versions (current 1.0 train)

| Piece | Value |
|-------|--------|
| ZVec C++ pin | `0.9.0` |
| SDK SemVer | `1.0.0-rc1` |
| NuGet package | `1.0.0-rc1` |
| Current git tag | `v1.0.0-rc1` (when published) |

**Policy:** plain `1.0.0` / tag `v1.0.0` is reserved for upstream ZVec `1.0.0`. After that, SDK versions track upstream major.minor (`1.1.0`, `1.2.0`, …); SDK-only fixes use patch numbers (`1.1.1`, `1.1.2`, …).

**Upgrade:** consumers on the `1.0.0-beta.*` train move to `1.0.0-rc1` (ABI floor `0.9.0`). After publish, maintainers may optionally unlist or mark deprecated older betas on nuget.org — advise upgrade first; do not yank without notice.

### Daily work vs ship/maintain

```mermaid
flowchart TB
  feat[feature_or_bugfix_branch]
  devel[development]
  mainDaily[main]
  rel10["release/1.0"]
  t1["v1.0.0-rc1"]
  hf[hotfix_branch]
  mainShip[main]
  develShip[development]

  feat -->|"PR"| devel
  devel -->|"PR"| mainDaily
  mainDaily -->|"cut once"| rel10
  rel10 -->|"tag"| t1
  rel10 -->|"checkout base"| hf
  hf -->|"PR"| rel10
  rel10 -->|"merge back"| mainShip
  mainShip -->|"merge"| develShip
```

### Normal contributions (features / most bugs)

```text
1. git fetch && git checkout development && git pull
2. git checkout -b feature/fix-filter-null   # or bugfix/...
3. PR → development
4. Maintainer merges development → main when ready
5. release/1.0 gets the fix either by:
   - already containing it (if cut after the merge), or
   - cherry-pick / merge from main into release/1.0 if the 1.0 train still needs it
```

Contributor does **not** create a second “development” from `release/1.0`. Work off **`development`**.

Never commit directly on `main`, `development`, or `release/*` — open a PR. Only **@ahmedSamir50** may approve merges (Code Owners) and create `v*` release tags.

### Hotfix for an already-shipped 1.0 train

Bug in a published alpha/RTM on the 1.0 line:

```text
1. git fetch && git checkout release/1.0 && git pull
2. git checkout -b hotfix/1.0-null-filter
3. PR → release/1.0   (not → development)
4. On release/1.0: bump Version in csproj (e.g. `1.0.0-rc1`; no `+zvec` metadata)
5. **Local:** run `build/ci/simulate-pack.ps1` to green (Pack-parity; do not discover failures on remote Pack)
6. Tag `v1.0.0-rc1` on release/1.0 → **Publish NuGet** (reuses same-SHA green Pack, or Packs inline)
7. Merge release/1.0 → main, then main → development (so the fix is not lost)
```

If the bug is truly 1.0-only (already fixed differently upstream), leave it on `release/1.0` only.

### Multiple release trains at once

```text
release/1.0   ← hotfixes for 1.0.x customers (tags v1.0.*)
release/1.1   ← hotfixes for 1.1.x
development   ← next work (will become 1.2 or 2.0)
```

There is **one** shared `development`. Each `release/X.Y` only receives:

- its initial cut from `main`, plus
- **hotfix/** PRs aimed at that release line, plus
- selective cherry-picks from `main` when you choose to back-port.

There is **no** merge of “different development branches into different `release/X.x.x-*` branches.”

### What Actions run where

| Workflow | Runs on | Publishes to nuget.org? |
|----------|---------|-------------------------|
| `build-managed.yml` | **PRs** (+ manual dispatch) | No — core + tests only (not `samples/`) |
| `build-native-android-x64.yml` | Manual + `workflow_call` from Pack | No — source-builds the x86_64 Android RID |
| `pack.yml` | **Manual** `workflow_dispatch` only (also called by Publish if needed) | No — natives → managed with RID artifacts → pack → consumer smoke |
| `publish-nuget.yml` | tags `v*` + manual | **Yes** — nuget.org then GitHub Packages; commit must be on `release/*` |
| `docs.yml` | push to `main` / `release/*` (+ manual) | No |

**Ship flow:** PR (CI) → maintainer merge → **local `simulate-pack.ps1` green** → maintainer tags `v*` on `release/*` → **Publish NuGet** reuses a **same-SHA** Pack with `conclusion=success`, or calls Pack inline. Optional manual Pack before tag is fine but not required. No Pack on every push to `release/**`.

**Pack:** desktop natives finish → managed downloads `zvec-native-{rid}` and runs integration tests → pack (stamps `RepositoryCommit`). Pack stays gated on managed success. Mobile / optional desktop RIDs are soft-fail. PR managed CI does not wait for natives (integration Skip if missing). See [`build/ci/README.md`](build/ci/README.md).

### NuGet publish (maintainers only — not for contributors)

Contributors **never** configure nuget.org, Trusted Publishing, API keys, or GitHub Actions secrets. Only **@ahmedSamir50** ships packages.

**What contributors do:** open a PR → wait for CI → wait for maintainer review/merge. That is all.

**What the maintainer does to ship:**

1. Merge the PR into the right train (`development` or `release/1.0`).
2. Bump `<Version>` if needed.
3. Run **`pwsh -File build/ci/simulate-pack.ps1`** until green (mandatory Pack-parity gate; reuses downloaded native artifacts — do not wait an hour on remote Pack to learn).
4. Optional: manually run **Pack NuGet** on that exact commit for a green GHA badge.
5. Create/push a `v*` tag on `release/*` (tag ruleset allows only the maintainer).
6. **Publish NuGet** runs on the tag. It only accepts Pack artifacts when Pack `head_sha` equals the tag commit **and** Pack concluded **success**. Otherwise it Packs inline for that SHA. Then pushes to **nuget.org** (Trusted Publishing; primary public feed), then dual-publishes the `.nupkg` to **GitHub Packages**.
7. Prove provenance: tag SHA == Pack `headSha` == nuspec `repository` commit (see `build/ci/verify-release-provenance.sh`). Sync `release/*` → `main` → `development`.

Emergency `workflow_dispatch` with `source_run_id` still requires the **same SHA** and **success** — it cannot publish a different commit’s nupkg.

### `1.0.0-rc1` release checklist (maintainer-only; prepared, not executed)

All local gates are green. The steps below need repository/NuGet/Portal access and are **not** run by
contributors or agents; they stay blocked until @ahmedSamir50 explicitly authorizes them.

1. **Remote Pack (G8-09)** — on the release commit, Pack must produce **12/12 RIDs** (`android-x64`
   is HARD and never soft):
   ```bash
   gh workflow run pack.yml --ref release/1.0
   gh run list --workflow pack.yml --limit 1
   gh run watch <pack_run_id>
   ```
   Expected: 11 prebuilt uploads + `natives-android-x64` NDK r26d build + managed `net8.0` green +
   `NUPKG_CHECK_OK ... rids=12/12` + win/glibc/musl consumers `rc 0`.
2. **Tag + publish (G8-10)** — only after Pack is green on the **same** SHA:
   ```bash
   git tag -a v1.0.0-rc1 -m "ZVec.NET 1.0.0-rc1 (native zvec 0.9.0)" <sha>
   git push origin v1.0.0-rc1
   ```
   `publish-nuget.yml` reuses the same-SHA green Pack (or packs inline) and pushes to nuget.org then
   GitHub Packages. **Do not create/push `v1.0.0`** — it is reserved for upstream ZVec 1.0.0.
   Docs: `gh workflow run docs.yml --ref main -f version=1.0.0-rc1 -f update_latest=true`
   (deploys mike `1.0.0-rc1` + `latest`).
3. **Deprecate the beta train (G8-11)** — nuget.org **Portal → Manage Package → Deprecation**,
   message pointing to `1.0.0-rc1`: `1.0.0-beta.2`, `1.0.0-beta.3`, `1.0.0-beta.3.1`,
   `1.0.0-beta.3.2`, `1.0.0-beta.4`, `1.0.0-beta.5`, `1.0.0-beta.6`.
4. **Provenance + branch sync (G8-12)**:
   ```bash
   bash build/ci/verify-release-provenance.sh v1.0.0-rc1 <pack_run_id>
   git checkout main && git merge release/1.0 && git push origin main
   git checkout development && git merge main && git push origin development
   ```
   Then notify Alibaba ZVec via an upstream issue/discussion
   (https://github.com/alibaba/zvec/issues) linking the `v1.0.0-rc1` release and native pin `0.9.0`.
   Owner: @ahmedSamir50.

**Consumers of GitHub Packages (optional):** nuget.org remains the recommended install source. To restore from GitHub Packages instead, use a PAT with `read:packages` and a `nuget.config` such as:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <add key="github" value="https://nuget.pkg.github.com/ahmedSamir50/index.json" />
  </packageSources>
  <packageSourceCredentials>
    <github>
      <add key="Username" value="YOUR_GITHUB_USERNAME" />
      <add key="ClearTextPassword" value="YOUR_PAT_WITH_read:packages" />
    </github>
  </packageSourceCredentials>
</configuration>
```

Secrets already on the repo (`NUGET_USER`, optional `NUGET_API_KEY`) and the nuget.org Trusted Publishing policy are **private maintainer credentials**. Do not document or rotate them in PRs. If Publish 401s again, the maintainer fixes secrets/policy outside of contributor docs.

## Documentation wiki (MkDocs + mike)

Public site: https://ahmedSamir50.github.io/AdamSystems.ZVec.NET/ (project Pages; does not replace a user profile site). Versioned with **mike** (`latest` from `v*` tags, `dev` from `main`).

```powershell
# Prefer python -m on Windows (avoids broken pip.exe launchers after Python moves)
python -m pip install -r requirements-docs.txt
python -m mkdocs serve          # http://127.0.0.1:8000
python -m mkdocs build --strict # local parity (unversioned)
```

Sources live under `docs/` (`mkdocs.yml`, logo at `docs/assets/zvec-net-logo.png`). Agent map: `docs/llms.txt` and root `AGENTS.md`. Examples cover in-repo `samples/` and link out to [ZVec.Net-DemosAndPOCs](https://github.com/ahmedSamir50/ZVec.Net-DemosAndPOCs).

**Versioned deploy (CI / maintainers):** workflow `docs.yml` runs `mike deploy --push` to the **`gh-pages`** branch. Version id = git tag without leading `v` (never include `+zvec.*`). One-time: Repo Settings → Pages → **Deploy from branch `gh-pages` / root**.

**After every native submodule bump** (same PR / release checklist):

1. Re-fetch `docs/llms-full.txt` from https://zvec.org/llms-full.txt
2. Update `docs/llms-full.meta.md` (fetch date + pin)
3. Regenerate `docs/reference/native-api-coverage.md` against `c_api.h` + `NativeMethods.cs`

Do not commit `docs/llms-full.txt` or the MkDocs `site/` output.

## How to Contribute

1. **Branching:** See [Branching & releases](#branching--releases) above (`feature/*` / `bugfix/*` off **`development`**).
2. **Pull Requests:** Submit normal PRs against **`development`**. Hotfixes for a shipped line target **`release/X.Y`**.
3. **API shape:** Prefer interfaces + `AddZVec*` DI registration over new static entry points.
   - **Typed (preferred for app code):** `IZvecCollection<T>`, `ZVec.NET.Mapping` attributes, `ZVecCollectionSchemaBuilder.From<T>()`, expression filters, `AddZVecCollection<T>`. `EnsureSchema` is **additive only** (never auto-drop).
   - **Dynamic (advanced):** `IZvecCollection`, `ZVecDoc`, string field names, fluent `ZVecFilterBuilder`, `AddZVecCollection(string key, …)`.
   - Implement **complete** `type.h` enums and **all** index-param types (Hnsw, HnswRabitq, Ivf, Flat, DiskAnn, Vamana, Invert, Fts) — do not defer indexes.
4. **Coverage target:** Wrap the **Vector Database** C++ / `zvec_c_api` surface and match DB sections of [llms-full](https://zvec.org/llms-full.txt) (see plan §2.0). Do **not** implement AI Integration (embeddings, MCP, skills, model rerankers) in this package. Snapshot used for audits: `docs/llms-full.txt` (gitignored; see `docs/llms-full.meta.md`).
5. **Async & concurrency:** Public surface is async-first. P/Invoke is sync — always go through collection read/write gates. **Never** add unbounded `Task.Run` around native calls: it does not make native work non-blocking, only moves the block onto another thread-pool worker and can **worsen ASP.NET thread-pool starvation** under load. Async APIs are cancellation-aware sync wrappers; when optional gates are enabled (`MaxConcurrentNativeCalls` / `MaxConcurrentReads` > 0), honor the operation `CancellationToken` via `WaitAsync` while waiting on gates. Mid-P/Invoke cancel remains best-effort.
6. **Zero allocation:** On hot paths (`Query` / `Insert`), use `ReadOnlySpan<float>` / `ReadOnlyMemory<float>` and `MemoryHandle`. Do not introduce `new float[]` copies on vector passing paths. Typed ODM mapping is a managed edge cost — keep heavy work on the existing `ZVecDoc` native path.
7. **Enums / ABI:** Match numeric values to upstream `zvec/db/type.h` and `c_api.h`. If the C header omits a define (e.g. `HNSW_RABITQ = 4`), use the `type.h` value — do not invent new numbers. Document every enum in the project plan Appendix A.
8. **LINQ:** Apply LINQ to **results** only. Expression filters on `IZvecCollection<T>` translate to native filter strings — do **not** add a custom `IQueryable` provider over the engine.
9. **Testing:** Run the `ZVec.NET.Tests` project. Unit tests cover pure managed logic (including Mapping / typed façade). Native-backed integration/memory tests use the real `zvec_c_api` binary and **Skip** when it is not available locally or on PR/push managed CI. **Pack CI** passes `require_native` so win-x64 / linux-x64 / osx-arm64 integration tests run against CI-built artifacts (failures fail the pipeline). `NativeLibraryResolver.SetMockLibrary` is reserved for missing-path / failure-path tests only. Typed ODM overhead: `TypedOdmOverheadBench` in `ZVec.NET.Benchmarks`.

If you are unsure where to start, check the Issues tab for "good first
issue" tags!