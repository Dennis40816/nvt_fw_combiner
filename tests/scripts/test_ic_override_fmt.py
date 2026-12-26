"""Behavioral coverage for user-only H6 stamping and explicit base confirmation."""

from __future__ import annotations

import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys

import pytest

from scripts import ic_files

REPOSITORY = Path(__file__).resolve().parents[2]
SCRIPT = REPOSITORY / "scripts/ic_files.py"


def write_yaml(path: Path, value) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value) + "\n", encoding="utf-8")


def read_yaml(path: Path):
    return ic_files.YamlDocument(path.name, path.read_bytes()).root.plain()


def snapshot(root: Path) -> dict[str, bytes]:
    return {path.relative_to(root).as_posix(): path.read_bytes() for path in root.rglob("*") if path.is_file()}


def run_fmt(root: Path, *arguments: str):
    return subprocess.run([sys.executable, str(SCRIPT), "fmt", "--root", str(root), *arguments],
                          capture_output=True, text=True, encoding="utf-8", check=False)


def run_overrides(user: Path, builtin: Path, *arguments: str):
    return subprocess.run([sys.executable, str(SCRIPT), "fmt-overrides", "--root", str(user),
                           "--built-in-root", str(builtin), *arguments],
                          capture_output=True, text=True, encoding="utf-8", check=False)


@pytest.fixture
def folders(tmp_path: Path):
    builtin, user = tmp_path / "builtin", tmp_path / "user"
    shutil.copytree(REPOSITORY / "profiles/ic-files/schema", builtin / "schema")
    user.mkdir()
    write_yaml(builtin / "definitions/word.yaml",
               {"schema-version": 1, "definition": "word", "kind": "scalar", "decoder": "u8"})
    write_yaml(builtin / "parts/common.yaml", {"schema-version": 1, "part": "common", "fact-sets": [
        {"id": "shared", "regions": [{"id": "code", "space": "output-image", "start": "0x0", "end": "0x10", "access": "read-only"}],
         "fields": [{"id": "version", "definition": "word", "at": {"space": "output-image", "start": "0x0", "end": "0x1"}, "required": True}]}]})
    write_yaml(builtin / "ic/a.yaml", {"schema-version": 1, "ic": ["A"], "sizes": ["0x10"], "layouts": [
        {"id": "main", "size": "0x10", "banks": [], "regions": [], "fields": [], "inputs": [], "checks": [], "integrity": [],
         "include": [{"file": "parts/common.yaml", "fact-set": "shared", "region-refs": ["code"], "field-refs": ["version"]}]}],
        "rules": [{"id": "merge", "ic-refs": ["A"], "rule": "merge", "variants": [{"id": "default", "cases": [{"when": [], "use": "main"}]}],
                   "plan-bindings": [{"layout": "main", "plan": "merge", "naming-ref": "output"}]}]})
    write_yaml(builtin / "rules/merge.yaml", {"schema-version": 1, "rule": "merge", "ic-refs": ["A"],
        "naming": [{"id": "output", "template": "{ic}.bin", "locked": True, "tokens": []}],
        "plans": [{"id": "merge", "kind": "customized-merge", "uses-inputs": [], "initial": {"kind": "blank", "fill": "0x0"},
                   "settings": [], "user-mappings": [], "option-defaults": [], "pre": [], "steps": [], "post": []}]})
    override = {"schema-version": 1, "base": [{"ic": "A", "sha256": ""}], "entries": [
        {"ic": "A", "layout": "main", "region": "code", "property": "access", "value": "explicit", "reason": "local requirement"}]}
    write_yaml(user / "overrides/custom.yaml", override)
    result = run_fmt(builtin)
    assert result.returncode == 0, result.stderr
    return builtin, user


