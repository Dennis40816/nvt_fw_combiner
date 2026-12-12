"""Report tracked product source size against the PR merge base (ADR 0093)."""

from __future__ import annotations

import argparse
import hashlib
import os
import re
import subprocess
import sys
from collections import defaultdict
from dataclasses import dataclass
from pathlib import Path

if __package__:
    from .authority_check import AuthorityError, Git
    from .ci_scope import event_revisions
    from .dup_ratchet import read_source_files
else:
    from authority_check import AuthorityError, Git
    from ci_scope import event_revisions
    from dup_ratchet import read_source_files


EXCLUDED_DIRECTORY_NAMES = frozenset(
    {
        ".git",
        ".pytest_cache",
        ".ruff_cache",
        ".venv",
        "__pycache__",
        "artifacts",
        "bin",
        "obj",
        "release",
    }
)
PYTHON_RUNTIME_EXCLUDED_DIRECTORIES = frozenset(
    {".mypy_cache", ".pytest_cache", ".ruff_cache", ".venv", "__pycache__", "venv"}
)
LARGE_TYPE_LINES = 2_000


@dataclass(frozen=True)
class TypeAggregate:
    name: str
    file_count: int
    nonblank_lines: int


@dataclass(frozen=True)
class CodeSizeSnapshot:
    base_nonblank: int | None
    production_files: int
    production_nonblank: int
    duplicate_json_groups: int
    duplicate_json_copies: int
    duplicate_json_nonblank: int
    type_aggregates: tuple[TypeAggregate, ...]
    runtime_production_files: int
    runtime_production_nonblank: int


def is_physical_source_file(
    path: Path,
    root: Path,
    suffixes: frozenset[str],
) -> bool:
    """Return whether a real source file belongs to the measured physical tree."""

    try:
        relative = path.resolve().relative_to(root.resolve())
    except ValueError:
        return False
    return (
        path.is_file()
        and path.suffix.casefold() in suffixes
        and not any(
            part.casefold() in EXCLUDED_DIRECTORY_NAMES for part in relative.parts[:-1]
        )
    )


def _nonblank_line_count(text: str) -> int:
    return sum(bool(line.strip()) for line in text.splitlines())


def _worker_runtime_files(root: Path) -> list[Path]:
    """Measure every owned Python source below the canonical worker package root."""

    search_root = root / "tools/crc-worker/src"
    if not search_root.is_dir():
        return []
    resolved_root = search_root.resolve()
    files: list[Path] = []
    for path in search_root.rglob("*"):
        try:
            relative = path.resolve().relative_to(resolved_root)
        except ValueError:
            continue
        if (
            path.is_file()
            and path.suffix.casefold() == ".py"
            and not any(
                part.casefold() in PYTHON_RUNTIME_EXCLUDED_DIRECTORIES
                for part in relative.parts[:-1]
            )
        ):
            files.append(path)
    return sorted(files)


# Mask comments and literals before recognizing declarations. Counting still
# uses the original whole file, including nonblank comments and literal lines.
CSHARP_NONCODE = re.compile(
    r'//[^\n]*|/\*.*?\*/|(?P<raw>"{3,}).*?(?P=raw)|'
    r'@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\'',
    re.DOTALL,
)
CSHARP_TOKEN = re.compile(r"@?[A-Za-z_]\w*|[{};.<>,():]")


def _delegate_name_index(tokens: list[str], declaration: int) -> int | None:
    """Skip the complete return type, including tuples inside generic types."""
    return_type = declaration + 1
    while return_type < len(tokens) and tokens[return_type] in {"ref", "readonly"}:
        return_type += 1
    angle = parentheses = 0
    for index in range(return_type, len(tokens)):
        token = tokens[index]
        if token in {";", "{", "}"}:
            return None
        if token == "(" and angle == 0 and parentheses == 0:
            name = index - 1
            if tokens[name] == ">":
                depth = 1
                name -= 1
                while name > declaration and depth:
                    depth += (tokens[name] == ">") - (tokens[name] == "<")
                    name -= 1
            if name > return_type and re.fullmatch(r"@?[A-Za-z_]\w*", tokens[name]):
                return name
        angle += (token == "<") - (token == ">")
        parentheses += (token == "(") - (token == ")")
    return None


