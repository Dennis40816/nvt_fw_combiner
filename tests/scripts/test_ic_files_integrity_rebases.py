# Copyright (c) 2026. All rights reserved.
"""AB reference rebases must match the existing V2 declarations exactly."""

from __future__ import annotations

import copy

import pytest
from jsonschema import Draft202012Validator

from test_ic_files_integrity import (
    route_baseline as route_baseline,
    route_checker as route_checker,
)


def bank_routes(tree):
    for file, document in tree.documents.items():
        if not file.startswith("ic/"):
            continue
        for binding in document["rules"]:
            for link in binding["plan-bindings"]:
                layout = tree.layout(file, link["layout"])
                if layout.get("bank-processing"):
                    yield file, binding, link, layout


@pytest.mark.parametrize("engine", ["jsonschema", "fallback"])
def test_extra_rebase_passes_schema_but_must_fail_tree_validation(
    route_checker, route_baseline, engine
):
    tree = copy.deepcopy(route_baseline)
    file = "ic/nt51929.yaml"
    identity = "nt51929-ab-merge-512k-ab-replace-ic-count1"
    raw = next(
        layout for layout in tree.documents[file]["layouts"] if layout["id"] == identity
    )
    raw["bank-processing"][1]["address-rebases"].append(
        {
            "stored-at": {
                "space": "output-image",
                "start": "0x40000",
                "end": "0x40004",
            },
            "image-base": "0x40000",
            "local-base": "0x0",
            "restore": True,
        }
    )
    schema = route_checker.read(route_checker.HERE / "schema/ic.schema.json")
    if engine == "fallback":
        route_checker.fallback_schema_check(tree.documents[file], schema)
    else:
        Draft202012Validator(schema).validate(tree.documents[file])
    tree.layout_cache.clear()
    with pytest.raises(
        ValueError, match="AB address rebases differ from built-in plan"
    ):
        tree.validate_links()


def test_every_declared_rebase_layout_has_a_passing_proof(
    route_checker, route_baseline
):
    covered = set()
    ics = set()
    for file, binding, link, layout in bank_routes(route_baseline):
        route_checker.integrity_checks.effective_layout(
            route_checker, route_baseline, file, binding, link
        )
        covered.add((file, layout["id"]))
        ics.update(binding["ic-refs"])
    declared = {
        (file, raw["id"])
        for file, document in route_baseline.documents.items()
        if file.startswith("ic/")
        for raw in document["layouts"]
        if any(bank.get("address-rebases") for bank in raw.get("bank-processing", []))
    }
    assert covered == declared
    assert {"NT51919", "NT51929", "NT51932", "NT51950", "NT51951"} <= ics


@pytest.mark.parametrize(
    "mutation",
    [
        "extra",
        "image-base",
        "local-base",
        "missing",
        "stored-at",
        "restore",
        "duplicate",
        "space",
        "width",
        "a-bank",
    ],
)
@pytest.mark.parametrize("index", [0, 1, 2])
def test_every_bank_route_refuses_changed_rebases(
    route_checker, route_baseline, mutation, index
):
    tree = copy.deepcopy(route_baseline)
    for file, binding, link, layout in bank_routes(tree):
        original = copy.deepcopy(layout["bank-processing"])
        a, b = layout["bank-processing"]
        rebases = b["address-rebases"]
        rebase = rebases[index]
        if mutation == "extra":
            bank = next(
                region for region in layout["regions"] if region["id"] == "b-bank"
            )
            extra = copy.deepcopy(rebase)
            extra["stored-at"] = {
                "space": "output-image",
                "start": bank["start"],
                "end": hex(int(bank["start"], 16) + 4),
            }
            rebases.append(extra)
        elif mutation in {"image-base", "local-base"}:
            rebase[mutation] = hex(int(rebase[mutation], 16) + 4)
        elif mutation == "missing":
            rebases.pop(index)
        elif mutation == "stored-at":
            rebase["stored-at"] = {
                "space": "output-image",
                "start": hex(int(rebase["stored-at"]["start"], 16) + 0x100),
                "end": hex(int(rebase["stored-at"]["end"], 16) + 0x100),
            }
        elif mutation == "restore":
            rebase["restore"] = not rebase["restore"]
        elif mutation == "duplicate":
            rebases.append(copy.deepcopy(rebase))
        elif mutation == "space":
            rebase["stored-at"]["space"] = "reference-base"
        elif mutation == "width":
            rebase["stored-at"]["end"] = hex(int(rebase["stored-at"]["end"], 16) + 1)
        else:
            a["address-rebases"].append(copy.deepcopy(rebase))
        with pytest.raises(
            ValueError, match="AB address rebases differ from built-in plan"
        ):
            route_checker.integrity_checks.effective_layout(
                route_checker, tree, file, binding, link
            )
        layout["bank-processing"] = original


def test_rebase_locations_are_read_from_v2_views(
    route_checker, route_baseline, monkeypatch
):
    tree = copy.deepcopy(route_baseline)
    file = "ic/nt51929.yaml"
    binding = next(
        b
        for b in tree.documents[file]["rules"]
        if b["id"] == "ab-replace@nt51929-ab-merge-512k@1-ic"
    )
    link = binding["plan-bindings"][0]
    documents = copy.deepcopy(route_checker.builtin_documents())
    profile = next(
        p
        for p in documents
        if isinstance(p, dict) and p.get("profileId") == "nt51929-ab-merge"
    )
    operation = next(
        o for o in profile["operations"] if o["kind"] == "transform-scalar"
    )
    view = next(v for v in profile["views"] if v["viewId"] == operation["targetViewId"])
    view["selector"]["range"]["start"] += 0x100
    monkeypatch.setattr(route_checker, "builtin_documents", lambda: documents)
    with pytest.raises(
        ValueError, match="AB address rebases differ from built-in plan"
    ):
        route_checker.integrity_checks.effective_layout(
            route_checker, tree, file, binding, link
        )
    rebase = tree.layout(file, link["layout"])["bank-processing"][1]["address-rebases"][
        0
    ]
    for endpoint in ["start", "end"]:
        rebase["stored-at"][endpoint] = hex(
            int(rebase["stored-at"][endpoint], 16) + 0x100
        )
    route_checker.integrity_checks.effective_layout(
        route_checker, tree, file, binding, link
    )
