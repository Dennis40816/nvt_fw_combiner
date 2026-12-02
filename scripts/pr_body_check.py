"""Require the owner-search and duplication fields in the description of a pull request that changes src C#.

AGENTS.md and the pull request template already ask for these fields. Nothing checked them,
so a large change (#758) merged with the template text unfilled. This check reads the pull
request description from the GitHub event payload and fails when a src/**/*.cs change has
no filled fields. Outside a pull_request event it does nothing, so local runs stay quiet.

Required for a PR that changes src/**/*.cs:
- "Existing semantic owner:" filled in.
- "Disposition:" names exactly one of reuse, extend-owner, reject-duplicate.
- A "searched: <query> -> <result>" line (the arrow may be "->" or the Unicode arrow).
- "New copies added:" and "Copies removed:" filled in (write "none" when nothing applies).

A PR that changes no src/**/*.cs file (docs, scripts, tests, workflows) is skipped.
The workflow does not trigger on "edited", and a re-run reuses the old event payload. So a
description fix takes effect after a new commit is pushed, or after the PR is closed and reopened.
"""

from __future__ import annotations

import json
import os
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DISPOSITIONS = ("reuse", "extend-owner", "reject-duplicate")
COMMENT_PATTERN = re.compile(r"<!--.*?-->", re.DOTALL)
SEARCHED_PATTERN = re.compile(r"^[ \t]*(?:[-*][ \t]*)?searched:[ \t]*(?P<query>[^\n]+?)[ \t]*(?:->|→)[ \t]*(?P<result>[^\n]+?)[ \t]*$", re.IGNORECASE | re.MULTILINE)
PLACEHOLDER_PATTERN = re.compile(r"^<[^<>]*>$")


def is_src_csharp(path: str) -> bool:
    normalized = path.replace("\\", "/")
    return normalized.startswith("src/") and normalized.lower().endswith(".cs")


def field_value(body: str, name: str) -> str:
    """Return the text after "- <name>:" on its line, or an empty string."""
    pattern = re.compile(
        rf"^[ \t]*(?:[-*][ \t]*)?[*`_]*{re.escape(name)}[*`_]*[ \t]*:[ \t]*[*`_]*[ \t]*(?P<value>.*)$",
        re.IGNORECASE | re.MULTILINE,
    )
    match = pattern.search(body)
    return match.group("value").strip() if match else ""


def is_unfilled(value: str) -> bool:
    """True for an empty value, an unedited <placeholder>, or text with no letter or digit."""
    value = value.strip().strip("*`_ \t")
    return not value or PLACEHOLDER_PATTERN.match(value) is not None or not re.search(r"\w", value)


def check_body(body: str) -> list[str]:
    """Return the problems found in a pull request description."""
    text = COMMENT_PATTERN.sub("", (body or "").replace("\r\n", "\n").replace("\r", "\n"))
    problems: list[str] = []
    if is_unfilled(field_value(text, "Existing semantic owner, callers and typed contract")) and is_unfilled(
        field_value(text, "Existing semantic owner")
    ):
        problems.append('fill "Existing semantic owner, callers and typed contract:"')
    disposition = field_value(text, "Disposition").lower()
    named = [item for item in DISPOSITIONS if re.search(rf"(?<![\w-]){re.escape(item)}(?![\w-])", disposition)]
    if len(named) != 1:
        problems.append('set "Disposition:" to exactly one of reuse, extend-owner, reject-duplicate')
    searched = SEARCHED_PATTERN.search(text)
    if searched is None or is_unfilled(searched.group("query")) or is_unfilled(searched.group("result")):
        problems.append('add a line "searched: <query> -> <result>" with the real grep or search you ran')
    for name in ("New copies added", "Copies removed"):
        if is_unfilled(field_value(text, name)):
            problems.append(f'fill "{name}:" (write "none" when nothing applies)')
    return problems


def changed_paths(base_sha: str, head_sha: str) -> list[str]:
    output = subprocess.check_output(
        ["git", "diff", "--name-only", "--no-renames", "-z", f"{base_sha}...{head_sha}"], cwd=ROOT
    ).decode("utf-8")
    return [path for path in output.split("\0") if path]


def main() -> int:
    if os.environ.get("GITHUB_EVENT_NAME") != "pull_request":
        print("pr_body_check: not a pull_request event; skipped.")
        return 0
    try:
        event = json.loads(Path(os.environ["GITHUB_EVENT_PATH"]).read_text(encoding="utf-8"))
        pull_request = event["pull_request"]
        paths = changed_paths(pull_request["base"]["sha"], pull_request["head"]["sha"])
    except (KeyError, OSError, ValueError, subprocess.CalledProcessError) as error:
        print(f"pr_body_check FAILED: cannot read the pull request event or its changed files: {error!r}", file=sys.stderr)
        return 1
    touched = [path for path in paths if is_src_csharp(path)]
    if not touched:
        print("pr_body_check: no src/**/*.cs change; skipped.")
        return 0
    problems = check_body(pull_request.get("body") or "")
    if problems:
        print(f"pr_body_check FAILED: this PR changes {len(touched)} src C# file(s), so its description needs:", file=sys.stderr)
        for problem in problems:
            print(f"  - {problem}", file=sys.stderr)
        print("Edit the description, then push a commit or close and reopen the PR (a re-run reads the old text).", file=sys.stderr)
        return 1
    print(f"pr_body_check: description fields present for {len(touched)} src C# file(s).")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
