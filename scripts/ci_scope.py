"""Select PR CI work from one ordered, fail-closed path table."""

from __future__ import annotations

import argparse
import hashlib
import json
import os
from collections.abc import Iterable, Mapping
from pathlib import Path

if __package__:
    from .authority_check import Change, Git, compile_pattern
else:
    from authority_check import Change, Git, compile_pattern

ROOT = Path(__file__).resolve().parents[1]
ALL = (True, True, True)
PLAIN = (True, False, True)
POLICY = (False, False, True)
KEYS = ("dotnet", "mirror", "python")

# First match wins; narrower exceptions precede directory rules. Keep Python
# repository policy enabled for every path until a separate policy is approved.
# Like the closed CI shard tables in verify.py, this executable table is local
# to its sole consumer, rather than a separately versioned public contract.
RULES = (
    (("tests/scripts/fixtures/**",), PLAIN),
    (("tests/scripts/**/*.py",), POLICY),
    (
        (
            "src/**",
            "tests/**",
            "profiles/**",
            "testdata",
            "testdata/**",
            ".gitmodules",
            "Directory.*",
            "global.json",
            "NuGet.config",
            "*.slnx",
            "core-packages.json",
            "eng/**",
            "external-tools/**",
            "tools/**",
        ),
        ALL,
    ),
    (
        (
            ".github/workflows/ci.yml",
            ".github/actions/**",
            "scripts/ci_scope.py",
            "scripts/authority_check.py",
            "scripts/verify.py",
            "scripts/install-dotnet.*",
            "scripts/testdata_mirror_check.py",
        ),
        ALL,
    ),
    # Both .NET routes run the same tests: Architecture scans docs Markdown,
    # CatalogProbeCopy copies scripts, contracts and user-scripts, and Golden
    # tests read reference metadata. Keep both roots safe for all those readers.
    (("docs/**", "scripts/**"), ALL),
    (("SPEC.md", "CHANGELOG.md", "README.md", "AGENTS.md"), PLAIN),
    ((".github/workflows/**",), POLICY),
)
COMPILED_RULES = tuple(
    (tuple(compile_pattern(pattern) for pattern in patterns), scope)
    for patterns, scope in RULES
)
# Owner decision C (2026-12-10): until NFC 1.3.0 is released (planned 2026-12-18), a
# pull request runs the mirror for pinned data and mirror checks, including
# the NT51925 private Golden tests and recipes. Pushes still run it every time.
# Restore per-PR mirror coverage after that release by setting this to True.
MIRROR_ON_PULL_REQUESTS = False
MIRROR_PULL_REQUEST_PATHS = tuple(
    compile_pattern(pattern)
    for pattern in (
        "testdata",
        "testdata/**",
        ".gitmodules",
        "scripts/testdata_mirror_check.py",
        ".github/actions/checkout-testdata/**",
        "docs/references/g0-output-baseline/recipes.json",
        "tests/NvtFwCombiner.Bootstrap.Tests/Nt51925CanonicalGoldenTests.cs",
        "tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleOutputBytesTests*.cs",
    )
)


# The pin names the nvt-testdata commit that must mirror the repository copy
# (scripts/testdata_mirror_check.py, PIN_FILE). The mirror compares every other
# file below testdata/, so a PR that changes one of them must also move the pin.
TESTDATA_PREFIX = "testdata/"
TESTDATA_PIN = "testdata/nvt-testdata.json"
PIN_REPORT_LIMIT = 5


def require_testdata_pin(changes: Iterable[Change]) -> None:
    """Fail a PR that changes repository test data without bumping the mirror pin."""
    changed: set[str] = set()
    for change in changes:
        # A copy leaves its source unchanged; every other status changes all its paths.
        paths = change.paths[1:] if change.status == "C" else change.paths
        changed.update(paths)
    if TESTDATA_PIN in changed:
        return
    data = sorted(path for path in changed if path.startswith(TESTDATA_PREFIX))
    if data:
        shown = ", ".join(data[:PIN_REPORT_LIMIT])
        more = len(data) - PIN_REPORT_LIMIT
        raise RuntimeError(
            f"This pull request changes repository test data but not {TESTDATA_PIN}: "
            f"{shown}{f' and {more} more' if more > 0 else ''}. Update the nvt-testdata "
            "mirror and bump the pin in this pull request; see CONTRIBUTING.md, "
            "'Changing repository test data'."
        )


