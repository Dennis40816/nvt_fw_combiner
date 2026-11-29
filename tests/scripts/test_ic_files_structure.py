"""Exercise the imported structure C validator through its public command."""

from __future__ import annotations

import importlib.util
import json
from pathlib import Path
import shutil
import subprocess
import sys

import pytest


REPOSITORY = Path(__file__).resolve().parents[2]
SCRIPT = REPOSITORY / "scripts/check_ic_files.py"
IC_FILES = REPOSITORY / "profiles/ic-files"


@pytest.fixture
def checker(monkeypatch):
    monkeypatch.syspath_prepend(str(SCRIPT.parent))
    spec = importlib.util.spec_from_file_location("check_ic_files", SCRIPT)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def test_standard_merge_requires_an_explicit_integrity_treatment(checker) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout("ic/nt51951.yaml", "nt51951-standard-merge-256k")
    layout["integrity"] = [x for x in layout["integrity"] if x["id"] != "header-crc"]
    with pytest.raises(ValueError, match="Standard Merge requires an integrity treatment"):
        tree.validate_links()


def test_integrity_write_must_fit_its_declared_workspace(checker) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout("ic/nt51950.yaml", "nt51950-ab-merge-512k-ab-merge-banks")
    run = next(x["run"] for x in layout["integrity"] if x["id"] == "nt51950-ab-combiner")
    region = tree.invocations[run]["may-write"][0]["region"]
    next(x for x in layout["regions"] if x["id"] == region)["end"] = "0x80001"
    with pytest.raises(ValueError, match="Integrity write outside address space ab-combiner-work"):
        tree.validate_links()


def test_fallback_refuses_unsupported_keywords_even_in_unused_branches(checker) -> None:
    schema = {"oneOf": [{"const": 1}, {"type": "string", "maxLength": 2}]}
    with pytest.raises(ValueError, match="Unsupported schema keyword maxLength"):
        checker.fallback_schema_check(1, schema)


def test_general_merge_rejects_runs_absent_from_linked_profile(checker) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout("ic/nt51950.yaml", "logical-output")
    layout["integrity"].append({"id": "unexpected", "run": next(iter(tree.invocations))})
    with pytest.raises(ValueError, match="Integrity run absent from built-in processor stages"):
        checker.general_merge_checks(tree)


def test_standard_merge_refuses_none_even_with_an_unknown_record(checker) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout("ic/nt51951.yaml", "nt51951-standard-merge-256k")
    layout["integrity"].append({"id": "unsupported-integrity", "kind": "none"})
    with pytest.raises(ValueError, match="Standard Merge none lacks built-in evidence"):
        tree.validate_links()


@pytest.mark.parametrize("fault", ["extra", "missing", "invocation", "kind"])
def test_all_same_id_bindings_require_the_exact_builtin_stage_set(checker, fault) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout("ic/nt51950.yaml", "nt51950-ab-merge-512k-ab-merge-banks")
    item = next(x for x in layout["integrity"] if x["id"] == "nt51950-ab-combiner")
    if fault == "extra":
        layout["integrity"].append({"id": "unexpected", "run": item["run"]})
    elif fault == "missing":
        layout["integrity"].remove(item)
    else:
        tree.invocations[item["run"]][fault] = "unsupported"
    with pytest.raises(ValueError, match="Integrity runs differ from built-in processor stages"):
        checker.processor_stage_checks(tree)


def test_logical_output_has_unknown_header_crc_for_every_ic_file(checker) -> None:
    tree = checker.Tree(IC_FILES)
    reasons = set()
    for file in tree.ics.values():
        layout = tree.layout(file, "logical-output")
        item = next(x for x in layout["integrity"] if x["id"] == "header-crc")
        assert item["kind"] == "unknown"
        assert item["write-locations"] == []
        reasons.add(item["reason"])
    assert len(reasons) == 1


