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
GENERATED = {(TOOLS, "invocations")} | {
    (IC, key)
    for key in """schema-version ic sizes topology version-info rules binding-integrity aliases
        read-views physical-maps disclosure flash-maps layouts.additional-delivery-fill
        layouts.bank-processing layouts.banks layouts.check-order layouts.checks layouts.extents
        layouts.fields layouts.id layouts.inputs layouts.integrity layouts.mutable-space-order
        layouts.physical-map layouts.regions layouts.size layouts.source-checks""".split()
}
NOT_YET_GENERATED = {
    # metadata-families: five frozen V2 JSON documents. No target fact holds their text, and their
    # declared hashes are not hashes of it, so they cannot be derived; copying them proves nothing.
    IC: "metadata-families",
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
    """A layout with its include refs replaced by the records, as the C# loader merges them
    (IcFileTreeLoader.ExpandLayout): all six lists exist, own records before included ones."""
    merged = {group: list(layout.get(group, [])) for group in GROUP_REFS}
    for include in layout.get("include", []):
        source = tree[include["file"]]
        if "fact-set" in include:
            source = next(item for item in source["fact-sets"] if item["id"] == include["fact-set"])
        for group, refs in GROUP_REFS.items():
            records = {record["id"]: record for record in source.get(group, [])}
            merged[group] += [records[name] for name in include.get(refs, [])]
    return {**{key: value for key, value in layout.items() if key != "include"}, **merged}


# The loader keys these by id, so their order carries no meaning: a layout's regions, inputs and
# extents (IcFileTreeLoader.BindLayout), the layouts (BindIc) and the rules (IcRuleBinder.Bindings).
# Every other list is compared in order.
KEYED_IN_A_LAYOUT = ("regions", "inputs", "extents")


def by_id(records):
    ids = [record["id"] for record in records]
    assert len(ids) == len(set(ids)), "duplicate id"
    return sorted(records, key=lambda record: record["id"])


def assert_same(generated, current):
    assert generated == current
    # byte for byte: == alone would treat True, 1 and 1.0 as equal
    assert json.dumps(generated, sort_keys=True) == json.dumps(current, sort_keys=True)


def test_layouts_match(tree, family):
    current = by_id([flatten(layout, tree) for layout in tree[IC]["layouts"]])
    generated = by_id([family.layout_record(layout) for layout in family.layouts()])
    assert [layout["id"] for layout in generated] == [layout["id"] for layout in current]
    for new, old in zip(generated, current):
        assert sorted(new) == sorted(old), new["id"]
        for key, value in new.items():
            if key in KEYED_IN_A_LAYOUT:
                assert_same(by_id(value), by_id(old[key]))
            else:
                assert_same(value, old[key])
    compared = {(IC, f"layouts.{key}") for layout in generated for key in layout}
    assert compared == {item for item in GENERATED if item[1].startswith("layouts.")}


def test_ic_sections_match(tree, family):
    generated = family.ic_file()
    compared = {key for name, key in GENERATED if name == IC and not key.startswith("layouts.")}
    assert set(generated) == compared | {"layouts"}  # layouts: compared above
    for key in sorted(compared):
        if key == "rules":
            assert_same(by_id(generated[key]), by_id(tree[IC][key]))
        else:
            assert_same(generated[key], tree[IC][key])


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


@pytest.mark.parametrize("name", ["nt51929.target", "nt51929.compat", "shared.target", "shared.compat"])
def test_target_files_parse(name):
    assert ic_targets.read(ic_targets.ROOT / f"{name}.yaml")


def test_reader_values():
    text = """
a: [0x1F, 007, 256K, ~, true, yes, no, "yes", "x # {y}", DP Region]   # comment
b:
  - [c, [d, e],
     +0x40000]
f: {g: 1, "h": [i]}
j:
  [2,
   3]
"""
    assert ic_targets.parse(text) == {
        "a": [31, "007", "256K", None, True, True, False, "yes", "x # {y}", "DP Region"],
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
