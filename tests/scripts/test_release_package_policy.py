"""Deterministic release-package allowlist regressions."""

from __future__ import annotations

import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import threading
import time
import tomllib
import unittest
import zipfile
from collections.abc import Callable
from pathlib import Path
from typing import Any
from unittest import mock

import yaml


ROOT = Path(__file__).resolve().parents[2]


def golden_package_path(
    allowlist: dict[str, Any], case: dict[str, Any], relative_path: str
) -> str:
    case_ids = sorted(item["caseId"] for item in allowlist["cases"])
    case_key = f"c{case_ids.index(case['caseId']) + 1:03d}"
    case_root = Path(case["manifestPath"]).parent.parent.as_posix()
    assert relative_path.startswith(case_root + "/")
    return f"reference/golden/{case_key}/{relative_path[len(case_root) + 1:]}"


SCRIPTS = ROOT / "scripts"
sys.path.insert(0, str(SCRIPTS))

import verify as verify_script  # noqa: E402
import release_promotion_policy as promotion_policy  # noqa: E402

from scripts.testdata_paths import resolve_testdata_root

PACKAGE_SCRIPT = ROOT / "scripts" / "package.ps1"
RELEASE_MANIFEST_SCHEMA = ROOT / "docs" / "contracts" / "release-manifest-v1.schema.json"
RELEASE_WORKFLOW = ROOT / ".github" / "workflows" / "release.yml"
LAUNCHER_PACKAGE_SCRIPT = ROOT / "scripts" / "package-distribution-launcher.ps1"
SMOKE_SCRIPT = ROOT / "scripts" / "smoke-release.ps1"
UPDATE_SOURCE_REGISTRY_TEMPLATE = (
    ROOT / "docs" / "ci" / "update-source-registry.json.in"
)
PROBE_RELATIVE_PATH = Path("external-tools/release-package-policy-probe.txt")
CAPABILITY_POLICY_RELATIVE_PATH = Path(
    "docs/contracts/canonical-capability-policy-v1.json"
)
CAPABILITY_POLICY_ROLE = "capabilityPolicy"
CAPABILITY_POLICY_SHA256 = (
    "a74a05fbf994c38b273f394b1d37228c6435e8dd2da43b1f46d8118dced8fc70"
)
RUNTIME_CAPABILITY_POLICY = (
    ROOT
    / "src"
    / "NvtFwCombiner.Infrastructure"
    / "Capabilities"
    / "BuiltInCanonicalCapabilityPolicy.cs"
)
APPROVED_EXTERNAL_TOOL_PATHS = (
    "external-tools/README.md",
    "external-tools/crc-worker/0.1.0/Nfc.CrcWorker.exe",
    "external-tools/legacy-combiner/README.md",
    "external-tools/legacy-combiner/1.14.0/Combiner.exe",
    "external-tools/legacy-combiner/1.14.0/manifest.json",
    "external-tools/legacy-combiner/1.14.0/vcruntime140.dll",
)
HISTORICAL_EXTERNAL_TOOL_PATHS = tuple(
    path for path in APPROVED_EXTERNAL_TOOL_PATHS if not path.endswith("/vcruntime140.dll")
)
APPROVED_RUNTIME_CATALOG_PATHS = (
    "profiles/built-in/ctrlram-postbuild-v2/catalog.json",
    "profiles/built-in/ctrlram-postbuild-v2/flash-map.json",
)
RETIRED_PRODUCTION_IC_IDS = ("NT51920", "NT51930", "NT51931")
POWERSHELL = shutil.which("pwsh") or shutil.which("powershell")
PWSH = shutil.which("pwsh")
DOTNET = (
    str(ROOT / ".dotnet" / "dotnet.exe")
    if (ROOT / ".dotnet" / "dotnet.exe").is_file()
    else shutil.which("dotnet")
)
GIT_LONG_PATH_ENVIRONMENT = {
    "GIT_CONFIG_COUNT": "1",
    "GIT_CONFIG_KEY_0": "core.longpaths",
    "GIT_CONFIG_VALUE_0": "true",
}
PERSONAL_OWNER_IDENTIFIER = "Dennis40816"
DISTRIBUTION_OWNER = "MSP/FW3"
SOURCE_IDENTITY = "urn:msp-fw3:nvt-fw-combiner:source"
HISTORICAL_VERIFICATION_URLS = (
    "https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.3",
    "https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.5",
    "https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.8",
    "https://github.com/Dennis40816/nvt_fw_combiner/pull/426#discussion_r3941065650",
    "https://github.com/Dennis40816/nvt_fw_combiner/pull/429",
    "https://github.com/Dennis40816/nvt_fw_combiner/pull/433",
    "https://github.com/Dennis40816/nvt_fw_combiner/pull/436#issuecomment-5741860870",
    "https://github.com/Dennis40816/nvt_fw_combiner/pull/436#issuecomment-5741906320",
    "https://github.com/Dennis40816/nvt_fw_combiner/actions/runs/33974287659",
    "https://github.com/Dennis40816/nvt_fw_combiner/actions/runs/34736501547",
    "https://github.com/Dennis40816/nvt_fw_combiner/actions/runs/35086708535",
    "https://github.com/Dennis40816/nvt_fw_combiner/actions/runs/35441813386",
)
LEGACY_PACKAGE_BYTES = 80_000_000
MAXIMUM_PACKAGE_BYTES = 134_217_728
# Temporary owner-approved main executable ceiling (owner decision 2026-12-09
# 14:22). Ratchet: MAXIMUM_APPLICATION_BYTES may only decrease. Raising it above
# APPLICATION_CEILING_RATCHET_BYTES fails the ratchet test; lowering it must
# update both release scripts in the same change. The restore target after the
# code-size reduction and logic-layer refactoring is
# APPLICATION_CEILING_RESTORE_BYTES.
APPLICATION_CEILING_RATCHET_BYTES = 100_000_000
APPLICATION_CEILING_RESTORE_BYTES = 80_000_000
MAXIMUM_APPLICATION_BYTES = 100_000_000
APPLICATION_CEILING_SCRIPT_PATTERN = re.compile(
    r"^\$MaximumApplicationBytes = (\d+)\s*$", re.MULTILINE
)
ANSI_ESCAPE_PATTERN = re.compile(r"\x1b\[[0-?]*[ -/]*[@-~]")
RELEASE_MAIN_SHA = "a" * 40
RELEASE_REVIEW_HEAD_SHA = "b" * 40
RELEASE_SOURCE_TREE = "c" * 40
RELEASE_ADVANCED_SOURCE_SHA = "d" * 40
RELEASE_REQUIRED_CHECKS = (
    "policy / polytail",
    "python-worker / verify",
    "dotnet / build-test",
)


def read_cleanup_lock_target(lock_target: Path, deadline: float) -> Path:
    """Bound setup retries while CMD publishes and closes its target marker."""
    while True:
        try:
            target = lock_target.read_text(encoding="utf-8").strip()
        except (FileNotFoundError, PermissionError) as error:
            if time.monotonic() >= deadline:
                raise TimeoutError("Lock setup could not read the target marker.") from error
        else:
            if target:
                return Path(target)
        if time.monotonic() >= deadline:
            raise TimeoutError("Lock setup target marker remained empty.")
        time.sleep(0.01)


def normalize_console_output(output: str) -> str:
    """Remove terminal styling and line wrapping before message assertions."""

    unstyled_output = ANSI_ESCAPE_PATTERN.sub("", output)
    return " ".join(unstyled_output.replace("|", " ").split())


def release_test_temp_root() -> Path:
    """Reuse the current test scratch inside the declared test area."""

    configured_root = os.environ.get("NFC_TEST_AREA_ROOT")
    if not configured_root:
        raise RuntimeError("NFC_TEST_AREA_ROOT is required for release-policy tests")
    test_area = Path(configured_root).resolve()
    temp_root = Path(tempfile.gettempdir()).resolve()
    if temp_root == test_area or not temp_root.is_relative_to(test_area):
        raise RuntimeError(
            f"NFC test temp directory is outside test-area scratch: {temp_root}"
        )
    if not temp_root.is_dir():
        raise RuntimeError(f"NFC test temp directory is missing: {temp_root}")
    return temp_root


def release_workflow_run_block(job_name: str, step_name: str) -> str:
    """Load one exact PowerShell run body from the canonical release workflow."""

    workflow = yaml.safe_load(RELEASE_WORKFLOW.read_text(encoding="utf-8"))
    steps = workflow["jobs"][job_name]["steps"]
    matches = [step for step in steps if step.get("name") == step_name]
    if len(matches) != 1 or not isinstance(matches[0].get("run"), str):
        raise AssertionError(f"release workflow step is not unique: {step_name}")
    return matches[0]["run"]


def release_admission_fixture(
    scenario: str = "success",
    *,
    tag_state: str = "absent",
    remote_source_sha: str = RELEASE_MAIN_SHA,
    source_annotations: str = "clean",
) -> dict[str, Any]:
    """Build deterministic, multi-page GitHub evidence for exact workflow execution."""

    check_runs = [
        {
            "name": name,
            "head_sha": RELEASE_REVIEW_HEAD_SHA,
            "app": {"slug": "github-actions"},
            "status": "completed",
            "conclusion": "success",
        }
        for name in RELEASE_REQUIRED_CHECKS
    ]
    check_runs.extend(dict(check) for check in tuple(check_runs))
    check_runs.append(
        {
            "name": "release / candidate",
            "head_sha": RELEASE_REVIEW_HEAD_SHA,
            "app": {"slug": "github-actions"},
            "status": "in_progress",
            "conclusion": None,
        }
    )
    duplicate = check_runs[len(RELEASE_REQUIRED_CHECKS)]
    if scenario == "check_duplicate_wrong_head":
        duplicate["head_sha"] = "9" * 40
    elif scenario == "check_duplicate_wrong_app":
        duplicate["app"] = {"slug": "external-app"}
    elif scenario == "check_duplicate_pending":
        duplicate["status"] = "in_progress"
        duplicate["conclusion"] = None
    elif scenario == "check_duplicate_failure":
        duplicate["conclusion"] = "failure"
    check_run_pages = [
        {"total_count": len(check_runs), "check_runs": check_runs[:2]},
        {"total_count": len(check_runs), "check_runs": check_runs[2:]},
    ]

    review_thread_pages: list[dict[str, Any]] = [
        {
            "data": {
                "repository": {
                    "pullRequest": {
                        "reviewThreads": {
                            "pageInfo": {
                                "hasNextPage": True,
                                "endCursor": "review-cursor-1",
                            },
                            "nodes": [
                                {
                                    "id": "THREAD_RESOLVED",
                                    "isResolved": True,
                                    "isOutdated": False,
                                }
                            ],
                        }
                    }
                }
            }
        },
        {
            "data": {
                "repository": {
                    "pullRequest": {
                        "reviewThreads": {
                            "pageInfo": {
                                "hasNextPage": False,
                                "endCursor": "review-cursor-2",
                            },
                            "nodes": [
                                {
                                    "id": "THREAD_OPEN",
                                    "isResolved": False,
                                    "isOutdated": False,
                                }
                            ],
                        }
                    }
                }
            }
        },
    ]
    comment_pages: dict[str, list[dict[str, Any]]] = {
        "THREAD_OPEN": [
            {
                "data": {
                    "node": {
                        "comments": {
                            "pageInfo": {
                                "hasNextPage": True,
                                "endCursor": "comment-cursor-1",
                            },
                            "nodes": [{"body": "[P2] follow-up"}],
                        }
                    }
                }
            },
            {
                "data": {
                    "node": {
                        "comments": {
                            "pageInfo": {
                                "hasNextPage": False,
                                "endCursor": "comment-cursor-2",
                            },
                            "nodes": [{"body": "[P2] independently scoped"}],
                        }
                    }
                }
            },
        ]
    }

    repository = "owner/repository"
    required_rule = {
        "type": "required_status_checks",
        "parameters": {
            "required_status_checks": [
                {"context": name} for name in RELEASE_REQUIRED_CHECKS
            ]
        },
    }
    tag_rulesets = {
        f"repos/{repository}/rulesets/17": {
            "id": 17,
            "target": "tag",
            "enforcement": "evaluate",
            "bypass_actors": [],
            "conditions": {"ref_name": {"include": ["refs/tags/v*"], "exclude": []}},
            "rules": [{"type": "creation"}],
        },
        f"repos/{repository}/rulesets/29": {
            "id": 29,
            "target": "tag",
            "enforcement": "active",
            "bypass_actors": [],
            "conditions": {"ref_name": {"include": ["refs/tags/v*"], "exclude": []}},
            "rules": [{"type": "update"}, {"type": "deletion"}],
        },
    }
    comparison_status = "ahead"
    if scenario == "invalid_recovery_ancestry":
        comparison_status = "diverged"
    comparison: dict[str, Any] = {
        "base_commit": {"sha": RELEASE_MAIN_SHA},
        "merge_base_commit": {"sha": RELEASE_MAIN_SHA},
        "status": comparison_status,
    }
    if scenario == "missing_compare_base":
        comparison.pop("base_commit")
    elif scenario == "malformed_compare_base":
        comparison["base_commit"] = {"sha": True}
    api = {
        f"repos/{repository}/git/commits/{RELEASE_REVIEW_HEAD_SHA}": {
            "tree": {"sha": RELEASE_SOURCE_TREE}
        },
        f"repos/{repository}/branches/main": {
            "commit": {"sha": RELEASE_MAIN_SHA},
            "protected": True,
        },
        f"repos/{repository}/git/ref/heads/main": {
            "object": {"sha": remote_source_sha}
        },
        (
            f"repos/{repository}/compare/{RELEASE_MAIN_SHA}...{remote_source_sha}"
        ): comparison,
        **tag_rulesets,
    }
    source_run = {
        "id": 80, "run_attempt": 2, "workflow_id": 12,
        "head_sha": RELEASE_MAIN_SHA, "head_branch": "main", "event": "push",
        "path": ".github/workflows/ci.yml",
        "repository": {"full_name": repository},
        "head_repository": {"full_name": repository},
        "created_at": "2026-09-05T02:00:00Z",
        "status": "completed", "conclusion": "success",
    }
    source_jobs = [
        {
            "id": index + 100,
            "run_id": 80,
            "head_sha": RELEASE_MAIN_SHA,
            "name": name,
            "status": "completed",
            "conclusion": "success",
            "check_run_url": f"https://api.github.com/repos/{repository}/check-runs/{index + 100}",
        }
        for index, name in enumerate(RELEASE_REQUIRED_CHECKS)
    ]
    source_pages = {}
    for attempt in (1, 2):
        jobs = [
            {
                **job,
                "id": job["id"] + (1000 if attempt == 1 else 0),
                "check_run_url": (
                    f"https://api.github.com/repos/{repository}/check-runs/"
                    f"{job['id'] + (1000 if attempt == 1 else 0)}"
                ),
            }
            for job in source_jobs
        ]
        source_pages[
            f"repos/{repository}/actions/runs/80/attempts/{attempt}/jobs?per_page=100"
        ] = [
            {"total_count": len(jobs), "jobs": jobs[:2]},
            {"total_count": len(jobs), "jobs": jobs[2:]},
            {"total_count": len(jobs), "jobs": []},
        ]
        for job in jobs:
            endpoint = f"repos/{repository}/check-runs/{job['id']}"
            annotations = (
                [
                    {
                        "annotation_level": "warning",
                        "title": "Flaky test",
                        "message": "tests/Probe.csproj Probe.Tests.Case1",
                    }
                ]
                if source_annotations == "flaky" and job["id"] == 1100
                else []
            )
            api[endpoint] = {
                "id": job["id"],
                "head_sha": RELEASE_MAIN_SHA,
                "app": {"slug": "github-actions"},
                "status": "completed",
                "conclusion": "success",
                "output": {"annotations_count": len(annotations)},
            }
            if source_annotations != "missing":
                source_pages[f"{endpoint}/annotations?per_page=100"] = [annotations, []]
    api[f"repos/{repository}/actions/runs/80"] = source_run
    if scenario == "unprotected_main":
        api[f"repos/{repository}/branches/main"]["protected"] = False
    elif scenario == "open_p1":
        comment_pages["THREAD_OPEN"][1]["data"]["node"]["comments"]["nodes"][0][
            "body"
        ] = "[P1] blocking release finding"

    tag_object_sha = "e" * 40
    api[f"repos/{repository}/git/ref/tags/v1.1.1"] = {
        "object": {"type": "tag", "sha": tag_object_sha}
    }
    api[f"repos/{repository}/git/tags/{tag_object_sha}"] = {
        "sha": tag_object_sha,
        "tag": "v1.1.1",
        "message": "intentionally invalid fixture message",
        "object": {"type": "commit", "sha": RELEASE_MAIN_SHA},
    }
    return {
        "tagState": tag_state,
        "tagMutation": {"tagObjectSha": tag_object_sha},
        "pr": {
            "number": 406,
            "state": "MERGED",
            "mergedAt": "2026-09-01T00:00:00Z",
            "baseRefName": "main",
            "mergeCommit": {"oid": RELEASE_MAIN_SHA},
            "headRefOid": RELEASE_REVIEW_HEAD_SHA,
            "reviewDecision": "APPROVED",
            "author": {"login": "release-author"},
        },
        "api": api,
        "paginated": {
            f"repos/{repository}/commits/{RELEASE_MAIN_SHA}/pulls?per_page=100": [
                [
                    {
                        "number": 406,
                        "state": "closed",
                        "merged_at": "2026-09-01T00:00:00Z",
                        "merge_commit_sha": RELEASE_MAIN_SHA,
                        "base": {"ref": "main"},
                        "head": {"ref": "1.1.1", "sha": RELEASE_REVIEW_HEAD_SHA},
                        "user": {"login": "release-author"},
                    }
                ],
                [],
            ],
            f"repos/{repository}/rules/branches/main?per_page=100": [
                [{"type": "creation"}],
                [required_rule],
            ],
            (
                f"repos/{repository}/rulesets?includes_parents=true&"
                "targets=tag&per_page=100"
            ): [[{"id": 17}], [{"id": 29}]],
            f"repos/{repository}/pulls/406/reviews": [
                [
                    {
                        "state": "APPROVED",
                        "commit_id": RELEASE_REVIEW_HEAD_SHA,
                        "submitted_at": "2026-09-01T00:01:00Z",
                        "body": "",
                        "user": {"login": "Dennis40816", "id": 146855708},
                    }
                ],
                [],
            ],
            f"repos/{repository}/pulls/406/comments": [[], []],
            f"repos/{repository}/issues/406/comments": [[], []],
            (
                f"repos/{repository}/commits/{RELEASE_REVIEW_HEAD_SHA}/"
                "check-runs?filter=latest&per_page=100"
            ): check_run_pages,
            f"repos/{repository}/actions/workflows/ci.yml/runs?per_page=100": [
                {"total_count": 1, "workflow_runs": [source_run]},
                {"total_count": 1, "workflow_runs": []},
            ],
            **source_pages,
            f"repos/{repository}/tags?per_page=100": [[{"name": "v1.1.0"}], []],
        },
        "graphqlPages": review_thread_pages,
        "commentPages": comment_pages,
    }


FAKE_GITHUB_WORKFLOW_WRAPPER = r"""param(
    [Parameter(Mandatory = $true)][string]$RunBlock,
    [Parameter(Mandatory = $true)][string]$FixturePath,
    [Parameter(Mandatory = $true)][string]$CallLog
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$script:FixtureData = Get-Content -LiteralPath $FixturePath -Raw | ConvertFrom-Json
$script:GraphqlPageIndex = 0
$script:ActualPython = @(Get-Command python -CommandType Application)[0].Source

function Add-FakeCall([string]$Command, [object[]]$Arguments) {
    $record = @($Command) + @($Arguments | ForEach-Object { [string]$_ })
    Add-Content -LiteralPath $CallLog `
        -Value (ConvertTo-Json -InputObject $record -Compress) -Encoding utf8
}

function Write-FakeJson([object]$Value) {
    Write-Output (ConvertTo-Json -InputObject $Value -Compress -Depth 40)
}

function gh {
    $arguments = @($args | ForEach-Object { [string]$_ })
    Add-FakeCall 'gh' $arguments
    $global:LASTEXITCODE = 0
    if ($arguments.Count -ge 2 -and
        $arguments[0] -eq 'pr' -and $arguments[1] -eq 'view') {
        Write-FakeJson $script:FixtureData.pr
        return
    }
    if ($arguments.Count -ge 2 -and $arguments[0] -eq 'release') {
        return
    }
    if ($arguments.Count -ge 2 -and
        $arguments[0] -eq 'api' -and $arguments[1] -eq 'graphql') {
        if ($script:GraphqlPageIndex -ge @($script:FixtureData.graphqlPages).Count) {
            throw 'Fake GitHub GraphQL pages are exhausted.'
        }
        $page = @($script:FixtureData.graphqlPages)[$script:GraphqlPageIndex]
        $script:GraphqlPageIndex++
        Write-FakeJson $page
        return
    }
    if ($arguments.Count -ge 4 -and
        $arguments[0] -eq 'api' -and
        $arguments[1] -eq '--paginate' -and
        $arguments[2] -eq '--slurp') {
        $endpoint = $arguments[3]
        $property = $script:FixtureData.paginated.PSObject.Properties[$endpoint]
        if ($null -eq $property) {
            throw "Unexpected fake paginated GitHub endpoint: $endpoint"
        }
        Write-FakeJson $property.Value
        return
    }
    if ($arguments.Count -ge 2 -and $arguments[0] -eq 'api') {
        $method = 'GET'
        $endpointIndex = 1
        $methodIndex = [Array]::IndexOf($arguments, '--method')
        if ($methodIndex -ge 0) {
            if ($methodIndex + 2 -ge $arguments.Count) {
                throw 'Fake GitHub method invocation is malformed.'
            }
            $method = $arguments[$methodIndex + 1]
            $endpointIndex = $methodIndex + 2
        }
        $endpoint = $arguments[$endpointIndex]
        if ($method -eq 'POST') {
            if ($endpoint -eq "repos/$env:NFC_REPOSITORY/git/tags") {
                $jqIndex = [Array]::IndexOf($arguments, '--jq')
                if ($jqIndex -lt 0 -or $arguments[$jqIndex + 1] -ne '.sha') {
                    throw 'Annotated-tag mutation must select the exact tag-object SHA.'
                }
                Write-Output ([string]$script:FixtureData.tagMutation.tagObjectSha)
                return
            }
            if ($endpoint -eq "repos/$env:NFC_REPOSITORY/git/refs") { return }
            throw "Unexpected fake GitHub POST endpoint: $endpoint"
        }
        $property = $script:FixtureData.api.PSObject.Properties[$endpoint]
        if ($null -eq $property) {
            throw "Unexpected fake GitHub endpoint: $endpoint"
        }
        $value = $property.Value
        $jqIndex = [Array]::IndexOf($arguments, '--jq')
        if ($endpoint -like '*/compare/*') {
            $expectedJq = '{baseSha: .base_commit.sha, mergeBaseSha: .merge_base_commit.sha, status: .status}'
            if ($jqIndex -lt 0 -or $jqIndex + 1 -ge $arguments.Count -or
                $arguments[$jqIndex + 1] -cne $expectedJq) {
                throw 'Compare evidence did not use the exact approved GitHub projection.'
            }
            $baseCommit = $value.PSObject.Properties['base_commit']
            $mergeBaseCommit = $value.PSObject.Properties['merge_base_commit']
            $status = $value.PSObject.Properties['status']
            $projection = [ordered]@{
                baseSha = if ($null -eq $baseCommit) { $null } else { $baseCommit.Value.sha }
                mergeBaseSha = if ($null -eq $mergeBaseCommit) { $null } else { $mergeBaseCommit.Value.sha }
                status = if ($null -eq $status) { $null } else { $status.Value }
            }
            Write-FakeJson $projection
            return
        }
        if ($jqIndex -ge 0) {
            if ($jqIndex + 1 -ge $arguments.Count) { throw 'Fake GitHub jq invocation is malformed.' }
            if ($arguments[$jqIndex + 1] -eq '.object.sha') {
                Write-Output ([string]$value.object.sha)
                return
            }
            if ($arguments[$jqIndex + 1] -eq '.sha') {
                Write-Output ([string]$value.sha)
                return
            }
            throw "Unexpected fake GitHub jq expression: $($arguments[$jqIndex + 1])"
        }
        Write-FakeJson $value
        return
    }
    throw "Unexpected fake gh invocation: $($arguments -join ' ')"
}

function python {
    $arguments = @($args | ForEach-Object { [string]$_ })
    Add-FakeCall 'python' $arguments
    if ($arguments.Count -ge 2 -and $arguments[1] -eq 'probe-resource') {
        Write-Output ([string]$script:FixtureData.tagState)
        $global:LASTEXITCODE = 0
        return
    }
    & $script:ActualPython @arguments
    $pythonExitCode = $global:LASTEXITCODE
    $global:LASTEXITCODE = $pythonExitCode
}

. $RunBlock
"""


