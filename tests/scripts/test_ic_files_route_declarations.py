# Copyright (c) 2026. All rights reserved.
"""Negative controls for the IC-owned published association and provenance."""

import copy
import json
from pathlib import Path

import pytest

from scripts import check_ic_files as checker
from scripts import ic_files_route_declarations as declarations
from scripts import ic_files_static_trace as static_trace


ROOT = Path(__file__).resolve().parents[2]
BASE = ROOT / "profiles/ic-files"


@pytest.fixture(scope="module")
def sources():
    documents = {path: doc for path, doc in sorted(checker.load_documents(BASE).items())
                 if path.startswith(("catalog/", "rules/", "ic/", "definitions/"))}
    return (documents, checker.read(ROOT / "scripts/ic_files_routes.json"),
            checker.read(ROOT / "docs/contracts/canonical-capability-policy-v1.json")["routes"],
            checker.builtin_documents(), checker.dynamic_registrations())


def first_routes(documents):
    return next(document["routes"] for document in documents.values() if document.get("routes"))


def test_all_published_routes_are_owned_by_ic_declarations(sources):
    result = declarations.admit(*sources)
    assert len([r for r in result["routes"] if "routeId" in r]) == 93


@pytest.mark.parametrize("map_id", ["nt51951-standard-merge-512k", "nt51951-standard-merge-1024k"])
def test_nt51951_ldc_version_is_a_profile_native_metadata_binding(sources, map_id):
    profile = next(profile for profile in sources[3]
                   if profile.get("profileId") == "nt51951-standard-merge-dp-perspective")
    binding = next(binding for binding in declarations.metadata_value(profile, map_id)
                   if binding["binding-id"] == "ldc-version-display")
    assert binding["space-id"] == "ldc-input"
    assert binding["structure-id"] == "ldc-version"
    assert binding["purposes"] == ["display", "version", "output-naming"]
    assert not any(binding["binding-id"] == "ldc-version-display"
                   for binding in declarations.metadata_value(profile, "nt51951-standard-merge-256k"))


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
    first_routes(documents)[0]["selections"][0]["binding"] = "undeclared-binding"
    with pytest.raises(ValueError, match="Checked route selections differ"):
        declarations.admit(documents, *sources[1:])


def test_missing_route_is_rejected(sources):
    documents = copy.deepcopy(sources[0])
    first_routes(documents).pop()
    with pytest.raises(ValueError, match="93 exact canonical routes"):
        declarations.admit(documents, *sources[1:])


def test_extra_route_is_rejected(sources):
    documents = copy.deepcopy(sources[0])
    routes = first_routes(documents)
    extra = copy.deepcopy(routes[0])
    extra["route-id"] = "undeclared-route"
    routes.append(extra)
    with pytest.raises(ValueError, match="93 exact canonical routes"):
        declarations.admit(documents, *sources[1:])


def test_duplicate_route_is_rejected(sources):
    documents = copy.deepcopy(sources[0])
    routes = first_routes(documents)
    routes.append(copy.deepcopy(routes[0]))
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
SAMPLE = checker.load_documents(BASE)["catalog/routes-nt51925-part1.yaml"]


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
    first_routes(documents)[0]["selections"][0]["v2-plan-fingerprint"] = value
    with pytest.raises(ValueError, match="Missing or invalid V2 plan fingerprint"):
        declarations.admit(documents, *sources[1:])


def test_missing_plan_fingerprint_is_rejected(sources):
    documents = copy.deepcopy(sources[0])
    del first_routes(documents)[0]["selections"][0]["v2-plan-fingerprint"]
    with pytest.raises(ValueError, match="Missing or invalid V2 plan fingerprint"):
        declarations.admit(documents, *sources[1:])


