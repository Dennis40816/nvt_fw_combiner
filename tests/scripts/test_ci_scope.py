"""PR scope decisions and aggregate admission stay fail closed."""

from __future__ import annotations

import contextlib
import hashlib
import io
import json
import os
import subprocess
import sys
from pathlib import Path
from unittest.mock import Mock, patch

import pytest
import yaml

from scripts import ci_scope, testdata_mirror_check, verify
from scripts.authority_check import Change, Git

ROOT = Path(__file__).resolve().parents[2]
BASE = "a" * 40
HEAD = "b" * 40
RAW_DIFF = (
    b":100644 100644 " + b"a" * 40 + b" " + b"b" * 40 + b" M\0docs/ci/example.md\0"
)
# Independent expected routes; changing the production table must not rewrite these.
ALL = (True, True, True)
PLAIN = (True, False, True)
POLICY = (False, False, True)


@pytest.mark.parametrize(
    ("paths", "expected"),
    [
        (["docs/ci/example.md"], ALL),
        (["docs/adr/example.md"], ALL),
        (["docs/contracts/example.json"], ALL),
        (["docs/user-scripts/example.py"], ALL),
        (["docs/references/confidential-references.json"], ALL),
        (["SPEC.md"], PLAIN),
        (["CHANGELOG.md"], PLAIN),
        (["README.md"], PLAIN),
        (["scripts/example.py"], ALL),
        (["scripts/measure-startup.ps1"], ALL),
        (["scripts/ic_files_routes.json"], ALL),
        (["scripts/verify.py"], ALL),
        (["scripts/ci_scope.py"], ALL),
        (["scripts/authority_check.py"], ALL),
        (["scripts/testdata_mirror_check.py"], ALL),
        ([".github/workflows/release.yml"], POLICY),
        ([".github/workflows/ci.yml"], ALL),
        ([".github/actions/setup/action.yml"], ALL),
        (["src/App/File.cs"], ALL),
        (["tests/App.Tests/File.cs"], ALL),
        (["tests/scripts/test_example.py"], POLICY),
        (["tests/scripts/nested/test_example.py"], POLICY),
        (["tests/scripts/new-input.txt"], ALL),
        (["tests/scripts/nested/example.json"], ALL),
        (["tests/scripts/test_example.py.txt"], ALL),
        (["tests/scripts/fixtures/predecessor-comparison/example.json"], PLAIN),
        (["profiles/new.json"], ALL),
        (["testdata"], ALL),
        (["testdata/vector.json"], ALL),
        ([".gitmodules"], ALL),
        (["Directory.Build.props"], ALL),
        (["global.json"], ALL),
        (["NuGet.config"], ALL),
        (["NvtFwCombiner.slnx"], ALL),
        (["core-packages.json"], ALL),
        (["eng/build.targets"], ALL),
        (["external-tools/tool.json"], ALL),
        (["tools/crc-worker/worker.py"], ALL),
        (["AGENTS.md"], PLAIN),
        (["unlisted/new-file.xyz"], ALL),
        (["docs/../unlisted"], ALL),
        (["/docs/example.md"], ALL),
        (["docs\\example.md"], ALL),
        (["tests/scripts/test_example.py", "src/App/File.cs"], ALL),
        ([], ALL),
    ],
)
def test_path_table(paths: list[str], expected: tuple[bool, bool, bool]) -> None:
    # The table is the route that returns when per-PR mirror coverage is restored.
    with patch.object(ci_scope, "MIRROR_ON_PULL_REQUESTS", True):
        assert ci_scope.classify_paths(paths, "pull_request") == dict(
            zip(ci_scope.KEYS, expected)
        )


