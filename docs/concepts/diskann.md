# DiskANN

Disk-oriented ANN for large collections that do not fit comfortably in RAM.

## When to use

- Very large corpora where the graph + compressed codes should not be fully resident
- Out-of-core / disk-backed search workloads

## ZVec.NET mapping

| Concern | Type / API |
|---------|------------|
| Build params | `ZVecDiskAnnIndexParam` (`MaxDegree=100`, `ListSize=50`, `PqChunkNum=0`, L2) |
| Query params | `ZVecDiskAnnQueryParams` (`ListSize` default **300**, `Radius`, `IsLinear`, `IsUsingRefiner`) |
| Platform gate | **Supported on every 64-bit Windows, Linux, macOS, Android, and iOS target (x64 or ARM64).** 32-bit processes throw `PlatformNotSupportedException` before native |
| I/O | Windows: overlapped I/O; Linux: optional `io_uring` / `libaio` with synchronous `pread` fallback; macOS: `pread` |
| Refiner | `IsUsingRefiner = true` is rejected with native `InvalidArgument` on an **unquantized** DiskANN index (B2) |

`ZVecDiskANNQueryParams.ScaleFactor` is intentionally absent: `DiskAnnQueryParam.scale_factor`
is C++/Python-only and is not exported by the zvec `v0.9.0` C API.

## macOS read tuning (`zvec v0.9.0` #893 / P9)

The native macOS FileReadStorage path reads two **startup-only** environment variables while the
DiskANN indexer is created. They are ignored on Windows/Linux and when a native buffer pool is
already supplied.

| Variable | Range | Default | Meaning |
|----------|-------|---------|---------|
| `ZVEC_DISKANN_READ_CACHE_MIB` | `0`–`1024` (MiB) | `32` | Read-cache budget for paged DiskANN data. `0` disables the cache. Values are clamped to the vector segment size |
| `ZVEC_DISKANN_READ_WORKERS` | `1`–`32` | `12` | Worker count for parallel batched reads |

```bash
# macOS only: 64 MiB read cache, 8 read workers
export ZVEC_DISKANN_READ_CACHE_MIB=64
export ZVEC_DISKANN_READ_WORKERS=8
```

- Non-numeric, negative, out-of-range, or empty values are rejected by native before search:
  `ZVEC_DISKANN_READ_CACHE_MIB must be an integer in [0, 1024]` or
  `ZVEC_DISKANN_READ_WORKERS must be an integer in [1, 32]`. Set/unset the variable on the process
  that opens the collection; changing it later requires a restart.
- These knobs tune the macOS page-cache read path only. They do not change recall; use `ListSize`
  and `Radius` for search quality.

## Pitfalls

- Plan capacity and path layout from upstream guidance; DiskANN is still disk-bound at high recall.
- DiskANN requires a 64-bit process. The SDK's gate is matrix-based (`ZVecPlatformRequirements`),
  not "Linux only".
- `Radius` filtering is a distance threshold (`score <= radius` for L2/negative-similarity
  distances), so it is only applied when the value is positive.

## Upstream

- [zvec.org](https://zvec.org)
- First-party math: [Theory: DiskANN](../theory/diskann.md)
- [RIDs / feature limits](../guides/rids.md)
