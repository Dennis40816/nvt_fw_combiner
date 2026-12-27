# Copyright (c) 2026. All rights reserved.
"""Check the IC-owned published association against migration and V2 evidence."""

from __future__ import annotations

import copy
import re
from functools import partial

try:
    from . import ic_files_dynamic_declarations as dynamic_checks
except ImportError:
    import ic_files_dynamic_declarations as dynamic_checks

require = dynamic_checks.require

if __package__:
    from . import ic_files_metadata_envelopes as metadata_checks
    from . import ic_files_static_trace as static_trace
else:
    import ic_files_metadata_envelopes as metadata_checks
    import ic_files_static_trace as static_trace


# Owner 2026-12-26 (Q413): NT51925 sentences that still said no Golden exists. The frozen V2 text stays.
_APPROVED_BLOCKER_TEXT = (
    ("Official NT51925 evidence remains pending (no independent expected output); ",
     "Official NT51925 evidence remains pending; "),
    ("Independent NT51925 full-output Golden cases have not been supplied.",
     "Independent NT51925 Golden cases do not cover every candidate route."),
    ("Common FW 2.0.0 cascade: postbuild plus three real BINs agree (owner-reported); "
     "no independent expected output (Golden).",
     "Common FW 2.0.0 cascade: postbuild plus three real BINs agree (owner-reported); a Standard Merge Golden "
     "matches after the declared blank-fill mapping, and a Normal CtrlRAM Replace Golden matches outside four CRC words."),
)


def blocker_reason(reason):
    for old, new in _APPROVED_BLOCKER_TEXT:
        reason = reason.replace(old, new)
    return reason


def profile_value(profile, map_id, dynamic=False, publish_static=False, trace_layouts=None,
                  include_native=True):
    return {
        "profile-id": profile["profileId"],
        "profile-version": profile["profileVersion"],
        **({"ic-number-input-mode": profile["icNumberInputMode"]}
           if dynamic and "icNumberInputMode" in profile else {}),
        "promotion": {
            "stage": profile["promotion"]["stage"],
            "blockers": [
                {
                    "blocker-id": blocker["blockerId"],
                    "kind": blocker["kind"],
                    "reason": blocker_reason(blocker["reason"]),
                    "evidence-refs": blocker["evidenceRefs"],
                }
                for blocker in profile["promotion"]["blockers"]
            ],
        },
        "evidence-refs": profile["evidenceRefs"],
        "source-envelope-scope": "profile" if profile.get("sourceEnvelopeBinding") else "none",
        **({"ab": {"fully-symmetric": profile["ab"]["isFullySymmetric"]}} if "ab" in profile else {}),
        "metadata-plan": metadata_value(profile, map_id, include_native=include_native and not dynamic),
        **({"static-trace": static_trace.value(profile, trace_layouts)} if publish_static else {}),
    }