@pytest.mark.parametrize(
    ("paths", "expected"),
    [
        (["docs/ci/example.md"], PLAIN),
        (["scripts/example.py"], PLAIN),
        (["scripts/verify.py"], PLAIN),
        (["scripts/ci_scope.py"], PLAIN),
        ([".github/workflows/ci.yml"], PLAIN),
        ([".github/actions/setup/action.yml"], PLAIN),
        (["src/App/File.cs"], PLAIN),
        (["unlisted/new-file.xyz"], PLAIN),
        (["docs\\example.md"], PLAIN),
        ([], PLAIN),
        (["README.md"], PLAIN),
        (["tests/scripts/test_example.py"], POLICY),
        (["testdata"], ALL),
        (["testdata/vector.json"], ALL),
        ([".gitmodules"], ALL),
        (["scripts/testdata_mirror_check.py"], ALL),
        ([".github/actions/checkout-testdata/action.yml"], ALL),
        (["docs/references/g0-output-baseline/recipes.json"], ALL),
        (["tests/NvtFwCombiner.Bootstrap.Tests/Nt51925CanonicalGoldenTests.cs"], ALL),
        (["tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleOutputBytesTests.Inputs.cs"], ALL),
        (["tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.cs"], PLAIN),
        (["src/App/File.cs", "testdata"], ALL),
        (["tests/scripts/test_example.py", "testdata"], ALL),
    ],
)
def test_pull_requests_defer_the_mirror_until_the_release(
    paths: list[str], expected: tuple[bool, bool, bool]
) -> None:
    # Keep the temporary PR deferral except for mirror data, checks and NT51925 consumers.
    assert ci_scope.MIRROR_ON_PULL_REQUESTS is False
    assert ci_scope.classify_paths(paths, "pull_request") == dict(
        zip(ci_scope.KEYS, expected)
    )
    assert ci_scope.classify_paths(paths, "push") == dict.fromkeys(ci_scope.KEYS, True)


@pytest.mark.parametrize(
    "event", ["push", "workflow_dispatch", "", "pull_request_target"]
)
def test_only_pull_requests_can_skip(event: str) -> None:
    assert ci_scope.classify_paths(
        ["tests/scripts/test_example.py"], event
    ) == dict.fromkeys(ci_scope.KEYS, True)


def fake_git(changes: tuple[Change, ...]) -> Mock:
    git = Mock(spec=Git)
    git.commit.side_effect = lambda revision: HEAD if revision == "HEAD" else revision
    git.merge_base.return_value = BASE
    git.changes.return_value = changes
    git.run.return_value = RAW_DIFF
    return git


@pytest.mark.parametrize(
    "status, paths, expected",
    [
        ("R", ("src/App/File.cs", "tests/scripts/moved.txt"), PLAIN),
        ("R", ("tests/scripts/old.py", "src/App/File.cs"), PLAIN),
        ("R", ("docs/old name.md", "tests/scripts/new name.py"), PLAIN),
        ("C", ("src/App/File.cs", "tests/scripts/copy.txt"), PLAIN),
        ("D", ("scripts/verify.py",), PLAIN),
        ("D", ("tests/scripts/old.py",), POLICY),
        ("M", ("testdata",), ALL),
        ("R", ("testdata/old.json", "src/App/File.cs"), ALL),
    ],
)
def test_git_changes_include_rename_copy_deletion_and_pointer(
    status: str,
    paths: tuple[str, ...],
    expected: tuple[bool, bool, bool],
) -> None:
    # Exercise the existing NUL-delimited reader, including whitespace in names.
    raw = (
        "\0".join((status + ("100" if status in {"R", "C"} else ""), *paths)) + "\0"
    ).encode()
    if any(path.startswith(ci_scope.TESTDATA_PREFIX) for path in paths):
        # Test data changes need the pin bump; it routes like the data it names.
        raw += b"M\0" + ci_scope.TESTDATA_PIN.encode() + b"\0"
    with patch.object(Git, "run_with_warnings", return_value=(raw, "")):
        changes = Git(ROOT).changes(BASE, HEAD)
    with patch.object(ci_scope, "Git", return_value=fake_git(changes)):
        scope = ci_scope.calculate_scope(ROOT, "pull_request", BASE, HEAD)
    assert tuple(scope[key] for key in ci_scope.KEYS) == expected
    assert scope["headSha"] == HEAD
    assert scope["diffDigest"] == hashlib.sha256(RAW_DIFF).hexdigest()