def test_fmt_writes_only_user_override_and_uses_existing_h3_wire_format(folders) -> None:
    builtin, user = folders
    before = snapshot(builtin)
    result = run_overrides(user, builtin)
    assert result.returncode == 0, result.stderr
    assert snapshot(builtin) == before
    assert sorted(snapshot(user)) == ["overrides/custom.yaml"]
    # Independent fixed dependency set: no traversal helper from the implementation.
    paths = ["definitions/word.yaml", "ic/a.yaml", "parts/common.yaml", "rules/merge.yaml"]
    wire = "".join(f"{path} {hashlib.sha256((builtin / path).read_bytes()).hexdigest()}\n" for path in paths) + "1\n"
    expected = hashlib.sha256(wire.encode("utf-8")).hexdigest()
    assert read_yaml(user / "overrides/custom.yaml")["base"] == [{"ic": "A", "sha256": expected}]
    assert run_overrides(user, builtin, "--check").returncode == 0


def test_check_reports_missing_generated_hash_without_writing(folders) -> None:
    builtin, user = folders
    before = snapshot(user)
    result = run_overrides(user, builtin, "--check")
    assert result.returncode == 1
    assert snapshot(user) == before


def test_base_drift_requires_explicit_confirmation(folders) -> None:
    builtin, user = folders
    assert run_overrides(user, builtin).returncode == 0
    before = snapshot(user)
    original_hash = read_yaml(user / "overrides/custom.yaml")["base"][0]["sha256"]
    definition = read_yaml(builtin / "definitions/word.yaml")
    definition["decoder"] = "u16le"
    write_yaml(builtin / "definitions/word.yaml", definition)
    assert run_fmt(builtin).returncode == 0
    refused = run_overrides(user, builtin)
    assert refused.returncode == 2
    assert "--confirm-base-changes" in refused.stderr
    assert "Traceback" not in refused.stderr
    assert snapshot(user) == before
    assert run_overrides(user, builtin, "--confirm-base-changes").returncode == 0
    assert read_yaml(user / "overrides/custom.yaml")["base"][0]["sha256"] != original_hash


@pytest.mark.parametrize("mutation", ["missing-reason", "blank-reason", "unknown-ic", "whole-region", "wildcard", "future-version", "two-targets"])
def test_invalid_override_never_publishes_a_generated_stamp(folders, mutation: str) -> None:
    builtin, user = folders
    path = user / "overrides/custom.yaml"
    document = read_yaml(path)
    entry = document["entries"][0]
    if mutation == "missing-reason":
        del entry["reason"]
    elif mutation == "blank-reason":
        entry["reason"] = " "
    elif mutation == "unknown-ic":
        document["base"][0]["ic"] = entry["ic"] = "missing"
    elif mutation == "whole-region":
        entry["value"] = {"start": "0x0", "end": "0x10"}
    elif mutation == "wildcard":
        entry["region"] = "*"
    elif mutation == "future-version":
        document["schema-version"] = 2
    else:
        entry["field"] = "version"
    write_yaml(path, document)
    before = snapshot(user)
    result = run_overrides(user, builtin)
    assert result.returncode == 2, result.stdout + result.stderr
    assert "Traceback" not in result.stderr
    assert snapshot(user) == before


def test_roots_cannot_be_nested_or_equal(folders) -> None:
    builtin, _ = folders
    before = snapshot(builtin)
    for root in (builtin, builtin / "schema", builtin.parent):
        result = run_overrides(root, builtin)
        assert result.returncode == 2
        assert "separate non-nested folders" in result.stderr
    assert snapshot(builtin) == before


def test_invalid_second_file_cannot_publish_first_file(folders) -> None:
    builtin, user = folders
    write_yaml(user / "overrides/invalid.yaml", {"schema-version": 99})
    before = snapshot(user)
    result = run_overrides(user, builtin)
    assert result.returncode == 2
    assert snapshot(user) == before


def test_duplicate_targets_across_files_are_refused(folders) -> None:
    builtin, user = folders
    shutil.copyfile(user / "overrides/custom.yaml", user / "overrides/duplicate.yaml")
    before = snapshot(user)
    result = run_overrides(user, builtin)
    assert result.returncode == 2
    assert snapshot(user) == before
