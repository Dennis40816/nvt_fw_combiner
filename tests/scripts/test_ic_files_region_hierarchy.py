"""Keep hierarchy partitions and Standard Merge byte provenance complete."""

from __future__ import annotations

import pytest

from test_ic_files_profile_checks import IC_FILES, checker as checker


@pytest.mark.parametrize("chip", ["nt51950", "nt51951"])
def test_tp_parentage_preserves_flash_leaf_range_union(checker, chip) -> None:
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
        physical = {name: region for name, region in regions.items()
                    if region.get("origin", "map") == "map"}
        assert "physical-map" not in layout
        # Roots partition the image; children partition their strict parent.
        for parent_id in [None, *physical]:
            children = [region for region in physical.values()
                        if region.get("parent") == parent_id]
            if not children:
                continue
            start, end = ((0, int(layout["size"], 16)) if parent_id is None else
                          (int(physical[parent_id]["start"], 16),
                           int(physical[parent_id]["end"], 16)))
            cursor = start
            for child in sorted(children, key=lambda item: int(item["start"], 16)):
                assert child["space"] == "flash"
                assert int(child["start"], 16) == cursor, (layout["id"], child["id"])
                cursor = int(child["end"], 16)
            assert cursor == end, (layout["id"], parent_id)
        for region in regions.values():
            if "parent" not in region:
                continue
            parent = regions[region["parent"]]
            start, end = int(region["start"], 16), int(region["end"], 16)
            parent_start, parent_end = int(parent["start"], 16), int(parent["end"], 16)
            assert (start, end) != (parent_start, parent_end), (layout["id"], region["id"])
        if "standard-merge" in layout["id"]:
            assert "tp-region" not in regions
            assert "parent" not in regions["tp-overlay"]
            assert (regions["tp-overlay"]["start"], regions["tp-overlay"]["end"]) == (
                "0xA000", "0x37000"
            )
            assert "dp-region" not in physical
            assert regions["dp-region"]["space"] == "dp-input"
            assert all("parent" not in regions[name] for name in (
                "initial-code-region-before-tp", "initial-code-region-after-tp"))
            if chip == "nt51951":
                assert "parent" not in regions["ldc-region"]
                assert all(regions[name]["parent"] == "ldc-region" for name in (
                    "ldc-1ic-lsgn", "ldc-1ic-main", "ldc-2ic-main"))
            continue
        root_id = "flash-image"
        root = regions[root_id]
        expected = ("flash", 0, 0x37000)
        tp = regions["tp-region"]
        assert (tp["space"], int(tp["start"], 16), int(tp["end"], 16)) == (
            "flash", 0xA000, 0x37000
        )
        assert tp["parent"] == root_id
        assert tp["write-constraint"] == "explicit-range"
        assert all(regions[name]["parent"] == "tp-region" for name in (
            "nf-ctrlram", "normal-ctrlram", "vn-ctrlram", "diff-ctrlram"
        ))

        assert (root["space"], int(root["start"], 16), int(root["end"], 16)) == expected


@pytest.mark.parametrize(("chip", "size"), [
    ("nt51950", "256k"), ("nt51950", "512k"), ("nt51950", "1024k"),
    ("nt51951", "512k"), ("nt51951", "1024k"),
])
def test_dp_copies_and_later_writes_preserve_original_provenance(checker, chip, size) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout(f"ic/{chip}.yaml", f"{chip}-standard-merge-{size}")
    plan_id = ("standard-merge-for-nt51951-with-ldc" if chip == "nt51951"
               else "standard-merge-for-nt51950-standard-merge-256k")
    plan = next(plan for plan in tree.rules["standard-merge"]["plans"]
                if plan["id"] == plan_id)
    regions = {region["id"]: region for region in layout["regions"]}
    copies = plan["steps"][:2]
    ranges = [checker.integrity_checks.addressed(step["to"], regions) for step in copies]
    assert ranges == [("output-image", 0, 0xA000),
                      ("output-image", 0x37000, int(layout["size"], 16))]
    assert all(step["overlap"] == "reject" and step["from"] == {
        "space": "dp-input", "region": step["to"]["region"]} for step in copies)
    assert [step["from"]["space"] for step in plan["steps"]] == (
        ["dp-input", "dp-input", "tp-input"] + (["ldc-input"] * 3 if chip == "nt51951" else []))
    inputs = {item["id"]: item for item in layout["inputs"]}
    assert inputs["dp-input"]["required"] and inputs["tp-input"]["required"]
    if chip == "nt51951":
        assert not inputs["ldc-input"]["required"]
    for count, ldc_present in [(1, False), (2, False), (1, True), (2, True)]:
        if chip == "nt51950" and ldc_present:
            continue
        length = int(layout["size"], 16)
        # Each label denotes (immutable source, same byte offset), not byte value.
        old = bytearray(b"D" * length)
        old[0xA000:0x37000] = b"T" * (0x37000 - 0xA000)
        if ldc_present:
            windows = [(0x41000, 0x42000), (0x43000, 0x5E000)] if count == 1 else [(0x41000, 0x5E000)]
            for start, end in windows:
                old[start:end] = b"L" * (end - start)
        actual = bytearray(b"?" * length)
        for step in plan["steps"]:
            terms = step.get("when", [])
            if terms and (not ldc_present or terms[1]["equals"] != count):
                continue
            _, start, end = checker.integrity_checks.addressed(step["from"], regions)
            assert checker.integrity_checks.addressed(step["to"], regions) == (
                "output-image", start, end)
            label = {"dp-input": b"D", "tp-input": b"T", "ldc-input": b"L"}[step["from"]["space"]]
            actual[start:end] = label * (end - start)
        assert actual == old, (layout["id"], count, ldc_present)
