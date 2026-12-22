# Copyright (c) 2026. All rights reserved.

"""Require explicit physical TP A/B references before admitting AB layouts."""

from __future__ import annotations

import pytest

from test_ic_files_profile_checks import IC_FILES, checker as checker


FILE = "ic/nt51929.yaml"
LAYOUT = "nt51919-ab-merge-512k-ab-merge-ic-count1"


@pytest.fixture
def ab_layout(checker):
    """Reuse the existing checker fixture with an uncached declared AB layout."""
    tree = checker.Tree(IC_FILES)
    layout = next(x for x in tree.documents[FILE]["layouts"] if x["id"] == LAYOUT)
    return tree, layout


@pytest.mark.parametrize("bank", [0, 1])
def test_each_bank_requires_a_tp_reference(ab_layout, bank) -> None:
    tree, layout = ab_layout
    del layout["banks"][bank]["tp-code-region"]

    with pytest.raises(ValueError, match="Missing tp-code-region: " + FILE + ":" + LAYOUT):
        tree.layout(FILE, LAYOUT)


@pytest.mark.parametrize(("target", "message"), [
    ("missing-tp", "Dangling TP code region"),
    ("tpb-code", "Invalid TP code region"),
    ("a-bank", "Invalid TP code region"),
    ("slice-steps-copy-tpa-from-tp-a-input", "Invalid TP code region"),
])
def test_tp_reference_must_resolve_inside_its_physical_bank(ab_layout, target, message) -> None:
    tree, layout = ab_layout
    layout["banks"][0]["tp-code-region"] = target

    with pytest.raises(ValueError, match=message + ": " + FILE + ":" + LAYOUT):
        tree.layout(FILE, LAYOUT)


@pytest.mark.parametrize("space", ["flash", "reference-base"])
def test_tp_code_space_is_the_only_changed_fact(ab_layout, space) -> None:
    tree, _ = ab_layout
    tp = next(
        region
        for fact_set in tree.parts["parts/nt51929.facts.yaml"]["fact-sets"]
        for region in fact_set.get("regions", [])
        if region["id"] == "tpa-code"
    )
    tp["space"] = space

    if space == "flash":
        tree.validate_links()
    else:
        with pytest.raises(ValueError) as error:
            tree.layout(FILE, LAYOUT)
        assert str(error.value) == (
            "TP code region space differs from bank: " + FILE + ":" + LAYOUT + ":" + tp["id"]
        )


def test_padded_bank_start_has_the_same_numeric_origin(ab_layout) -> None:
    tree, declaration = ab_layout
    declaration["banks"][1]["start"] = "0x040000"

    tree.validate_links()


def test_different_numeric_bank_origin_still_fails(ab_layout) -> None:
    tree, _ = ab_layout
    regions = tree.parts["parts/nt51929.facts.yaml"]["fact-sets"][0]["regions"]
    bank = next(region for region in regions if region["id"] == "b-bank")
    bank["start"] = "0x40001"

    with pytest.raises(ValueError, match="Bank origin differs from region b-bank"):
        tree.validate_links()


@pytest.mark.parametrize("remaining", [0, 1])
def test_removing_banks_cannot_bypass_ab_admission(ab_layout, remaining) -> None:
    tree, layout = ab_layout
    del layout["banks"][remaining:]

    with pytest.raises(ValueError, match="Missing A/B TP code declarations"):
        tree.validate_links()
