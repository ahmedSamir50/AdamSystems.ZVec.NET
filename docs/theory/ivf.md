# IVF

## Intuition

**Inverted File** indexes cluster the corpus into lists (coarse quantizer). At query time only \(n_{\mathrm{probe}}\) lists are scanned. Raising \(n_{\mathrm{probe}}\) trades latency for recall.

## Math

Training finds \(K\) centroids \(\{\mathbf{c}_k\}\). Each vector is assigned to its nearest centroid (list). A query \(\mathbf{q}\) probes the \(n_{\mathrm{probe}}\) closest centroids and ranks candidates inside those lists under the chosen metric.

Coarse assignment (schematic):

$$
\mathrm{list}(\mathbf{x}) = \arg\min_k \|\mathbf{x} - \mathbf{c}_k\|
$$

Exact clustering / residual PQ details follow the native ZVec implementation and product docs.

## Illustration

```mermaid
flowchart LR
  corpus[Corpus]
  train[Train centroids]
  lists[Inverted lists]
  q[Query]
  probe["Probe nprobe lists"]
  rank[Rank candidates]
  corpus --> train --> lists
  q --> probe --> lists
  lists --> rank
```

```mermaid
flowchart TB
  low["Low nprobe"]
  high["High nprobe"]
  low --> fast[Lower latency]
  low --> miss[Lower recall]
  high --> slow[Higher latency]
  high --> hit[Higher recall]
```

## Citations

- Classic IVF/IVFPQ lineage: Jégou et al., *Product Quantization for Nearest Neighbor Search* (IEEE TPAMI)
- Upstream: [zvec.org](https://zvec.org)

## ZVec.NET mapping

| Concern | SDK default / type |
|---------|-------------------|
| Build type | `ZVecIvfIndexParam` |
| Metric | `ZVecDefaults.Ivf.MetricType` = **L2** |
| `Nlist` (canonical; `CentroidsNum` is an obsolete alias) | **1024** |
| `NIters` | **10** |
| Build `UseSoar` | **false** |
| Build `Nprobe` field | **10** (`ZVecDefaults.Ivf.Nprobe`) |
| Query | `ZVecIvfQueryParams` |
| Default query \(n_{\mathrm{probe}}\) | `ZVecDefaults.Query.IvfNprobe` = **10** |
| Scale factor | `ZVecDefaults.Query.IvfScaleFactor` = **10.0** |
| Platform | All supported RIDs |

> **0.9.0 upgrade delta:** the native build changed from **256 lists / 0 iterations** to
> **1024 lists / 10 iterations**, and the default query \(n_{\mathrm{probe}}\) changed from **8**
> to **10**. These defaults match zvec `v0.9.0` `constants.h`.

Tune query `Nprobe` upward if recall is low; measure latency on your corpus.

## See also

- [Concepts: IVF](../concepts/ivf.md)
- [Metrics](metrics.md)
