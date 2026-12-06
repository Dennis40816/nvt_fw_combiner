# Copyright (c) 2026 Dennis Liu. All rights reserved.
"""Check copied metadata declarations against their declared migration owners."""

from __future__ import annotations

import copy
import hashlib
import json
from pathlib import Path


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


def _expected_read_revision(retained: dict) -> dict:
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
        # This General map selects the same declared Backup without granting writes.
        if (retained["familyId"], image_map["mapId"]) == (
            "nt51926-ctrlram-replace", "nt51926-general-replace-full-flash-256k"
        ):
            if image_map["metadataSetIds"] != []:
                raise AssertionError("Retained V2 General map already selects metadata")
            image_map["metadataSetIds"] = ["nt51926-fwconfig-backup-locator"]
    return expected


def validate(documents: dict, repository: Path) -> None:
    owners = repository / "profiles" / "built-in"
    trust = json.loads((owners / "package-trust-index.json").read_text(encoding="utf-8"))
    profiles = {profile["profileId"]: profile for bundle in trust["bundles"]
                for path in (owners / bundle["bundleDirectory"] / "profiles").glob("*.json")
                for profile in [json.loads(path.read_text(encoding="utf-8"))]}
    # Physical capture and AB context use the profile-bound family even when it
    # has no provider role. Requiring that copy grants no new provider authority.
    required = {(binding["familyId"], binding["familyVersion"])
                for bundle in trust["bundles"] for row in bundle.get("runtimeRegistrations", [])
                if row["workflowId"] in ("ctrlram-replace", "general-replace", "ab-merge")
                for binding in [profiles[row["profileId"]]["mapBinding"]]}
    expected = {}
    configuration = "nt51950-ab-merge/families/nt51950-ab-merge.json"
    for bundle in trust["bundles"]:
        for path in sorted((owners / bundle["bundleDirectory"] / "families").glob("*.json")):
            family = json.loads(path.read_text(encoding="utf-8"))
            identity = {"familyId": family["familyId"], "familyVersion": family["familyVersion"]}
            relative = path.relative_to(owners).as_posix()
            roles = (identity in bundle.get("metadataProviderFamilies", []),
                     identity in bundle.get("familyDisclosureFamilies", []), relative == configuration)
            if any(roles) or (family["familyId"], family["familyVersion"]) in required:
                expected[relative] = (family, roles, hashlib.sha256(path.read_bytes()).hexdigest())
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
