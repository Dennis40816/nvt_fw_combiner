# Copyright (c) 2026 Dennis Liu. All rights reserved.
"""Negative controls for exact metadata ownership and copied source facts."""

import copy
import json
from pathlib import Path

import pytest

from scripts import check_ic_files as checker
from scripts import ic_files_metadata_envelopes as envelopes

ROOT = Path(__file__).resolve().parents[2]
BASE = ROOT / "profiles/ic-files"


@pytest.fixture(scope="module")
def documents():
    return {p.relative_to(BASE).as_posix(): checker.load_yaml(p)
            for p in sorted((BASE / "ic").glob("*.yaml"))}


def first_envelope(documents):
    return next(row for doc in documents.values() for row in doc.get("metadata-families", []))


def test_complete_copied_inventory_matches_declared_v2_facts(documents):
    envelopes.validate(documents, ROOT)


@pytest.mark.parametrize("field", ["source-content-hash", "metadata-provider",
                                  "disclosure-provider", "configuration-provider"])
def test_changed_identity_or_provider_role_is_rejected(documents, field):
    changed = copy.deepcopy(documents)
    row = first_envelope(changed)
    row[field] = "0" * 64 if field == "source-content-hash" else not row[field]
    with pytest.raises(AssertionError):
        envelopes.validate(changed, ROOT)


def test_changed_complete_family_fact_is_rejected(documents):
    changed = copy.deepcopy(documents)
    row = first_envelope(changed)
    family = json.loads(row["document-json"])
    family["familyVersion"] = "changed"
    row["document-json"] = json.dumps(family)
    with pytest.raises(AssertionError, match="declared V2 facts"):
        envelopes.validate(changed, ROOT)


def test_missing_provider_is_rejected(documents):
    changed = copy.deepcopy(documents)
    doc = next(doc for doc in changed.values() if doc.get("metadata-families"))
    doc["metadata-families"].pop()
    with pytest.raises(AssertionError, match="Missing metadata envelopes"):
        envelopes.validate(changed, ROOT)


def test_duplicate_provider_is_rejected(documents):
    changed = copy.deepcopy(documents)
    doc = next(doc for doc in changed.values() if doc.get("metadata-families"))
    doc["metadata-families"].append(copy.deepcopy(doc["metadata-families"][0]))
    with pytest.raises(AssertionError, match="duplicate"):
        envelopes.validate(changed, ROOT)


SCHEMA = json.loads((BASE / "schema/ic.schema.json").read_text(encoding="utf-8"))
ENVELOPE_SCHEMA = SCHEMA["properties"]["metadata-families"]["items"]


@pytest.mark.parametrize("field", list(ENVELOPE_SCHEMA["required"]))
def test_each_envelope_member_is_required(documents, field):
    changed = copy.deepcopy(first_envelope(documents))
    del changed[field]
    with pytest.raises(ValueError, match="schema check failed"):
        checker.fallback_schema_check(changed, ENVELOPE_SCHEMA)


def test_unknown_envelope_member_is_rejected(documents):
    changed = copy.deepcopy(first_envelope(documents))
    changed["unknown"] = True
    with pytest.raises(ValueError, match="schema check failed"):
        checker.fallback_schema_check(changed, ENVELOPE_SCHEMA)


P1_FAMILIES = ["nt51923-ctrlram-replace", "nt51925-ctrlram-replace",
               "nt51926-ctrlram-replace", "nt51927-ctrlram-replace",
               "nt51928-ctrlram-replace", "nt51929-ctrlram-replace",
               "nt51932-ctrlram-replace", "nt51950-ctrlram-replace",
               "nt51951-ctrlram-replace", "nt51919-nt51929-nt51932-ab-merge"]


@pytest.mark.parametrize("family_id", P1_FAMILIES)
@pytest.mark.parametrize("fault", ["missing", "duplicate", "familyId", "familyVersion", "map",
                                   "source-path", "source-content-hash", "metadata-provider",
                                   "disclosure-provider", "configuration-provider"])
def test_each_p1_family_copy_rejects_identity_map_hash_and_role_drift(documents, family_id, fault):
    changed = copy.deepcopy(documents)
    document = next(doc for doc in changed.values() if any(
        row["source-path"].endswith("/" + family_id + ".json")
        for row in doc.get("metadata-families", [])))
    rows = document["metadata-families"]
    row = next(row for row in rows if row["source-path"].endswith("/" + family_id + ".json"))
    if fault == "missing":
        rows.remove(row)
    elif fault == "duplicate":
        rows.append(copy.deepcopy(row))
    elif fault in ("familyId", "familyVersion", "map"):
        family = json.loads(row["document-json"])
        if fault == "map":
            family["imageMaps"][0]["mapId"] += "-drift"
        else:
            family[fault] += "-drift"
        row["document-json"] = json.dumps(family)
    elif fault in ("source-path", "source-content-hash"):
        row[fault] = "0" * 64 if fault == "source-content-hash" else "unowned/families/drift.json"
    else:
        row[fault] = not row[fault]
    with pytest.raises(AssertionError):
        envelopes.validate(changed, ROOT)