def scope_environment(tmp_path: Path) -> dict[str, str]:
    event = tmp_path / "event.json"
    event.write_text(
        json.dumps({"pull_request": {"base": {"sha": BASE}, "head": {"sha": HEAD}}}),
        encoding="utf-8",
    )
    return {"GITHUB_EVENT_NAME": "pull_request", "GITHUB_EVENT_PATH": str(event)}


@pytest.mark.parametrize(
    "field, value",
    [
        ("headSha", "c" * 40),
        ("baseSha", "c" * 40),
        ("diffDigest", "0" * 64),
        ("dotnet", True),
        ("dotnet", 0),
        ("mirror", True),
        ("python", False),
        ("event", "push"),
        ("unexpected", True),
    ],
)
def test_scope_validation_rejects_stale_or_forged_results(
    tmp_path: Path, field: str, value: object
) -> None:
    environment = scope_environment(tmp_path)
    with patch.object(
        ci_scope,
        "Git",
        return_value=fake_git((Change("M", ("tests/scripts/new.py",)),)),
    ):
        scope = ci_scope.calculate_scope(ROOT, "pull_request", BASE, HEAD)
        path = tmp_path / "scope.json"
        scope[field] = value
        path.write_text(json.dumps(scope), encoding="utf-8")
        with pytest.raises(RuntimeError, match="head SHA, diff digest and rules"):
            ci_scope.validated_scope(path, ROOT, environment)


def test_scope_requires_actual_checkout_and_full_event_shas() -> None:
    git = fake_git(())
    git.commit.side_effect = [BASE, HEAD, "c" * 40]
    with (
        patch.object(ci_scope, "Git", return_value=git),
        pytest.raises(RuntimeError, match="checked-out head"),
    ):
        ci_scope.calculate_scope(ROOT, "pull_request", BASE, HEAD)
    git = fake_git(())
    git.commit.side_effect = [BASE, HEAD, HEAD]
    with (
        patch.object(ci_scope, "Git", return_value=git),
        pytest.raises(RuntimeError, match="exact event SHAs"),
    ):
        ci_scope.calculate_scope(ROOT, "pull_request", BASE[:8], HEAD)
    with pytest.raises(KeyError):
        ci_scope.event_revisions({"GITHUB_EVENT_NAME": "pull_request"})


def test_cli_publishes_three_lowercase_booleans_and_a_bound_decision(
    tmp_path: Path,
) -> None:
    output = tmp_path / "scope.json"
    github_output = tmp_path / "outputs.txt"
    environment = {**scope_environment(tmp_path), "GITHUB_OUTPUT": str(github_output)}
    with (
        patch.dict(os.environ, environment),
        patch("sys.argv", ["ci_scope.py", "--output", str(output)]),
        patch.object(
            ci_scope,
            "Git",
            return_value=fake_git((Change("M", ("tests/scripts/new.py",)),)),
        ),
    ):
        assert ci_scope.main() == 0
        assert ci_scope.validated_scope(output, ROOT, environment)["dotnet"] is False
    assert (
        github_output.read_text(encoding="utf-8")
        == "dotnet=false\nmirror=false\npython=true\n"
    )


def test_git_failure_cannot_publish_a_skip(tmp_path: Path) -> None:
    git = fake_git(())
    git.changes.side_effect = RuntimeError("diff failed")
    output = tmp_path / "scope.json"
    with (
        patch.dict(os.environ, scope_environment(tmp_path)),
        patch("sys.argv", ["ci_scope.py", "--output", str(output)]),
        patch.object(ci_scope, "Git", return_value=git),
        pytest.raises(RuntimeError, match="diff failed"),
    ):
        ci_scope.main()
    assert not output.exists()


