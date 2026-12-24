# Copyright (c) 2026. All rights reserved.
"""A target file no build uses yet generates what its hand-written files expand to (N-70).

The hand-written files stay the input of the build until the family is switched, so a change
there without the same change in the target file fails here.
"""

import json
from pathlib import Path

import pytest

from scripts import ic_targets
from scripts.ic_files import GROUP_REFS, YamlDocument, expand_sources


REPOSITORY = Path(__file__).resolve().parents[2]
IC_FILES = REPOSITORY / "profiles/ic-files"
FAMILY = "nt51926"
IC = f"ic/{FAMILY}.yaml"
PART = f"parts/{FAMILY}.facts.yaml"
TOOLS = "tools/legacy-combiner.yaml"
RULES = f"rules/ctrlram-replace.{FAMILY}.yaml"
# A contract no rule names, although the file calls it the default. The switch removes it.
DEAD_CONTRACT = "nt51926-ctrlram-replace-fw141-cascade"
# What stays written by hand: the include file, whose records are all compared through the
# layouts, and a structure definition other ICs share.
KEPT_BY_HAND = {PART, "definitions/nt51926-normal-tp-fw-header.yaml"}
# Every layout by name, so that one lost on both sides still fails: Standard Merge, then CtrlRAM
# Replace by FW variant, shape and view, then the Customized Merge output.
CTRLRAM = "nt51926-ctrlram-"
LAYOUTS = [
    "nt51926-standard-merge-256k",
    CTRLRAM + "fw141-tp-work-240k-ic-count2-nt51926-ctrlram-replace-fw141-runtime-cascade",
    CTRLRAM + "fw141-full-flash-256k-ctrlram-replace-ic-count2-nt51926-ctrlram-replace-fw141-runtime-cascade",
    CTRLRAM + "fw141-tp-work-240k-ic-count1-nt51926-ctrlram-replace-fw141-runtime-single",
    CTRLRAM + "fw141-full-flash-256k-ctrlram-replace-ic-count1-nt51926-ctrlram-replace-fw141-runtime-single",
    CTRLRAM + "fw200-tp-work-240k-ic-count2",
    CTRLRAM + "fw200-full-flash-256k-ctrlram-replace-ic-count2",
    CTRLRAM + "fw200-tp-work-240k-ic-count1",
    CTRLRAM + "fw200-full-flash-256k-ctrlram-replace-ic-count1",
    "logical-output",
]
# Nothing reads the order of these lists, so only their members are compared: the loader keys
# layouts, regions, fields, inputs, rules and plans by id, and IcCatalogProjector sorts the
# routes. Every other list has to keep today's order.
ANY_ORDER_IN_A_LAYOUT = ("regions", "fields", "inputs", "metadata-membership")


@pytest.fixture(scope="module")
def tree():
    documents = {}
    for folder in ("ic", "parts", "rules", "tools", "catalog", "definitions"):
        for path in sorted((IC_FILES / folder).glob("*.yaml")):
            name = path.relative_to(IC_FILES).as_posix()
            documents[name] = YamlDocument(name, path.read_bytes())
    expand_sources(documents)
    return {name: document.root.plain() for name, document in documents.items()}


@pytest.fixture(scope="module")
def family():
    return ic_targets.load_family(FAMILY)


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
    """The same values, types and list order. The order of mapping keys is not compared."""
    assert generated == current  # first, for a readable difference
    assert json.dumps(generated, sort_keys=True) == json.dumps(current, sort_keys=True)


def members(items):
    return sorted(items, key=lambda item: json.dumps(item, sort_keys=True))


def test_layouts_match(tree, family):
    current = [flatten(layout, tree) for layout in tree[IC]["layouts"]]
    generated = family.layout_records()
    written = {layout["id"]: layout for layout in current}
    assert members(layout["id"] for layout in current) == members(LAYOUTS)
    assert members(layout["id"] for layout in generated) == members(LAYOUTS)
    for new in generated:
        old = written[new["id"]]
        # a list the hand-written layout leaves out is the same as an empty one
        filled = {group: [] for group in GROUP_REFS} | new
        assert sorted(filled) == sorted(old), new["id"]
        for key, value in filled.items():
            if key in ANY_ORDER_IN_A_LAYOUT:
                assert_same(members(value), members(old[key]))
            else:
                assert_same(value, old[key])


def test_ic_sections_match(tree, family):
    generated = family.ic_file()
    assert sorted(generated) == sorted(tree[IC])
    for key in sorted(set(generated) - {"layouts", "rules"}):  # layouts: compared above
        assert_same(generated[key], tree[IC][key])
    assert_same(members(generated["rules"]), members(tree[IC]["rules"]))


def test_tool_invocations_match(tree, family):
    used = {
        item["run"]
        for layout in tree[IC]["layouts"]
        for item in flatten(layout, tree)["integrity"]
        if "run" in item
    }
    current = [run for run in tree[TOOLS]["invocations"] if run["id"] in used]
    few, many = family.invocations()
    assert [run["id"] for run in few + many] == [run["id"] for run in current]
    for new, old in zip(few + many, current):
        assert_same(new, old)


def test_whole_files_match(tree, family):
    generated = family.rule_documents() | family.route_documents() | family.definition_documents()
    written = {name for name in tree if FAMILY in name} - KEPT_BY_HAND - {IC}
    assert sorted(generated) == sorted(written)
    for name, document in generated.items():
        current = tree[name]
        if name == RULES:
            assert f'"{DEAD_CONTRACT}"' not in json.dumps(tree[IC])
            assert current["default-contract"] == DEAD_CONTRACT
            kept = [item for item in current["contracts"] if item["id"] != DEAD_CONTRACT]
            current = current | {"contracts": kept, "default-contract": document["default-contract"]}
        assert sorted(document) == sorted(current), name
        for key, value in document.items():
            if key in ("plans", "routes"):
                assert_same(members(value), members(current[key]))
            else:
                assert_same(value, current[key])


def test_standard_merge_copies_what_the_target_states(tree, family):
    """The Standard Merge plan is shared and written by hand: it has to do the stated steps."""
    layout = next(item for item in family.layout_records() if item["id"] == LAYOUTS[0])
    [rule] = [r for r in family.rules() if r["variants"][0]["cases"][0]["use"] == LAYOUTS[0]]
    [bound] = rule["plan-bindings"]
    plans = tree["rules/standard-merge.yaml"]["plans"]
    plan = next(item for item in plans if item["id"] == bound["plan"])
    spans = {region["id"]: (region["start"], region["end"]) for region in layout["regions"]}
    rows, target = family.target.dp, family.target
    stated = {
        step.source: (f"0x{rows[step.where].start:X}", f"0x{rows[step.where].end:X}")
        for step in target.standard_steps
    }
    copied = [
        (step["from"]["space"], spans[step["from"]["region"]], spans[step["to"]["region"]])
        for step in plan["steps"]
    ]
    assert copied == [(f"{name}-input", span, span) for name, span in stated.items()]
    checked = {(item["from"]["space"], spans[item["from"]["region"]]) for item in plan["pre"]}
    assert checked == {(f"{name}-input", stated[name]) for name in target.warn_if_uniform}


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
