"""Report ADR index drift as warnings; this advisory check always exits zero."""

from __future__ import annotations

import re
from collections import defaultdict
from pathlib import Path


ADR_DIRECTORY = Path(__file__).resolve().parents[1] / "docs" / "adr"
LIFECYCLE_STATES = (
    "Accepted",
    "Proposed",
    "Partially superseded",
    "Superseded",
    "Deprecated",
    "Historical",
)
CURRENT_STATES = frozenset(LIFECYCLE_STATES[:3])
SUCCESSOR_STATES = frozenset({"Superseded", "Partially superseded", "Deprecated"})
STATUS_FIELD = re.compile(r"^\s*(?:-\s+)?Status:\s*(.+)$", re.MULTILINE)
SUCCESSOR_FIELD = re.compile(
    r"^(?:-\s+)?(?:Status|Superseded by|Successor|Migration target):"
    r"\s*(.*(?:\n[ \t]+[^\n]+)*)",
    re.MULTILINE,
)


def normalize_status(value: str) -> str:
    """Keep the leading lifecycle state, without Markdown emphasis or qualifiers."""
    plain = re.sub(r"[*_`]", "", value).strip()
    for state in LIFECYCLE_STATES:
        if re.match(re.escape(state) + r"\b", plain, re.IGNORECASE):
            return state
    return ""


def successor_numbers(text: str) -> set[str]:
    """Read successor ADR numbers from status or explicit successor metadata."""
    return {
        number
        for field in SUCCESSOR_FIELD.finditer(text)
        for number in re.findall(r"\bADR\s+(\d{4})\b", field[1], re.IGNORECASE)
    }


def check_index(adr_directory: Path) -> list[str]:
    """Compare each ADR file with its single row in the appropriate index section."""
    warnings: list[str] = []
    files = {
        path.name: path
        for path in sorted(adr_directory.glob("[0-9][0-9][0-9][0-9]-*.md"))
        if path.name != "0000-template.md"
    }
    numbers: dict[str, list[str]] = defaultdict(list)
    for name in files:
        numbers[name[:4]].append(name)
    for number, names in numbers.items():
        if len(names) > 1:
            warnings.append(f"Duplicate ADR number {number}: {', '.join(names)}")

    index_path = adr_directory / "INDEX.md"
    if not index_path.is_file():
        return [*warnings, "Missing INDEX.md"]

    rows: dict[str, list[tuple[str, str, str, str]]] = defaultdict(list)
    section = ""
    for line_number, line in enumerate(index_path.read_text(encoding="utf-8").splitlines(), 1):
        if line.startswith("## "):
            section = line[3:].strip()
        if not re.match(r"\|\s*\d{4}\s*\|", line):
            continue
        cells = [cell.strip() for cell in line.strip().strip("|").split("|")]
        if len(cells) != 5:
            warnings.append(f"INDEX.md:{line_number}: expected five columns and an ADR title link")
            continue
        link = re.search(r"\[[^]]+\]\(([^)]+)\)", cells[1])
        if link is None:
            warnings.append(f"INDEX.md:{line_number}: expected an ADR title link")
            continue
        name = link[1]
        if name not in files:
            warnings.append(f"INDEX.md:{line_number}: unknown ADR file {name}")
            continue
        rows[name].append((cells[0], cells[2], cells[3], section))

    for name, path in files.items():
        entries = rows[name]
        if len(entries) != 1:
            warnings.append(f"{name}: expected exactly one INDEX row, found {len(entries)}")
        text = path.read_text(encoding="utf-8")
        status_field = STATUS_FIELD.search(text)
        status = normalize_status(status_field[1]) if status_field else ""
        if not status:
            warnings.append(f"{name}: missing or unrecognized lifecycle status")
        successors = successor_numbers(text) if status in SUCCESSOR_STATES else set()
        if status in SUCCESSOR_STATES and not successors:
            warnings.append(f"{name}: {status} ADR names no successor")
        for number, indexed_status, successor, section in entries:
            if number != name[:4]:
                warnings.append(f"{name}: INDEX number {number} differs from filename number {name[:4]}")
            if indexed_status != status:
                warnings.append(f"{name}: INDEX status {indexed_status!r} differs from ADR status {status!r}")
            expected_section = "Current" if status in CURRENT_STATES else "Archived"
            if status and section != expected_section:
                warnings.append(f"{name}: expected {expected_section} section, found {section!r}")
            indexed_successors = set(re.findall(r"\b\d{4}\b", successor))
            if status in SUCCESSOR_STATES:
                if not indexed_successors:
                    warnings.append(f"{name}: INDEX names no successor")
                elif indexed_successors != successors:
                    warnings.append(f"{name}: INDEX successor differs from ADR successor metadata")
            elif successor != "—":
                warnings.append(f"{name}: INDEX successor must be — for {status or 'an unknown status'}")
    return warnings


def main() -> int:
    """Print every advisory warning, including an unreadable index, and exit zero."""
    try:
        warnings = check_index(ADR_DIRECTORY)
    except (OSError, UnicodeError) as error:
        warnings = [f"Could not check ADR index: {error}"]
    for warning in warnings:
        print(f"WARNING: {warning}")
    print(f"ADR index check: {len(warnings)} warning(s).")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
