# Copyright (c) 2026. All rights reserved.
"""Negative controls for every migrated disclosure declaration."""

import copy
import json
from pathlib import Path

import pytest

from scripts import check_ic_files as checker
from scripts import ic_files_disclosure as disclosure

ROOT = Path(__file__).resolve().parents[2]
BASE = ROOT / "profiles/ic-files"


@pytest.fixture(scope="module")
def documents():
    return {p.relative_to(BASE).as_posix(): checker.load_yaml(p)
            for folder in ("ic", "catalog", "rules") for p in sorted((BASE / folder).glob("*.yaml"))}


def validate(documents):
    rules = {doc["rule"]: doc for path, doc in documents.items() if path.startswith("rules/")}
    disclosure.validate(documents, ROOT, checker.resolve_view_contracts(rules))


def test_complete_disclosure_declarations_match_migration_owners(documents):
    validate(documents)


@pytest.mark.parametrize("template", ["nt51951-standard-merge-256k", "nt51951-standard-merge-1024k",
                                   "nt51950-standard-merge-256k"])
def test_retired_envelope_summary_rejects_every_template_other_than_kept_one(documents, template):
    changed = copy.deepcopy(documents)
    layout = next(layout for layout in changed["ic/nt51951.yaml"]["layouts"]
                  if layout["id"] == "nt51951-standard-merge-512k")
    layout["source-envelope"]["template-map"] = template
    with pytest.raises(AssertionError, match=r"^Disclosure\.ProfileSummaryDeclarations\.Representative$"):
        validate(changed)


@pytest.mark.parametrize("slot_id", ["tp-a-input", "dp-ab-input"])
def test_contract_input_without_binding_is_rejected(documents, slot_id):
    changed = copy.deepcopy(documents)
    contract = next(c for c in changed["rules/ab-merge.nt51950.yaml"]["contracts"]
                    if c["id"] == "nt51950-ab-merge")
    bindings = contract["bindings"]
    assert sum(binding["input"] == slot_id for binding in bindings) == 1
    bindings[:] = [binding for binding in bindings if binding["input"] != slot_id]
    with pytest.raises(ValueError, match="Unbound contract input nt51950-ab-merge:" + slot_id):
        validate(changed)


def test_missing_single_summary_member_is_rejected(documents):
    changed = copy.deepcopy(documents)
    summaries = changed["ic/nt51950.yaml"]["disclosure"][0]["profile-summaries"]
    summaries[:] = [s for s in summaries if s["profile-id"] != "nt51950-ab-merge-cascade"]
    assert len(summaries) == 2
    with pytest.raises(AssertionError, match="Disclosure.ProfileSummaryDeclarations"):
        validate(changed)


@pytest.mark.parametrize("field,reason", [
    ("number-choice-profiles", "NumberChoiceDeclarations"),
    ("dp-perspective", "DpPerspectiveDeclaration"),
    ("profile-summaries", "ProfileSummaryDeclarations"),
])
def test_each_missing_disclosure_fact_is_rejected(documents, field, reason):
    changed = copy.deepcopy(documents)
    del changed["ic/nt51923.yaml"]["disclosure"][0][field]
    with pytest.raises(AssertionError, match=reason):
        validate(changed)


@pytest.mark.parametrize("field,value,reason", [
    ("number-choice-profiles", ["missing"], "NumberChoiceDeclarations"),
    ("dp-perspective", True, "DpPerspectiveDeclaration"),
    ("profile-summaries", [], "ProfileSummaryDeclarations"),
])
def test_each_wrong_disclosure_fact_is_rejected(documents, field, value, reason):
    changed = copy.deepcopy(documents)
    changed["ic/nt51923.yaml"]["disclosure"][0][field] = value
    with pytest.raises(AssertionError, match=reason):
        validate(changed)


@pytest.mark.parametrize("field", ["route-id", "selection-id", "profile-id", "workflow", "summary-kind"])
def test_each_wrong_summary_reference_is_rejected(documents, field):
    changed = copy.deepcopy(documents)
    changed["ic/nt51923.yaml"]["disclosure"][0]["profile-summaries"][0][field] = "missing"
    with pytest.raises(AssertionError, match="ProfileSummaryDeclarations"):
        validate(changed)


def test_source_envelope_ab_summaries_are_compiled_and_refuse_declaration(documents):
    for ic, profile_id in (("nt51950", "nt51950-ab-merge"), ("nt51950", "nt51950-ab-merge-cascade"),
                           ("nt51951", "nt51951-ab-merge")):
        changed = copy.deepcopy(documents)
        summary = next(s for row in changed[f"ic/{ic}.yaml"]["disclosure"]
                       for s in row["profile-summaries"] if s["profile-id"] == profile_id)
        assert summary["summary-kind"] == "compiled"
        summary["summary-kind"] = "declaration"
        with pytest.raises(AssertionError, match="Disclosure.ProfileSummaryDeclarations.Kind"):
            validate(changed)


def test_missing_postbuild_envelope_is_rejected(documents):
    changed = copy.deepcopy(documents)
    del changed["ic/nt51950.yaml"]["disclosure-postbuild"]
    with pytest.raises(AssertionError, match="PostbuildEnvelope"):
        validate(changed)


@pytest.mark.parametrize("field", ["source-content-hash", "document-json"])
def test_wrong_postbuild_envelope_is_rejected(documents, field):
    changed = copy.deepcopy(documents)
    changed["ic/nt51950.yaml"]["disclosure-postbuild"][field] = "wrong"
    with pytest.raises(AssertionError, match="PostbuildEnvelope"):
        validate(changed)


def test_every_existing_summary_binding_retains_its_frozen_selection(documents):
    frozen = json.loads((ROOT / "scripts/ic_files_routes.json").read_text(encoding="utf-8"))
    old_routes = {route["routeId"]: route for route in frozen["routes"] if "routeId" in route}
    routes = {route["route-id"]: route for path, doc in documents.items()
              if path.startswith("catalog/") for route in doc["routes"]}
    rules = {doc["rule"]: doc for path, doc in documents.items() if path.startswith("rules/")}
    contracts = checker.resolve_view_contracts(rules)
    summaries = [summary for path, doc in documents.items() if path.startswith("ic/")
                 for row in doc.get("disclosure", []) for summary in row["profile-summaries"]]
    assert summaries
    for summary in summaries:
        route = copy.deepcopy(routes[summary["route-id"]])
        route["selections"].reverse()
        selected = disclosure.default_selection(documents, route, summary["selection-id"], contracts)
        old = [selection for selection in old_routes[summary["route-id"]]["selections"]
               if selection["binding"] == summary["selection-id"]]
        assert len(old) == 1
        if route['ic'] == 'NT51951' and selected['layout'] == 'nt51951-standard-merge-256k':
            old[0] = dict(old[0], plan='standard-merge-for-nt51951-with-ldc')
        assert {key: value for key, value in selected.items() if key != "v2-plan-fingerprint"} == old[0]


@pytest.mark.parametrize("mutation", ["absent", "ambiguous"])
def test_two_selections_without_unique_declared_default_are_refused(documents, mutation):
    changed = copy.deepcopy(documents)
    route = next(route for doc in changed.values() for route in doc.get("routes", [])
                 if route["ic"] == "NT51919" and route["workflow"] == "ab-merge")
    assert len(route["selections"]) == 2
    for selection in route["selections"]:
        selection["facts"].pop("dp-ab-input", None)
        if mutation == "ambiguous":
            selection["facts"]["dp-ab-input"] = "present"
    with pytest.raises(AssertionError, match="Disclosure.ProfileSummaryDeclarations.Selection"):
        validate(changed)
