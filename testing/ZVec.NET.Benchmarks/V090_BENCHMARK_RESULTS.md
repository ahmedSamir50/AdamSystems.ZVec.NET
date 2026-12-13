# ZVec.NET 0.9.0 — G5-08 benchmark results (local, short jobs)

> **Status: provisional local baseline (G5-08).** These are **actual measured numbers** from one
> Windows machine, produced with BenchmarkDotNet `--job short` (3 warmup / 3 measured iterations).
> They are **not** publication numbers and are **not** copied into `README.md`; the final README
> table is owned by **G7-03 (full runs) + G8-04**. No Linux/macOS numbers were produced in this run.
> Do not compare these rows against upstream C++/Python charts — the corpora and harness differ.

## Environment (captured from BDN host info + Windows)

| Field | Value |
|---|---|
| OS | Microsoft Windows 11 Pro 10.0.26300 (64-bit) |
| CPU | 12th Gen Intel Core i7-12850HX (16 cores / 24 logical, 2.1 GHz base) |
| RAM | 68,388,900,864 bytes (~63.7 GiB) |
| Machine | Dell Precision 7770 |
| .NET SDK | 11.0.100 |
| Benchmark runtime | .NET 8.0.34, X64 RyuJIT AVX2 |
| BenchmarkDotNet | 0.14.0 |
| Native | staged `win-x64` `zvec_c_api.dll` v0.9.0 |
| Job | `--job short` (IterationCount=3, LaunchCount=1, WarmupCount=3) |

`TypedOdmOverheadBench` also emitted its baked-in `[SimpleJob(warmupCount:1, iterationCount:5)]`
job because the attribute and the CLI job both run; only the **ShortRun** rows are copied below so
every row in this file uses the same job shape.

## Exact commands (working directory `testing/ZVec.NET.Benchmarks`)

```powershell
dotnet build ZVec.NET.Benchmarks.csproj -c Release -f net8.0
dotnet run -c Release -f net8.0 --no-build --project ZVec.NET.Benchmarks.csproj -- --filter "*V090PerformanceBench*"   --job short   # 105.0 s
dotnet run -c Release -f net8.0 --no-build --project ZVec.NET.Benchmarks.csproj -- --filter "*QueryThroughputBench*"  --job short   # 53.8 s
dotnet run -c Release -f net8.0 --no-build --project ZVec.NET.Benchmarks.csproj -- --filter "*InsertThroughputBench*" --job short   # 33.4 s
dotnet run -c Release -f net8.0 --no-build --project ZVec.NET.Benchmarks.csproj -- --filter "*MemoryDiagnosisBench*"  --job short   # 42.0 s
dotnet run -c Release -f net8.0 --no-build --project ZVec.NET.Benchmarks.csproj -- --filter "*TypedOdmOverheadBench*" --job short   # 150.4 s (two jobs)
```

Artifacts: `testing/ZVec.NET.Benchmarks/BenchmarkDotNet.Artifacts/results/*-report-github.md`
(gitignored). Elapsed includes BDN child-process launch and artifact cleanup.

## V090PerformanceBench (G5-07 / G5-08)

Corpora: HNSW 2,000 docs × 128 dim (sealed with `Optimize()`), IVF/Vamana 1,000 × 128, Jieba FTS
300 docs. `Ratio` is relative to `Hnsw_Query_NoVector_Projected`.

