"""The ADR index checker reports drift without becoming an enforcement gate."""

from pathlib import Path

import pytest

from scripts import check_adr_index as checker


def write_adr(directory: Path, name: str, status: str, extra: str = "") -> None:
    (directory / name).write_text(
        f"# ADR {name[:4]}: Example decision\n\n{status}\n{extra}", encoding="utf-8"
    )


def row(name: str, status: str = "Accepted", successor: str = "—") -> str:
    return f"| {name[:4]} | [Example decision]({name}) | {status} | {successor} | governance |\n"


def write_index(directory: Path, current: str = "", archived: str = "") -> None:
    header = "| Number | Title | Status | Successor | Topic |\n| --- | --- | --- | --- | --- |\n"
    (directory / "INDEX.md").write_text(
        f"# ADR index\n\n## Current\n\n{header}{current}\n## Archived\n\n{header}{archived}",
        encoding="utf-8",
    )


def test_index_matches_every_adr_and_ignores_template_and_readme(tmp_path):
    write_adr(tmp_path, "0001-example.md", "- Status: Accepted for v0.9.12")
    write_adr(tmp_path, "0002-example.md", "Status: Proposed")
    write_adr(tmp_path, "0000-template.md", "- Status: Proposed")
    (tmp_path / "README.md").write_text("Lifecycle rules", encoding="utf-8")
    write_index(tmp_path, row("0001-example.md") + row("0002-example.md", "Proposed"))

    assert checker.check_index(tmp_path) == []


@pytest.mark.parametrize(
    ("source", "expected"),
    [
        ("Accepted for v0.9.12", "Accepted"),
        ("**Accepted** (owner, 2026-09-27)", "Accepted"),
        ("**Superseded by ADR 0080 item 17**.", "Superseded"),
        ("Superseded by [ADR 0080 (G1-B)](0080-example.md)", "Superseded"),
        ("Partially superseded by ADR 0014 for the Home Hex Editor UI", "Partially superseded"),
        ("Deprecated; migrate to ADR 0002", "Deprecated"),
        ("Historical (completed program)", "Historical"),
        ("Proposed", "Proposed"),
        ("Ignored", ""),
    ],
)
def test_normalizes_only_the_leading_lifecycle_state(source, expected):
    assert checker.normalize_status(source) == expected


def test_missing_index_row_is_a_warning(tmp_path):
    write_adr(tmp_path, "0001-example.md", "- Status: Accepted")
    write_index(tmp_path)

    assert checker.check_index(tmp_path) == [
        "0001-example.md: expected exactly one INDEX row, found 0"
    ]


def test_repeated_row_is_a_warning(tmp_path):
    write_adr(tmp_path, "0001-example.md", "- Status: Accepted")
    write_index(tmp_path, row("0001-example.md") * 2)

    assert checker.check_index(tmp_path) == [
        "0001-example.md: expected exactly one INDEX row, found 2"
    ]


def test_index_status_mismatch_is_a_warning(tmp_path):
    write_adr(tmp_path, "0001-example.md", "- Status: Accepted")
    write_index(tmp_path, row("0001-example.md", "Proposed"))

    assert checker.check_index(tmp_path) == [
        "0001-example.md: INDEX status 'Proposed' differs from ADR status 'Accepted'"
    ]


def test_duplicate_number_keeps_both_files_visible(tmp_path):
    write_adr(tmp_path, "0021-first.md", "Status: Accepted")
    write_adr(tmp_path, "0021-amendment.md", "Status: Accepted")
    write_index(tmp_path, row("0021-first.md") + row("0021-amendment.md"))

    assert checker.check_index(tmp_path) == [
        "Duplicate ADR number 0021: 0021-amendment.md, 0021-first.md"
    ]


@pytest.mark.parametrize("status", ["Superseded", "Partially superseded", "Deprecated"])
def test_retired_scope_without_successor_is_a_warning(tmp_path, status):
    write_adr(tmp_path, "0001-example.md", f"Status: {status}", "\nRelated: ADR 0002\n")
    write_index(
        tmp_path,
        current=row("0001-example.md", status) if status == "Partially superseded" else "",
        archived=row("0001-example.md", status) if status != "Partially superseded" else "",
    )

    assert checker.check_index(tmp_path) == [
        f"0001-example.md: {status} ADR names no successor",
        "0001-example.md: INDEX names no successor",
    ]


