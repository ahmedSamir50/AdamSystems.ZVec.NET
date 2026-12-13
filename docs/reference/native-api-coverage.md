# ZVec.NET Native API Coverage Report

Generated against `c_api.h` @ **alibaba/zvec v0.9.0** and `NativeMethods.cs` (ZVec.NET `1.0.0-rc1`).

> **0.9.0 status:** the SDK is pinned to zvec `v0.9.0`. Summary counts and the bound/missing symbol
> lists below are regenerated from the vendored `v0.9.0` header and `NativeMethods.cs`; the
> "0.9.0 additions" section records the new bindings and their managed surface.

Regenerate after each submodule bump by comparing `ZVEC_EXPORT` / `ZVEC_CALL` names in `c_api.h` to `[LibraryImport]` methods in `NativeMethods.cs`.

## Summary

| Metric | Count |
|--------|------:|
| `c_api.h` `ZVEC_EXPORT zvec_*` | 380 |
| `NativeMethods` `[LibraryImport]` | 208 |
| Name overlap | 208 |
| Coverage (overlap / c_api) | **~54.7%** |
| Orphans (in C#, not in header) | **0** |
| Missing (in header, not in C#) | 172 |

**Open schema binding:** `ZVecFactory.Open` / `OpenAsync` call `zvec_collection_get_schema` and marshal via `NativeSchemaMarshaller`. Covered by **OpenSchemaBindingIntegrationTests**.

**Header-parity gate:** `NativeMethodsHeaderParityTests` asserts all **208/208** `[LibraryImport]`
names exist in the vendored `v0.9.0` `c_api.h` with matching parameter counts; `NativeExportExistsTests`
resolves every import in the staged `win-x64` binary.

## Blocker — HNSW-RaBitQ index create (C API gap)

`ZVEC_INDEX_TYPE_HNSW_RABITQ` is defined, but `zvec_index_params_create` has **no** matching case (falls through to Flat). There are no `set_hnsw_rabitq_*` exports; `set_hnsw_params` only accepts `HnswIndexParams`. Managed `ZVecHnswRabitqIndexParam` throws `NotSupportedException` before calling create. Python uses the C++ binding path.

## Carried bindings — IVF-RaBitQ, DocIterator, Vamana two-pass

- **IVF-RaBitQ** index/query params and attach helpers are bound. The native RaBitQ runtime follows
  the `v0.9.0` platform matrix (Windows x64, Linux/macOS x64+ARM64, Android/iOS ARM64); other targets
  ship stub libraries while the C API symbols remain in the binary.
- **DocIterator** — `zvec_iterator_options_*`, `zvec_collection_create_iterator`, `zvec_doc_iterator_next`, `zvec_doc_iterator_close` bound; managed `ZVecDocIterator` / `Iterate()`.
- **Vamana two-pass** — `zvec_index_params_set_vamana_two_pass_build` bound.
- **FTS ngram** — tokenizer string `"ngram"` plus extra-param keys; not a new C export.

IVF-RaBitQ per-field query **setters** (`set_nprobe`, `set_radius`, `set_is_linear`, `set_is_using_refiner`) appear in the missing list below. That is **not** a functional gap: `zvec_query_params_ivf_rabitq_create` already takes those four arguments; managed code only needs `set_scale_factor` after create.

## Historical decisions superseded in 0.9.0 (not missing C bindings)

These were accurate for `v0.7.0` but are **no longer gaps** in the `v0.9.0` pin:

- **Uniform UINT7/UINT8/UINT4 and PQ** — `ZVecQuantizeType.UniformUint7/8/4 = 5/6/7` and `Pq = 8`
  are passed through `zvec_index_params_set_quantize_type` (values from `type.h`, not `c_api.h`
  macros); PQ also has `zvec_index_params_{set,get}_quantizer_pq`.
- **Grouped search** — bound in `v0.9.0` (`zvec_collection_group_by_query`, `zvec_group_results_free`).
- **Collection flush, projections, IO backend diagnostics** — all bound in `v0.9.0`.
- **Jieba global dictionary C APIs** — **removed upstream** (`zvec_config_data_{set,get}_jieba_dict_dir`,
  `zvec_{set,get}_default_jieba_dict_dir`); the dictionary and HMM are embedded in the native library.
  `NativeMethods` has zero Jieba global-dict imports.
- C++ public API PascalCase → snake_case — C export names unchanged
- HNSW graph build from original-vector provider — no C export
- Thread-pool CPU affinity opt-in — C++ default; no C toggle
- RaBitQ AVX2/AVX512 dispatch, DiskANN ARM64 I/O, smaller dylibs, storage/FTS/Vamana fixes — inherited by pinning `v0.9.0`

## 0.9.0 additions (bound)

ZVec.NET `0.9.0` binds 13 new `v0.9.0` C exports:

- **Grouped search** — `zvec_collection_group_by_query`, `zvec_group_results_free`,
  `zvec_group_result_t`, plus `zvec_group_by_vector_query_set_output_fields`. Managed surface:
  `IZvecCollection.QueryGroupBy` / `QueryGroupByAsync` → `IReadOnlyList<ZVecGroupResult>`, typed
  `ZVecGroupResult<T>`. **FFI ownership:** `zvec_group_results_free` frees every group's
  `group_by_value` and every group's `docs` via `zvec_docs_free`; managed code copies documents with
  `CollectionNativeContext.UnmarshalDocsBorrowed` and never frees per group.
- **IVF PQ4/PQ8 + FastScan + OPQ** — `zvec_index_params_set_quantizer_pq` /
  `zvec_index_params_get_quantizer_pq`, `zvec_pq_quantizer_params_t`, `ZVEC_QUANTIZE_TYPE_PQ = 8`,
  `ZVecPqQuantizerParams` / `ZVecIvfIndexParam.PqParams`. Native sequence is `set_metric_type` →
  `set_quantize_type(PQ)` → `set_quantizer_pq`. **HNSW-PQ is not exposed in 0.9.0; custom PQ/OPQ is
  IVF-only** (PQ on HNSW/Flat/Vamana/DiskANN throws `ArgumentException`).
- **Quantization enums** — `ZVecQuantizeType.UniformUint7/8/4 = 5/6/7` are `type.h` values passed
  through `zvec_index_params_set_quantize_type` (not `c_api.h` macros).
- **`VECTOR_UINT8` (`= 28`)** — field metadata parity only. Native's dense-vector range is
  `VECTOR_BINARY32..VECTOR_INT16` (20–27), so a `VectorUint8` field **cannot carry a vector index
  param** and is rejected by native schema validation; native DML also has no `VECTOR_UINT8` case.
  **Metadata create/read (no index param) is supported; document insert/query is unsupported.**
  `includeVector: false` returns normally; `includeVector: true` throws `NotSupportedException`.
- **FTS `"code"` filter** — `ZVecFtsTokenFilter.Code = 3`, must precede `"lowercase"`; phrase
  `QueryString` on `code` fields returns `InvalidArgument`.
- **Collection flush / schema sizing / projections** — `zvec_collection_flush`,
  `zvec_collection_schema_set_max_doc_count_per_segment` (`[1000, INT32_MAX]`),
  `zvec_vector_query_set_output_fields`, `zvec_multi_query_set_output_fields`,
  `zvec_multi_query_set_include_vector`.
- **DiskANN I/O diagnostics** — `zvec_get_io_backend_type`, `zvec_get_io_backend_type_name`,
  `zvec_get_io_backend_description` → `IZvecFactory.GetIoBackendInfo()`. Returned strings are
  thread-local and copied immediately.
- **Index-param getters (defaults verification)** — `zvec_index_params_get_ivf_params`,
  `zvec_index_params_get_invert_params`, `zvec_index_params_get_vamana_two_pass_build`,
  `zvec_index_params_get_hnsw_m`, `zvec_index_params_get_hnsw_ef_construction` are bound and used
  by `IvfDefaultsIntegrationTests` to prove the 0.9.0 defaults (IVF `1024/10/false`, range
  optimization on, Vamana two-pass on, HNSW `16/200`) and the `CentroidsNum` alias reach native
  state.

### Output-fields asymmetry (source-verified in `c_api.cc`)

| Surface | `null` | `[]` |
|---|---|---|
| Single `Query` (`:5672`), `GroupBy` (`:6185`), `Fetch` (`:7565`) | all fields | **all fields** (maps to `nullopt`) → SDK throws `ArgumentException` |
| `MultiQuery` (`:6476`) | all fields | 0 scalar fields (IDs + scores) |
| `DocIterator` (`:7624`) | all fields | 0 scalar fields (IDs + scores) |

### C++/Python-only (not in `c_api.h`)

- `DiskAnnQueryParam.scale_factor`, `QueryParams::scale_factor` on HNSW/Vamana/HNSW-RaBitQ — the
  C API only exports `scale_factor` on IVF, IVF-RaBitQ, and Flat.
- HNSW graph build from original-vector provider; Turbo RaBitQ (reverted upstream) — no public
  managed API.
- `query_internal_ids()` / `resolve_internal_ids()` — C++ only, not exported.

## Platform matrix (0.9.0)

RaBitQ: Windows x64, Linux/macOS x64+ARM64, Android/iOS ARM64. **Stub libraries** on Windows ARM64,
Android/iOS x64, and 32-bit → managed `PlatformNotSupportedException`. DiskANN: every 64-bit
Windows/Linux/macOS/Android/iOS target.

## Orphans (must be empty after fixes)

None.

## Signature policy

Every remaining `[LibraryImport]` must match `c_api.h` (name + parameter shape). No critical/non-critical tiers.

## Bound symbols (208)

- `zvec_check_version`
- `zvec_collection_add_column`
- `zvec_collection_alter_column`
- `zvec_collection_close`
- `zvec_collection_create_and_open`
- `zvec_collection_create_index`
- `zvec_collection_create_iterator`
- `zvec_collection_delete`
- `zvec_collection_delete_by_filter`
- `zvec_collection_delete_with_results`
- `zvec_collection_destroy`
- `zvec_collection_drop_column`
- `zvec_collection_drop_index`
- `zvec_collection_fetch`
- `zvec_collection_flush`
- `zvec_collection_get_schema`
- `zvec_collection_get_stats`
- `zvec_collection_group_by_query`
- `zvec_collection_insert`
- `zvec_collection_insert_with_results`
- `zvec_collection_multi_query`
- `zvec_collection_open`
- `zvec_collection_optimize`
- `zvec_collection_options_create`
- `zvec_collection_options_set_enable_mmap`
- `zvec_collection_options_set_read_only`
- `zvec_collection_query`
- `zvec_collection_schema_add_field`
- `zvec_collection_schema_create`
- `zvec_collection_schema_destroy`
- `zvec_collection_schema_get_forward_fields`
- `zvec_collection_schema_get_max_doc_count_per_segment`
- `zvec_collection_schema_get_name`
- `zvec_collection_schema_get_vector_fields`
- `zvec_collection_schema_set_max_doc_count_per_segment`
- `zvec_collection_stats_destroy`
- `zvec_collection_stats_get_doc_count`
- `zvec_collection_stats_get_index_completeness`
- `zvec_collection_stats_get_index_count`
- `zvec_collection_stats_get_index_name`
- `zvec_collection_update`
- `zvec_collection_update_with_results`
- `zvec_collection_upsert`
- `zvec_collection_upsert_with_results`
- `zvec_config_data_create`
- `zvec_config_data_destroy`
- `zvec_config_data_set_log_config`
- `zvec_config_data_set_memory_limit`
- `zvec_config_data_set_query_thread_count`
- `zvec_config_log_create_console`
- `zvec_config_log_create_file`
- `zvec_config_log_destroy`
- `zvec_doc_add_field_by_value`
- `zvec_doc_create`
- `zvec_doc_destroy`
- `zvec_doc_get_field_names`
- `zvec_doc_get_field_value_copy`
- `zvec_doc_get_field_value_pointer`
- `zvec_doc_get_pk_copy`
- `zvec_doc_get_score`
- `zvec_doc_iterator_close`
- `zvec_doc_iterator_next`
- `zvec_doc_set_pk`
- `zvec_doc_set_score`
- `zvec_docs_free`
- `zvec_field_schema_create`
- `zvec_field_schema_destroy`
- `zvec_field_schema_get_data_type`
- `zvec_field_schema_get_dimension`
- `zvec_field_schema_get_name`
- `zvec_field_schema_is_nullable`
- `zvec_field_schema_set_index_params`
- `zvec_free`
- `zvec_free_str_array`
- `zvec_fts_create`
- `zvec_fts_destroy`
- `zvec_fts_set_match_string`
- `zvec_fts_set_query_string`
- `zvec_get_io_backend_description`
- `zvec_get_io_backend_type`
- `zvec_get_io_backend_type_name`
- `zvec_get_last_error`
- `zvec_get_last_error_details`
- `zvec_get_version`
- `zvec_get_version_major`
- `zvec_get_version_minor`
- `zvec_get_version_patch`
- `zvec_group_by_vector_query_create`
- `zvec_group_by_vector_query_destroy`
- `zvec_group_by_vector_query_set_diskann_params`
- `zvec_group_by_vector_query_set_field_name`
- `zvec_group_by_vector_query_set_filter`
- `zvec_group_by_vector_query_set_flat_params`
- `zvec_group_by_vector_query_set_group_by_field_name`
- `zvec_group_by_vector_query_set_group_count`
- `zvec_group_by_vector_query_set_hnsw_params`
- `zvec_group_by_vector_query_set_include_vector`
- `zvec_group_by_vector_query_set_ivf_params`
- `zvec_group_by_vector_query_set_ivf_rabitq_params`
- `zvec_group_by_vector_query_set_output_fields`
- `zvec_group_by_vector_query_set_query_vector`
- `zvec_group_by_vector_query_set_topk_per_group`
- `zvec_group_by_vector_query_set_vamana_params`
- `zvec_group_results_free`
- `zvec_index_params_create`
- `zvec_index_params_destroy`
- `zvec_index_params_get_hnsw_ef_construction`
- `zvec_index_params_get_hnsw_m`
- `zvec_index_params_get_invert_params`
- `zvec_index_params_get_ivf_params`
- `zvec_index_params_get_quantizer_pq`
- `zvec_index_params_get_vamana_two_pass_build`
- `zvec_index_params_set_diskann_params`
- `zvec_index_params_set_fts_params`
- `zvec_index_params_set_hnsw_params`
- `zvec_index_params_set_invert_params`
- `zvec_index_params_set_ivf_params`
- `zvec_index_params_set_ivf_rabitq_params`
- `zvec_index_params_set_metric_type`
- `zvec_index_params_set_quantize_type`
- `zvec_index_params_set_quantizer_enable_rotate`
- `zvec_index_params_set_quantizer_pq`
- `zvec_index_params_set_vamana_params`
- `zvec_index_params_set_vamana_two_pass_build`
- `zvec_initialize`
- `zvec_iterator_options_create`
- `zvec_iterator_options_destroy`
- `zvec_iterator_options_set_include_vector`
- `zvec_iterator_options_set_output_fields`
- `zvec_multi_query_add_sub_query`
- `zvec_multi_query_create`
- `zvec_multi_query_destroy`
- `zvec_multi_query_set_filter`
- `zvec_multi_query_set_include_vector`
- `zvec_multi_query_set_output_fields`
- `zvec_multi_query_set_rerank_rrf`
- `zvec_multi_query_set_rerank_weighted`
- `zvec_multi_query_set_topk`
- `zvec_query_params_diskann_create`
- `zvec_query_params_diskann_destroy`
- `zvec_query_params_diskann_set_is_linear`
- `zvec_query_params_diskann_set_is_using_refiner`
- `zvec_query_params_diskann_set_list_size`
- `zvec_query_params_diskann_set_radius`
- `zvec_query_params_flat_create`
- `zvec_query_params_flat_destroy`
- `zvec_query_params_flat_set_is_linear`
- `zvec_query_params_flat_set_is_using_refiner`
- `zvec_query_params_flat_set_radius`
- `zvec_query_params_flat_set_scale_factor`
- `zvec_query_params_fts_create`
- `zvec_query_params_fts_destroy`
- `zvec_query_params_hnsw_create`
- `zvec_query_params_hnsw_destroy`
- `zvec_query_params_hnsw_set_ef`
- `zvec_query_params_hnsw_set_is_linear`
- `zvec_query_params_hnsw_set_is_using_refiner`
- `zvec_query_params_hnsw_set_radius`
- `zvec_query_params_ivf_create`
- `zvec_query_params_ivf_destroy`
- `zvec_query_params_ivf_rabitq_create`
- `zvec_query_params_ivf_rabitq_destroy`
- `zvec_query_params_ivf_rabitq_set_scale_factor`
- `zvec_query_params_ivf_set_is_linear`
- `zvec_query_params_ivf_set_is_using_refiner`
- `zvec_query_params_ivf_set_nprobe`
- `zvec_query_params_ivf_set_radius`
- `zvec_query_params_ivf_set_scale_factor`
- `zvec_query_params_vamana_create`
- `zvec_query_params_vamana_destroy`
- `zvec_query_params_vamana_set_ef_search`
- `zvec_query_params_vamana_set_is_linear`
- `zvec_query_params_vamana_set_is_using_refiner`
- `zvec_query_params_vamana_set_radius`
- `zvec_shutdown`
- `zvec_string_array_add`
- `zvec_string_array_create`
- `zvec_string_array_destroy`
- `zvec_sub_query_create`
- `zvec_sub_query_destroy`
- `zvec_sub_query_set_diskann_params`
- `zvec_sub_query_set_field_name`
- `zvec_sub_query_set_flat_params`
- `zvec_sub_query_set_fts`
- `zvec_sub_query_set_fts_params`
- `zvec_sub_query_set_hnsw_params`
- `zvec_sub_query_set_ivf_params`
- `zvec_sub_query_set_ivf_rabitq_params`
- `zvec_sub_query_set_query_vector`
- `zvec_sub_query_set_sparse_vector`
- `zvec_sub_query_set_vamana_params`
- `zvec_vector_query_create`
- `zvec_vector_query_destroy`
- `zvec_vector_query_set_diskann_params`
- `zvec_vector_query_set_field_name`
- `zvec_vector_query_set_filter`
- `zvec_vector_query_set_flat_params`
- `zvec_vector_query_set_fts`
- `zvec_vector_query_set_fts_params`
- `zvec_vector_query_set_hnsw_params`
- `zvec_vector_query_set_include_vector`
- `zvec_vector_query_set_ivf_params`
- `zvec_vector_query_set_ivf_rabitq_params`
- `zvec_vector_query_set_output_fields`
- `zvec_vector_query_set_query_vector`
- `zvec_vector_query_set_topk`
- `zvec_vector_query_set_vamana_params`
- `zvec_write_results_free`

## Missing symbols (172)

Every remaining `ZVEC_EXPORT` below is unbound. Most are low-level helpers or options plumbing;
the functional gaps that matter to consumers are documented above (HNSW-RaBitQ create,
`VECTOR_UINT8` DML, single sparse-vector query, output-fields asymmetry). No orphan imports exist.
Coverage is `208 / 380 = 54.7%`.

- `zvec_bin_create`
- `zvec_byte_array_create`
- `zvec_byte_array_destroy`
- `zvec_clear_error`
- `zvec_collection_get_options`
- `zvec_collection_options_destroy`
- `zvec_collection_options_get_enable_mmap`
- `zvec_collection_options_get_max_buffer_size`
- `zvec_collection_options_get_read_only`
- `zvec_collection_options_set_max_buffer_size`
- `zvec_collection_schema_add_index`
- `zvec_collection_schema_alter_field`
- `zvec_collection_schema_drop_field`
- `zvec_collection_schema_drop_index`
- `zvec_collection_schema_get_all_field_names`
- `zvec_collection_schema_get_field`
- `zvec_collection_schema_get_forward_field`
- `zvec_collection_schema_get_forward_field_names`
- `zvec_collection_schema_get_forward_field_names_with_index`
- `zvec_collection_schema_get_forward_fields_with_index`
- `zvec_collection_schema_get_vector_field`
- `zvec_collection_schema_has_field`
- `zvec_collection_schema_has_index`
- `zvec_collection_schema_set_name`
- `zvec_collection_schema_validate`
- `zvec_config_data_get_brute_force_by_keys_ratio`
- `zvec_config_data_get_fts_brute_force_by_keys_ratio`
- `zvec_config_data_get_invert_to_forward_scan_ratio`
- `zvec_config_data_get_log_type`
- `zvec_config_data_get_memory_limit`
- `zvec_config_data_get_optimize_thread_count`
- `zvec_config_data_get_query_thread_count`
- `zvec_config_data_set_brute_force_by_keys_ratio`
- `zvec_config_data_set_fts_brute_force_by_keys_ratio`
- `zvec_config_data_set_invert_to_forward_scan_ratio`
- `zvec_config_data_set_optimize_thread_count`
- `zvec_config_log_get_basename`
- `zvec_config_log_get_dir`
- `zvec_config_log_get_file_size`
- `zvec_config_log_get_level`
- `zvec_config_log_get_overdue_days`
- `zvec_config_log_is_file_type`
- `zvec_config_log_set_basename`
- `zvec_config_log_set_dir`
- `zvec_config_log_set_file_size`
- `zvec_config_log_set_level`
- `zvec_config_log_set_overdue_days`
- `zvec_data_type_to_string`
- `zvec_doc_add_field_by_struct`
- `zvec_doc_clear`
- `zvec_doc_deserialize`
- `zvec_doc_get_doc_id`
- `zvec_doc_get_field_count`
- `zvec_doc_get_field_value_basic`
- `zvec_doc_get_operator`
- `zvec_doc_get_pk_pointer`
- `zvec_doc_has_field`
- `zvec_doc_has_field_value`
- `zvec_doc_is_empty`
- `zvec_doc_is_field_null`
- `zvec_doc_memory_usage`
- `zvec_doc_merge`
- `zvec_doc_remove_field`
- `zvec_doc_serialize`
- `zvec_doc_set_doc_id`
- `zvec_doc_set_field_null`
- `zvec_doc_set_operator`
- `zvec_doc_to_detail_string`
- `zvec_error_code_to_string`
- `zvec_field_schema_get_element_data_size`
- `zvec_field_schema_get_element_data_type`
- `zvec_field_schema_get_index_params`
- `zvec_field_schema_get_index_type`
- `zvec_field_schema_has_index`
- `zvec_field_schema_has_invert_index`
- `zvec_field_schema_is_array_type`
- `zvec_field_schema_is_dense_vector`
- `zvec_field_schema_is_sparse_vector`
- `zvec_field_schema_is_vector_field`
- `zvec_field_schema_set_data_type`
- `zvec_field_schema_set_dimension`
- `zvec_field_schema_set_name`
- `zvec_field_schema_set_nullable`
- `zvec_field_schema_validate`
- `zvec_float_array_create`
- `zvec_float_array_destroy`
- `zvec_free_field_schema`
- `zvec_free_string`
- `zvec_free_uint8_array`
- `zvec_fts_get_match_string`
- `zvec_fts_get_query_string`
- `zvec_group_by_vector_query_get_field_name`
- `zvec_group_by_vector_query_get_filter`
- `zvec_group_by_vector_query_get_group_by_field_name`
- `zvec_group_by_vector_query_get_group_count`
- `zvec_group_by_vector_query_get_include_vector`
- `zvec_group_by_vector_query_get_output_fields`
- `zvec_group_by_vector_query_get_topk_per_group`
- `zvec_group_by_vector_query_set_query_params`
- `zvec_index_params_get_diskann_list_size`
- `zvec_index_params_get_diskann_max_degree`
- `zvec_index_params_get_diskann_pq_chunk_num`
- `zvec_index_params_get_fts_params`
- `zvec_index_params_get_ivf_rabitq_params`
- `zvec_index_params_get_metric_type`
- `zvec_index_params_get_quantize_type`
- `zvec_index_params_get_quantizer_enable_rotate`
- `zvec_index_params_get_type`
- `zvec_index_params_get_vamana_params`
- `zvec_index_type_to_string`
- `zvec_int64_array_create`
- `zvec_int64_array_destroy`
- `zvec_is_initialized`
- `zvec_malloc`
- `zvec_metric_type_to_string`
- `zvec_multi_query_get_filter`
- `zvec_multi_query_get_include_vector`
- `zvec_multi_query_get_output_fields`
- `zvec_multi_query_get_sub_query_count`
- `zvec_multi_query_get_topk`
- `zvec_query_params_diskann_get_is_linear`
- `zvec_query_params_diskann_get_is_using_refiner`
- `zvec_query_params_diskann_get_list_size`
- `zvec_query_params_diskann_get_radius`
- `zvec_query_params_flat_get_is_linear`
- `zvec_query_params_flat_get_is_using_refiner`
- `zvec_query_params_flat_get_radius`
- `zvec_query_params_flat_get_scale_factor`
- `zvec_query_params_fts_get_default_operator`
- `zvec_query_params_fts_set_default_operator`
- `zvec_query_params_hnsw_get_ef`
- `zvec_query_params_hnsw_get_is_linear`
- `zvec_query_params_hnsw_get_is_using_refiner`
- `zvec_query_params_hnsw_get_radius`
- `zvec_query_params_ivf_get_is_linear`
- `zvec_query_params_ivf_get_is_using_refiner`
- `zvec_query_params_ivf_get_nprobe`
- `zvec_query_params_ivf_get_radius`
- `zvec_query_params_ivf_get_scale_factor`
- `zvec_query_params_ivf_rabitq_get_is_linear`
- `zvec_query_params_ivf_rabitq_get_is_using_refiner`
- `zvec_query_params_ivf_rabitq_get_nprobe`
- `zvec_query_params_ivf_rabitq_get_radius`
- `zvec_query_params_ivf_rabitq_get_scale_factor`
- `zvec_query_params_ivf_rabitq_set_is_linear`
- `zvec_query_params_ivf_rabitq_set_is_using_refiner`
- `zvec_query_params_ivf_rabitq_set_nprobe`
- `zvec_query_params_ivf_rabitq_set_radius`
- `zvec_query_params_vamana_get_ef_search`
- `zvec_query_params_vamana_get_is_linear`
- `zvec_query_params_vamana_get_is_using_refiner`
- `zvec_query_params_vamana_get_radius`
- `zvec_string_c_str`
- `zvec_string_compare`
- `zvec_string_copy`
- `zvec_string_create`
- `zvec_string_create_from_view`
- `zvec_string_length`
- `zvec_sub_query_get_field_name`
- `zvec_sub_query_get_num_candidates`
- `zvec_sub_query_set_num_candidates`
- `zvec_sub_query_set_sparse_indices`
- `zvec_sub_query_set_sparse_values`
- `zvec_vector_query_get_field_name`
- `zvec_vector_query_get_filter`
- `zvec_vector_query_get_fts`
- `zvec_vector_query_get_include_doc_id`
- `zvec_vector_query_get_include_vector`
- `zvec_vector_query_get_output_fields`
- `zvec_vector_query_get_topk`
- `zvec_vector_query_set_include_doc_id`
- `zvec_vector_query_set_query_params`
