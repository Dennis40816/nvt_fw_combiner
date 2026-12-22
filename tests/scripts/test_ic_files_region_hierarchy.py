"""Keep TP hierarchy changes within the existing flash leaf-range union."""

from __future__ import annotations

import pytest

from test_ic_files_profile_checks import IC_FILES, checker as checker


CTRLRAMS = ("nf-ctrlram", "normal-ctrlram", "vn-ctrlram")


@pytest.mark.parametrize(("parent", "expected"), [
    ("a-dp-after-tp", [
        ("a-customer-info", 0x37000, 0x38000, "data", "customer", "explicit"),
        ("a-dp-after-customer-info", 0x38000, 0x40000, "unmapped", "unknown", "hidden"),
        ("a-dp-header-backup", 0x40000, 0x41000, "data", "dp", "hidden"),
        ("ldc-primary", 0x41000, 0x5E000, "data", "ldc", "hidden"),
        ("a-unmapped-after-ldc", 0x5E000, 0x80000, "unmapped", "unknown", "hidden"),
    ]),
    ("b-dp-after-tp", [
        ("b-customer-info", 0xB7000, 0xB8000, "data", "customer", "explicit"),
        ("b-dp-after-customer-info", 0xB8000, 0xC0000, "unmapped", "unknown", "hidden"),
        ("ldc-backup", 0xC0000, 0xE1000, "data", "ldc", "hidden"),
        ("b-unmapped-after-ldc", 0xE1000, 0x100000, "unmapped", "unknown", "hidden"),
    ]),
])
def test_nt51951_ab_physical_map_names_both_bank_tails_for_merge_and_replace(
    checker, parent, expected
) -> None:
    file = "ic/nt51951.yaml"
    document = checker.YamlDocument(file, (IC_FILES / file).read_bytes()).root.plain()
    physical_map, = document["physical-maps"]
    layouts = [layout for layout in document["layouts"] if layout.get("banks")]
    assert len(layouts) == 5
    assert all(layout["physical-map"] == physical_map["id"] for layout in layouts)
    regions = {region["id"]: region for region in physical_map["regions"]}
    children = [region for region in regions.values() if region.get("parent") == parent]
    assert [
        (region["id"], int(region["start"], 16), int(region["end"], 16),
         region["kind"], region["owner"], region["access"])
        for region in children
    ] == expected
    cursor = int(regions[parent]["start"], 16)
    for child in children:
        assert (child["space"], child["origin"], child["align"]) == ("flash", "map", 1)
        assert int(child["start"], 16) == cursor
        cursor = int(child["end"], 16)
        assert not any(region.get("parent") == child["id"] for region in regions.values())
    assert cursor == int(regions[parent]["end"], 16)


def test_region_graph_keeps_all_bound_endpoint_references(checker):
    tree = checker.Tree(IC_FILES)
    tree.validate_links()


@pytest.mark.parametrize(("chip", "initial_range"), [
    ("nt51917", (0x3C000, 0x40000)), ("nt51927", (0x3C000, 0x40000)),
    ("nt51928", (0x3C000, 0x40000)), ("nt51923", (0x3E000, 0x40000)),
    ("nt51925", (0x3E000, 0x40000)), ("nt51926", (0x3E000, 0x40000)),
    ("nt51929", (0, 0x6000)), ("nt51950", (0, 0xA000)), ("nt51951", (0, 0xA000)),
    ("nt51928bt", (0, 0xD000)),
])
def test_initial_code_uses_declared_dp_ranges_without_new_write_authority(checker, chip, initial_range):
    tree = checker.Tree(IC_FILES)
    file = f"ic/{chip}.yaml"
    for raw in tree.documents[file]["layouts"]:
        if "standard-merge" not in raw["id"]:
            continue
        regions = {region["id"]: region for region in tree.layout(file, raw["id"])["regions"]}
        initial = regions["initial-code-region"]
        assert initial["space"] == "flash"
        assert (int(initial["start"], 16), int(initial["end"], 16)) == initial_range
        assert (initial["kind"], initial["owner"]) == ("code", "dp")
        assert initial["access"] == ("hidden" if chip in ("nt51950", "nt51951", "nt51928bt") else "whole")
        assert regions["dp-region"]["origin"] == "operation"


