"""CI source binding and Windows structure contracts."""
import tempfile
import subprocess
import unittest
from pathlib import Path
import sys
from unittest.mock import patch
import yaml

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
import validate_repository as repository_validator


class CiStructureContractTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)

    def test_repository_files_accepts_gitlink_without_reading_submodule_contents(self) -> None:
        def git(*arguments: str) -> None:
            subprocess.run(
                ["git", *arguments], cwd=self.root, check=True, capture_output=True
            )

        git("init", "--quiet")
        readme = self.root / "README.md"
        readme.write_text("# Test repository\n", encoding="utf-8")
        git("add", "README.md")
        # A gitlink records a foreign commit; its object need not exist locally.
        git("update-index", "--add", "--cacheinfo", "160000", "1" * 40,
            "third-party/example")
        submodule = self.root / "third-party/example"
        with patch.object(repository_validator, "ROOT", self.root):
            for state in ("absent", "empty", "populated"):
                with self.subTest(state=state):
                    if state == "empty":
                        submodule.mkdir(parents=True)
                    elif state == "populated":
                        (submodule / "invalid.py").write_text("invalid Python!", encoding="utf-8")
                    self.assertEqual([readme], repository_validator.repository_files())
                    tracked = repository_validator._git_tracked_paths()
                    self.assertEqual([readme], repository_validator.repository_files(tracked))

    def test_ci_structure_checkout_fetches_complete_history(self) -> None:
        workflow = (ROOT / ".github/workflows/ci.yml").read_text(encoding="utf-8")
        structure_job = workflow.split("  python-worker:", 1)[0]

        self.assertIn("fetch-depth: 0", structure_job)

    def test_ci_push_checks_main_and_integration_trunk(self) -> None:
        for relative in (
            ".github/workflows/ci.yml",
            "docs/ci/workflow-templates/ci.yml",
        ):
            with self.subTest(workflow=relative):
                workflow = yaml.load(
                    (ROOT / relative).read_text(encoding="utf-8"),
                    Loader=yaml.BaseLoader,
                )
                self.assertEqual(
                    ["main", "*.*.x", "*.*.*"], workflow["on"]["push"]["branches"]
                )
                self.assertIn("pull_request", workflow["on"])

    def test_scoped_workflow_retains_repository_workflow_policy(self) -> None:
        errors: list[str] = []
        repository_validator.validate_workflows(errors)
        self.assertEqual([], errors)

    def test_ci_jobs_bind_one_exact_event_source_and_current_base(self) -> None:
        expected_ref = "${{ github.event.pull_request.head.sha || github.sha }}"
        expected_base = "${{ github.event.pull_request.base.sha }}"
        expected_head = "${{ github.event.pull_request.head.sha }}"

        for relative in (
            ".github/workflows/ci.yml",
            "docs/ci/workflow-templates/ci.yml",
        ):
            with self.subTest(workflow=relative):
                workflow = yaml.safe_load((ROOT / relative).read_text(encoding="utf-8"))
                jobs = workflow["jobs"]
                checkout_steps = [
                    step
                    for job in jobs.values()
                    for step in job["steps"]
                    if str(step.get("uses", "")).startswith("actions/checkout@")
                ]

                self.assertEqual(8, len(checkout_steps))
                for step in checkout_steps:
                    checkout_with = step["with"]
                    self.assertEqual(expected_ref, checkout_with["ref"])
                    self.assertIs(False, checkout_with["persist-credentials"])
                    self.assertEqual(0, checkout_with["fetch-depth"])
                    self.assertNotIn("github.ref", checkout_with["ref"])
                    self.assertNotIn("refs/pull/", checkout_with["ref"])

                freshness = next(
                    step
                    for step in jobs["structure"]["steps"]
                    if step.get("name")
                    == "Require PR head to contain the exact reviewed base"
                )
                self.assertEqual("github.event_name == 'pull_request'", freshness["if"])
                self.assertEqual(expected_base, freshness["env"]["NFC_PR_BASE_SHA"])
                self.assertEqual(expected_head, freshness["env"]["NFC_PR_HEAD_SHA"])
                self.assertEqual("pwsh", freshness["shell"])
                script = freshness["run"]
                self.assertIn(
                    "$actualHead = & git rev-parse --verify HEAD",
                    script,
                )
                self.assertIn("$revParseStatus = $LASTEXITCODE", script)
                self.assertLess(
                    script.index("$revParseStatus = $LASTEXITCODE"),
                    script.index("if ($revParseStatus -ne 0)"),
                )
                self.assertIn("$actualHead = $actualHead.Trim()", script)
                self.assertIn("$actualHead -cne $env:NFC_PR_HEAD_SHA", script)
                self.assertIn(
                    "& git merge-base --is-ancestor $env:NFC_PR_BASE_SHA HEAD",
                    script,
                )
                self.assertIn("$ancestryStatus = $LASTEXITCODE", script)
                self.assertLess(
                    script.index(
                        "& git merge-base --is-ancestor $env:NFC_PR_BASE_SHA HEAD"
                    ),
                    script.index("$ancestryStatus = $LASTEXITCODE"),
                )
                self.assertLess(
                    script.index("$ancestryStatus = $LASTEXITCODE"),
                    script.index("if ($ancestryStatus -ne 0)"),
                )

    def test_composite_action_uses_must_be_pinned_to_a_full_sha(self) -> None:
        action = self.root / ".github/actions/example/action.yml"
        action.parent.mkdir(parents=True)
        pinned = (
            "runs:\n  using: composite\n  steps:\n"
            "    - uses: actions/checkout@9c091bb21b7c1c1d1991bb908d89e4e9dddfe3e0 # v7.0.0\n"
            "    - uses: ./.github/actions/other\n"
        )
        action.write_text(pinned, encoding="utf-8")
        with patch.object(repository_validator, "ROOT", self.root):
            errors: list[str] = []
            repository_validator.validate_action_pins(errors)
            self.assertEqual([], errors)

            action.write_text(pinned + "    - uses: actions/setup-python@v6\n", encoding="utf-8")
            errors = []
            repository_validator.validate_action_pins(errors)
        self.assertEqual(
            [
                "third-party action is not pinned to a full SHA in "
                ".github/actions/example/action.yml:6: actions/setup-python@v6"
            ],
            [error.replace("\\", "/") for error in errors],
        )

    def test_ci_workflow_validator_requires_the_closed_dotnet_shard_matrices(self) -> None:
        root = Path(__file__).resolve().parents[2]
        workflow = (root / ".github/workflows/ci.yml").read_text(encoding="utf-8")

        def errors_for(text: str) -> list[str]:
            errors: list[str] = []
            repository_validator.validate_ci_dotnet_shard_matrix(text, errors)
            return errors

        self.assertEqual([], errors_for(workflow))
        for job in ("dotnet-test", "testdata-mirror"):
            for name, change in (
                ("short", lambda strategy: strategy["matrix"]["shard"].remove("bootstrap-group03-08")),
                ("extra-axis", lambda strategy: strategy["matrix"].update(exclude=[{"shard": "ui-part1"}])),
                ("fail-fast", lambda strategy: strategy.update({"fail-fast": True})),
            ):
                with self.subTest(job=job, case=name):
                    parsed = yaml.safe_load(workflow)
                    change(parsed["jobs"][job]["strategy"])
                    self.assertTrue(errors_for(yaml.safe_dump(parsed, sort_keys=False)))
        self.assertTrue(errors_for("jobs: ["))

    def test_ci_workflow_validator_rejects_every_non_windows_topology(self) -> None:
        expected_jobs = {
            "scope",
            "structure",
            "python-worker",
            "repository-scripts",
            "dotnet-build",
            "dotnet-test",
            "dotnet",
            "testdata-mirror",
        }

        def workflow_text(overrides: dict[str, object] | None = None) -> str:
            jobs: dict[str, object] = {
                name: {"runs-on": "windows-latest", "steps": []}
                for name in expected_jobs
            }
            jobs.update(overrides or {})
            return yaml.safe_dump({"jobs": jobs}, sort_keys=False)

        workflow_path = self.root / "ci.yml"
        workflow_path.write_text(workflow_text(), encoding="utf-8")
        errors: list[str] = []
        repository_validator._validate_windows_only_ci_topology(  # noqa: SLF001
            workflow_path,
            errors,
        )
        self.assertEqual([], errors)

        invalid_cases: tuple[tuple[str, dict[str, object]], ...] = (
            ("script-runner", {"repository-scripts": {"runs-on": "ubuntu-latest", "steps": []}}),
            ("ubuntu", {"structure": {"runs-on": "ubuntu-latest", "steps": []}}),
            ("macos", {"structure": {"runs-on": "macos-latest", "steps": []}}),
            ("self-hosted", {"structure": {"runs-on": "self-hosted", "steps": []}}),
            ("expression", {"structure": {"runs-on": "${{ matrix.runner }}", "steps": []}}),
            ("sequence", {"structure": {"runs-on": ["self-hosted", "Windows"], "steps": []}}),
            ("missing-runner", {"structure": {"steps": []}}),
            ("extra-job", {"extra": {"runs-on": "windows-latest", "steps": []}}),
        )
        for name, override in invalid_cases:
            with self.subTest(case=name):
                workflow_path.write_text(workflow_text(override), encoding="utf-8")
                errors = []
                repository_validator._validate_windows_only_ci_topology(  # noqa: SLF001
                    workflow_path,
                    errors,
                )
                self.assertTrue(errors)

        missing_job_text = workflow_text()
        parsed = yaml.safe_load(missing_job_text)
        del parsed["jobs"]["structure"]
        workflow_path.write_text(
            yaml.safe_dump(parsed, sort_keys=False),
            encoding="utf-8",
        )
        errors = []
        repository_validator._validate_windows_only_ci_topology(  # noqa: SLF001
            workflow_path,
            errors,
        )
        self.assertTrue(errors)

        workflow_path.write_text("jobs: [", encoding="utf-8")
        errors = []
        repository_validator._validate_windows_only_ci_topology(  # noqa: SLF001
            workflow_path,
            errors,
        )
        self.assertTrue(errors)
