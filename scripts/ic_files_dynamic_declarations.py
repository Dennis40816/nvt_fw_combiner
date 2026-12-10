# Copyright (c) 2026. All rights reserved.
"""Compare dynamic publication declarations with their exact retained V2 owners."""

from __future__ import annotations

import copy
import json
import re
from pathlib import Path

if __package__:
    from . import ic_files_static_trace as static_trace
else:
    import ic_files_static_trace as static_trace


def validate_documents(documents, repository):
    """Compare numeric context and discriminator views with retained V2 facts."""
    owners = repository / "profiles/built-in"
    trust = json.loads((owners / "package-trust-index.json").read_text(encoding="utf-8"))
    registrations = [row for bundle in trust["bundles"]
                     for row in bundle.get("runtimeRegistrations", [])]
    profiles = {profile["profileId"]: profile for bundle in trust["bundles"]
                for path in (owners / bundle["bundleDirectory"] / "profiles").glob("*.json")
                for profile in [json.loads(path.read_text(encoding="utf-8"))]}
    families = {(family["familyId"], family["familyVersion"]): family
                for bundle in trust["bundles"]
                for path in (owners / bundle["bundleDirectory"] / "families").glob("*.json")
                for family in [json.loads(path.read_text(encoding="utf-8"))]}
    postbuild = json.loads((owners / "ctrlram-postbuild-v2/catalog.json").read_text(encoding="utf-8"))
    processors = {row["processorId"]: row for row in postbuild["profiles"]}
    rows = [row for path, document in documents.items() if path.startswith("catalog/")
            for row in document["routes"]
            if row["workflow"] in ("ctrlram-replace", "general-replace")]
    for path, document in documents.items():
        if not path.startswith("ic/"):
            continue
        numeric = [row for row in rows if row["ic"] in document["ic"]]
        if numeric:
            # This is the positive-integer input domain, not a new route-wide
            # upper bound. Map applicability and plan selectors retain bounds.
            require(any(profiles[p["profile-id"]].get("icNumberInputMode") in
                        ("single-selector", "cascade-selector", "numeric-selector")
                        for row in numeric for p in row["profiles"]),
                    "Missing V2 numeric input owner: " + path)
            require(any(selector["kind"] == "single" for row in registrations
                        if row["icId"] in document["ic"] and "postbuildProcessorId" in row
                        for selector in processors[row["postbuildProcessorId"]]["planSelectors"]),
                    "Missing V2 positive count owner: " + path)
            topology = document.get("topology")
            require(topology == {"kind": "numeric", "min-count": 1}
                    and type(topology["min-count"]) is int,
                    "Numeric topology differs from V2 input domain: " + path)
        for row in numeric:
            for selection in row["selections"]:
                count = selection["facts"].get("ic-count")
                require(type(count) is int and count >= 1,
                        "Missing integer ic-count: " + row["route-id"])
                for reference in row["profiles"]:
                    profile = profiles[reference["profile-id"]]
                    binding = profile["mapBinding"]
                    family = families[(binding["familyId"], binding["familyVersion"])]
                    maps = [m for m in family["imageMaps"] if m["mapId"] in binding["mapIds"]]
                    exact = [m for m in maps if m["mapId"] == row["map-variant"]]
                    require(any(accepts_count(m["applicability"]["topologyRequirement"], count)
                                for m in exact or maps),
                            "ic-count differs from V2 map applicability: " + row["route-id"])
                    mode = profile.get("icNumberInputMode")
                    require(mode in ("single-selector", "cascade-selector", "numeric-selector", None)
                            and (mode != "single-selector" or count == 1),
                            "ic-count differs from V2 input mode: " + row["route-id"])
                    matches = [r for r in registrations if r["icId"] == row["ic"]
                               and r["profileId"] == profile["profileId"]
                               and r["workflowId"] == row["workflow"]]
                    for registration in matches:
                        if "postbuildProcessorId" not in registration:
                            continue
                        selectors = processors[registration["postbuildProcessorId"]]["planSelectors"]
                        require(any(accepts_selector(selector, count) for selector in selectors),
                                "ic-count differs from V2 postbuild selector: " + row["route-id"])
        if "NT51925" in document["ic"]:
            registration = next(row for row in registrations if row["icId"] == "NT51925"
                                and row["workflowId"] == "standard-merge")
            binding = profiles[registration["profileId"]]["mapBinding"]
            family = families[(binding["familyId"], binding["familyVersion"])]
            expected = discriminator_views(family, binding)
            require(document.get("read-views") == expected,
                    "Discriminator read views differ from V2: " + path)
            for view in expected:
                layout = next(layout for layout in document["layouts"] if layout["id"] == view["map"])
                require(layout.get("read-view") == view["id"],
                        "Discriminator layout association differs from V2: " + view["map"])


def accepts_count(requirement, count):
    kind = requirement["kind"]
    if kind == "none":
        return True
    if kind == "single":
        return count == 1
    if kind == "exact-count":
        return count == requirement["chipCount"]
    require(kind == "cascade", "Unsupported V2 topology requirement: " + kind)
    return count >= requirement["minimumChipCount"] and (
        "maximumChipCount" not in requirement or count <= requirement["maximumChipCount"])


def accepts_selector(selector, count):
    kind = selector["kind"]
    if kind == "single":
        return count == 1
    if kind == "exact-count":
        return count == selector["count"]
    if kind == "generic-cascade":
        return count >= 2
    require(kind == "count-range", "Unsupported V2 postbuild selector: " + kind)
    return selector["minimumCount"] <= count <= selector["maximumCount"]


def discriminator_views(family, binding):
    """Geometry-only read views: no metadata inspection binding is invented."""
    require(not family.get("fullImageMetadataViews"), "V2 discriminator inspection views need explicit projection")
    return [{"id": image_map["mapId"], "map": image_map["mapId"],
             "members": image_map["applicability"]["memberIds"], "metadata": "none",
             "access": "read-only", "evidence-refs": image_map["evidenceRefs"],
             "source": {"family": binding["familyId"], "version": binding["familyVersion"],
                        "content-hash": binding["familyContentHash"]},
             "capacity": hex(image_map["applicability"]["capacityBytes"])}
            for image_map in family["imageMaps"] if image_map["mapId"] in binding["mapIds"]
            and "commonFirmwareVersionFrom" in image_map["applicability"]]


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
        require(not dynamic or profile == project_profile(source, row["map-variant"], True,
                publish_static=static_trace.required(row, source)),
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
