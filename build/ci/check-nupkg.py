#!/usr/bin/env python3
"""Assert the Pack-produced ``.nupkg`` is the 1.0.0-rc1 / 12-RID package.

Standard library only. Called by ``.github/workflows/pack.yml``,
``.github/workflows/publish-nuget.yml`` and ``build/ci/simulate-pack.ps1`` so the
local simulator and remote Pack enforce the same assertions:

* one ``ZVec.NET.<version>.nupkg`` + matching ``.snupkg``
* nuspec version is plain SemVer (``1.0.0-rc1``) with **no** ``+build`` metadata
  (build metadata triggers the NuGet.org SemVer 2.0 warning); the native pin is
  asserted from ``<releaseNotes>`` instead. When a git tag is supplied, the
  normalized version must equal ``v<version>``
* ``runtimes/<rid>/native/<library>`` for the 11 hash-pinned prebuilts from
  ``build/ci/zvec-prebuilt.json`` plus source-built ``android-x64``
* no unexpected RID folder (``maccatalyst-arm64`` must be absent)
* package size below NuGet.org's 250 MiB hard cap

Optional RIDs model the two legitimate absences: a ``soft_rids`` escape hatch
(11 prebuilts only) and the local simulator, which has no NDK-built
``android-x64``. Remote Pack passes neither, so it must see all 12.

Exit codes: 0 = all assertions pass, 1 = assertion failed, 2 = usage/IO error.
"""

from __future__ import annotations

import argparse
import sys
import zipfile
from pathlib import Path
from xml.etree import ElementTree

MANIFEST = Path(__file__).with_name("zvec-prebuilt.json")
DEFAULT_MAX_MIB = 250.0


def fail(message: str, code: int = 1) -> "NoReturn":  # noqa: F821 - typing only
    print(f"ERROR: {message}", file=sys.stderr)
    raise SystemExit(code)


def load_expected_rids(manifest_path: Path) -> tuple[dict[str, str], list[str], str]:
    import json

    if not manifest_path.is_file():
        fail(f"prebuilt manifest not found: {manifest_path}", 2)
    manifest = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
    expected: dict[str, str] = {}
    for entry in manifest["rids"]:
        expected[entry["rid"]] = Path(entry["extractPath"].replace("\\", "/")).name
    prebuilt = list(expected)
    for entry in manifest.get("sourceBuilt", []):
        expected[entry["rid"]] = Path(entry["extractPath"].replace("\\", "/")).name
    if len(expected) != 12 or len(prebuilt) != 11:
        fail(
            f"manifest must describe 11 prebuilts + android-x64 (got {len(prebuilt)} + "
            f"{len(expected) - len(prebuilt)})",
            2,
        )
    return expected, prebuilt, manifest["zvecVersion"]


def split_list(value: str | None) -> list[str]:
    if not value:
        return []
    return [part.strip() for part in value.replace(";", ",").split(",") if part.strip()]


def resolve_nupkg(args: argparse.Namespace) -> Path:
    if args.nupkg:
        path = Path(args.nupkg)
        if not path.is_file():
            fail(f"nupkg not found: {path}", 2)
        return path
    if not args.dir:
        fail("supply --nupkg FILE or --dir DIR", 2)
    candidates = sorted(
        path
        for path in Path(args.dir).glob("ZVec.NET.*.nupkg")
        if not path.name.endswith(".symbols.nupkg")
    )
    if len(candidates) != 1:
        fail(f"expected exactly one ZVec.NET.*.nupkg in {args.dir}, found {len(candidates)}", 2)
    return candidates[0]


def read_nuspec(nupkg: Path) -> tuple[str, str, str | None, str]:
    try:
        with zipfile.ZipFile(nupkg) as archive:
            names = [name for name in archive.namelist() if name.lower().endswith(".nuspec")]
            if len(names) != 1:
                fail(f"expected exactly one .nuspec inside {nupkg.name}, found {len(names)}")
            raw = archive.read(names[0])
    except zipfile.BadZipFile as error:
        fail(f"{nupkg.name} is not a valid zip: {error}", 2)
    try:
        root = ElementTree.fromstring(raw)
    except ElementTree.ParseError as error:
        fail(f"nuspec XML is invalid: {error}", 2)
    metadata = root.find("{*}metadata")
    if metadata is None:
        fail("nuspec has no <metadata> element")
    package_id = (metadata.findtext("{*}id") or "").strip()
    version = (metadata.findtext("{*}version") or "").strip()
    release_notes = (metadata.findtext("{*}releaseNotes") or "").strip()
    repository = metadata.find("{*}repository")
    commit = None
    if repository is not None:
        commit = (repository.get("commit") or "").strip() or None
    return package_id, version, commit, release_notes


