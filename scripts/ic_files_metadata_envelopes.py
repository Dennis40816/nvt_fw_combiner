# Copyright (c) 2026 Dennis Liu. All rights reserved.
"""Check copied metadata declarations against their declared migration owners."""

from __future__ import annotations

import copy
import json
from pathlib import Path


def frozen_values(repository: Path) -> dict:
    """Read independent expectations generated from the corrected pre-53 base."""
    return json.loads((repository / "scripts/ic_files_v2_frozen.json").read_text(encoding="utf-8"))


# ADR 0076 keeps V2 declarations frozen. These exact, version-bound read
# revisions are the independent comparison oracle, not candidate-derived facts.
# None means that the retained map already supplies its TP code read area.
_END_FLAG_READ_REVISIONS = {
    ("nt51917-nt51927-nt51928-canonical-container", "1.4.1"): (0x35000, None),
    ("nt51917-nt51927-nt51928-canonical-container", "1.5.2"): (0x35000, None),
    ("nt51927", "1.4.2"): (0x35000, None),
    ("nt51923-nt51926", "1.2.1"): (0x3C000, None),
    ("nt51923-nt51926", "1.3.2"): (0x3C000, None),
    ("nt51923-ctrlram-replace", "0.4.1"): (0x3C000, 0),
    ("nt51926-ctrlram-replace", "0.7.1"): (0x3C000, 0),
    ("nt51927-ctrlram-replace", "0.6.1"): (0x35000, 0),
    ("nt51928-ctrlram-replace", "0.4.1"): (0x35000, 0),
    ("nt51950-ctrlram-replace", "0.6.2"): (0x37000, 0xA000),
    ("nt51951-ctrlram-replace", "0.6.2"): (0x37000, 0xA000),
}

_COUNT_DERIVED_READ_REVISIONS = {
    ("nt51929-nt51932", "1.2.2"),
    ("nt51929-ctrlram-replace", "0.5.1"),
    ("nt51932-ctrlram-replace", "0.4.1"),
}


def _count_derived_read_revision(retained: dict) -> dict:
    """Bind the existing after-last-dlm owner; no firmware arithmetic lives here."""
    expected = copy.deepcopy(retained)
    standard = retained["familyId"] == "nt51929-nt51932"
    artifact = "tp-input" if standard else "reference-base"
    region = "tp-code" if standard else "flash-image"
    header = "type-ab-tp-flash-header"
    if standard:
        definition = next(s for m in expected["metadataSets"] for s in m["structures"]
                          if s["structureId"] == header)
        for field in definition["tpFlashHeader"]["fieldSemantics"]:
            if field["fieldId"] in ("dlm-start-address-in-bin", "dlm-diff-start-address-in-bin"):
                field["storedAddress"]["addressSpaceId"] = "flash"
    structures = [{
        "structureId": "nvt-source-count", "artifactBindingId": artifact, "length": 24,
        "locator": {"kind": "absolute-range", "range": {
            "addressSpaceId": "flash", "start": 0x1F200, "length": 24},
            "allowedResultRegionId": region},
        "fields": [{"fieldId": "chip-count", "offset": 23, "widthBytes": 1,
                    "encoding": "unsigned-integer", "byteOrder": "little"}], "assertions": [],
    }]
    if not standard:
        structures.append({
            "structureId": header, "artifactBindingId": artifact,
            "locator": {"kind": "absolute-range", "range": {
                "addressSpaceId": "flash", "start": 0x7100, "length": 256},
                "allowedResultRegionId": region},
            "definitionReference": {"familyId": "nt51929-nt51932", "familyVersion": "1.2.2",
                "familyContentHash": "19fca2abf928a5d2ab576cc699ca5a186ba68c8a358cfc2d61c584091c2a2e0c",
                "structureId": header},
        })
    expected["metadataSets"].append({"metadataSetId": "nvt-end-flag-inputs",
        "structures": structures, "evidenceRefs": retained["evidenceRefs"]})
    rule = {"kind": "after-last-dlm", "headerStructureId": header,
        "dlmStartFieldId": "dlm-start-address-in-bin", "dlmSizeFieldId": "dlm-size",
        "diffStartFieldId": "dlm-diff-start-address-in-bin", "diffSizeFieldId": "dlm-diff-size",
        "chipCountStructureId": "nvt-source-count", "chipCountFieldId": "chip-count"}
    for image_map in expected["imageMaps"]:
        if standard and "nt51929-nt51932-type-ab-tp-flash-header" not in image_map["metadataSetIds"]:
            image_map["metadataSetIds"].insert(0, "nt51929-nt51932-type-ab-tp-flash-header")
        image_map["metadataSetIds"].append("nvt-end-flag-inputs")
        image_map["tpReadArea"] = {"addressSpaceId": "flash", "start": 0x7000, "length": 0x39000}
        image_map["nvtEndFlagRule"] = copy.deepcopy(rule)
    return expected


