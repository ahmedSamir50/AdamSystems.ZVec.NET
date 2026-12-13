# Quantization

## Intuition

Quantization stores compact codes (INT8/INT4, product codes, or RaBitQ-style bit packs) instead of full FP32 vectors to cut memory and sometimes accelerate distance. Quality depends on training, rotation, and whether the ISA path exists on the host CPU.

## Math

Scalar / integer quantization maps each coordinate (or subspace) to a small codebook. A schematic INT8 scale:

$$
\hat{x}_i = \mathrm{round}\!\left(\frac{x_i}{s}\right), \quad \hat{x}_i \in [-128, 127]
$$

**RaBitQ** and related binary/bit-quantized ANN methods trade a few bits of precision for large memory wins; see the RaBitQ literature and upstream ZVec docs for the exact coding used in the engine.

Random rotation (`EnableRotate`) can reduce axis-aligned quantization error for some INT8/INT4 pipelines.

## Illustration

```mermaid
flowchart LR
  fp32[FP32 vectors]
  train["Codebook and bits"]
  codes[Compact codes]
  search["ANN on codes then refine"]
  fp32 --> train --> codes --> search
```

## Citations

- RaBitQ library / papers referenced by upstream ZVec (see native third_party RaBitQ docs)
- Jégou et al., Product Quantization (PQ) — foundational compressed ANN
- Product docs: [zvec.org](https://zvec.org)

## ZVec.NET mapping

| Concern | SDK |
|---------|-----|
| Quantize enum | `ZVecQuantizeType` on index params |
| Default | `ZVecDefaults.Hnsw.QuantizeType` / IVF / Flat / … = **Undefined** (no quantization) |
| INT8/INT4 rotate | `EnableRotate` default **false** (`ZVecDefaults.Quantizer.EnableRotate`) |
| PQ (IVF-only) | `ZVecDefaults.Pq` = `NumChunk=8`, `NumBits=8`, `EnableRotate=false`, `FastScan=false`, `OpqIter=5`, `OpqPqIter=4` |
| HNSW-RaBitQ type | `ZVecHnswRabitqIndexParam` — defaults `M=16`, `EfConstruction=200` (**intentional divergence; upstream 50/500**), `TotalBits=7`, `NumClusters=16` |
| IVF-RaBitQ type | `ZVecIvfRabitqIndexParam` — defaults `Nlist=1024`, `TotalBits=7`, query `Nprobe=10` |
| Platform gate | RaBitQ (HNSW + IVF): Windows x64, Linux/macOS x64+ARM64, Android/iOS ARM64. Stubs elsewhere; managed SDK throws `PlatformNotSupportedException` before native. |
| HNSW-RaBitQ C API create gap | Managed create throws `NotSupportedException` — see [Native API coverage](../reference/native-api-coverage.md) |

## See also

- [Concepts: HNSW](../concepts/hnsw.md) (RaBitQ row)
- [RIDs / feature limits](../guides/rids.md)
