"""Tests for build/ci/check-nupkg.py (G6-05/G6-07/G6-09).

Run from repo root:
    python -m unittest build.ci.tests.test_nupkg_check -v

Builds synthetic .nupkg/.snupkg pairs so every assertion (12 RIDs, normalized
version, tag match, commit stamp, 250 MiB cap, unexpected maccatalyst folder)
is proven without invoking Pack.
"""

from __future__ import annotations

import json
import os
import pathlib
import shutil
import subprocess
import sys
import tempfile
import unittest
import zipfile

REPO = pathlib.Path(__file__).resolve().parents[3]
CHECK = REPO / "build" / "ci" / "check-nupkg.py"
MANIFEST = REPO / "build" / "ci" / "zvec-prebuilt.json"
NUSPEC_NS = "http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd"


def manifest_rids() -> tuple[list[str], str]:
    manifest = json.loads(MANIFEST.read_text(encoding="utf-8-sig"))
    return [entry["rid"] for entry in manifest["rids"]], manifest["sourceBuilt"][0]["rid"]


def native_name(rid: str) -> str:
    if rid.startswith("win"):
        return "zvec_c_api.dll"
    if rid.startswith(("linux", "android")):
        return "libzvec_c_api.so"
    if rid.startswith(("osx", "ios")):
        return "libzvec_c_api.dylib"
    raise ValueError(rid)


def nuspec(
    version: str = "1.0.0-rc1",
    commit: str = "f1d6e03",
    metadata: str = "",
    release_notes: str = "wraps native ZVec 0.9.0",
) -> str:
    version_text = f"{version}+{metadata}" if metadata else version
    notes = (
        f"<releaseNotes>{release_notes}</releaseNotes>"
        if release_notes is not None
        else ""
    )
    return (
        '<?xml version="1.0" encoding="utf-8"?>'
        f'<package xmlns="{NUSPEC_NS}"><metadata>'
        "<id>ZVec.NET</id>"
        f"<version>{version_text}</version>"
        "<authors>test</authors><description>test</description>"
        f"{notes}"
        f'<repository type="git" url="https://example.invalid/repo.git" commit="{commit}" />'
        "</metadata></package>"
    )


def write_package(
    directory: pathlib.Path,
    rids: list[str],
    *,
    version: str = "1.0.0-rc1",
    filename: str | None = None,
    duplicate: str | None = None,
    with_symbols: bool = True,
    pad_bytes: int = 0,
    nuspec_text: str | None = None,
) -> pathlib.Path:
    directory.mkdir(parents=True, exist_ok=True)
    name = filename or f"ZVec.NET.{version}.nupkg"
    path = directory / name
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as archive:
        archive.writestr("ZVec.NET.nuspec", nuspec_text or nuspec(version))
        archive.writestr("lib/net8.0/ZVec.NET.dll", b"fake-managed")
        for rid in rids:
            archive.writestr(f"runtimes/{rid}/native/{native_name(rid)}", b"fake-native")
        if duplicate:
            archive.writestr(
                f"runtimes/{duplicate}/native/extra.so", b"duplicate-native"
            )
        if pad_bytes:
            # Incompressible padding so the on-disk zip really exceeds the cap.
            archive.writestr("lib/net8.0/padding.bin", os.urandom(pad_bytes))
    if with_symbols:
        symbols = directory / f"{path.stem}.snupkg"
        with zipfile.ZipFile(symbols, "w") as archive:
            archive.writestr("lib/net8.0/ZVec.NET.pdb", b"fake-pdb")
    return path


class CheckNupkgTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temp = pathlib.Path(tempfile.mkdtemp(prefix="zvec-nupkg-"))
        self.prebuilt, self.source = manifest_rids()
        self.all_rids = self.prebuilt + [self.source]

    def tearDown(self) -> None:
        shutil.rmtree(self.temp, ignore_errors=True)

    def run_check(self, *args: str) -> subprocess.CompletedProcess[str]:
        return subprocess.run(
            [sys.executable, str(CHECK), *args],
            cwd=REPO,
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
        )

    def test_valid_twelve_rid_package_passes(self) -> None:
        package = write_package(self.temp, self.all_rids)
        args = [
            "--nupkg",
            str(package),
            "--tag",
            "v1.0.0-rc1",
            "--expect-commit",
            "f1d6e03",
            "--max-mib",
            "250",
        ]
        result = self.run_check(*args)
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn("NUPKG_CHECK_OK version=1.0.0-rc1 rids=12/12", result.stdout)
        self.assertNotIn("NOTE: android-x64 is optional", result.stdout)

    def test_local_simulator_allows_missing_android_x64(self) -> None:
        package = write_package(self.temp, self.prebuilt)
        result = self.run_check(
            "--nupkg", str(package), "--optional-rids", "android-x64"
        )
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn("rids=11/12", result.stdout)
        self.assertIn("NOTE: android-x64 is optional", result.stdout)

    def test_missing_android_x64_fails_without_optional(self) -> None:
        package = write_package(self.temp, self.prebuilt)
        result = self.run_check("--nupkg", str(package))
        self.assertNotEqual(0, result.returncode)
        self.assertIn("missing HARD RID native(s): android-x64", result.stderr)

    def test_soft_rid_may_be_absent(self) -> None:
        package = write_package(self.temp, [rid for rid in self.all_rids if rid != "win-arm64"])
        result = self.run_check("--nupkg", str(package), "--optional-rids", "win-arm64")
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)

    def test_unexpected_maccatalyst_folder_fails(self) -> None:
        package = write_package(self.temp, self.all_rids)
        with zipfile.ZipFile(package, "a") as archive:
            archive.writestr(
                "runtimes/maccatalyst-arm64/native/libzvec_c_api.dylib", b"x"
            )
        result = self.run_check("--nupkg", str(package))
        self.assertNotEqual(0, result.returncode)
        self.assertIn("unexpected RID folder(s)", result.stderr)

    def test_nuspec_version_mismatch_fails(self) -> None:
        package = write_package(self.temp, self.all_rids, version="0.8.0")
        result = self.run_check("--nupkg", str(package), "--expect-version", "1.0.0-rc1")
        self.assertNotEqual(0, result.returncode)
        self.assertIn("nuspec version is '0.8.0', expected '1.0.0-rc1'", result.stderr)

    def test_tag_mismatch_fails(self) -> None:
        package = write_package(self.temp, self.all_rids)
        result = self.run_check("--nupkg", str(package), "--tag", "v1.1.0")
        self.assertNotEqual(0, result.returncode)
        self.assertIn("expected '1.1.0'", result.stderr)

    def test_nupkg_filename_must_match_version(self) -> None:
        package = write_package(
            self.temp, self.all_rids, filename="ZVec.NET.0.9.9.nupkg"
        )
        result = self.run_check("--nupkg", str(package), "--expect-version", "1.0.0-rc1")
        self.assertNotEqual(0, result.returncode)
        self.assertIn("nupkg filename is", result.stderr)

    def test_repository_commit_is_asserted(self) -> None:
        package = write_package(self.temp, self.all_rids, version="1.0.0-rc1")
        result = self.run_check(
            "--nupkg", str(package), "--expect-commit", "deadbeef"
        )
        self.assertNotEqual(0, result.returncode)
        self.assertIn("expected 'deadbeef'", result.stderr)

    def test_missing_symbol_package_fails(self) -> None:
        package = write_package(self.temp, self.all_rids, with_symbols=False)
        result = self.run_check("--nupkg", str(package))
        self.assertNotEqual(0, result.returncode)
        self.assertIn("missing symbol package", result.stderr)

    def test_size_cap_is_enforced(self) -> None:
        package = write_package(self.temp, self.all_rids, pad_bytes=2_000_000)
        result = self.run_check("--nupkg", str(package), "--max-mib", "1")
        self.assertNotEqual(0, result.returncode)
        self.assertIn("above the 1 MiB cap", result.stderr)

    def test_duplicate_native_for_rid_fails(self) -> None:
        package = write_package(self.temp, self.all_rids, duplicate="win-x64")
        result = self.run_check("--nupkg", str(package))
        self.assertNotEqual(0, result.returncode)
        self.assertIn("runtimes/win-x64/native contains 2 files", result.stderr)

    def test_directory_with_two_packages_fails_usage(self) -> None:
        write_package(self.temp, self.all_rids)
        write_package(self.temp, self.all_rids, version="0.8.0")
        result = self.run_check("--dir", str(self.temp))
        self.assertEqual(2, result.returncode)
        self.assertIn("expected exactly one ZVec.NET.*.nupkg", result.stderr)

    def test_unknown_optional_rid_fails_usage(self) -> None:
        package = write_package(self.temp, self.all_rids)
        result = self.run_check(
            "--nupkg", str(package), "--optional-rids", "maccatalyst-arm64"
        )
        self.assertEqual(2, result.returncode)
        self.assertIn("unknown --optional-rids", result.stderr)

    def test_min_rids_is_enforced_for_local_simulator(self) -> None:
        package = write_package(self.temp, self.prebuilt)
        result = self.run_check(
            "--nupkg",
            str(package),
            "--optional-rids",
            "android-x64",
            "--min-rids",
            "12",
        )
        self.assertNotEqual(0, result.returncode)
        self.assertIn("below --min-rids 12", result.stderr)

    def test_semver2_build_metadata_is_rejected(self) -> None:
        package = write_package(
            self.temp,
            self.all_rids,
            nuspec_text=nuspec("1.0.0-rc1", metadata="zvec.0.9.0"),
        )
        result = self.run_check("--nupkg", str(package))
        self.assertNotEqual(0, result.returncode)
        self.assertIn("SemVer 2.0 build metadata", result.stderr)
        self.assertIn("forbidden", result.stderr)

    def test_missing_native_pin_in_release_notes_fails(self) -> None:
        package = write_package(
            self.temp,
            self.all_rids,
            nuspec_text=nuspec("1.0.0-rc1", release_notes="no native pin here"),
        )
        result = self.run_check("--nupkg", str(package))
        self.assertNotEqual(0, result.returncode)
        self.assertIn("releaseNotes", result.stderr)
        self.assertIn("0.9.0", result.stderr)

    def test_invalid_nuspec_fails_cleanly(self) -> None:
        package = write_package(self.temp, self.all_rids, nuspec_text="<package>")
        result = self.run_check("--nupkg", str(package))
        self.assertNotEqual(0, result.returncode)
        self.assertIn("nuspec XML is invalid", result.stderr)


if __name__ == "__main__":
    unittest.main()