def _expected_read_revision(retained: dict) -> dict:
    if (retained["familyId"], retained["familyVersion"]) in _COUNT_DERIVED_READ_REVISIONS:
        return _count_derived_read_revision(retained)
    revision = _END_FLAG_READ_REVISIONS.get((retained["familyId"], retained["familyVersion"]))
    if revision is None:
        return retained
    end, start = revision
    expected = copy.deepcopy(retained)
    for metadata in expected["metadataSets"]:
        for structure in metadata["structures"]:
            locator = structure["locator"]
            if locator["kind"] == "marker-relative" and locator["markerHex"] == "004e5654":
                retained_range = {"addressSpaceId": "flash", "start": 0, "length": end}
                if start == 0xA000:
                    retained_range = {"addressSpaceId": "flash", "start": end - 4, "length": 4}
                if locator["searchRange"] != retained_range:
                    raise AssertionError("Retained V2 end-flag range differs from ADR 0076")
                locator["searchRange"] = {"addressSpaceId": "flash", "start": end - 4, "length": 4}
    for image_map in expected["imageMaps"]:
        if start is not None:
            if "tpReadArea" in image_map:
                raise AssertionError("Retained V2 map already declares a TP read area")
            image_map["tpReadArea"] = {"addressSpaceId": "flash", "start": start, "length": end - start}
    return expected


def validate(documents: dict, repository: Path) -> None:
    frozen = frozen_values(repository)
    profiles = {profile["profileId"]: profile for profile in frozen["documents"].values()
                if "profileId" in profile}
    # Physical capture and AB context use the profile-bound family even when it
    # has no provider role. Requiring that copy grants no new provider authority.
    required = {(binding["familyId"], binding["familyVersion"])
                for bundle in frozen["bundles"] for row in bundle.get("runtimeRegistrations", [])
                if row["workflowId"] in ("ctrlram-replace", "ab-merge")
                for binding in [profiles[row["profileId"]]["mapBinding"]]}
    expected = {}
    configuration = "nt51950-ab-merge/families/nt51950-ab-merge.json"
    for bundle in frozen["bundles"]:
        for relative, family in frozen["documents"].items():
            if not relative.startswith(bundle["bundleDirectory"] + "/families/"):
                continue
            identity = {"familyId": family["familyId"], "familyVersion": family["familyVersion"]}
            roles = (identity in bundle.get("metadataProviderFamilies", []),
                     identity in bundle.get("familyDisclosureFamilies", []), relative == configuration)
            if any(roles) or (family["familyId"], family["familyVersion"]) in required:
                expected[relative] = (family, roles, frozen["familyHashes"][relative])
    found = set()
    identities = set()
    for path, document in documents.items():
        if not path.startswith("ic/"):
            continue
        for envelope in document.get("metadata-families", []):
            source = envelope["source-path"]
            if source not in expected or source in found:
                raise AssertionError("Unowned or duplicate metadata envelope: " + source)
            found.add(source)
            family, roles, digest = expected[source]
            actual = json.loads(envelope["document-json"], object_pairs_hook=_unique_pairs)
            if actual != _expected_read_revision(family) or envelope["source-content-hash"] != digest:
                raise AssertionError("Metadata envelope differs from its declared V2 facts: " + source)
            actual_roles = tuple(envelope[key] for key in (
                "metadata-provider", "disclosure-provider", "configuration-provider"))
            if actual_roles != roles:
                raise AssertionError("Metadata provider roles differ: " + source)
            identity = (family["familyId"], family["familyVersion"])
            if identity in identities:
                raise AssertionError("Duplicate metadata family identity: " + repr(identity))
            identities.add(identity)
            if not any(member["memberId"] in document["ic"] for member in family["members"]):
                raise AssertionError("Metadata envelope holder has no declared member: " + path)
    if found != set(expected):
        raise AssertionError("Missing metadata envelopes: " + repr(sorted(set(expected) - found)))


def _unique_pairs(pairs: list) -> dict:
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError("Duplicate metadata JSON key: " + key)
        result[key] = value
    return result