@pytest.mark.parametrize("result", ["success", "failure", "cancelled", "skipped", ""])
def test_python_cli_validates_scope_before_admitting_the_matrix(
    tmp_path: Path, result: str
) -> None:
    output = tmp_path / "scope.json"
    environment = {**scope_environment(tmp_path), "NFC_CI_SCOPE_RESULT": "success"}
    with (
        patch.dict(os.environ, environment),
        patch(
            "sys.argv",
            ["ci_scope.py", "--output", str(output), "--verify-python-result", result],
        ),
        patch.object(
            ci_scope,
            "Git",
            return_value=fake_git((Change("M", ("tests/scripts/new.py",)),)),
        ),
    ):
        output.write_text(
            json.dumps(ci_scope.calculate_scope(ROOT, "pull_request", BASE, HEAD)),
            encoding="utf-8",
        )
        if result == "success":
            assert ci_scope.main() == 0
        else:
            with pytest.raises(RuntimeError, match="did not complete successfully"):
                ci_scope.main()
        scope = json.loads(output.read_text(encoding="utf-8"))
        scope["headSha"] = "c" * 40
        output.write_text(json.dumps(scope), encoding="utf-8")
        with pytest.raises(RuntimeError, match="head SHA, diff digest and rules"):
            ci_scope.main()


@pytest.mark.parametrize(
    "python_result, scope_result, tamper, error",
    [
        ("success", "success", False, None),
        ("failure", "success", False, "did not complete successfully"),
        ("success", "failure", False, "CI scope job did not succeed"),
        ("success", "success", True, "head SHA, diff digest and rules"),
    ],
)
def test_workflow_python_gate_as_a_subprocess(
    tmp_path: Path,
    python_result: str,
    scope_result: str,
    tamper: bool,
    error: str | None,
) -> None:
    head = Git(ROOT).commit("HEAD")
    event = tmp_path / "event.json"
    event.write_text(
        json.dumps({"pull_request": {"base": {"sha": head}, "head": {"sha": head}}}),
        encoding="utf-8",
    )
    output = tmp_path / "scope.json"
    scope = ci_scope.calculate_scope(ROOT, "pull_request", head, head)
    if tamper:
        scope["diffDigest"] = "0" * 64
    output.write_text(json.dumps(scope), encoding="utf-8")
    result = subprocess.run(
        [
            sys.executable,
            "scripts/ci_scope.py",
            "--output",
            str(output),
            "--verify-python-result",
            python_result,
        ],
        cwd=ROOT,
        env={
            **os.environ,
            "GITHUB_EVENT_NAME": "pull_request",
            "GITHUB_EVENT_PATH": str(event),
            "NFC_CI_SCOPE_RESULT": scope_result,
        },
        capture_output=True,
        text=True,
        check=False,
    )
    if error is None:
        assert result.returncode == 0, result.stderr
        assert json.loads(result.stdout) == scope
    else:
        assert result.returncode != 0
        assert error in result.stderr


def test_same_paths_with_different_blobs_change_the_diff_digest() -> None:
    git = fake_git((Change("M", ("tests/scripts/new.py",)),))
    with patch.object(ci_scope, "Git", return_value=git):
        first = ci_scope.calculate_scope(ROOT, "pull_request", BASE, HEAD)
        git.run.return_value = RAW_DIFF.replace(b"b" * 40, b"c" * 40)
        second = ci_scope.calculate_scope(ROOT, "pull_request", BASE, HEAD)
    assert first["diffDigest"] != second["diffDigest"]


def test_push_scope_cannot_be_forged_into_a_skip(tmp_path: Path) -> None:
    git = fake_git(())
    with patch.object(ci_scope, "Git", return_value=git):
        scope = ci_scope.calculate_scope(ROOT, "push", HEAD, HEAD)
        assert all(scope[key] is True for key in ci_scope.KEYS)
        git.changes.assert_not_called()
        scope["dotnet"] = False
        path = tmp_path / "scope.json"
        path.write_text(json.dumps(scope), encoding="utf-8")
        with pytest.raises(RuntimeError, match="head SHA, diff digest and rules"):
            ci_scope.validated_scope(
                path, ROOT, {"GITHUB_EVENT_NAME": "push", "GITHUB_SHA": HEAD}
            )


