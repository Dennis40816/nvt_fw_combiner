# Copyright (c) 2026. All rights reserved.
"""A target file no build uses yet generates what its hand-written files expand to (N-70).

The hand-written files stay the input of the build until the family is switched, so a change
there without the same change in the target file fails here.
"""

import json
import re
from pathlib import Path
from typing import NamedTuple

import pytest

from scripts import ic_targets
from scripts.ic_files import GROUP_REFS, YamlDocument, expand_sources


REPOSITORY = Path(__file__).resolve().parents[2]
IC_FILES = REPOSITORY / "profiles/ic-files"
TOOLS = "tools/legacy-combiner.yaml"
# Only the members of these lists are compared. The loader keys layouts, their regions, inputs and
# extents, aliases, rules, plans, access rows, views and the ranges a tool may read or write by id,
# and IcCatalogProjector sorts the routes. It keeps a layout's fields and integrity as arrays, but
# no reader of them was found whose output depends on that order. Every other list has to keep
# today's order. A contract's inputs, bindings and groups are among them: IcContractProjector
# makes the input fields a user sees in the order of contract.Inputs.
ANY_ORDER_IN_A_LAYOUT = (
    "regions",
    "fields",
    "inputs",
    "integrity",
    "extents",
    "metadata-membership",
)
ANY_ORDER_IN_A_RUN = ("may-read", "may-write")
ANY_ORDER_IN_A_CONTRACT = ("access", "views")


class Proof(NamedTuple):
    """What a family with a target file, and no build yet, is compared against."""

    family: str
    # every layout by name, so that one lost on both sides still fails
    layouts: list[str]
    # what stays written by hand beside the include file: structure definitions
    hand_written: set[str]
    # a contract no rule names, although the file calls it the default; the switch removes it
    dead_contract: str | None = None
    # (fact set, list, id) of a part-file record no layout includes; the switch removes it
    dead_facts: frozenset[tuple[str, str, str]] = frozenset()
    # the target file that states this IC beside others
    of: str = ""
    # metadata documents and IC file sections that stay written by hand in the IC file
    hand_documents: frozenset[str] = frozenset()
    hand_sections: frozenset[str] = frozenset()

    @property
    def ic(self) -> str:
        return f"ic/{self.family}.yaml"

    @property
    def part(self) -> str:
        return f"parts/{self.family}.facts.yaml"

    @property
    def rules(self) -> str:
        return f"rules/ctrlram-replace.{self.family}.yaml"


def _cascades(base: str, ic: str = "") -> list[str]:
    """The CtrlRAM Replace layouts of the NT51927 family, by its three chip counts."""
    shapes = ("fw132-twochip", "fw140-threechip", "fw141-single")
    views = ("full-flash-ctrlram-replace", "tp-work-212k")
    return [f"{ic or base}-ctrlram-{shape}-{view}" for shape in shapes for view in views]


