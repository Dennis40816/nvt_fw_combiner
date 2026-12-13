# Copyright (c) 2026 MSP/FW3. All rights reserved.
"""Vendor declaration admission and preservation of the frozen route semantics."""

from __future__ import annotations

import copy
from pathlib import Path
import subprocess

import pytest

from scripts import check_ic_files as checker
from scripts import ic_files_vendor_options as vendors


ROOT = Path(__file__).resolve().parents[2]
BASE = "e6cf1d0160fecc0bae7c1ed7c802425dbf3d690f"
DECLARATION = "catalog/vendor-options.yaml"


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


@pytest.mark.parametrize("workflow", ["ab-merge", "general-replace", "ctrlram-replace"])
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
        raw = subprocess.run(["git", "show", f"{BASE}:profiles/ic-files/{path}"], cwd=ROOT,
                             capture_output=True, check=True).stdout
        frozen[path] = checker.YamlDocument(path, raw)
    checker.expand_sources(frozen)
    for path, document in frozen.items():
        assert document.root.plain() == baseline.documents[path], path
    baseline.layout_cache = {}
    routes = [route for path, document in baseline.documents.items() if path.startswith("catalog/")
              for route in document["routes"]]
    assert len(routes) == 94
    for route in routes:
        for selection in route["selections"]:
            arguments = (selection["file"], selection["binding"], selection["facts"])
            assert baseline.resolve(*arguments) == tree.resolve(*arguments), route["route-id"]
