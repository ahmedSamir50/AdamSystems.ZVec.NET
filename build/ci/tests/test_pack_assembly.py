"""Pack assembly + native-artifact deploy tests (G6-03/G6-05/G6-06).

Run from repo root (needs Git Bash on Windows, bash on Linux/macOS):
    python -m unittest build.ci.tests.test_pack_assembly -v

The tests drive the real ``build/ci/assemble-pack-runtimes.sh`` and
``build/ci/deploy-native-artifact.sh`` scripts with synthetic artifact trees, so
the SOFT/HARD matrix, stale-runtimes cleanup, and fail-fast empty-artifact path
are exercised without downloading archives.
"""

from __future__ import annotations

import json
import os
import pathlib
import shutil
import subprocess
import tempfile
import unittest

REPO = pathlib.Path(__file__).resolve().parents[3]
ASSEMBLE = REPO / "build" / "ci" / "assemble-pack-runtimes.sh"
DEPLOY = REPO / "build" / "ci" / "deploy-native-artifact.sh"
MANIFEST = REPO / "build" / "ci" / "zvec-prebuilt.json"


def find_bash() -> str:
    candidates = [
        r"C:\Program Files\Git\bin\bash.exe",
        r"C:\Program Files\Git\usr\bin\bash.exe",
        os.environ.get("BASH"),
        shutil.which("bash"),
        "/bin/bash",
    ]
    for candidate in candidates:
        if not candidate or not pathlib.Path(candidate).is_file():
            continue
        # C:\Windows\System32\bash.exe is the WSL launcher and fails without a WSL distro.
        if candidate.lower().endswith(r"system32\bash.exe"):
            continue
        return candidate
    raise unittest.SkipTest("bash not found (install Git Bash or run on Linux/macOS)")


BASH = find_bash()


def bash_path(path: pathlib.Path) -> str:
    return path.resolve().as_posix()


def run_script(script: pathlib.Path, *args: str) -> subprocess.CompletedProcess[str]:
    return subprocess.run(
        [BASH, bash_path(script), *args],
        cwd=REPO,
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
    )


def native_name(rid: str) -> str:
    if rid.startswith("win"):
        return "zvec_c_api.dll"
    if rid.startswith(("linux", "android")):
        return "libzvec_c_api.so"
    if rid.startswith(("osx", "ios")):
        return "libzvec_c_api.dylib"
    raise ValueError(rid)


def manifest_rids() -> tuple[list[str], str]:
    manifest = json.loads(MANIFEST.read_text(encoding="utf-8-sig"))
    prebuilt = [entry["rid"] for entry in manifest["rids"]]
    source = manifest["sourceBuilt"][0]["rid"]
    return prebuilt, source


def stage_native(directory: pathlib.Path, rid: str, size: int = 1_100_000) -> pathlib.Path:
    directory.mkdir(parents=True, exist_ok=True)
    path = directory / native_name(rid)
    with path.open("wb") as handle:
        handle.truncate(size)
    return path


class AssemblePackRuntimesTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temp = pathlib.Path(tempfile.mkdtemp(prefix="zvec-assemble-"))
        self.artifacts = self.temp / "_native_artifacts"
        self.runtimes = self.temp / "runtimes"
        self.artifacts.mkdir()
        self.runtimes.mkdir()

    def tearDown(self) -> None:
        shutil.rmtree(self.temp, ignore_errors=True)

    def add_all_artifacts(self, skip: tuple[str, ...] = ()) -> list[str]:
        prebuilt, source = manifest_rids()
        rids = prebuilt + [source]
        for rid in rids:
            if rid in skip:
                continue
            stage_native(self.artifacts / f"zvec-native-{rid}", rid)
        return rids

    def assemble(self, *extra: str) -> subprocess.CompletedProcess[str]:
        return run_script(
            ASSEMBLE,
            "--artifacts",
            bash_path(self.artifacts),
            "--runtimes-root",
            bash_path(self.runtimes),
            *extra,
        )

    def test_all_twelve_rids_are_assembled(self) -> None:
        expected = self.add_all_artifacts()
        result = self.assemble()
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn("ASSEMBLED=12", result.stdout)
        self.assertIn("android_x64=present", result.stdout)
        for rid in expected:
            staged = self.runtimes / rid / "native" / native_name(rid)
            self.assertTrue(staged.is_file(), f"missing {staged}")
        self.assertIn("ASSEMBLE_PACK_OK", result.stdout)

    def test_missing_soft_prebuilt_is_skipped(self) -> None:
        self.add_all_artifacts(skip=("win-arm64",))
        result = self.assemble("--soft-rids", "win-arm64")
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn("SOFT_SKIP=win-arm64", result.stdout)
        self.assertIn("ASSEMBLED=11", result.stdout)
        self.assertFalse((self.runtimes / "win-arm64" / "native").exists())

    def test_missing_hard_prebuilt_fails(self) -> None:
        self.add_all_artifacts(skip=("linux-musl-x64",))
        result = self.assemble()
        self.assertNotEqual(0, result.returncode)
        self.assertIn("Missing HARD RID native artifact: zvec-native-linux-musl-x64", result.stderr)

    def test_missing_android_x64_fails_remote_shape(self) -> None:
        self.add_all_artifacts(skip=("android-x64",))
        result = self.assemble()
        self.assertNotEqual(0, result.returncode)
        self.assertIn("zvec-native-android-x64", result.stderr)

    def test_android_x64_cannot_be_soft(self) -> None:
        self.add_all_artifacts(skip=("android-x64",))
        result = self.assemble("--soft-rids", "android-x64")
        self.assertEqual(2, result.returncode)
        self.assertIn("android-x64 cannot be a soft RID", result.stderr)

    def test_unknown_soft_rid_is_rejected(self) -> None:
        self.add_all_artifacts()
        result = self.assemble("--soft-rids", "maccatalyst-arm64")
        self.assertEqual(2, result.returncode)
        self.assertIn("unknown soft RID", result.stderr)

    def test_empty_hard_artifact_fails(self) -> None:
        self.add_all_artifacts()
        empty = self.artifacts / "zvec-native-android-x64"
        for child in empty.iterdir():
            child.unlink()
        result = self.assemble()
        self.assertNotEqual(0, result.returncode)
        self.assertIn("native artifact for HARD RID android-x64 is empty", result.stderr)

    def test_unexpected_artifact_is_rejected(self) -> None:
        self.add_all_artifacts()
        stage_native(self.artifacts / "zvec-native-maccatalyst-arm64", "osx-arm64")
        result = self.assemble()
        self.assertNotEqual(0, result.returncode)
        self.assertIn("unexpected native artifact 'zvec-native-maccatalyst-arm64'", result.stderr)

    def test_wrong_library_name_fails(self) -> None:
        self.add_all_artifacts()
        wrong = self.artifacts / "zvec-native-win-x64" / "zvec_c_api.dll"
        wrong.unlink()
        stage_native(self.artifacts / "zvec-native-win-x64", "osx-arm64")
        result = self.assemble()
        self.assertNotEqual(0, result.returncode)
        self.assertIn("must contain exactly zvec_c_api.dll", result.stderr)

    def test_truncated_native_fails(self) -> None:
        self.add_all_artifacts()
        tiny = self.artifacts / "zvec-native-linux-x64" / "libzvec_c_api.so"
        with tiny.open("wb") as handle:
            handle.write(b"not-a-library")
        result = self.assemble()
        self.assertNotEqual(0, result.returncode)
        self.assertIn("linux-x64 native is only", result.stderr)

    def test_clean_removes_stale_runtimes_before_assembly(self) -> None:
        self.add_all_artifacts()
        stale = self.runtimes / "win-x64" / "native" / "stale-0.7.0.txt"
        stale.parent.mkdir(parents=True)
        stale.write_text("stale", encoding="utf-8")
        result = self.assemble()
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertFalse(stale.exists())
        self.assertTrue((self.runtimes / "win-x64" / "native" / "zvec_c_api.dll").is_file())


class DeployNativeArtifactTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temp = pathlib.Path(tempfile.mkdtemp(prefix="zvec-deploy-"))
        self.artifact = self.temp / "artifact"
        self.runtimes = self.temp / "runtimes"
        self.artifact.mkdir()
        self.runtimes.mkdir()

    def tearDown(self) -> None:
        shutil.rmtree(self.temp, ignore_errors=True)

    def deploy(self, rid: str) -> subprocess.CompletedProcess[str]:
        return run_script(
            DEPLOY, rid, bash_path(self.artifact), bash_path(self.runtimes)
        )

    def test_valid_artifact_is_deployed(self) -> None:
        stage_native(self.artifact, "win-x64")
        result = self.deploy("win-x64")
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertTrue(
            (self.runtimes / "win-x64" / "native" / "zvec_c_api.dll").is_file()
        )

    def test_empty_artifact_fails_fast(self) -> None:
        result = self.deploy("win-x64")
        self.assertNotEqual(0, result.returncode)
        self.assertIn("native artifact is empty for win-x64", result.stderr)

    def test_missing_expected_library_fails(self) -> None:
        stage_native(self.artifact, "osx-arm64")
        result = self.deploy("win-x64")
        self.assertNotEqual(0, result.returncode)
        self.assertIn("did not contain zvec_c_api.dll", result.stderr)


class LinuxHarnessTests(unittest.TestCase):
    def test_docker_managed_copies_vendored_c_api_header(self) -> None:
        script = REPO / "build" / "ci" / "docker-linux-managed.sh"
        text = script.read_text(encoding="utf-8")
        self.assertIn("external/zvec/src/include/zvec/c_api.h", text)
        self.assertIn("NativeMethodsHeaderParityTests", text)

    def test_simulate_pack_bootstraps_bash_in_alpine(self) -> None:
        script = REPO / "build" / "ci" / "simulate-pack.ps1"
        text = script.read_text(encoding="utf-8")
        self.assertIn("sdk:8.0-alpine", text)
        self.assertIn("sh -c", text)
        self.assertIn("apk add --no-cache bash python3", text)


if __name__ == "__main__":
    unittest.main()
