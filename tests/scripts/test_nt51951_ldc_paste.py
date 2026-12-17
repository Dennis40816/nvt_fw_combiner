# Copyright (c) 2026. All rights reserved.
"""Check NT51951 LDC pastes against the owner's flash-map export and preservation owner."""

from __future__ import annotations

import copy
import csv
import hashlib
import importlib
from pathlib import Path

import pytest

from scripts.testdata_paths import resolve_testdata_root

ROOT = Path(__file__).resolve().parents[2]
CSV = resolve_testdata_root() / "ic-files" / "nt51951-ldc-map.csv"


@pytest.fixture
def checker(monkeypatch):
    monkeypatch.syspath_prepend(str(ROOT / "scripts"))
    return importlib.import_module("check_ic_files")


@pytest.mark.parametrize("count", [1, 2])
@pytest.mark.parametrize("capacity", ["512k", "1024k"])
def test_standard_ldc_windows_equal_primary_flash_map_union(checker, count, capacity):
    assert hashlib.sha256(CSV.read_bytes()).hexdigest() == "5e4d29d85e0cc69469c7d3c3ad0b3477a82da3eaf39e6b8436e8d847b8c19881"
    tree = checker.Tree(ROOT / "profiles/ic-files")
    layout = tree.layout("ic/nt51951.yaml", "nt51951-standard-merge-" + capacity)
    plan = next(plan for plan in tree.rules["standard-merge"]["plans"]
                if plan["id"] == "standard-merge-for-nt51951-with-ldc")
    regions = {region["id"]: region for region in layout["regions"]}
    facts = {"ldc-input": "present", "tp-ic-count": count}
    windows = [checker.integrity_checks.addressed(step["to"], regions)
               for step in plan["steps"] if step["kind"] == "copy"
               and step["from"]["space"] == "ldc-input"
               and checker.matches(step.get("when", []), facts)]
    actual = {address for space, start, end in windows for address in range(start, end)}
    with CSV.open(encoding="utf-8", newline="") as stream:
        # Standard pastes only the primary rows; the AB test below adds the backup rows.
        rows = [row for row in csv.DictReader(stream)
                if int(row["ic_count"]) == count and row["bank"] == "primary"]
    expected = {address for row in rows
                for address in range(int(row["start"], 16), int(row["end"], 16) + 1)}
    # Exact address-set equality: a window that drifts by one page fails here.
    assert actual == expected
    assert all(space == "output-image" for space, _, _ in windows)


@pytest.mark.parametrize("fault", ["valid", "missing-present", "preserved-byte"])
def test_optional_copy_preservation_extends_existing_owner(checker, fault):
    tree = checker.Tree(ROOT / "profiles/ic-files")
    binding = next(binding for binding in tree.documents["ic/nt51951.yaml"]["rules"]
                   if binding["id"] == "nt51951-standard-merge-dp-perspective@nt51951-standard-merge-512k")
    link = binding["plan-bindings"][0]
    layout = copy.deepcopy(tree.layout("ic/nt51951.yaml", link["layout"]))
    plan = copy.deepcopy(next(plan for plan in tree.rules["standard-merge"]["plans"] if plan["id"] == link["plan"]))
    declaration = copy.deepcopy(link["integrity"][0])
    if fault == "missing-present":
        plan["steps"][2]["when"] = plan["steps"][2]["when"][1:]
    if fault == "preserved-byte":
        declaration["read-locations"] = [{"space": "output-image", "start": "0x41000", "end": "0x41001"}]
    if fault == "valid":
        assert checker.integrity_checks.overlay_proof(layout, plan, declaration, "") == (["dp-input", "ldc-input", "tp-input"], [])
    else:
        with pytest.raises(ValueError, match="unproved writer"):
            checker.integrity_checks.overlay_proof(layout, plan, declaration, "")


def test_required_replace_copy_after_exclusive_step_is_unproved(checker):
    tree = checker.Tree(ROOT / "profiles/ic-files")
    binding = next(binding for binding in tree.documents["ic/nt51951.yaml"]["rules"]
                   if binding["id"] == "nt51951-standard-merge-dp-perspective@nt51951-standard-merge-256k")
    link = binding["plan-bindings"][0]
    layout = tree.layout("ic/nt51951.yaml", link["layout"])
    plans = {plan["id"]: plan for plan in tree.rules["standard-merge"]["plans"]}
    plan = copy.deepcopy(plans[link["plan"]])
    declaration = link["integrity"][0]
    checker.integrity_checks.overlay_proof(layout, plan, declaration, "")
    plan["steps"].append(plans["standard-merge-for-nt51950-standard-merge-256k"]["steps"][1])
    with pytest.raises(ValueError, match="unproved writer"):
        checker.integrity_checks.overlay_proof(layout, plan, declaration, "")


@pytest.mark.parametrize("count", [1, 2])
def test_ab_ldc_windows_equal_primary_and_backup_flash_map_union(checker, count):
    tree = checker.Tree(ROOT / "profiles/ic-files")
    layout = tree.layout("ic/nt51951.yaml", "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks")
    plan = next(plan for plan in tree.rules["ab-merge.nt51951"]["plans"]
                if plan["id"] == "ab-merge-for-nt51951-ab-merge-1024k-ab-merge-ic-count1-banks")
    regions = {region["id"]: region for region in layout["regions"]}
    facts = {"ldc-input": "present", "tp-ic-count": count}
    sources = [checker.integrity_checks.addressed(step["from"], regions)
               for step in plan["steps"] if step["kind"] == "copy"
               and step["from"]["space"] == "ldc-input"
               and checker.matches(step.get("when", []), facts)]
    windows = [checker.integrity_checks.addressed(step["to"], regions)
               for step in plan["steps"] if step["kind"] == "copy"
               and step["from"]["space"] == "ldc-input"
               and checker.matches(step.get("when", []), facts)]
    actual = {address for space, start, end in windows for address in range(start, end)}
    with CSV.open(encoding="utf-8", newline="") as stream:
        # Owner 2026-12-10 20:45: AB 1024k uses the W/i BK & W/i LDC columns (primary plus backup rows).
        rows = [row for row in csv.DictReader(stream) if int(row["ic_count"]) == count]
    expected = {address for row in rows
                for address in range(int(row["start"], 16), int(row["end"], 16) + 1)}
    assert actual == expected
    assert [(start, end) for _, start, end in sources] == [(start, end) for _, start, end in windows]
    assert all(space == "output-image" for space, _, _ in windows)
    # The TP-A window and the relocated TP-B window stay outside every LDC window.
    assert not actual & (set(range(0xA000, 0x37000)) | set(range(0x8A000, 0xB7000)))