def admit(documents, checked_copy, policy, builtin_documents, registrations):
    """Return IC-owned canonical selections; retain nonpublished migration rows."""
    declared = [row for path, document in documents.items() if path.startswith("catalog/")
                for row in document["routes"]]
    ids = [row["route-id"] for row in declared]
    policies = {row["routeId"]: row for row in policy}
    require(len(ids) == len(set(ids)), "Duplicate declared route id")
    unfrozen = metadata_checks.ICS_WITHOUT_V2
    frozen_rows = [row for row in declared if row["ic"] not in unfrozen]
    frozen_ids = [row["route-id"] for row in frozen_rows]
    require(set(ids) == set(policies) and len(frozen_ids) == 92,
            "IC declaration must cover 92 exact canonical routes")
    require({row["ic"] for row in declared if row["ic"] in unfrozen} == unfrozen,
            "Every IC listed without V2 data must declare a route")
    copied = {row["routeId"]: row for row in checked_copy["routes"] if "routeId" in row}
    require(set(copied) == set(frozen_ids), "Checked route copy membership differs from IC declaration")
    profiles = {p["profileId"]: p for p in builtin_documents
                if isinstance(p, dict) and "profileId" in p}
    dynamic_checks.check(frozen_rows, registrations, profiles, profile_value)
    result = copy.deepcopy(checked_copy)
    result_rows = {row["routeId"]: row for row in result["routes"] if "routeId" in row}
    # V2 admits A and B independently for these four Partial AB definitions.
    # Preserve every frozen migration row and compare the eight additions exactly.
    additional_bank_routes = {
        "route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k",
        "route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k",
        "route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k",
        "route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k",
    }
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
        profile_ids = [p["profile-id"] for p in row["profiles"]]
        require(len(profile_ids) == len(set(profile_ids)), "Duplicate declared profile: " + identity)
        discriminators = row["discriminator-facts"]
        require(len(row["selections"]) != 1 or not discriminators,
                "Single selection cannot declare a discriminator: " + identity)
        if discriminators:
            signatures = [tuple((fact in selection["facts"], selection["facts"].get(fact))
                                for fact in discriminators) for selection in row["selections"]]
            require(len(set(signatures)) == len(signatures),
                    "Declared facts do not distinguish selections: " + identity)
        require(row["request-facts"] == (["setting.requested-output-length"]
                                        if row["workflow"] == "customized-merge" else []),
                "Request fact contract differs: " + identity)
        if row["ic"] in unfrozen:
            # Only Standard Merge has checks that do not need V2 data.
            require(row["workflow"] == "standard-merge" and "dynamic-publication" not in row,
                    "An IC without V2 data supports Standard Merge only: " + identity)
            require(row["selections"] and profile_ids and not set(profile_ids) & set(profiles) and
                    all("static-trace" in profile for profile in row["profiles"]),
                    "An IC without V2 data needs its own traced profile and a selection: " + identity)
            continue
        legacy_selections = [{key: value for key, value in selection.items() if key != "v2-plan-fingerprint"}
                             for selection in row["selections"]]
        expected_selections = copy.deepcopy(copied[identity]["selections"])
        if identity in additional_bank_routes:
            for banks in ("a", "b"):
                selection = copy.deepcopy(copied[identity]["selections"][0])
                selection["facts"]["setting.banks"] = banks
                if banks == "a":
                    selection["layout"] = selection["layout"].removesuffix("b-and-both") + "a"
                    selection["plan"] = selection["plan"].removesuffix("b-and-both") + "a"
                expected_selections.append(selection)
        if row["workflow"] == "ab-merge":
            for present in copied[identity]["selections"]:
                if "dp-ab-input" in present["facts"] and "@format=desay" not in present["binding"]:
                    omitted = copy.deepcopy(present)
                    del omitted["facts"]["dp-ab-input"]
                    expected_selections.append(omitted)
        if row['ic'] == 'NT51951' and row['workflow'] == 'standard-merge':
            for original in expected_selections[:]:
                original['plan'] = 'standard-merge-for-nt51951-with-ldc'
                selected_ldc = copy.deepcopy(original)
                selected_ldc['facts']['ldc-input'] = 'selected'
                selected_ldc['facts']['tp-ic-count'] = 1
                expected_selections.append(selected_ldc)
            for combination in result['combinations']:
                if combination['binding'] == expected_selections[0]['binding']:
                    combination['plan'] = expected_selections[0]['plan']
            for historical in result['routes']:
                if 'routeId' not in historical:
                    for selection in historical['selections']:
                        if selection['binding'] == expected_selections[0]['binding']:
                            selection['plan'] = expected_selections[0]['plan']
        if row['ic'] == 'NT51951' and row['workflow'] == 'ab-merge':
            for original in expected_selections[:]:
                if '@format=desay' not in original['binding']:
                    selected_ldc = copy.deepcopy(original)
                    selected_ldc['facts']['ldc-input'] = 'selected'
                    selected_ldc['facts']['tp-ic-count'] = 1
                    expected_selections.append(selected_ldc)
        require(legacy_selections == expected_selections,
                "Checked route selections differ from IC declaration: " + identity)
        require(row["ic"] == copied[identity]["ic"], "Checked route IC differs: " + identity)
        for profile in row["profiles"]:
            require(profile["profile-id"] in profiles, "Missing V2 profile: " + identity)
            require(profile == profile_value(profiles[profile["profile-id"]], row["map-variant"],
                dynamic=row["workflow"] in ("ctrlram-replace", "customized-merge"),
                publish_static=static_trace.required({**row, "selections": copied[identity]["selections"]}, profiles[profile["profile-id"]]),
                trace_layouts=static_trace.layout_plans(row, documents),
                include_native="definitions/ldc-version.yaml" in documents),
                    "Profile provenance differs from V2: " + identity)
        # All subsequent route checks consume the IC tree, never the checked copy.
        result_rows[identity]["selections"] = copy.deepcopy(row["selections"])
    return result


