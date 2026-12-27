# Copyright (c) 2026 Dennis Liu. All rights reserved.
"""Check copied metadata declarations against their declared migration owners."""

from __future__ import annotations

import copy
import hashlib
import json
from pathlib import Path


# ICs added after the V2 freeze. They have no frozen V2 data to compare with, so every
# one of them is listed here by name. An IC with V2 data can never be listed.
ICS_WITHOUT_V2: frozenset[str] = frozenset({"NT51928BT"})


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


def apply_tp_region_graph(expected: dict) -> None:
    """Hangs the TP areas of the four CtrlRAM families under tp-region, in place."""
    family = (expected.get("familyId"), expected.get("familyVersion"))
    # These families share the accepted NT51919/NT51929/NT51932 TP graph.
    if family in (("nt51929-ctrlram-replace", "0.5.1"), ("nt51932-ctrlram-replace", "0.4.1")):
        for region_set in expected["regionSets"]:
            regions = region_set["regions"]
            regions[1]["range"]["length"] = 0x7000
            regions.insert(2, {
                "regionId": "tp-region", "parentRegionId": "flash-image", "owner": "tp", "kind": "image",
                "range": {"start": 0x7000, "length": 0x39000},
                "writeConstraint": "explicit-range", "alignment": 1,
            })
            regions.insert(3, {
                **regions[1], "regionId": "gap-7000", "parentRegionId": "tp-region",
                "range": {"start": 0x7000, "length": 0x100},
            })
            for region in regions[4:]:
                region["parentRegionId"] = "tp-region"
    # The accepted two-layer graph reparents TP leaves and splits the old prefix.
    # Keep the frozen source and all existing leaf bytes/constraints unchanged.
    elif family in (("nt51950-ctrlram-replace", "0.6.2"), ("nt51951-ctrlram-replace", "0.6.2")):
        regions = expected["regionSets"][0]["regions"]
        regions.insert(1, {
            "regionId": "tp-region", "parentRegionId": "flash-image", "owner": "tp", "kind": "image",
            "range": {"start": 0xA000, "length": 0x2D000},
            "writeConstraint": "explicit-range", "alignment": 1,
        })
        regions[2]["range"]["length"] = 0xA000
        regions.insert(3, {
            **regions[2], "regionId": "gap-a000", "parentRegionId": "tp-region",
            "range": {"start": 0xA000, "length": 0x11C},
        })
        for region in regions[4:]:
            region["parentRegionId"] = "tp-region"


