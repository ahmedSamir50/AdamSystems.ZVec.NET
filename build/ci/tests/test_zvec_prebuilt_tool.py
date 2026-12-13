"""Automated tests for build/ci/zvec-prebuilt-tool.py and the prebuilt manifest.

Run from repo root:
    python -m unittest discover -s build/ci/tests -p "test_*.py" -v

These tests use the staged `_prebuilt_cache/v0.9.0` archives and
`src/Core/ZVec.NET/runtimes/*/native/*` binaries. They skip cleanly if the
cache is absent; they never download or modify the runtimes tree.
"""

from __future__ import annotations

import argparse
import contextlib
import copy
import importlib.util
import io
import json
import pathlib
import tempfile
import unittest

REPO = pathlib.Path(__file__).resolve().parents[3]
TOOL_PATH = REPO / "build" / "ci" / "zvec-prebuilt-tool.py"
MANIFEST_PATH = REPO / "build" / "ci" / "zvec-prebuilt.json"
CACHE = REPO / "_prebuilt_cache" / "v0.9.0"
RUNTIMES = REPO / "src" / "Core" / "ZVec.NET" / "runtimes"

SPEC = importlib.util.spec_from_file_location("zvec_prebuilt_tool", TOOL_PATH)
TOOL = importlib.util.module_from_spec(SPEC)
assert SPEC.loader is not None
SPEC.loader.exec_module(TOOL)


def load_manifest_dict() -> dict:
    return json.loads(MANIFEST_PATH.read_text(encoding="utf-8-sig"))


def write_manifest(tempdir: str, data: dict) -> pathlib.Path:
    path = pathlib.Path(tempdir) / "manifest.json"
    path.write_text(json.dumps(data), encoding="utf-8")
    return path


def run_plan(manifest: pathlib.Path, rids: str, soft: str = "") -> list[str]:
    out = io.StringIO()
    with contextlib.redirect_stdout(out):
        rc = TOOL.cmd_plan(
            argparse.Namespace(manifest=str(manifest), rids=rids, soft_rids=soft)
        )
    assert rc == 0
    return [line for line in out.getvalue().splitlines() if line.strip()]


def stage_path(rid: str) -> pathlib.Path:
    if rid.startswith("win"):
        name = "zvec_c_api.dll"
    elif rid.startswith(("linux", "android")):
        name = "libzvec_c_api.so"
    elif rid.startswith(("osx", "ios", "iossimulator")):
        name = "libzvec_c_api.dylib"
    else:
        raise ValueError(f"unknown RID: {rid}")
    return RUNTIMES / rid / "native" / name


class ManifestTests(unittest.TestCase):
    def test_manifest_has_eleven_prebuilt_rids_and_no_android_x64(self) -> None:
        manifest = TOOL.load_manifest(str(MANIFEST_PATH))
        self.assertEqual(11, len(manifest["rids"]))
        self.assertEqual(11, manifest["prebuiltRidCount"])
        self.assertNotIn("android-x64", [r["rid"] for r in manifest["rids"]])
        self.assertEqual("android-x64", manifest["sourceBuilt"][0]["rid"])

    def test_every_rid_maps_to_a_declared_archive_and_64_char_hash(self) -> None:
        manifest = TOOL.load_manifest(str(MANIFEST_PATH))
        archives = manifest["archives"]
        for entry in manifest["rids"]:
            self.assertIn(entry["asset"], archives)
            self.assertEqual(64, len(entry["sha256"]))
            self.assertEqual(entry["sha256"], archives[entry["asset"]]["sha256"])

    def test_android_x64_is_rejected_as_prebuilt(self) -> None:
        data = load_manifest_dict()
        data["rids"].append(copy.deepcopy(data["rids"][0]))
        data["rids"][-1]["rid"] = "android-x64"
        data["prebuiltRidCount"] = len(data["rids"])
        with tempfile.TemporaryDirectory() as temp:
            with self.assertRaises(SystemExit):
                TOOL.load_manifest(str(write_manifest(temp, data)))

    def test_bad_rid_hash_is_rejected(self) -> None:
        data = load_manifest_dict()
        data["rids"][0]["sha256"] = "0" * 63
        with tempfile.TemporaryDirectory() as temp:
            with self.assertRaises(SystemExit):
                TOOL.load_manifest(str(write_manifest(temp, data)))

    def test_rid_hash_disagreeing_with_archive_is_rejected(self) -> None:
        data = load_manifest_dict()
        data["rids"][0]["sha256"] = "0" * 64
        with tempfile.TemporaryDirectory() as temp:
            with self.assertRaises(SystemExit):
                TOOL.load_manifest(str(write_manifest(temp, data)))

    def test_unknown_archive_is_rejected(self) -> None:
        data = load_manifest_dict()
        data["rids"][0]["asset"] = "missing.zip"
        with tempfile.TemporaryDirectory() as temp:
            with self.assertRaises(SystemExit):
                TOOL.load_manifest(str(write_manifest(temp, data)))