# Layouts: Standard Merge, then CtrlRAM Replace by FW variant, shape and view, then the
# Customized Merge output.
_926 = "nt51926-ctrlram-"
PROOFS = [
    Proof(
        "nt51926",
        [
            "nt51926-standard-merge-256k",
            _926 + "fw141-tp-work-240k-ic-count2-nt51926-ctrlram-replace-fw141-runtime-cascade",
            _926 + "fw141-full-flash-256k-ctrlram-replace-ic-count2-nt51926-ctrlram-replace-fw141-runtime-cascade",
            _926 + "fw141-tp-work-240k-ic-count1-nt51926-ctrlram-replace-fw141-runtime-single",
            _926 + "fw141-full-flash-256k-ctrlram-replace-ic-count1-nt51926-ctrlram-replace-fw141-runtime-single",
            _926 + "fw200-tp-work-240k-ic-count2",
            _926 + "fw200-full-flash-256k-ctrlram-replace-ic-count2",
            _926 + "fw200-tp-work-240k-ic-count1",
            _926 + "fw200-full-flash-256k-ctrlram-replace-ic-count1",
            "logical-output",
        ],
        {"definitions/nt51926-normal-tp-fw-header.yaml"},
        dead_contract="nt51926-ctrlram-replace-fw141-cascade",
    ),
    Proof(
        "nt51923",
        [
            "nt51923-standard-merge-256k",
            "nt51923-ctrlram-fw141-cascade3-tp-work-240k",
            "nt51923-ctrlram-fw141-cascade3-full-flash-ctrlram-replace",
            "nt51923-ctrlram-fw141-single-tp-work-240k",
            "nt51923-ctrlram-fw141-single-full-flash-ctrlram-replace",
            "logical-output",
        ],
        {"definitions/nt51923-normal-tp-fw-header.yaml"},
    ),
    Proof(
        "nt51925",
        [
            "nt51925-standard-merge-256k",
            "nt51925-standard-merge-fw2-256k",
            "nt51925-ctrlram-fw141-cascade-tp-work-192k",
            "nt51925-ctrlram-fw141-cascade-full-flash-256k-ctrlram-replace",
            "nt51925-ctrlram-fw141-single-tp-work-192k",
            "nt51925-ctrlram-fw141-single-full-flash-256k-ctrlram-replace",
            "nt51925-ctrlram-fw200-cascade-tp-work-192k",
            "nt51925-ctrlram-fw200-cascade-full-flash-256k-ctrlram-replace",
            "nt51925-ctrlram-fw200-single-tp-work-192k",
            "nt51925-ctrlram-fw200-single-full-flash-256k-ctrlram-replace",
        ],
        {"definitions/nt51925-fwconfig-backup-envelope.yaml"},
        dead_facts=frozenset({("shared-regions-nf-ctrlram", "regions", "normal-slave-ctrlram")}),
    ),
    Proof(
        "nt51927",
        [
            "nt51927-standard-merge-256k-nt51927-standard-merge-gen-flash",
            *_cascades("nt51927"),
            "logical-output",
        ],
        {
            "parts/nt51927.tp-code.yaml",
            "parts/nt51927.dp-code.yaml",
            "definitions/nt51927-type927-tp-fw-header.yaml",
            "definitions/nt51927-fwconfig-backup-envelope.yaml",
        },
    ),
    Proof(
        "nt51917",
        [
            "nt51927-standard-merge-256k-nt51917-standard-merge-gen-flash-alias",
            *_cascades("nt51927"),
            "logical-output",
        ],
        set(),
        of="nt51927",
    ),
    Proof(
        "nt51928",
        [
            "nt51928-standard-merge-256k",
            "nt51928-standard-merge-512k",
            *_cascades("nt51928"),
            "logical-output",
        ],
        set(),
        of="nt51927",
    ),
    # Standard Merge only, one route and one layout per flash size; its rules file stays hand-written.
    Proof(
        "nt51928bt",
        [
            "nt51928bt-standard-merge-256k",
            "nt51928bt-standard-merge-512k",
            "nt51928bt-standard-merge-1024k",
        ],
        {"rules/standard-merge.nt51928bt.yaml"},
    ),
    # AB Merge, CtrlRAM Replace by shape and view, Standard Merge, AB Replace by bank choice, then
    # the Customized Merge output. One rule file holds the AB Replace rules of both ICs.
    Proof(
        "nt51950",
        [
            "nt51950-ab-merge-512k-ab-merge-banks",
            "nt51950-ab-merge-1024k-ab-merge-banks",
            "nt51950-ctrlram-fw1x-cascade-tp-work",
            "nt51950-ctrlram-fw1x-cascade-full-flash-ctrlram-replace",
            "nt51950-ctrlram-fw200-single-tp-work",
            "nt51950-ctrlram-fw200-single-full-flash-ctrlram-replace",
            "nt51950-standard-merge-256k",
            "nt51950-standard-merge-512k",
            "nt51950-standard-merge-1024k",
            "nt51950-ab-merge-512k-ab-replace-banks-b-and-both",
            "nt51950-ab-merge-1024k-ab-replace-banks-b-and-both",
            "nt51950-ab-merge-512k-ab-replace-banks-a",
            "nt51950-ab-merge-1024k-ab-replace-banks-a",
            "logical-output",
        ],
        {"definitions/field-nt51950-partial-family-ab-event-buffer.yaml"},
        # the AB Merge document, the shared DP perspective document and the DiffDLM policies
        hand_documents=frozenset({"nt51950-ab-merge", "nt51950-nt51951-dp-perspective"}),
        hand_sections=frozenset({"disclosure-postbuild"}),
    ),
    Proof(
        "nt51951",
        [
            "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks",
            "nt51951-standard-merge-512k",
            "nt51951-standard-merge-1024k",
            "nt51951-ctrlram-fw1x-cascade-tp-work",
            "nt51951-ctrlram-fw1x-cascade-full-flash-ctrlram-replace",
            "nt51951-ctrlram-fw200-single-tp-work",
            "nt51951-ctrlram-fw200-single-full-flash-ctrlram-replace",
            "nt51951-ab-merge-1024k-ab-replace-ic-count1-banks-b-and-both",
            "nt51951-ab-merge-1024k-ab-replace-ic-count2-banks-b-and-both",
            "nt51951-ab-merge-1024k-ab-replace-ic-count1-banks-a",
            "nt51951-ab-merge-1024k-ab-replace-ic-count2-banks-a",
            "logical-output",
        ],
        set(),
    ),
]


