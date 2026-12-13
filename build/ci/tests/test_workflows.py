"""Workflow-graph assertions for the 0.9.0 packaging pipeline (G6-01/03/04/05/06/07).

Run from repo root:
    python -m pip install -r build/ci/tests/requirements.txt
    python -m unittest build.ci.tests.test_workflows -v

This is a real graph test (PyYAML parse + job/needs/inputs/step assertions),
not a formatting check. It fails if a workflow re-introduces the removed
build-native*.yml jobs, drops android-x64, uses submodules, or loses the
250 MiB / soft_rids wiring.
"""

from __future__ import annotations

import pathlib
import unittest

import yaml

REPO = pathlib.Path(__file__).resolve().parents[3]
WORKFLOWS = REPO / ".github" / "workflows"
PREBUILT_RIDS = {
    "win-x64",
    "win-arm64",
    "linux-x64",
    "linux-arm64",
    "linux-musl-x64",
    "linux-musl-arm64",
    "osx-x64",
    "osx-arm64",
    "android-arm64",
    "ios-arm64",
    "iossimulator-arm64",
}
ALL_RIDS = PREBUILT_RIDS | {"android-x64"}
REMOVED_WORKFLOWS = {"build-native.yml", "build-native-mobile.yml"}


def load(name: str) -> dict:
    path = WORKFLOWS / name
    assert path.is_file(), f"workflow not found: {path}"
    with path.open(encoding="utf-8") as handle:
        data = yaml.safe_load(handle)
    assert isinstance(data, dict), f"{name} did not parse to a mapping"
    return data


def triggers(workflow: dict) -> dict:
    # PyYAML implements YAML 1.1, where the bare key `on` is boolean True.
    value = workflow.get("on", workflow.get(True))
    assert isinstance(value, dict), "workflow has no mapping of triggers"
    return value


def all_steps(workflow: dict) -> list[dict]:
    steps: list[dict] = []
    for job in workflow["jobs"].values():
        steps.extend(job.get("steps", []) or [])
    return steps


def job_text(workflow: dict, job_name: str) -> str:
    return yaml.safe_dump(workflow["jobs"][job_name], sort_keys=False)


class WorkflowFilesTests(unittest.TestCase):
    def test_every_local_reusable_workflow_reference_exists(self) -> None:
        for path in WORKFLOWS.glob("*.yml"):
            workflow = load(path.name)
            for job_name, job in workflow["jobs"].items():
                uses = job.get("uses")
                if not uses or not uses.startswith("./.github/workflows/"):
                    continue
                target = REPO / uses[2:]
                self.assertTrue(
                    target.is_file(),
                    f"{path.name}:{job_name} references missing {uses}",
                )

    def test_removed_source_build_workflows_are_not_referenced(self) -> None:
        for path in WORKFLOWS.glob("*.yml"):
            text = path.read_text(encoding="utf-8")
            for removed in REMOVED_WORKFLOWS:
                self.assertNotIn(
                    removed, text, f"{path.name} still references removed {removed}"
                )
        for removed in REMOVED_WORKFLOWS:
            self.assertFalse((WORKFLOWS / removed).exists(), f"{removed} came back")

    def test_all_packaging_checkouts_skip_submodules_except_android(self) -> None:
        for name in ("pack.yml", "build-managed.yml"):
            for index, step in enumerate(all_steps(load(name))):
                if str(step.get("uses", "")).startswith("actions/checkout@"):
                    self.assertIs(
                        False,
                        step.get("with", {}).get("submodules", False),
                        f"{name} checkout #{index} must set submodules: false",
                    )
        android = load("build-native-android-x64.yml")
        checkouts = [
            step
            for step in all_steps(android)
            if str(step.get("uses", "")).startswith("actions/checkout@")
        ]
        self.assertEqual(1, len(checkouts))
        self.assertEqual("recursive", checkouts[0]["with"]["submodules"])


class BuildManagedWorkflowTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.workflow = load("build-managed.yml")

    def test_triggers_include_pull_request_and_reusable_call(self) -> None:
        on = triggers(self.workflow)
        self.assertIn("pull_request", on)
        self.assertIn("workflow_dispatch", on)
        self.assertIn("workflow_call", on)
        require_native = on["workflow_call"]["inputs"]["require_native"]
        self.assertEqual("boolean", require_native["type"])
        self.assertFalse(require_native["default"])

    def test_pack_path_downloads_and_asserts_same_run_artifact(self) -> None:
        text = job_text(self.workflow, "test")
        self.assertIn("actions/download-artifact@v4", text)
        self.assertIn("zvec-native-${{ matrix.rid }}", text)
        self.assertIn("deploy-native-artifact.sh", text)

    def test_standalone_path_fetches_host_rid_native(self) -> None:
        text = job_text(self.workflow, "test")
        self.assertIn("fetch-prebuilt-natives.sh --rids \"${{ matrix.rid }}\"", text)
        self.assertIn("Assert host native staged", text)

    def test_tests_require_real_native_and_run_net8_only(self) -> None:
        test_job = self.workflow["jobs"]["test"]
        test_step = next(
            step
            for step in test_job["steps"]
            if step.get("name") == "Test (unit + integration)"
        )
        self.assertEqual("1", test_step["env"]["ZVEC_REQUIRE_NATIVE"])
        self.assertIn("-f net8.0", test_step["run"])
        self.assertNotIn("submodules: recursive", job_text(self.workflow, "test"))


class PackWorkflowTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.workflow = load("pack.yml")
        cls.jobs = cls.workflow["jobs"]

    def test_job_graph_is_fetch_android_managed_then_pack(self) -> None:
        self.assertEqual(
            {
                "fetch-natives",
                "natives-android-x64",
                "managed",
                "pack",
                "validate-consumer",
            },
            set(self.jobs),
        )
        self.assertNotIn("needs", self.jobs["fetch-natives"])
        self.assertEqual(
            ["fetch-natives"], self.jobs["managed"]["needs"]
        )
        self.assertEqual(
            "build-managed.yml", self.jobs["managed"]["uses"].split("/")[-1]
        )
        self.assertTrue(self.jobs["managed"]["with"]["require_native"])
        self.assertEqual(
            ["fetch-natives", "natives-android-x64", "managed"],
            self.jobs["pack"]["needs"],
        )
        needs = self.jobs["validate-consumer"]["needs"]
        self.assertEqual(["pack"], [needs] if isinstance(needs, str) else needs)
        self.assertEqual(
            "build-native-android-x64.yml",
            self.jobs["natives-android-x64"]["uses"].split("/")[-1],
        )

    def test_soft_rids_input_never_defaults_or_accepts_android(self) -> None:
        dispatch = triggers(self.workflow)["workflow_dispatch"]["inputs"]["soft_rids"]
        self.assertEqual("string", dispatch["type"])
        self.assertEqual("", dispatch["default"])
        call = triggers(self.workflow)["workflow_call"]["inputs"]["soft_rids"]
        self.assertEqual("string", call["type"])
        text = (WORKFLOWS / "pack.yml").read_text(encoding="utf-8")
        self.assertIn("android-x64", text)
        self.assertIn("never android-x64", text)

    def test_fetch_job_uses_prebuilt_script_and_uploads_eleven_artifacts(self) -> None:
        text = job_text(self.workflow, "fetch-natives")
        self.assertIn(
            'fetch-prebuilt-natives.sh --rids all --soft-rids "$SOFT_RIDS"', text
        )
        self.assertIn("Assert fetched count = 11 - soft", text)
        artifact_names = {
            step["with"]["name"]
            for step in self.jobs["fetch-natives"]["steps"]
            if str(step.get("uses", "")).startswith("actions/upload-artifact@")
        }
        expected = {f"zvec-native-{rid}" for rid in PREBUILT_RIDS}
        self.assertEqual(expected, artifact_names)
        self.assertEqual(11, len(artifact_names))

    def test_pack_job_assembles_and_asserts_twelve_rids(self) -> None:
        text = job_text(self.workflow, "pack")
        self.assertIn("assemble-pack-runtimes.sh", text)
        self.assertIn("--soft-rids", text)
        self.assertIn("check-nupkg.py", text)
        self.assertIn("--expect-version", text)
        self.assertEqual("1.0.0-rc1", self.workflow["env"]["PACKAGE_VERSION"])
        self.assertIn("--max-mib 250", text)
        self.assertNotIn("500", text)
        self.assertIn("nuget-packages", text)

    def test_check_nupkg_expects_commit_and_version(self) -> None:
        text = job_text(self.workflow, "pack")
        self.assertIn("--expect-commit", text)
        self.assertIn("--expect-version", text)
        self.assertIn("--optional-rids", text)

    def test_soft_input_cannot_make_android_x64_optional(self) -> None:
        pack_text = job_text(self.workflow, "pack")
        self.assertIn("--optional-rids", pack_text)
        self.assertIn("inputs.soft_rids", pack_text)
        consumer = self.jobs["validate-consumer"]
        self.assertEqual("needs.pack.result == 'success'", consumer["if"])
        matrix = consumer["strategy"]["matrix"]["include"]
        self.assertNotIn("android-x64", {entry["rid"] for entry in matrix})
        for entry in matrix:
            skip = entry["skip"]
            self.assertIn("contains", skip)
            self.assertIn(f"',{entry['rid']},'", skip)
            self.assertIn("inputs.soft_rids", skip)

    def test_consumer_matrix_covers_win_glibc_and_musl(self) -> None:
        matrix = self.jobs["validate-consumer"]["strategy"]["matrix"]["include"]
        rids = {entry["rid"] for entry in matrix}
        self.assertEqual({"win-x64", "linux-x64", "linux-musl-x64"}, rids)
        musl = next(entry for entry in matrix if entry["rid"] == "linux-musl-x64")
        self.assertEqual(
            "mcr.microsoft.com/dotnet/sdk:8.0-alpine", musl["container"]
        )
        text = job_text(self.workflow, "validate-consumer")
        self.assertIn("soft_rids", text)
        self.assertIn("matrix.rid", text)
        self.assertIn("validate-consumer.sh", text)
        self.assertIn("apk add --no-cache bash python3", text)

    def test_reusable_call_output_still_publishes_nuget_packages(self) -> None:
        outputs = triggers(self.workflow)["workflow_call"]["outputs"]
        self.assertEqual("nuget-packages", outputs["nupkg-name"]["value"])