@pytest.mark.parametrize("text", ["{", "{}", "[]"])
def test_missing_or_malformed_scope_cannot_authorize_a_skip(
    tmp_path: Path, text: str
) -> None:
    environment = {
        **scope_environment(tmp_path),
        "NFC_CI_SCOPE_FILE": str(tmp_path / "scope.json"),
        "NFC_CI_SCOPE_RESULT": "success",
    }
    Path(environment["NFC_CI_SCOPE_FILE"]).write_text(text, encoding="utf-8")
    with (
        patch.object(ci_scope, "Git", return_value=fake_git(())),
        patch.dict(os.environ, environment),
        pytest.raises((RuntimeError, ValueError)),
    ):
        verify.finalize_ci_dotnet_evidence(tmp_path)


def test_absent_scope_artifact_cannot_authorize_a_skip(tmp_path: Path) -> None:
    with patch.dict(
        os.environ,
        {
            "NFC_CI_SCOPE_FILE": str(tmp_path / "missing.json"),
            "NFC_CI_SCOPE_RESULT": "success",
        },
    ):
        with pytest.raises(FileNotFoundError):
            verify.finalize_ci_dotnet_evidence(tmp_path)


@pytest.mark.parametrize("build", ["success", "failure", "cancelled", "skipped", ""])
@pytest.mark.parametrize("test", ["success", "failure", "cancelled", "skipped", ""])
def test_finalizer_requires_validated_scope_and_only_authorized_skips(
    tmp_path: Path,
    build: str,
    test: str,
) -> None:
    environment = {
        **scope_environment(tmp_path),
        "NFC_CI_SCOPE_FILE": str(tmp_path / "scope.json"),
        "NFC_CI_SCOPE_RESULT": "success",
        "NFC_CI_DOTNET_BUILD_RESULT": build,
        "NFC_CI_DOTNET_TEST_RESULT": test,
        "GITHUB_STEP_SUMMARY": str(tmp_path / "summary.md"),
    }
    with patch.object(
        ci_scope,
        "Git",
        return_value=fake_git((Change("M", ("tests/scripts/new.py",)),)),
    ):
        scope = ci_scope.calculate_scope(ROOT, "pull_request", BASE, HEAD)
        Path(environment["NFC_CI_SCOPE_FILE"]).write_text(
            json.dumps(scope), encoding="utf-8"
        )
        with (
            patch.dict(os.environ, environment),
            patch.object(verify, "require_ci_dotnet_artifact_roots") as artifacts,
        ):
            if build == test == "skipped":
                output = io.StringIO()
                with contextlib.redirect_stdout(output):
                    verify.finalize_ci_dotnet_evidence(tmp_path / "missing-artifacts")
                assert "does not require .NET evidence" in output.getvalue()
                assert HEAD in (tmp_path / "summary.md").read_text(encoding="utf-8")
                artifacts.assert_not_called()
            else:
                with pytest.raises(RuntimeError, match="did not authorize"):
                    verify.finalize_ci_dotnet_evidence(tmp_path / "missing-artifacts")


@pytest.mark.parametrize("result", ["failure", "cancelled", "skipped", ""])
def test_failed_scope_job_cannot_authorize_a_skip(tmp_path: Path, result: str) -> None:
    with patch.dict(
        os.environ,
        {
            "NFC_CI_SCOPE_FILE": str(tmp_path / "missing.json"),
            "NFC_CI_SCOPE_RESULT": result,
        },
    ):
        with pytest.raises(RuntimeError, match="scope job did not succeed"):
            verify.finalize_ci_dotnet_evidence(tmp_path)


