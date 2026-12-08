# Copyright (c) 2026. All rights reserved.
"""Applying complete generator output changes only pins and requires explicit stale-pin refresh."""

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
    ("change", "replace_stale"),
    [
        (change, replace_stale)
        for change in ("partial", "duplicate", "identity", "blocked")
        for replace_stale in (False, True)
    ] + [("existing-pin", False)],
)
def test_bad_generator_output_writes_nothing(rows, monkeypatch, change, replace_stale):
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
        apply.apply_rows(log(rows), BASE, replace_stale=replace_stale)
    assert writes == []


def test_explicit_refresh_replaces_stale_pins_without_other_yaml_changes(rows, monkeypatch):
    rows = copy.deepcopy(rows)
    rows[0]["V2PlanFingerprint"] = next(
        row["V2PlanFingerprint"]
        for row in rows
        if row["V2PlanFingerprint"] != rows[0]["V2PlanFingerprint"]
    )
    writes = []
    monkeypatch.setattr(apply, "replace_all", writes.append)
    monkeypatch.setattr(apply, "format_tree", lambda *args, **kwargs: 0)

    assert apply.apply_rows(log(rows), BASE, replace_stale=True) == 0

    assert len(writes) == 1
    observed = {}
    for path, (before, after) in writes[0].items():
        original = YamlDocument(path, before).root.plain()
        updated = YamlDocument(path, after).root.plain()
        for old_route, new_route in zip(original["routes"], updated["routes"], strict=True):
            for index, (old, new) in enumerate(zip(
                old_route["selections"], new_route["selections"], strict=True
            )):
                observed[old_route["route-id"], index] = new["v2-plan-fingerprint"]
                old["v2-plan-fingerprint"] = new["v2-plan-fingerprint"]
        assert original == updated
    assert observed[rows[0]["RouteId"], rows[0]["SelectionIndex"]] == rows[0]["V2PlanFingerprint"]


def test_explicit_refresh_refuses_non_pin_yaml_changes(rows, monkeypatch):
    render = YamlDocument.render

    def changed_render(document):
        return render(document).replace(b"routes:", b"# unexpected change\nroutes:", 1)

    writes = []
    monkeypatch.setattr(YamlDocument, "render", changed_render)
    monkeypatch.setattr(apply, "replace_all", writes.append)

    with pytest.raises(ValueError, match="Non-pin YAML change"):
        apply.apply_rows(log(rows), BASE, replace_stale=True)

    assert writes == []


def test_scoped_route_ignores_other_rows_and_preserves_their_pins(rows, monkeypatch):
    route_id = rows[0]["RouteId"]
    original = copy.deepcopy(rows)
    for row in rows:
        if row["RouteId"] != route_id:
            row["Status"] = "DIFF"
    writes = []
    monkeypatch.setattr(apply, "replace_all", writes.append)
    monkeypatch.setattr(apply, "format_tree", lambda *args, **kwargs: 0)

    assert apply.apply_rows(log(rows), BASE, route_id=route_id) == 0

    for path, (before, after) in writes[0].items():
        old = YamlDocument(path, before).root.plain()
        new = YamlDocument(path, after).root.plain()
        assert [r for r in old["routes"] if r["route-id"] != route_id] == [
            r for r in new["routes"] if r["route-id"] != route_id
        ]
    assert rows[0] == original[0]


@pytest.mark.parametrize("change", ["missing", "duplicate", "blocked", "unknown"])
def test_scoped_route_still_requires_complete_passing_rows(rows, monkeypatch, change):
    route_id = rows[0]["RouteId"]
    selected = [row for row in rows if row["RouteId"] == route_id]
    if change == "missing":
        rows.remove(selected[-1])
    elif change == "duplicate":
        rows.append(copy.deepcopy(selected[0]))
    elif change == "blocked":
        selected[0]["Status"] = "BLOCKED"
    else:
        route_id = "missing-route"
    writes = []
    monkeypatch.setattr(apply, "replace_all", writes.append)

    with pytest.raises(ValueError):
        apply.apply_rows(log(rows), BASE, route_id=route_id)

    assert writes == []
