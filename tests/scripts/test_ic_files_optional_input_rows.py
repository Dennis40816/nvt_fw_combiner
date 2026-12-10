# Copyright (c) 2026. All rights reserved.
"""Published optional inputs must not become mandatory layout discriminators."""

import copy

import pytest

from scripts import check_ic_files as checker
from scripts import ic_files_disclosure as disclosure


@pytest.fixture(scope="module")
def tree():
    return checker.Tree(checker.HERE)


@pytest.mark.parametrize(
    "ic,workflow,capacity,optional",
    [
        ("NT51919", "ab-merge", 524288, "dp-ab-input"),
        ("NT51928", "standard-merge", 524288, "ldc-input"),
        ("NT51929", "ab-merge", 524288, "dp-ab-input"),
        ("NT51932", "ab-merge", 524288, "dp-ab-input"),
        ("NT51950", "ab-merge", 524288, "dp-ab-input"),
        ("NT51950", "ab-merge", 1048576, "dp-ab-input"),
        ("NT51951", "ab-merge", 1048576, "dp-ab-input"),
    ],
)
@pytest.mark.parametrize("present", [False, True])
def test_each_published_optional_input_state_resolves(
    tree, ic, workflow, capacity, optional, present
):
    states = [
        selection
        for path, document in tree.documents.items()
        if path.startswith("catalog/")
        for row in document["routes"]
        if row["ic"] == ic and row["workflow"] == workflow
        for selection in row["selections"]
        if selection["facts"].get("reference-base.length") == capacity
        and (optional in selection["facts"]) == present
        and "@format=desay" not in selection["binding"]
    ]
    assert len(states) == 1
    selection = states[0]

    *_, identity = tree.select(
        selection["file"], selection["binding"], selection["facts"]
    )

    assert identity == (selection["layout"], selection["rule"], selection["plan"])


def test_published_optional_input_cannot_be_required_to_select_its_layout(tree):
    changed = copy.deepcopy(tree)
    binding = next(
        binding
        for binding in changed.documents["ic/nt51928.yaml"]["rules"]
        if binding["id"]
        == "nt51928-standard-merge-gen-flash@nt51928-standard-merge-512k"
    )
    binding["variants"][0]["cases"][0]["when"].append(
        {"fact": "ldc-input", "kind": "present"}
    )

    with pytest.raises(ValueError, match="expected exactly one layout name, got 0"):
        changed.check_routes()


def test_inapplicable_dp_group_keeps_catalog_selectable_but_refuses_summary_default(
    tree,
):
    changed = copy.deepcopy(tree)
    rule = changed.rules["ab-merge.nt51929"]
    contract = next(
        contract
        for contract in rule["contracts"]
        if contract["id"] == "nt51919-ab-merge-alias"
    )
    contract["groups"][0]["applicable"] = []
    route = next(
        route
        for document in changed.documents.values()
        for route in document.get("routes", [])
        if route["ic"] == "NT51919" and route["workflow"] == "ab-merge"
    )

    assert changed.check_routes() == (94, 38)
    with pytest.raises(
        AssertionError, match="Disclosure.ProfileSummaryDeclarations.Selection"
    ):
        disclosure.default_selection(
            changed.documents,
            route,
            route["selections"][0]["binding"],
            checker.resolve_view_contracts(changed.rules),
        )