def test_required_dotnet_scope_retains_the_existing_evidence_gate(
    tmp_path: Path,
) -> None:
    environment = {
        **scope_environment(tmp_path),
        "NFC_CI_SCOPE_FILE": str(tmp_path / "scope.json"),
        "NFC_CI_SCOPE_RESULT": "success",
        "NFC_CI_DOTNET_BUILD_RESULT": "skipped",
        "NFC_CI_DOTNET_TEST_RESULT": "skipped",
    }
    with patch.object(
        ci_scope, "Git", return_value=fake_git((Change("M", ("src/App/File.cs",)),))
    ):
        Path(environment["NFC_CI_SCOPE_FILE"]).write_text(
            json.dumps(ci_scope.calculate_scope(ROOT, "pull_request", BASE, HEAD)),
            encoding="utf-8",
        )
        with (
            patch.dict(os.environ, environment),
            pytest.raises(RuntimeError, match="producer failed: skipped"),
        ):
            verify.finalize_ci_dotnet_evidence(tmp_path)


@pytest.mark.parametrize("result", ["success", "failure", "cancelled", "skipped", ""])
def test_required_python_gate_never_admits_incomplete_matrix(result: str) -> None:
    scope = dict.fromkeys(ci_scope.KEYS, True)
    if result == "success":
        ci_scope.require_python_scope(scope, result)
    else:
        with pytest.raises(RuntimeError, match="did not complete successfully"):
            ci_scope.require_python_scope(scope, result)


def test_workflow_has_one_scope_owner_and_unconditional_required_aggregates() -> None:
    workflow = ROOT / ".github/workflows/ci.yml"
    assert (
        workflow.read_bytes()
        == (ROOT / "docs/ci/workflow-templates/ci.yml").read_bytes()
    )
    jobs = yaml.safe_load(workflow.read_text(encoding="utf-8"))["jobs"]
    scope = jobs["scope"]
    assert scope["outputs"] == {
        **{key: "${{ steps.scope.outputs." + key + " }}" for key in ci_scope.KEYS},
        "artifact": "ci-scope-attempt-${{ github.run_attempt }}",
    }
    classify = next(step for step in scope["steps"] if step.get("id") == "scope")
    assert (
        classify["run"]
        == "python scripts/ci_scope.py --output artifacts/ci-scope/scope.json"
    )
    assert "if" not in classify
    assert "continue-on-error" not in classify
    for job, key in (
        ("dotnet-build", "dotnet"),
        ("dotnet-test", "dotnet"),
        ("testdata-mirror", "mirror"),
        ("repository-scripts", "python"),
    ):
        assert jobs[job]["needs"] == ["scope"]
        assert jobs[job]["if"] == (
            f"needs.scope.outputs.{key} == 'true' && "
            "(github.event_name == 'push' || github.event.pull_request.draft == false)"
        )
    for job in ("dotnet", "python-worker"):
        assert "scope" in jobs[job]["needs"]
        assert jobs[job]["if"].startswith("always()")
        assert "outputs" not in jobs[job]["if"]
    finalizer = next(
        step
        for step in jobs["dotnet"]["steps"]
        if "--ci-dotnet-finalize" in step.get("run", "")
    )
    assert finalizer["env"]["NFC_CI_SCOPE_RESULT"] == "${{ needs.scope.result }}"
    assert finalizer["env"]["NFC_CI_SCOPE_FILE"] == "artifacts/ci-scope/scope.json"
    for job in ("dotnet", "python-worker"):
        download = next(
            step
            for step in jobs[job]["steps"]
            if step.get("name") == "Download scope decision"
        )
        assert download["with"]["name"] == "${{ needs.scope.outputs.artifact }}"
        assert "run-id" not in download["with"]
        assert "continue-on-error" not in download


