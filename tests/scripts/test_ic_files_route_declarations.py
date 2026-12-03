# Copyright (c) 2026. All rights reserved.
"""Negative controls for the IC-owned published association and provenance."""

import copy
import json
from pathlib import Path

import pytest

from scripts import check_ic_files as checker
from scripts import ic_files_route_declarations as declarations


ROOT = Path(__file__).resolve().parents[2]
BASE = ROOT / "profiles/ic-files"


@pytest.fixture(scope="module")
def sources():
    documents = {p.relative_to(BASE).as_posix(): checker.load_yaml(p)
                 for p in sorted((BASE / "catalog").glob("*.yaml"))}
    return (documents, checker.read(ROOT / "scripts/ic_files_routes.json"),
            checker.read(ROOT / "docs/contracts/canonical-capability-policy-v1.json")["routes"],
            checker.builtin_documents(), checker.dynamic_registrations())


def first_row(documents):
    return next(iter(documents.values()))["routes"][0]


def test_all_published_routes_are_owned_by_ic_declarations(sources):
    result = declarations.admit(*sources)
    assert len([r for r in result["routes"] if "routeId" in r]) == 94


@pytest.mark.parametrize("field", ["profile-version", "evidence-refs", "promotion"])
def test_changed_provenance_is_rejected(sources, field):
    documents = copy.deepcopy(sources[0])
    row = next(row for document in documents.values() for row in document["routes"]
               if row["workflow"] == "standard-merge")
    row["profiles"][0][field] = "changed"
    with pytest.raises(ValueError, match="Profile provenance differs from V2"):
        declarations.admit(documents, *sources[1:])


def test_changed_selection_is_rejected(sources):
    documents = copy.deepcopy(sources[0])
    first_row(documents)["selections"][0]["binding"] = "undeclared-binding"
    with pytest.raises(ValueError, match="Checked route selections differ"):
        declarations.admit(documents, *sources[1:])


def test_missing_route_is_rejected(sources):
    documents = copy.deepcopy(sources[0])
    next(iter(documents.values()))["routes"].pop()
    with pytest.raises(ValueError, match="94 exact canonical routes"):
        declarations.admit(documents, *sources[1:])


def test_extra_route_is_rejected(sources):
    documents = copy.deepcopy(sources[0])
    extra = copy.deepcopy(first_row(documents))
    extra["route-id"] = "undeclared-route"
    next(iter(documents.values()))["routes"].append(extra)
    with pytest.raises(ValueError, match="94 exact canonical routes"):
        declarations.admit(documents, *sources[1:])


def test_duplicate_route_is_rejected(sources):
    documents = copy.deepcopy(sources[0])
    next(iter(documents.values()))["routes"].append(copy.deepcopy(first_row(documents)))
    with pytest.raises(ValueError, match="Duplicate declared route id"):
        declarations.admit(documents, *sources[1:])


def required_fields(value, schema, path=()):
    if isinstance(value, dict):
        for key in schema.get("required", []):
            yield path, key
        for key, child in value.items():
            yield from required_fields(child, schema["properties"][key], (*path, key))
    elif isinstance(value, list) and value:
        yield from required_fields(value[0], schema["items"], (*path, 0))


SCHEMA = json.loads((BASE / "schema/routes.schema.json").read_text(encoding="utf-8"))
SAMPLE = checker.load_yaml(BASE / "catalog/routes-nt51925-part1.yaml")


@pytest.mark.parametrize("path,key", list(required_fields(SAMPLE, SCHEMA)))
def test_each_missing_required_field_is_rejected(path, key):
    document = copy.deepcopy(SAMPLE)
    target = document
    for part in path:
        target = target[part]
    del target[key]
    with pytest.raises(ValueError, match="schema check failed"):
        checker.fallback_schema_check(document, SCHEMA)


@pytest.mark.parametrize("path,key", list(required_fields(SAMPLE, SCHEMA)))
def test_each_mapping_rejects_unknown_fields(path, key):
    document = copy.deepcopy(SAMPLE)
    target = document
    for part in path:
        target = target[part]
    target["unknown-" + key] = True
    with pytest.raises(ValueError, match="schema check failed"):
        checker.fallback_schema_check(document, SCHEMA)


@pytest.mark.parametrize("value", [None, "invalid", "A" * 64, "0" * 63, "0" * 65])
def test_malformed_plan_fingerprint_is_rejected(sources, value):
    documents = copy.deepcopy(sources[0])
    first_row(documents)["selections"][0]["v2-plan-fingerprint"] = value
    with pytest.raises(ValueError, match="Missing or invalid V2 plan fingerprint"):
        declarations.admit(documents, *sources[1:])


def test_missing_plan_fingerprint_is_rejected(sources):
    documents = copy.deepcopy(sources[0])
    del first_row(documents)["selections"][0]["v2-plan-fingerprint"]
    with pytest.raises(ValueError, match="Missing or invalid V2 plan fingerprint"):
        declarations.admit(documents, *sources[1:])
