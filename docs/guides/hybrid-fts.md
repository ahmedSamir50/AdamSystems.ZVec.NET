# Hybrid search and FTS

Prefer `includeVector: false` when you do not need result embeddings (lower latency and GC alloc). Single `Query`, `QueryGroupBy`, and `DocIterator` default to `true`; multi-query defaults to `false` (native parity — mixed vector+FTS result batches cannot carry dense vectors).

## Single vector

```csharp
var hits = col.Query(
    new ZVecQuery { FieldName = "vec", Vector = myVec },
    topk: 10,
    includeVector: false);
```

## Full-text (FTS)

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

## Multi-vector + RRF (requires ≥ 2 sub-queries)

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

## Hybrid (dense + sparse) + filter + RRF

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

## Dense + FTS + weighted rerank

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

## Filter builder (dynamic)
```csharp
using ZVec.NET.Query;

var filter = ZVecFilterBuilder.Create()
    .Where("publish_year", ZVecCompareOp.Gt, 2020)
    .And(f => f
        .Where("category", ZVecCompareOp.Eq, "fiction")
        .Or(g => g.ContainAny("tags", "AI", "ML")))
    .Build();
```

## Code-identifier filter (zvec 0.9.0)

`ZVecFtsTokenFilter.Code` maps to the native `"code"` filter and splits identifiers:
`camelCase`, acronyms, and `snake_case` (`getHTTP_response` → `gethttpresponse`, `get`, `http`,
`response`).

```csharp
var fts = new ZVecFtsIndexParam
{
    Tokenizer = ZVecFtsTokenizer.Standard,
    // "code" MUST come before "lowercase".
    Filters = [ZVecFtsTokenFilter.Code, ZVecFtsTokenFilter.Lowercase]
};
```

Phrase queries (quoted phrases in `QueryString`) against a `code`-filtered field are rejected by
native with `InvalidArgument` (`ZVecException`); use `MatchString` terms instead.

## Group-by

`QueryGroupBy` / `QueryGroupByAsync` execute through `zvec_collection_group_by_query`
(zvec 0.9.0):

```csharp
var queryVec = new float[768]; // your embedding
var groups = col.QueryGroupBy(new ZVecGroupByQuery
{
    Query = new ZVecQuery { FieldName = "vec", Vector = queryVec },
    GroupByField = "category",
    GroupSize = 3,
    Topk = 10,
    OutputFields = ["title"], // null = all fields; [] throws (C API maps count 0 to all)
    IncludeVector = false
});
```

`ZVecGroupResult.GroupByValue` is the native string form of the grouping key (numeric/boolean keys
are stringified). Typed collections expose `QueryGroupBy` returning `ZVecGroupResult<T>` with
`Hits`. Native frees each group's documents through a single `zvec_group_results_free`; the SDK
copies documents before freeing. Details: [Native API coverage](../reference/native-api-coverage.md).

## Theory / product docs

- Primers: [RRF](../concepts/rrf.md), [FTS](../concepts/fts.md)
- Upstream: [zvec.org](https://zvec.org)
