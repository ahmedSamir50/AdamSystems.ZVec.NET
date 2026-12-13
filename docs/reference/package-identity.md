# Package identity

| | `ZVec.NET` (this SDK) | `Zvec` (other NuGet) |
|---|----------------------|----------------------|
| Owner | AdamSystems | TheBitBrine |
| Surface | DI + typed ODM + sync/async | Thinner sync P/Invoke helpers |
| Vectors | `ReadOnlyMemory<float>` pin path | `float[]` |
| Indexes | HNSW / IVF / Flat / Invert + RaBitQ, DiskANN, Vamana, FTS | HNSW / IVF / Flat / Invert |
| Platforms | Desktop + Android + iOS (12 RIDs; `maccatalyst-arm64` dropped in `1.0.0-rc1`) | Desktop + Android + iOS |

Install:

```bash
dotnet add package ZVec.NET --version 1.0.0-rc1
```

NuGet: [nuget.org/packages/ZVec.NET](https://www.nuget.org/packages/ZVec.NET/)