def path_scope(path: str) -> tuple[bool, bool, bool]:
    """Unknown or non-canonical Git paths require all work."""
    if "\\" in path or any(part in {"", ".", ".."} for part in path.split("/")):
        return ALL
    for patterns, scope in COMPILED_RULES:
        if any(pattern.fullmatch(path) for pattern in patterns):
            return scope
    return ALL


def classify_paths(paths: Iterable[str], event: str) -> dict[str, bool]:
    """Only PRs can skip work; combine every changed path, including old names."""
    changed = tuple(paths)
    selected = tuple(path_scope(path) for path in changed)
    values = (
        ALL
        if event != "pull_request" or not selected
        else tuple(
            any(scope[index] for scope in selected) for index in range(len(KEYS))
        )
    )
    result: dict[str, bool] = dict(zip(KEYS, values, strict=True))
    if event == "pull_request" and not MIRROR_ON_PULL_REQUESTS:
        # Narrow the table's mirror decision; never add mirror work it did not ask for.
        result["mirror"] = result["mirror"] and any(
            pattern.fullmatch(path)
            for path in changed
            for pattern in MIRROR_PULL_REQUEST_PATHS
        )
    return result


def event_revisions(environment: Mapping[str, str]) -> tuple[str, str, str]:
    """Read source identities from the runner event, never from the scope artifact."""
    event = environment["GITHUB_EVENT_NAME"]
    if event == "pull_request":
        payload = json.loads(
            Path(environment["GITHUB_EVENT_PATH"]).read_text(encoding="utf-8")
        )
        return (
            event,
            payload["pull_request"]["base"]["sha"],
            payload["pull_request"]["head"]["sha"],
        )
    head = environment["GITHUB_SHA"]
    return event, head, head


def calculate_scope(root: Path, event: str, base: str, head: str) -> dict[str, object]:
    """Bind classification to exact commits and a raw diff with full blob identities."""
    git = Git(root)
    # Resolve and compare, rather than accepting options or abbreviated revisions.
    base_sha = git.commit(base)
    head_sha = git.commit(head)
    if (base, head) != (base_sha, head_sha) or git.commit("HEAD") != head_sha:
        raise RuntimeError(
            "CI scope requires exact event SHAs and the checked-out head"
        )
    merge_base = git.merge_base(base_sha, head_sha)
    changes = git.changes(merge_base, head_sha) if event == "pull_request" else ()
    require_testdata_pin(changes)
    diff = git.run(
        "diff",
        "--raw",
        "-z",
        "--no-abbrev",
        "--no-renames",
        "--no-ext-diff",
        "--no-textconv",
        "--ignore-submodules=none",
        merge_base,
        head_sha,
        "--",
    )
    return {
        "event": event,
        "baseSha": base_sha,
        "headSha": head_sha,
        "diffDigest": hashlib.sha256(diff).hexdigest(),
        **classify_paths((path for change in changes for path in change.paths), event),
    }


def validated_scope(
    path: Path, root: Path, environment: Mapping[str, str]
) -> dict[str, object]:
    """Recompute the complete result; stale, forged or extra fields fail closed."""
    actual = json.loads(path.read_text(encoding="utf-8"))
    expected = calculate_scope(root, *event_revisions(environment))
    if json.dumps(actual, sort_keys=True) != json.dumps(expected, sort_keys=True):
        raise RuntimeError(
            "CI scope does not match the event head SHA, diff digest and rules"
        )
    return expected


def require_python_scope(scope: dict[str, object], result: str) -> None:
    """Python policy is required by every current table rule."""
    if scope["python"] is not True or result != "success":
        raise RuntimeError(
            f"Repository-script verification did not complete successfully: {result}"
        )


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--verify-python-result")
    args = parser.parse_args()
    if args.verify_python_result is not None:
        if os.environ.get("NFC_CI_SCOPE_RESULT") != "success":
            raise RuntimeError("CI scope job did not succeed")
        scope = validated_scope(args.output, ROOT, os.environ)
        require_python_scope(scope, args.verify_python_result)
    else:
        scope = calculate_scope(ROOT, *event_revisions(os.environ))
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(json.dumps(scope, indent=2) + "\n", encoding="utf-8")
        if output := os.environ.get("GITHUB_OUTPUT"):
            with open(output, "a", encoding="utf-8", newline="\n") as stream:
                for key in KEYS:
                    stream.write(f"{key}={str(scope[key]).lower()}\n")
    print(json.dumps(scope, sort_keys=True))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
