"""Packaging metadata tests (G6-02/G6-05).

Run from repo root:
    python -m unittest build.ci.tests.test_packaging_metadata -v

These tests evaluate MSBuild properties exactly like Pack CI does
(``dotnet msbuild -getProperty``) so a version/release-notes regression is caught
without producing a package. The nupkg layout/size assertions live in
``build/ci/tests/test_pack_assembly.py`` and ``simulate-pack.ps1``.
"""

from __future__ import annotations

import json
import pathlib
import subprocess
import unittest

REPO = pathlib.Path(__file__).resolve().parents[3]
CSPROJ = REPO / "src" / "Core" / "ZVec.NET" / "ZVec.NET.csproj"
MANIFEST = REPO / "build" / "ci" / "zvec-prebuilt.json"


def msbuild_properties(*names: str) -> dict[str, str]:
    args = ["dotnet", "msbuild", str(CSPROJ)]
    for name in names:
        args.append(f"-getProperty:{name}")
    completed = subprocess.run(
        args,
        cwd=REPO,
        check=True,
        capture_output=True,
        text=True,
        encoding="utf-8-sig",
    )
    payload = json.loads(completed.stdout)
    return payload["Properties"]


class PackageVersionTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.props = msbuild_properties(
            "PackageId",
            "Version",
            "PackageVersion",
            "PackageReleaseNotes",
            "TargetFrameworks",
            "IsAotCompatible",
        )

    def test_version_is_rc1_without_semver2_metadata(self) -> None:
        self.assertEqual("ZVec.NET", self.props["PackageId"])
        self.assertEqual("1.0.0-rc1", self.props["Version"])
        self.assertEqual("1.0.0-rc1", self.props["PackageVersion"])
        self.assertNotIn("+", self.props["Version"])
        self.assertNotIn(".", self.props["Version"].split("-", 1)[1])

    def test_version_is_rc1_and_reserves_stable_100(self) -> None:
        version = self.props["Version"]
        self.assertEqual("1.0.0-rc1", version)
        self.assertNotIn("beta", version)
        self.assertNotIn("1.0.0-b.9", version)
        self.assertNotIn("0.9.0+zvec", version)
        # NuGet prerelease ordering: rc1 is above beta.6 and below stable 1.0.0.
        self.assertGreater("rc1", "beta.6")
        self.assertNotEqual("1.0.0", version)

    def test_release_notes_describe_rc1_and_native_pin(self) -> None:
        notes = self.props["PackageReleaseNotes"]
        self.assertIn("1.0.0-rc1", notes)
        self.assertIn("release candidate 1", notes)
        self.assertIn("git tag v1.0.0-rc1", notes)
        self.assertIn("upstream ZVec 1.0.0", notes)
        self.assertIn("ABI floor 0.9.0", notes)
        self.assertIn("native pin", notes)
        self.assertIn("0.9.0", notes)
        self.assertIn("android-x64", notes)
        self.assertIn("maccatalyst-arm64", notes)
        self.assertIn("--version 1.0.0-rc1", notes)

    def test_target_frameworks_unchanged(self) -> None:
        self.assertEqual(
            "net8.0;net9.0;net10.0", self.props["TargetFrameworks"]
        )
        self.assertEqual("true", self.props["IsAotCompatible"])

    def test_native_manifest_pin_matches_package_metadata(self) -> None:
        manifest = json.loads(MANIFEST.read_text(encoding="utf-8-sig"))
        self.assertEqual("0.9.0", manifest["zvecVersion"])
        self.assertEqual("v0.9.0", manifest["releaseTag"])
        self.assertEqual(11, manifest["prebuiltRidCount"])
        self.assertEqual(11, len(manifest["rids"]))
        source_built = [entry["rid"] for entry in manifest["sourceBuilt"]]
        self.assertEqual(["android-x64"], source_built)
        # Native pin is documented in release notes, never appended to the
        # package version (that would reintroduce the SemVer 2.0 warning).
        self.assertNotIn("+", self.props["Version"])
        self.assertIn(manifest["zvecVersion"], self.props["PackageReleaseNotes"])


if __name__ == "__main__":
    unittest.main()
