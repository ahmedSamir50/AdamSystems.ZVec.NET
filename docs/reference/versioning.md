# Versioning

| What | Format | Example |
|------|--------|---------|
| **SDK version** | SemVer | `1.0.0-rc1` |
| **ZVec native pin** | Release notes / README | `zvec 0.9.0` |
| **.NET target** | TFM + `lib/` folder | `net8.0` (LTS) |
| **ABI floor** | `ZVecNativeAbi` | Minimum `0.9.0`, same major |
| **Git tag** | `v` + SemVer | `v1.0.0-rc1` |
| **Git branch (train)** | `release/1.0` | Long-lived 1.0.x line |

NuGet version example: `1.0.0-rc1`. Do **not** append `+zvec.*` build metadata: it triggers NuGet.org’s SemVer 2.0 warning. The native pin belongs in `PackageReleaseNotes`, the README, and the CHANGELOG. Do **not** put TFM or branch names into the version string.

## Release policy

- `1.0.0-rc1` is the current release candidate; it sorts above every `1.0.0-beta.*`.
- Plain **`1.0.0` / tag `v1.0.0`** is reserved for the actual upstream ZVec `1.0.0` release.
- After that, SDK versions track upstream **major.minor** (`1.1.0`, `1.2.0`, …).
- SDK-only fixes use **patch** numbers (`1.1.1`, `1.1.2`, …), even when the native pin is unchanged.
- No `+zvec` metadata ever; keep the native pin in release notes.

## ABI gate

At startup:

1. `zvec_check_version(MinimumMajor, MinimumMinor, MinimumPatch)` (native ≥ minimum), **and**
2. `zvec_get_version_major() == MinimumMajor` (same major).

A mismatch throws `ZVecAbiMismatchException`.

## Changelog

- [CHANGELOG.md](https://github.com/ahmedSamir50/AdamSystems.ZVec.NET/blob/main/CHANGELOG.md)
- Branching / tags: [Contributing](../contributing.md)
