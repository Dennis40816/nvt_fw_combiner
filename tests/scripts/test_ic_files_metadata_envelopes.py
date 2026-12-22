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
    return {path: doc for path, doc in sorted(checker.load_documents(BASE).items())
            if path.startswith("ic/")}


def first_envelope(documents):
    return next(row for doc in documents.values() for row in doc.get("metadata-families", []))


def test_complete_copied_inventory_matches_declared_v2_facts(documents):
    envelopes.validate(documents, ROOT)


@pytest.mark.parametrize("chip", ["nt51923", "nt51925", "nt51926", "nt51927", "nt51928",
                                  "nt51950", "nt51951", "nt51929", "nt51932"])
def test_ctrlram_envelope_geometry_matches_accepted_layouts(documents, chip):
    tree = checker.Tree(BASE)
    holder = {"nt51932": "nt51929", "nt51927": "nt51917"}.get(chip, chip)
    file = f"ic/{holder}.yaml"
    document = documents[file]
    aliases = {row["current-id"]: row["previous-id"] for row in document.get("aliases", [])}
    envelope = next(row for row in document["metadata-families"]
                    if row["source-path"].endswith(f"/{chip}-ctrlram-replace.json"))
    family = json.loads(envelope["document-json"])
    sets = {row["regionSetId"]: row for row in family["regionSets"]}
    for image in family["imageMaps"]:
        layout_id = image["mapId"] + ("-ctrlram-replace" if image["mapId"].endswith("full-flash") else "")
        layouts = [row for row in document["layouts"]
                   if row["id"] == layout_id or row["id"].startswith(layout_id + "-")]
        assert layouts, image["mapId"]
        actual = {region["regionId"]: (
            sets[identity]["addressSpaceId"], region.get("parentRegionId"),
            region["owner"], region["kind"], region["range"]["start"], region["range"]["length"],
            region["writeConstraint"], region["alignment"])
            for identity in image["regionSetIds"] for region in sets[identity]["regions"]}
        assert image["addressSpaceId"] == "flash"
        for raw in layouts:
            layout = tree.layout(file, raw["id"])
            expected = {}
            for region in layout["regions"]:
                if region.get("origin", "map") != "map":
                    continue
                start, end = int(region["start"], 16), int(region["end"], 16)
                expected[aliases.get(region["id"], region["id"])] = (
                    region["space"], aliases.get(region.get("parent"), region.get("parent")),
                    region["owner"], region["kind"], start, end - start,
                    region.get("write-constraint", "explicit-range" if region["access"] == "explicit" else "forbidden"),
                    region.get("alignment", 1))
            assert image["applicability"]["capacityBytes"] == int(layout["size"], 16)
            assert actual == expected, raw["id"]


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


READ_REVISION_SOURCES = [
    "nt51927-standard-merge/families/nt51927-nt51928.json",
    "nt51928-standard-merge/families/nt51927-nt51928-v1.5.json",
    "nt51917-nt51927-shared-facts/families/nt51927.json",
    "nt51923-standard-merge/families/nt51923-nt51926.json",
    "nt51923-nt51926-shared-facts/families/nt51923-nt51926.json",
    *[f"{family}-ctrlram-replace-candidate/families/{family}-ctrlram-replace.json"
      for family in ("nt51923", "nt51926", "nt51927", "nt51928", "nt51950", "nt51951")],
]


@pytest.mark.parametrize("source", READ_REVISION_SOURCES)
@pytest.mark.parametrize("fault", ["retained", "position", "marker", "offset", "decoder", "write-range"])
def test_read_revision_rejects_every_other_complete_family_change(documents, source, fault):
    """An exact read revision never permits stale reads, decoder drift or write changes."""
    changed = copy.deepcopy(documents)
    row = next(row for doc in changed.values() for row in doc.get("metadata-families", [])
               if row["source-path"] == source)
    family = json.loads(row["document-json"])
    structure = next(structure for metadata in family["metadataSets"]
                     for structure in metadata["structures"]
                     if structure["locator"].get("markerHex") == "004e5654")
    if fault == "retained":
        family = copy.deepcopy(envelopes.frozen_values(ROOT)["documents"][source])
    elif fault == "position":
        structure["locator"]["searchRange"]["start"] -= 1
    elif fault == "marker":
        structure["locator"]["markerHex"] = "004e5655"
    elif fault == "offset":
        structure["locator"]["resultOffset"] += 1
    elif fault == "decoder":
        if "fields" in structure:
            structure["fields"][0]["byteOrder"] = "big"
        else:
            structure["definitionReference"]["structureId"] += "-drift"
    else:
        family["regionSets"][0]["regions"][0]["range"]["length"] -= 1
    row["document-json"] = json.dumps(family)
    with pytest.raises(AssertionError, match="declared V2 facts"):
        envelopes.validate(changed, ROOT)


@pytest.mark.parametrize("family_id", ["nt51923-ctrlram-replace", "nt51926-ctrlram-replace", "nt51927-ctrlram-replace",
                                      "nt51928-ctrlram-replace", "nt51950-ctrlram-replace", "nt51951-ctrlram-replace"])
@pytest.mark.parametrize("fault", ["space", "start", "length", "missing", "extra"])
def test_read_area_revision_rejects_any_other_authority(documents, family_id, fault):
    """The complete comparison requires each approved read area and no extra members."""
    changed = copy.deepcopy(documents)
    row = next(row for doc in changed.values() for row in doc.get("metadata-families", [])
               if row["source-path"].endswith("/" + family_id + ".json"))
    family = json.loads(row["document-json"])
    image_map = family["imageMaps"][0]
    if fault == "missing":
        del image_map["tpReadArea"]
    elif fault == "extra":
        image_map["tpReadArea"]["extra"] = True
    elif fault == "space":
        image_map["tpReadArea"]["addressSpaceId"] = "other"
    else:
        image_map["tpReadArea"][fault] += 1
    row["document-json"] = json.dumps(family)
    with pytest.raises(AssertionError, match="declared V2 facts"):
        envelopes.validate(changed, ROOT)


@pytest.mark.parametrize("source", READ_REVISION_SOURCES)
def test_read_revision_rejects_a_changed_retained_locator(source):
    """Only the original V2 range may be replaced by the approved exact position."""
    retained = copy.deepcopy(envelopes.frozen_values(ROOT)["documents"][source])
    structure = next(structure for metadata in retained["metadataSets"]
                     for structure in metadata["structures"]
                     if structure["locator"].get("markerHex") == "004e5654")
    structure["locator"]["searchRange"]["start"] += 1
    with pytest.raises(AssertionError, match="Retained V2 end-flag range"):
        envelopes._expected_read_revision(retained)


def test_read_revision_never_overwrites_a_retained_read_area():
    retained = copy.deepcopy(envelopes.frozen_values(ROOT)["documents"][READ_REVISION_SOURCES[5]])
    retained["imageMaps"][0]["tpReadArea"] = {"addressSpaceId": "flash", "start": 1, "length": 2}
    with pytest.raises(AssertionError, match="already declares a TP read area"):
        envelopes._expected_read_revision(retained)


def test_read_revision_preserves_ctrlram_metadata_membership():
    retained = copy.deepcopy(envelopes.frozen_values(ROOT)["documents"][READ_REVISION_SOURCES[6]])
    expected = envelopes._expected_read_revision(retained)
    assert [row["metadataSetIds"] for row in expected["imageMaps"]] == [
        row["metadataSetIds"] for row in retained["imageMaps"]]
