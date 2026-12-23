# Copyright (c) 2026. All rights reserved.
"""The compact IC target files generate exactly what the current IC files expand to (N-70)."""

import hashlib
import json
import re
from pathlib import Path

import pytest

from scripts import apply_ic_plan_fingerprints as apply
from scripts import ic_targets
from scripts.ic_files import GROUP_REFS, YamlDocument, expand_sources


REPOSITORY = Path(__file__).resolve().parents[2]
IC_FILES = REPOSITORY / "profiles/ic-files"
IC = "ic/nt51929.yaml"
TOOLS = "tools/legacy-combiner.yaml"
PART = "parts/nt51929.facts.yaml"
# SHA-256 of each metadata document in IC-file order, taken from the hand-written JSON
# files the generator replaced. The current loader reads exactly these bytes.
METADATA_SHA256 = [
    "f14ec3210cb9c4757a56263d351df53873c01d0347a30d1d6fef34b84ef3405a",  # shared facts
    "55d79f809db587e6f3b32e36b9e012f0cc43282ef86edecdd7b4234997eba3ef",  # Standard Merge
    "e05ffa738ac8807aa589b3cb4d8632490dd980ddedacfdb0e9d549cd3f87f7bf",  # CtrlRAM Replace, NT51929
    "55c0173eb494382913c8e69331535ba7a0c76a4929fd0b2423d9acf20403ab41",  # CtrlRAM Replace, NT51932
    "20841259a65c05f9a8270e859e562b8a86be12960a5f994a7da076dc8e40aecd",  # AB Merge
]

# Whole files that are generated, with their sections.
RULE_SECTIONS = "schema-version ic-refs rule naming plans contracts default-contract"
DEFINITION_SECTIONS = "schema-version definition kind from-fields decoder target"
FILES = {
    "rules/ab-merge.nt51929.yaml": RULE_SECTIONS,
    "rules/ab-replace.nt51929.yaml": f"{RULE_SECTIONS} integrity",
    "rules/ctrlram-replace.nt51929.yaml": RULE_SECTIONS,
    "catalog/routes-nt51919-part1.yaml": "schema-version routes",
    "catalog/routes-nt51929-part1.yaml": "schema-version routes",
    "catalog/routes-nt51932-part1.yaml": "schema-version routes",
    "definitions/field-common-fw-version-from-nt51929-fwconfig-envelope.yaml": DEFINITION_SECTIONS,
    "definitions/field-common-fw-version-from-nt51932-fwconfig-backup-envelope.yaml": (
        DEFINITION_SECTIONS
    ),
}