@pytest.mark.parametrize("chip", ["nt51919", "nt51929", "nt51932", "nt51950", "nt51951"])
def test_delivered_cascade_nf_blocks_match_the_builtin_catalog(checker, chip) -> None:
    tree = checker.Tree(IC_FILES)
    catalog = json.loads(
        (REPOSITORY / "profiles/built-in/ctrlram-postbuild-v2/catalog.json").read_text(encoding="utf-8")
    )
    profile = next(x for x in catalog["profiles"] if x["icId"].lower() == chip)
    command = next(x for x in profile["cascadeCommands"] if x["commandId"].endswith("-merge-crc"))
    expected = next(x for x in command["blocks"] if x["blockId"] == "nf")
    file = "ic/nt51929.yaml" if chip in {"nt51919", "nt51929", "nt51932"} else "ic/" + chip + ".yaml"
    checked = set()
    for raw in tree.documents[file]["layouts"]:
        layout = tree.layout(file, raw["id"])
        regions = {x["id"]: x for x in layout["regions"]}
        for item in layout["integrity"]:
            if "run" not in item:
                continue
            run = tree.invocations[item["run"]]
            for actual_command in run.get("commands", []):
                if actual_command["id"] != command["commandId"]:
                    continue
                block = next(x for x in actual_command["blocks"] if x["id"] == "nf")
                source = regions[block["from"]["region"]]
                target = regions[block["to"]["region"]]
                assert block["from"]["space"] == expected["stagedArtifactId"]
                assert int(source["start"], 16) == expected["sourceOffset"]
                assert int(source["end"], 16) - int(source["start"], 16) == expected["targetLength"]
                assert block["to"]["space"] == "output-image"
                assert (int(target["start"], 16), int(target["end"], 16)) == (
                    expected["targetStart"], expected["targetStart"] + expected["targetLength"]
                )
                checked.add(item["run"])
    assert len(checked) == (7 if chip in {"nt51919", "nt51929", "nt51932"} else 1)


def test_every_cascade_command_matches_catalog_nf_and_block_order(checker) -> None:
    tree = checker.Tree(IC_FILES)
    commands, instances, nf_blocks, layouts = checker.cascade_command_checks(tree)
    assert commands == 58
    assert instances == 96
    assert nf_blocks > 0
    assert layouts > 0


@pytest.mark.parametrize("fault", ["missing", "extra", "order", "source", "length", "target"])
def test_cascade_catalog_rejects_nf_drift(checker, fault) -> None:
    tree = checker.Tree(IC_FILES)
    command = next(
        command for run in tree.invocations.values() for command in run.get("commands", [])
        if command["id"] == "nt51929-cascade-merge-crc"
    )
    nf = next(block for block in command["blocks"] if block["id"] == "nf")
    message = "Cascade NF blocks differ from catalog"
    if fault == "missing":
        command["blocks"].remove(nf)
    elif fault == "extra":
        command["blocks"].append({**nf, "id": "extra-nf"})
    elif fault == "order":
        command["blocks"].remove(nf)
        command["blocks"].insert(0, nf)
        message = "Cascade block order differs from catalog"
    else:
        layout = tree.layout("ic/nt51929.yaml", "nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51929-ic-count2")
        region_id = nf["to" if fault == "target" else "from"]["region"]
        region = next(region for region in layout["regions"] if region["id"] == region_id)
        region["end" if fault == "length" else "start"] = "0x1"
        message = "Cascade NF geometry differs from catalog"
    with pytest.raises(ValueError, match=message):
        checker.cascade_command_checks(tree)


@pytest.mark.parametrize("error", [KeyError("unrelated"), ValueError("unrelated")])
def test_negative_controls_do_not_accept_unrelated_failures(checker, monkeypatch, error) -> None:
    tree = checker.Tree(IC_FILES)

    def fail(_):
        raise error

    monkeypatch.setattr(checker.Tree, "validate_links", fail)
    with pytest.raises((KeyError, ValueError), match="unrelated"):
        checker.rejection_cases(tree)


def test_converted_layouts_keep_only_authorized_integrity_records(checker) -> None:
    tree = checker.Tree(IC_FILES)
    for file in ["ic/nt51950.yaml", "ic/nt51926.yaml"]:
        for item in tree.documents[file]["layouts"]:
            layout = tree.layout(file, item["id"])
            records = {x["id"]: x for x in layout["integrity"]}
            if file.endswith("nt51950.yaml"):
                assert "ab-header-crc" not in records
                assert records["header-crc"]["kind"] == "unknown"
                if "-ab-" in item["id"]:
                    assert "nt51950-ab-combiner" in records
            else:
                assert not any(name.startswith("nt51926-ctrlram-replace-") for name in records)


def snapshot(root: Path) -> dict[str, tuple[bytes, int]]:
    return {
        path.relative_to(root).as_posix(): (path.read_bytes(), path.stat().st_mtime_ns)
        for path in root.rglob("*")
        if path.is_file()
    }


