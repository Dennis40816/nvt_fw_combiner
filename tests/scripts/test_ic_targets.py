# Copyright (c) 2026. All rights reserved.
"""The compact IC target files generate exactly what the current IC files expand to (N-70)."""

import json
import re
from pathlib import Path

import pytest

from scripts import ic_targets
from scripts.ic_files import GROUP_REFS, YamlDocument, expand_sources


REPOSITORY = Path(__file__).resolve().parents[2]
IC_FILES = REPOSITORY / "profiles/ic-files"
IC = "ic/nt51929.yaml"
TOOLS = "tools/legacy-combiner.yaml"

# Every section of the family's current files is either generated and compared here, or listed
# below. The list may only shrink.
GENERATED = {(IC, "layouts.regions"), (IC, "physical-maps"), (TOOLS, "invocations")}
NOT_YET_GENERATED = {
    IC: """schema-version ic sizes topology version-info rules binding-integrity aliases read-views
        metadata-families disclosure flash-maps layouts.additional-delivery-fill
        layouts.bank-processing layouts.banks layouts.check-order layouts.checks layouts.extents
        layouts.fields layouts.id layouts.inputs layouts.integrity layouts.mutable-space-order
        layouts.physical-map layouts.size layouts.source-checks""",
    "parts/nt51929.facts.yaml": "schema-version part",
    "rules/ab-merge.nt51929.yaml": "schema-version ic-refs rule naming plans contracts default-contract",
    "rules/ab-replace.nt51929.yaml": "schema-version ic-refs rule integrity naming plans contracts default-contract",
    "rules/ctrlram-replace.nt51929.yaml": "schema-version ic-refs rule naming plans contracts default-contract",
    "catalog/routes-nt51919-part1.yaml": "schema-version routes",
    "catalog/routes-nt51929-part1.yaml": "schema-version routes",
    "catalog/routes-nt51932-part1.yaml": "schema-version routes",
    "definitions/field-common-fw-version-from-nt51929-fwconfig-envelope.yaml": "schema-version definition kind from-fields decoder target",
    "definitions/field-common-fw-version-from-nt51932-fwconfig-backup-envelope.yaml": "schema-version definition kind from-fields decoder target",
}


@pytest.fixture(scope="module")
def tree():
    documents = {
        path.relative_to(IC_FILES).as_posix(): YamlDocument(path, path.read_bytes())
        for folder in ("ic", "parts", "rules", "tools", "catalog", "definitions")
        for path in sorted((IC_FILES / folder).glob("*.yaml"))
    }
    expand_sources(documents)
    return {name: document.root.plain() for name, document in documents.items()}


@pytest.fixture(scope="module")
def family():
    return ic_targets.Family.load("nt51929")


def flatten(layout, tree):
    """A layout with its include refs replaced by the records, as the C# loader merges them."""
    merged = {group: list(layout.get(group, [])) for group in GROUP_REFS}
    for include in layout.get("include", []):
        source = tree[include["file"]]
        if "fact-set" in include:
            source = next(item for item in source["fact-sets"] if item["id"] == include["fact-set"])
        for group, refs in GROUP_REFS.items():
            records = {record["id"]: record for record in source.get(group, [])}
            merged[group] += [records[name] for name in include.get(refs, [])]
    own = {key: value for key, value in layout.items() if key != "include"}
    return {**own, **{group: records for group, records in merged.items() if records}}


def by_id(regions):
    """The loader keys a layout's regions by id, so their order carries no meaning."""
    ids = [region["id"] for region in regions]
    assert len(ids) == len(set(ids)), "duplicate region id"
    return sorted(regions, key=lambda region: region["id"])


def assert_same(generated, current):
    assert generated == current
    # byte for byte: == alone would treat True, 1 and 1.0 as equal
    assert json.dumps(generated, sort_keys=True) == json.dumps(current, sort_keys=True)


def test_layout_regions_match(tree, family):
    current = {
        layout["id"]: by_id(flatten(layout, tree).get("regions", []))
        for layout in tree[IC]["layouts"]
    }
    generated = {layout.id: by_id(family.regions(layout)) for layout in family.layouts()}
    assert sorted(generated) == sorted(name for name, regions in current.items() if regions)
    for name, regions in generated.items():
        assert_same(regions, current[name])


def test_physical_maps_match(tree, family):
    assert_same(family.physical_maps(), tree[IC]["physical-maps"])


def test_tool_invocations_match(tree, family):
    used = {
        item["run"]
        for layout in tree[IC]["layouts"]
        for item in flatten(layout, tree).get("integrity", [])
        if "run" in item
    }
    current = [run for run in tree[TOOLS]["invocations"] if run["id"] in used]
    generated = family.invocations()
    assert [run["id"] for run in generated] == [run["id"] for run in current]
    for new, old in zip(generated, current):
        assert_same(new, old)


def test_every_current_section_is_generated_or_listed(tree):
    names = [name for name in tree if re.search("nt519(19|29|32)", name)]
    sections = {
        (name, key)
        for name in names
        for key in tree[name]
        if (name, key) != (IC, "layouts") and key != "fact-sets"
    }  # flattened into the layouts
    sections |= {
        (IC, f"layouts.{key}") for layout in tree[IC]["layouts"] for key in flatten(layout, tree)
    }
    sections.add((TOOLS, "invocations"))
    listed = {(name, key) for name, keys in NOT_YET_GENERATED.items() for key in keys.split()}
    assert not GENERATED & listed
    assert sorted(sections) == sorted(GENERATED | listed)


@pytest.mark.parametrize("name", ["nt51929.target", "nt51929.compat", "shared.target"])
def test_target_files_parse(name):
    assert ic_targets.read(ic_targets.ROOT / f"{name}.yaml")


def test_reader_values():
    text = """
a: [0x1F, 007, 256K, ~, true, "x # {y}", DP Region]   # comment
b:
  - [c, [d, e],
     +0x40000]
f: {g: 1, "h": [i]}
j:
  [2,
   3]
"""
    assert ic_targets.parse(text) == {
        "a": [31, "007", "256K", None, True, "x # {y}", "DP Region"],
        "b": [["c", ["d", "e"], "+0x40000"]],
        "f": {"g": 1, "h": ["i"]},
        "j": [2, 3],
    }


@pytest.mark.parametrize(
    "text, line",
    [
        ("a: 1\na: 2\n", 2),
        ("a: [1, 2\n", 1),
        ("a:\nb: 1\n", 1),
        ("a: 1\n  b: 2\n", 2),
        ('a: "x" y\n', 1),
        ("a: {b 1}\n", 1),
    ],
)
def test_reader_rejects(text, line):
    with pytest.raises(ValueError, match=f"<target>:{line}:"):
        ic_targets.parse(text)
