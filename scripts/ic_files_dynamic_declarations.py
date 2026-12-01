# Copyright (c) 2026. All rights reserved.
"""Compare dynamic publication declarations with their exact retained V2 owners."""

from __future__ import annotations

import copy
import re
from pathlib import Path


def require(condition, message):
    if not condition:
        raise ValueError(message)


def expected_publication(row, rows, registrations, profiles):
    workflow = row["workflow"]
    if workflow not in ("ctrlram-replace", "general-merge"):
        return None
    matches = [registration for registration in registrations
               if registration["icId"] == row["ic"] and registration["workflowId"] == workflow
               and any(profile["profile-id"] == registration["profileId"]
                       and profile["profile-version"] == registration["profileVersion"]
                       for profile in row["profiles"])]
    require(len(matches) == 1, "No exact V2 dynamic registration: " + row["route-id"])
    registration = matches[0]
    if workflow == "general-merge":
        return {"logical-family-id": registration["familyId"]}
    bank = len(row["profiles"]) == 2
    value = {}
    for field, source in (("report-metadata-routes", "reportMetadataMapId"),
                          ("memory-layout-routes", "memoryLayoutContextMapId")):
        map_id = None if bank and field == "report-metadata-routes" else registration.get(source)
        counterparts = []
        if map_id is not None:
            candidates = [candidate for candidate in rows
                          if candidate["ic"] == row["ic"] and candidate["workflow"] == "standard-merge"
                          and any(map_id in profiles[profile["profile-id"]]["mapBinding"]["mapIds"]
                                  for profile in candidate["profiles"])]
            exact = [candidate for candidate in candidates if candidate["map-variant"] == map_id]
            candidates = exact or candidates
            require(len(candidates) == 1, "No exact same-IC Standard counterpart: " + row["route-id"])
            counterparts = [{"route-id": candidates[0]["route-id"], "map-id": map_id}]
        value[field] = counterparts
    if bank:
        # RuntimeReferenceBankReplaceV2CompilationContext owns this identity rule.
        local_id = registration["profileId"]
        require("-ctrlram-replace-" in local_id, "Invalid V2 bank local profile")
        value["composite-profile-id"], value["composite-profile-version"] = bank_identity(local_id)
    return value


def bank_identity(local_id):
    """Read the retained V2 identity literals; refuse an unrecognized owner rule."""
    source = (Path(__file__).resolve().parents[1] / "src/NvtFwCombiner.Domain/Composition/"
              "RuntimeReferenceBankReplaceV2CompilationContext.cs").read_text(encoding="utf-8")
    segment = re.search(r'const string localSegment = "([^"]+)";', source)
    prefix = re.search(r'DefinitionId = Local\.ProfileId\.Insert\(segment \+ 1, "([^"]+)"\);', source)
    version = re.search(r'Version = "([^"]+)";', source)
    require(segment is not None and prefix is not None and version is not None,
            "Unrecognized V2 bank definition identity owner")
    require(segment[1] in local_id, "Invalid V2 bank local profile")
    position = local_id.index(segment[1]) + 1
    return local_id[:position] + prefix[1] + local_id[position:], version[1]


def compare(row, expected, profiles, project_profile):
    require(row.get("dynamic-publication") == expected,
            "Dynamic publication differs from V2: " + row["route-id"])
    dynamic = row["workflow"] in ("ctrlram-replace", "general-replace", "general-merge")
    for profile in row["profiles"]:
        source = profiles[profile["profile-id"]]
        mode = source.get("icNumberInputMode") if dynamic else None
        require(profile.get("ic-number-input-mode") == mode,
                "Dynamic input mode differs from V2: " + row["route-id"])
        require(not dynamic or profile == project_profile(source, row["map-variant"], True),
                "Profile provenance differs from V2: " + row["route-id"])


def check(rows, registrations, profiles, project_profile):
    for row in rows:
        compare(row, expected_publication(row, rows, registrations, profiles), profiles, project_profile)


def rejection_cases(rows, registrations, profiles, project_profile):
    """Exercise missing, wrong and extra values for every declared dynamic fact."""
    rejected = []
    for row in rows:
        expected = expected_publication(row, rows, registrations, profiles)
        paths = []
        if expected is not None:
            paths.append(("dynamic-publication",))
            for key, value in expected.items():
                paths.append(("dynamic-publication", key))
                if isinstance(value, list) and value:
                    paths.extend(("dynamic-publication", key, 0, field) for field in ("route-id", "map-id"))
        if row["workflow"] in ("ctrlram-replace", "general-replace", "general-merge"):
            paths.extend(("profiles", index, "ic-number-input-mode")
                         for index, profile in enumerate(row["profiles"])
                         if "icNumberInputMode" in profiles[profile["profile-id"]])
        for path in paths:
            for mode in ("missing", "wrong", "extra"):
                sample = copy.deepcopy(row)
                parent = sample
                for key in path[:-1]:
                    parent = parent[key]
                key = path[-1]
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
                    parent["unexpected-" + str(key)] = original
                try:
                    compare(sample, expected, profiles, project_profile)
                except ValueError as error:
                    require(str(error).startswith(("Dynamic publication differs from V2:",
                            "Dynamic input mode differs from V2:", "Profile provenance differs from V2:")),
                            "Unrelated dynamic negative-control failure: " + str(error))
                    rejected.append("dynamic " + row["route-id"] + " " + ".".join(map(str, path)) + " " + mode)
                else:
                    raise ValueError("Dynamic negative case accepted: " + str(path) + " " + mode)
    return rejected


def wrong_value(value):
    """Change a value without changing its declared container shape."""
    if isinstance(value, str):
        return "invalid-dynamic-fact"
    if isinstance(value, list):
        return [wrong_value(value[0]), *copy.deepcopy(value[1:])] if value else [
            {"route-id": "undeclared-route", "map-id": "undeclared-map"}]
    if isinstance(value, dict):
        first = next(iter(value))
        return {key: wrong_value(item) if key == first else copy.deepcopy(item)
                for key, item in value.items()}
    raise ValueError("Unsupported dynamic negative-control value")
