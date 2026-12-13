# llms-full.txt metadata

| Field | Value |
|-------|--------|
| **Source** | https://zvec.org/llms-full.txt |
| **Fetched (UTC)** | 2026-12-13 |
| **Intended native pin** | alibaba/zvec **v0.9.0** (ZVec.NET `1.0.0-rc1`) |
| **Local path** | `docs/llms-full.txt` (gitignored — re-fetch locally) |
| **Site nav** | Not published (audit artifact only) |

## Refresh

```powershell
Invoke-WebRequest -Uri "https://zvec.org/llms-full.txt" -OutFile "docs/llms-full.txt" -UseBasicParsing
```

Update this file’s **Fetched** date whenever the dump is refreshed. Re-fetch on every native submodule bump together with `reference/native-api-coverage.md`.

At the 2026-12-13 refresh the upstream dump still contained Java `0.8.0` snippets; treat `src/Native/ZVec.Native/external/zvec/src/include/zvec/c_api.h` (pinned `v0.9.0`) and `reference/native-api-coverage.md` as authoritative for the native surface.

AI Integration sections in the dump (embeddings, MCP, skills, model rerankers) are **out of scope** for ZVec.NET.