def collect_native_entries(nupkg: Path) -> dict[str, list[str]]:
    rids: dict[str, list[str]] = {}
    with zipfile.ZipFile(nupkg) as archive:
        for name in archive.namelist():
            normalized = name.replace("\\", "/")
            parts = normalized.split("/")
            if len(parts) == 4 and parts[0] == "runtimes" and parts[2] == "native":
                rids.setdefault(parts[1], []).append(parts[3])
    return rids


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--nupkg", help="path to ZVec.NET.<version>.nupkg")
    parser.add_argument("--dir", help="directory containing exactly one nupkg")
    parser.add_argument("--tag", help="git tag (v1.0.0-rc1) to match against the nuspec version")
    parser.add_argument("--expect-version", help="expected nuspec version (1.0.0-rc1)")
    parser.add_argument("--expect-commit", help="expected nuspec <repository commit=...>")
    parser.add_argument(
        "--optional-rids",
        default="",
        help="comma list allowed to be absent (soft_rids, or android-x64 for local sim)",
    )
    parser.add_argument(
        "--max-mib", type=float, default=DEFAULT_MAX_MIB, help="hard size cap (default 250)"
    )
    parser.add_argument(
        "--min-rids",
        type=int,
        default=0,
        help="minimum native RID folders required (local sim passes 11 or 12)",
    )
    parser.add_argument("--manifest", default=str(MANIFEST))
    args = parser.parse_args()

    expected, prebuilt, zvec_version = load_expected_rids(Path(args.manifest))
    optional = split_list(args.optional_rids)
    unknown_optional = [rid for rid in optional if rid not in expected]
    if unknown_optional:
        fail("unknown --optional-rids: " + ", ".join(unknown_optional), 2)
    if "android-x64" in optional:
        print("NOTE: android-x64 is optional for this run (local simulator without NDK build)")
    for rid in optional:
        if rid not in prebuilt and rid != "android-x64":
            fail(f"{rid} is neither a prebuilt nor android-x64", 2)

    nupkg = resolve_nupkg(args)
    if nupkg.name.endswith(".snupkg"):
        fail(f"expected a package, got symbols package: {nupkg.name}", 2)

    package_id, version, commit, release_notes = read_nuspec(nupkg)
    if package_id != "ZVec.NET":
        fail(f"nuspec id is '{package_id}', expected 'ZVec.NET'")

    # SemVer 2.0 build metadata is forbidden: it is what triggers NuGet.org's
    # SemVer warning. The native pin is carried in releaseNotes instead.
    if "+" in version:
        fail(
            f"nuspec version is '{version}': SemVer 2.0 build metadata ('+...') is "
            "forbidden; record the native pin in <releaseNotes> instead"
        )
    normalized_version = version

    expected_version = args.expect_version
    if args.tag:
        if not args.tag.startswith("v"):
            fail(f"release tag must look like v1.0.0-rc1, got '{args.tag}'", 2)
        tag_version = args.tag[1:]
        if expected_version and expected_version != tag_version:
            fail(f"--tag {args.tag} disagrees with --expect-version {expected_version}", 2)
        expected_version = tag_version
    if expected_version:
        if normalized_version != expected_version:
            fail(
                f"nuspec version is '{normalized_version}', expected '{expected_version}'"
            )
        expected_name = f"ZVec.NET.{expected_version}.nupkg"
        if nupkg.name != expected_name:
            fail(f"nupkg filename is '{nupkg.name}', expected '{expected_name}'")
    else:
        print(f"NOTE: version assertion skipped (nuspec version={version})")

    if zvec_version not in release_notes:
        fail(
            f"nuspec <releaseNotes> does not mention native pin '{zvec_version}'; "
            "record the ZVec native version there"
        )

    if args.expect_commit and (commit or "") != args.expect_commit:
        fail(f"nuspec repository commit is '{commit}', expected '{args.expect_commit}'")

    symbols = nupkg.with_name(f"{nupkg.stem}.snupkg")
    if not symbols.is_file():
        fail(f"missing symbol package next to {nupkg.name}: {symbols.name}")

    cap = int(args.max_mib * 1024 * 1024)
    size = nupkg.stat().st_size
    if size > cap:
        fail(f"{nupkg.name} is {size} bytes, above the {args.max_mib:g} MiB cap ({cap} bytes)")

    actual = collect_native_entries(nupkg)
    unexpected = sorted(set(actual) - set(expected))
    if unexpected:
        fail("unexpected RID folder(s) in nupkg: " + ", ".join(unexpected))

    missing: list[str] = []
    wrong_name: list[str] = []
    for rid, library in expected.items():
        if rid not in actual:
            if rid not in optional:
                missing.append(rid)
            continue
        files = actual[rid]
        if len(files) != 1:
            fail(f"runtimes/{rid}/native contains {len(files)} files, expected 1: {files}")
        if files[0] != library:
            wrong_name.append(f"{rid}: {files[0]} (expected {library})")
    if wrong_name:
        fail("wrong native library name(s): " + "; ".join(wrong_name))
    if missing:
        fail("missing HARD RID native(s): " + ", ".join(missing))
    if len(actual) < args.min_rids:
        fail(
            f"package has {len(actual)} native RID folders, below --min-rids {args.min_rids}"
        )

    present = sorted(actual)
    print(f"nupkg: {nupkg} ({size} bytes / {size / (1024 * 1024):.2f} MiB)")
    print(f"version: {version} (normalized {normalized_version})  commit: {commit or '(unset)'}")
    for rid in present:
        print(f"  runtimes/{rid}/native/{actual[rid][0]}")
    count_label = f"{len(present)}/12"
    print(f"NUPKG_CHECK_OK version={normalized_version} rids={count_label} native_entries={len(present)} size={size}")
    if len(present) < 12:
        print(
            "NOTE: package intentionally has fewer than 12 RIDs "
            f"(absent: {', '.join(rid for rid in expected if rid not in actual)})"
        )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
