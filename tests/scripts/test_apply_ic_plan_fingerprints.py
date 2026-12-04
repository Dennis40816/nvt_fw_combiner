# Copyright (c) 2026. All rights reserved.
"""The host applies generator rows without overwriting a frozen pin or accepting partial output."""

import copy
import json
from pathlib import Path

import pytest

from scripts import apply_ic_plan_fingerprints as apply
from scripts.ic_files import YamlDocument


BASE = Path(__file__).resolve().parents[2] / "profiles/ic-files"


@pytest.fixture
def rows():
    documents = [
        YamlDocument(path, path.read_bytes()).root.plain()
        for path in sorted((BASE / "catalog").glob("*.yaml"))
    ]
    # A serialization fixture only. No value is written to the repository or claimed as a V2 result.
    existing = next(
        selection["v2-plan-fingerprint"]
        for document in documents
        for route in document["routes"]
        for selection in route["selections"]
        if selection["v2-plan-fingerprint"]
    )
    return [
        {
            "RouteId": route["route-id"],
            "SelectionIndex": index,
            "File": selection["file"],
            "Binding": selection["binding"],
            "Layout": selection["layout"],
            "Plan": selection["plan"],
            "V2PlanFingerprint": selection["v2-plan-fingerprint"] or existing,
            "Status": "PASS",
            "Detail": "serialization fixture",
        }
        for document in documents
        for route in document["routes"]
        for index, selection in enumerate(route["selections"])
    ]


def log(rows):
    return "Test runner output\n" + "\n".join("  " + json.dumps(row) for row in rows)


def test_complete_rows_fill_only_empty_pins_and_use_formatter(rows, monkeypatch):
    writes = []
    formats = []
    monkeypatch.setattr(apply, "replace_all", writes.append)
    monkeypatch.setattr(
        apply,
        "format_tree",
        lambda *args, **kwargs: formats.append((args, kwargs)) or 0,
    )

    assert apply.apply_rows(log(rows), BASE) == 0

    assert len(writes) == 1
    assert len(formats) == 1
    for path, (before, after) in writes[0].items():
        original = YamlDocument(path, before).root.plain()
        updated = YamlDocument(path, after).root.plain()
        for row_before, row_after in zip(
            original["routes"], updated["routes"], strict=True
        ):
            for old, new in zip(
                row_before["selections"], row_after["selections"], strict=True
            ):
                if old["v2-plan-fingerprint"]:
                    assert old == new
                else:
                    assert new["v2-plan-fingerprint"]
                    assert {
                        key: value
                        for key, value in old.items()
                        if key != "v2-plan-fingerprint"
                    } == {
                        key: value
                        for key, value in new.items()
                        if key != "v2-plan-fingerprint"
                    }


@pytest.mark.parametrize(
    "change", ["partial", "duplicate", "identity", "blocked", "existing-pin"]
)
def test_bad_generator_output_writes_nothing(rows, monkeypatch, change):
    rows = copy.deepcopy(rows)
    if change == "partial":
        rows.pop()
    elif change == "duplicate":
        rows.append(copy.deepcopy(rows[0]))
    elif change == "identity":
        rows[0]["Binding"] = "different-binding"
    elif change == "blocked":
        rows[0]["Status"] = "BLOCKED"
    else:
        rows[0]["V2PlanFingerprint"] = next(
            row["V2PlanFingerprint"]
            for row in rows
            if row["V2PlanFingerprint"] != rows[0]["V2PlanFingerprint"]
        )
    writes = []
    monkeypatch.setattr(apply, "replace_all", writes.append)
    with pytest.raises(ValueError):
        apply.apply_rows(log(rows), BASE)
    assert writes == []
