# Copyright (c) 2026 MSP/FW3. All rights reserved.
"""Vendor declaration admission and preservation of the frozen route semantics."""

from __future__ import annotations

import copy
import json
from pathlib import Path
import subprocess

import pytest

from scripts import check_ic_files as checker
from scripts import ic_files_vendor_options as vendors


ROOT = Path(__file__).resolve().parents[2]
BASE = "e6cf1d0160fecc0bae7c1ed7c802425dbf3d690f"
DECLARATION = "catalog/vendor-options.yaml"
# ADR 0099 retired General Replace after BASE was frozen.
RETIRED_WORKFLOW = "general-replace"
# Item 46 renamed General Merge to Customized Merge after BASE was frozen. The route ID carries the name length.
RENAMED = (("13-general-merge", "16-customized-merge"), ("general-merge", "customized-merge"),
           ("General Merge", "Customized Merge"))


def renamed(raw):
    for old, new in RENAMED:
        raw = raw.replace(old.encode(), new.encode())
    return raw


def removal_only(current, frozen):
    """True when current equals frozen with some mapping keys or list items removed."""
    if isinstance(current, dict) and isinstance(frozen, dict):
        return current.keys() <= frozen.keys() and all(removal_only(current[key], frozen[key]) for key in current)
    if isinstance(current, list) and isinstance(frozen, list):
        remaining = iter(frozen)
        return all(any(removal_only(item, candidate) for candidate in remaining) for item in current)
    return current == frozen


def comparable(document):
    """Reads embedded family JSON as data. Its content hash follows the JSON."""
    document = copy.deepcopy(document)
    for family in document.get("metadata-families", []):
        family["document-json"] = json.loads(family["document-json"])
        del family["source-content-hash"]
    return document


def catalog_routes(documents):
    return [route for path, document in documents.items() if path.startswith("catalog/")
            for route in document["routes"]]


@pytest.fixture(scope="module")
def tree():
    return checker.Tree(checker.HERE)


def test_declared_routes_are_exactly_standard_merge(tree):
    assert vendors.validate(tree, checker.require) == 1
    declaration = tree.documents[DECLARATION]
    capability, = declaration["vendor-capabilities"]
    assert declaration["vendors"] == [{"id": "inx", "kind": "panel-maker", "display-name": "INX"}]
    routes = [route for path, document in tree.documents.items()
              if path.startswith("catalog/") for route in document["routes"]]
    assert set(capability["route-refs"]) == {route["route-id"] for route in routes if route["workflow"] == "standard-merge"}
    assert len(capability["route-refs"]) == 15


@pytest.mark.parametrize("field,value,message", [
    ("vendor", "unknown", "Unknown vendor"),
    ("method-table", "tools/missing.yaml", "Unknown vendor method table"),
    ("run", "unknown", "Unknown vendor footer run"),
    ("route-refs", ["unknown"], "Unknown vendor route"),
])
def test_unknown_references_fail_closed(tree, field, value, message):
    changed = copy.deepcopy(tree)
    changed.documents[DECLARATION]["vendor-capabilities"][0][field] = value
    with pytest.raises(ValueError, match=message):
        vendors.validate(changed, checker.require)


@pytest.mark.parametrize("workflow", ["ab-merge", "ctrlram-replace"])
def test_unsupported_workflows_fail_closed(tree, workflow):
    changed = copy.deepcopy(tree)
    route = next(route for path, document in tree.documents.items() if path.startswith("catalog/")
                 for route in document["routes"] if route["workflow"] == workflow)
    changed.documents[DECLARATION]["vendor-capabilities"][0]["route-refs"] = [route["route-id"]]
    with pytest.raises(ValueError, match="must be Standard Merge"):
        vendors.validate(changed, checker.require)


def test_absent_declarations_offer_nothing(tree):
    changed = copy.deepcopy(tree)
    del changed.documents[DECLARATION]
    assert vendors.validate(changed, checker.require) == 0


