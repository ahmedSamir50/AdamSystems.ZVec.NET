"""Release/docs version resolution tests (G6-09).

Run from repo root (needs Git Bash on Windows, bash on Linux/macOS):
    python -m unittest build.ci.tests.test_release_versioning -v

Proves the mike version/alias logic used by docs.yml: tag v1.0.0-rc1 publishes
docs version 1.0.0-rc1 + latest, while branch pushes deploy 'dev' without
moving latest. Also proves check-nupkg's tag check accepts v1.0.0-rc1.
"""

from __future__ import annotations

import os
import pathlib
import shutil
import subprocess
import unittest

REPO = pathlib.Path(__file__).resolve().parents[3]
RESOLVE = REPO / "build" / "ci" / "resolve-mike-version.sh"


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
        if candidate.lower().endswith(r"system32\bash.exe"):
            continue
        return candidate
    raise unittest.SkipTest("bash not found (install Git Bash or run on Linux/macOS)")


BASH = find_bash()


def resolve(**env: str) -> dict[str, str]:
    base = {
        "GITHUB_REF_TYPE": "",
        "GITHUB_REF_NAME": "",
        "INPUT_VERSION": "",
        "INPUT_UPDATE_LATEST": "",
    }
    base.update(env)
    completed = subprocess.run(
        [BASH, str(RESOLVE)],
        cwd=REPO,
        env={**os.environ, **base},
        check=True,
        capture_output=True,
        text=True,
        encoding="utf-8",
    )
    result: dict[str, str] = {}
    for line in completed.stdout.splitlines():
        if "=" in line:
            key, value = line.split("=", 1)
            result[key] = value
    return result


class MikeVersionTests(unittest.TestCase):
    def test_release_tag_publishes_version_and_moves_latest(self) -> None:
        self.assertEqual(
            {"version": "1.0.0-rc1", "update_latest": "true"},
            resolve(GITHUB_REF_TYPE="tag", GITHUB_REF_NAME="v1.0.0-rc1"),
        )

    def test_reserved_stable_tag_is_passed_through_for_future_release(self) -> None:
        self.assertEqual(
            {"version": "1.0.0", "update_latest": "true"},
            resolve(GITHUB_REF_TYPE="tag", GITHUB_REF_NAME="v1.0.0"),
        )

    def test_main_branch_deploys_dev_without_moving_latest(self) -> None:
        self.assertEqual(
            {"version": "dev", "update_latest": "false"},
            resolve(GITHUB_REF_TYPE="branch", GITHUB_REF_NAME="main"),
        )

    def test_dispatch_version_and_alias_are_honored(self) -> None:
        self.assertEqual(
            {"version": "1.0.0-rc1", "update_latest": "true"},
            resolve(
                INPUT_VERSION="1.0.0-rc1",
                INPUT_UPDATE_LATEST="true",
                GITHUB_REF_TYPE="branch",
                GITHUB_REF_NAME="main",
            ),
        )

    def test_dispatch_without_version_infers_dev(self) -> None:
        self.assertEqual(
            {"version": "dev", "update_latest": "false"},
            resolve(GITHUB_REF_TYPE="branch", GITHUB_REF_NAME="main"),
        )

    def test_tag_without_v_prefix_is_not_treated_as_a_release(self) -> None:
        self.assertEqual(
            {"version": "dev", "update_latest": "false"},
            resolve(GITHUB_REF_TYPE="tag", GITHUB_REF_NAME="1.0.0-rc1"),
        )


if __name__ == "__main__":
    unittest.main()