def run_checker(root: Path, *arguments: str) -> subprocess.CompletedProcess[str]:
    return subprocess.run(
        [sys.executable, "-B", str(SCRIPT), "--root", str(root), *arguments],
        capture_output=True,
        text=True,
        encoding="utf-8",
        check=False,
    )


@pytest.mark.parametrize("arguments", [(), ("--force-fallback",)])
def test_repository_ic_files_pass_both_engines_without_writes(
    arguments: tuple[str, ...],
) -> None:
    before = snapshot(IC_FILES)
    result = run_checker(IC_FILES, *arguments)
    assert result.returncode == 0, result.stdout + result.stderr
    assert "60 documents / 5 document types" in result.stdout
    assert "175 rule/layout pairs" in result.stdout
    assert "94 canonical routeId values once; 38 exact expected IDs" in result.stdout
    assert "PASS built-in processor stages: 86 bindings; 104 rule/layout pairs" in result.stdout
    assert "NOT COMPARED (no same-id built-in profile): 49 bindings" in result.stdout
    assert result.stdout.count("  NOT COMPARED:") == 49
    assert "PASS negative controls:" in result.stdout
    engine = (
        "jsonschema Draft 2020-12"
        if not arguments and importlib.util.find_spec("jsonschema") is not None
        else "fallback schema evaluator"
    )
    assert "Engine: " + engine in result.stdout
    assert snapshot(IC_FILES) == before


@pytest.mark.parametrize("arguments", [(), ("--force-fallback",)])
@pytest.mark.parametrize("fault", ["schema", "nested-schema", "reference"])
def test_invalid_imported_file_fails_without_writes(
    tmp_path: Path, arguments: tuple[str, ...], fault: str
) -> None:
    root = Path(shutil.copytree(IC_FILES, tmp_path / "ic-files"))
    if fault == "schema":
        path = root / "definitions/dpcmi.yaml"
        path.write_bytes(path.read_bytes() + b"unexpected: true\n")
        reason = "schema rejected"
    elif fault == "nested-schema":
        path = root / "definitions/nested/invalid.yml"
        path.parent.mkdir()
        path.write_text(
            'schema-version: 1\ndefinition: "extra"\nkind: 7\n', encoding="utf-8"
        )
        reason = "schema rejected"
    else:
        path = root / "ic/nt51917.yaml"
        body = path.read_text(encoding="utf-8")
        assert 'file: "parts/nt51917.facts.yaml"' in body
        path.write_text(
            body.replace('file: "parts/nt51917.facts.yaml"', 'file: "../missing.yaml"'),
            encoding="utf-8",
        )
        reason = "Dangling or escaping include"
    before = snapshot(root)
    result = run_checker(root, *arguments)
    assert result.returncode == 1, result.stdout + result.stderr
    assert reason in result.stderr
    assert snapshot(root) == before


def test_checker_and_formatter_work_in_an_isolated_clone_without_site_packages(
    tmp_path: Path,
) -> None:
    clone = tmp_path / "clone"
    for name in (
        "check_ic_files.py",
        "ic_files.py",
        "ic_files_refs.json",
        "ic_files_structure_refs.json",
        "ic_files_routes.json",
    ):
        destination = clone / "scripts" / name
        destination.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(REPOSITORY / "scripts" / name, destination)
    shutil.copytree(IC_FILES, clone / "profiles/ic-files")
    refs = json.loads(
        (clone / "scripts/ic_files_structure_refs.json").read_text(encoding="utf-8")
    )
    for relative in (
        "docs/contracts/canonical-capability-policy-v1.json",
        "docs/references/g0-output-baseline/recipes.json",
        "profiles/built-in/ctrlram-postbuild-v2/catalog.json",
        *refs["generalMergeProfiles"].values(),
        *(path.relative_to(REPOSITORY).as_posix()
          for path in (REPOSITORY / "profiles/built-in").glob("*/profiles/*.json")),
    ):
        destination = clone / relative
        destination.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(REPOSITORY / relative, destination)
    before = snapshot(clone)
    for command in (
        ["scripts/check_ic_files.py", "--root", "profiles/ic-files"],
        ["scripts/ic_files.py", "fmt", "--root", "profiles/ic-files", "--check"],
    ):
        result = subprocess.run(
            [sys.executable, "-S", "-B", *command],
            cwd=clone,
            capture_output=True,
            text=True,
            encoding="utf-8",
            check=False,
        )
        assert result.returncode == 0, result.stdout + result.stderr
    assert snapshot(clone) == before