@pytest.mark.parametrize(
    "path, expected",
    [
        ("docs/ci/example.md", 26),
        ("scripts/example.py", 26),
        ("README.md", 26),
        (".github/workflows/release.yml", 8),
        ("tests/scripts/test_example.py", 8),
        ("src/App/File.cs", 26),
        ("testdata", 43),
        ("scripts/testdata_mirror_check.py", 43),
        (".github/workflows/ci.yml", 26),
        ("unlisted/path", 26),
    ],
)
def test_scope_job_counts_match_the_executed_workflow(path: str, expected: int) -> None:
    jobs = yaml.safe_load(
        (ROOT / ".github/workflows/ci.yml").read_text(encoding="utf-8")
    )["jobs"]
    scope = ci_scope.classify_paths([path], "pull_request")
    # Four single jobs always run; the remaining work comes from these producers.
    count = 4 + len(jobs["repository-scripts"]["strategy"]["matrix"]["shard"])
    if scope["dotnet"]:
        count += 1 + len(jobs["dotnet-test"]["strategy"]["matrix"]["shard"])
    if scope["mirror"]:
        count += len(jobs["testdata-mirror"]["strategy"]["matrix"]["shard"])
    assert count == expected


def test_testdata_pin_names_the_mirror_check_pin_file() -> None:
    assert ci_scope.TESTDATA_PIN == (
        f"{testdata_mirror_check.REPOSITORY_TESTDATA_NAME}/{testdata_mirror_check.PIN_FILE}"
    )


@pytest.mark.parametrize(
    "changes",
    [
        pytest.param((), id="nothing-changed"),
        pytest.param((Change("M", ("src/App/File.cs",)),), id="no-test-data"),
        pytest.param(
            (
                Change("M", ("testdata/golden/canonical/manifest.json",)),
                Change("M", ("testdata/nvt-testdata.json",)),
            ),
            id="test-data-and-pin",
        ),
        pytest.param((Change("M", ("testdata/nvt-testdata.json",)),), id="pin-only"),
        pytest.param(
            (Change("C", ("testdata/vector.json", "tests/App.Tests/vector.json")),),
            id="copy-from-unchanged-test-data",
        ),
    ],
)
def test_pull_request_passes_when_the_pin_follows_test_data(
    changes: tuple[Change, ...],
) -> None:
    with patch.object(ci_scope, "Git", return_value=fake_git(changes)):
        scope = ci_scope.calculate_scope(ROOT, "pull_request", BASE, HEAD)
    assert scope["headSha"] == HEAD


@pytest.mark.parametrize(
    "changes",
    [
        pytest.param(
            (Change("M", ("testdata/golden/canonical/manifest.json",)),),
            id="modified",
        ),
        pytest.param((Change("A", ("testdata/new.bin",)),), id="added"),
        pytest.param((Change("D", ("testdata/old.bin",)),), id="deleted"),
        pytest.param(
            (Change("R", ("testdata/old.json", "src/App/File.cs")),),
            id="renamed-out",
        ),
        pytest.param(
            (Change("C", ("src/App/File.cs", "testdata/copy.cs")),),
            id="copied-in",
        ),
    ],
)
def test_pull_request_fails_when_test_data_changes_without_the_pin(
    changes: tuple[Change, ...],
) -> None:
    with (
        patch.object(ci_scope, "Git", return_value=fake_git(changes)),
        pytest.raises(RuntimeError, match="CONTRIBUTING.md") as raised,
    ):
        ci_scope.calculate_scope(ROOT, "pull_request", BASE, HEAD)
    assert ci_scope.TESTDATA_PIN in str(raised.value)
    data = next(path for path in changes[0].paths if path.startswith(ci_scope.TESTDATA_PREFIX))
    assert data in str(raised.value)


def test_missing_pin_report_names_the_first_paths_and_a_count() -> None:
    data = ci_scope.TESTDATA_PREFIX
    changes = tuple(Change("M", (f"{data}case-{index}.json",)) for index in range(7))
    with pytest.raises(RuntimeError) as raised:
        ci_scope.require_testdata_pin(changes)
    assert f"{data}case-4.json and 2 more" in str(raised.value)
    assert f"{data}case-5.json" not in str(raised.value)


def test_push_scope_does_not_check_the_pin() -> None:
    # Pushes read no change list; the merged pull request already passed the check.
    with patch.object(
        ci_scope,
        "Git",
        return_value=fake_git((Change("M", ("testdata/vector.json",)),)),
    ):
        scope = ci_scope.calculate_scope(ROOT, "push", HEAD, HEAD)
    assert scope["event"] == "push"