class AndroidX64WorkflowTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.workflow = load("build-native-android-x64.yml")
        cls.text = (WORKFLOWS / "build-native-android-x64.yml").read_text(
            encoding="utf-8"
        )

    def test_ndk_and_abi_are_pinned(self) -> None:
        self.assertIn("ndk-version: r26d", self.text)
        self.assertIn("./build/ci/build-android.sh x86_64", self.text)
        self.assertIn("chmod +x build/ci/build-android.sh build/ci/deploy-native.sh", self.text)
        self.assertIn("ANDROID_NDK_HOME", self.text)

    def test_pins_cmake_below_4_5_for_boost_source_group(self) -> None:
        self.assertIn("cmake==4.4.5", self.text)
        self.assertIn("GITHUB_PATH", self.text)
        self.assertIn("$RUNNER_TEMP/cmake-pinned/bin", self.text)

    def test_validates_android_x64_elf_before_upload(self) -> None:
        self.assertIn("--rid android-x64", self.text)
        self.assertIn("--expect-format elf", self.text)
        self.assertIn("--expect-machine x64", self.text)
        steps = [step.get("name") for step in all_steps(self.workflow)]
        self.assertIn("Validate Android x64 ELF", steps)

    def test_uploads_android_x64_artifact(self) -> None:
        uploads = [
            step
            for step in all_steps(self.workflow)
            if str(step.get("uses", "")).startswith("actions/upload-artifact@")
        ]
        self.assertEqual(1, len(uploads))
        self.assertEqual("zvec-native-android-x64", uploads[0]["with"]["name"])
        self.assertEqual(
            "src/Core/ZVec.NET/runtimes/android-x64/native/*",
            uploads[0]["with"]["path"],
        )
        self.assertEqual("error", uploads[0]["with"]["if-no-files-found"])


class PublishWorkflowTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.workflow = load("publish-nuget.yml")
        cls.text = (WORKFLOWS / "publish-nuget.yml").read_text(encoding="utf-8")

    def test_tag_and_dispatch_triggers_exist(self) -> None:
        on = triggers(self.workflow)
        self.assertEqual(["v*"], on["push"]["tags"])
        self.assertIn("workflow_dispatch", on)

    def test_release_line_guard_and_same_sha_pack_reuse(self) -> None:
        self.assertIn("guard-release-line", self.workflow["jobs"])
        self.assertIn("origin/release/", self.text)
        self.assertIn("head_sha", self.text)
        self.assertIn("./.github/workflows/pack.yml", self.text)
        self.assertIn("refs/tags/v", self.text)

    def test_version_check_matches_nupkg_name_to_tag(self) -> None:
        # The tag v1.0.0-rc1 must equal ZVec.NET.1.0.0-rc1.nupkg (plain SemVer, no +metadata).
        self.assertIn("check-nupkg.py", self.text)
        self.assertIn('--tag "$TAG"', self.text)
        self.assertIn("v1.0.0-rc1", self.text)
        self.assertIn("--max-mib 250", self.text)


class DocsWorkflowTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.workflow = load("docs.yml")
        cls.text = (WORKFLOWS / "docs.yml").read_text(encoding="utf-8")

    def test_tag_and_dispatch_publish_versioned_mike_docs(self) -> None:
        on = triggers(self.workflow)
        self.assertEqual(["v*"], on["push"]["tags"])
        self.assertEqual(["main"], on["push"]["branches"])
        self.assertIn("workflow_dispatch", on)
        self.assertIn("mike deploy --push --update-aliases", self.text)
        self.assertIn('"${VERSION}" latest', self.text)
        self.assertIn("mike set-default --push latest", self.text)
        self.assertIn("resolve-mike-version.sh", self.text)


if __name__ == "__main__":
    unittest.main()