class PlanTests(unittest.TestCase):
    def test_all_returns_eleven(self) -> None:
        lines = run_plan(MANIFEST_PATH, "all")
        self.assertEqual(11, len(lines))
        self.assertEqual(7, len(lines[0].split("\t")))

    def test_subset_and_soft_flags(self) -> None:
        lines = run_plan(MANIFEST_PATH, "win-x64,linux-x64", "linux-x64")
        self.assertEqual(2, len(lines))
        by_rid = {line.split("\t")[0]: line.split("\t") for line in lines}
        self.assertEqual("0", by_rid["win-x64"][4])
        self.assertEqual("1", by_rid["linux-x64"][4])

    def test_unknown_rid_is_rejected(self) -> None:
        with self.assertRaises(SystemExit):
            run_plan(MANIFEST_PATH, "does-not-exist")

    def test_android_x64_as_soft_is_rejected(self) -> None:
        with self.assertRaises(SystemExit):
            run_plan(MANIFEST_PATH, "win-x64", "android-x64")


class ArchiveTests(unittest.TestCase):
    def setUp(self) -> None:
        self.manifest = TOOL.load_manifest(str(MANIFEST_PATH))
        self.by_rid = {r["rid"]: r for r in self.manifest["rids"]}

    def _archive(self, rid: str) -> pathlib.Path:
        return CACHE / self.by_rid[rid]["asset"]

    def test_normalize_windows_paths(self) -> None:
        self.assertEqual("lib/x.dll", TOOL.normalize_member(".\\lib\\x.dll"))
        self.assertEqual("a/b", TOOL.normalize_member("//a/b"))

    @unittest.skipUnless((CACHE / "zvec-sdk-windows-amd64.zip").exists(), "cache absent")
    def test_extract_zip_single_member(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            dest = pathlib.Path(temp) / "out"
            rc = TOOL.cmd_extract(
                argparse.Namespace(
                    archive=str(self._archive("win-x64")),
                    extract_path=self.by_rid["win-x64"]["extractPath"],
                    dest_dir=str(dest),
                    dest_name=None,
                )
            )
            self.assertEqual(0, rc)
            files = list(dest.iterdir())
            self.assertEqual(["zvec_c_api.dll"], [p.name for p in files])
            self.assertGreater(files[0].stat().st_size, 0)

    @unittest.skipUnless((CACHE / "zvec-sdk-linux-amd64.tar.gz").exists(), "cache absent")
    def test_extract_tar_single_member(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            dest = pathlib.Path(temp) / "out"
            rc = TOOL.cmd_extract(
                argparse.Namespace(
                    archive=str(self._archive("linux-x64")),
                    extract_path=self.by_rid["linux-x64"]["extractPath"],
                    dest_dir=str(dest),
                    dest_name=None,
                )
            )
            self.assertEqual(0, rc)
            self.assertEqual(["libzvec_c_api.so"], [p.name for p in dest.iterdir()])

    def test_missing_member_is_rejected(self) -> None:
        with self.assertRaises(SystemExit):
            TOOL.cmd_extract(
                argparse.Namespace(
                    archive=str(self._archive("win-x64")),
                    extract_path="lib/does-not-exist.dll",
                    dest_dir=tempfile.mkdtemp(),
                    dest_name=None,
                )
            )

    @unittest.skipUnless(CACHE.exists(), "cache absent")
    def test_validate_every_staged_prebuilt(self) -> None:
        for rid in sorted(self.by_rid):
            path = stage_path(rid)
            if not path.exists():
                self.skipTest(f"staged {rid} missing")
            out = io.StringIO()
            with contextlib.redirect_stdout(out):
                rc = TOOL.cmd_validate(
                    argparse.Namespace(
                        rid=rid,
                        file=str(path),
                        expect_format=TOOL.expect_format(rid),
                        expect_machine=TOOL.expect_machine(rid),
                        min_load_align=16384 if rid == "android-arm64" else 0,
                        forbidden=None,
                    )
                )
            self.assertEqual(0, rc, f"{rid}: {out.getvalue()}")
            self.assertIn("RESULT: PASS", out.getvalue(), rid)

    @unittest.skipUnless(CACHE.exists(), "cache absent")
    def test_archives_have_no_license_files(self) -> None:
        # Upstream v0.9.0 SDK archives ship include/ + lib/ only; the tool reports
        # "licenses: none" (warning in the fetch scripts), not a failure.
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            rc = TOOL.cmd_licenses(
                argparse.Namespace(
                    archive=str(self._archive("win-x64")), extract_to=None
                )
            )
        self.assertEqual(0, rc)
        self.assertIn("licenses: none", out.getvalue())


if __name__ == "__main__":
    unittest.main(verbosity=2)
