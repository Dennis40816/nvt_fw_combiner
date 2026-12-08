"""The nvt-testdata mirror must match the repository copy file for file."""

import json
from pathlib import Path

import pytest

from scripts import testdata_mirror_check as MODULE


PIN = {
    "schemaVersion": 1,
    "repository": "example-owner/example-data",
    "commit": "0123456789abcdef0123456789abcdef01234567",
    "root": "nfc",
}
PRIVATE_CASE = (
    "golden/canonical/NT51929/standard-merge/vendor-footer-256k/topology-unscoped/"
    "nt51929-standard-merge-footer-20261001"
)
PRIVATE_FIRMWARE_PATHS = (
    f"{PRIVATE_CASE}/inputs/nt51929-dp-input.bin",
    f"{PRIVATE_CASE}/inputs/nt51929-tp-input.bin",
    f"{PRIVATE_CASE}/expected/nt51929-expected-output.bin",
)


def write(path: Path, data: bytes) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)


@pytest.fixture
def trees(tmp_path_factory):
    """Create a synthetic repository copy and an equal mirror."""
    # Keep the full canonical firmware paths below the Windows path limit.
    tmp_path = tmp_path_factory.mktemp("trees")
    repository_root = tmp_path / "repository"
    repository = MODULE.repository_copy(repository_root)
    mirror = tmp_path / "mirror" / "nfc"
    for root in (repository, mirror):
        write(root / "README.md", b"synthetic\n")
        write(root / "golden" / "case" / "input.dat", bytes(range(16)))
    write(repository / MODULE.PIN_FILE, json.dumps(PIN).encode("utf-8"))
    return repository_root, repository, mirror


def run(monkeypatch, repository_root, mirror, capsys):
    monkeypatch.setenv("NFC_TESTDATA_ROOT", str(mirror))
    status = MODULE.check_mirror(repository_root)
    return status, capsys.readouterr()


def test_equal_trees_pass(monkeypatch, trees, capsys):
    repository_root, _, mirror = trees
    status, output = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 0
    assert "matches" in output.out
    assert "(2 files)" in output.out


def test_missing_file_fails(monkeypatch, trees, capsys):
    repository_root, _, mirror = trees
    (mirror / "README.md").unlink()
    status, output = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 1
    assert "missing: 1\n  README.md" in output.err


def test_extra_file_fails(monkeypatch, trees, capsys):
    repository_root, _, mirror = trees
    write(mirror / "golden" / "extra.dat", b"x")
    status, output = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 1
    assert "extra: 1\n  golden/extra.dat" in output.err


def test_changed_bytes_fail(monkeypatch, trees, capsys):
    repository_root, _, mirror = trees
    write(mirror / "golden" / "case" / "input.dat", bytes(range(1, 17)))
    status, output = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 1
    assert "changed: 1\n  golden/case/input.dat" in output.err


def test_report_is_bounded(monkeypatch, trees, capsys):
    repository_root, _, mirror = trees
    for index in range(MODULE.REPORT_LIMIT + 5):
        write(mirror / "extra" / f"{index:03}.dat", b"x")
    status, output = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 1
    assert f"extra: {MODULE.REPORT_LIMIT + 5}" in output.err
    assert "  ... 5 more" in output.err
    assert "extra/024.dat" not in output.err


def test_pin_file_is_excluded_on_both_sides(monkeypatch, trees, capsys):
    repository_root, _, mirror = trees
    status, _ = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 0
    write(mirror / MODULE.PIN_FILE, b"different pin")
    status, _ = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 0


def test_foreign_mirror_entries_are_skipped_on_the_mirror_side(monkeypatch, trees, capsys):
    repository_root, _, mirror = trees
    write(mirror / ".gitattributes", b"* -text -diff\n")
    write(mirror / "docs" / "references" / "note.md", b"older copy\n")
    write(mirror / "testdata" / "golden" / "case" / "input.dat", bytes(range(16)))
    status, output = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 0
    assert "(2 files)" in output.out


def test_foreign_mirror_entries_are_exact_root_names(monkeypatch, trees, capsys):
    repository_root, _, mirror = trees
    write(mirror / "golden" / "docs" / "note.md", b"x")
    write(mirror / "docs-old" / "note.md", b"x")
    write(mirror / "golden" / ".gitattributes", b"x")
    status, output = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 1
    assert "extra: 3" in output.err
    assert "docs-old/note.md" in output.err
    assert "golden/docs/note.md" in output.err
    assert "golden/.gitattributes" in output.err


def test_foreign_mirror_entries_do_not_hide_missing_or_changed_files(monkeypatch, trees, capsys):
    repository_root, _, mirror = trees
    write(mirror / "testdata" / "README.md", b"synthetic\n")
    (mirror / "README.md").unlink()
    write(mirror / "golden" / "case" / "input.dat", bytes(range(1, 17)))
    status, output = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 1
    assert "missing: 1\n  README.md" in output.err
    assert "changed: 1\n  golden/case/input.dat" in output.err