@pytest.mark.parametrize("fallback", [False, True])
def test_schema_rejects_unknown_vendor_kind_capability_and_method(tree, fallback):
    from jsonschema import Draft202012Validator, ValidationError
    schema = checker.read(checker.HERE / "schema/routes.schema.json")
    for field, value in [("kind", "unknown"), ("type", "unknown")]:
        declaration = copy.deepcopy(tree.documents[DECLARATION])
        declaration["vendors" if field == "kind" else "vendor-capabilities"][0][field] = value
        with pytest.raises(ValueError if fallback else ValidationError):
            if fallback:
                checker.fallback_schema_check(declaration, schema)
            else:
                Draft202012Validator(schema).validate(declaration)
    methods = copy.deepcopy(tree.documents["tools/integrity-methods.yaml"])
    methods["methods"][0]["algorithm"] = "unknown"
    schema = checker.read(checker.HERE / "schema/tool.schema.json")
    if fallback:
        with pytest.raises(ValueError):
            checker.fallback_schema_check(methods, schema)
    else:
        from jsonschema import Draft202012Validator, ValidationError
        with pytest.raises(ValidationError):
            Draft202012Validator(schema).validate(methods)


def test_every_existing_semantic_source_and_resolved_route_matches_frozen_base(tree):
    baseline = copy.deepcopy(tree)
    del baseline.documents[DECLARATION]
    frozen = {}
    for path in baseline.documents:
        frozen_path = path.replace("customized-merge", "general-merge")
        raw = subprocess.run(["git", "show", f"{BASE}:profiles/ic-files/{frozen_path}"], cwd=ROOT,
                             capture_output=True, check=True).stdout
        frozen[path] = checker.YamlDocument(path, renamed(raw))
    checker.expand_sources(frozen)
    frozen = {path: document.root.plain() for path, document in frozen.items()}
    # Item 45 changes only Standard Merge blank fill; frozen V2 data stays immutable.
    fill_pins = {
        "4e92a4ee286b6dbd3aa000bacfd199e750cd2576a92b08b2ec7577ac20eb3eae":
            "5c5d21b6b8c41093e2242bc0f791b3975d1282a8f030a82f6583c47ffebf743b",
        "f46d18fc383bc34c45c2b8a8a3631eeb4c8450f397f1804f7d8438220b43947a":
            "54eb2ce415d2d889bc80a2f4c582e2e740e2fb980e7657b8fc683f8997edf5aa",
        "830cd2bad7aa8e63c140788c16e78395cf702a4a220c4e682aa846db6dcc9d13":
            "7317a49f7cfa90971dac60e9cf10ffb285a164b550c4c299c20d243cfa44dfe7",
        "661c5c5a583e6dbf1186ead8eab2275e0d910b281b8ec815d42dbc9391b217d9":
            "344ed18c8f90265845728dcf4d857e4c748187973cf839174d815c1c5a1affd9",
        "b27dcd24b75355beaba75405e0e36ba6de40d829ddbace9b7daebb0e9543ec63":
            "cb530b383b7bc0056093970c310bbbf217eb8b4ffb82a8b215d536bf25353761",
    }
    standard = frozen["rules/standard-merge.yaml"]
    changed_plans = [plan for plan in standard["plans"] if plan["initial"].get("fill") == "0x0"]
    assert len(changed_plans) == 3
    for plan in changed_plans:
        assert plan["kind"] == "standard-merge"
        plan["initial"]["fill"] = "0xFF"
    changed_pins = 0
    for route in catalog_routes(frozen):
        for selection in route["selections"]:
            if selection["v2-plan-fingerprint"] in fill_pins:
                assert route["workflow"] == "standard-merge"
                selection["v2-plan-fingerprint"] = fill_pins[selection["v2-plan-fingerprint"]]
                changed_pins += 1
    assert changed_pins == 11
    for path, document in frozen.items():
        assert removal_only(comparable(baseline.documents[path]), comparable(document)), path
    routes = catalog_routes(baseline.documents)
    retired = [route for route in catalog_routes(frozen) if route["workflow"] == RETIRED_WORKFLOW]
    assert [route for route in catalog_routes(frozen) if route["workflow"] != RETIRED_WORKFLOW] == routes
    assert len(retired) == 1
    baseline.layout_cache = {}
    assert len(routes) == 93
    for route in routes:
        for selection in route["selections"]:
            arguments = (selection["file"], selection["binding"], selection["facts"])
            assert baseline.resolve(*arguments) == tree.resolve(*arguments), route["route-id"]