@pytest.mark.parametrize(
    "status_line",
    [
        "- Status: **Superseded by ADR 0002 item 17**.",
        "- Status: Superseded by [ADR 0002 (G1-B)](0002-example.md).",
        "Status: Superseded\nSuperseded by: ADR 0002",
        "- Status: Superseded by\n  [ADR 0002](0002-example.md)",
    ],
)
def test_successor_is_read_from_status_or_explicit_metadata(tmp_path, status_line):
    write_adr(tmp_path, "0001-example.md", status_line)
    write_adr(tmp_path, "0002-example.md", "Status: Accepted")
    write_index(tmp_path, row("0002-example.md"), row("0001-example.md", "Superseded", "0002"))

    assert checker.check_index(tmp_path) == []


def test_partially_superseded_stays_current_and_deprecated_is_archived(tmp_path):
    write_adr(tmp_path, "0001-example.md", "Status: Partially superseded by ADR 0003")
    write_adr(tmp_path, "0002-example.md", "Status: Deprecated; migrate to ADR 0003")
    write_adr(tmp_path, "0003-example.md", "Status: Accepted")
    write_index(
        tmp_path,
        row("0001-example.md", "Partially superseded", "0003") + row("0003-example.md"),
        row("0002-example.md", "Deprecated", "0003"),
    )

    assert checker.check_index(tmp_path) == []


def test_archived_record_in_current_is_a_warning(tmp_path):
    write_adr(tmp_path, "0001-example.md", "Status: Historical")
    write_index(tmp_path, row("0001-example.md", "Historical"))

    assert checker.check_index(tmp_path) == [
        "0001-example.md: expected Archived section, found 'Current'"
    ]


def test_later_amendment_status_does_not_replace_header_status(tmp_path):
    write_adr(
        tmp_path, "0001-example.md", "Status: Proposed", "\n## Amendment\n\nStatus: Accepted\n"
    )
    write_index(tmp_path, row("0001-example.md", "Proposed"))

    assert checker.check_index(tmp_path) == []


def test_unknown_file_number_and_successor_drift_are_warnings(tmp_path):
    write_adr(tmp_path, "0001-example.md", "Status: Superseded by ADR 0002")
    write_index(
        tmp_path,
        row("0009-absent.md"),
        row("0001-example.md", "Superseded", "0003").replace("| 0001 |", "| 0004 |"),
    )

    warnings = checker.check_index(tmp_path)
    assert len(warnings) == 3
    assert "unknown ADR file 0009-absent.md" in warnings[0]
    assert "INDEX number 0004 differs from filename number 0001" in warnings[1]
    assert "INDEX successor differs from ADR successor metadata" in warnings[2]


def test_malformed_row_warns_instead_of_crashing(tmp_path):
    write_adr(tmp_path, "0001-example.md", "Status: Accepted")
    write_index(tmp_path, "| 0001 |\n")

    warnings = checker.check_index(tmp_path)
    assert len(warnings) == 2
    assert "expected five columns" in warnings[0]
    assert "found 0" in warnings[1]


def test_missing_index_and_unknown_status_are_warnings(tmp_path):
    assert checker.check_index(tmp_path) == ["Missing INDEX.md"]
    write_adr(tmp_path, "0001-example.md", "Status: Ignored")
    write_index(tmp_path, archived=row("0001-example.md", "Ignored"))

    warnings = checker.check_index(tmp_path)
    assert any("missing or unrecognized lifecycle status" in warning for warning in warnings)


def test_warnings_always_exit_zero(tmp_path, monkeypatch, capsys):
    monkeypatch.setattr(checker, "ADR_DIRECTORY", tmp_path)
    write_adr(tmp_path, "0001-example.md", "Status: Accepted")
    write_index(tmp_path)

    assert checker.main() == 0
    output = capsys.readouterr().out
    assert "WARNING: 0001-example.md: expected exactly one INDEX row, found 0" in output
    assert "ADR index check: 1 warning(s)." in output


def test_unreadable_index_is_still_advisory(tmp_path, monkeypatch, capsys):
    monkeypatch.setattr(checker, "ADR_DIRECTORY", tmp_path)
    (tmp_path / "INDEX.md").write_bytes(b"\xff")

    assert checker.main() == 0
    assert "WARNING: Could not check ADR index:" in capsys.readouterr().out


def test_real_repository_run_reports_warning_count_without_enforcing_it(capsys):
    warnings = checker.check_index(checker.ADR_DIRECTORY)

    assert checker.main() == 0
    output = capsys.readouterr().out
    assert output.count("WARNING:") == len(warnings)
    assert f"ADR index check: {len(warnings)} warning(s)." in output
