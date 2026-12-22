"""Regressions for complete version equivalence and located authoring."""

from __future__ import annotations

import ast
import copy
import inspect
import sys

import pytest
from jsonschema import Draft202012Validator

from test_ic_files_profile_checks import IC_FILES, checker as checker


def test_comparison_has_no_second_tree_state_builder(checker):
    source = ast.parse(inspect.getsource(checker.version_checks.compare_base))
    state_writes = sum(
        isinstance(node, ast.Attribute)
        and isinstance(node.ctx, ast.Store)
        and node.attr
        in {"documents", "parts", "defs", "tools", "invocations", "layout_cache"}
        for node in ast.walk(source)
    )
    assert state_writes <= 0


@pytest.mark.parametrize("side", ["current", "base"])
def test_comparison_refuses_changed_bank_offset_on_either_side(
    checker, monkeypatch, side
):
    # Reuse the real loader so both raw parameters and resolved commands change.
    monkeypatch.setitem(sys.modules, "check_ic_files", checker)
    load_documents = checker.load_documents

    def changed_tool(path):
        documents = load_documents(path)
        current = path == IC_FILES
        if current == (side == "current"):
            document = documents["tools/legacy-combiner.yaml"]
            next(p for p in document["parameters"] if p["id"] == "b-offset-0x40000")[
                "b-offset"
            ] = "0x50000"
        return documents

    monkeypatch.setattr(checker, "load_documents", changed_tool)
    with pytest.raises(ValueError, match="Expanded model changed") as error:
        checker.version_checks.compare_base("HEAD")
    assert "invocations" in str(error.value)
    assert "b-offset" in str(error.value)


@pytest.mark.parametrize("kind", ["ic", "part"])
@pytest.mark.parametrize("keys", [("space",), ("region",), ("space", "region")])
def test_shorthand_refuses_misplaced_outer_location_keys(checker, kind, keys):
    path = IC_FILES / "schema" / f"{kind}.schema.json"
    schema = checker.read(path)
    resolver = checker.Schemas(path.parent)
    for name, definition in list(schema.get("$defs", {}).items()):
        if "$ref" in definition and not definition["$ref"].startswith("#"):
            schema["$defs"][name] = resolver.resolve(definition, path)[0]
    field = {
        "id": "dpcmi",
        "definition": "dpcmi",
        "required": False,
        "at": {
            "space": "dp-input",
            "region": "dp-code",
            "offset": "0x1C",
            "length": "0x3",
        },
    }
    validator = Draft202012Validator(
        {"$ref": "#/$defs/located", "$defs": schema["$defs"]}
    )
    validator.validate(field)
    for key in keys:
        field[key] = "misplaced-location"
    assert list(validator.iter_errors(field))
    version = {"id": "dpcmi", "version": "dp.initial-code.a", "space": "dp-input"}
    validator.validate(version)
    validator.validate({**version, "region": "dp-code"})


@pytest.mark.parametrize("capacity_specific", [False, True])
def test_selected_version_resolves_region_relative_anchor(checker, capacity_specific):
    tree = checker.Tree(IC_FILES)
    file, layout_id = "ic/nt51951.yaml", "nt51951-standard-merge-512k"
    expected = copy.deepcopy(tree.layout(file, layout_id))
    field = next(
        f
        for facts in tree.parts["parts/nt51951.facts.yaml"]["fact-sets"]
        for f in facts.get("fields", [])
        if f["id"] == "nt51951-dpcmi-standard-merge"
    )
    branch = field["at"]["cases"][0]
    branch["anchor"] = {
        "space": "dp-input",
        "region": "dp-container",
        "offset": "0x5000",
        "length": "0x1000",
    }
    next(f for f in expected["fields"] if f["id"] == field["id"])["at"]["cases"][0][
        "anchor"
    ] = branch["anchor"]
    if capacity_specific:
        source = tree.documents[file]["version-info"]["dp"]["initial-code"]
        source["at"] = {"0x80000": source["at"], "0x100000": {"a": "0x70016"}}
    tree.layout_cache.clear()
    expanded = tree.layout(file, layout_id)
    result = next(f for f in expanded["fields"] if f["id"] == field["id"])["at"][
        "cases"
    ][0]
    assert result["result"] == {"space": "dp-input", "start": "0x5016", "end": "0x5019"}
    assert expanded == expected