def metadata_value(profile, map_id, include_native=True):
    bindings = profile.get("metadataBindings", [])
    if not bindings:
        return []
    source = profile["mapBinding"]
    map_ids = [map_id] if map_id in source["mapIds"] else source["mapIds"]
    require(map_ids, "Missing V2 metadata map: " + profile["profileId"])
    result = [{
        "binding-id": binding["bindingId"],
        "space-id": binding["spaceId"],
        "structure-id": binding["structureId"],
        "purposes": binding["purposes"],
        "map-source": {"family": source["familyId"], "version": source["familyVersion"],
                       "content-hash": source["familyContentHash"], "map": map_id},
        "target-references": binding.get("targetReferences", [
            {"target-kind": "field", "target-id": field} for field in binding.get("fieldIds", [])
        ]) if "targetReferences" not in binding else [
            {"target-kind": target["targetKind"], "target-id": target["targetId"]}
            for target in binding["targetReferences"]],
        "evidence-refs": binding.get("evidenceRefs", []),
    } for map_id in map_ids for binding in bindings]
    # N-100 extends only these IC-owned plans with the profile-native BKL MCU field.
    # The retained V2 profiles remain the migration baseline for every original binding.
    if include_native and ((profile["profileId"] == "nt51951-standard-merge-dp-perspective"
         and map_id in ("nt51951-standard-merge-512k", "nt51951-standard-merge-1024k"))
            or (profile["profileId"] == "nt51951-ab-merge" and map_id == "nt51951-ab-merge-1024k")):
        result.append({
            "binding-id": "ldc-version-display",
            "map-source": copy.deepcopy(result[0]["map-source"]),
            "target-references": [{"target-kind": "field", "target-id": "ldc-version"}],
            "evidence-refs": [],
            "space-id": "ldc-input",
            "structure-id": "ldc-version",
            "purposes": ["display", "version", "output-naming"],
        })
    return result


def rejection_cases(documents, checked_copy, policy, builtin_documents, registrations):
    """Prove exact V2 comparison rejects absent, changed and surplus static facts."""
    paths = [
        ("source-envelope-scope",), ("ab",), ("ab", "fully-symmetric"),
        ("metadata-plan",), ("metadata-plan", 0, "binding-id"),
        ("metadata-plan", 0, "map-source"),
        *[("metadata-plan", 0, field) for field in ("space-id", "structure-id", "purposes")],
        *[("metadata-plan", 0, "map-source", field)
          for field in ("family", "version", "content-hash", "map")],
        ("metadata-plan", 0, "target-references"),
        ("metadata-plan", 0, "target-references", 0, "target-kind"),
        ("metadata-plan", 0, "target-references", 0, "target-id"),
        ("metadata-plan", 0, "evidence-refs"),
    ]
    rejected = []
    for field_path in paths:
        found = None
        for file, document in documents.items():
            if not file.startswith("catalog/"):
                continue
            for row_index, row in enumerate(document["routes"]):
                if row["ic"] in metadata_checks.ICS_WITHOUT_V2:
                    continue
                for profile_index, profile in enumerate(row["profiles"]):
                    value = profile
                    try:
                        for key in field_path:
                            value = value[key]
                    except (KeyError, IndexError):
                        continue
                    found = file, row_index, profile_index
                    break
                if found:
                    break
            if found:
                break
        require(found is not None, "No negative-control witness for " + str(field_path))
        for mode in ("missing", "wrong", "extra"):
            sample = copy.deepcopy(documents)
            file, row_index, profile_index = found
            parent = sample[file]["routes"][row_index]["profiles"][profile_index]
            for key in field_path[:-1]:
                parent = parent[key]
            key = field_path[-1]
            original = parent[key]
            if mode == "missing":
                del parent[key]
            elif mode == "wrong":
                parent[key] = wrong_value(original)
            elif isinstance(original, list):
                parent[key] = original + [copy.deepcopy(original[0]) if original else "extra"]
            elif isinstance(original, dict):
                parent[key] = {**original, "unexpected": True}
            else:
                parent["unexpected-" + str(key)] = copy.deepcopy(original)
            name = "static fact " + ".".join(map(str, field_path)) + " " + mode
            try:
                admit(sample, checked_copy, policy, builtin_documents, registrations)
            except ValueError as error:
                require("Profile provenance differs from V2" in str(error),
                        "Unexpected static-fact rejection: " + str(error))
                rejected.append(name)
            else:
                raise ValueError("Negative case accepted: " + name)
    rows = [row for path, document in documents.items() if path.startswith("catalog/")
            for row in document["routes"] if row["ic"] not in metadata_checks.ICS_WITHOUT_V2]
    profiles = {p["profileId"]: p for p in builtin_documents
                if isinstance(p, dict) and "profileId" in p}
    return (rejected + dynamic_checks.rejection_cases(rows, registrations, profiles, profile_value)
            + static_trace.rejection_cases(documents, checked_copy, policy, builtin_documents,
                                           partial(admit, registrations=registrations),
                                           metadata_checks.ICS_WITHOUT_V2))


def wrong_value(value):
    """Change a declared value while retaining its container and scalar types."""
    if isinstance(value, bool):
        return not value
    if isinstance(value, str):
        return "invalid-static-fact"
    if isinstance(value, list):
        return [wrong_value(value[0]), *copy.deepcopy(value[1:])] if value else ["invalid-static-fact"]
    if isinstance(value, dict):
        first = next(iter(value))
        return {key: wrong_value(item) if key == first else copy.deepcopy(item)
                for key, item in value.items()}
    raise ValueError("Unsupported static-fact negative value")