@pytest.mark.parametrize("ic,layout", [
    ("NT51925", "nt51925-standard-merge-256k"),
    ("NT51925", "nt51925-standard-merge-fw2-256k"),
    ("NT51928", "nt51928-standard-merge-256k"),
    ("NT51928", "nt51928-standard-merge-512k"),
    *[(ic, f"{ic.lower()}-standard-merge-{size}k")
      for ic in ("NT51950", "NT51951") for size in (256, 512, 1024)],
])
def test_standard_publication_trace_matches_each_compiled_layout(sources, ic, layout):
    row, _, plan, facts = standard_layout(sources, ic, layout)
    steps = [step for stage in ("pre", "steps", "post") for step in plan[stage]
             if checker.matches(step.get("when", []), facts)]
    source = next(profile for profile in sources[3]
                  if profile.get("profileId") == row["profiles"][0]["profile-id"])
    operations = {item["operationId"]: item for item in source["operations"]}
    trace = row["profiles"][0].get("static-trace")
    assert trace is not None, row["route-id"]
    actual = [(item["operation-id"], item["sequence"], item["reason"])
              for item in trace["operations"] if layout in item.get("layouts", [layout])]
    if any(step["kind"] == "overlay" for step in steps):
        assert [step["id"] for step in steps
                if step["kind"] not in ("initialize", "check-non-uniform")] == ["overlay-selected-inputs"]
        expected = [("overlay-selected-inputs", 100,
                     "Exclusive merge of all selected immutable inputs at their own addresses.")]
        # Copy steps of an optional input stay in the published trace although the default facts
        # omit that input. The built-in profile has no such operation, so only their order is pinned.
        optional = [step["id"] for step in optional_input_steps(plan, facts)]
        assert [item[0] for item in actual[1:]] == optional
        assert all(100 < item[1] and item[2] for item in actual[1:])
        assert [item[1] for item in actual] == sorted(item[1] for item in actual)
        expected += actual[1:]
    else:
        expected = [(step["id"], operations[step["id"]]["sequence"], operations[step["id"]]["reason"])
                    for step in steps if step["kind"] not in ("initialize", "check-non-uniform")]
        optional = [step["id"] for step in optional_input_steps(plan, facts)]
        assert [item[0] for item in actual[len(expected):]] == optional
        assert all(200 < item[1] and item[2] for item in actual[len(expected):])
        expected += actual[len(expected):]
    assert actual == expected
    validations = {item["issueCode"]: item for item in source.get("validations", [])}
    expected_validations = [
        (validations[step["diagnostic"]]["ruleId"], step["diagnostic"],
         validations[step["diagnostic"]]["viewId"])
        for step in steps if step["kind"] == "check-non-uniform"]
    # Only the 256k plan keeps the optional LDC plausibility warning; 512k and 1024k paste fixed windows.
    if ic == 'NT51951' and layout == 'nt51951-standard-merge-256k':
        expected_validations.append(('ldc-content-plausibility', 'LDC_UNIFORM_CONTENT_WARNING', 'ldc-source'))
    assert [(item["rule-id"], item["issue-code"], item["view-id"])
            for item in trace["validations"] if layout in item.get("layouts", [layout])] == expected_validations


def optional_input_steps(plan, facts):
    """Return the copy steps that run only when an optional input is present."""
    for stage in ("pre", "steps", "post"):
        for step in plan[stage]:
            when = step.get("when", [])
            terms = when if isinstance(when, list) else [when]
            if (step["kind"] == "copy" and any(term.get("kind") == "present" for term in terms)
                    and not checker.matches(when, facts)):
                yield step


def standard_layout(sources, ic, layout):
    documents = sources[0]
    row = next(row for document in documents.values() for row in document.get("routes", [])
               if row["ic"] == ic and row["workflow"] == "standard-merge"
               and any(selection["layout"] == layout for selection in row["selections"]))
    selection = next(item for item in row["selections"] if item["layout"] == layout)
    rules = next(doc for doc in documents.values() if doc.get("rule") == selection["rule"])
    plan = next(plan for plan in rules["plans"] if plan["id"] == selection["plan"])
    facts = {"setting." + item["id"]: item["default"] for item in plan["settings"]
             if "default" in item}
    facts.update(selection["facts"])
    return row, selection, plan, facts


@pytest.mark.parametrize("field", ["operations", "validations"])
@pytest.mark.parametrize("mutation", ["missing", "wrong", "extra", "duplicate", "unscoped"])
def test_layout_scope_must_match_exact_v2_plan_membership(sources, field, mutation):
    documents = copy.deepcopy(sources[0])
    row = next(row for document in documents.values() for row in document.get("routes", [])
               if row["ic"] == "NT51928" and row["workflow"] == "standard-merge")
    entry = next(item for item in row["profiles"][0]["static-trace"][field] if "layouts" in item)
    if mutation == "missing":
        del entry["layouts"]
    elif mutation == "wrong":
        entry["layouts"] = [row["selections"][0]["layout"]]
    elif mutation == "extra":
        entry["layouts"].append("undeclared-layout")
    elif mutation == "duplicate":
        entry["layouts"] *= 2
    else:
        entry["layouts"] = []
    with pytest.raises(ValueError, match="Profile provenance differs from V2"):
        declarations.admit(documents, *sources[1:])


@pytest.mark.parametrize("field", ["operations", "validations"])
@pytest.mark.parametrize("size,mutation", [(256, "missing"), (512, "missing"),
                                         (256, "extra"), (512, "extra"),
                                         (256, "scope"), (512, "scope")])
def test_checker_requires_every_compiled_and_declared_layout_entry(sources, field, size, mutation):
    row, selection, plan, facts = standard_layout(sources, "NT51928", f"nt51928-standard-merge-{size}k")
    row = copy.deepcopy(row)
    entries = row["profiles"][0]["static-trace"][field]
    if mutation == "missing":
        entries.pop(0)
    elif mutation == "extra":
        extra = copy.deepcopy(entries[0])
        extra["operation-id" if field == "operations" else "issue-code"] = "undeclared-entry"
        entries.append(extra)
    else:
        entries[2]["layouts"] = ["nt51928-standard-merge-256k"]
    layout = next(layout for layout in sources[0][selection["file"]]["layouts"]
                  if layout["id"] == selection["layout"])
    with pytest.raises(ValueError, match="StaticTrace.* membership differs"):
        static_trace.check_membership(row, layout, plan, facts, checker.matches)