@pytest.mark.parametrize("name", [".gitattributes", "docs/note.md", "testdata/golden/input.dat"])
def test_repository_copy_may_not_use_a_foreign_entry_name(monkeypatch, trees, name):
    repository_root, repository, mirror = trees
    write(repository / name, b"x")
    write(mirror / name, b"x")
    monkeypatch.setenv("NFC_TESTDATA_ROOT", str(mirror))
    with pytest.raises(ValueError, match="reserved for a foreign mirror entry"):
        MODULE.check_mirror(repository_root)


def test_foreign_mirror_entries_are_documented():
    names = [str(path) for path, _ in MODULE.FOREIGN_MIRROR_ENTRIES]
    assert names == [".gitattributes", "docs", "testdata", "golden/canonical/NT51925"] + list(
        PRIVATE_FIRMWARE_PATHS
    )
    notes = dict((str(path), note) for path, note in MODULE.FOREIGN_MIRROR_ENTRIES)
    assert "Permanent" in notes[".gitattributes"]
    for name in ("docs", "testdata"):
        assert "after the nvt-testdata cleanup" in notes[name]
    assert "Permanent" in notes["golden/canonical/NT51925"]
    assert "owner decision 2026-11-28 item 9d" in notes["golden/canonical/NT51925"]
    assert [str(path) for path, _ in MODULE.FOREIGN_MIRROR_ENTRIES if len(path.parts) > 1] == [
        "golden/canonical/NT51925",
        *PRIVATE_FIRMWARE_PATHS,
    ]
    for name in PRIVATE_FIRMWARE_PATHS:
        assert notes[name] == (
            "Private owner firmware file, not approved for the public repository. "
            "Remove the entry when the file is approved and added to the repository copy. "
            "Commander decision 2026-12-08 18:12, owner approval pending."
        )


@pytest.mark.parametrize("name", PRIVATE_FIRMWARE_PATHS)
def test_private_firmware_file_is_accepted_only_in_the_mirror(monkeypatch, trees, capsys, name):
    repository_root, _, mirror = trees
    write(mirror / name, b"synthetic private firmware\n")
    status, output = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 0
    assert "(2 files)" in output.out
    assert not output.err


@pytest.mark.parametrize("name", PRIVATE_FIRMWARE_PATHS)
@pytest.mark.parametrize("location", ["same-folder", "sibling-case", "provenance"])
def test_private_firmware_exception_does_not_hide_neighboring_files(
    monkeypatch, trees, capsys, name, location
):
    repository_root, _, mirror = trees
    write(mirror / name, b"synthetic private firmware\n")
    if location == "same-folder":
        extra = Path(name).with_name("undeclared-input.bin").as_posix()
    elif location == "sibling-case":
        extra = name.replace(PRIVATE_CASE, f"{PRIVATE_CASE}-sibling", 1)
    else:
        extra = f"{PRIVATE_CASE}/provenance/case.json"
    write(mirror / extra, b"synthetic undeclared file\n")
    status, output = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 1
    assert output.err.splitlines() == [
        "The nvt-testdata mirror differs from the repository test data.",
        "extra: 1",
        f"  {extra}",
    ]


@pytest.mark.parametrize("name", PRIVATE_FIRMWARE_PATHS)
def test_changed_private_firmware_bytes_remain_excluded(monkeypatch, trees, capsys, name):
    repository_root, _, mirror = trees
    write(mirror / name, b"synthetic original\n")
    status, _ = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 0
    write(mirror / name, b"synthetic changed\n")
    status, output = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 0
    assert "(2 files)" in output.out
    assert not output.err


@pytest.mark.parametrize("name", PRIVATE_FIRMWARE_PATHS)
def test_private_firmware_path_is_reserved_in_repository_copy(monkeypatch, trees, name):
    repository_root, repository, mirror = trees
    write(repository / name, b"synthetic private firmware\n")
    monkeypatch.setenv("NFC_TESTDATA_ROOT", str(mirror))
    with pytest.raises(ValueError, match="reserved for a foreign mirror entry") as error:
        MODULE.check_mirror(repository_root)
    assert name in str(error.value)


def test_private_firmware_declarations_name_exact_files_without_wildcards():
    paths = [path for path, _ in MODULE.FOREIGN_MIRROR_ENTRIES if str(path) in PRIVATE_FIRMWARE_PATHS]
    assert len(paths) == 3
    for path in paths:
        assert path.suffix == ".bin"
        assert not any(character in str(path) for character in "*?[]")
        assert path.parent.as_posix() in (f"{PRIVATE_CASE}/inputs", f"{PRIVATE_CASE}/expected")
        assert not MODULE.in_trees(path.parent, MODULE.FOREIGN_MIRROR_PATHS)