def _declared_types(text: str) -> set[str]:
    """Read qualified declaration identities, including nested/generic types."""
    tokens = CSHARP_TOKEN.findall(CSHARP_NONCODE.sub(" ", text))
    names: set[str] = set()
    scopes: list[str | None] = []
    file_namespace = ""
    pending: str | None = None
    index = 0
    while index < len(tokens):
        token = tokens[index]
        if token == "namespace":
            end = index + 1
            while end < len(tokens) and tokens[end] not in ("{", ";"):
                end += 1
            name = "".join(tokens[index + 1:end]).replace("@", "")
            if end < len(tokens) and tokens[end] == ";":
                file_namespace = name
            else:
                scopes.append(name)
            index = end + 1
            continue
        if token in {"class", "struct", "record", "interface", "enum", "delegate"}:
            start = index + 1
            if token == "record" and start < len(tokens) and tokens[start] in {"class", "struct"}:
                start += 1
            if token == "delegate":
                start = _delegate_name_index(tokens, index)
                if start is None:
                    index += 1
                    continue
            if start < len(tokens) and re.fullmatch(r"@?[A-Za-z_]\w*", tokens[start]):
                end = start + 1
                name = tokens[start].lstrip("@")
                if end < len(tokens) and tokens[end] == "<":
                    depth, arity = 1, 1
                    end += 1
                    while end < len(tokens) and depth:
                        arity += tokens[end] == "," and depth == 1
                        depth += (tokens[end] == "<") - (tokens[end] == ">")
                        end += 1
                    name += f"`{arity}"
                # A constraint such as `where T : class` is not a declaration.
                if end < len(tokens) and tokens[end] in {"{", "(", ":", ";", "where"}:
                    qualified = ".".join(part for part in (file_namespace, *scopes, name) if part)
                    names.add(qualified)
                    pending = None if token == "delegate" else name
                    index = end
                    continue
        if token == "{":
            scopes.append(pending)
            pending = None
        elif token == "}":
            if scopes:
                scopes.pop()
        elif token == ";":
            pending = None
        index += 1
    return names


def _product_sources(root: Path, ref: str) -> list[tuple[str, str]]:
    return read_source_files(root, ref, lambda path: path.endswith((".cs", ".axaml")))


def measure_code_size(root: Path, base: str | None = None, head: str = "HEAD") -> CodeSizeSnapshot:
    """Count each tracked file once. Only the head needs type diagnostics."""
    base_total = None
    if base is not None:
        merge_base = Git(root).merge_base(base, head)
        base_total = sum(_nonblank_line_count(text) for _, text in _product_sources(root, merge_base))

    counts: dict[str, int] = {}
    declaring: dict[str, list[str]] = defaultdict(list)
    runtime = [
        _nonblank_line_count(path.read_text(encoding="utf-8-sig"))
        for path in _worker_runtime_files(root)
    ]
    for path, text in _product_sources(root, head):
        counts[path] = _nonblank_line_count(text)
        if path.endswith(".cs"):
            if not path.startswith("src/NvtFwCombiner.Presentation.Avalonia/"):
                runtime.append(counts[path])
            for name in _declared_types(text):
                declaring[name].append(path)
    by_hash: dict[bytes, list[Path]] = defaultdict(list)
    json_suffixes = frozenset({".json"})
    for directory in ("profiles", "docs/contracts"):
        for path in (root / directory).rglob("*"):
            if is_physical_source_file(path, root, json_suffixes) and not any(
                part.casefold() == "generated" for part in path.relative_to(root).parts[:-1]
            ):
                by_hash[hashlib.sha256(path.read_bytes()).digest()].append(path)
    duplicates = [paths for paths in by_hash.values() if len(paths) > 1]
    return CodeSizeSnapshot(
        base_nonblank=base_total,
        production_files=len(counts),
        production_nonblank=sum(counts.values()),
        duplicate_json_groups=len(duplicates),
        duplicate_json_copies=sum(len(paths) - 1 for paths in duplicates),
        duplicate_json_nonblank=sum(
            (len(paths) - 1) * _nonblank_line_count(paths[0].read_text(encoding="utf-8-sig"))
            for paths in duplicates
        ),
        type_aggregates=tuple(TypeAggregate(name, len(paths), sum(counts[path] for path in paths))
                              for name, paths in sorted(declaring.items())),
        runtime_production_files=len(runtime),
        runtime_production_nonblank=sum(runtime),
    )


def validate_code_size_policy(root: Path, base: str | None = None) -> list[str]:
    """Report the change for owner review. Only measurement failures block."""
    head = "HEAD"
    try:
        if base is None and os.environ.get("GITHUB_EVENT_NAME") == "pull_request":
            _, base, head = event_revisions(os.environ)
        snapshot = measure_code_size(root, base, head)
    except (AuthorityError, KeyError, OSError, ValueError, subprocess.CalledProcessError) as error:
        return [f"Cannot measure source size: {error}"]

    total = snapshot.production_nonblank
    if snapshot.base_nonblank is None:
        print(f"Source size: head {total} nonblank lines (no PR base)")
    else:
        net = total - snapshot.base_nonblank
        change = f"{net:+}" if net else "0"
        print(f"Source size: base {snapshot.base_nonblank}, head {total}, net {change}")
    print(
        f"Diagnostics: {snapshot.production_files} source files; runtime "
        f"{snapshot.runtime_production_files} files / {snapshot.runtime_production_nonblank} nonblank lines; "
        f"{len(snapshot.type_aggregates)} C# type aggregates; duplicate JSON "
        f"{snapshot.duplicate_json_groups} groups / {snapshot.duplicate_json_copies} copies / "
        f"{snapshot.duplicate_json_nonblank} nonblank lines."
    )
    for aggregate in snapshot.type_aggregates:
        if aggregate.nonblank_lines >= LARGE_TYPE_LINES:
            print(f"Large type: {aggregate.name} ({aggregate.nonblank_lines} nonblank lines)")
    return []


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", help="Target branch or commit to compare with HEAD")
    errors = validate_code_size_policy(Path(__file__).resolve().parents[1], parser.parse_args().base)
    for error in errors:
        print(error, file=sys.stderr)
    raise SystemExit(int(bool(errors)))
