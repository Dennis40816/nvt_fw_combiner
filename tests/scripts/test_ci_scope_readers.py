"""Repository path literals read by .NET cannot be classified as policy-only."""

from __future__ import annotations

import os
import re
from pathlib import Path

import pytest

from scripts.ci_scope import path_scope

ROOT = Path(__file__).resolve().parents[2]
SKIP_DIRECTORIES = {"bin", "obj", ".git", ".codex", ".claude", ".agents"}
PATH_ROOTS = {
    "src",
    "tests",
    "profiles",
    "testdata",
    "docs",
    "scripts",
    "tools",
    "eng",
    "external-tools",
    ".github",
}
ROOT_FILES = {
    "AGENTS.md",
    "SPEC.md",
    "CHANGELOG.md",
    "README.md",
    "VERSION",
    "global.json",
    "NuGet.config",
    "core-packages.json",
    ".gitmodules",
    ".editorconfig",
}
# Include regular, verbatim and raw strings; discard comments before finding paths.
# Raw strings can contain ordinary quotes (e.g. JSON), so also scan their body.
TOKENS = re.compile(
    r'//[^\n]*|/\*[\s\S]*?\*/|(?P<raw>"{3,})(?P<body>[\s\S]*?)(?P=raw)|@"(?:[^"]|"")*"|"(?:\\.|[^"\\])*"'
)


def reader_paths(source: str) -> set[str]:
    """Conservatively collect direct paths and comma-separated path components."""
    strings: list[tuple[int, int, str]] = []
    for token in TOKENS.finditer(source):
        text = token.group()
        if text.startswith(("//", "/*")):
            continue
        if token.group("raw"):
            strings.extend(
                (token.start(), token.end(), path)
                for path in reader_paths(token.group("body"))
            )
            text = token.group("body")
        elif text.startswith('@"'):
            text = text[2:-1].replace('""', '"')
        else:
            text = text[1:-1].replace('\\"', '"').replace("\\\\", "/")
        strings.append((token.start(), token.end(), text.replace("\\", "/")))
    found: set[str] = set()
    for index, (_, end, text) in enumerate(strings):
        if (
            text in ROOT_FILES
            or text.startswith("Directory.")
            or text.endswith(".slnx")
        ):
            found.add(text)
        if text.split("/", 1)[0] not in PATH_ROOTS:
            continue
        if text not in PATH_ROOTS and not text.endswith("/"):
            found.add(text)
        combined = text
        # Path.Combine(root, "docs", "contracts", fileName) has a dynamic tail:
        # the directory itself must be safe, not just today's literal filenames.
        for start, next_end, component in strings[index + 1 :]:
            if (
                not re.fullmatch(r"\s*,\s*", source[end:start])
                or not component
                or '"' in component
            ):
                break
            combined += "/" + component
            end = next_end
        found.add(combined.rstrip("/"))
        # A literal can name a directory with a dynamic filename added later.
        # Include a Python tail because tests/scripts/**/*.py can skip .NET.
        found.add(combined.rstrip("/") + "/__reader_input__")
        found.add(combined.rstrip("/") + "/__reader_input__.py")
    return found


@pytest.mark.parametrize(
    "source, expected",
    [
        ('ReadText("SPEC.md")', "SPEC.md"),
        ('ReadText("CHANGELOG.md")', "CHANGELOG.md"),
        ('ReadText("AGENTS.md")', "AGENTS.md"),
        ('ReadText("docs/architecture/example.md")', "docs/architecture/example.md"),
        (
            'Path.Combine(root, "docs", "contracts", "schema.json")',
            "docs/contracts/schema.json",
        ),
        ('Path.Combine(root, "docs", "contracts", fileName)', "docs/contracts"),
        (
            'Path.Combine(root, "tests", "scripts", fileName)',
            "tests/scripts/__reader_input__",
        ),
        (
            'RepositoryPaths.FromRepositoryRoot("scripts", "package.ps1")',
            "scripts/package.ps1",
        ),
        (r'ReadText(@"scripts\package.ps1")', "scripts/package.ps1"),
        ('ReadText("scripts\\\\package.ps1")', "scripts/package.ps1"),
        (
            'string path = """docs/references/input.json""";',
            "docs/references/input.json",
        ),
        ('string[] roots = ["docs"];', "docs/__reader_input__"),
        ('ReadText("tools/worker.py")', "tools/worker.py"),
        ('ReadText("eng/build.targets")', "eng/build.targets"),
        ('ReadText("external-tools/manifest.json")', "external-tools/manifest.json"),
    ],
)
def test_reader_guard_recognizes_direct_segmented_and_dynamic_paths(
    source: str, expected: str
) -> None:
    assert expected in reader_paths(source)


def test_reader_guard_does_not_treat_comments_as_readers() -> None:
    assert reader_paths('// "docs/example.md"\n/* "scripts/example.py" */') == set()


def test_reader_guard_rejects_a_new_dotnet_reader_of_a_policy_only_path() -> None:
    paths = reader_paths(
        'File.ReadAllText(RepositoryPaths.FromRepositoryRoot("tests", "scripts", "new-input.py"))'
    )
    assert "tests/scripts/new-input.py" in paths
    assert any(not path_scope(path)[0] for path in paths)


def test_reader_guard_rejects_a_dynamic_policy_only_reader() -> None:
    paths = reader_paths('Path.Combine(root, "tests", "scripts", fileName)')
    assert any(not path_scope(path)[0] for path in paths)


def test_repository_dotnet_readers_require_plain_dotnet_evidence() -> None:
    violations: list[str] = []
    scanned = 0
    for root in (ROOT / "src", ROOT / "tests"):
        for directory, children, files in os.walk(root):
            children[:] = [
                child for child in children if child.casefold() not in SKIP_DIRECTORIES
            ]
            for name in files:
                if not name.endswith(".cs"):
                    continue
                path = Path(directory) / name
                scanned += 1
                for relative in reader_paths(path.read_text(encoding="utf-8-sig")):
                    if not path_scope(relative)[0]:
                        violations.append(
                            f"{path.relative_to(ROOT).as_posix()}: {relative}"
                        )
                    if (
                        relative.startswith(("docs/", "scripts/"))
                        and not path_scope(relative)[1]
                    ):
                        violations.append(
                            f"{path.relative_to(ROOT).as_posix()}: mirror: {relative}"
                        )
    assert scanned > 0
    assert not violations, (
        "Missing .NET or mirror scope rules for repository readers:\n"
        + "\n".join(sorted(violations))
    )