@pytest.mark.parametrize("name", PRIVATE_FIRMWARE_PATHS)
@pytest.mark.parametrize("difference", ["case", "trailing"])
def test_private_firmware_exception_requires_exact_case_and_filename(
    monkeypatch, trees, capsys, name, difference
):
    repository_root, _, mirror = trees
    extra = Path(name).with_suffix(".BIN").as_posix() if difference == "case" else f"{name}.extra"
    write(mirror / extra, b"synthetic undeclared file\n")
    status, output = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 1
    assert output.err.splitlines() == [
        "The nvt-testdata mirror differs from the repository test data.",
        "extra: 1",
        f"  {extra}",
    ]


@pytest.mark.parametrize("name", PRIVATE_FIRMWARE_PATHS)
def test_private_firmware_declaration_does_not_hide_a_directory_of_the_same_name(
    monkeypatch, trees, capsys, name
):
    repository_root, _, mirror = trees
    extra = f"{name}/undeclared.dat"
    write(mirror / extra, b"synthetic undeclared file\n")
    status, output = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 1
    assert output.err.splitlines() == [
        "The nvt-testdata mirror differs from the repository test data.",
        "extra: 1",
        f"  {extra}",
    ]


def test_nt51925_cases_are_skipped_only_in_the_external_mirror(monkeypatch, trees, capsys):
    repository_root, _, mirror = trees
    write(mirror / "golden/canonical/NT51925/manifest.json", b"synthetic inventory\n")
    write(mirror / "golden/canonical/NT51925/standard-merge/case/inputs/input.dat", b"synthetic\n")
    status, output = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 0
    assert "(2 files)" in output.out


def test_nt51925_case_path_is_forbidden_in_the_repository_copy(monkeypatch, trees):
    repository_root, repository, mirror = trees
    name = "golden/canonical/NT51925/standard-merge/case/inputs/input.dat"
    write(repository / name, b"synthetic\n")
    write(mirror / name, b"synthetic\n")
    monkeypatch.setenv("NFC_TESTDATA_ROOT", str(mirror))
    with pytest.raises(ValueError, match="reserved for a foreign mirror entry"):
        MODULE.check_mirror(repository_root)


@pytest.mark.parametrize("name", ["NT519250", "NT51926", "nt51925"])
def test_nt51925_exception_does_not_hide_other_case_trees(monkeypatch, trees, capsys, name):
    repository_root, _, mirror = trees
    write(mirror / "golden/canonical" / name / "provenance/case.json", b"synthetic\n")
    status, output = run(monkeypatch, repository_root, mirror, capsys)
    assert status == 1
    assert f"extra: 1\n  golden/canonical/{name}/provenance/case.json" in output.err


def test_unset_root_fails_instead_of_comparing_the_copy(monkeypatch, trees):
    repository_root, _, _ = trees
    monkeypatch.delenv("NFC_TESTDATA_ROOT", raising=False)
    with pytest.raises(ValueError, match="NFC_TESTDATA_ROOT"):
        MODULE.check_mirror(repository_root)


@pytest.mark.parametrize("configured", ["", " ", "relative/example"])
def test_invalid_root_fails(monkeypatch, trees, configured):
    repository_root, _, _ = trees
    monkeypatch.setenv("NFC_TESTDATA_ROOT", configured)
    with pytest.raises(ValueError, match="NFC_TESTDATA_ROOT"):
        MODULE.check_mirror(repository_root)


def test_repository_copy_is_not_a_mirror(monkeypatch, trees):
    repository_root, repository, _ = trees
    monkeypatch.setenv("NFC_TESTDATA_ROOT", str(repository))
    with pytest.raises(ValueError, match="repository copy"):
        MODULE.check_mirror(repository_root)


def test_main_reports_errors_with_exit_one(monkeypatch, capsys):
    monkeypatch.delenv("NFC_TESTDATA_ROOT", raising=False)
    assert MODULE.main([]) == 1
    assert "NFC_TESTDATA_ROOT" in capsys.readouterr().err


def test_pin_outputs_are_validated(tmp_path, trees):
    repository_root, repository, _ = trees
    output = tmp_path / "github-output"
    MODULE.write_pin_outputs(output, repository_root)
    assert output.read_text(encoding="utf-8") == (
        f"repository={PIN['repository']}\ncommit={PIN['commit']}\nroot={PIN['root']}\n"
    )
    for key, value in (("commit", "abc123"), ("root", ".."), ("repository", "x"), ("schemaVersion", 2)):
        write(repository / MODULE.PIN_FILE, json.dumps({**PIN, key: value}).encode("utf-8"))
        with pytest.raises(ValueError, match="nvt-testdata.json"):
            MODULE.read_pin(repository_root)


def test_repository_pin_is_valid():
    pin = MODULE.read_pin()
    assert pin["repository"] == "Dennis40816/nvt-testdata"
    assert pin["root"] == "nfc"