FAKE_ADMISSION_GH = r"""
import json
import os
import sys
from pathlib import Path

args = sys.argv[1:]
fixture = json.loads(Path(os.environ["FAKE_GITHUB_FIXTURE"]).read_text(encoding="utf-8"))
with Path(os.environ["FAKE_GITHUB_CALL_LOG"]).open("a", encoding="utf-8") as log:
    log.write(json.dumps(["gh", *args]) + "\n")


def emit(value):
    print(json.dumps(value))
    raise SystemExit(0)


if not args or args[0] != "api":
    raise SystemExit(91)
if len(args) > 1 and args[1] == "graphql":
    fields = {
        args[index + 1].split("=", 1)[0]: args[index + 1].split("=", 1)[1]
        for index, value in enumerate(args[:-1])
        if value == "-F"
    }
    query = next(value[6:] for value in args if value.startswith("query="))
    cursor = fields.get("cursor")
    if "reviewThreads(first" in query:
        pages = fixture["graphqlPages"]
    elif "node(id:" in query:
        pages = fixture["commentPages"][fields["threadId"]]
    else:
        raise SystemExit(92)
    emit(pages[0 if cursor is None else 1])

endpoint = next(value for value in args[1:] if value.startswith("repos/"))
form = {
    args[index + 1].split("=", 1)[0]: args[index + 1].split("=", 1)[1]
    for index, value in enumerate(args[:-1])
    if value == "-f" and "=" in args[index + 1]
}
page_number = int(form.get("page", "1"))
if "page" in form:
    if endpoint.endswith("/rules/branches/main"):
        fixture_endpoint = endpoint + "?per_page=100"
    elif endpoint.endswith("/rulesets"):
        fixture_endpoint = (
            endpoint + "?includes_parents=true&targets=tag&per_page=100"
        )
    elif endpoint.endswith("/check-runs"):
        fixture_endpoint = endpoint + "?filter=latest&per_page=100"
    elif (endpoint.endswith("/actions/workflows/ci.yml/runs") or endpoint.endswith("/jobs")
          or endpoint.endswith("/tags") or endpoint.endswith("/pulls")
          or endpoint.endswith("/reviews") or endpoint.endswith("/comments")
          or endpoint.endswith("/annotations")):
        fixture_endpoint = endpoint + "?per_page=100"
    else:
        raise SystemExit(93)
    if fixture_endpoint not in fixture["paginated"] and endpoint in fixture["paginated"]:
        fixture_endpoint = endpoint
    pages = fixture["paginated"][fixture_endpoint]
    if page_number <= len(pages):
        emit(pages[page_number - 1])
    if endpoint.endswith("/check-runs"):
        emit({"total_count": pages[0]["total_count"], "check_runs": []})
    if endpoint.endswith("/actions/workflows/ci.yml/runs"):
        emit({"total_count": pages[0]["total_count"], "workflow_runs": []})
    if endpoint.endswith("/jobs"):
        emit({"total_count": pages[0]["total_count"], "jobs": []})
    emit([])
if endpoint not in fixture["api"]:
    raise SystemExit(94)
emit(fixture["api"][endpoint])
""".lstrip()


POISONED_PACKAGE_WRAPPER = r"""param(
    [Parameter(Mandatory = $true)][string]$PackageScript,
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$Commit,
    [switch]$AllowPrerelease,
    [switch]$ManualOnly,
    [switch]$ExternalToolPolicyDryRun
)
$ErrorActionPreference = 'Stop'
function Test-Path {
    throw 'POISONED_REPOSITORY_ACCESS'
}
$invocation = @{ Version = $Version; Commit = $Commit }
if ($AllowPrerelease) { $invocation.AllowPrerelease = $true }
if ($ManualOnly) { $invocation.ManualOnly = $true }
if ($ExternalToolPolicyDryRun) { $invocation.ExternalToolPolicyDryRun = $true }
. $PackageScript @invocation
"""


def initialize_minimal_package_repository(repository_root: Path) -> str:
    """Create the smallest committed source that reaches snapshot identity checks."""

    script_path = repository_root / "scripts" / "package.ps1"
    script_path.parent.mkdir(parents=True)
    shutil.copy2(PACKAGE_SCRIPT, script_path)
    (repository_root / "VERSION").write_text("1.0.0\n", encoding="utf-8")
    for arguments in (
        ("init", "-q"),
        ("config", "user.name", "Package Identity Test"),
        ("config", "user.email", "package-identity@example.invalid"),
        ("config", "commit.gpgsign", "false"),
        ("add", "."),
        ("commit", "-q", "-m", "baseline"),
    ):
        subprocess.run(
            ["git", *arguments],
            cwd=repository_root,
            check=True,
            capture_output=True,
            text=True,
        )
    return subprocess.run(
        ["git", "rev-parse", "HEAD"],
        cwd=repository_root,
        check=True,
        capture_output=True,
        text=True,
    ).stdout.strip()


def prepare_ci_owned_packager_worktree(worktree: Path) -> str:
    """Give a detached fixture a CI-owned source commit without changing real source."""

    (worktree / "VERSION").write_bytes(b"1.1.1\n")
    subprocess.run(
        ["git", "add", "VERSION"],
        cwd=worktree,
        check=True,
        capture_output=True,
        text=True,
    )
    subprocess.run(
        [
            "git",
            "-c",
            "user.name=Release Package Test",
            "-c",
            "user.email=release-package-test@example.invalid",
            "-c",
            "commit.gpgsign=false",
            "commit",
            "-q",
            "--allow-empty",
            "-m",
            "test: use CI-owned package version",
        ],
        cwd=worktree,
        check=True,
        capture_output=True,
        text=True,
    )
    return subprocess.run(
        ["git", "rev-parse", "HEAD"],
        cwd=worktree,
        check=True,
        capture_output=True,
        text=True,
    ).stdout.strip()


def initialize_minimal_launcher_package_repository(
    repository_root: Path,
    *,
    stopper_fails: bool = False,
) -> str:
    """Create source that reaches Launcher restore and snapshot cleanup."""

    script_path = repository_root / "scripts" / "package-distribution-launcher.ps1"
    script_path.parent.mkdir(parents=True)
    shutil.copy2(LAUNCHER_PACKAGE_SCRIPT, script_path)
    # The Core package fetch succeeds without a network; these tests reach restore and cleanup.
    (repository_root / "scripts" / "fetch_core_packages.py").write_text(
        "import sys\nsys.exit(0)\n",
        encoding="utf-8",
    )
    if stopper_fails:
        (repository_root / "scripts" / "stop-idle-build-workers.ps1").write_text(
            "throw 'Injected stopper failure.'\n",
            encoding="utf-8",
        )
    (repository_root / "VERSION").write_text("1.0.6\n", encoding="utf-8")
    for arguments in (
        ("init", "-q"),
        ("config", "user.name", "Launcher Cleanup Test"),
        ("config", "user.email", "launcher-cleanup@example.invalid"),
        ("config", "commit.gpgsign", "false"),
        ("add", "."),
        ("commit", "-q", "-m", "baseline"),
    ):
        subprocess.run(
            ["git", *arguments],
            cwd=repository_root,
            check=True,
            capture_output=True,
            text=True,
        )
    return subprocess.run(
        ["git", "rev-parse", "HEAD"],
        cwd=repository_root,
        check=True,
        capture_output=True,
        text=True,
    ).stdout.strip()


def literal_run_blocks(workflow: str) -> tuple[str, ...]:
    """Extract literal workflow run bodies for injection-policy assertions."""

    lines = workflow.splitlines()
    blocks: list[str] = []
    index = 0
    while index < len(lines):
        line = lines[index]
        if line.lstrip() != "run: |":
            index += 1
            continue
        parent_indent = len(line) - len(line.lstrip())
        index += 1
        body: list[str] = []
        while index < len(lines):
            candidate = lines[index]
            if (
                candidate.strip()
                and len(candidate) - len(candidate.lstrip()) <= parent_indent
            ):
                break
            body.append(candidate)
            index += 1
        blocks.append("\n".join(body))
    return tuple(blocks)