def _expected_read_revision(retained: dict) -> dict:
    # Owner 2026-12-26 (Q412): the NT51923 FWConfig backup copy is firmware configuration, not a header.
    if (retained["familyId"], retained["familyVersion"]) == ("nt51923-ctrlram-replace", "0.4.1"):
        retained = copy.deepcopy(retained)
        copies = [region for region_set in retained["regionSets"] for region in region_set["regions"]
                  if region["regionId"] == "fw-config-backup-copy"]
        if not copies or any(region["kind"] != "header" for region in copies):
            raise AssertionError("Retained NT51923 FWConfig backup copies differ from their V2 declaration")
        for region in copies:
            region["kind"] = "firmware-config"
    if (retained["familyId"], retained["familyVersion"]) in (
        ("nt51929-ctrlram-replace", "0.5.1"), ("nt51932-ctrlram-replace", "0.4.1")
    ):
        expected = copy.deepcopy(retained)
        apply_tp_region_graph(expected)
        return expected
    # N-109 names the existing NT51951 AB bank tails without changing their parent ranges.
    if (retained["familyId"], retained["familyVersion"]) == ("nt51950-ab-merge", "0.7.4"):
        expected = copy.deepcopy(retained)
        regions = [
            ("a-customer-info", "a-dp-after-tp", 0x37000, 0x38000, "data", "customer", True),
            ("a-dp-after-customer-info", "a-dp-after-tp", 0x38000, 0x40000, "unmapped", "unknown", False),
            ("a-dp-header-backup", "a-dp-after-tp", 0x40000, 0x41000, "data", "dp", False),
            ("ldc-primary", "a-dp-after-tp", 0x41000, 0x5e000, "data", "ldc", False),
            ("a-unmapped-after-ldc", "a-dp-after-tp", 0x5e000, 0x80000, "unmapped", "unknown", False),
            ("b-customer-info", "b-dp-after-tp", 0xb7000, 0xb8000, "data", "customer", True),
            ("b-dp-after-customer-info", "b-dp-after-tp", 0xb8000, 0xc0000, "unmapped", "unknown", False),
            ("ldc-backup", "b-dp-after-tp", 0xc0000, 0xe1000, "data", "ldc", False),
            ("b-unmapped-after-ldc", "b-dp-after-tp", 0xe1000, 0x100000, "unmapped", "unknown", False),
        ]
        base = next(s for s in expected["regionSets"]
                    if s["regionSetId"] == "nt51951-ab-merge-1024k-seed-and-placement")
        expected["regionSets"].append({
            "regionSetId": "nt51951-ab-bank-tails", "addressSpaceId": "flash",
            "regions": [{
                "regionId": identity, "parentRegionId": parent, "owner": owner, "kind": kind,
                "range": {"start": start, "length": end - start},
                "writeConstraint": "explicit-range" if writable else "forbidden", "alignment": 1,
            } for identity, parent, start, end, kind, owner, writable in regions],
            "evidenceRefs": base["evidenceRefs"],
        })
        image = next(m for m in expected["imageMaps"] if m["mapId"] == "nt51951-ab-merge-1024k")
        image["regionSetIds"].append("nt51951-ab-bank-tails")
        return expected

    # Q291 retires only this map and its read view; the frozen V2 source stays intact.
    if (retained["familyId"], retained["familyVersion"]) == ("nt51950-nt51951-dp-perspective", "1.4.3"):
        expected = copy.deepcopy(retained)
        retired = "nt51951-standard-merge-256k"
        for key in ("imageMaps", "fullImageMetadataViews"):
            expected[key] = [item for item in expected[key] if item["mapId"] != retired]
        for relationship in expected["familyRelationships"]:
            relationship["applicability"]["mapIds"] = [item for item in relationship["applicability"]["mapIds"]
                                                       if item != retired]
        # ADR 0090: only NT51951's two Standard maps declare the common LDC windows.
        for size in ("512k", "1024k"):
            regions = copy.deepcopy(next(item for item in expected["regionSets"]
                                         if item["regionSetId"] == "dp-perspective-" + size))
            regions["regionSetId"] = "nt51951-dp-perspective-" + size
            suffix = regions["regions"].pop()
            end = suffix["range"]["start"] + suffix["range"]["length"]
            regions["regions"].extend({
                **suffix, "regionId": identity, "kind": kind, "owner": owner,
                "range": {"start": start, "length": stop - start},
            } for identity, start, stop, kind, owner in (
                ("unmapped-before-ldc", 0x38000, 0x41000, "unmapped", "unknown"),
                ("ldc-primary-low", 0x41000, 0x42000, "data", "ldc"),
                ("unmapped-between-ldc", 0x42000, 0x43000, "unmapped", "unknown"),
                ("ldc-primary-high", 0x43000, 0x5E000, "data", "ldc"),
                ("unmapped-suffix", 0x5E000, end, "unmapped", "unknown"),
            ))
            expected["regionSets"].append(regions)
            image = next(item for item in expected["imageMaps"]
                         if item["mapId"] == "nt51951-standard-merge-" + size)
            image["regionSetIds"][0] = regions["regionSetId"]
        return expected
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
    apply_tp_region_graph(expected)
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
    registered = {row["icId"] for bundle in frozen["bundles"] for row in bundle.get("runtimeRegistrations", [])}
    declared = {ic for path, document in documents.items() if path.startswith("ic/") for ic in document["ic"]}
    if ICS_WITHOUT_V2 - declared or ICS_WITHOUT_V2 & registered:
        raise AssertionError("An IC listed without V2 data must be declared and absent from V2: "
                             + repr(sorted((ICS_WITHOUT_V2 - declared) | (ICS_WITHOUT_V2 & registered))))
    frozen_families = {family["familyId"] for family in frozen["documents"].values() if "familyId" in family}
    for path, document in documents.items():
        if not path.startswith("ic/"):
            continue
        unfrozen = ICS_WITHOUT_V2.intersection(document["ic"])
        if unfrozen and unfrozen != set(document["ic"]):
            raise AssertionError("IC file mixes ICs with and without V2 data: " + path)
        for envelope in document.get("metadata-families", []):
            source = envelope["source-path"]
            if unfrozen:
                if source in frozen["documents"] or source in found:
                    raise AssertionError("Unowned or duplicate metadata envelope: " + source)
                found.add(source)
                _validate_unfrozen_envelope(envelope, document["ic"], frozen_families, identities)
                continue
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
    if set(expected) - found:
        raise AssertionError("Missing metadata envelopes: " + repr(sorted(set(expected) - found)))


def _validate_unfrozen_envelope(envelope: dict, ics: list, frozen_families: set, identities: set) -> None:
    """Check what can be checked without V2 data: hash, identity, provider role and members."""
    source = envelope["source-path"]
    family = json.loads(envelope["document-json"], object_pairs_hook=_unique_pairs)
    if envelope["source-content-hash"] != hashlib.sha256(envelope["document-json"].encode("utf-8")).hexdigest():
        raise AssertionError("Metadata envelope hash differs from its document: " + source)
    identity = (family["familyId"], family["familyVersion"])
    if family["familyId"] in frozen_families or identity in identities:
        raise AssertionError("Duplicate metadata family identity: " + repr(identity))
    identities.add(identity)
    if tuple(envelope[key] for key in (
            "metadata-provider", "disclosure-provider", "configuration-provider")) != (True, False, False):
        raise AssertionError("Metadata provider roles differ: " + source)
    members = {member["memberId"] for member in family["members"]}
    if not members or not members <= set(ics):
        raise AssertionError("Metadata family members differ from the declared ICs: " + source)


def _unique_pairs(pairs: list) -> dict:
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError("Duplicate metadata JSON key: " + key)
        result[key] = value
    return result
