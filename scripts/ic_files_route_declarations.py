# Copyright (c) 2026. All rights reserved.
"""Check the IC-owned published association against migration and V2 evidence."""

from __future__ import annotations

import copy
import re


def require(condition, message):
    if not condition:
        raise ValueError(message)


def profile_value(profile):
    return {
        "profile-id": profile["profileId"],
        "profile-version": profile["profileVersion"],
        "promotion": {
            "stage": profile["promotion"]["stage"],
            "blockers": [
                {
                    "blocker-id": blocker["blockerId"],
                    "kind": blocker["kind"],
                    "reason": blocker["reason"],
                    "evidence-refs": blocker["evidenceRefs"],
                }
                for blocker in profile["promotion"]["blockers"]
            ],
        },
        "evidence-refs": profile["evidenceRefs"],
    }


def admit(documents, checked_copy, policy, builtin_documents):
    """Return IC-owned canonical selections; retain nonpublished migration rows."""
    declared = [row for path, document in documents.items() if path.startswith("catalog/")
                for row in document["routes"]]
    ids = [row["route-id"] for row in declared]
    policies = {row["routeId"]: row for row in policy}
    require(len(ids) == len(set(ids)), "Duplicate declared route id")
    require(set(ids) == set(policies) and len(ids) == 94,
            "IC declaration must cover 94 exact canonical routes")
    copied = {row["routeId"]: row for row in checked_copy["routes"] if "routeId" in row}
    require(set(copied) == set(ids), "Checked route copy membership differs from IC declaration")
    profiles = {p["profileId"]: p for p in builtin_documents
                if isinstance(p, dict) and "profileId" in p}
    result = copy.deepcopy(checked_copy)
    result_rows = {row["routeId"]: row for row in result["routes"] if "routeId" in row}
    for row in declared:
        identity = row["route-id"]
        canonical = policies[identity]
        require(all(row[key] == canonical[axis] for key, axis in (
            ("ic", "icId"), ("workflow", "workflowId"),
            ("ic-count-variant", "icCountVariant"), ("map-variant", "mapVariant"))),
            "Declared route axes differ from canonical policy: " + identity)
        for selection in row["selections"]:
            require("v2-plan-fingerprint" in selection and isinstance(selection["v2-plan-fingerprint"], str) and
                    re.fullmatch(r"[0-9a-f]{64}|", selection["v2-plan-fingerprint"]) is not None,
                    "Missing or invalid V2 plan fingerprint: " + identity)
        legacy_selections = [{key: value for key, value in selection.items() if key != "v2-plan-fingerprint"}
                             for selection in row["selections"]]
        require(legacy_selections == copied[identity]["selections"],
                "Checked route selections differ from IC declaration: " + identity)
        require(row["ic"] == copied[identity]["ic"], "Checked route IC differs: " + identity)
        profile_ids = [p["profile-id"] for p in row["profiles"]]
        require(len(profile_ids) == len(set(profile_ids)), "Duplicate declared profile: " + identity)
        for profile in row["profiles"]:
            require(profile["profile-id"] in profiles, "Missing V2 profile: " + identity)
            require(profile == profile_value(profiles[profile["profile-id"]]),
                    "Profile provenance differs from V2: " + identity)
        discriminators = row["discriminator-facts"]
        require(len(row["selections"]) != 1 or not discriminators,
                "Single selection cannot declare a discriminator: " + identity)
        if discriminators:
            signatures = [tuple((fact in selection["facts"], selection["facts"].get(fact))
                                for fact in discriminators) for selection in row["selections"]]
            require(len(set(signatures)) == len(signatures),
                    "Declared facts do not distinguish selections: " + identity)
        require(row["request-facts"] == (["setting.requested-output-length"]
                                        if row["workflow"] == "general-merge" else []),
                "Request fact contract differs: " + identity)
        # All subsequent route checks consume the IC tree, never the checked copy.
        result_rows[identity]["selections"] = copy.deepcopy(row["selections"])
    return result
