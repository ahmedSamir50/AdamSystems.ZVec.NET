# ZVec.NET

[![NuGet](https://img.shields.io/nuget/v/ZVec.NET.svg)](https://www.nuget.org/packages/ZVec.NET/)
[![Docs](https://img.shields.io/badge/docs-GitHub%20Pages-blue.svg)](https://ahmedSamir50.github.io/AdamSystems.ZVec.NET/)
[![License: Apache-2.0](https://img.shields.io/badge/license-Apache%202.0-blue.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-8%20%7C%209%20%7C%2010-512bd4.svg)](https://dotnet.microsoft.com/)

> **Release candidate 1** — `1.0.0-rc1` (native pin ZVec `0.9.0`). Native AOT compatible. PackageId **`ZVec.NET`** on nuget.org (tag `v1.0.0-rc1`). This release candidate supersedes the `1.0.0-beta.x` train; stable `1.0.0` is reserved for upstream ZVec `1.0.0`. See [Migrating from `1.0.0-beta.x`](#migrating-from-100-betax). Distinct from the unrelated NuGet package named [`Zvec`](https://www.nuget.org/packages/Zvec).

**Production .NET SDK for [Alibaba ZVec](https://github.com/alibaba/zvec)** — DI, typed ODM, async, SafeHandles, full indexes/FTS, and mobile RIDs. Not a thin P/Invoke wrapper.

**Host demos:** [samples/](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/tree/main/samples) — ASP.NET Minimal API, **MAUI Blazor Hybrid** (offline/edge RAG), and Console. See [samples/README.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/samples/README.md).

**Docs:** [GitHub Pages wiki](https://ahmedSamir50.github.io/AdamSystems.ZVec.NET/) ([local preview](docs/README.md) via `mkdocs serve`).

## Contents

- [Why ZVec.NET?](#why-zvecnet)
- [Requirements](#requirements)
- [Quick Start](#quick-start)
- [Host patterns](#host-patterns)
- [Architecture](#architecture)
- [API Overview](#api-overview)
- [Samples](#samples)
- [Performance](#performance)
- [Troubleshooting](#troubleshooting)
- [Versioning](#versioning)
- [Project structure](#project-structure)
- [Contributing](#contributing)
- [License](#license)
- [Links](#links)

---

## Why ZVec.NET?

| Feature | What it means for you |
|---------|----------------------|
| **DI-first for hosts** | `AddZVec()` / `AddZVecCollection<T>()` — ASP.NET Core, MAUI, Blazor Server out of the box |
| **Typed ODM** | Map POCOs with `ZVec.NET.Mapping` — schema `From<T>()`, expression filters, typed CRUD/DDL without magic field strings |
| **Sync + Async APIs** | Lowest-latency sync for batch jobs; async `ValueTask` for ASP.NET Core (cooperative cancel; no thread-pool offload today) |
| **Pin-based vector pipelines** | `ReadOnlyMemory<float>` on hot paths — no intermediate `float[]` copies on the query pin path |
| **Safe native lifecycle** | Collection handles owned by `SafeZvecHandle` (close-only); `Dispose` closes, `Destroy` deletes then closes; `Shutdown` disposes all tracked open collections before `zvec_shutdown` |
| **Cross-platform natives** | Single NuGet `ZVec.NET` with `runtimes/{rid}/native/` for **12 RIDs** — Windows x64/ARM64, Linux glibc+musl x64/ARM64, macOS x64/ARM64, Android ARM64/source-built x64, iOS device/simulator ARM64 |
| **Native AOT ready** | `<IsAotCompatible>true</IsAotCompatible>` — publish AOT without IL warnings; consumer POCOs need no annotations |
| **Full ZVec DB coverage** | HNSW, Flat, IVF, IVF-RaBitQ, DiskANN, Vamana, Invert, FTS indexes; hybrid search; schema evolution; in-DB RRF/Weighted rerankers (HNSW-RaBitQ params are a `0.9.0` C API gap — see [Index Types](#index-types)) |
| **Idiomatic C#** | .NET naming guidelines, `ValueTask`, `CancellationToken`, fluent builders |

### Compared to NuGet package `Zvec`

Both wrap Alibaba ZVec. Prefer **`ZVec.NET`** for ASP.NET / MAUI / app code; the other package is a thinner sync P/Invoke surface.

| | `Zvec` ([TheBitBrine](https://www.nuget.org/packages/Zvec)) | `ZVec.NET` (this package) |
|---|---|---|
| Surface | Sync P/Invoke helpers | DI + typed ODM + sync/async |
| Vectors | `float[]` | `ReadOnlyMemory<float>` pin path |
| Indexes | HNSW / IVF / Flat / Invert | + IVF-RaBitQ, DiskANN, Vamana, FTS |
| Platforms | Desktop + Android + iOS | **12 RIDs** (desktop + Android + iOS; `net8` / `net9` / `net10`) |
| Lifecycle | Dispose each document | SafeHandle collections; factory shutdown |

Install this SDK as **`ZVec.NET`** — not `Zvec`.

---

## Requirements

| Requirement | Detail |
|-------------|--------|
| **.NET** | TFMs `net8.0`, `net9.0`, `net10.0` (LTS floor: .NET 8) |
| **PackageId** | **`ZVec.NET`** (not [`Zvec`](https://www.nuget.org/packages/Zvec)) |
| **Native RID** | Matching `runtimes/{rid}/native/` binary in the package (see below) |
| **Samples** | [.NET 10 SDK](https://dotnet.microsoft.com/download) only; not shipped in the NuGet package |
| **Out of scope** | Blazor WebAssembly (no native RID) |

**Owner on nuget.org:** [AdamSystems](https://www.nuget.org/profiles/AdamSystems). **Source:** [ahmedSamir50/AdamSystems.ZVec.NET](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET).

### Native RIDs (NuGet `runtimes/`)

Managed TFMs are `net8.0` / `net9.0` / `net10.0` (samples need .NET 10). Natives ship under `runtimes/{rid}/native/`.

This release ships **12 RIDs**: **11 prebuilt** upstream ZVec `v0.9.0` SDK archives, hash-pinned in [`build/ci/zvec-prebuilt.json`](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/build/ci/zvec-prebuilt.json), plus a **source-built `android-x64`** (NDK r26d, API 34) because upstream publishes no x86_64 Android archive. Engineering detail: [build/ci/README.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/build/ci/README.md#rid-ship-gate).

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
| `android-arm64` | `libzvec_c_api.so` | Upstream prebuilt | Ship |
| `android-x64` | `libzvec_c_api.so` | **Source-built** (NDK r26d, API 34) | Ship (x86_64 emulators) |
| `ios-arm64` | `libzvec_c_api.dylib` | Upstream prebuilt | Ship |
| `iossimulator-arm64` | `libzvec_c_api.dylib` | Upstream prebuilt | Ship |

**Dropped in `1.0.0-rc1`:** `maccatalyst-arm64` — upstream `v0.9.0` publishes no Mac Catalyst archive. This is the only consumer-breaking RID change; MAUI apps targeting Mac Catalyst must stay on the `1.0.0-beta.x` train or ship their own native binary.

#### Never supported / feature limits (not a RID packaging issue)

| Item | Why |
|------|-----|
| **Blazor WebAssembly** | No native `zvec_c_api` RID |
| **HNSW-RaBitQ on Windows ARM64 / Android-iOS x64 / 32-bit** | Upstream builds RaBitQ for Windows x64, Linux/macOS x64+ARM64, and Android/iOS ARM64; stub libraries elsewhere. SDK throws `PlatformNotSupportedException` before native call — see [Index Types](#index-types) |
| **DiskANN on 32-bit** | DiskANN requires a 64-bit Windows/Linux/macOS/Android/iOS process; libaio/io_uring are optional (pread fallback). Same SDK gate — see [Index Types](#index-types) |

Package size grows with each RID. Pack enforces a **250 MiB** package cap; the published 12-RID `1.0.0-rc1` package is **161.21 MiB** (169,036,340 bytes in Pack, 169,049,430 bytes on nuget.org after repository signing) — comfortably under the cap.

---

## Quick Start

### Install

```bash
dotnet add package ZVec.NET --version 1.0.0-rc1
```

Version scheme: plain SemVer `1.0.0-rc1`; the native pin (`zvec 0.9.0`) is in the release notes, **not** appended as `+metadata` (that triggers NuGet.org’s SemVer 2.0 warning). TFMs are `lib/net8.0` … `lib/net10.0` — **not** encoded in the version string. Local tests Skip if the native for your RID is missing; Pack CI requires pack-required RID natives. Managed CI / `simulate-pack` run tests on **net8.0** only (LTS floor); the package still ships net8/net9/net10.

#### Migrating from `1.0.0-beta.x`

`1.0.0-rc1` is **release candidate 1** and the successor to the `1.0.0-beta.x` train; it wraps upstream ZVec `0.9.0` (native pin recorded in release notes). SemVer orders `1.0.0-rc1` **above** every `1.0.0-beta.*`, so this is an upgrade, not a downgrade:

```bash
dotnet add package ZVec.NET --version 1.0.0-rc1
# while the RC is prerelease, `--prerelease` also resolves 1.0.0-rc1
```

After publication, all seven `1.0.0-beta.*` versions are being deprecated on nuget.org in favor of `1.0.0-rc1` (portal action in progress):

`1.0.0-beta.2`, `1.0.0-beta.3`, `1.0.0-beta.3.1`, `1.0.0-beta.3.2`, `1.0.0-beta.4`, `1.0.0-beta.5`, `1.0.0-beta.6`

Upgrade notes:

- **Defaults changed:** IVF builds now use `Nlist=1024`, `NIters=10`, `Nprobe=10` (was `256`/`0`/`8`); Invert `EnableRangeOptimization=true`; Vamana `TwoPassBuild=true`; PQ defaults `8/8/false/false/5/4`. HNSW/HNSW-RaBitQ intentionally stay `M=16, EfConstruction=200`.
- **Interfaces:** `QueryGroupBy`/`QueryGroupByAsync` now return `ZVecGroupResult`/`ZVecGroupResult<T>` instead of `ZVecDoc` (source and binary break — recompile consumers). Additive members (`Flush`, `GetIoBackendInfo`, projection `Fetch`/`Query` overloads) ship throwing default interface implementations so custom 0.8.x source implementations still compile.
- **RIDs:** `maccatalyst-arm64` is dropped; `win-arm64`, `linux-musl-x64`, `linux-musl-arm64` are added; `android-x64` remains source-built.
- Full detail: [CHANGELOG.md](CHANGELOG.md).

### Two APIs

| API | When to use |
|-----|-------------|
| **Typed (recommended)** | `IZvecCollection<T>`, `ZVecCollectionSchemaBuilder.From<T>()`, `AddZVecCollection<T>`, expression filters (`p => p.Category == x`). Compile-time field safety via `ZVec.NET.Mapping`. |
| **Dynamic (escape hatch)** | `IZvecCollection`, `ZVecDoc`, string field names, `ZVecFilterBuilder.Where("…")`, `AddZVecCollection("key", …)`. Tooling, dynamic schemas, parity with Python/Node shapes. |

Typed is a thin façade over dynamic (`IZvecCollection<T>.Untyped`).

**DDL note:** native `add_column` / typed `EnsureSchema` only add **nullable numeric** columns. Put string/array fields in the create-time schema.

### Console / script (typed — shortest path)

```csharp
using ZVec.NET;
using ZVec.NET.Mapping;

using var factory = new ZVecFactory();
factory.Initialize(new ZVecOptions { LogLevel = ZVecLogLevel.Warn });

var path = "/tmp/products";
var schema = ZVecCollectionSchemaBuilder.From<Product>().Build();
using var untyped = factory.CreateAndOpen(path, schema);
using IZvecCollection<Product> products = new ZVecCollection<Product>(untyped);

products.Insert(new Product
{
    Id = "p1",
    Title = "Hello ZVec",
    Category = "demo",
    Year = 2026,
    Embedding = new float[768]
});

var queryVec = new float[768]; // your embedding for the query
var hits = products.Query(p => p.Embedding, queryVec, topK: 10, filter: p => p.Category == "demo");
foreach (var hit in hits)
    Console.WriteLine($"{hit.Record.Id} (score: {hit.Score:F4})");

// Later / after restart: Open loads Schema from on-disk metadata (no schema argument).
using var reopened = factory.Open(path);
using IZvecCollection<Product> again = new ZVecCollection<Product>(reopened);
var doc = again.Fetch("p1"); // Title / Category present — not Id+Score only
_ = reopened.Schema;         // non-null; bound for unmarshalling
```

### Document model (`Product`)

```csharp
using ZVec.NET.Mapping;

public sealed class Product
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public int Year { get; set; }

    [ZVecVector(768, Metric = ZVecMetricType.Cosine, M = 32, EfConstruction = 256)]
    public ReadOnlyMemory<float> Embedding { get; set; }
}
```

`Product` is a plain document POCO — it does **not** implement `IZvecCollection`. Inject / hold `IZvecCollection<Product>`. Schema comes from `ZVecCollectionSchemaBuilder.From<Product>()` / `AddZVecCollection<Product>`.

| Member | Required? | Rule |
|--------|-----------|------|
| Identity | Yes (exactly one) | Convention: public `string Id` / `ID`, **or** `[ZVecId]` |
| Vector properties | **Yes** `[ZVecVector(dim, …)]` | Dimension / metric / index cannot be inferred from `ReadOnlyMemory<float>` alone |
| Scalar properties | Usually none | Mapped by property name + CLR type; optional `[ZVecField("storageName")]` / `Nullable` |
| Skip a property | `[ZVecIgnore]` | |
| Collection name | Optional `[ZVecCollection("name")]` | Defaults to the CLR type name |

### Typed filters

Expression filters on `IZvecCollection<T>` compile to native filter strings via `ZVecExpressionFilter` (same engine as `DeleteByFilter`). Property names use the mapped storage name (`[ZVecField]` overrides apply).

```csharp
products.Query(p => p.Embedding, queryVec, topK: 10, filter: p => p.Category == "demo");
products.Query(p => p.Embedding, queryVec, topK: 10, filter: p => p.Year > 2020);
products.Query(p => p.Embedding, queryVec, topK: 10,
    filter: p => p.Category == "ai" && p.Year >= 2020);
products.DeleteByFilter(p => p.Category == "expired");
```

| Supported | Ops / shapes |
|-----------|----------------|
| Compare | `==` `!=` `<` `<=` `>` `>=` (constant on either side) |
| Boolean | `&&` `\|\|` `!`, nested parentheses |
| Null | `== null` / `!= null` → `IsNull` / `IsNotNull` |
| Values | string, bool, int/long/float/double (and similar numerics) |

**Unsupported** (throws `ZVecException`): method calls (`StartsWith`, `Contains`, …), indexers, or anything that is not a comparison / boolean tree. Escape hatch:

```csharp
using ZVec.NET.Query;

products.Untyped.Query(
    new ZVecQuery { FieldName = "Embedding", Vector = queryVec },
    topk: 10,
    filter: ZVecFilterBuilder.Create().Where("Category", ZVecCompareOp.Eq, "demo"));
```

---

## Host patterns

### ASP.NET Core / Blazor Server (typed)

```csharp
// Program.cs
using ZVec.NET;
using ZVec.NET.DependencyInjection;
using ZVec.NET.Mapping;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddZVec(options =>
{
    options.LogLevel = ZVecLogLevel.Warn;
    options.QueryThreads = -1;
    options.MemoryLimitMb = 512;
});

// OpenMode default = OpenOrCreate (restart-safe). Override with CreateOnly / OpenOnly if needed.
builder.Services.AddZVecCollection<Product>(options =>
{
    options.Path = "/data/products";
    options.EnableMmap = true;
});

var app = builder.Build();
```

```csharp
// Inject anywhere
public class ProductService(IZvecCollection<Product> products)
{
    public async Task<IReadOnlyList<ZVecHit<Product>>> SearchAsync(
        ReadOnlyMemory<float> queryVector,
        string? category = null)
    {
        return await products.QueryAsync(
            p => p.Embedding,
            queryVector,
            topK: 10,
            filter: category is null ? null : p => p.Category == category);
    }
}
```

### Configuration (`appsettings.json`)

`AddZVec(IConfiguration)` binds the **`ZVec`** section to `ZVecOptions`:

```json
{
  "ZVec": {
    "LogLevel": "Warn",
    "QueryThreads": -1,
    "MemoryLimitMb": 512,
    "MaxConcurrentNativeCalls": 0
  }
}
```

```csharp
builder.Services.AddZVec(builder.Configuration);
// or: builder.Services.AddZVec(builder.Configuration.GetSection("ZVec"));
```

### Create vs Open (restart-safe collections)

Upstream `CreateAndOpen` **throws if the path already exists** (same as Python/Node). There is no native `open_or_create`. ZVec.NET adds managed `OpenOrCreate` and defaults DI to it.

| API | Behavior |
|-----|----------|
| `factory.CreateAndOpen(path, schema)` | Create new collection; fails if path exists |
| `factory.Open(path)` | Open existing; loads schema from on-disk metadata |
| `factory.OpenOrCreate(path, schema)` | Open if path has content; otherwise create |
| `AddZVecCollection<T>(… OpenMode = OpenOrCreate)` | DI default — **restart-safe** |
| `AddZVecCollection<T>(… OpenMode = CreateOnly)` | DI → `CreateAndOpen` |
| `AddZVecCollection<T>(… OpenMode = OpenOnly)` | DI → `Open` |

```csharp
builder.Services.AddZVecCollection<Product>(options =>
{
    options.Path = "/data/products";
    options.OpenMode = ZVecCollectionOpenMode.OpenOrCreate; // default
});
```

```csharp
using var col = factory.OpenOrCreate(path, schema, options);
```

### Keyed dynamic collection

```csharp
builder.Services.AddZVecCollection("products", options =>
{
    options.Path = "/data/products";
    options.OpenMode = ZVecCollectionOpenMode.OpenOnly;
});
```

### Native lifecycle

Treat `IZvecFactory` as a **process singleton**: prefer one `Initialize` per process and call `Shutdown` once at host stop. Repeated init/shutdown cycles work but add overhead; DI host shutdown handles this automatically.

Use `NativeTeardownPolicy.Suppress` only when abandoning native handles at process exit (rare).

### Health checks

`ZVecHealthCheck` reports whether the registered `IZvecFactory` is initialized:

```csharp
using ZVec.NET.DependencyInjection;

builder.Services.AddHealthChecks()
    .AddCheck<ZVecHealthCheck>("zvec");
```

Requires a package that provides `AddHealthChecks()` (e.g. `Microsoft.Extensions.Diagnostics.HealthChecks`).

### MAUI / offline edge

Same DI surface as ASP.NET (`AddZVec` + `AddZVecCollection<T>`). For a full offline/edge RAG host (LM Studio + Gemma), see [samples/ZVec.NET.Samples.Maui](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/tree/main/samples/ZVec.NET.Samples.Maui) and [samples/README.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/samples/README.md) (prerequisites, models, datasets). Embeddings and chat are **sample host** concerns — not part of the NuGet DB SDK.

### Advanced / dynamic (`ZVecDoc`)

```csharp
using ZVec.NET.Query;

var queryVec = new float[768]; // your embedding for the query
using var col = factory.CreateAndOpen("/tmp/docs", new ZVecCollectionSchemaBuilder("docs")
    .AddField("title", ZVecDataType.String)
    .AddVector("vec", ZVecDataType.VectorFp32, 768, new ZVecHnswIndexParam())
    .Build());

col.Insert(ZVecDoc.Create("doc1",
    denseVectors: new Dictionary<string, ReadOnlyMemory<float>> { ["vec"] = queryVec },
    fields: new Dictionary<string, object> { ["title"] = "Hello" }));

var docs = col.Query(
    new ZVecQuery { FieldName = "vec", Vector = queryVec },
    topk: 10,
    filter: ZVecFilterBuilder.Create().Where("title", ZVecCompareOp.Eq, "Hello"),
    includeVector: false);
```

---

## Architecture

ZVec.NET is built for thread-safe use against the native engine:

1. **Instance-based factory:** `ZVecFactory` tracks its own state and open collection handles. A process-wide `lock` ensures exactly-once native library initialization (`zvec_initialize`).
2. **Collection lifecycle:** Open collections own a `SafeZvecHandle`. `Dispose` closes (data preserved); `Destroy` deletes on-disk data then closes. `Destroy` after `Dispose` throws `ObjectDisposedException`. `ZVecFactory.Shutdown` disposes every tracked open collection before native shutdown.
3. **Optional throttles:** `MaxConcurrentNativeCalls` / `MaxConcurrentReads` use `SemaphoreSlim` when > 0; `0` means unlimited. Native ZVec is already thread-safe.
4. **Zero-copy pipelines:** Hot paths pin `ReadOnlyMemory<float>` and pass pointers to native code.

```
┌────────────────────────────────────────────────────┐
│        Consumer (ASP.NET Core / MAUI / Console)     │
│     DI: AddZVec / AddZVecCollection<T> (typed ODM) │
└───────────────────────┬────────────────────────────┘
                        │
          ┌─────────────▼──────────────┐
          │   ZVec.NET SDK             │
          │  IZvecFactory / IZvecCollection[T] │
          │  Mapping (attrs, mapper, expr) │
          │  Builders / DTOs / DI        │
          ├──────────────────────────────┤
          │  Collection*Ops + CallGate   │
          │  SafeZvecHandle + P/Invoke   │
          └─────────────┬──────────────┘
                        │  Flat C ABI
          ┌─────────────▼──────────────┐
          │  zvec_c_api → ZVec C++ Core │
          └────────────────────────────┘
```

---

## API Overview

### Index Types

| Index | Use Case | SDK Type | Platform notes |
|-------|----------|----------|----------------|
| **HNSW** | General-purpose ANN | `ZVecHnswIndexParam` | All supported RIDs |
| **Flat** | Exact search (small datasets) | `ZVecFlatIndexParam` | All supported RIDs |
| **IVF** | Clustered ANN | `ZVecIvfIndexParam` | All supported RIDs |
| **HNSW-RaBitQ** | Quantized HNSW | `ZVecHnswRabitqIndexParam` | Windows x64, Linux/macOS x64+ARM64, Android/iOS ARM64. **C API gap:** HNSW-RaBitQ index params are not constructible via `zvec_index_params_create` in `v0.9.0`, so the SDK still throws `NotSupportedException` for this type. |
| **DiskANN** | Disk-based ANN | `ZVecDiskAnnIndexParam` | Every 64-bit Windows/Linux/macOS/Android/iOS target (x64 or ARM64). libaio/io_uring optional; pread fallback. SDK throws `PlatformNotSupportedException` on 32-bit. |
| **Vamana** | Graph-based ANN | `ZVecVamanaIndexParam` | All supported RIDs |
| **Invert** | Scalar field index | `ZVecInvertIndexParam` | All supported RIDs |
| **FTS** | Full-text search | `ZVecFtsIndexParam` | All supported RIDs |

#### `1.0.0-rc1` API additions

| Area | Surface / note |
|------|----------------|
| **Grouped search** | `QueryGroupBy` / `QueryGroupByAsync` → `IReadOnlyList<ZVecGroupResult>`; typed `ZVecGroupResult<T>`. `GroupByValue` is native's string form of the grouping key. |
| **IVF PQ4/PQ8 + FastScan + OPQ** | `ZVecQuantizeType.Pq`, `ZVecPqQuantizerParams`, `ZVecIvfIndexParam.PqParams`. **IVF-only** in 0.9.0 (HNSW-PQ has no C API constructor); `NumBits=4` requires `dimension % NumChunk == 0`. |
| **Uniform UINT4/7/8** | `ZVecQuantizeType.UniformUint4/7/8`; L2 metric only. |
| **Collection flush** | `Flush()` / `FlushAsync()` on DDL and typed interfaces; durable before a read-only reopen. |
| **Projection** | `OutputFields` on Query/GroupBy/Fetch/MultiQuery/DocIterator plus `Fetch` overloads. `null` = all fields; `[]` = IDs+scores only on MultiQuery/DocIterator, throws on single Query/GroupBy/Fetch. |
| **I/O diagnostics** | `IZvecFactory.GetIoBackendInfo()` → `Pread`, `Libaio`, `IoUring`, `WindowsOverlapped`. |
| **Segment sizing** | `max_doc_count_per_segment` in `[1000, int.MaxValue]`, default `10_000_000`. |

#### Defaults in ZVec `0.9.0`

Aligned with upstream `constants.h`, except one intentional divergence:

| Area | Default |
|------|---------|
| **IVF** | `Nlist=1024`, `NIters=10`, `Nprobe=10`, `UseSoar=false` |
| **Invert** | `EnableRangeOptimization=true` (cached scalar range bitmaps) |
| **Vamana** | `TwoPassBuild=true` |
| **PQ (IVF only)** | `NumChunk=8`, `NumBits=8`, `EnableRotate=false`, `FastScan=false`, `OpqIter=5`, `OpqPqIter=4` |
| **HNSW / HNSW-RaBitQ (intentional divergence)** | `M=16`, `EfConstruction=200` vs upstream `50`/`500` — lighter memory/build footprint for embedded and edge hosts. Query `EfSearch=300` matches upstream. Set `M`/`EfConstruction` explicitly for upstream-equivalent builds. |

`ZVecIvfIndexParam.Nlist` is canonical; `CentroidsNum` is an obsolete alias forwarding to the same backing field.

### Query Modes

Prefer `includeVector: false` when you do not need result embeddings (lower latency and GC alloc). Single `Query`, `QueryGroupBy`, and `DocIterator` default to `true`; multi-query defaults to `false` (native parity — mixed vector+FTS batches cannot carry dense vectors).

**Single vector**

```csharp
var hits = col.Query(
    new ZVecQuery { FieldName = "vec", Vector = myVec },
    topk: 10,
    includeVector: false);
```

**Full-text (FTS)**

```csharp
var hits = col.Query(
    new ZVecQuery
    {
        FieldName = "content",
        Fts = new ZVecFtsQuery { QueryString = "search terms" }
    },
    topk: 10,
    includeVector: false);
```

**Multi-vector + RRF rerank** (requires ≥ 2 sub-queries)

```csharp
var hits = col.Query(
    [
        new ZVecQuery { FieldName = "title_vec", Vector = titleVec },
        new ZVecQuery { FieldName = "body_vec", Vector = bodyVec }
    ],
    topk: 10,
    reranker: new ZVecRrfReranker { TopN = 10 },
    includeVector: false);
```

**Hybrid (dense + sparse) + filter + RRF**

```csharp
var denseQ = new ZVecQuery { FieldName = "vector1", Vector = dense };
var sparseQ = new ZVecQuery
{
    FieldName = "sparse1",
    SparseVector = new Dictionary<int, float> { [0] = 1.0f, [3] = 0.5f }
};
var filter = ZVecFilterBuilder.Create()
    .Where("category", ZVecCompareOp.Eq, "demo");
var hits = col.Query(
    [denseQ, sparseQ],
    topk: 5,
    reranker: new ZVecRrfReranker { TopN = 5 },
    filter: filter,
    includeVector: false);
```

**Dense + FTS + weighted rerank**

```csharp
var hits = col.Query(
    [
        new ZVecQuery { FieldName = "vec", Vector = dense },
        new ZVecQuery
        {
            FieldName = "content",
            Fts = new ZVecFtsQuery { QueryString = "zvec maui" }
        }
    ],
    topk: 10,
    reranker: new ZVecWeightedReranker
    {
        TopN = 10,
        Weights = new Dictionary<string, float>
        {
            ["vec"] = 0.7f,
            ["content"] = 0.3f
        }
    },
    includeVector: false);
```

**Filtered (typed)** — `products.Query(p => p.Embedding, queryVec, topK: 10, filter: p => p.Year > 2020)`

**Filtered (dynamic)** — `col.Query(query, topk: 10, filter: ZVecFilterBuilder.Create().Where("year", ZVecCompareOp.Gt, 2020))`

**Query-by-id** — set `ZVecQuery.DocumentId` to load that document’s embedding (extra managed `Fetch`), then search. Result docs already include IDs from native.

**Group-by** — `QueryGroupBy` / `QueryGroupByAsync` execute `zvec_collection_group_by_query` and return `ZVecGroupResult` (or `ZVecGroupResult<T>` on typed collections):

```csharp
var queryVec = new float[768]; // your embedding
var groups = col.QueryGroupBy(new ZVecGroupByQuery
{
    GroupByField = "category",
    GroupSize = 2,
    Topk = 10,
    OutputFields = ["title"], // null = all scalar fields; [] throws
    IncludeVector = false,
    Query = new ZVecQuery { FieldName = "embedding", Vector = queryVec }
});

foreach (var group in groups)
    Console.WriteLine($"{group.GroupByValue}: {group.Docs.Count} docs");
```

`GroupByValue` is native's string form of the grouping key (numeric/boolean keys are stringified).

### CRUD (typed)

```csharp
products.Insert(product);
products.Upsert(product);
products.Update(product);
products.Delete("p1");
products.DeleteByFilter(p => p.Category == "expired");
Product? single = products.Fetch("p1");
```

### Schema Evolution (DDL)

```csharp
// Typed — EnsureSchema adds missing scalar columns only (never drops).
// Native add_column supports nullable numeric types; string columns belong in create schema.
await products.EnsureSchemaAsync();
await products.DropColumnAsync(p => p.Year); // explicit destructive
await products.CreateIndexAsync(p => p.Year, new ZVecInvertIndexParam());

// Dynamic escape hatch
col.AddColumn(new ZVecFieldSchema { Name = "rating", DataType = ZVecDataType.Float, Nullable = true }, "0.0");
col.DropColumn("legacy_field");
col.Optimize();
```

### Filter Builder

Immutable AST builder — one `Create()`, nest with lambdas, call `Build()` (or pass the builder to `Query` overloads):

```csharp
using ZVec.NET.Query;

var filter = ZVecFilterBuilder.Create()
    .Where("publish_year", ZVecCompareOp.Gt, 2020)
    .And(f => f
        .Where("category", ZVecCompareOp.Eq, "fiction")
        .Or(g => g.ContainAny("tags", "AI", "ML")))
    .Build();

// -> publish_year > 2020 AND (category = "fiction" OR tags CONTAIN_ANY ("AI", "ML"))
// Native list syntax uses parentheses, not square brackets.
```

### Sync + Async

Every mutating/querying operation exposes both sync and async variants. Async methods are **cancellation-aware wrappers** around synchronous native P/Invoke (they complete on the caller thread — not a thread-pool offload). When optional throttles are enabled (`MaxConcurrentNativeCalls` / `MaxConcurrentReads` > 0), async paths await the gate with `WaitAsync` (cancelable); after the gate is acquired, P/Invoke still runs synchronously on the continuation thread.

```csharp
var results = col.Query(query, topk: 10, includeVector: false);
var results = await col.QueryAsync(query, topk: 10, includeVector: false, ct: ct);
```

**ASP.NET Core guidance:** For heavy batch insert/optimize workloads, prefer the **sync** APIs on a dedicated worker (`BackgroundService`, channel consumer, or your own bounded queue) rather than unbounded `Task.Run` per request. Use `MaxConcurrentNativeCalls` only when you must **bound** how many threads may block in P/Invoke at once (`0` = unlimited). Do not wrap every SDK call in `Task.Run`.

---

## Samples

Host apps under [`samples/`](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/tree/main/samples) — **not** in the NuGet package; never gates packaging CI. All sample projects target **.NET 10**.

| Project | Role |
|---------|------|
| `ZVec.NET.Samples.Maui` | Flagship — Status + RAG + Search + Recommend (AppData + mmap) |
| `ZVec.NET.Samples.AspNet` | Minimal API parity (status, hints, models, seed, query) |
| `ZVec.NET.Samples.Console` | Interactive menu + CLI shortcuts |
| `ZVec.NET.Samples.Shared` | Shared helpers (not a package) |

```bash
dotnet build samples/ZVec.NET.Samples.slnx
dotnet run --project samples/ZVec.NET.Samples.Console
```

Prerequisites (LM Studio, natives, datasets): [samples/README.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/samples/README.md).

---

## Performance

Workload for primary numbers: **768-dim Flat**, `win-x64`, native ZVec `v0.6.0`, .NET 8.0.29, Intel Core i7-8850H, BenchmarkDotNet **medium** job (2026-07-28, clean re-run). Query/memory benches seed **10_000** docs; insert batch size **1000**. Primary latency / alloc benches use **`includeVector: false`**.

> **Provenance:** these primary numbers are the last clean **medium**-job run on that older native/machine and are intentionally **kept unchanged** for `1.0.0-rc1`; a quiet full `0.9.0` re-run was not possible on the release laptop. `testing/ZVec.NET.Benchmarks/V090_BENCHMARK_RESULTS.md` holds **provisional short-run** `0.9.0` data (loaded machine, not publishable and not copied here).

Official engine scale (VectorDBBench, Cohere 1M/10M): [zvec.org benchmarks](https://zvec.org/en/docs/db/benchmarks/) — not apples-to-apples with the 10k Flat binding suite.

### Binding suite: .NET vs Python vs Node.js (same machine, 10k Flat)

| Metric | .NET (ours) | Python | Node.js |
|--------|-------------|--------|---------|
| Warm query (128 docs, topk=10, no result vectors) | **0.369 ms** (median 0.368 ms) | 0.414 ms | 1.594 ms |
| Query (10k docs, topk=10, no result vectors) | **3.63 ms** | 4.33 ms | 4.103 ms |
| Batch insert (1000 docs) | **~16.4k docs/sec** | ~7.1k docs/sec | ~5.8k docs/sec |
| GC alloc / query (no result vectors) | **6.9 KB** | n/a | n/a |
| GC alloc / query (with topk vectors) | **40.6 KB** | n/a | n/a |

### Measured suite (primary, .NET BDN medium)

| Method | Mean | Allocated |
|--------|------|----------:|
| `Query_Sync` (10k, no vectors) | 3.63 ms | 6.9 KB |
| `Query_Sync_WithVectors` (10k) | 3.66 ms | 40.6 KB |
| `Query_WithFilter` (10k, no vectors) | 1.87 ms | 1.8 KB |
| `Query_WarmTinyCorpus` (128, no vectors) | 369 µs | 6.8 KB |
| `Insert_Batch` (1000 docs) | 61.0 ms | 446 KB |
| `Fetch_ScalarOnly` | 256 µs | 968 B |

**Typed ODM:** wall time ≈ dynamic `ZVecDoc` on insert/query (native dominates); expect **more managed allocations** per op (`TypedOdmOverheadBench`).

### How to reproduce

```bash
# Full suite (README numbers — medium job)
dotnet run -c Release --project testing/ZVec.NET.Benchmarks -- -j medium -f *

# Subsets
dotnet run -c Release --project testing/ZVec.NET.Benchmarks -- -j medium -f *QueryThroughputBench*
dotnet run -c Release --project testing/ZVec.NET.Benchmarks -- -j medium -f *MemoryDiagnosisBench*
dotnet run -c Release --project testing/ZVec.NET.Benchmarks -- -j medium -f *InsertThroughputBench*
dotnet run -c Release --project testing/ZVec.NET.Benchmarks --filter *TypedOdmOverheadBench*
```

Job names are lowercase (`medium` / `short`). Classes: `QueryThroughputBench`, `MemoryDiagnosisBench`, `InsertThroughputBench`, `VectorMarshallingBench`, `FilterParsingBench`, `TypedOdmOverheadBench`, `EngineScaleReferenceBench`, plus legacy `ZVecPerformanceBenchmarks` (128-dim smoke — not the primary baseline).

---

## Troubleshooting

| Symptom | Likely cause / fix |
|---------|-------------------|
| `DllNotFoundException` / native load failure | Host RID not in the nupkg, or local `runtimes/{rid}/native/` is empty. Check [supported vs not-yet RIDs](#native-rids-nuget-runtimes). Use a shipped RID, or build/deploy natives (see [CONTRIBUTING.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/CONTRIBUTING.md)). |
| `ZVecAbiMismatchException` | Native ABI below floor or major mismatch. Use the package whose release notes pin the matching `zvec_c_api` version. |
| Create fails: path already exists | Use `factory.Open` / `OpenMode = OpenOnly`, or `factory.OpenOrCreate` / default DI `OpenOrCreate`. |
| Linux process exit 139 on stop | Fixed (log-config double-free after ownership transfer, [#619](https://github.com/alibaba/zvec/issues/619)); `1.0.0-rc1` includes the fix and the SDK no longer destroys log config after `zvec_config_data_set_log_config`. Ensure factory `Shutdown` / DI host stop. Do not try/catch SIGSEGV. |
| `PlatformNotSupportedException` (RaBitQ) | RaBitQ is built for Windows x64, Linux/macOS x64+ARM64, and Android/iOS ARM64; stub elsewhere ([feature limits](#never-supported--feature-limits-not-a-rid-packaging-issue)). |
| `PlatformNotSupportedException` (DiskANN) | DiskANN requires a 64-bit Windows/Linux/macOS/Android/iOS process ([feature limits](#never-supported--feature-limits-not-a-rid-packaging-issue)). |
| IL2070/IL2091/IL3050 warnings during AOT publish | `1.0.0-rc1` is AOT-clean: `net10.0`/`win-x64` `PublishAot=true` publishes with **0** such warnings. Warnings from your own code mean missing `[DynamicallyAccessedMembers]` annotations; consumer POCOs need none for typed ODM. |
| Expression filter throws | Method calls / unsupported shapes — use `ZVecFilterBuilder` or `products.Untyped`. |
| Empty scalars after Open | Schema should load from on-disk metadata; if an old broken folder remains, delete the collection path once and recreate. |
| Samples won’t run | Need .NET 10 SDK + local native for your RID; see [samples/README.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/samples/README.md). |

---

## Versioning

| What | Format | Example |
|------|--------|---------|
| **SDK version** | SemVer | `1.0.0-rc1` |
| **ZVec native pin** | Release notes / README | `zvec 0.9.0` |
| **.NET target** | TFM + `lib/` folder | `net8.0` (LTS) |
| **ABI floor** | `ZVecNativeAbi` | Minimum `0.9.0`, same major |
| **Git tag** | `v` + SemVer | `v1.0.0-rc1` |
| **Git branch (train)** | `release/1.0` | 1.0.x line |

NuGet version example: `1.0.0-rc1`. No `+build` metadata: it triggers NuGet.org’s SemVer 2.0 warning. Do **not** put TFM or branch names into the version string. There is **no** branch named `release/1.0.0-rc1`.

**Version policy:** this release is `1.0.0-rc1`; plain `1.0.0` / tag `v1.0.0` is reserved for upstream ZVec `1.0.0`. After that, SDK versions track upstream **major.minor** (`1.1.0`, `1.2.0`, …); SDK-only fixes use **patch** numbers (`1.1.1`, `1.1.2`, …). No `+zvec` metadata. See [Migrating from `1.0.0-beta.x`](#migrating-from-100-betax).

At startup the ABI gate requires:
1. `zvec_check_version(MinimumMajor, MinimumMinor, MinimumPatch)` (native ≥ minimum), **and**
2. `zvec_get_version_major() == MinimumMajor` (same major).

A mismatch throws `ZVecAbiMismatchException`.

Branching topology, hotfix flow, and tag-only nuget.org publish: [CONTRIBUTING.md — Branching & releases](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/CONTRIBUTING.md#branching--releases).

### Releasing (maintainers)

1. Local Pack-parity: `pwsh -File build/ci/simulate-pack.ps1` must be green before any remote Pack or tag.
2. Push annotated tag `v*` on `release/*` only — Publish dual-publishes to nuget.org then GitHub Packages, using Pack artifacts only when Pack `head_sha` matches the tag and Pack succeeded.
3. Prove provenance with `build/ci/verify-release-provenance.sh` (tag SHA vs Pack vs nuspec). No secrets belong in docs or PRs.

---

## Project structure

```
ZVec.NET/
├── src/Core/ZVec.NET/          # Published assembly (PackageId: ZVec.NET)
├── src/Native/ZVec.Native/     # CMake → upstream zvec_c_api (+ submodule)
├── testing/                    # xUnit tests + BenchmarkDotNet
├── samples/                    # Host demos (.NET 10; not in NuGet)
├── build/                      # .snk + CI scripts
├── ZVec.NET.slnx               # Core + tests + benchmarks
└── samples/ZVec.NET.Samples.slnx
```

---

## Contributing

We welcome contributions! Please read [CONTRIBUTING.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/CONTRIBUTING.md) for:

- Local development setup (C++ submodule init + CMake build)
- Branching (`development` → `main` → `release/1.0` → tag)
- API shape guidelines (DI-first, typed ODM preferred, full `type.h` enum coverage)
- Zero-allocation rules on hot paths
- Testing approach (real native library; tests Skip when the DLL is unavailable)

---

## License

[Apache License 2.0](LICENSE) — same license as [upstream ZVec](https://github.com/alibaba/zvec/blob/main/LICENSE). See [NOTICE](NOTICE) for attribution.

---

## Links

- **ZVec.NET docs (GitHub Pages):** [ahmedSamir50.github.io/AdamSystems.ZVec.NET](https://ahmedSamir50.github.io/AdamSystems.ZVec.NET/)
- **ZVec (upstream):** [github.com/alibaba/zvec](https://github.com/alibaba/zvec)
- **ZVec docs:** [zvec.org](https://zvec.org)
- **Samples (in-repo hosts):** [samples/README.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/samples/README.md) · [wiki Examples](https://ahmedSamir50.github.io/AdamSystems.ZVec.NET/examples/)
- **Demos & POCs (external):** [ZVec.Net-DemosAndPOCs](https://github.com/ahmedSamir50/ZVec.Net-DemosAndPOCs)
- **Contributing:** [CONTRIBUTING.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/CONTRIBUTING.md)
- **Project Plan:** [ZVec.NET-Project-Plan.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/ZVec.NET-Project-Plan.md)
- **Implementation Epics:** [ZVec.NET-Implementation-Plan.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/ZVec.NET-Implementation-Plan.md)
- **NuGet:** [nuget.org/packages/ZVec.NET](https://www.nuget.org/packages/ZVec.NET/)