| Method | Mean | Ratio | Allocated | Notes |
|---|---:|---:|---:|---|
| `Hnsw_Query_NoVector_Projected` | 218.7 µs | 1.00 | 7.06 KB | P4 read-only projection (`OutputFields=["content"]`, no vectors) |
| `Hnsw_Query_NoVector_AllFields` | 245.8 µs | 1.13 | 8.70 KB | P4 baseline (all scalars, no vectors) |
| `Hnsw_Query_WithVectors` | 252.7 µs | 1.16 | 15.73 KB | vector materialization contrast |
| `Hnsw_Query_Filtered` | 394.2 µs | 1.81 | 7.07 KB | P2 filtered HNSW (sealed invert `category`) |
| `Invert_SealedRange` | 377.7 µs | 1.73 | 7.11 KB | P1 sealed invert range (`rank >= 1000`) |
| `Fetch_Batch_Projected` | 132.7 µs | 0.61 | 24.69 KB | P7 32-doc batch Fetch with scalar projection |
| `GroupBy_Hnsw` | 10,507.4 µs | 48.16 | 5.31 KB | GroupBy 10 groups × 3 docs |
| `JiebaFts_Query` | 1,594.2 µs | 7.31 | 6.69 KB | P8 Jieba embedded dictionary, query `数据库` |
| `Ivf_Query_NoVector` | 357.9 µs | 1.64 | 8.06 KB | P5 IVF `Nprobe=8` |
| `Vamana_Query_NoVector` | 371.6 µs | 1.70 | 8.05 KB | P6 Vamana `EfSearch=64`, two-pass default |

## QueryThroughputBench (10k × 768 Flat, topk 10)

| Method | Mean | Ratio | Allocated |
|---|---:|---:|---:|
| `Query_Sync` (no vectors) | 3,002.8 µs | 1.00 | 6.89 KB |
| `Query_Sync_WithVectors` | 3,246.7 µs | 1.08 | 40.56 KB |
| `Query_WithFilter` | 1,461.5 µs | 0.49 | 1.79 KB |
| `Query_WarmTinyCorpus` (128 docs) | 186.6 µs | 0.06 | 6.80 KB |

## InsertThroughputBench (768 dim, batch 1000)

| Method | Mean | Allocated |
|---|---:|---:|
| `Insert_Single` | 50.28 µs/op | 1.42 KB |
| `Insert_Batch` (1 invocation = 1,000 docs) | 51,178.92 µs | 446.15 KB |

Derived from the mean (clearly labeled, not a BDN metric): ~**19,540 docs/s** for the 1,000-doc
batch on this machine. This is a short-run local number; the README >50k docs/s target must be
re-evaluated in G7-03/G8-04 before any claim is published.

## MemoryDiagnosisBench (10k × 768 Flat, topk 10)

| Method | Mean | Allocated |
|---|---:|---:|
| `Query_768Dim` (no vectors) | 4,020.11 µs | 7,054 B |
| `Query_768Dim_WithVectors` | 4,551.05 µs | 41,534 B |
| `Fetch_ScalarOnly` | 37.28 µs | 968 B |

## TypedOdmOverheadBench (ShortRun rows only; 128 docs × 768 dim)

| Method | Mean | Allocated |
|---|---:|---:|
| `Insert_Dynamic` | 35,301.2 ns | 1,440 B |
| `Insert_Typed` | 40,383.8 ns | 2,208 B |
| `Query_Dynamic` | 216,138.1 ns | 6,568 B |
| `Query_Typed` | 223,410.2 ns | 8,864 B |
| `QueryFilter_Dynamic` | 328,082.0 ns | 6,568 B |
| `QueryFilter_Typed` | 379,723.6 ns | 9,664 B |
| `Mapper_ToDoc` | 336.0 ns | 1,024 B |
| `Mapper_FromDoc` | 162.8 ns | 160 B |
| `ExpressionFilter_Translate` | 322.6 ns | 800 B |

## Gaps / risks

- **Windows-only short run.** No Linux/macOS/ARM64 numbers; P9's macOS DiskANN tuning is not
  measurable here. G7-03 must re-run on the release matrix.
- **High variance on short runs** (wide `Error`/`StdDev` columns in the BDN artifacts). Use full
  jobs for any README or marketing claim.
- **GroupBy and Jieba FTS** are the slowest local paths (10.5 ms / 1.59 ms). GroupBy cost is
  dominated by 10 groups × 3 docs materialization; FTS includes Jieba segmenting.
- **`Insert_Batch` is single-invocation** by design (batch benchmark); BDN warns about the small
  iteration count. Treat the derived docs/s as indicative only.