@pytest.fixture(scope="module", params=PROOFS, ids=lambda proof: proof.family)
def proof(request):
    return request.param


@pytest.fixture(scope="module")
def tree():
    documents = {}
    for folder in ("ic", "parts", "rules", "tools", "catalog", "definitions"):
        for path in sorted((IC_FILES / folder).glob("*.yaml")):
            name = path.relative_to(IC_FILES).as_posix()
            documents[name] = YamlDocument(name, path.read_bytes())
    expand_sources(documents)
    return {name: document.root.plain() for name, document in documents.items()}


def _tp_ic_count(step):
    """The TP IC count a step is written for, if any. One condition may stand without a list."""
    when = step.get("when", [])
    conditions = when if isinstance(when, list) else [when]
    return next((item["equals"] for item in conditions if item.get("fact") == "tp-ic-count"), None)


@pytest.fixture(scope="module")
def family(proof):
    member = proof.family.upper() if proof.of else ""
    return ic_targets.load_family(proof.of or proof.family, member=member)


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


def any_order(record, keys):
    return {key: members(value) if key in keys else value for key, value in record.items()}


def test_layouts_match(proof, tree, family):
    current = [flatten(layout, tree) for layout in tree[proof.ic]["layouts"]]
    generated = family.layout_records()
    written = {layout["id"]: layout for layout in current}
    assert members(layout["id"] for layout in current) == members(proof.layouts)
    assert members(layout["id"] for layout in generated) == members(proof.layouts)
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


def test_ic_sections_match(proof, tree, family):
    generated = family.ic_file()
    current = {k: v for k, v in tree[proof.ic].items() if k not in proof.hand_sections}
    assert len(current) == len(tree[proof.ic]) - len(proof.hand_sections)
    if proof.hand_documents:
        documents = current["metadata-families"]
        current["metadata-families"] = [
            item for item in documents if Path(item["source-path"]).stem not in proof.hand_documents
        ]
        assert len(current["metadata-families"]) == len(documents) - len(proof.hand_documents)
    assert sorted(generated) == sorted(current)
    for key in sorted(set(generated) - {"layouts", "rules", "aliases"}):  # layouts: above
        assert_same(generated[key], current[key])
    assert_same(members(generated.get("aliases", [])), members(current.get("aliases", [])))
    # a rule that names no contract takes its rule file's default
    defaults = {
        document["rule"]: document["default-contract"]
        for name, document in tree.items()
        if name.startswith("rules/") and "default-contract" in document
    }

    def stated(rules):
        return [
            rule if "contract" in rule else rule | {"contract": defaults[rule["rule"]]}
            for rule in rules
        ]

    assert_same(members(stated(generated["rules"])), members(stated(current["rules"])))


def test_tool_invocations_match(proof, tree, family):
    used = {
        item["run"]
        for layout in tree[proof.ic]["layouts"]
        for item in flatten(layout, tree)["integrity"]
        if "run" in item
    }
    current = [run for run in tree[TOOLS]["invocations"] if run["id"] in used]
    few, many = family.invocations()
    assert [run["id"] for run in few + many] == [run["id"] for run in current]
    for new, old in zip(few + many, current):
        assert_same(any_order(new, ANY_ORDER_IN_A_RUN), any_order(old, ANY_ORDER_IN_A_RUN))