class ReleasePackagePolicyTests(unittest.TestCase):
    def test_core_license_is_in_manifest_closed_allowlist_and_smoke(self) -> None:
        """Keep the copied license in each existing release inventory owner."""

        source = PACKAGE_SCRIPT.read_text(encoding="utf-8")
        self.assertIn(
            "$CoreLicensePath = Copy-CorePackageLicense -RepositoryRoot $RepoRoot -DestinationRoot $PackageRoot",
            source,
        )
        file_entries = source.split("$FileEntries = @(", 1)[1].split("if ($IncludeManagedLauncher)", 1)[0]
        self.assertIn("path = 'licenses/Nvt.Core/LICENSE'", file_entries)
        self.assertIn("size = (Get-Item $CoreLicensePath).Length", file_entries)
        self.assertIn("sha256 = (Get-LowerSha256 $CoreLicensePath); role = 'license'", file_entries)
        expected = source.split("$Expected = (@(", 1)[1].split("$Actual = @(", 1)[0]
        self.assertIn("'licenses/Nvt.Core/LICENSE'", expected)
        smoke = SMOKE_SCRIPT.read_text(encoding="utf-8")
        required = smoke.split("$RequiredPackagePaths = @(", 1)[1].split("foreach ($requiredPath", 1)[0]
        self.assertIn("'licenses/Nvt.Core/LICENSE'", required)

    def test_cleanup_lock_target_retries_transient_access_denied(self) -> None:
        target = Path(tempfile.gettempdir()) / "residual.txt"
        with (
            mock.patch.object(
                Path,
                "read_text",
                side_effect=[PermissionError(13, "access denied"), str(target)],
            ) as read,
            mock.patch.object(time, "monotonic", return_value=0),
            mock.patch.object(time, "sleep") as sleep,
        ):
            self.assertEqual(target, read_cleanup_lock_target(Path("lock.target"), 10))
            self.assertEqual(2, read.call_count)
            sleep.assert_called_once_with(0.01)

    def test_cleanup_lock_target_waits_for_nonempty_publication(self) -> None:
        target = Path(tempfile.gettempdir()) / "residual.txt"
        with (
            mock.patch.object(
                Path, "read_text", side_effect=[FileNotFoundError(), "", str(target)]
            ) as read,
            mock.patch.object(time, "monotonic", return_value=0),
            mock.patch.object(time, "sleep") as sleep,
        ):
            self.assertEqual(target, read_cleanup_lock_target(Path("lock.target"), 10))
            self.assertEqual(3, read.call_count)
            self.assertEqual(2, sleep.call_count)

    def test_cleanup_lock_target_reports_persistent_denial_as_setup_timeout(self) -> None:
        denied = PermissionError(13, "access denied")
        with (
            mock.patch.object(Path, "read_text", side_effect=denied) as read,
            mock.patch.object(time, "monotonic", side_effect=[0, 0, 10]),
            mock.patch.object(time, "sleep") as sleep,
            self.assertRaisesRegex(TimeoutError, "Lock setup") as failure,
        ):
            read_cleanup_lock_target(Path("lock.target"), 10)
        self.assertIs(denied, failure.exception.__cause__)
        self.assertEqual(2, read.call_count)
        sleep.assert_called_once_with(0.01)

    def test_cleanup_lock_target_does_not_retry_unrelated_io_errors(self) -> None:
        failure = OSError("unrelated I/O failure")
        with (
            mock.patch.object(Path, "read_text", side_effect=failure) as read,
            mock.patch.object(time, "sleep") as sleep,
            self.assertRaises(OSError) as observed,
        ):
            read_cleanup_lock_target(Path("lock.target"), 10)
        self.assertIs(failure, observed.exception)
        read.assert_called_once()
        sleep.assert_not_called()
    def test_actual_pwsh_request_step_preserves_utc_for_automatic_and_manual(self) -> None:
        request_step = release_workflow_run_block(
            "candidate", "Derive release request from merge commit")
        request_step = request_step.replace(
            "python ./scripts/release_promotion_policy.py",
            f'python "{SCRIPTS / "release_promotion_policy.py"}"',
        )
        published_at = "2026-09-29T12:34:56Z"
        version = "1.1.14"
        for automatic, head_ref, eligible in (("true", version, True),
                                              ("false", version, True),
                                              ("true", "ordinary", False)):
            with self.subTest(automatic=automatic, head_ref=head_ref), tempfile.TemporaryDirectory() as temp:
                root = Path(temp)
                (root / "VERSION").write_text(version + "\n", encoding="utf-8")
                fixture = root / "gh_fixture.py"
                pull = {"number": 42, "state": "closed", "merged_at": published_at,
                        "merge_commit_sha": RELEASE_MAIN_SHA, "base": {"ref": "main"},
                        "head": {"ref": head_ref, "sha": "b" * 40}}
                fixture.write_text(
                    "import json, sys\n"
                    f"pull = {pull!r}\n"
                    "print(json.dumps([pull] if 'page=1' in sys.argv else []))\n",
                    encoding="utf-8")
                (root / "gh.cmd").write_text(
                    f'@echo off\r\n"{sys.executable}" "{fixture}" %*\r\n',
                    encoding="ascii")
                script = root / "request.ps1"
                script.write_text(request_step, encoding="utf-8")
                output = root / "github-output.txt"
                output.write_text("", encoding="utf-8")
                summary = root / "summary.txt"
                environment = {**os.environ, "PATH": f"{root}{os.pathsep}{os.environ['PATH']}",
                               "GITHUB_OUTPUT": str(output),
                               "GITHUB_STEP_SUMMARY": str(summary),
                               "NFC_REPOSITORY": "owner/repo",
                               "NFC_SOURCE_SHA": RELEASE_MAIN_SHA,
                               "NFC_AUTOMATIC": automatic}
                result = subprocess.run(
                    ["pwsh", "-NoProfile", "-NonInteractive", "-File", str(script)],
                    cwd=root, env=environment, capture_output=True, text=True,
                    encoding="utf-8", errors="replace")
                self.assertEqual(0, result.returncode, result.stdout + result.stderr)
                lines = output.read_text(encoding="utf-8-sig").splitlines()
                if eligible:
                    self.assertIn(f"published-at={published_at}", lines)
                    self.assertIn("eligible=true", lines)
                else:
                    self.assertEqual(["eligible=false"], lines)

    def test_actual_pwsh_manifest_step_binds_observed_ref_and_dry_run(self) -> None:
        manifest_step = release_workflow_run_block(
            "candidate", "Create closed candidate manifest and outer checksums")
        for dry_run in ("true", "false"):
            with self.subTest(dry_run=dry_run), tempfile.TemporaryDirectory() as temp:
                root = Path(temp)
                assets = root / "artifacts" / "release"
                evidence = root / "artifacts" / "release-evidence"
                assets.mkdir(parents=True)
                evidence.mkdir(parents=True)
                for name in promotion_policy._candidate_asset_names("1.1.14"):
                    (assets / name).write_bytes(b"fixture")
                (assets / "RELEASE-NOTES.md").write_text("notes\n", encoding="utf-8")
                (evidence / "review-snapshot.json").write_text("{}\n", encoding="utf-8")
                script = root / "manifest.ps1"
                script.write_text(manifest_step, encoding="utf-8")
                output = root / "github-output.txt"
                environment = {**os.environ, "GITHUB_OUTPUT": str(output),
                               "NFC_RELEASE_POLICY": str(SCRIPTS / "release_promotion_policy.py"),
                               "NFC_VERSION": "1.1.14", "NFC_SOURCE_SHA": RELEASE_MAIN_SHA,
                               "NFC_SOURCE_TREE": "c" * 40,
                               "NFC_WORKFLOW_SHA": RELEASE_MAIN_SHA,
                               "NFC_WORKFLOW_REF": "refs/heads/main",
                               "NFC_RUN_ID": "99", "NFC_DRY_RUN": dry_run}
                result = subprocess.run(
                    ["pwsh", "-NoProfile", "-NonInteractive", "-File", str(script)],
                    cwd=root, env=environment, capture_output=True, text=True,
                    encoding="utf-8", errors="replace")
                self.assertEqual(0, result.returncode, result.stdout + result.stderr)
                manifest = assets / "NvtFwCombiner-v1.1.14-candidate.json"
                self.assertEqual(dry_run == "true", json.loads(
                    manifest.read_text(encoding="utf-8"))["nonPromotable"])
                self.assertIn("manifest-name=", output.read_text(encoding="utf-8-sig"))
                wrong_ref = subprocess.run(
                    ["pwsh", "-NoProfile", "-NonInteractive", "-File", str(script)],
                    cwd=root,
                    env={**environment, "NFC_WORKFLOW_REF": "refs/heads/other"},
                    capture_output=True, text=True,
                    encoding="utf-8", errors="replace")
                self.assertNotEqual(0, wrong_ref.returncode)
                self.assertIn("candidate workflow ref must be main", wrong_ref.stderr)

    def test_workflow_optional_splat_arguments_remain_arrays(self) -> None:
        """PowerShell unrolls an if expression with one array item to a scalar."""

        unsafe = re.compile(
            r"\$\w+\s*=\s*if\s*\([^\r\n]*\)\s*\{\s*@\([^\r\n]*\)\s*\}\s*else\s*\{\s*@\(\s*\)\s*\}",
            re.MULTILINE,
        )
        workflows = (
            * (ROOT / ".github/workflows").glob("*.yml"),
            * (ROOT / "docs/ci/workflow-templates").glob("*.yml"),
        )
        for workflow in workflows:
            with self.subTest(workflow=workflow.relative_to(ROOT)):
                self.assertEqual([], unsafe.findall(workflow.read_text(encoding="utf-8")))

    @unittest.skipUnless(PWSH, "PowerShell 7 is required")
    def test_package_path_budget_accepts_boundary_and_rejects_overflow(self) -> None:
        # Invoke the production function without running package builds or Git operations.
        command = r"""
$ErrorActionPreference = 'Stop'
$Tokens = $null
$Errors = $null
$Ast = [Management.Automation.Language.Parser]::ParseFile($args[0], [ref]$Tokens, [ref]$Errors)
$Function = $Ast.Find({ param($Node)
    $Node -is [Management.Automation.Language.FunctionDefinitionAst] -and
    $Node.Name -eq 'Assert-PackageRelativePathLength'
}, $true)
if ($null -eq $Function) { throw 'Missing package path budget gate.' }
. ([scriptblock]::Create($Function.Extent.Text))
Assert-PackageRelativePathLength -RelativePaths @('README.txt', ('a' * 140))
foreach ($Path in @(('a' * 141), (('a' * 139) + [char]0xd83d + [char]0xde00))) {
    $Rejected = $false
    try { Assert-PackageRelativePathLength -RelativePaths @('README.txt', $Path) }
    catch {
        if ($_.Exception.Message -notlike '*140 UTF-16*') { throw }
        $Rejected = $true
    }
    if (-not $Rejected) { throw 'Overlong package path was accepted.' }
}
"""
        with tempfile.TemporaryDirectory() as temp:
            driver = Path(temp) / "path-budget.ps1"
            driver.write_text(command, encoding="utf-8")
            result = subprocess.run(
                [str(PWSH), "-NoProfile", "-File", str(driver), str(PACKAGE_SCRIPT)],
                capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=30,
            )
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)

    def test_rehearsal_uses_stable_release_build_without_publication_authority(self) -> None:
        rehearsal_path = ROOT / ".github/workflows/release-rehearsal.yml"
        self.assertFalse((ROOT / ".github/workflows/main-package.yml").exists())
        workflow = yaml.safe_load(rehearsal_path.read_text(encoding="utf-8"))
        job = workflow["jobs"]["package"]
        self.assertEqual({"workflow_dispatch": None}, workflow.get("on", workflow.get(True)))
        self.assertEqual({"contents": "read"}, workflow["permissions"])
        self.assertNotIn("environment", job)
        steps = job["steps"]
        self.assertTrue(any(step.get("uses") == "./.github/actions/setup-toolchain" for step in steps))
        runs = "\n".join(str(step.get("run", "")) for step in steps)
        self.assertIn("verify.py --release-golden", runs)
        self.assertIn("package.ps1 -Version", runs)
        self.assertNotIn("-AllowPrerelease", runs)
        self.assertIn("smoke-release.ps1", runs)
        smoke_index = next(
            index for index, step in enumerate(steps)
            if "./scripts/smoke-release.ps1" in step.get("run", "")
        )
        launcher_smoke = steps[smoke_index + 1]
        self.assertEqual("pwsh", launcher_smoke["shell"])
        self.assertEqual(
            {"NFC_VERSION": "${{ steps.identity.outputs.version }}",
             "NFC_TAG": "${{ steps.identity.outputs.tag }}"},
            launcher_smoke["env"],
        )
        self.assertEqual(
            './scripts/smoke-distribution-launcher.ps1 '
            '-LauncherPath "./artifacts/release/NvtFwCombiner-Launcher-$env:NFC_TAG-win-x64.exe" '
            '-PackagePath "./artifacts/release/NvtFwCombiner-$env:NFC_TAG-win-x64.zip" '
            '-Version $env:NFC_VERSION '
            '-EvidencePath ./artifacts/distribution-launcher-smoke-evidence.json',
            launcher_smoke["run"],
        )
        self.assertNotIn("if", launcher_smoke)
        self.assertNotIn("continue-on-error", launcher_smoke)
        self.assertIn("render_release_notes.py", runs)
        self.assertIn("create_update_catalog.py", runs)
        self.assertNotIn("create-manifest", runs)
        self.assertNotIn("gh release", runs)
        self.assertEqual(
            ["secrets.TESTDATA_DEPLOY_KEY"],
            re.findall(r"secrets\.\w+", rehearsal_path.read_text(encoding="utf-8")),
        )
        uploads = [step for step in steps if step.get("uses", "").startswith("actions/upload-artifact@")]
        self.assertEqual(2, len(uploads))
        self.assertTrue(all(step["with"]["retention-days"] == 3 for step in uploads))

    """Exercises the packager and smoke policy without building release binaries."""

    def test_temp_root_uses_current_scratch_without_legacy_root_temp(self) -> None:
        with tempfile.TemporaryDirectory(prefix="release-temp-root-") as temporary:
            root = Path(temporary)
            scratch = root / "sessions" / "fixture" / "t"
            scratch.mkdir(parents=True)
            with (
                mock.patch.dict(os.environ, {"NFC_TEST_AREA_ROOT": str(root)}),
                mock.patch.object(tempfile, "tempdir", str(scratch)),
            ):
                self.assertEqual(scratch.resolve(), release_test_temp_root())
                self.assertFalse((root / "temp").exists())

    def test_temp_root_keeps_direct_test_scratch(self) -> None:
        with tempfile.TemporaryDirectory(prefix="release-temp-root-") as temporary:
            root = Path(temporary)
            scratch = root / "temp"
            scratch.mkdir()
            with (
                mock.patch.dict(os.environ, {"NFC_TEST_AREA_ROOT": str(root)}),
                mock.patch.object(tempfile, "tempdir", str(scratch)),
            ):
                self.assertEqual(scratch.resolve(), release_test_temp_root())

    def test_temp_root_requires_declared_test_area(self) -> None:
        with mock.patch.dict(os.environ):
            os.environ.pop("NFC_TEST_AREA_ROOT", None)
            with self.assertRaisesRegex(RuntimeError, "NFC_TEST_AREA_ROOT"):
                release_test_temp_root()

    def test_temp_root_rejects_invalid_scratch_without_legacy_fallback(self) -> None:
        with tempfile.TemporaryDirectory(prefix="release-temp-root-") as temporary:
            fixture = Path(temporary)
            root = fixture / "area"
            (root / "temp").mkdir(parents=True)
            outside = fixture / "area-other"
            outside.mkdir()
            file_path = root / "file"
            file_path.touch()
            for scratch in (outside, root, root / "missing", file_path):
                with (
                    self.subTest(scratch=scratch.name),
                    mock.patch.dict(os.environ, {"NFC_TEST_AREA_ROOT": str(root)}),
                    mock.patch.object(tempfile, "tempdir", str(scratch)),
                    self.assertRaisesRegex(RuntimeError, "NFC test temp directory"),
                ):
                    release_test_temp_root()

    def test_packager_validates_the_generated_manifest_against_canonical_schema(
        self,
    ) -> None:
        package_script = PACKAGE_SCRIPT.read_text(encoding="utf-8")

        schema_path_index = package_script.index(
            "docs/contracts/release-manifest-v1.schema.json"
        )
        manifest_write_index = package_script.index(
            "$Manifest | ConvertTo-Json -Depth 8 | Set-Content"
        )
        validation_literal = (
            "Assert-CanonicalJsonSchema -JsonPath $ManifestPath "
            "-SchemaPath $ReleaseManifestSchemaPath"
        )
        validation_indexes = [
            match.start()
            for match in re.finditer(re.escape(validation_literal), package_script)
        ]
        archive_index = package_script.index(
            "Compress-Archive -LiteralPath $PackageRoot"
        )

        self.assertLess(schema_path_index, manifest_write_index)
        self.assertEqual(2, len(validation_indexes))
        self.assertLess(manifest_write_index, validation_indexes[0])
        self.assertLess(validation_indexes[0], validation_indexes[1])
        self.assertLess(validation_indexes[1], archive_index)

    @unittest.skipUnless(PWSH, "PowerShell 7 is required")
    def test_packager_excludes_empty_golden_references_and_preserves_other_bytes(self) -> None:
        source = PACKAGE_SCRIPT.read_text(encoding="utf-8-sig")
        copy_start = source.index("    $CanonicalGoldenPaths = Get-DeclaredCanonicalGoldenPaths")
        copy_end = source.index("\n$SelfTestRequest =", copy_start)
        with tempfile.TemporaryDirectory(dir=release_test_temp_root()) as temp:
            root = Path(temp)
            package = root / "package"
            driver = root / "golden-copy.ps1"
            driver.write_text(
                ". $args[0] -Version '0.0.0' -Commit ('0' * 40) -ExternalToolPolicyDryRun\n"
                "$PackageRoot = $args[1]\n" + source[copy_start:copy_end],
                encoding="utf-8",
            )
            result = self.run_powershell(driver, str(PACKAGE_SCRIPT), str(package))
            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            projection = json.loads((package / "reference/golden/manifest.json").read_text())
            self.assertEqual(209, len(projection["files"]))
            for entry in projection["files"]:
                payload = (package / entry["packagePath"]).read_bytes()
                self.assertTrue(payload, entry["packagePath"])
                self.assertEqual((ROOT / entry["repositoryPath"]).read_bytes(), payload)
            allowlist = json.loads(
                (resolve_testdata_root() / "golden/release-canonical-v1.json").read_text()
            )
            markers = [
                artifact for case in allowlist["cases"] for artifact in case["artifacts"]
                if artifact["size"] == 0
            ]
            self.assertEqual(6, len(markers))
            for artifact in markers:
                self.assertEqual("private-reference", artifact["storage"])
                self.assertEqual(
                    b"", (resolve_testdata_root() / "golden/canonical" / artifact["path"]).read_bytes()
                )

    @unittest.skipUnless(PWSH, "PowerShell 7 is required")
    def test_packager_rejects_nonpositive_manifest_sizes_before_writing(self) -> None:
        source = PACKAGE_SCRIPT.read_text(encoding="utf-8-sig")
        start = source.index("\nforeach ($FileEntry in $FileEntries) {")
        guard = source[start:source.index("\n$Manifest = [ordered]@{", start)]
        with tempfile.TemporaryDirectory(dir=release_test_temp_root()) as temp:
            driver = Path(temp) / "manifest-size.ps1"
            driver.write_text(
                "$ErrorActionPreference = 'Stop'\n"
                "$FileEntries = @(@{path = 'reference/probe.txt'; size = [long]$args[0]})\n"
                + guard, encoding="utf-8",
            )
            for size in (1, 0, -1):
                with self.subTest(size=size):
                    result = self.run_powershell(driver, str(size))
                    if size > 0:
                        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
                    else:
                        self.assertNotEqual(0, result.returncode)
                        output = normalize_console_output(result.stdout + result.stderr)
                        self.assertIn("reference/probe.txt", output)
                        self.assertIn("launcher requires size > 0", output)

    def test_release_manifest_allows_empty_reference_evidence_only(self) -> None:
        schema = json.loads(RELEASE_MANIFEST_SCHEMA.read_text(encoding="utf-8"))
        file_common = schema["$defs"]["fileCommon"]
        self.assertEqual(0, file_common["properties"]["size"]["minimum"])

        reference_size_gate = schema["$defs"]["file"]["allOf"][1]
        self.assertEqual(
            {
                "properties": {"size": {"const": 0}},
                "required": ["size"],
            },
            reference_size_gate["if"],
        )
        self.assertEqual(
            {
                "properties": {
                    "role": {"const": "reference"},
                    "sha256": {
                        "const": (
                            "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"
                        )
                    },
                }
            },
            reference_size_gate["then"],
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for release-manifest schema tests"
    )
    def test_release_manifest_executes_empty_reference_evidence_matrix(self) -> None:
        empty_sha256 = (
            "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"
        )
        ordinary_sha256 = "0" * 64

        def entry(path: str, role: str, size: int = 1, sha256: str = ordinary_sha256):
            return {"path": path, "size": size, "sha256": sha256, "role": role}

        files = [
            entry("NvtFwCombiner.exe", "application"),
            entry("THIRD-PARTY-NOTICES.txt", "notices"),
            entry("LICENSE.txt", "license"),
            entry("README.txt", "readme"),
            entry(
                "docs/contracts/canonical-capability-policy-v1.json",
                "capabilityPolicy",
            ),
            entry("profiles/built-in/example/catalog.json", "builtInProfile"),
            entry(
                "external-tools/crc-worker/0.1.0/Nfc.CrcWorker.exe",
                "externalTool",
            ),
            entry("launcher/NvtFwCombiner.Launcher.exe", "launcher"),
            entry("reference/provenance/evidence.txt", "reference"),
        ]
        manifest = {
            "schemaVersion": "1.2",
            "product": "NVT FW Combiner",
            "version": "1.1.1",
            "sourceCommit": "a" * 40,
            "sourceTag": "v1.1.1",
            "runtimeIdentifier": "win-x64",
            "licenseSpdx": "MIT",
            "workerProtocolVersions": ["1.0"],
            "approvedProcessorIds": [],
            "processorBundleSha256": ordinary_sha256,
            "embeddedProfileCatalogSha256": ordinary_sha256,
            "embeddedSchemaBundleSha256": ordinary_sha256,
            "files": files,
            "sbomAsset": "NvtFwCombiner-v1.1.1-win-x64.spdx.json",
            "provenanceAsset": "NvtFwCombiner-v1.1.1-win-x64.provenance.json",
            "versionManagementProtocolVersion": 1,
            "launcher": {
                "launcherVersion": "1.1.1",
                "protocolVersion": 1,
                "executableRelativePath": "launcher/NvtFwCombiner.Launcher.exe",
                "size": 1,
                "sha256": ordinary_sha256,
            },
        }
        cases = (
            ("empty-reference", "reference", 0, empty_sha256, 1, True),
            ("empty-reference-wrong-hash", "reference", 0, ordinary_sha256, 1, False),
            ("empty-golden", "goldenFixture", 0, empty_sha256, 1, False),
            ("empty-application", "reference", 1, ordinary_sha256, 0, False),
            ("nonempty-reference", "reference", 1, ordinary_sha256, 1, True),
        )
        command = (
            "& { param([string]$jsonPath,[string]$schemaPath) "
            "$json = Get-Content -LiteralPath $jsonPath -Raw; "
            "if (-not ($json | Test-Json -SchemaFile $schemaPath -ErrorAction Stop)) "
            "{ exit 2 } }"
        )

        with tempfile.TemporaryDirectory(
            prefix="release-manifest-schema-", dir=release_test_temp_root()
        ) as temporary_directory:
            manifest_path = Path(temporary_directory) / "manifest.json"
            for name, role, size, sha256, application_size, expected in cases:
                candidate = json.loads(json.dumps(manifest))
                candidate["files"][-1].update(
                    {"role": role, "size": size, "sha256": sha256}
                )
                candidate["files"][0]["size"] = application_size
                manifest_path.write_text(json.dumps(candidate), encoding="utf-8")
                result = subprocess.run(
                    [
                        str(POWERSHELL),
                        "-NoProfile",
                        "-Command",
                        command,
                        str(manifest_path),
                        str(RELEASE_MANIFEST_SCHEMA),
                    ],
                    cwd=ROOT,
                    check=False,
                    capture_output=True,
                    text=True,
                    encoding="utf-8",
                    errors="replace",
                )
                self.assertEqual(
                    expected,
                    result.returncode == 0,
                    f"{name}: {result.stdout}{result.stderr}",
                )

    def test_packager_restores_then_cleans_and_smoke_requires_window(self) -> None:
        package_script = PACKAGE_SCRIPT.read_text(encoding="utf-8")
        smoke_script = SMOKE_SCRIPT.read_text(encoding="utf-8")

        restore_index = package_script.index(
            "& $DotNet restore $AppProject -r win-x64 -p:PublishReadyToRun=true --locked-mode\n"
        )
        clean_index = package_script.index(
            "& $DotNet clean $AppProject -c Release -r win-x64"
        )
        publish_index = package_script.index(
            "& $DotNet publish $AppProject -c Release -r win-x64"
        )
        self.assertLess(restore_index, clean_index)
        self.assertLess(clean_index, publish_index)
        self.assertIn(
            "Restore-SourcePackageLocks -Snapshots $SourcePackageLockSnapshots",
            package_script,
        )
        self.assertIn("finally {", package_script)
        self.assertIn(
            "& $DotNet clean $AppProject -c Release -r win-x64", package_script
        )
        self.assertIn("$application.MainWindowHandle -eq 0", smoke_script)
        self.assertIn("$application.Responding", smoke_script)
        self.assertIn("$application.Dispose()", smoke_script)

    @unittest.skipUnless(POWERSHELL, "PowerShell is required for package fetch tests")
    def test_core_fetch_precedes_every_restore_and_failure_stops_packaging(self) -> None:
        for script in (PACKAGE_SCRIPT, LAUNCHER_PACKAGE_SCRIPT):
            with self.subTest(script=script.name):
                self._assert_core_fetch_precedes_restores(script.read_text(encoding="utf-8"))

    def _assert_core_fetch_precedes_restores(self, source: str) -> None:
        fetch_pattern = re.compile(r"(?m)^[ \t]*& \$Python -B .*fetch_core_packages\.py.*$")
        fetches = list(fetch_pattern.finditer(source))
        self.assertEqual(len(fetches), 1, "packaging must fetch Core packages once")
        fetch = fetches[0]
        restores = list(re.finditer(r"(?m)^\s*& \$DotNet restore\b", source))
        self.assertTrue(restores)
        for restore in restores:
            self.assertLess(fetch.start(), restore.start())
        # Execute the actual fetch and guard statements without release staging.
        end = source.index("\n\n", fetch.start())
        fetch_and_guard = source[fetch.start():end]
        for exit_code in (0, 1, 2):
            with self.subTest(exit_code=exit_code):
                expected_arguments = ["-B", str(ROOT / "scripts/fetch_core_packages.py"),
                                      "--manifest", str(ROOT / "core-packages.json")]
                probe = (
                    "import sys; assert sys.dont_write_bytecode; "
                    f"assert sys.argv[1:] == {expected_arguments!r}; "
                    "print('core-packages: fixture diagnostic', file=sys.stderr); "
                    f"sys.exit({exit_code})"
                )
                wrapper = (
                    "Set-StrictMode -Version Latest\n$ErrorActionPreference = 'Stop'\n"
                    + "$FixturePython = '" + sys.executable.replace("'", "''") + "'\n"
                    + "$RepoRoot = '" + str(ROOT).replace("'", "''") + "'\n"
                    + "function Invoke-FetchFixture {\n    & $FixturePython -B -c '"
                    + probe.replace("'", "''") + "' @args\n}\n"
                    + "$Python = 'Invoke-FetchFixture'\n"
                    + fetch_and_guard + "\nWrite-Output 'RESTORE_REACHED'\n"
                )
                result = subprocess.run(
                    [str(POWERSHELL), "-NoProfile", "-NonInteractive", "-Command", wrapper],
                    cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace",
                    check=False, timeout=30,
                )
                output = result.stdout + result.stderr
                self.assertIn("core-packages: fixture diagnostic", output)
                if exit_code == 0:
                    self.assertEqual(result.returncode, 0, output)
                    self.assertIn("RESTORE_REACHED", output)
                else:
                    self.assertNotEqual(result.returncode, 0, output)
                    self.assertNotIn("RESTORE_REACHED", output)
                    self.assertIn("Core package download or verification failed", output)

    def test_distribution_metadata_uses_non_personal_owner_identity(self) -> None:
        distribution_metadata_paths = (
            ROOT / "LICENSE",
            ROOT / "Directory.Build.props",
            PACKAGE_SCRIPT,
        )

        for metadata_path in distribution_metadata_paths:
            metadata = metadata_path.read_text(encoding="utf-8")
            self.assertNotIn(PERSONAL_OWNER_IDENTIFIER, metadata, metadata_path)

        # Historical GitHub evidence URLs are not distribution-owner metadata.
        verification_report = (ROOT / "docs/references/verification-report.md").read_text(
            encoding="utf-8"
        )
        self._assert_verification_report_identity(verification_report)

        self.assertIn(
            DISTRIBUTION_OWNER,
            (ROOT / "LICENSE").read_text(encoding="utf-8"),
        )
        build_metadata = (ROOT / "Directory.Build.props").read_text(encoding="utf-8")
        self.assertIn(f"<Authors>{DISTRIBUTION_OWNER}</Authors>", build_metadata)
        self.assertIn(
            f"<RepositoryUrl>{SOURCE_IDENTITY}</RepositoryUrl>", build_metadata
        )
        package_script = PACKAGE_SCRIPT.read_text(encoding="utf-8")
        self.assertIn(f"$DistributionOwner = '{DISTRIBUTION_OWNER}'", package_script)
        self.assertIn(f"$SourceIdentity = '{SOURCE_IDENTITY}'", package_script)

    def _assert_verification_report_identity(self, report: str) -> None:
        owner_lines = [
            line for line in report.splitlines()
            if line.startswith("- Distribution owner identity is ")
        ]
        self.assertEqual(len(owner_lines), 1)
        self.assertIn(f"`{DISTRIBUTION_OWNER}`", owner_lines[0])
        self.assertIn(f"`{SOURCE_IDENTITY}`", owner_lines[0])
        for url in HISTORICAL_VERIFICATION_URLS:
            report = report.replace(f"]({url})", "]()")
        self.assertNotIn(PERSONAL_OWNER_IDENTIFIER, report)

    def test_distribution_report_identity_preserves_prose_and_link_boundaries(self) -> None:
        owner = (
            f"- Distribution owner identity is `{DISTRIBUTION_OWNER}`; "
            f"source `{SOURCE_IDENTITY}`."
        )
        for url in HISTORICAL_VERIFICATION_URLS:
            with self.subTest(allowed_url=url):
                self._assert_verification_report_identity(f"{owner}\n[Evidence]({url})")
        rejected = (
            "",
            f"{owner}\n{owner}",
            owner.replace(DISTRIBUTION_OWNER, PERSONAL_OWNER_IDENTIFIER),
            f"{owner}\nDistribution author: {PERSONAL_OWNER_IDENTIFIER}",
            f"{owner}\n[{PERSONAL_OWNER_IDENTIFIER}]({HISTORICAL_VERIFICATION_URLS[0]})",
            f"{owner}\n[Unknown](https://github.com/{PERSONAL_OWNER_IDENTIFIER}/other)",
            f"{owner}\n[Suffix]({HISTORICAL_VERIFICATION_URLS[0]}-other)",
        )
        for report in rejected:
            with self.subTest(rejected_report=report):
                with self.assertRaises(AssertionError):
                    self._assert_verification_report_identity(report)

    def test_packager_compresses_the_composite_ready_to_run_single_file(
        self,
    ) -> None:
        package_script = PACKAGE_SCRIPT.read_text(encoding="utf-8")
        publish_script = package_script[
            package_script.index(
                "& $DotNet publish $AppProject -c Release -r win-x64"
            ) : package_script.index("$PublishExitCode = $LASTEXITCODE")
        ]

        expected_publish_properties = (
            "-p:PublishSingleFile=true",
            "-p:EnableCompressionInSingleFile=true",
            "-p:PublishReadyToRun=true",
            "-p:PublishReadyToRunComposite=true",
            "-p:PublishTrimmed=false",
            "-p:IncludeNativeLibrariesForSelfExtract=true",
        )
        for publish_property in expected_publish_properties:
            self.assertEqual(1, publish_script.count(publish_property))

        property_positions = tuple(
            publish_script.index(publish_property)
            for publish_property in expected_publish_properties
        )
        self.assertEqual(tuple(sorted(property_positions)), property_positions)

    def test_external_tool_catalog_matches_packager_and_smoke_allowlists(self) -> None:
        catalog = json.loads(
            (ROOT / "external-tools/catalog.json").read_text(encoding="utf-8")
        )
        catalog_paths = set(catalog["releasePackagePaths"])

        self.assertEqual(set(APPROVED_EXTERNAL_TOOL_PATHS), catalog_paths)
        for script_path in (PACKAGE_SCRIPT, SMOKE_SCRIPT):
            match = re.search(
                r"\$ApprovedExternalToolPackagePaths\s*=\s*@\((.*?)\)\s*\|\s*Sort-Object",
                script_path.read_text(encoding="utf-8"),
                flags=re.DOTALL,
            )
            self.assertIsNotNone(match, script_path)
            self.assertEqual(
                catalog_paths,
                set(re.findall(r"'([^']+)'", match.group(1))),
                script_path,
            )
        self.assertFalse(
            any(
                Path(path).suffix.lower() in {".exe", ".dll"}
                and len(Path(path).parts) < 3
                for path in catalog_paths
            )
        )

    def test_capability_policy_is_hash_pinned_in_package_and_smoke_allowlists(
        self,
    ) -> None:
        runtime_policy = RUNTIME_CAPABILITY_POLICY.read_text(encoding="utf-8")
        self.assertIn(CAPABILITY_POLICY_RELATIVE_PATH.as_posix(), runtime_policy)
        self.assertIn(CAPABILITY_POLICY_SHA256, runtime_policy)
        for script_path in (PACKAGE_SCRIPT, SMOKE_SCRIPT):
            script = script_path.read_text(encoding="utf-8")
            self.assertIn(CAPABILITY_POLICY_RELATIVE_PATH.as_posix(), script)
            self.assertIn(CAPABILITY_POLICY_ROLE, script)
            self.assertIn(CAPABILITY_POLICY_SHA256, script)

    def test_console_output_normalization_removes_powershell_formatting(self) -> None:
        output = "\x1b[31mowner-approved maximum\x1b[0m\n| 58076715 bytes"

        self.assertEqual(
            "owner-approved maximum 58076715 bytes",
            normalize_console_output(output),
        )

    def run_powershell(
        self, script: Path, *arguments: str
    ) -> subprocess.CompletedProcess[str]:
        with tempfile.TemporaryDirectory(
            prefix="release-policy-powershell-",
            dir=release_test_temp_root(),
        ) as shell_temp:
            environment = os.environ.copy()
            environment["TEMP"] = shell_temp
            environment["TMP"] = shell_temp
            environment["TMPDIR"] = shell_temp
            return subprocess.run(
                [
                    str(POWERSHELL),
                    "-NoProfile",
                    "-ExecutionPolicy",
                    "Bypass",
                    "-File",
                    str(script),
                    *arguments,
                ],
                cwd=ROOT,
                check=False,
                capture_output=True,
                text=True,
                encoding="utf-8",
                errors="replace",
                env=environment,
            )

    def run_poisoned_package_guard(
        self, version: str, *arguments: str
    ) -> subprocess.CompletedProcess[str]:
        """Execute the real packager with repository access made observable."""

        with tempfile.TemporaryDirectory(
            prefix="package-early-guard-",
            dir=release_test_temp_root(),
        ) as temporary_directory:
            fixture_root = Path(temporary_directory)
            package_script = fixture_root / "repo-less" / "scripts" / "package.ps1"
            package_script.parent.mkdir(parents=True)
            shutil.copy2(PACKAGE_SCRIPT, package_script)
            wrapper = fixture_root / "poisoned-package-wrapper.ps1"
            wrapper.write_text(POISONED_PACKAGE_WRAPPER, encoding="utf-8")
            environment = os.environ.copy()
            environment.update(
                {
                    "TEMP": str(fixture_root),
                    "TMP": str(fixture_root),
                    "TMPDIR": str(fixture_root),
                }
            )
            return subprocess.run(
                [
                    str(POWERSHELL),
                    "-NoProfile",
                    "-ExecutionPolicy",
                    "Bypass",
                    "-File",
                    str(wrapper),
                    "-PackageScript",
                    str(package_script),
                    "-Version",
                    version,
                    "-Commit",
                    "0" * 40,
                    *arguments,
                ],
                cwd=fixture_root,
                check=False,
                capture_output=True,
                text=True,
                encoding="utf-8",
                errors="replace",
                env=environment,
            )

    def run_release_workflow_step(
        self,
        job_name: str,
        step_name: str,
        *,
        scenario: str = "success",
        source_version: str = "1.1.1",
        source_branch: str = "main",
        tag_state: str = "absent",
        remote_source_sha: str = RELEASE_MAIN_SHA,
        source_annotations: str = "clean",
    ) -> tuple[subprocess.CompletedProcess[str], Path, list[list[str]]]:
        """Execute an exact YAML run block against a deterministic fake GitHub."""

        fixture = release_admission_fixture(
            scenario,
            tag_state=tag_state,
            remote_source_sha=remote_source_sha,
            source_annotations=source_annotations,
        )
        if source_branch != "main":
            fixture["api"][f"repos/owner/repository/git/ref/heads/{source_branch}"] = (
                fixture["api"].pop("repos/owner/repository/git/ref/heads/main")
            )
        if tag_state == "present" and tuple(
            int(part) for part in source_version.split(".")
        ) < (1, 1, 1):
            tag_object_sha = fixture["tagMutation"]["tagObjectSha"]
            fixture["api"][f"repos/owner/repository/git/ref/tags/v{source_version}"] = {
                "object": {"type": "tag", "sha": tag_object_sha}
            }
            fixture["api"][f"repos/owner/repository/git/tags/{tag_object_sha}"] = {
                "sha": tag_object_sha,
                "tag": f"v{source_version}",
                "message": "\n".join(
                    (
                        f"NVT FW Combiner v{source_version}",
                        "candidate-run: 987654321",
                        f"source-sha: {RELEASE_MAIN_SHA}",
                        f"source-tree: {RELEASE_SOURCE_TREE}",
                        f"manifest-sha256: {'f' * 64}",
                        f"artifact-digest: sha256:{'1' * 64}",
                    )
                ),
                "object": {"type": "commit", "sha": RELEASE_MAIN_SHA},
            }
        temporary_directory = tempfile.mkdtemp(
            prefix=f"release-{job_name}-admission-",
            dir=release_test_temp_root(),
        )
        fixture_root = Path(temporary_directory)
        self.addCleanup(shutil.rmtree, fixture_root, True)
        workspace = fixture_root / "workspace"
        runner_temp = fixture_root / "runner-temp"
        workspace.mkdir()
        runner_temp.mkdir()
        manifest_name = f"NvtFwCombiner-v{source_version}-candidate.json"
        if step_name == "Publish or validate GitHub Release":
            release_root = workspace / "artifacts" / "release"
            release_root.mkdir(parents=True)
            payload = release_root / "payload.bin"
            payload.write_bytes(b"candidate-payload")
            notes = release_root / "RELEASE-NOTES.md"
            notes.write_text("fixture release notes\n", encoding="utf-8")
            manifest = {
                "version": source_version,
                "assets": [
                    {
                        "name": payload.name,
                        "size": payload.stat().st_size,
                        "sha256": hashlib.sha256(payload.read_bytes()).hexdigest(),
                    }
                ],
            }
            (release_root / manifest_name).write_text(
                json.dumps(manifest), encoding="utf-8"
            )
            (
                release_root / f"NvtFwCombiner-v{source_version}-assets.sha256"
            ).write_text("fixture checksum\n", encoding="utf-8")
            fixture["api"][
                f"repos/owner/repository/releases/tags/v{source_version}"
            ] = {
                "tag_name": f"v{source_version}",
                "draft": False,
                "prerelease": False,
                "immutable": tuple(int(part) for part in source_version.split("."))
                >= (1, 1, 1),
                "body": "fixture release notes\n",
                "assets": [],
            }
        fixture_path = fixture_root / "github-fixture.json"
        call_log = fixture_root / "calls.jsonl"
        fake_tools = fixture_root / "fake-tools"
        fake_tools.mkdir()
        (fake_tools / "fake_gh.py").write_text(FAKE_ADMISSION_GH, encoding="utf-8")
        (fake_tools / "gh.cmd").write_text(
            f'@"{Path(sys.executable).resolve()}" "%~dp0fake_gh.py" %*\r\n',
            encoding="utf-8",
        )
        wrapper = fixture_root / "invoke-workflow-step.ps1"
        run_block = fixture_root / "workflow-run-block.ps1"
        fixture_path.write_text(
            json.dumps(fixture, ensure_ascii=False), encoding="utf-8"
        )
        wrapper.write_text(FAKE_GITHUB_WORKFLOW_WRAPPER, encoding="utf-8")
        canonical_run_block = release_workflow_run_block(job_name, step_name)
        canonical_run_block = canonical_run_block.replace(
            "${{ github.workspace }}", str(workspace).replace("'", "''")
        )
        run_block.write_text(canonical_run_block, encoding="utf-8")
        github_output = fixture_root / "github-output.txt"
        environment = os.environ.copy()
        environment.update(
            {
                "PATH": str(fake_tools) + os.pathsep + environment["PATH"],
                "TEMP": str(runner_temp),
                "TMP": str(runner_temp),
                "TMPDIR": str(runner_temp),
                "RUNNER_TEMP": str(runner_temp),
                "GITHUB_OUTPUT": str(github_output),
                "NFC_RELEASE_POLICY": str(
                    ROOT / "scripts" / "release_promotion_policy.py"
                ),
                "NFC_REPOSITORY": "owner/repository",
                "NFC_PULL_REQUEST": "406",
                "NFC_PUBLISHED_AT": "2026-09-01T00:00:00Z",
                "NFC_REQUESTED_SHA": RELEASE_MAIN_SHA,
                "NFC_WORKFLOW_SHA": RELEASE_MAIN_SHA,
                "NFC_WORKFLOW_REF": "refs/heads/main",
                "NFC_RUN_ID": "987654321",
                "NFC_SOURCE_SHA": RELEASE_MAIN_SHA,
                "NFC_SOURCE_TREE": RELEASE_SOURCE_TREE,
                "NFC_SOURCE_BRANCH": source_branch,
                "NFC_SOURCE_VERSION": source_version,
                "NFC_MAIN_SHA": RELEASE_MAIN_SHA,
                "NFC_REVIEW_HEAD_SHA": RELEASE_REVIEW_HEAD_SHA,
                "NFC_TAG": f"v{source_version}",
                "NFC_MANIFEST_NAME": manifest_name,
                "NFC_MANIFEST_SHA256": "f" * 64,
                "NFC_ARTIFACT_DIGEST": f"sha256:{'1' * 64}",
                "NFC_REPOSITORY_OWNER": "owner",
                "NFC_WORKFLOW_ACTOR": "owner",
                "FAKE_GITHUB_FIXTURE": str(fixture_path),
                "FAKE_GITHUB_CALL_LOG": str(call_log),
            }
        )
        result = subprocess.run(
            [
                str(POWERSHELL),
                "-NoProfile",
                "-ExecutionPolicy",
                "Bypass",
                "-File",
                str(wrapper),
                "-RunBlock",
                str(run_block),
                "-FixturePath",
                str(fixture_path),
                "-CallLog",
                str(call_log),
            ],
            cwd=workspace,
            check=False,
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
            env=environment,
        )
        calls = (
            [
                json.loads(line)
                for line in call_log.read_text(encoding="utf-8").splitlines()
            ]
            if call_log.is_file()
            else []
        )
        return result, fixture_root, calls

    def run_packager_dry_run_with_repository_watcher(
        self,
    ) -> subprocess.CompletedProcess[str]:
        test_area_work = Path(os.environ["NFC_TEST_AREA_ROOT"]) / "work"
        test_area_work.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(
            prefix="package-dry-run-watcher-",
            dir=test_area_work,
        ) as shell_temp:
            shell_temp_path = Path(shell_temp)
            wrapper_path = shell_temp_path / "watch-package-dry-run.ps1"
            wrapper_path.write_text(
                r"""param([Parameter(Mandatory = $true)][string]$PackageScript)
$ErrorActionPreference = 'Stop'
$RepositoryRoot = Split-Path -Parent (Split-Path -Parent $PackageScript)
$ExternalToolsRoot = Join-Path $RepositoryRoot 'external-tools'
$MutationEvents = [Collections.Concurrent.ConcurrentQueue[string]]::new()
$Watcher = [IO.FileSystemWatcher]::new($ExternalToolsRoot)
$Watcher.IncludeSubdirectories = $true
$Watcher.NotifyFilter =
    [IO.NotifyFilters]::FileName -bor
    [IO.NotifyFilters]::DirectoryName -bor
    [IO.NotifyFilters]::LastWrite -bor
    [IO.NotifyFilters]::Size
$SubscriptionPrefix = "nfc-package-dry-run-$([guid]::NewGuid().ToString('N'))"
$Subscriptions = @(
    Register-ObjectEvent -InputObject $Watcher -EventName Created `
        -SourceIdentifier "$SubscriptionPrefix-created" -MessageData $MutationEvents `
        -Action { $Event.MessageData.Enqueue("Created:$($Event.SourceEventArgs.FullPath)") }
    Register-ObjectEvent -InputObject $Watcher -EventName Changed `
        -SourceIdentifier "$SubscriptionPrefix-changed" -MessageData $MutationEvents `
        -Action { $Event.MessageData.Enqueue("Changed:$($Event.SourceEventArgs.FullPath)") }
    Register-ObjectEvent -InputObject $Watcher -EventName Deleted `
        -SourceIdentifier "$SubscriptionPrefix-deleted" -MessageData $MutationEvents `
        -Action { $Event.MessageData.Enqueue("Deleted:$($Event.SourceEventArgs.FullPath)") }
    Register-ObjectEvent -InputObject $Watcher -EventName Renamed `
        -SourceIdentifier "$SubscriptionPrefix-renamed" -MessageData $MutationEvents `
        -Action { $Event.MessageData.Enqueue("Renamed:$($Event.SourceEventArgs.FullPath)") }
    Register-ObjectEvent -InputObject $Watcher -EventName Error `
        -SourceIdentifier "$SubscriptionPrefix-error" -MessageData $MutationEvents `
        -Action { $Event.MessageData.Enqueue("WatcherError:$($Event.SourceEventArgs.GetException().Message)") }
)
$Watcher.EnableRaisingEvents = $true
$InvocationFailed = $false
try {
    try {
        & $PackageScript `
            -Version '0.0.0' `
            -Commit ('0' * 40) `
            -ExternalToolPolicyDryRun
    }
    catch {
        [Console]::Error.WriteLine($_.Exception.ToString())
        $InvocationFailed = $true
    }

    Start-Sleep -Milliseconds 500
    $ObservedMutations = [Collections.Generic.List[string]]::new()
    $ObservedMutation = $null
    while ($MutationEvents.TryDequeue([ref]$ObservedMutation)) {
        $ObservedMutations.Add($ObservedMutation)
        $ObservedMutation = $null
    }

    if ($InvocationFailed) {
        exit 1
    }
    if ($ObservedMutations.Count -ne 0) {
        [Console]::Error.WriteLine(
            "REPOSITORY_EXTERNAL_TOOLS_MUTATION: " +
            (($ObservedMutations | Sort-Object -Unique) -join ' | '))
        exit 2
    }
}
finally {
    $Watcher.EnableRaisingEvents = $false
    foreach ($Subscription in $Subscriptions) {
        Unregister-Event -SubscriptionId $Subscription.Id -ErrorAction SilentlyContinue
        Remove-Job -Id $Subscription.Id -Force -ErrorAction SilentlyContinue
    }
    $Watcher.Dispose()
}
""",
                encoding="utf-8",
            )
            environment = os.environ.copy()
            environment["TEMP"] = shell_temp
            environment["TMP"] = shell_temp
            return subprocess.run(
                [
                    str(POWERSHELL),
                    "-NoProfile",
                    "-ExecutionPolicy",
                    "Bypass",
                    "-File",
                    str(wrapper_path),
                    "-PackageScript",
                    str(PACKAGE_SCRIPT),
                ],
                cwd=ROOT,
                check=False,
                capture_output=True,
                text=True,
                encoding="utf-8",
                errors="replace",
                env=environment,
            )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_packager_dry_run_enforces_external_tool_and_profile_allowlists(
        self,
    ) -> None:
        result = self.run_packager_dry_run_with_repository_watcher()

        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            "probe excluded from staging and manifest",
            result.stdout,
        )
        self.assertIn(
            "manifest-pinned materialized files included, entry hashes closed, and unexpected file rejected",
            result.stdout,
        )
        self.assertIn("Package relative-path budget passed: at most 140 UTF-16 code units.", result.stdout)
        self.assertIn(
            "Prebuilt catalog package policy dry-run passed: missing, damaged, oversized, stale, and extra pack rejected",
            result.stdout,
        )
        self.assertIn(
            "Runtime catalog package policy dry-run passed: approved files included and unexpected file rejected",
            result.stdout,
        )
        self.assertIn(
            "Retired support publication policy package dry-run passed: no parallel publicationPolicy payload entered staging or manifest",
            result.stdout,
        )
        self.assertIn(
            "Canonical golden package policy dry-run passed: 25 direct Goldens, three owner-certified input-only evidence cases, twelve self-contained aliases, 177 declarations, 167 public artifact paths, and seven excluded provenance references selected",
            result.stdout,
        )
        self.assertIn(
            "Canonical golden package policy identity, direct/input/alias drift, retired-IC, and strict-type rejection passed",
            result.stdout,
        )
        self.assertIn(
            "Release hash-list policy dry-run passed: Unicode paths round-trip through UTF-8",
            result.stdout,
        )
        self.assertIn(
            "Combiner runtime policy dry-run passed: missing and tampered source rejected; manifest substitution rejected",
            result.stdout,
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_packager_policy_dry_run_is_parallel_safe(self) -> None:
        test_area_root = Path(os.environ["NFC_TEST_AREA_ROOT"]).resolve()
        ambient_temp = Path(os.environ["TEMP"]).resolve()
        self.assertTrue(ambient_temp.is_relative_to(test_area_root))
        command = [
            str(POWERSHELL),
            "-NoProfile",
            "-ExecutionPolicy",
            "Bypass",
            "-File",
            str(PACKAGE_SCRIPT),
            "-Version",
            "0.0.0",
            "-Commit",
            "0" * 40,
            "-ExternalToolPolicyDryRun",
        ]
        processes = [
            subprocess.Popen(
                command,
                cwd=ROOT,
                stdout=subprocess.PIPE,
                stderr=subprocess.PIPE,
                text=True,
                encoding="utf-8",
                errors="replace",
            )
            for _ in range(2)
        ]

        results = [process.communicate(timeout=120) for process in processes]
        for process, (stdout, stderr) in zip(processes, results, strict=True):
            self.assertEqual(0, process.returncode, stdout + stderr)
        self.assertEqual(
            [],
            list((ROOT / "external-tools").glob("release-package-policy-probe-*.txt")),
        )

    def test_external_tool_copy_owner_accepts_an_explicit_source_root(self) -> None:
        script = PACKAGE_SCRIPT.read_text(encoding="utf-8")
        copy_owner = script[
            script.index(
                "function Copy-ApprovedExternalToolPackageFiles"
            ) : script.index("function Get-ExternalToolManifestEntries")
        ]

        self.assertIn("[string]$SourceRoot = $RepoRoot", copy_owner)
        self.assertIn("Copy-PackageFileFromRoot", copy_owner)
        self.assertIn("-SourceRoot $SourceRoot", copy_owner)

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_packager_rejects_version_that_differs_from_repository_identity(
        self,
    ) -> None:
        repository_version = (ROOT / "VERSION").read_text(encoding="utf-8").strip()
        mismatched_version = "0.0.1" if repository_version != "0.0.1" else "0.0.2"
        repository_head = subprocess.run(
            ["git", "rev-parse", "HEAD"],
            cwd=ROOT,
            check=True,
            capture_output=True,
            text=True,
        ).stdout.strip()

        result = self.run_powershell(
            PACKAGE_SCRIPT,
            "-Version",
            mismatched_version,
            "-Commit",
            repository_head,
            "-AllowPrerelease",
            "-ExternalToolPolicyDryRun",
        )

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            f"Package version '{mismatched_version}' does not match repository "
            f"VERSION '{repository_version}'",
            normalize_console_output(result.stdout + result.stderr),
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_v_prefixed_zero_version_is_not_the_policy_dry_run_sentinel(self) -> None:
        result = self.run_powershell(
            PACKAGE_SCRIPT,
            "-Version",
            "v0.0.0",
            "-Commit",
            "0" * 40,
            "-ExternalToolPolicyDryRun",
        )

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertNotIn(
            "External-tool package policy dry-run passed",
            normalize_console_output(result.stdout + result.stderr),
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_packager_rejects_commit_that_differs_from_repository_head(self) -> None:
        with tempfile.TemporaryDirectory(prefix="package-commit-identity-") as temp:
            root = Path(temp)
            initialize_minimal_package_repository(root)
            result = self.run_powershell(
                root / "scripts" / "package.ps1",
                "-Version",
                "1.0.0",
                "-Commit",
                "1" * 40,
            )

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            "Package commit does not match repository HEAD",
            normalize_console_output(result.stdout + result.stderr),
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_stable_packager_rejects_development_repository_version(self) -> None:
        with tempfile.TemporaryDirectory(prefix="package-development-identity-") as temp:
            root = Path(temp)
            (root / "scripts").mkdir()
            shutil.copy2(PACKAGE_SCRIPT, root / "scripts" / "package.ps1")
            (root / "VERSION").write_text("1.3.0-g.0\n", encoding="utf-8")

            result = self.run_powershell(
                root / "scripts" / "package.ps1", "-Version", "1.3.0-g.0", "-Commit", "0" * 40,
            )

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn("Stable release packaging requires vX.Y.Z",
                      normalize_console_output(result.stdout + result.stderr))

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_packager_rejects_dirty_repository_before_policy_dry_run(self) -> None:
        for dirty_kind in ("staged", "unstaged", "untracked"):
            with (
                self.subTest(dirty_kind=dirty_kind),
                tempfile.TemporaryDirectory(
                    prefix="nvt-package-source-identity-"
                ) as temporary_directory,
            ):
                repository_root = Path(temporary_directory)
                script_path = repository_root / "scripts" / "package.ps1"
                script_path.parent.mkdir(parents=True)
                shutil.copy2(PACKAGE_SCRIPT, script_path)
                (repository_root / "VERSION").write_text("1.0.0\n", encoding="utf-8")
                tracked_path = repository_root / "tracked.txt"
                tracked_path.write_text("clean\n", encoding="utf-8")
                for arguments in (
                    ("init", "-q"),
                    ("config", "user.name", "Package Identity Test"),
                    ("config", "user.email", "package-identity@example.invalid"),
                    ("config", "commit.gpgsign", "false"),
                    ("add", "."),
                    ("commit", "-q", "-m", "baseline"),
                ):
                    subprocess.run(
                        ["git", *arguments],
                        cwd=repository_root,
                        check=True,
                        capture_output=True,
                        text=True,
                    )
                repository_head = subprocess.run(
                    ["git", "rev-parse", "HEAD"],
                    cwd=repository_root,
                    check=True,
                    capture_output=True,
                    text=True,
                ).stdout.strip()

                if dirty_kind == "staged":
                    expected_dirty_entry = "A staged.cs"
                    (repository_root / "staged.cs").write_text(
                        "internal sealed class Staged {}\n", encoding="utf-8"
                    )
                    subprocess.run(
                        ["git", "add", "staged.cs"],
                        cwd=repository_root,
                        check=True,
                    )
                elif dirty_kind == "unstaged":
                    expected_dirty_entry = "M tracked.txt"
                    tracked_path.write_text("changed\n", encoding="utf-8")
                else:
                    expected_dirty_entry = "?? untracked.cs"
                    (repository_root / "untracked.cs").write_text(
                        "internal sealed class Untracked {}\n", encoding="utf-8"
                    )

                result = self.run_powershell(
                    script_path,
                    "-Version",
                    "1.0.0",
                    "-Commit",
                    repository_head,
                    "-ExternalToolPolicyDryRun",
                )

                self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
                normalized_output = normalize_console_output(
                    result.stdout + result.stderr
                )
                self.assertIn(
                    "Release packaging requires a clean repository worktree and index",
                    normalized_output,
                )
                self.assertIn(expected_dirty_entry, normalized_output)

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_packager_fails_closed_when_repository_head_is_unavailable(self) -> None:
        with tempfile.TemporaryDirectory(
            prefix="nvt-package-missing-git-"
        ) as temporary_directory:
            repository_root = Path(temporary_directory)
            script_path = repository_root / "scripts" / "package.ps1"
            script_path.parent.mkdir(parents=True)
            shutil.copy2(PACKAGE_SCRIPT, script_path)
            (repository_root / "VERSION").write_text("1.0.0\n", encoding="utf-8")

            result = self.run_powershell(
                script_path,
                "-Version",
                "1.0.0",
                "-Commit",
                "1" * 40,
                "-ExternalToolPolicyDryRun",
            )

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            "Repository HEAD could not be resolved",
            normalize_console_output(result.stdout + result.stderr),
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_packager_identity_mismatch_preserves_existing_artifacts(self) -> None:
        with tempfile.TemporaryDirectory(
            prefix="nvt-package-preserve-artifacts-"
        ) as temporary_directory:
            repository_root = Path(temporary_directory)
            script_path = repository_root / "scripts" / "package.ps1"
            script_path.parent.mkdir(parents=True)
            shutil.copy2(PACKAGE_SCRIPT, script_path)
            (repository_root / "VERSION").write_text("1.0.0\n", encoding="utf-8")
            artifact_path = repository_root / "artifacts" / "release" / "existing.txt"
            artifact_path.parent.mkdir(parents=True)
            artifact_path.write_text("preserve\n", encoding="utf-8")

            result = self.run_powershell(
                script_path,
                "-Version",
                "1.0.1",
                "-Commit",
                "1" * 40,
                "-ExternalToolPolicyDryRun",
            )

            self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertEqual("preserve\n", artifact_path.read_text(encoding="utf-8"))

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_repository_version_mismatch_does_not_attach_snapshot_worktree(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory(
            prefix=".nfc-package-mismatch-"
        ) as temporary_directory:
            temporary_root = Path(temporary_directory)
            invocation_root = temporary_root / "invocation"
            invocation_root.mkdir()
            repository_head = initialize_minimal_package_repository(invocation_root)
            environment = os.environ.copy()
            environment["TEMP"] = str(temporary_root / "runtime-temp")
            environment["TMP"] = environment["TEMP"]
            Path(environment["TEMP"]).mkdir()

            result = subprocess.run(
                [
                    str(POWERSHELL),
                    "-NoProfile",
                    "-ExecutionPolicy",
                    "Bypass",
                    "-File",
                    str(invocation_root / "scripts" / "package.ps1"),
                    "-Version",
                    "1.0.1",
                    "-Commit",
                    repository_head,
                    "-ExternalToolPolicyDryRun",
                ],
                cwd=invocation_root,
                check=False,
                capture_output=True,
                text=True,
                encoding="utf-8",
                errors="replace",
                env=environment,
            )

            self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertIn(
                "does not match repository VERSION '1.0.0'",
                normalize_console_output(result.stdout + result.stderr),
            )
            self.assertEqual([], list(temporary_root.glob(".nfcps-*")))
            worktree_list = subprocess.run(
                ["git", "worktree", "list", "--porcelain"],
                cwd=invocation_root,
                check=True,
                capture_output=True,
                text=True,
            ).stdout
            self.assertNotIn(".nfcps-", worktree_list)

    @unittest.skipUnless(
        POWERSHELL and os.name == "nt",
        "Windows PowerShell and command-wrapper semantics are required",
    )
    def test_snapshot_remove_failure_fails_package_and_preserves_evidence(self) -> None:
        actual_git = shutil.which("git")
        self.assertIsNotNone(actual_git)
        with (
            mock.patch.dict(os.environ, GIT_LONG_PATH_ENVIRONMENT, clear=False),
            tempfile.TemporaryDirectory(prefix=".npr-") as temporary_directory,
        ):
            temporary_root = Path(temporary_directory)
            invocation_root = temporary_root / "i"
            subprocess.run(
                [
                    str(actual_git),
                    "-C",
                    str(ROOT),
                    "worktree",
                    "add",
                    "--detach",
                    str(invocation_root),
                    "HEAD",
                ],
                check=True,
                capture_output=True,
                text=True,
            )
            repository_head = prepare_ci_owned_packager_worktree(invocation_root)
            repository_version = (
                (invocation_root / "VERSION").read_text(encoding="utf-8").strip()
            )
            wrapper_root = temporary_root / "wrapper"
            wrapper_root.mkdir()
            git_wrapper = wrapper_root / "git.cmd"
            git_wrapper.write_text(
                "@echo off\r\n"
                'if /I "%~3"=="worktree" if /I "%~4"=="remove" exit /b 42\r\n'
                f'"{actual_git}" %*\r\n'
                "exit /b %ERRORLEVEL%\r\n",
                encoding="ascii",
            )
            runtime_temp = temporary_root / "runtime-temp"
            runtime_temp.mkdir()
            environment = os.environ.copy()
            environment["PATH"] = str(wrapper_root) + os.pathsep + environment["PATH"]
            environment["TEMP"] = str(runtime_temp)
            environment["TMP"] = str(runtime_temp)
            snapshot_roots: list[Path] = []
            try:
                result = subprocess.run(
                    [
                        str(POWERSHELL),
                        "-NoProfile",
                        "-ExecutionPolicy",
                        "Bypass",
                        "-File",
                        str(invocation_root / "scripts" / "package.ps1"),
                        "-Version",
                        repository_version,
                        "-Commit",
                        repository_head,
                        "-ExternalToolPolicyDryRun",
                    ],
                    cwd=invocation_root,
                    check=False,
                    capture_output=True,
                    text=True,
                    encoding="utf-8",
                    errors="replace",
                    env=environment,
                )

                self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
                normalized_output = normalize_console_output(
                    result.stdout + result.stderr
                )
                self.assertIn(
                    "External-tool package policy dry-run passed",
                    normalized_output,
                )
                self.assertIn("Exact source snapshot cleanup failed", normalized_output)
                self.assertIn("preserved for inspection at", normalized_output)
                snapshot_roots = list(temporary_root.glob(".nfcps-*"))
                self.assertEqual(1, len(snapshot_roots))
            finally:
                for snapshot_root in snapshot_roots:
                    subprocess.run(
                        [
                            str(actual_git),
                            "-C",
                            str(invocation_root),
                            "worktree",
                            "remove",
                            "--force",
                            str(snapshot_root),
                        ],
                        check=False,
                        capture_output=True,
                        text=True,
                    )
                subprocess.run(
                    [
                        str(actual_git),
                        "-C",
                        str(ROOT),
                        "worktree",
                        "remove",
                        "--force",
                        str(invocation_root),
                    ],
                    check=False,
                    capture_output=True,
                    text=True,
                )
                subprocess.run(
                    [str(actual_git), "-C", str(ROOT), "worktree", "prune"],
                    check=False,
                    capture_output=True,
                    text=True,
                )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_packager_uses_exact_snapshot_when_invocation_tree_changes_after_preflight(
        self,
    ) -> None:
        with (
            mock.patch.dict(os.environ, GIT_LONG_PATH_ENVIRONMENT, clear=False),
            tempfile.TemporaryDirectory(
                prefix=".nfc-package-race-"
            ) as temporary_directory,
        ):
            temporary_root = Path(temporary_directory)
            invocation_root = temporary_root / "invocation"
            runtime_temp = temporary_root / "runtime-temp"
            runtime_temp.mkdir()
            subprocess.run(
                [
                    "git",
                    "-C",
                    str(ROOT),
                    "worktree",
                    "add",
                    "--detach",
                    str(invocation_root),
                    "HEAD",
                ],
                check=True,
                capture_output=True,
                text=True,
            )

            process: subprocess.Popen[str] | None = None
            source_policy = invocation_root / CAPABILITY_POLICY_RELATIVE_PATH
            source_policy_bytes = b""
            snapshot_root: Path | None = None
            try:
                repository_head = prepare_ci_owned_packager_worktree(invocation_root)
                repository_version = (
                    (invocation_root / "VERSION").read_text(encoding="utf-8").strip()
                )
                environment = os.environ.copy()
                environment["TEMP"] = str(runtime_temp)
                environment["TMP"] = str(runtime_temp)
                process = subprocess.Popen(
                    [
                        str(POWERSHELL),
                        "-NoProfile",
                        "-ExecutionPolicy",
                        "Bypass",
                        "-File",
                        str(invocation_root / "scripts" / "package.ps1"),
                        "-Version",
                        repository_version,
                        "-Commit",
                        repository_head,
                        "-ExternalToolPolicyDryRun",
                    ],
                    cwd=invocation_root,
                    stdout=subprocess.PIPE,
                    stderr=subprocess.PIPE,
                    text=True,
                    encoding="utf-8",
                    errors="replace",
                    env=environment,
                )

                deadline = time.monotonic() + 90
                while time.monotonic() < deadline and process.poll() is None:
                    candidates = sorted(temporary_root.glob(".nfcps-*"))
                    snapshot_root = next(
                        (
                            candidate
                            for candidate in candidates
                            if (candidate / "VERSION").is_file()
                        ),
                        None,
                    )
                    if snapshot_root is not None:
                        break
                    time.sleep(0.01)

                self.assertIsNotNone(
                    snapshot_root,
                    "packager did not materialize an exact source snapshot",
                )
                source_policy_bytes = source_policy.read_bytes()
                source_policy.write_text("{}\n", encoding="utf-8")

                stdout, stderr = process.communicate(timeout=180)
                self.assertEqual(0, process.returncode, stdout + stderr)
                self.assertIn(
                    "External-tool package policy dry-run passed",
                    normalize_console_output(stdout + stderr),
                )
                self.assertFalse(
                    snapshot_root.exists(),
                    "packager did not remove its exact source snapshot",
                )
            finally:
                if source_policy_bytes:
                    source_policy.write_bytes(source_policy_bytes)
                if process is not None and process.poll() is None:
                    process.kill()
                    process.communicate()
                subprocess.run(
                    [
                        "git",
                        "-C",
                        str(ROOT),
                        "worktree",
                        "remove",
                        "--force",
                        str(invocation_root),
                    ],
                    check=False,
                    capture_output=True,
                    text=True,
                )
                subprocess.run(
                    ["git", "-C", str(ROOT), "worktree", "prune"],
                    check=False,
                    capture_output=True,
                    text=True,
                )

    def test_release_workflows_smoke_package_before_distribution(self) -> None:
        for workflow_path in (
            ROOT / ".github/workflows/release.yml",
            ROOT / ".github/workflows/release-rehearsal.yml",
        ):
            workflow = workflow_path.read_text(encoding="utf-8")
            package_index = workflow.index("scripts/package.ps1")
            smoke_index = workflow.index("scripts/smoke-release.ps1")
            distribution_markers = (
                marker
                for marker in ("gh release create", "actions/upload-artifact@")
                if marker in workflow
            )
            distribution_index = min(
                workflow.index(marker) for marker in distribution_markers
            )
            self.assertLess(package_index, smoke_index, workflow_path)
            self.assertLess(smoke_index, distribution_index, workflow_path)

    def test_distribution_launcher_packager_uses_canonical_package_entrypoint(
        self,
    ) -> None:
        for workflow_path in (ROOT / ".github/workflows").glob("*.yml"):
            self.assertNotIn(
                "package-distribution-launcher.ps1",
                workflow_path.read_text(encoding="utf-8"),
                workflow_path,
            )

        package_script = PACKAGE_SCRIPT.read_text(encoding="utf-8")
        launcher_index = package_script.index(
            "$DistributionLauncherPackager = Join-Path"
        )
        cleanup_index = package_script.index(
            "worktree remove --force $SourceSnapshotRoot"
        )
        dry_run_index = package_script.index("if ($ExternalToolPolicyDryRun)")
        dry_run_return_index = package_script.index("    return", dry_run_index)
        self.assertLess(dry_run_index, dry_run_return_index)
        self.assertLess(dry_run_return_index, cleanup_index)
        self.assertLess(cleanup_index, launcher_index)
        self.assertEqual(
            1,
            package_script.count("scripts/package-distribution-launcher.ps1"),
        )
        launcher_block = package_script[cleanup_index:]
        self.assertIn(
            "if (-not $AllowPrerelease) {",
            launcher_block,
        )
        self.assertIn("$InvocationRepoRoot", launcher_block)
        self.assertIn("-Version $Version", launcher_block)
        self.assertIn("-Commit $Commit", launcher_block)
        self.assertIn("-ReleaseDisposition unsigned-owner-approved", launcher_block)
        self.assertLess(
            launcher_block.index("if (-not $AllowPrerelease) {"),
            launcher_block.index("& $DistributionLauncherPackager"),
        )

        script = LAUNCHER_PACKAGE_SCRIPT.read_text(encoding="utf-8")
        self.assertIn("artifacts/installer-work", script)
        self.assertIn("--extract-release-payload", script)
        self.assertIn("installer-release-manifest-v1.schema.json", script)
        self.assertIn("managed-setup-payload-admission-v1.schema.json", script)
        self.assertIn("$AssetNames = @(", script)
        self.assertIn("$LauncherName", script)
        self.assertIn("$ManifestName", script)
        self.assertIn("$SbomName", script)
        self.assertIn("$ProvenanceName", script)
        self.assertIn("$ChecksumName", script)
        self.assertNotIn("update-catalog", script.lower())
        self.assertNotIn(
            "Remove-Item -LiteralPath $ReleaseRoot -Recurse",
            script,
        )

    def test_managed_launcher_restore_uses_committed_rid_lock_graph(self) -> None:
        script = PACKAGE_SCRIPT.read_text(encoding="utf-8")

        restore_lines = [
            line.strip()
            for line in script.splitlines()
            if line.strip().startswith("& $DotNet restore $LauncherProject")
        ]
        self.assertEqual(
            [
                "& $DotNet restore $LauncherProject -r win-x64 "
                "--locked-mode --disable-parallel"
            ],
            restore_lines,
        )

    def test_distribution_launcher_restore_uses_committed_rid_lock_graph(self) -> None:
        script = LAUNCHER_PACKAGE_SCRIPT.read_text(encoding="utf-8")

        self.assertEqual(2, script.count("& $DotNet restore"))
        self.assertIn(
            "& $DotNet restore $BootstrapProject -r win-x64 --locked-mode --disable-parallel",
            script,
        )
        self.assertIn(
            "& $DotNet restore $LauncherProject -r win-x64 --locked-mode --disable-parallel",
            script,
        )
        self.assertIn("[IO.Directory]::Delete($CanonicalSnapshotRoot, $true)", script)
        self.assertIn("^\\.nfcl-[0-9a-f]{12}$", script)
        self.assertIn("-c core.quotePath=false", script)
        self.assertIn("stop-idle-build-workers.ps1", script)
        self.assertIn("$CleanupAttempt -le 5", script)
        self.assertIn("$ExtractionProcess = Start-Process", script)
        self.assertIn("-Wait `", script)
        self.assertIn("-WindowStyle Hidden", script)
        self.assertNotIn("& $LauncherPath '--extract-release-payload'", script)

    def test_distribution_launcher_committed_rid_locks_preserve_package_identities(
        self,
    ) -> None:
        lock_paths = (
            "src/NvtFwCombiner.Bootstrap/packages.lock.json",
            "src/NvtFwCombiner.DistributionLauncher/packages.lock.json",
            "src/NvtFwCombiner.Infrastructure/packages.lock.json",
            "src/NvtFwCombiner.LauncherBootstrap/packages.lock.json",
            "src/NvtFwCombiner.Platform/packages.lock.json",
            "src/NvtFwCombiner.VersionManagement.Infrastructure/packages.lock.json",
        )
        for relative_path in lock_paths:
            with self.subTest(path=relative_path):
                lock = json.loads((ROOT / relative_path).read_text(encoding="utf-8"))
                targets = lock["dependencies"]
                base = targets["net10.0"]
                rid = targets["net10.0/win-x64"]
                for package_name, rid_identity in rid.items():
                    self.assertIn(package_name, base)
                    self.assertEqual(
                        rid_identity.get("resolved"),
                        base[package_name].get("resolved"),
                    )
                    self.assertEqual(
                        rid_identity.get("contentHash"),
                        base[package_name].get("contentHash"),
                    )

    @unittest.skipUnless(DOTNET, ".NET SDK is required for RID restore evidence")
    def test_distribution_launcher_rid_restore_keeps_invocation_locks_immutable(
        self,
    ) -> None:
        lock_bytes = {
            path.relative_to(ROOT): path.read_bytes()
            for path in ROOT.glob("src/**/packages.lock.json")
        }
        self.assertTrue(lock_bytes)

        with (
            mock.patch.dict(os.environ, GIT_LONG_PATH_ENVIRONMENT, clear=False),
            tempfile.TemporaryDirectory(
                prefix=".nfcl-rid-restore-"
            ) as temporary_directory,
        ):
            snapshot_root = Path(temporary_directory) / "snapshot"
            subprocess.run(
                [
                    "git",
                    "-C",
                    str(ROOT),
                    "worktree",
                    "add",
                    "--detach",
                    str(snapshot_root),
                    "HEAD",
                ],
                check=True,
                capture_output=True,
                text=True,
            )
            try:
                snapshot_lock_bytes = {
                    path.relative_to(snapshot_root): path.read_bytes()
                    for path in snapshot_root.glob("src/**/packages.lock.json")
                }
                snapshot_lock_graph = {
                    path.relative_to(snapshot_root): json.loads(
                        path.read_text(encoding="utf-8")
                    )
                    for path in snapshot_root.glob("src/**/packages.lock.json")
                }
                self.assertEqual(
                    {
                        path: json.loads((ROOT / path).read_text(encoding="utf-8"))
                        for path in lock_bytes
                    },
                    snapshot_lock_graph,
                )
                # Same step as package-distribution-launcher.ps1: the snapshot has no Core feed yet.
                fetched = subprocess.run(
                    [sys.executable, "-B", str(snapshot_root / "scripts/fetch_core_packages.py"),
                     "--manifest", str(snapshot_root / "core-packages.json")],
                    check=False,
                    capture_output=True,
                    text=True,
                )
                self.assertEqual(0, fetched.returncode, fetched.stdout + fetched.stderr)
                for project in (
                    "src/NvtFwCombiner.LauncherBootstrap/NvtFwCombiner.LauncherBootstrap.csproj",
                    "src/NvtFwCombiner.DistributionLauncher/NvtFwCombiner.DistributionLauncher.csproj",
                ):
                    result = subprocess.run(
                        [
                            str(DOTNET),
                            "restore",
                            str(snapshot_root / project),
                            "-r",
                            "win-x64",
                            "--locked-mode",
                            "--disable-parallel",
                        ],
                        check=False,
                        capture_output=True,
                        text=True,
                        encoding="utf-8",
                        errors="replace",
                    )
                    self.assertEqual(
                        0, result.returncode, result.stdout + result.stderr
                    )
                    self.assertEqual(
                        lock_bytes,
                        {path: (ROOT / path).read_bytes() for path in lock_bytes},
                    )

                self.assertEqual(
                    snapshot_lock_bytes,
                    {
                        path.relative_to(snapshot_root): path.read_bytes()
                        for path in snapshot_root.glob("src/**/packages.lock.json")
                    },
                )
                self.assertEqual(
                    snapshot_lock_graph,
                    {
                        path.relative_to(snapshot_root): json.loads(
                            path.read_text(encoding="utf-8")
                        )
                        for path in snapshot_root.glob("src/**/packages.lock.json")
                    },
                )
            finally:
                subprocess.run(
                    [
                        "git",
                        "-C",
                        str(ROOT),
                        "worktree",
                        "remove",
                        "--force",
                        str(snapshot_root),
                    ],
                    check=True,
                    capture_output=True,
                    text=True,
                )
                subprocess.run(
                    ["git", "-C", str(ROOT), "worktree", "prune"],
                    check=True,
                    capture_output=True,
                    text=True,
                )

            self.assertFalse(snapshot_root.exists())
            self.assertEqual(
                lock_bytes,
                {path: (ROOT / path).read_bytes() for path in lock_bytes},
            )
            worktrees = subprocess.run(
                ["git", "-C", str(ROOT), "worktree", "list", "--porcelain"],
                check=True,
                capture_output=True,
                text=True,
            ).stdout
            self.assertNotIn(str(snapshot_root), worktrees)

    @unittest.skipUnless(
        PWSH and os.name == "nt",
        "PowerShell 7 and Windows command wrappers are required",
    )
    def test_distribution_launcher_cleanup_preserves_registered_snapshot_only(
        self,
    ) -> None:
        actual_git = shutil.which("git")
        self.assertIsNotNone(actual_git)

        for cleanup_mode in (
            "still-registered",
            "stopper-and-registered",
            "detached-residue",
            "transient-lock",
            "permanent-lock",
            "stopper-failure",
            "unicode-path",
        ):
            with (
                self.subTest(cleanup_mode=cleanup_mode),
                tempfile.TemporaryDirectory(
                    prefix=(
                        ".nfcl-路徑-policy-"
                        if cleanup_mode == "unicode-path"
                        else ".nfcl-cleanup-policy-"
                    ),
                ) as temporary_directory,
            ):
                temporary_root = Path(temporary_directory)
                invocation_root = temporary_root / "invocation"
                invocation_root.mkdir()
                repository_head = initialize_minimal_launcher_package_repository(
                    invocation_root,
                    stopper_fails=cleanup_mode
                    in ("stopper-failure", "stopper-and-registered"),
                )
                wrapper_root = temporary_root / "wrapper"
                wrapper_root.mkdir()
                unrelated_root = temporary_root / "unrelated"
                unrelated_root.mkdir()
                (unrelated_root / "sentinel.txt").write_text(
                    "preserve",
                    encoding="ascii",
                )
                (wrapper_root / "dotnet.cmd").write_text(
                    "@echo off\r\n"
                    'if /I "%~1"=="build-server" exit /b 0\r\n'
                    "exit /b 42\r\n",
                    encoding="ascii",
                )
                lock_release = threading.Event()
                lock_thread: threading.Thread | None = None
                lock_errors: list[BaseException] = []
                if cleanup_mode in ("transient-lock", "permanent-lock"):
                    lock_target = wrapper_root / f"{cleanup_mode}.target"
                    lock_ready = wrapper_root / f"{cleanup_mode}.ready"
                    lock_done = wrapper_root / f"{cleanup_mode}.done"

                    def hold_residual_without_delete_share() -> None:
                        import ctypes
                        from ctypes import wintypes

                        try:
                            deadline = time.monotonic() + 10
                            target = read_cleanup_lock_target(lock_target, deadline)
                            kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
                            kernel32.CreateFileW.argtypes = (
                                wintypes.LPCWSTR,
                                wintypes.DWORD,
                                wintypes.DWORD,
                                wintypes.LPVOID,
                                wintypes.DWORD,
                                wintypes.DWORD,
                                wintypes.HANDLE,
                            )
                            kernel32.CreateFileW.restype = wintypes.HANDLE
                            kernel32.CloseHandle.argtypes = (wintypes.HANDLE,)
                            kernel32.CloseHandle.restype = wintypes.BOOL
                            while True:
                                handle = kernel32.CreateFileW(
                                    verify_script._windows_file_api_path(target),
                                    0x80000000 | 0x40000000,
                                    0x1 | 0x2,
                                    None,
                                    3,
                                    0x80,
                                    None,
                                )
                                if handle != ctypes.c_void_p(-1).value:
                                    break
                                error_code = ctypes.get_last_error()
                                # Another process may briefly deny access before this helper acquires its lock.
                                if (
                                    error_code not in (2, 3, 5)
                                    or time.monotonic() >= deadline
                                ):
                                    raise ctypes.WinError(error_code)
                                time.sleep(0.01)
                            try:
                                lock_ready.write_text("ready", encoding="ascii")
                                lock_release.wait(
                                    0.45 if cleanup_mode == "transient-lock" else 10
                                )
                            finally:
                                kernel32.CloseHandle(handle)
                                lock_done.write_text("done", encoding="ascii")
                        except BaseException as error:  # noqa: BLE001
                            lock_errors.append(error)
                            lock_ready.write_text("error", encoding="ascii")

                    lock_thread = threading.Thread(
                        target=hold_residual_without_delete_share,
                        daemon=True,
                    )
                    lock_thread.start()
                git_wrapper = wrapper_root / "git.cmd"
                if cleanup_mode in ("still-registered", "stopper-and-registered"):
                    remove_body = "exit /b 42\r\n"
                elif cleanup_mode == "detached-residue":
                    remove_body = (
                        f'"{actual_git}" %*\r\n'
                        "if errorlevel 1 exit /b 43\r\n"
                        'mkdir "%~6"\r\n'
                        '>"%~6\\residual.txt" echo residual\r\n'
                        "exit /b 42\r\n"
                    )
                elif cleanup_mode in ("transient-lock", "permanent-lock"):
                    remove_body = (
                        f'"{actual_git}" %*\r\n'
                        "if errorlevel 1 exit /b 43\r\n"
                        'mkdir "%~6"\r\n'
                        '>"%~6\\residual.txt" echo residual\r\n'
                        f'>"{lock_target}" echo %~6\\residual.txt\r\n'
                        f'"{PWSH}" -NoProfile -Command '
                        f"\"while (-not (Test-Path -LiteralPath '{lock_ready}')) "
                        '{ Start-Sleep -Milliseconds 10 }"\r\n'
                        "exit /b 42\r\n"
                    )
                else:
                    remove_body = f'"{actual_git}" %*\r\nexit /b %ERRORLEVEL%\r\n'
                git_wrapper.write_text(
                    "@echo off\r\n"
                    'if /I "%~3"=="worktree" if /I "%~4"=="remove" (\r\n'
                    f"{remove_body}"
                    ")\r\n"
                    f'"{actual_git}" %*\r\n'
                    "exit /b %ERRORLEVEL%\r\n",
                    encoding="ascii",
                )
                environment = os.environ.copy()
                environment["PATH"] = (
                    str(wrapper_root) + os.pathsep + environment["PATH"]
                )
                snapshot_roots: list[Path] = []
                try:
                    result = subprocess.run(
                        [
                            str(PWSH),
                            "-NoProfile",
                            "-File",
                            str(
                                invocation_root
                                / "scripts"
                                / "package-distribution-launcher.ps1"
                            ),
                            "-Version",
                            "1.0.6",
                            "-Commit",
                            repository_head,
                            "-ReleaseDisposition",
                            "unsigned-owner-approved",
                        ],
                        cwd=invocation_root,
                        check=False,
                        capture_output=True,
                        text=True,
                        encoding="utf-8",
                        errors="replace",
                        env=environment,
                    )
                    output = normalize_console_output(result.stdout + result.stderr)
                    self.assertNotEqual(0, result.returncode, output)
                    snapshot_roots = list(temporary_root.glob(".nfcl-*"))
                    worktrees = subprocess.run(
                        [str(actual_git), "worktree", "list", "--porcelain"],
                        cwd=invocation_root,
                        check=True,
                        capture_output=True,
                        text=True,
                        encoding="utf-8",
                        errors="replace",
                    ).stdout
                    if lock_thread is not None:
                        self.assertEqual(
                            "ready", lock_ready.read_text(encoding="ascii")
                        )
                        self.assertEqual([], lock_errors)

                    if cleanup_mode in ("still-registered", "stopper-and-registered"):
                        self.assertIn("remains registered", output)
                        if cleanup_mode == "stopper-and-registered":
                            self.assertIn("Injected stopper failure", output)
                            self.assertIn(
                                "Distribution Bootstrap restore failed", output
                            )
                        self.assertEqual(1, len(snapshot_roots))
                        self.assertIn(
                            str(snapshot_roots[0]).replace("\\", "/"), worktrees
                        )
                    elif cleanup_mode in ("detached-residue", "transient-lock"):
                        self.assertIn("Distribution Bootstrap restore failed", output)
                        self.assertNotIn("remains registered", output)
                        self.assertEqual([], snapshot_roots)
                        self.assertEqual(1, worktrees.count("worktree "))
                        self.assertIn(
                            str(invocation_root).replace("\\", "/"), worktrees
                        )
                    elif cleanup_mode == "permanent-lock":
                        self.assertTrue(lock_ready.exists())
                        self.assertFalse(lock_done.exists())
                        self.assertIn("Distribution Bootstrap restore failed", output)
                        self.assertIn("multiple failures", output)
                        self.assertEqual(1, len(snapshot_roots))
                        self.assertNotIn(
                            str(snapshot_roots[0]).replace("\\", "/"), worktrees
                        )
                        self.assertEqual(1, worktrees.count("worktree "))
                    else:
                        if cleanup_mode == "stopper-failure":
                            self.assertIn("Injected stopper failure", output)
                            self.assertIn(
                                "Distribution Bootstrap restore failed", output
                            )
                        else:
                            self.assertIn(
                                "Distribution Bootstrap restore failed", output
                            )
                        self.assertEqual([], snapshot_roots)
                        self.assertEqual(1, worktrees.count("worktree "))
                        self.assertIn(
                            str(invocation_root).replace("\\", "/"), worktrees
                        )
                    self.assertEqual(
                        "preserve",
                        (unrelated_root / "sentinel.txt").read_text(encoding="ascii"),
                    )
                finally:
                    if lock_thread is not None:
                        lock_release.set()
                        lock_thread.join(timeout=5)
                        self.assertFalse(lock_thread.is_alive())
                        self.assertEqual([], lock_errors)
                    for snapshot_root in snapshot_roots:
                        subprocess.run(
                            [
                                str(actual_git),
                                "worktree",
                                "remove",
                                "--force",
                                str(snapshot_root),
                            ],
                            cwd=invocation_root,
                            check=False,
                            capture_output=True,
                            text=True,
                        )
                        if snapshot_root.exists():
                            shutil.rmtree(snapshot_root)
                    subprocess.run(
                        [str(actual_git), "worktree", "prune"],
                        cwd=invocation_root,
                        check=False,
                        capture_output=True,
                        text=True,
                    )

    def test_stable_release_is_ci_owned_and_rehearsal_is_manual(self) -> None:
        release = RELEASE_WORKFLOW.read_text(encoding="utf-8")
        rehearsal = (ROOT / ".github/workflows/release-rehearsal.yml").read_text(
            encoding="utf-8")
        workflow = yaml.safe_load(release)
        events = workflow.get("on", workflow.get(True))
        self.assertEqual(["ci"], events["workflow_run"]["workflows"])
        self.assertEqual(["completed"], events["workflow_run"]["types"])
        self.assertEqual(["main"], events["workflow_run"]["branches"])
        self.assertEqual(["dry_run"], list(events["workflow_dispatch"]["inputs"]))
        candidate = workflow["jobs"]["candidate"]
        for clause in ("github.ref == 'refs/heads/main'",
                       "github.event.workflow_run.conclusion == 'success'",
                       "github.event.workflow_run.event == 'push'",
                       "github.event.workflow_run.head_sha == github.sha",
                       "github.sha == github.workflow_sha"):
            self.assertIn(clause, candidate["if"])
        self.assertEqual({"actions": "read", "contents": "read",
                          "pull-requests": "read", "issues": "read",
                          "checks": "read", "statuses": "read"}, candidate["permissions"])
        self.assertEqual({"actions": "read", "contents": "read"},
                         workflow["permissions"])
        steps = candidate["steps"]
        request = next(step for step in steps if step.get("id") == "request")
        self.assertIn("collect-release-request", request["run"])
        self.assertIn("eligible=false", request["run"])
        index = steps.index(request)
        self.assertLess(index, next(i for i, step in enumerate(steps)
                                    if step.get("id") == "identity"))
        self.assertTrue(all("steps.request.outputs.eligible == 'true'" in step.get("if", "")
                            for step in steps[index + 1:]))
        for required in ("NFC_DRY_RUN: ${{ inputs.dry_run || false }}",
                         "collect-review-snapshot", "Summarize candidate for release approval",
                         "Release notes SHA-256", "Difference summary",
                         "environment: release", "$sourceSha = $mainSha",
                         "source-branch=main", "scripts/render_release_notes.py",
                         "create-manifest", "verify-manifest", "plan-recovery",
                         "gh release download"):
            self.assertIn(required, release)
        for retired in ("owner_self_approval_exception", "--owner-self-approval-exception",
                        "$codexReviewer", "needs.trigger", "pull_request_target"):
            self.assertNotIn(retired, release)
        self.assertEqual(1, release.count("contents: write"))
        self.assertFalse(any("${{ inputs." in block for block in literal_run_blocks(release)))
        self.assertNotIn("branches: [main]", rehearsal)
        self.assertNotIn("gh release", rehearsal)

    def test_repository_validator_rejects_release_trigger_and_input_drift(self) -> None:
        import validate_repository as repository_validator

        release = RELEASE_WORKFLOW.read_text(encoding="utf-8")
        original_read_text = Path.read_text

        def validate_replaced(candidate: str) -> list[str]:
            def read_text(path: Path, *args: Any, **kwargs: Any) -> str:
                if path == RELEASE_WORKFLOW:
                    return candidate
                return original_read_text(path, *args, **kwargs)

            errors: list[str] = []
            with mock.patch.object(Path, "read_text", read_text):
                repository_validator.validate_workflows(errors)
            return errors

        self.assertEqual([], validate_replaced(release))
        changes = (
            (
                release.replace("branches: [main]", "branches: [other]", 1),
                "completed main CI runs",
            ),
            (
                release.replace(
                    "        type: boolean\n",
                    "        type: boolean\n      source_sha:\n        type: string\n",
                    1,
                ),
                "only the dry_run fallback input",
            ),
            (
                release.replace(
                    "github.event.workflow_run.head_sha == github.sha",
                    "github.event.workflow_run.head_sha != github.sha",
                    1,
                ),
                "release candidate trigger must require successful exact-main push CI",
            ),
            (
                release.replace(
                    "collect-release-request", "collect-manual-request", 1
                ),
                "protected-main source and authority",
            ),
            (
                release.replace("--github-output $env:GITHUB_OUTPUT", "", 1),
                "protected-main source and authority",
            ),
            (
                release.replace("NFC_WORKFLOW_REF: ${{ github.ref }}",
                                "NFC_WORKFLOW_REF: refs/heads/main"),
                "protected-main source and authority",
            ),
            (
                release + "\n# owner_self_approval_exception\n",
                "must not use a self-approval exception",
            ),
        )
        for candidate, expected_error in changes:
            with self.subTest(expected_error=expected_error):
                self.assertTrue(
                    any(expected_error in error for error in validate_replaced(candidate))
                )

    def test_published_smoke_requires_successful_publication_not_skipped_ancestors(self) -> None:
        workflow = yaml.safe_load(RELEASE_WORKFLOW.read_text(encoding="utf-8"))
        smoke = workflow["jobs"]["published-smoke"]
        self.assertEqual(["candidate", "promote"], smoke["needs"])
        # A status function suppresses Actions' implicit success(), which also
        # includes the intentionally skipped transitive v0.9.16 parity job.
        self.assertEqual(
            "${{ !cancelled() && needs.candidate.result == 'success' && "
            "needs.promote.result == 'success' }}",
            smoke.get("if"),
        )
        self.assertEqual({"contents": "read"}, smoke["permissions"])

    def test_source_ci_is_readable_and_bound_at_every_release_admission_boundary(self) -> None:
        workflow = yaml.safe_load(RELEASE_WORKFLOW.read_text(encoding="utf-8"))
        collectors = []
        for job_name in ("candidate", "promote"):
            job = workflow["jobs"][job_name]
            self.assertEqual("read", job["permissions"].get("actions"))
            for step in job["steps"]:
                for block in re.findall(
                    r"collect-repository-admission\s+`(.*?)--output [^\n]+",
                    step.get("run", ""), re.DOTALL,
                ):
                    collectors.append(block)
                    self.assertIn("--source-sha $env:NFC_SOURCE_SHA", block)
        self.assertEqual(2, len(collectors))
        self.assertIn("collect-review-snapshot", RELEASE_WORKFLOW.read_text(encoding="utf-8"))

    def test_release_golden_follows_source_admission_for_every_candidate(self) -> None:
        workflow = yaml.safe_load(RELEASE_WORKFLOW.read_text(encoding="utf-8"))
        steps = workflow["jobs"]["candidate"]["steps"]
        verification = next(step for step in steps if step["name"] == "Verify release source")
        self.assertEqual("${{ steps.identity.outputs.version }}",
                         verification["env"]["NFC_SOURCE_VERSION"])
        self.assertIn(
            "python ./scripts/verify.py --release-golden --require-private-golden",
            verification["run"],
        )
        self.assertNotIn("verify.py --all", verification["run"])
        self.assertIn("if ($LASTEXITCODE -ne 0)", verification["run"])
        admission_index = next(index for index, step in enumerate(steps)
                               if "collect-review-snapshot" in step.get("run", ""))
        package_index = next(index for index, step in enumerate(steps)
                             if step["name"] == "Build closed-allowlist release package")
        self.assertLess(admission_index, steps.index(verification))
        self.assertLess(steps.index(verification), package_index)

    def test_release_workflows_run_private_golden_and_remove_test_data_before_packaging(
        self,
    ) -> None:
        eligible = "${{ steps.request.outputs.eligible == 'true' }}"
        for name, job, condition in (
            ("release.yml", "candidate", eligible),
            ("release-rehearsal.yml", "package", None),
        ):
            with self.subTest(workflow=name):
                text = (ROOT / ".github/workflows" / name).read_text(encoding="utf-8")
                steps = yaml.safe_load(text)["jobs"][job]["steps"]
                checkout = next(
                    index for index, step in enumerate(steps)
                    if step.get("uses") == "./.github/actions/checkout-testdata"
                )
                verification, removal, package = steps[checkout + 1:checkout + 4]
                self.assertEqual(
                    {"deploy-key": "${{ secrets.TESTDATA_DEPLOY_KEY }}"},
                    steps[checkout]["with"],
                )
                self.assertEqual(1, text.count("secrets.TESTDATA_DEPLOY_KEY"))
                self.assertIn(
                    "python ./scripts/verify.py --release-golden --require-private-golden\n",
                    verification["run"],
                )
                self.assertEqual("pwsh", removal["shell"])
                self.assertEqual(
                    "Remove-Item -LiteralPath ./nvt-testdata -Recurse -Force",
                    removal["run"],
                )
                self.assertIn("./scripts/package.ps1", package["run"])
                for step in (steps[checkout], verification, removal, package):
                    self.assertEqual(condition, step.get("if"))
                    self.assertNotIn("continue-on-error", step)

    def test_stable_release_emits_separate_update_source_handoff(self) -> None:
        release = (ROOT / ".github/workflows/release.yml").read_text(encoding="utf-8")
        candidate_start = release.index("\n  candidate:")
        promote_start = release.index("\n  promote:")
        smoke_start = release.index("\n  published-smoke:")
        candidate = release[candidate_start:promote_start]
        promote = release[promote_start:smoke_start]

        self.assertNotIn("published_at:", release)
        self.assertIn("NFC_PUBLISHED_AT: ${{ steps.request.outputs.published-at }}", release)
        self.assertIn("release PR merge time; not actual publication time", release)
        self.assertIn("--github-output $env:GITHUB_OUTPUT", candidate)
        self.assertIn("$env:NFC_PUBLISHED_AT", candidate)

        setup_python = candidate.index("Setup release toolchain")
        identity = candidate.index("Lock release authority and candidate identity")
        package = candidate.index("Build closed-allowlist release package")
        smoke = candidate.index("Smoke candidate package")
        notes = candidate.index("Render complete release notes from CHANGELOG")
        handoff = candidate.index("Create single-version update-source handoff")
        manifest = candidate.index(
            "Create closed candidate manifest and outer checksums"
        )
        candidate_upload = candidate.index("Upload immutable candidate assets")
        handoff_upload = candidate.index("Upload update-source handoff")

        self.assertLess(setup_python, identity)
        self.assertNotIn("git checkout --detach", candidate)
        self.assertLess(package, smoke)
        self.assertLess(smoke, notes)
        self.assertLess(notes, handoff)
        self.assertLess(handoff, manifest)
        self.assertLess(manifest, candidate_upload)
        self.assertLess(candidate_upload, handoff_upload)

        self.assertIn("NFC_UPDATE_CATALOG_TOOL", candidate)
        self.assertIn("NFC_UPDATE_SOURCE_REGISTRY_TEMPLATE", candidate)
        self.assertIn("artifacts/update-source-handoff", candidate)
        self.assertIn("'artifacts/update-source-handoff'", candidate)
        self.assertIn("'packages'", candidate)
        self.assertIn("NvtFwCombiner-$env:NFC_TAG-win-x64.zip", candidate)
        self.assertIn("'--source-root'", candidate)
        self.assertIn("'--published-at'", candidate)
        self.assertIn("'--release-notes-file'", candidate)
        self.assertIn("'--manifest-copy'", candidate)
        self.assertIn("'RELEASE-MANIFEST.json'", candidate)
        self.assertIn("update-catalog.v1.json", candidate)
        self.assertIn("update-source-registry.json", candidate)
        self.assertIn("NFC_UPDATE_SOURCE_REGISTRY_TEMPLATE=./docs/ci/update-source-registry.json.in", candidate)
        self.assertIn("--registry-template", candidate)
        self.assertIn("--registry-revision", candidate)
        self.assertIn("$env:GITHUB_RUN_ID", candidate)

        self.assertEqual(2, candidate.count("actions/upload-artifact@"))
        self.assertEqual(6, release.count("actions/upload-artifact@"))
        self.assertIn("path: artifacts/release/*", candidate)
        self.assertIn("path: artifacts/update-source-handoff/*", candidate)
        self.assertNotIn("update-source-handoff", promote)
        self.assertNotIn("update-catalog.v1.json", promote)
        self.assertNotIn("update-source-registry.json", promote)
        self.assertIn(
            "$registryPath = Join-Path $handoffRoot 'update-source-registry.json'",
            candidate,
        )
        self.assertNotIn(
            "update-source-registry.json",
            candidate[manifest:],
        )
        self.assertIn(
            "$expectedNames = @($manifest.assets.name) + "
            "@($env:NFC_MANIFEST_NAME, $checksumName)",
            promote,
        )

    def test_v111_release_rechecks_repository_and_rest_asset_policy(self) -> None:
        release = (ROOT / ".github/workflows/release.yml").read_text(encoding="utf-8")
        promote = release[
            release.index("\n  promote:") : release.index("\n  published-smoke:")
        ]

        self.assertIn(
            "review-head-sha: ${{ steps.admission.outputs.review-head-sha }}", release
        )
        self.assertIn("collect-review-snapshot", release)
        self.assertIn("--pull-request $env:NFC_PULL_REQUEST", release)
        self.assertIn("--published-at $env:NFC_PUBLISHED_AT", release)
        self.assertEqual(2, release.count("collect-repository-admission"))
        self.assertEqual(2, promote.count("collect-repository-admission"))
        self.assertNotIn("comments(first: 1)", release)
        self.assertIn("ref: ${{ needs.candidate.outputs.workflow-sha }}", promote)
        for permission in (
            "pull-requests: read",
            "issues: read",
            "checks: read",
            "statuses: read",
        ):
            self.assertIn(permission, promote)
        self.assertNotIn("validate-repository-admission", promote)
        self.assertIn("--review-head-sha $env:NFC_REVIEW_HEAD_SHA", promote)
        self.assertIn("Existing Release REST metadata", promote)
        self.assertIn("Published Release REST metadata", promote)
        self.assertNotIn("gh release view", promote)
        self.assertEqual(
            2, promote.count("--expected-body $notesPath --manifest $manifestPath")
        )

    @unittest.skipUnless(
        PWSH, "PowerShell 7 is required for exact release-workflow execution"
    )
    def test_exact_candidate_and_promote_admission_blocks_accept_two_page_evidence(
        self,
    ) -> None:
        steps = (
            (
                "candidate",
                "Collect and validate final PR review/check evidence",
                Path("workspace/artifacts/release-evidence/review-snapshot.json"),
                "repositoryAdmission",
            ),
            (
                "promote",
                "Create or verify immutable annotated tag with fresh repository admission",
                Path("runner-temp/pretag-repository-admission.json"),
                None,
            ),
        )
        for job_name, step_name, snapshot_relative, admission_key in steps:
            with self.subTest(job_name=job_name):
                result, fixture_root, calls = self.run_release_workflow_step(
                    job_name, step_name
                )
                output = normalize_console_output(result.stdout + result.stderr)
                self.assertEqual(0, result.returncode, output)
                snapshot = json.loads(
                    (fixture_root / snapshot_relative).read_text(encoding="utf-8-sig")
                )
                admission = snapshot[admission_key] if admission_key else snapshot
                attempts = admission["sourceCi"]["flakyEvidence"]
                self.assertEqual(
                    [1, 2], [attempt["runAttempt"] for attempt in attempts]
                )
                for attempt in attempts:
                    self.assertEqual(3, len(attempt["jobs"]))
                    for source_job in attempt["jobs"]:
                        self.assertEqual(0, source_job["annotationCount"])
                        self.assertEqual([], source_job["flakyTests"])
                        self.assertTrue(source_job["annotationsPaginationComplete"])
                self.assertEqual(2, len(admission["mainRules"]))
                self.assertEqual(2, len(admission["tagRulesets"]))
                self.assertEqual(7, len(admission["checkRuns"]))
                pending = [
                    run
                    for run in admission["checkRuns"]
                    if run["name"] == "release / candidate"
                ]
                self.assertEqual(1, len(pending))
                self.assertEqual("in_progress", pending[0]["status"])
                self.assertIsNone(pending[0]["conclusion"])
                self.assertEqual(2, len(admission["reviewThreads"]))
                graphql_calls = [
                    call for call in calls if call[:3] == ["gh", "api", "graphql"]
                ]
                self.assertEqual(4, len(graphql_calls))
                bounded_page_calls = [
                    call
                    for call in calls
                    if call[:2] == ["gh", "api"]
                    and "--method" in call
                    and "GET" in call
                    and any(value.startswith("page=") for value in call)
                ]
                self.assertGreaterEqual(len(bounded_page_calls), 8)

    @unittest.skipUnless(
        PWSH, "PowerShell 7 is required for exact release-workflow execution"
    )
    def test_exact_candidate_admission_rejects_every_mixed_duplicate_dimension(
        self,
    ) -> None:
        step_name = "Collect and validate final PR review/check evidence"
        for scenario in (
            "check_duplicate_wrong_head",
            "check_duplicate_wrong_app",
            "check_duplicate_pending",
            "check_duplicate_failure",
        ):
            with self.subTest(scenario=scenario):
                result, _, calls = self.run_release_workflow_step(
                    "candidate",
                    step_name,
                    scenario=scenario,
                )
                output = normalize_console_output(result.stdout + result.stderr)
                self.assertNotEqual(0, result.returncode, output)
                self.assertIn("check runs", output)
                self.assertFalse(
                    any(call[:4] == ["gh", "api", "--method", "POST"] for call in calls),
                    calls,
                )

    @unittest.skipUnless(
        PWSH, "PowerShell 7 is required for exact release-workflow execution"
    )
    def test_exact_candidate_preserves_check_rejection_before_flaky_evidence(
        self,
    ) -> None:
        for source_annotations in ("missing", "flaky"):
            with self.subTest(source_annotations=source_annotations):
                result, _, calls = self.run_release_workflow_step(
                    "candidate",
                    "Collect and validate final PR review/check evidence",
                    scenario="check_duplicate_failure",
                    source_annotations=source_annotations,
                )
                output = normalize_console_output(result.stdout + result.stderr)
                self.assertNotEqual(0, result.returncode, output)
                self.assertIn("required check runs are not exact and passing", output)
                self.assertFalse(
                    any("/annotations" in arg for call in calls for arg in call)
                )

    @unittest.skipUnless(
        PWSH, "PowerShell 7 is required for exact release-workflow execution"
    )
    def test_exact_candidate_rejects_missing_or_flaky_source_annotations(self) -> None:
        for source_annotations, message in (
            ("missing", "source CI annotations could not be read"),
            ("flaky", "release requires zero flaky tests"),
        ):
            with self.subTest(source_annotations=source_annotations):
                result, fixture_root, calls = self.run_release_workflow_step(
                    "candidate",
                    "Collect and validate final PR review/check evidence",
                    source_annotations=source_annotations,
                )
                output = normalize_console_output(result.stdout + result.stderr)
                self.assertNotEqual(0, result.returncode, output)
                self.assertIn(message, output)
                self.assertFalse(
                    (
                        fixture_root
                        / "workspace/artifacts/release-evidence/review-snapshot.json"
                    ).exists()
                )
                self.assertFalse(
                    any(call[:4] == ["gh", "api", "--method", "POST"] for call in calls)
                )

    def test_candidate_delegates_review_check_projection_to_policy_owner(
        self,
    ) -> None:
        block = release_workflow_run_block(
            "candidate",
            "Collect and validate final PR review/check evidence",
        )
        self.assertEqual(1, block.count("collect-review-snapshot"))
        for argument in (
            "--source-sha $env:NFC_SOURCE_SHA",
            "--source-tree $env:NFC_SOURCE_TREE",
            "--version $env:NFC_SOURCE_VERSION",
            "--pull-request $env:NFC_PULL_REQUEST",
            "--published-at $env:NFC_PUBLISHED_AT",
        ):
            self.assertIn(argument, block)
        self.assertIn("if ($LASTEXITCODE -ne 0)", block)
        self.assertIn("review-head-sha=$($snapshot.headSha)", block)

    @unittest.skipUnless(
        PWSH, "PowerShell 7 is required for exact release-workflow execution"
    )
    def test_new_tag_rechecks_floor_and_live_authority_before_mutation(self) -> None:
        result, _, calls = self.run_release_workflow_step(
            "promote", "Create or verify immutable annotated tag with fresh repository admission"
        )
        output = normalize_console_output(result.stdout + result.stderr)
        self.assertEqual(0, result.returncode, output)
        for command in ("collect-repository-admission", "validate-live-branch-authority",
                        "validate-release-floor"):
            matches = [index for index, call in enumerate(calls)
                       if call[0] == "python" and command in call]
            self.assertEqual(1, len(matches), calls)
            first_post = next(index for index, call in enumerate(calls)
                              if call[:4] == ["gh", "api", "--method", "POST"])
            self.assertLess(matches[0], first_post)

    @unittest.skipUnless(
        PWSH, "PowerShell 7 is required for exact release-workflow execution"
    )
    def test_exact_tag_creation_rereads_authority_before_ordered_post_mutations(
        self,
    ) -> None:
        result, _, calls = self.run_release_workflow_step(
            "promote",
            "Create or verify immutable annotated tag with fresh repository admission",
        )
        output = normalize_console_output(result.stdout + result.stderr)
        self.assertEqual(0, result.returncode, output)

        main_index = next(
            index
            for index, call in enumerate(calls)
            if call[:3] == ["gh", "api", "repos/owner/repository/branches/main"]
        )
        source_index = next(
            index
            for index, call in enumerate(calls)
            if call[:3] == ["gh", "api", "repos/owner/repository/git/ref/heads/main"]
        )
        post_calls = [
            (index, call)
            for index, call in enumerate(calls)
            if call[:4] == ["gh", "api", "--method", "POST"]
        ]
        self.assertEqual(2, len(post_calls), calls)
        self.assertEqual(
            "repos/owner/repository/git/tags", post_calls[0][1][4], post_calls
        )
        self.assertEqual(
            "repos/owner/repository/git/refs", post_calls[1][1][4], post_calls
        )
        self.assertLess(main_index, source_index)
        self.assertLess(source_index, post_calls[0][0])
        self.assertLess(post_calls[0][0], post_calls[1][0])

    @unittest.skipUnless(
        PWSH, "PowerShell 7 is required for exact release-workflow execution"
    )
    def test_exact_tag_block_authority_failures_have_zero_post_mutations(
        self,
    ) -> None:
        cases = (
            {"scenario": "unprotected_main"},
            {"scenario": "success", "tag_state": "present"},
        )
        for arguments in cases:
            with self.subTest(arguments=arguments):
                result, _, calls = self.run_release_workflow_step(
                    "promote",
                    "Create or verify immutable annotated tag with fresh repository admission",
                    **arguments,
                )
                output = normalize_console_output(result.stdout + result.stderr)
                self.assertNotEqual(0, result.returncode, output)
                self.assertFalse(
                    any(
                        call[:4] == ["gh", "api", "--method", "POST"] for call in calls
                    ),
                    calls,
                )

    @unittest.skipUnless(
        PWSH, "PowerShell 7 is required for exact release-workflow execution"
    )
    def test_release_create_revalidates_before_mutation(self) -> None:
        step_name = "Publish or validate GitHub Release"
        result, _, calls = self.run_release_workflow_step(
            "promote",
            step_name,
            source_version="1.1.1",
            tag_state="absent",
        )
        output = normalize_console_output(result.stdout + result.stderr)
        self.assertEqual(0, result.returncode, output)
        authority_index = next(
            index
            for index, call in enumerate(calls)
            if call[0] == "python" and "validate-live-branch-authority" in call
        )
        repository_admission_index = next(
            index
            for index, call in enumerate(calls)
            if call[0] == "python" and "collect-repository-admission" in call
        )
        mutation_calls = [
            (index, call)
            for index, call in enumerate(calls)
            if call[:3] == ["gh", "release", "create"]
        ]
        self.assertEqual(1, len(mutation_calls), calls)
        self.assertLess(repository_admission_index, authority_index)
        self.assertLess(authority_index, mutation_calls[0][0])

    @unittest.skipUnless(
        PWSH, "PowerShell 7 is required for exact release-workflow execution"
    )
    def test_release_authority_failure_prevents_create_mutation(self) -> None:
        result, _, calls = self.run_release_workflow_step(
            "promote", "Publish or validate GitHub Release", scenario="unprotected_main"
        )
        output = normalize_console_output(result.stdout + result.stderr)
        self.assertNotEqual(0, result.returncode, output)
        self.assertIn("repository admission policy failed", output)
        self.assertFalse(any(call[:3] in (["gh", "release", "create"],
                                          ["gh", "release", "upload"])
                             for call in calls), calls)

    @unittest.skipUnless(
        PWSH, "PowerShell 7 is required for exact release-workflow execution"
    )
    def test_v111_publish_strict_admission_drift_has_zero_release_mutation(
        self,
    ) -> None:
        result, _, calls = self.run_release_workflow_step(
            "promote",
            "Publish or validate GitHub Release",
            scenario="open_p1",
            source_version="1.1.1",
            tag_state="absent",
        )
        output = normalize_console_output(result.stdout + result.stderr)
        self.assertNotEqual(0, result.returncode, output)
        strict_admission_calls = [
            call
            for call in calls
            if call[0] == "python" and "collect-repository-admission" in call
        ]
        self.assertEqual(1, len(strict_admission_calls), calls)
        self.assertFalse(
            any(
                call[:3] in (["gh", "release", "create"], ["gh", "release", "upload"])
                for call in calls
            ),
            calls,
        )

    def test_update_source_registry_seed_is_the_owner_approved_default_root(
        self,
    ) -> None:
        registry = json.loads(
            UPDATE_SOURCE_REGISTRY_TEMPLATE.read_text(encoding="utf-8")
        )

        self.assertEqual(1, registry["schemaVersion"])
        self.assertEqual("nvt-fw-combiner-production", registry["registryId"])
        self.assertEqual(0, registry["registryRevision"])
        self.assertEqual(
            {
                "latestVersion": "__LATEST_VERSION__",
                "catalogSchemaVersion": 1,
                "catalogSha256": "__CATALOG_SHA256__",
            },
            registry["catalogPublication"],
        )
        self.assertEqual("__PUBLISHED_AT_UTC__", registry["publishedAtUtc"])
        self.assertEqual(
            [
                {
                    "status": "latest",
                    "catalogPath": (
                        "G:\\AUTO\\projects\\模組專案開發\\NVT_FW_Combiner\\"
                        "update-catalog.v1.json"
                    ),
                }
            ],
            registry["entries"],
        )

    def test_write_token_job_never_checks_out_or_executes_maintenance_code(
        self,
    ) -> None:
        release = (ROOT / ".github/workflows/release.yml").read_text(encoding="utf-8")
        promote_start = release.index("\n  promote:")
        smoke_start = release.index("\n  published-smoke:", promote_start)
        promote = release[promote_start:smoke_start]
        published_smoke = release[smoke_start:]

        self.assertNotIn("Checkout prepared source", promote)
        self.assertNotIn("smoke-release.ps1", promote)
        self.assertIn("ref: ${{ needs.candidate.outputs.workflow-sha }}", promote)
        self.assertIn(
            'gh api "repos/$env:NFC_REPOSITORY/git/commits/$env:NFC_SOURCE_SHA"',
            promote,
        )
        self.assertIn("contents: read", published_smoke)
        self.assertIn("Smoke published package without a GitHub token", published_smoke)
        self.assertIn(
            "(Test-Path Env:GH_TOKEN) -or (Test-Path Env:GITHUB_TOKEN)",
            published_smoke,
        )
        self.assertIn(
            '--pattern "NvtFwCombiner-$env:NFC_TAG-win-x64*"',
            published_smoke,
        )
        tag_block = release_workflow_run_block(
            "promote",
            "Create or verify immutable annotated tag with fresh repository admission",
        )
        collector_index = tag_block.index("collect-repository-admission")
        head_recheck_index = tag_block.index("git/ref/heads/$env:NFC_SOURCE_BRANCH")
        authority_index = tag_block.index("validate-live-branch-authority")
        tag_create_index = tag_block.index(
            'gh api --method POST "repos/$env:NFC_REPOSITORY/git/tags"',
        )
        self.assertIn(
            "NFC_SOURCE_BRANCH: ${{ needs.candidate.outputs.source-branch }}",
            promote,
        )
        self.assertLess(collector_index, head_recheck_index)
        self.assertLess(head_recheck_index, tag_create_index)
        self.assertLess(authority_index, tag_create_index)

    def test_stable_candidate_permits_only_recoverable_tag_and_release_states(
        self,
    ) -> None:
        release_workflow = (ROOT / ".github/workflows/release.yml").read_text(
            encoding="utf-8"
        )

        candidate_start = release_workflow.index(
            "- name: Require readable stable tag and Release state"
        )
        candidate_end = release_workflow.index(
            "- name: Verify release source", candidate_start
        )
        candidate = release_workflow[candidate_start:candidate_end]

        self.assertIn("@('absent', 'present')", candidate)
        self.assertNotIn("-ne 'absent'", candidate)
        self.assertIn("validate-tag", release_workflow)
        self.assertIn("validate-release", release_workflow)

    def test_retired_version_paths_are_absent_and_floor_is_explicit(self) -> None:
        release = RELEASE_WORKFLOW.read_text(encoding="utf-8")
        policy = (ROOT / "scripts/release_promotion_policy.py").read_text(encoding="utf-8")
        package = PACKAGE_SCRIPT.read_text(encoding="utf-8")
        for retired in ("validate-version-only-lineage", "validate-version-only-package",
                        "VersionOnlyBasePackage", "ManualOnly", "0.9.19"):
            self.assertNotIn(retired, release)
        self.assertNotIn("extract-version-only-stable-payload", policy)
        self.assertNotIn("VersionOnlyBasePackage", package)
        self.assertNotIn("ManualOnly", package)
        self.assertEqual(2, release.count("validate-release-floor"))

    def test_stable_promotion_waits_for_terminal_parity_evidence(self) -> None:
        release = (ROOT / ".github/workflows/release.yml").read_text(encoding="utf-8")
        promote = release[
            release.index("  promote:") : release.index(
                "    steps:", release.index("  promote:")
            )
        ]

        self.assertIn("- candidate", promote)
        self.assertIn("- release-eligibility", promote)
        self.assertNotIn("- v0916-parity-attestation", promote)
        self.assertIn("needs.release-eligibility.result == 'success'", promote)
        eligibility = release[release.index("  release-eligibility:") : release.index("  promote:")]
        self.assertIn("- v0916-parity-finalize", eligibility)
        self.assertIn("needs.v0916-parity-finalize.result", eligibility)
        self.assertIn("validate-release-eligibility", eligibility)

        steps = release[
            release.index("    steps:", release.index("  promote:")) : release.index(
                "\n  published-smoke:"
            )
        ]
        self.assertIn("Download terminal v0.9.16 parity evidence", steps)
        self.assertIn("validate-terminal --evidence", steps)
        self.assertEqual(
            3,
            steps.count("needs.candidate.outputs.version == '2.0.0'"),
        )
        self.assertEqual(
            0,
            steps.count("needs.candidate.outputs.version == '1.0.0'"),
        )
        self.assertNotIn("Reuse only committed v1.0.0 firmware evidence", release)
        self.assertNotIn("--require-committed-transfer", release)

    def test_review_ready_event_and_closed_release_candidate_are_explicit(self) -> None:
        ci = (ROOT / ".github/workflows/ci.yml").read_text(encoding="utf-8")
        release = (ROOT / ".github/workflows/release.yml").read_text(encoding="utf-8")
        promotion_policy = (ROOT / "scripts/release_promotion_policy.py").read_text(
            encoding="utf-8"
        )

        self.assertIn("ready_for_review", ci)
        self.assertIn("collect-release-request", release)
        self.assertIn("collect-review-snapshot", release)
        self.assertIn("collect-repository-admission", release)
        self.assertIn("check-runs", promotion_policy)
        self.assertIn('"filter=latest"', promotion_policy)
        self.assertNotIn("gh pr checks", release)
        self.assertIn("reviewDecision", promotion_policy)
        self.assertIn("headTree", promotion_policy)
        self.assertIn("contents: read", release)
        self.assertEqual(1, release.count("contents: write"))
        self.assertIn("environment: release", release)

    def test_workflows_install_the_pinned_parity_yaml_dependency(self) -> None:
        ci = (ROOT / ".github/workflows/ci.yml").read_text(encoding="utf-8")
        release = (ROOT / ".github/workflows/release.yml").read_text(encoding="utf-8")
        rehearsal = (ROOT / ".github/workflows/release-rehearsal.yml").read_text(
            encoding="utf-8"
        )
        setup = (ROOT / ".github/actions/setup-toolchain/action.yml").read_text(
            encoding="utf-8"
        )
        worker_project = tomllib.loads(
            (ROOT / "tools/crc-worker/pyproject.toml").read_text(encoding="utf-8")
        )
        install = (
            "python -m pip install --disable-pip-version-check "
            "--only-binary=:all: PyYAML==6.0.3"
        )
        structure = ci[ci.index("  structure:") : ci.index("  python-worker:")]
        python_worker = ci[ci.index("  python-worker:") : ci.index("  dotnet-build:")]
        dotnet_build = ci[ci.index("  dotnet-build:") : ci.index("  dotnet-test:")]
        # Anchor the finalizer job header: the scope job's outputs also
        # contain an indented "dotnet:" key.
        dotnet_finalizer_start = ci.index("\n  dotnet:\n") + 1
        dotnet_test = ci[ci.index("  dotnet-test:") : dotnet_finalizer_start]
        dotnet_finalizer = ci[dotnet_finalizer_start:]
        candidate = release[release.index("  candidate:") : release.index("  promote:")]
        promote = release[
            release.index("  promote:") : release.index("  published-smoke:")
        ]
        published_smoke = release[
            release.index("  published-smoke:") : release.index(
                "  v0916-parity-compare:"
            )
        ]
        parity_compare = release[
            release.index("  v0916-parity-compare:") : release.index(
                "  v0916-parity-attestation:"
            )
        ]
        parity_attestation = release[
            release.index("  v0916-parity-attestation:") : release.index(
                "  v0916-parity-finalize:"
            )
        ]
        parity_finalize = release[release.index("  v0916-parity-finalize:") :]
        dev_dependencies = worker_project["project"]["optional-dependencies"]["dev"]
        package_dependencies = worker_project["project"]["optional-dependencies"][
            "package"
        ]

        self.assertEqual([], worker_project["project"]["dependencies"])
        self.assertIn("PyYAML==6.0.3", dev_dependencies)
        self.assertNotIn("PyYAML==6.0.3", package_dependencies)
        self.assertIn("./tools/crc-worker[dev]", python_worker)
        self.assertIn("uses: ./.github/actions/setup-toolchain", candidate)
        self.assertIn("uses: ./.github/actions/setup-toolchain", rehearsal)
        self.assertIn("actions/setup-python@ece7cb06caefa5fff74198d8649806c4678c61a1", setup)
        self.assertIn("./tools/crc-worker[$env:NFC_WORKER_EXTRAS]", setup)
        self.assertIn(install, structure)
        self.assertIn(install, dotnet_build)
        self.assertNotIn(install, dotnet_test)
        self.assertNotIn(install, dotnet_finalizer)
        self.assertNotIn(install, published_smoke)
        for parity_job in (parity_compare, parity_attestation, parity_finalize):
            self.assertIn("Setup pinned Python for parity verification", parity_job)
            self.assertIn("python-version: '3.13'", parity_job)
            self.assertIn(install, parity_job)
            dependency_step = parity_job[
                parity_job.index(
                    "- name: Install parity verification dependency"
                ) : parity_job.index(
                    "\n      - name:",
                    parity_job.index("- name: Install parity verification dependency")
                    + 1,
                )
            ]
            self.assertIn("shell: pwsh", dependency_step)
        install_step = promote[
            promote.index(
                "- name: Install parity verification dependency"
            ) : promote.index("- name: Download terminal v0.9.16 parity evidence")
        ]
        self.assertIn(install, install_step)
        self.assertIn("shell: pwsh", install_step)
        self.assertIn(
            "if: ${{ needs.candidate.outputs.version == '2.0.0' }}",
            install_step,
        )

    def test_release_processor_allowlist_matches_packaged_runtime_scope(self) -> None:
        package_script = PACKAGE_SCRIPT.read_text(encoding="utf-8")
        match = re.search(
            r"\$ApprovedProcessorIds\s*=\s*@\((.*?)\)\s*\n",
            package_script,
            flags=re.DOTALL,
        )

        self.assertIsNotNone(match)
        self.assertNotIn("nfc.nt51920.ctrlram-postbuild-v1", match.group(1))
        self.assertNotIn("nfc.nt51930.ctrlram-postbuild-v1", match.group(1))
        self.assertNotIn("nfc.nt51930.ctrlram-postbuild-fw1.x", match.group(1))
        self.assertNotIn("nfc.nt51931.ctrlram-postbuild-v1", match.group(1))
        self.assertIn("nfc.nt51926.ctrlram-postbuild-fw1.4.1", match.group(1))

    def test_canonical_release_allowlist_is_the_exact_self_contained_scope(
        self,
    ) -> None:
        allowlist_path = resolve_testdata_root() / "golden/release-canonical-v1.json"
        allowlist = json.loads(allowlist_path.read_text(encoding="utf-8"))
        publication_text = json.dumps(allowlist, sort_keys=True).upper()

        self.assertEqual(
            {
                "caseCount": 40,
                "directGoldenCount": 25,
                "directInputEvidenceCount": 3,
                "factScopedAliasCount": 12,
                "artifactDeclarationCount": 177,
                "uniqueArtifactPathCount": 174,
            },
            allowlist["selectionSummary"],
        )
        selected = {case["caseId"]: case for case in allowlist["cases"]}
        canonical_readme = resolve_testdata_root() / "golden/canonical/README.md"
        self.assertEqual(
            hashlib.sha256(canonical_readme.read_bytes()).hexdigest(),
            allowlist["canonicalReadmeSha256"],
        )
        reference_only = {
            "nt51927-2chip-self-20260705",
            "nt51927-3chip-self-20260705",
            "nt51917-fw132-cascade2-nt51927-alias",
            "nt51917-fw140-cascade3-nt51927-alias",
            "nt51928-fw132-non-nb-cascade2-nt51927-alias",
        }
        self.assertTrue(reference_only.issubset(selected))
        self.assertTrue(all(not selected[case_id]["directGolden"] for case_id in reference_only))
        certified = selected["nt51929-certified-metadata-inputs-20260904"]
        self.assertFalse(certified["directGolden"])
        self.assertTrue(certified["directEvidence"])
        self.assertEqual("input-only-evidence", certified["testDispositionKind"])
        self.assertEqual(2, len(certified["artifacts"]))
        for case in selected.values():
            case_manifest_path = (
                resolve_testdata_root() / "golden/canonical" / case["manifestPath"]
            )
            self.assertEqual(
                hashlib.sha256(case_manifest_path.read_bytes()).hexdigest(),
                case["manifestSha256"],
            )
            if case["directGolden"]:
                continue
            if case["directEvidence"]:
                self.assertEqual("input-only-evidence", case["testDispositionKind"])
                self.assertNotIn("alias", case)
                self.assertTrue(case["artifacts"])
                self.assertTrue(
                    all(artifact["role"] == "input" for artifact in case["artifacts"])
                )
                continue
            source = selected[case["alias"]["sourceCaseId"]]
            self.assertNotEqual(source["directGolden"], source["directEvidence"])
            if source["directEvidence"]:
                self.assertEqual("input-only-evidence", source["testDispositionKind"])
            self.assertEqual(case["workflow"], source["workflow"])

        provenance = [
            artifact
            for case in selected.values()
            for artifact in case["artifacts"]
            if artifact["path"].lower().endswith((".bat", ".config"))
        ]
        self.assertEqual(2, len(provenance))
        self.assertTrue(
            all(artifact["role"] == "provenance" for artifact in provenance)
        )

        for retired_ic_id in RETIRED_PRODUCTION_IC_IDS:
            with self.subTest(ic=retired_ic_id):
                self.assertNotIn(retired_ic_id, publication_text)

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_accepts_complete_canonical_fixture_until_sidecar_gate(
        self,
    ) -> None:
        # The complete fixture includes three aliases of input-only CtrlRAM cases.
        # Reaching the unrelated sidecar gate proves reference admission, not parity.
        def require_nonempty(golden_entries: dict[str, bytes]) -> None:
            self.assertTrue(all(golden_entries.values()))

        result = self.run_smoke_with_canonical_golden_mutation(require_nonempty)

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            "Release SBOM sidecar is missing:",
            result.stdout + result.stderr,
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_projection_that_redirects_a_golden_file(self) -> None:
        def redirect(golden_entries: dict[str, bytes]) -> None:
            projection_key = "reference/golden/manifest.json"
            projection = json.loads(golden_entries[projection_key].decode("utf-8"))
            artifact = next(
                item for item in projection["files"]
                if item["packagePath"].endswith(".bin")
            )
            artifact["packagePath"] = "reference/golden/c001/inputs/redirected.bin"
            golden_entries[projection_key] = (
                json.dumps(projection, indent=2) + "\n"
            ).encode()

        result = self.run_smoke_with_canonical_golden_mutation(redirect)
        output = normalize_console_output(result.stdout + result.stderr)
        self.assertNotEqual(0, result.returncode, output)
        self.assertIn("canonical Golden projection differs for artifact", output)

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_missing_input_only_alias_source_artifact(self) -> None:
        def omit_source(golden_entries: dict[str, bytes]) -> None:
            allowlist = json.loads(
                golden_entries["reference/golden/release-canonical-v1.json"]
            )
            source = next(
                case for case in allowlist["cases"]
                if case["caseId"] == "nt51927-2chip-self-20260705"
            )
            self.assertTrue(source["directEvidence"])
            self.assertFalse(source["directGolden"])
            del golden_entries[
                golden_package_path(allowlist, source, source["artifacts"][0]["path"])
            ]

        result = self.run_smoke_with_canonical_golden_mutation(omit_source)
        output = normalize_console_output(result.stdout + result.stderr)
        self.assertNotEqual(0, result.returncode, output)
        self.assertIn("canonical Golden tree contains omitted or unapproved files", output)

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_self_consistent_private_case_manifest_replacement(
        self,
    ) -> None:
        def substitute(golden_entries: dict[str, bytes]) -> None:
            allowlist_key = "reference/golden/release-canonical-v1.json"
            allowlist = json.loads(golden_entries[allowlist_key].decode("utf-8"))
            selected_case = allowlist["cases"][0]
            case_key = golden_package_path(allowlist, selected_case, selected_case["manifestPath"])
            case_manifest = json.loads(golden_entries[case_key].decode("utf-8"))
            case_manifest["privateMetadata"] = {"classification": "unapproved"}
            replacement = (json.dumps(case_manifest, indent=2) + "\n").encode()
            golden_entries[case_key] = replacement
            selected_case["manifestSha256"] = hashlib.sha256(replacement).hexdigest()
            golden_entries[allowlist_key] = (
                json.dumps(allowlist, indent=2) + "\n"
            ).encode()

        result = self.run_smoke_with_canonical_golden_mutation(substitute)
        output = normalize_console_output(result.stdout + result.stderr)

        self.assertNotEqual(0, result.returncode, output)
        self.assertIn(
            "canonical Golden allowlist identity or reference role differs",
            output,
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_self_consistent_canonical_readme_replacement(
        self,
    ) -> None:
        def substitute(golden_entries: dict[str, bytes]) -> None:
            allowlist_key = "reference/golden/release-canonical-v1.json"
            readme_key = "reference/golden/README.md"
            replacement = (
                golden_entries[readme_key] + b"\nPrivate replacement metadata.\n"
            )
            golden_entries[readme_key] = replacement
            allowlist = json.loads(golden_entries[allowlist_key].decode("utf-8"))
            allowlist["canonicalReadmeSha256"] = hashlib.sha256(replacement).hexdigest()
            golden_entries[allowlist_key] = (
                json.dumps(allowlist, indent=2) + "\n"
            ).encode()

        result = self.run_smoke_with_canonical_golden_mutation(substitute)
        output = normalize_console_output(result.stdout + result.stderr)

        self.assertNotEqual(0, result.returncode, output)
        self.assertIn(
            "canonical Golden allowlist identity or reference role differs",
            output,
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_omitted_allowlisted_golden_artifacts(self) -> None:
        removed: list[str] = []

        def omit_artifact(golden_entries: dict[str, bytes]) -> None:
            allowlist = json.loads(
                golden_entries[
                    "reference/golden/release-canonical-v1.json"
                ].decode("utf-8")
            )
            artifact_path = next(
                artifact["path"]
                for case in allowlist["cases"]
                for artifact in case["artifacts"]
            )
            source_case = next(
                case for case in allowlist["cases"]
                if any(artifact["path"] == artifact_path for artifact in case["artifacts"])
            )
            package_path = golden_package_path(allowlist, source_case, artifact_path)
            del golden_entries[package_path]
            removed.append(package_path)

        result = self.run_smoke_with_canonical_golden_mutation(omit_artifact)
        output = normalize_console_output(result.stdout + result.stderr)

        self.assertNotEqual(0, result.returncode, output)
        self.assertEqual(1, len(removed))
        self.assertIn(
            "canonical Golden tree contains omitted or unapproved files",
            output,
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_golden_provenance_registered_as_external_tool(
        self,
    ) -> None:
        allowlist = json.loads(
            (resolve_testdata_root() / "golden/release-canonical-v1.json").read_text(
                encoding="utf-8"
            )
        )
        provenance_paths = [
            artifact["path"]
            for case in allowlist["cases"]
            for artifact in case["artifacts"]
            if artifact["path"].lower().endswith((".bat", ".config"))
        ]
        self.assertEqual(2, len(provenance_paths))
        for provenance_path in provenance_paths:
            with self.subTest(path=provenance_path):
                result = self.run_smoke_with_manifested_external_tool(
                    Path(golden_package_path(
                        allowlist,
                        next(case for case in allowlist["cases"] if any(
                            artifact["path"] == provenance_path for artifact in case["artifacts"]
                        )),
                        provenance_path,
                    ))
                )

                self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
                self.assertIn(
                    "external-tool paths and roles are inconsistent",
                    result.stdout + result.stderr,
                )

    def test_sbom_file_ids_encode_every_package_path_as_valid_spdx_characters(
        self,
    ) -> None:
        package_script = PACKAGE_SCRIPT.read_text(encoding="utf-8")

        self.assertIn(
            "[Convert]::ToHexString([Text.Encoding]::UTF8.GetBytes($_.path))",
            package_script,
        )
        self.assertIn('SPDXID = "SPDXRef-File-$SpdxPathId"', package_script)
        self.assertNotIn("$($_.path.Replace('.', '-'))", package_script)

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_allows_package_above_legacy_budget_until_archive_validation(
        self,
    ) -> None:
        for package_name in (
            "oversized.zip",
            "NvtFwCombiner-v1.0.2-win-x64.zip",
        ):
            with (
                self.subTest(package_name=package_name),
                tempfile.TemporaryDirectory(
                    prefix="nvt-release-size-policy-test-"
                ) as temporary_directory,
            ):
                package_path = Path(temporary_directory) / package_name
                with package_path.open("wb") as package:
                    package.truncate(LEGACY_PACKAGE_BYTES + 1)

                result = self.run_powershell(
                    SMOKE_SCRIPT,
                    "-PackagePath",
                    str(package_path),
                    "-SkipUiLaunch",
                )

            output = normalize_console_output(result.stdout + result.stderr)
            self.assertNotEqual(0, result.returncode, output)
            self.assertNotIn(
                "exceeds the owner-approved maximum",
                output,
            )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_applies_temporary_complete_package_budget(self) -> None:
        with tempfile.TemporaryDirectory(
            prefix="nvt-release-exact-size-policy-test-"
        ) as temporary_directory:
            package_path = Path(temporary_directory) / (
                "NvtFwCombiner-v1.0.2-win-x64.zip"
            )
            with package_path.open("wb") as package:
                package.truncate(MAXIMUM_PACKAGE_BYTES)

            exact_result = self.run_powershell(
                SMOKE_SCRIPT,
                "-PackagePath",
                str(package_path),
                "-SkipUiLaunch",
            )

        exact_output = normalize_console_output(
            exact_result.stdout + exact_result.stderr
        )
        self.assertNotEqual(0, exact_result.returncode, exact_output)
        self.assertNotIn("exceeds the owner-approved maximum", exact_output)

        for version in ("0.10.6", "1.0.2", "2.0.0"):
            with (
                self.subTest(version=version),
                tempfile.TemporaryDirectory(
                    prefix="nvt-release-managed-size-policy-test-"
                ) as temporary_directory,
            ):
                package_path = Path(temporary_directory) / (
                    f"NvtFwCombiner-v{version}-win-x64.zip"
                )
                with package_path.open("wb") as package:
                    package.truncate(MAXIMUM_PACKAGE_BYTES + 1)

                result = self.run_powershell(
                    SMOKE_SCRIPT,
                    "-PackagePath",
                    str(package_path),
                    "-SkipUiLaunch",
                )

            self.assertNotEqual(
                0,
                result.returncode,
                result.stdout + result.stderr,
            )
            self.assertIn(
                "exceeds the owner-approved maximum 134217728 bytes",
                normalize_console_output(result.stdout + result.stderr),
            )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_application_above_owner_approved_budget(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory(
            prefix="nvt-release-application-size-policy-test-"
        ) as temporary_directory:
            temporary_root = Path(temporary_directory)
            package_name = "NvtFwCombiner-v0.0.0-win-x64"
            package_root = temporary_root / package_name
            package_root.mkdir()

            for required_file in (
                "external-tools/crc-worker/0.1.0/Nfc.CrcWorker.exe",
                CAPABILITY_POLICY_RELATIVE_PATH.as_posix(),
                "RELEASE-MANIFEST.json",
                "SHA256SUMS.txt",
                "README.txt",
                "LICENSE.txt",
                "licenses/Nvt.Core/LICENSE",
                "THIRD-PARTY-NOTICES.txt",
            ):
                required_path = package_root / required_file
                required_path.parent.mkdir(parents=True, exist_ok=True)
                required_path.write_bytes(b"release-policy fixture\n")

            application_path = package_root / "NvtFwCombiner.exe"
            with application_path.open("wb") as application:
                application.truncate(MAXIMUM_APPLICATION_BYTES + 1)

            package_path = temporary_root / f"{package_name}.zip"
            with zipfile.ZipFile(
                package_path, "w", compression=zipfile.ZIP_DEFLATED
            ) as archive:
                for path in sorted(package_root.rglob("*")):
                    if path.is_file():
                        archive.write(path, path.relative_to(temporary_root))

            result = self.run_powershell(
                SMOKE_SCRIPT,
                "-PackagePath",
                str(package_path),
                "-SkipUiLaunch",
            )

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            f"application size {MAXIMUM_APPLICATION_BYTES + 1} exceeds the "
            f"owner-approved maximum {MAXIMUM_APPLICATION_BYTES} bytes",
            normalize_console_output(result.stdout + result.stderr),
        )

    def test_application_ceiling_is_shared_and_only_decreases(self) -> None:
        for script in (PACKAGE_SCRIPT, SMOKE_SCRIPT):
            with self.subTest(script=script.name):
                values = APPLICATION_CEILING_SCRIPT_PATTERN.findall(
                    script.read_text(encoding="utf-8")
                )
                self.assertEqual(
                    [str(MAXIMUM_APPLICATION_BYTES)],
                    values,
                    f"{script.name} must declare exactly one application ceiling "
                    "equal to the release-policy value",
                )

        self.assertLessEqual(
            MAXIMUM_APPLICATION_BYTES,
            APPLICATION_CEILING_RATCHET_BYTES,
            "The main executable ceiling may only decrease; raising it needs a "
            "new owner decision and a reviewed change to the ratchet value.",
        )
        self.assertLessEqual(
            APPLICATION_CEILING_RESTORE_BYTES,
            APPLICATION_CEILING_RATCHET_BYTES,
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_extra_external_tool_even_when_manifested(
        self,
    ) -> None:
        result = self.run_smoke_with_manifested_external_tool(PROBE_RELATIVE_PATH)

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            "Release manifest external-tool files differ from the approved allowlist.",
            result.stdout + result.stderr,
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_root_crc_worker_even_when_manifested(self) -> None:
        result = self.run_smoke_with_manifested_external_tool(Path("CRCWorker.exe"))

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            "Release manifest external-tool paths and roles are inconsistent.",
            result.stdout + result.stderr,
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_retired_support_policy_payload(self) -> None:
        result = self.run_smoke_with_retired_support_policy()

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            "Release manifest contains the retired support publication policy payload.",
            result.stdout + result.stderr,
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_retired_support_policy_path_with_reference_role(
        self,
    ) -> None:
        for relative_path in (
            Path("docs/contracts/support-publication-policy-v1.0.0.json"),
            Path("docs/contracts/support-publication-policy-v1.json"),
        ):
            with self.subTest(relative_path=relative_path):
                result = self.run_smoke_with_retired_support_policy(
                    relative_path=relative_path,
                    role="reference",
                )

                self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
                self.assertIn(
                    "Release manifest contains the retired support publication policy payload.",
                    result.stdout + result.stderr,
                )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_missing_capability_policy(self) -> None:
        result = self.run_smoke_with_capability_policy(include_policy=False)

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            "Release package is missing required file "
            f"'{CAPABILITY_POLICY_RELATIVE_PATH.as_posix()}'.",
            normalize_console_output(result.stdout + result.stderr),
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_repathed_capability_policy(self) -> None:
        result = self.run_smoke_with_capability_policy(
            relative_path=Path("canonical-capability-policy-v1.json")
        )

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            "Release package is missing required file "
            f"'{CAPABILITY_POLICY_RELATIVE_PATH.as_posix()}'.",
            normalize_console_output(result.stdout + result.stderr),
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_wrong_capability_policy_role(self) -> None:
        result = self.run_smoke_with_capability_policy(role="reference")

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            "Release manifest canonical capability policy identity is inconsistent.",
            result.stdout + result.stderr,
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_self_consistent_wrong_capability_policy_hash(
        self,
    ) -> None:
        payload = b'{"changed":"but self-consistent"}\n'
        result = self.run_smoke_with_capability_policy(
            payload=payload,
            manifest_sha256=hashlib.sha256(payload).hexdigest(),
        )

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            "Release manifest canonical capability policy identity is inconsistent.",
            result.stdout + result.stderr,
        )

    def run_smoke_with_manifested_external_tool(
        self, relative_path: Path
    ) -> subprocess.CompletedProcess[str]:
        test_area_work = Path(os.environ["NFC_TEST_AREA_ROOT"]) / "work"
        test_area_work.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(
            prefix="rp-",
            dir=test_area_work,
        ) as temporary_directory:
            temporary_root = Path(temporary_directory)
            package_name = "NvtFwCombiner-v0.0.0-win-x64"
            package_root = temporary_root / package_name
            package_root.mkdir()

            for required_file in (
                "NvtFwCombiner.exe",
                "external-tools/crc-worker/0.1.0/Nfc.CrcWorker.exe",
                "SHA256SUMS.txt",
                "README.txt",
                "LICENSE.txt",
                "licenses/Nvt.Core/LICENSE",
                "THIRD-PARTY-NOTICES.txt",
            ):
                required_path = package_root / required_file
                required_path.parent.mkdir(parents=True, exist_ok=True)
                required_path.write_bytes(b"release-policy fixture\n")

            staged_probe = package_root / relative_path
            staged_probe.parent.mkdir(parents=True, exist_ok=True)
            staged_probe.write_bytes(b"negative release-policy probe\n")
            manifest_entries: list[dict[str, object]] = []
            self.add_valid_capability_policy(package_root, manifest_entries)
            manifest_entries.append(
                {
                    "path": relative_path.as_posix(),
                    "size": staged_probe.stat().st_size,
                    "sha256": "0" * 64,
                    "role": "externalTool",
                }
            )
            manifest = {"files": manifest_entries}
            (package_root / "RELEASE-MANIFEST.json").write_text(
                json.dumps(manifest),
                encoding="utf-8",
            )

            package_path = temporary_root / f"{package_name}.zip"
            with zipfile.ZipFile(
                package_path, "w", compression=zipfile.ZIP_DEFLATED
            ) as archive:
                for path in sorted(package_root.rglob("*")):
                    if path.is_file():
                        archive.write(path, path.relative_to(temporary_root))

            return self.run_powershell(
                SMOKE_SCRIPT,
                "-PackagePath",
                str(package_path),
                "-SkipUiLaunch",
            )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_package_without_built_in_profiles(self) -> None:
        with tempfile.TemporaryDirectory(
            prefix="nvt-release-profile-policy-test-"
        ) as temporary_directory:
            temporary_root = Path(temporary_directory)
            package_name = "NvtFwCombiner-v0.0.0-win-x64"
            package_root = temporary_root / package_name
            package_root.mkdir()

            for required_file in (
                "NvtFwCombiner.exe",
                "external-tools/crc-worker/0.1.0/Nfc.CrcWorker.exe",
                "SHA256SUMS.txt",
                "README.txt",
                "LICENSE.txt",
                "licenses/Nvt.Core/LICENSE",
                "THIRD-PARTY-NOTICES.txt",
            ):
                required_path = package_root / required_file
                required_path.parent.mkdir(parents=True, exist_ok=True)
                required_path.write_bytes(b"release-policy fixture\n")

            manifest_entries = []
            self.add_valid_capability_policy(package_root, manifest_entries)
            for relative_path in HISTORICAL_EXTERNAL_TOOL_PATHS:
                external_path = package_root / relative_path
                external_path.parent.mkdir(parents=True, exist_ok=True)
                external_path.write_bytes(b"external-tool policy fixture\n")
                manifest_entries.append(
                    {
                        "path": relative_path,
                        "size": external_path.stat().st_size,
                        "sha256": "0" * 64,
                        "role": "externalTool",
                    }
                )

            (package_root / "RELEASE-MANIFEST.json").write_text(
                json.dumps({"files": manifest_entries}),
                encoding="utf-8",
            )

            package_path = temporary_root / f"{package_name}.zip"
            with zipfile.ZipFile(
                package_path, "w", compression=zipfile.ZIP_DEFLATED
            ) as archive:
                for path in sorted(package_root.rglob("*")):
                    if path.is_file():
                        archive.write(path, path.relative_to(temporary_root))

            result = self.run_powershell(
                SMOKE_SCRIPT,
                "-PackagePath",
                str(package_path),
                "-SkipUiLaunch",
            )

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            "Release manifest has no materialized built-in profile files.",
            result.stdout + result.stderr,
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_mutated_trust_index_with_updated_release_hash(
        self,
    ) -> None:
        trust_index = json.loads(
            (ROOT / "profiles/built-in/package-trust-index.json").read_text(
                encoding="utf-8"
            )
        )
        trust_index["executablePath"] = "forbidden.exe"
        payload = json.dumps(trust_index).encode("utf-8")

        result = self.run_smoke_with_trust_index(payload)

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            "Release package trust index does not match the exact reviewed identity.",
            result.stdout + result.stderr,
        )

    @unittest.skipUnless(
        POWERSHELL, "PowerShell is required for Windows release-policy tests"
    )
    def test_release_smoke_rejects_profile_entry_drift_with_updated_release_hash(
        self,
    ) -> None:
        test_area_work = Path(os.environ["NFC_TEST_AREA_ROOT"]) / "work"
        test_area_work.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(
            prefix="pc-",
            dir=test_area_work,
        ) as temporary_directory:
            temporary_root = Path(temporary_directory)
            package_name = "NvtFwCombiner-v0.0.0-win-x64"
            package_root = temporary_root / package_name
            package_root.mkdir()
            for required_file in (
                "NvtFwCombiner.exe",
                "external-tools/crc-worker/0.1.0/Nfc.CrcWorker.exe",
                "SHA256SUMS.txt",
                "README.txt",
                "LICENSE.txt",
                "licenses/Nvt.Core/LICENSE",
                "THIRD-PARTY-NOTICES.txt",
            ):
                required_path = package_root / required_file
                required_path.parent.mkdir(parents=True, exist_ok=True)
                required_path.write_bytes(b"release-policy fixture\n")

            manifest_entries: list[dict[str, object]] = []
            self.add_valid_capability_policy(package_root, manifest_entries)
            for relative_path in HISTORICAL_EXTERNAL_TOOL_PATHS:
                external_path = package_root / relative_path
                external_path.parent.mkdir(parents=True, exist_ok=True)
                external_path.write_bytes(b"external-tool policy fixture\n")
                manifest_entries.append(
                    self.manifest_entry(external_path, package_root, "externalTool")
                )

            profile_paths = self.stage_profile_bundles(package_root)
            drift_path = next(
                path for path in profile_paths if "/schemas/" in path.as_posix()
            )
            drift_path.write_bytes(drift_path.read_bytes() + b"\n")
            manifest_entries.extend(
                self.manifest_entry(path, package_root, "builtInProfile")
                for path in profile_paths
            )
            (package_root / "RELEASE-MANIFEST.json").write_text(
                json.dumps({"files": manifest_entries}),
                encoding="utf-8",
            )
            package_path = temporary_root / f"{package_name}.zip"
            with zipfile.ZipFile(
                package_path, "w", compression=zipfile.ZIP_DEFLATED
            ) as archive:
                for path in sorted(package_root.rglob("*")):
                    if path.is_file():
                        archive.write(path, path.relative_to(temporary_root))

            result = self.run_powershell(
                SMOKE_SCRIPT,
                "-PackagePath",
                str(package_path),
                "-SkipUiLaunch",
            )

        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn(
            "Release built-in profile bundle file hash differs",
            result.stdout + result.stderr,
        )

    def run_smoke_with_canonical_golden_mutation(
        self,
        mutate: Callable[[dict[str, bytes]], None],
    ) -> subprocess.CompletedProcess[str]:
        test_area_root = Path(os.environ["NFC_TEST_AREA_ROOT"])
        work_root = test_area_root / "work"
        work_root.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(
            prefix="cg-",
            dir=work_root,
        ) as temporary_directory:
            temporary_root = Path(temporary_directory)
            package_name = "NvtFwCombiner-v0.0.0-win-x64"
            package_root = temporary_root / package_name
            package_root.mkdir()
            application_path = package_root / "NvtFwCombiner.exe"
            application_path.write_bytes(b"release-policy fixture\n")

            manifest_entries: list[dict[str, object]] = [
                self.manifest_entry(application_path, package_root, "application")
            ]
            self.add_valid_capability_policy(package_root, manifest_entries)
            for relative_path in HISTORICAL_EXTERNAL_TOOL_PATHS:
                destination = package_root / relative_path
                destination.parent.mkdir(parents=True, exist_ok=True)
                destination.write_bytes(b"external-tool policy fixture\n")
                manifest_entries.append(
                    self.manifest_entry(destination, package_root, "externalTool")
                )
            profile_paths = list(self.stage_profile_bundles(package_root))
            for relative_path in APPROVED_RUNTIME_CATALOG_PATHS:
                destination = package_root / relative_path
                destination.parent.mkdir(parents=True, exist_ok=True)
                destination.write_bytes((ROOT / relative_path).read_bytes())
                profile_paths.append(destination)
            manifest_entries.extend(
                self.manifest_entry(path, package_root, "builtInProfile")
                for path in profile_paths
            )

            allowlist_source = resolve_testdata_root() / "golden/release-canonical-v1.json"
            allowlist_payload = allowlist_source.read_bytes()
            allowlist = json.loads(allowlist_payload.decode("utf-8"))
            canonical_source = resolve_testdata_root() / "golden/canonical"
            projected_files = [
                {
                    "caseId": "",
                    "repositoryPath": "testdata/golden/canonical/README.md",
                    "packagePath": "reference/golden/README.md",
                },
                {
                    "caseId": "",
                    "repositoryPath": "testdata/golden/release-canonical-v1.json",
                    "packagePath": "reference/golden/release-canonical-v1.json",
                },
            ]
            for case in allowlist["cases"]:
                for relative_path in dict.fromkeys(
                    [case["manifestPath"]]
                    + [artifact["path"] for artifact in case["artifacts"] if artifact.get("storage") != "private-reference"]
                ):
                    projected_files.append({
                        "caseId": case["caseId"],
                        "repositoryPath": "testdata/golden/canonical/" + relative_path,
                        "packagePath": golden_package_path(allowlist, case, relative_path),
                    })
            projection = {
                "schemaVersion": "1.0",
                "payloadClass": "owner-approved-golden",
                "binaryPayloadsIncluded": True,
                "diagnosticsRoot": "testdata/diagnostics/golden-evidence",
                "inventoryScope": "release-canonical-v1",
                "sourceManifest": "testdata/golden/canonical/manifest.json",
                "cases": [
                    {
                        "caseId": case["caseId"],
                        "caseKey": golden_package_path(
                            allowlist, case, case["manifestPath"]
                        ).split("/")[2],
                        "manifestPath": case["manifestPath"],
                        "packageManifestPath": golden_package_path(
                            allowlist, case, case["manifestPath"]
                        ),
                    }
                    for case in allowlist["cases"]
                ],
                "files": sorted(projected_files, key=lambda item: item["packagePath"]),
            }
            golden_entries: dict[str, bytes] = {
                "reference/golden/release-canonical-v1.json": allowlist_payload,
                "reference/golden/README.md": (
                    canonical_source / "README.md"
                ).read_bytes(),
                "reference/golden/manifest.json": (
                    json.dumps(projection, indent=2) + "\n"
                ).encode(),
            }
            for case in allowlist["cases"]:
                manifest_relative_path = case["manifestPath"]
                golden_entries[
                    golden_package_path(allowlist, case, manifest_relative_path)
                ] = (canonical_source / manifest_relative_path).read_bytes()
                for artifact in case["artifacts"]:
                    if artifact.get("storage") == "private-reference":
                        continue
                    artifact_key = golden_package_path(allowlist, case, artifact["path"])
                    golden_entries.setdefault(
                        artifact_key,
                        (canonical_source / artifact["path"]).read_bytes(),
                    )

            self.assertEqual(40, len(allowlist["cases"]))
            self.assertEqual(
                174,
                len(
                    {
                        artifact["path"]
                        for case in allowlist["cases"]
                        for artifact in case["artifacts"]
                    }
                ),
            )
            mutate(golden_entries)
            for relative_path, payload in sorted(golden_entries.items()):
                manifest_entries.append(
                    {
                        "path": relative_path,
                        "size": len(payload),
                        "sha256": hashlib.sha256(payload).hexdigest(),
                        "role": (
                            "goldenFixture"
                            if relative_path.lower().endswith(".bin")
                            else "reference"
                        ),
                    }
                )
            for required_name in (
                "README.txt",
                "LICENSE.txt",
                "licenses/Nvt.Core/LICENSE",
                "THIRD-PARTY-NOTICES.txt",
            ):
                required_path = package_root / required_name
                required_path.parent.mkdir(parents=True, exist_ok=True)
                required_path.write_bytes(b"release-policy fixture\n")
                manifest_entries.append(
                    self.manifest_entry(required_path, package_root, "documentation")
                )
            manifest_path = package_root / "RELEASE-MANIFEST.json"
            manifest_path.write_text(
                json.dumps(
                    {
                        "sourceTag": "v0.0.0",
                        "sbomAsset": "NvtFwCombiner-v0.0.0-win-x64.spdx.json",
                        "provenanceAsset": (
                            "NvtFwCombiner-v0.0.0-win-x64.provenance.json"
                        ),
                        "files": manifest_entries,
                    }
                ),
                encoding="utf-8",
            )
            (package_root / "SHA256SUMS.txt").write_text("", encoding="utf-8")

            package_path = temporary_root / f"{package_name}.zip"
            with zipfile.ZipFile(package_path, "w", zipfile.ZIP_DEFLATED) as archive:
                for path in sorted(package_root.rglob("*")):
                    if path.is_file():
                        archive.write(path, path.relative_to(temporary_root))
                for relative_path, payload in sorted(golden_entries.items()):
                    archive.writestr(f"{package_name}/{relative_path}", payload)
            return self.run_powershell(
                SMOKE_SCRIPT,
                "-PackagePath",
                str(package_path),
                "-SkipUiLaunch",
            )

    def stage_profile_bundles(self, package_root: Path) -> tuple[Path, ...]:
        source_index_path = ROOT / "profiles/built-in/package-trust-index.json"
        source_index = json.loads(source_index_path.read_text(encoding="utf-8"))
        index_path = package_root / "profiles/built-in/package-trust-index.json"
        index_path.parent.mkdir(parents=True, exist_ok=True)
        index_path.write_bytes(source_index_path.read_bytes())

        staged = [index_path]
        for trust_entry in source_index["bundles"]:
            bundle_directory = trust_entry["bundleDirectory"]
            source_bundle_root = ROOT / "profiles/built-in" / bundle_directory
            bundle_root = package_root / "profiles/built-in" / bundle_directory
            bundle_root.mkdir(parents=True)
            source_manifest_path = source_bundle_root / "profile-bundle.json"
            manifest = json.loads(source_manifest_path.read_text(encoding="utf-8"))
            manifest_path = bundle_root / "profile-bundle.json"
            manifest_path.write_bytes(source_manifest_path.read_bytes())
            staged.append(manifest_path)
            canonical = trust_entry["materialization"].get("canonicalFirmwareFamily")
            for entry in manifest["entries"]:
                relative_path = Path(entry["path"])
                if entry["path"] == "schemas/composition-profile-v2.schema.json":
                    source_path = (
                        ROOT
                        / "docs/contracts"
                        / trust_entry["materialization"]["compositionProfileSchemaFile"]
                    )
                elif entry["path"] == "schemas/firmware-family-v1.schema.json":
                    source_path = (
                        ROOT
                        / "docs/contracts"
                        / trust_entry["materialization"]["firmwareFamilySchemaFile"]
                    )
                elif canonical and entry["path"] == canonical["destination"]:
                    source_path = ROOT / "profiles/built-in" / canonical["source"]
                else:
                    source_path = source_bundle_root / relative_path
                destination = bundle_root / relative_path
                destination.parent.mkdir(parents=True, exist_ok=True)
                destination.write_bytes(source_path.read_bytes())
                staged.append(destination)
        return tuple(staged)

    def run_smoke_with_trust_index(
        self,
        payload: bytes,
    ) -> subprocess.CompletedProcess[str]:
        with tempfile.TemporaryDirectory(
            prefix="nvt-release-trust-index-test-"
        ) as temporary_directory:
            temporary_root = Path(temporary_directory)
            package_name = "NvtFwCombiner-v0.0.0-win-x64"
            package_root = temporary_root / package_name
            package_root.mkdir()
            for required_file in (
                "NvtFwCombiner.exe",
                "SHA256SUMS.txt",
                "README.txt",
                "LICENSE.txt",
                "licenses/Nvt.Core/LICENSE",
                "THIRD-PARTY-NOTICES.txt",
            ):
                required_path = package_root / required_file
                required_path.parent.mkdir(parents=True, exist_ok=True)
                required_path.write_bytes(b"release-policy fixture\n")

            manifest_entries: list[dict[str, object]] = []
            self.add_valid_capability_policy(package_root, manifest_entries)
            for relative_path in HISTORICAL_EXTERNAL_TOOL_PATHS:
                external_path = package_root / relative_path
                external_path.parent.mkdir(parents=True, exist_ok=True)
                external_path.write_bytes(b"external-tool policy fixture\n")
                manifest_entries.append(
                    self.manifest_entry(external_path, package_root, "externalTool")
                )

            index_path = package_root / "profiles/built-in/package-trust-index.json"
            index_path.parent.mkdir(parents=True, exist_ok=True)
            index_path.write_bytes(payload)
            manifest_entries.append(
                self.manifest_entry(index_path, package_root, "builtInProfile")
            )
            (package_root / "RELEASE-MANIFEST.json").write_text(
                json.dumps({"files": manifest_entries}),
                encoding="utf-8",
            )
            package_path = temporary_root / f"{package_name}.zip"
            with zipfile.ZipFile(
                package_path,
                "w",
                compression=zipfile.ZIP_DEFLATED,
            ) as archive:
                for path in sorted(package_root.rglob("*")):
                    if path.is_file():
                        archive.write(path, path.relative_to(temporary_root))

            return self.run_powershell(
                SMOKE_SCRIPT,
                "-PackagePath",
                str(package_path),
                "-SkipUiLaunch",
            )

    @staticmethod
    def manifest_entry(path: Path, package_root: Path, role: str) -> dict[str, object]:
        payload = path.read_bytes()
        return {
            "path": path.relative_to(package_root).as_posix(),
            "size": len(payload),
            "sha256": hashlib.sha256(payload).hexdigest(),
            "role": role,
        }

    def run_smoke_with_retired_support_policy(
        self,
        *,
        relative_path: Path = Path("docs/contracts/support-publication-policy-v1.json"),
        role: str = "publicationPolicy",
    ) -> subprocess.CompletedProcess[str]:
        with tempfile.TemporaryDirectory(
            prefix="nvt-release-support-policy-test-"
        ) as temporary_directory:
            temporary_root = Path(temporary_directory)
            package_name = "NvtFwCombiner-v0.0.0-win-x64"
            package_root = temporary_root / package_name
            package_root.mkdir()

            for required_file in (
                "NvtFwCombiner.exe",
                "external-tools/crc-worker/0.1.0/Nfc.CrcWorker.exe",
                "SHA256SUMS.txt",
                "README.txt",
                "LICENSE.txt",
                "licenses/Nvt.Core/LICENSE",
                "THIRD-PARTY-NOTICES.txt",
            ):
                required_path = package_root / required_file
                required_path.parent.mkdir(parents=True, exist_ok=True)
                required_path.write_bytes(b"release-policy fixture\n")

            manifest_entries: list[dict[str, object]] = []
            self.add_valid_capability_policy(package_root, manifest_entries)
            payload = b'{"retired":true}\n'
            policy_path = package_root / relative_path
            policy_path.parent.mkdir(parents=True, exist_ok=True)
            policy_path.write_bytes(payload)
            manifest_entries.append(
                {
                    "path": relative_path.as_posix(),
                    "size": len(payload),
                    "sha256": hashlib.sha256(payload).hexdigest(),
                    "role": role,
                }
            )

            (package_root / "RELEASE-MANIFEST.json").write_text(
                json.dumps({"files": manifest_entries}),
                encoding="utf-8",
            )
            package_path = temporary_root / f"{package_name}.zip"
            with zipfile.ZipFile(
                package_path, "w", compression=zipfile.ZIP_DEFLATED
            ) as archive:
                for path in sorted(package_root.rglob("*")):
                    if path.is_file():
                        archive.write(path, path.relative_to(temporary_root))

            return self.run_powershell(
                SMOKE_SCRIPT,
                "-PackagePath",
                str(package_path),
                "-SkipUiLaunch",
            )

    def run_smoke_with_capability_policy(
        self,
        *,
        include_policy: bool = True,
        relative_path: Path = CAPABILITY_POLICY_RELATIVE_PATH,
        role: str = CAPABILITY_POLICY_ROLE,
        payload: bytes | None = None,
        manifest_sha256: str | None = None,
    ) -> subprocess.CompletedProcess[str]:
        with tempfile.TemporaryDirectory(
            prefix="nvt-release-capability-policy-test-"
        ) as temporary_directory:
            temporary_root = Path(temporary_directory)
            package_name = "NvtFwCombiner-v0.0.0-win-x64"
            package_root = temporary_root / package_name
            package_root.mkdir()

            for required_file in (
                "NvtFwCombiner.exe",
                "external-tools/crc-worker/0.1.0/Nfc.CrcWorker.exe",
                "SHA256SUMS.txt",
                "README.txt",
                "LICENSE.txt",
                "licenses/Nvt.Core/LICENSE",
                "THIRD-PARTY-NOTICES.txt",
            ):
                required_path = package_root / required_file
                required_path.parent.mkdir(parents=True, exist_ok=True)
                required_path.write_bytes(b"release-policy fixture\n")

            manifest_entries: list[dict[str, object]] = []
            if include_policy:
                policy_payload = (
                    (ROOT / CAPABILITY_POLICY_RELATIVE_PATH).read_bytes()
                    if payload is None
                    else payload
                )
                policy_path = package_root / relative_path
                policy_path.parent.mkdir(parents=True, exist_ok=True)
                policy_path.write_bytes(policy_payload)
                manifest_entries.append(
                    {
                        "path": relative_path.as_posix(),
                        "size": len(policy_payload),
                        "sha256": manifest_sha256
                        or hashlib.sha256(policy_payload).hexdigest(),
                        "role": role,
                    }
                )

            (package_root / "RELEASE-MANIFEST.json").write_text(
                json.dumps({"files": manifest_entries}),
                encoding="utf-8",
            )
            package_path = temporary_root / f"{package_name}.zip"
            with zipfile.ZipFile(
                package_path, "w", compression=zipfile.ZIP_DEFLATED
            ) as archive:
                for path in sorted(package_root.rglob("*")):
                    if path.is_file():
                        archive.write(path, path.relative_to(temporary_root))

            return self.run_powershell(
                SMOKE_SCRIPT,
                "-PackagePath",
                str(package_path),
                "-SkipUiLaunch",
            )

    def add_valid_capability_policy(
        self,
        package_root: Path,
        manifest_entries: list[dict[str, object]],
    ) -> None:
        policy_payload = (ROOT / CAPABILITY_POLICY_RELATIVE_PATH).read_bytes()
        self.assertEqual(
            CAPABILITY_POLICY_SHA256,
            hashlib.sha256(policy_payload).hexdigest(),
        )
        policy_path = package_root / CAPABILITY_POLICY_RELATIVE_PATH
        policy_path.parent.mkdir(parents=True, exist_ok=True)
        policy_path.write_bytes(policy_payload)
        manifest_entries.append(
            {
                "path": CAPABILITY_POLICY_RELATIVE_PATH.as_posix(),
                "size": len(policy_payload),
                "sha256": CAPABILITY_POLICY_SHA256,
                "role": CAPABILITY_POLICY_ROLE,
            }
        )


if __name__ == "__main__":
    unittest.main()