# Every section of the family's current files is either generated and compared here, or listed
# below. The list may only shrink.
GENERATED = (
    {(TOOLS, "invocations")}
    | {
        (IC, key)
        for key in """schema-version ic sizes topology version-info rules binding-integrity aliases
            read-views metadata-families physical-maps disclosure flash-maps
            layouts.additional-delivery-fill layouts.bank-processing layouts.banks
            layouts.check-order layouts.checks layouts.extents layouts.fields layouts.id
            layouts.inputs layouts.integrity layouts.mutable-space-order layouts.physical-map
            layouts.regions layouts.size layouts.source-checks""".split()
    }
    | {(name, key) for name, keys in FILES.items() for key in keys.split()}
)
NOT_YET_GENERATED = {
    # The header of an include file. The generated IC file holds each layout whole and includes
    # nothing, so nothing replaces it; every fact of the file is compared through the layouts.
    PART: "schema-version part",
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


def assert_same(generated, current):
    """Byte-identical canonical JSON: values, types and the order of every list. The order of
    mapping keys is not compared."""
    assert generated == current  # first, for a readable difference
    assert json.dumps(generated, sort_keys=True) == json.dumps(current, sort_keys=True)


def test_layouts_match(tree, family):
    current = [flatten(layout, tree) for layout in tree[IC]["layouts"]]
    generated = family.layout_records()
    assert [layout["id"] for layout in generated] == [layout["id"] for layout in current]
    for new, old in zip(generated, current):
        assert sorted(new) == sorted(old), new["id"]
        for key, value in new.items():
            assert_same(value, old[key])
    compared = {(IC, f"layouts.{key}") for layout in generated for key in layout}
    assert compared == {item for item in GENERATED if item[1].startswith("layouts.")}


def test_ic_sections_match(tree, family):
    generated = family.ic_file()
    compared = {key for name, key in GENERATED if name == IC and not key.startswith("layouts.")}
    assert set(generated) == compared | {"layouts"}  # layouts: compared above
    for key in sorted(compared):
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


def test_whole_files_match(tree, family):
    generated = family.rule_documents() | family.route_documents() | family.definition_documents()
    assert sorted(generated) == sorted(FILES)
    for name, document in generated.items():
        current = tree[name]
        assert sorted(document) == sorted(FILES[name].split()) == sorted(current), name
        for key, value in document.items():
            assert_same(value, current[key])


def test_metadata_documents_keep_their_bytes(family):
    written = [
        hashlib.sha256(entry["document-json"].encode("utf-8")).hexdigest()
        for entry in family.metadata_families()
    ]
    assert written == METADATA_SHA256


def test_fingerprint_script_writes_the_pins(tmp_path, monkeypatch):
    documents = {
        path: YamlDocument(path, path.read_bytes())
        for path in sorted((IC_FILES / "catalog").glob("*.yaml"))
    }
    committed = (ic_targets.ROOT / "pins/nt51929.yaml").read_bytes()
    pins = tmp_path / "pins/nt51929.yaml"
    pins.parent.mkdir()
    pins.write_bytes(committed.partition(b"\nplan-fingerprint:\n")[0] + b"\nplan-fingerprint:\n")
    rows = [
        {
            "RouteId": route["route-id"],
            "SelectionIndex": index,
            "File": selection["file"],
            "Binding": selection["binding"],
            "Layout": selection["layout"],
            "Plan": selection["plan"],
            "V2PlanFingerprint": selection["v2-plan-fingerprint"],
            "Status": "PASS",
            "Detail": "",
        }
        for document in documents.values()
        for route in document.root.plain()["routes"]
        for index, selection in enumerate(route["selections"])
    ]
    writes = []
    monkeypatch.setattr(apply, "replace_all", writes.append)
    monkeypatch.setattr(apply, "format_tree", lambda *args, **kwargs: 0)

    log = "\n".join(json.dumps(row) for row in rows)
    assert apply.apply_rows(log, IC_FILES, targets=tmp_path) == 0

    # the current files already hold these fingerprints, so only the pins change
    assert writes == [{pins: (pins.read_bytes(), committed)}]
    assert apply.pin_changes(ic_targets.ROOT, documents) == {}


def test_every_fact_of_the_part_reaches_a_layout(tree):
    """What is left of the part file is its header: no record in it goes uncompared."""
    used = {
        (include.get("fact-set"), group, name)
        for layout in tree[IC]["layouts"]
        for include in layout.get("include", [])
        if include["file"] == PART
        for group, refs in GROUP_REFS.items()
        for name in include.get(refs, [])
    }
    declared = {
        (fact_set["id"], group, record["id"])
        for fact_set in tree[PART]["fact-sets"]
        for group in GROUP_REFS
        for record in fact_set.get(group, [])
    }
    assert declared == used
    assert sorted(tree[PART]) == ["fact-sets", "part", "schema-version"]


def target_data():
    return ic_targets.read(ic_targets.ROOT / "nt51929.target.yaml")


@pytest.mark.parametrize(
    "path, value, message",
    [
        (("ab-merge", "steps", 0, 0), "merge", "unknown step"),
        (("ab-merge", "steps", 3, 2), "bank-c.tp", "unknown step"),
        (("standard-merge", "steps", 0, 2), "no-such-row", "unknown step"),
        (("ab-merge", "steps", 2, 3), "+0x20000", "shift by one bank"),
        (("ctrlram-replace", "on-ab-image", "rebase-in-bank-b"), ["tp+0x164"], "differs"),
        (("ab-merge", "also-export-a-code-only"), [0, 0x20000], "bank A"),
        (("postbuild", "diff-slots", "count"), "ic-count", "ic-count - 1"),
    ],
)
def test_target_rejects(path, value, message):
    data = target_data()
    parent = data
    for key in path[:-1]:
        parent = parent[key]
    parent[path[-1]] = value
    with pytest.raises(ValueError, match=message):
        ic_targets.Target(data)


def test_rebased_pointers_need_no_second_statement():
    data = target_data()
    stated = ic_targets.Target(data).rebase_in_bank_b
    del data["ctrlram-replace"]["on-ab-image"]["rebase-in-bank-b"]
    assert ic_targets.Target(data).rebase_in_bank_b == stated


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


@pytest.mark.parametrize(
    "name",
    ["nt51929.target", "nt51929.compat", "shared.target", "shared.compat", "pins/nt51929"],
)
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