@pytest.mark.parametrize("chip", ["nt51950", "nt51951"])
def test_initial_code_after_tp_exists_only_in_nt51950_256k_maps(checker, chip):
    tree = checker.Tree(IC_FILES)
    file = f"ic/{chip}.yaml"
    for raw in tree.documents[file]["layouts"]:
        layout = tree.layout(file, raw["id"])
        regions = {region["id"]: region for region in layout["regions"]}
        initial = regions.get("initial-code-region-after-tp")
        expected = chip == "nt51950" and layout["size"] == "0x40000" and (
            "standard-merge" in layout["id"] or "full-flash" in layout["id"]
        )
        assert (initial is not None) == expected, layout["id"]
        if initial is not None:
            assert (initial["space"], initial["start"], initial["end"]) == (
                "flash", "0x38000", "0x3E000"
            )
            assert (initial["kind"], initial["owner"], initial["origin"]) == (
                "code", "dp", "operation"
            )


@pytest.mark.parametrize(
    ("chip", "tp_range", "standard_root", "standard_tp", "ctrlrams"),
    [
        ("nt51950", (0xA000, 0x37000), "dp-container", "tp-overlay", (*CTRLRAMS, "diff-ctrlram")),
        ("nt51951", (0xA000, 0x37000), "dp-container", "tp-overlay", (*CTRLRAMS, "diff-ctrlram")),
        # NT51919, NT51929 and NT51932 share this file. Only some of their maps have a DIFF region.
        ("nt51929", (0x7000, 0x40000), "flash-image", "tp-code", CTRLRAMS),
    ],
)
def test_tp_parentage_preserves_flash_leaf_range_union(
    checker, chip, tp_range, standard_root, standard_tp, ctrlrams
) -> None:
    tree = checker.Tree(IC_FILES)
    file = f"ic/{chip}.yaml"
    layouts = [
        tree.layout(file, layout["id"])
        for layout in tree.documents[file]["layouts"]
        if "ctrlram" in layout["id"] or "standard-merge" in layout["id"]
    ]
    assert layouts
    for layout in layouts:
        regions = {region["id"]: region for region in layout["regions"]}
        for region in regions.values():
            if "parent" not in region:
                continue
            parent = regions[region["parent"]]
            start, end = int(region["start"], 16), int(region["end"], 16)
            parent_start, parent_end = int(parent["start"], 16), int(parent["end"], 16)
            assert (start, end) != (parent_start, parent_end), (layout["id"], region["id"])
        standard = "standard-merge" in layout["id"]
        root_id = standard_root if standard else "flash-image"
        root = regions[root_id]
        expected = ("flash", 0, int(layout["size"], 16) if standard else tp_range[1])
        if standard:
            assert regions[standard_tp]["parent"] == root_id
        else:
            tp = regions["tp-region"]
            assert (tp["space"], int(tp["start"], 16), int(tp["end"], 16)) == ("flash", *tp_range)
            assert tp["parent"] == root_id
            present = {*ctrlrams, *({"diff-ctrlram"} & regions.keys())}
            assert all(regions[name]["parent"] == "tp-region" for name in present)

        pending, leaves = [root], []
        while pending:
            region = pending.pop()
            children = [child for child in regions.values()
                        if child.get("parent") == region["id"]]
            if children:
                cursor = int(region["start"], 16)
                for child in sorted(children, key=lambda child: int(child["start"], 16)):
                    assert child["space"] == region["space"]
                    assert int(child["start"], 16) == cursor, (layout["id"], child["id"])
                    cursor = int(child["end"], 16)
                assert cursor == int(region["end"], 16), (layout["id"], region["id"])
                pending.extend(children)
            else:
                leaves.append((region["space"], int(region["start"], 16), int(region["end"], 16)))
        assert all(space == expected[0] and expected[1] <= start < end <= expected[2]
                   for space, start, end in leaves)
        assert checker.integrity_checks.covered(expected, leaves)
