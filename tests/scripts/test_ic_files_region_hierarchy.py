"""Keep TP hierarchy changes within the existing flash leaf-range union."""

from __future__ import annotations

import pytest

from test_ic_files_profile_checks import IC_FILES, checker as checker


CTRLRAMS = ("nf-ctrlram", "normal-ctrlram", "vn-ctrlram")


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
