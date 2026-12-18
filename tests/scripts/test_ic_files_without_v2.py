# Copyright (c) 2026. All rights reserved.
"""The named path for ICs without V2 data must not loosen any check of the other ICs."""

import copy
import hashlib
import json
from pathlib import Path

import pytest

from scripts import check_ic_files as checker
from scripts import ic_files_metadata_envelopes as metadata
from scripts import ic_files_route_declarations as declarations


ROOT = Path(__file__).resolve().parents[2]
IC = "NT00000"
ROUTE_ID = "synthetic-standard-merge-route"


@pytest.fixture(scope="module")
def sources():
    documents = {path: doc for path, doc in sorted(checker.load_documents(ROOT / "profiles/ic-files").items())
                 if path.startswith(("catalog/", "rules/", "ic/", "definitions/"))}
    return (documents, checker.read(ROOT / "scripts/ic_files_routes.json"),
            checker.read(ROOT / "docs/contracts/canonical-capability-policy-v1.json")["routes"],
            checker.builtin_documents(), checker.dynamic_registrations())


@pytest.fixture
def listed(monkeypatch):
    monkeypatch.setattr(metadata, "ICS_WITHOUT_V2", metadata.ICS_WITHOUT_V2 | {IC})


def synthetic(sources):
    """Add one synthetic route and policy row, copied from the shape of a published one."""
    documents, policy = copy.deepcopy(sources[0]), copy.deepcopy(sources[2])
    document = next(doc for path, doc in documents.items() if path.startswith("catalog/routes-nt51950"))
    row = copy.deepcopy(next(row for row in document["routes"] if row["workflow"] == "standard-merge"))
    row["ic"] = IC
    row["route-id"] = ROUTE_ID
    row["profiles"] = row["profiles"][:1]
    row["profiles"][0]["profile-id"] = "synthetic-standard-merge"
    document["routes"].append(row)
    policy.append({"routeId": ROUTE_ID, "icId": IC, "workflowId": "standard-merge",
                   "icCountVariant": row["ic-count-variant"], "mapVariant": row["map-variant"]})
    return documents, row, policy


def admit(sources, documents, policy):
    return declarations.admit(documents, sources[1], policy, sources[3], sources[4])


def test_listed_ic_route_is_admitted_without_changing_the_v2_coverage(sources, listed):
    documents, _, policy = synthetic(sources)
    result = admit(sources, documents, policy)
    routes = [row for row in result["routes"] if "routeId" in row]
    assert len(routes) == 92 and ROUTE_ID not in {row["routeId"] for row in routes}


def test_unlisted_ic_without_v2_data_is_rejected(sources):
    documents, _, policy = synthetic(sources)
    with pytest.raises(ValueError, match="92 exact canonical routes"):
        admit(sources, documents, policy)


def test_listing_an_ic_does_not_excuse_a_missing_v2_route(sources, listed):
    documents, _, policy = synthetic(sources)
    removed = next(row for doc in documents.values() for row in doc.get("routes", []))
    for document in documents.values():
        if removed in document.get("routes", []):
            document["routes"].remove(removed)
    policy = [row for row in policy if row["routeId"] != removed["route-id"]]
    with pytest.raises(ValueError, match="92 exact canonical routes"):
        admit(sources, documents, policy)


def test_listed_ic_must_declare_a_route(sources, listed):
    with pytest.raises(ValueError, match="must declare a route"):
        admit(sources, sources[0], sources[2])


@pytest.mark.parametrize("change,message", [
    (lambda row: row.update(workflow="general-merge", **{"request-facts": ["setting.requested-output-length"]}),
     "differ from canonical policy"),
    (lambda row: row.update({"dynamic-publication": {}}), "supports Standard Merge and AB Merge only"),
    (lambda row: row["profiles"][0].update({"profile-id": "nt51950-standard-merge-dp-perspective"}), "needs its own traced profile"),
    (lambda row: row["profiles"][0].pop("static-trace"), "needs its own traced profile"),
    (lambda row: row.update(selections=[]), "needs its own traced profile"),
    (lambda row: row["selections"][0].update({"v2-plan-fingerprint": "invalid"}), "plan fingerprint"),
    (lambda row: row.update({"request-facts": ["setting.other"]}), "Request fact contract"),
])
def test_listed_ic_route_keeps_the_shared_checks(sources, listed, change, message):
    documents, row, policy = synthetic(sources)
    change(row)
    with pytest.raises(ValueError, match=message):
        admit(sources, documents, policy)


def test_listed_ic_is_limited_to_standard_and_ab_merge(sources, listed):
    documents, row, policy = synthetic(sources)
    row["workflow"] = policy[-1]["workflowId"] = "ctrlram-replace"
    with pytest.raises(ValueError, match="supports Standard Merge and AB Merge only"):
        admit(sources, documents, policy)


def test_an_ic_with_v2_data_cannot_be_listed(sources, monkeypatch):
    monkeypatch.setattr(metadata, "ICS_WITHOUT_V2", frozenset({"NT51950"}))
    with pytest.raises(AssertionError, match="declared and absent from V2"):
        metadata.validate(sources[0], ROOT)


def test_a_listed_ic_must_be_declared(sources, listed):
    with pytest.raises(AssertionError, match="declared and absent from V2"):
        metadata.validate(sources[0], ROOT)


def envelope(**changes):
    family = {"familyId": "synthetic-family", "familyVersion": "1.0.0", "members": [{"memberId": IC}]}
    family.update(changes.pop("family", {}))
    text = json.dumps(family)
    return {"source-path": "synthetic/families/synthetic.json",
            "source-content-hash": hashlib.sha256(text.encode("utf-8")).hexdigest(),
            "metadata-provider": True, "disclosure-provider": False, "configuration-provider": False,
            "document-json": text, **changes}


def test_listed_ic_metadata_envelope_is_accepted(sources, listed):
    documents = {**sources[0], "ic/nt00000.yaml": {"ic": [IC], "metadata-families": [envelope()]}}
    metadata.validate(documents, ROOT)


@pytest.mark.parametrize("changes,message", [
    ({"source-content-hash": "0" * 64}, "hash differs"),
    ({"family": {"familyId": "nt51950-ctrlram-replace"}}, "Duplicate metadata family identity"),
    ({"disclosure-provider": True}, "provider roles differ"),
    ({"family": {"members": [{"memberId": "NT51950"}]}}, "members differ"),
])
def test_listed_ic_metadata_envelope_is_checked(sources, listed, changes, message):
    documents = {**sources[0], "ic/nt00000.yaml": {"ic": [IC], "metadata-families": [envelope(**changes)]}}
    with pytest.raises(AssertionError, match=message):
        metadata.validate(documents, ROOT)


def test_ic_file_cannot_mix_listed_and_v2_ics(sources, listed):
    documents = {**sources[0], "ic/nt00000.yaml": {"ic": [IC, "NT51950"]}}
    with pytest.raises(AssertionError, match="mixes ICs"):
        metadata.validate(documents, ROOT)