def test_whole_files_match(proof, tree, family):
    generated = family.rule_documents() | family.route_documents() | family.definition_documents()
    kept = proof.hand_written | {proof.part, proof.ic}
    written = {name for name in tree if re.search(rf"{proof.family}(?![a-z0-9])", name)} - kept
    assert sorted(generated) == sorted(written)
    for name, document in generated.items():
        current = tree[name]
        if name == proof.rules and proof.dead_contract:
            assert f'"{proof.dead_contract}"' not in json.dumps(tree[proof.ic])
            assert current["default-contract"] == proof.dead_contract
            alive = [item for item in current["contracts"] if item["id"] != proof.dead_contract]
            current = current | {"contracts": alive, "default-contract": document["default-contract"]}
        assert sorted(document) == sorted(current), name
        for key, value in document.items():
            if key in ("plans", "routes"):
                assert_same(members(value), members(current[key]))
            elif key == "contracts":  # a contract extends one before it
                assert_same(
                    [any_order(item, ANY_ORDER_IN_A_CONTRACT) for item in value],
                    [any_order(item, ANY_ORDER_IN_A_CONTRACT) for item in current[key]],
                )
            else:
                assert_same(value, current[key])


def test_standard_merge_copies_what_the_target_states(proof, tree, family):
    """The Standard Merge plan is shared and written by hand: it has to do the stated steps."""
    records = {layout["id"]: layout for layout in family.layout_records()}
    rules = family.rules()
    plans = {
        item["id"]: item
        for name, document in tree.items()
        if name.startswith("rules/standard-merge")
        for item in document["plans"]
    }
    rows, target = family.target.dp, family.target
    stated = {  # None: the whole flash of the layout's size
        step.source: None
        if step.where == "dp-container"
        else (f"0x{rows[step.where].start:X}", f"0x{rows[step.where].end:X}")
        for step in target.standard_steps
        if step.operation != "windows"
    }
    # a windowed file: the windows a TP IC count chooses, which its conditional steps copy
    windowed = {f"{step.source}-input" for step in target.standard_steps if step.operation == "windows"}
    windows = [((f"0x{row[1]:X}", f"0x{row[2]:X}"), row[3]) for row in target.windows if row[3:]]
    checked_layouts = [name for name in proof.layouts if "standard-merge" in name]
    assert checked_layouts
    for name in checked_layouts:
        [rule] = [r for r in rules if r["variants"][0]["cases"][0]["use"] == name]
        [bound] = rule["plan-bindings"]
        plan = plans[bound["plan"]]
        spans = {region["id"]: (region["start"], region["end"]) for region in records[name]["regions"]}
        copied = [  # the last item: the TP IC count the step is written for, if any
            (
                step["from"]["space"],
                spans[step["from"]["region"]],
                spans[step["to"]["region"]],
                _tp_ic_count(step),
            )
            for step in plan["steps"]
        ]
        size = int(records[name]["size"], 16)  # a smaller flash leaves out the steps past its end
        whole = ("0x0", f"0x{size:X}")
        here = {
            source: span or whole
            for source, span in stated.items()
            if span is None or int(span[1], 16) <= size
        }
        assert sorted(item for item in copied if item[0] in windowed) == sorted(
            (space, span, span, count)
            for space in windowed
            for span, count in windows
            if int(span[1], 16) <= size
        )
        assert [item for item in copied if item[0] not in windowed] == [
            (f"{source}-input", span, span, None) for source, span in here.items()
        ]
        checked = {(item["from"]["space"], spans[item["from"]["region"]]) for item in plan["pre"]}
        warned = [source for source in target.warn_if_uniform if source in here]
        # of a file that is the whole flash, the DP code at its start is the part checked
        parts = dict(here)
        if target.container:
            code = rows["dp-code"]
            parts[target.container] = (f"0x{code.start:X}", f"0x{code.end:X}")
        assert checked == {(f"{source}-input", parts[source]) for source in warned}


def test_every_fact_of_the_part_reaches_a_layout(proof, tree):
    """What is left of the part file is its header: no record in it goes uncompared."""
    used = {
        (include.get("fact-set"), group, name)
        for layout in tree[proof.ic]["layouts"]
        for include in layout.get("include", [])
        if include["file"] == proof.part
        for group, refs in GROUP_REFS.items()
        for name in include.get(refs, [])
    }
    declared = {
        (fact_set["id"], group, record["id"])
        for fact_set in tree.get(proof.part, {"fact-sets": []})["fact-sets"]  # not every IC has one
        for group in GROUP_REFS
        for record in fact_set.get(group, [])
    }
    assert not proof.dead_facts & used
    assert declared - proof.dead_facts == used
