"""Require complete bank instance sets and deterministic relocation failures."""

from __future__ import annotations

import importlib.util
from pathlib import Path

import pytest


REPOSITORY = Path(__file__).resolve().parents[2]
IC_FILES = REPOSITORY / "profiles/ic-files"
FILE = "ic/nt51950.yaml"
LAYOUT = "nt51950-ab-merge-512k-ab-merge-banks"
CONTEXT = FILE + ":" + LAYOUT


@pytest.fixture
def checker(monkeypatch):
    monkeypatch.syspath_prepend(str(REPOSITORY / "scripts"))
    spec = importlib.util.spec_from_file_location(
        "check_ic_files", REPOSITORY / "scripts/check_ic_files.py"
    )
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


@pytest.mark.parametrize(("fault", "message"), [
    ("name", "Dangling addend region instance"),
    ("reversed", "Addend differs from the bank instance delta"),
    ("missing", "Transform has no addend source"),
    ("require-removed", "AB Merge plan must require an addend source"),
    ("require-false", "AB Merge plan must require an addend source"),
    ("addend", "Addend differs from the bank instance delta"),
    ("duplicate", "Duplicate bank region instance a-tp-placement"),
    ("bank-start", "Addend differs from the bank instance delta"),
])
def test_relocation_addend_matches_bank_instances(checker, fault, message) -> None:
    tree = checker.Tree(IC_FILES)
    plan = next(
        p for p in tree.rules["ab-merge.nt51950"]["plans"]
        if p["id"] == "ab-merge-for-" + LAYOUT
    )
    step = next(
        s for phase in ["pre", "steps", "post"] for s in plan[phase]
        if s["kind"] == "transform"
    )
    source = step["addend-source"]
    layout = next(x for x in tree.documents[FILE]["layouts"] if x["id"] == LAYOUT)
    match fault:
        case "name":
            source["target-region-instance"] = "absent-placement"
        case "reversed":
            source["source-region-instance"], source["target-region-instance"] = (
                source["target-region-instance"], source["source-region-instance"]
            )
        case "missing":
            del step["addend-source"]
        case "require-removed":
            del plan["require-addend-source"]
        case "require-false":
            plan["require-addend-source"] = False
        case "addend":
            step["addend"] += 1
        case "duplicate":
            layout["banks"][1]["region-instance"] = layout["banks"][0]["region-instance"]
        case "bank-start":
            layout["banks"][1]["start"] = "0x41000"
    suffix = "" if fault in {"require-removed", "require-false", "duplicate"} else ":" + step["id"]
    with pytest.raises(ValueError) as error:
        tree.validate_links()
    assert str(error.value) == message + ": " + CONTEXT + suffix


@pytest.mark.parametrize(("fault", "message"), [
    ("swapped", "Addend differs from the bank instance delta"),
    ("removed", "Dangling addend region instance"),
    ("typo", "Dangling addend region instance"),
])
def test_bank_region_instances_match_the_builtin_map(checker, fault, message) -> None:
    tree = checker.Tree(IC_FILES)
    banks = next(x for x in tree.documents[FILE]["layouts"] if x["id"] == LAYOUT)["banks"]
    if fault == "swapped":
        banks[0]["region-instance"], banks[1]["region-instance"] = (
            banks[1]["region-instance"], banks[0]["region-instance"]
        )
    elif fault == "removed":
        del banks[1]["region-instance"]
    else:
        banks[1]["region-instance"] = "absent-placement"
    with pytest.raises(ValueError) as error:
        tree.validate_links()
    assert str(error.value) == message + ": " + CONTEXT + ":relocate-tpb-diff-for-b-bank"
    with pytest.raises(ValueError) as error:
        checker.processor_stage_checks(tree)
    assert str(error.value) == "Bank region instances differ from built-in map: " + CONTEXT


@pytest.mark.parametrize("fault", ["instance-removed", "bank-removed", "start", "extra"])
def test_builtin_bank_set_cannot_lose_or_change_an_instance(checker, fault) -> None:
    tree = checker.Tree(IC_FILES)
    banks = tree.layout(FILE, LAYOUT)["banks"]
    if fault == "instance-removed":
        del banks[1]["region-instance"]
    elif fault == "bank-removed":
        banks.pop()
    elif fault == "start":
        banks[1]["start"] = "0x41000"
    else:
        banks.append({"id": "extra-bank", "start": "0x0"})
    with pytest.raises(ValueError) as error:
        checker.processor_stage_checks(tree)
    assert str(error.value) == "Bank region instances differ from built-in map: " + CONTEXT


@pytest.mark.parametrize("fault", ["extra", "start"])
def test_aliased_region_set_keeps_the_source_bank_instances(checker, fault) -> None:
    tree = checker.Tree(IC_FILES)
    file, layout = "ic/nt51929.yaml", "nt51919-ab-merge-512k-ab-merge-ic-count1"
    banks = tree.layout(file, layout)["banks"]
    if fault == "extra":
        banks.append({"id": "tpa-code", "start": "0x7000", "region-instance": "extra-placement"})
    else:
        banks[-1]["start"] = "0x7000"
    with pytest.raises(ValueError) as error:
        checker.processor_stage_checks(tree)
    assert str(error.value) == "Bank region instances differ from built-in map: " + file + ":" + layout


def test_map_without_instances_refuses_a_bank(checker) -> None:
    tree = checker.Tree(IC_FILES)
    file, layout = "ic/nt51929.yaml", "nt51919-standard-merge-256k"
    assert not tree.layout(file, layout)["banks"]
    tree.layout(file, layout)["banks"].append({"id": "x", "start": "0x0"})
    with pytest.raises(ValueError) as error:
        checker.processor_stage_checks(tree)
    assert str(error.value) == "Bank region instances differ from built-in map: " + file + ":" + layout


def test_bank_ids_are_valid_instance_identities_when_the_map_uses_them(checker) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout("ic/nt51929.yaml", "nt51919-ab-merge-512k-ab-merge-ic-count1")
    assert all("region-instance" not in bank for bank in layout["banks"])
    assert layout["banks"]
    checker.processor_stage_checks(tree)
