# Copyright (c) 2026. All rights reserved.
"""The Standard Merge plans are written by hand: they do the steps the target files state (N-70)."""

from pathlib import Path

import pytest

from scripts import ic_targets
from scripts.ic_files import YamlDocument, expand_sources


RULES = Path(__file__).resolve().parents[2] / "profiles/ic-files/rules"


def _built_files() -> list[tuple[str, str]]:
    """Each IC file the build generates, as (target, member), as ic_targets.built_documents does."""
    found = []
    for name in ic_targets.read(ic_targets.ROOT / "shared.compat.yaml")["built-families"]:
        stated = ic_targets.read(ic_targets.ROOT / f"{name}.target.yaml")
        others = stated["ics"][1:] if "nf-file" in stated.get("postbuild", {}) else []
        found += [(name, member) for member in ["", *others]]
    return found


def _tp_ic_count(step):
    """The TP IC count a step is written for, if any. One condition may stand without a list."""
    when = step.get("when", [])
    conditions = when if isinstance(when, list) else [when]
    return next((item["equals"] for item in conditions if item.get("fact") == "tp-ic-count"), None)


@pytest.fixture(scope="module")
def plans():
    documents = {}
    for path in sorted(RULES.glob("standard-merge*.yaml")):
        name = f"rules/{path.name}"
        documents[name] = YamlDocument(name, path.read_bytes())
    expand_sources(documents)
    return {item["id"]: item for document in documents.values() for item in document.root.plain()["plans"]}


@pytest.mark.parametrize(
    "target_name, member", _built_files(), ids=[(member or name).lower() for name, member in _built_files()]
)
def test_standard_merge_copies_what_the_target_states(plans, target_name, member):
    family = ic_targets.load_family(target_name, member=member)
    records = {layout["id"]: layout for layout in family.layout_records()}
    rules = family.rules()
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
    checked_layouts = [name for name in records if "standard-merge" in name]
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
