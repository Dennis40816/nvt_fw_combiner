# Copyright (c) 2026 Dennis Liu. All rights reserved.
"""Check copied metadata declarations against their declared migration owners."""

from __future__ import annotations

import hashlib
import json
from pathlib import Path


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
            if actual != family or envelope["source-content-hash"] != digest:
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
