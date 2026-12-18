# Copyright (c) 2026. All rights reserved.
"""Verify IC disclosure declarations against their explicit migration owners offline."""

from __future__ import annotations

import hashlib
import json
from pathlib import Path

if __package__:
    from . import ic_files_metadata_envelopes as metadata_checks
    from .ic_files import unique_pairs
else:
    import ic_files_metadata_envelopes as metadata_checks
    from ic_files import unique_pairs


def postbuild_catalog(documents: dict) -> dict:
    envelopes = [doc["disclosure-postbuild"] for path, doc in documents.items()
                 if path.startswith("ic/") and "disclosure-postbuild" in doc]
    error = "Disclosure.NumberChoiceDeclarations.PostbuildEnvelope"
    require(len(envelopes) == 1, error)
    envelope = envelopes[0]
    content = envelope["document-json"]
    require(hashlib.sha256(content.encode("utf-8")).hexdigest() == envelope["source-content-hash"], error)
    return json.loads(content, object_pairs_hook=unique_pairs)


def validate(documents: dict, repository: Path, contracts: dict, postbuild: dict) -> None:
    frozen = metadata_checks.frozen_values(repository)
    registrations = [r for b in frozen["bundles"] for r in b.get("runtimeRegistrations", [])
                     if r["workflowId"] in ("standard-merge", "ab-merge")]
    profiles = {p["profileId"]: p for p in frozen["documents"].values() if "profileId" in p}
    families = {family["familyId"]: family for family in frozen["documents"].values()
                if "familyId" in family}
    envelope_profiles = {identity for identity, profile in profiles.items()
                         if profile.get("sourceEnvelopeBinding") is not None}
    version_profiles = {identity for identity, profile in profiles.items()
                        if any("commonFirmwareVersionFrom" in image_map.get("applicability", {})
                               for image_map in families.get(profile.get("mapBinding", {}).get("familyId"), {})
                               .get("imageMaps", []))}
    routes = {r["route-id"]: r for path, doc in documents.items() if path.startswith("catalog/")
              for r in doc["routes"]}
    all_ids = {ic for path, doc in documents.items() if path.startswith("ic/") for ic in doc["ic"]}
    found = set()
    for path, document in documents.items():
        if not path.startswith("ic/"):
            continue
        for row in document.get("disclosure", []):
            ic = row["ic"]
            require(ic in document["ic"] and ic not in found, "Disclosure.IcIdentity")
            found.add(ic)
            expected = [p["processorId"] for p in postbuild["profiles"]
                        if p["icId"] == ic and p.get("availability", "runtime") == "runtime"]
            require(row.get("number-choice-profiles") == expected, "Disclosure.NumberChoiceDeclarations")
            unfrozen = ic in metadata_checks.ICS_WITHOUT_V2
            if unfrozen:
                # No V2 data: the same rules apply to the IC's own routes and layouts.
                own = [r for r in routes.values() if r["ic"] == ic]
                standard_layouts = [next(x for x in documents[s["file"]]["layouts"] if x["id"] == s["layout"])
                                    for r in own if r["workflow"] == "standard-merge" for s in r["selections"]]
                dp = (len({x["id"] for x in standard_layouts}) > 1 and {"tp-overlay", "customer-info"} <=
                      {region["id"] for x in standard_layouts for region in x["regions"]})
                expected_profiles = {(r["workflow"], p["profile-id"]) for r in own for p in r["profiles"]}
                versioned = any("commonFirmwareVersionFrom" in image_map.get("applicability", {})
                                for envelope in document.get("metadata-families", [])
                                for image_map in json.loads(envelope["document-json"]).get("imageMaps", []))
            else:
                standard = next(r for r in registrations if r["icId"] == ic and r["workflowId"] == "standard-merge")
                profile = profiles[standard["profileId"]]
                binding = profile["mapBinding"]
                dp = (len(binding["mapIds"]) > 1 and
                      {"tp-overlay", "customer-info"} <= set(binding["requiredRegionIds"]))
                expected_profiles = {(r["workflowId"], r["profileId"]) for r in registrations if r["icId"] == ic}
            require(row.get("dp-perspective") is dp, "Disclosure.DpPerspectiveDeclaration")
            summaries = row.get("profile-summaries", [])
            require(len(summaries) == len(expected_profiles) and
                    {(s["workflow"], s["profile-id"]) for s in summaries} == expected_profiles,
                    "Disclosure.ProfileSummaryDeclarations")
            for summary in summaries:
                # As in V2, a source envelope keeps only a Standard Merge summary declaration-only.
                if not unfrozen:
                    declaration_only = (summary["profile-id"] in version_profiles or
                                        (summary["workflow"] == "standard-merge" and
                                         summary["profile-id"] in envelope_profiles))
                    require_summary_kind(summary, declaration_only)
                route = routes.get(summary["route-id"])
                require(route is not None and route["ic"] == ic and route["workflow"] == summary["workflow"] and
                        any(p["profile-id"] == summary["profile-id"] for p in route["profiles"]),
                        "Disclosure.ProfileSummaryDeclarations.Route")
                selected = default_selection(documents, route, summary["selection-id"], contracts)
                layout = next(x for x in documents[selected["file"]]["layouts"] if x["id"] == selected["layout"])
                if unfrozen:
                    envelope = layout.get("source-envelope")
                    require_summary_kind(summary, versioned or
                                         (summary["workflow"] == "standard-merge" and envelope is not None))
                else:
                    envelope = profiles[summary["profile-id"]].get("sourceEnvelopeBinding")
                if envelope is not None:
                    # Q291 retired this map, so its envelope template is 512k. The frozen V2 source stays intact.
                    template = envelope["layoutTemplateMapId"].replace("nt51951-standard-merge-256k", "nt51951-standard-merge-512k")
                    require(unfrozen or
                            layout.get("source-envelope", {}).get("template-map") == template,
                            "Disclosure.ProfileSummaryDeclarations.Representative")
                else:
                    candidates = [s for r in routes.values() if r["ic"] == ic and
                                  any(p["profile-id"] == summary["profile-id"] for p in r["profiles"])
                                  for s in r["selections"]]
                    sizes = [int(next(x for x in documents[s["file"]]["layouts"]
                                      if x["id"] == s["layout"])["size"], 16) for s in candidates]
                    require(int(layout["size"], 16) == min(sizes),
                            "Disclosure.ProfileSummaryDeclarations.Representative")
    require(found == all_ids, "Disclosure.CompleteInventory")


def default_selection(documents: dict, route: dict, binding_id: str, contracts: dict) -> dict:
    """Match the default input groups, as MatchesMapInputSelection does for null slots."""
    rules = {doc["rule"]: doc for path, doc in documents.items() if path.startswith("rules/")}
    candidates = []
    for selection in route["selections"]:
        if selection["binding"] != binding_id:
            continue
        binding = next(b for b in documents[selection["file"]]["rules"] if b["id"] == binding_id)
        rule = rules[selection["rule"]]
        contract = contracts[selection["rule"]].get(binding.get("contract", rule.get("default-contract")))
        if contract is None:
            continue
        # The AB function-open default selects firmware group members without auxiliary inputs.
        auxiliary = {item["slot-id"] for item in contract["inputs"] if item["artifact-class"] == "auxiliary"}
        requested = ({slot for group in contract["groups"] for slot in group["inputs"]} - auxiliary
                     if route["workflow"] == "ab-merge" else None)
        matches = True
        for group in contract["groups"]:
            applicable = set(group["applicable"])
            selected = (applicable & requested if requested is not None else
                        set(group["applicable"][:group["min"]]))
            declared = applicable & selection["facts"].keys()
            if ((requested is not None and (set(group["inputs"]) & requested) - applicable) or
                    not group["min"] <= len(selected) <= min(group["max"], len(applicable)) or
                    selected != declared):
                matches = False
                break
        if matches:
            candidates.append(selection)
    require(len(candidates) == 1, "Disclosure.ProfileSummaryDeclarations.Selection")
    return candidates[0]


def require_summary_kind(summary: dict, declaration_only: bool) -> None:
    require(summary.get("summary-kind") == ("declaration" if declaration_only else "compiled"),
            "Disclosure.ProfileSummaryDeclarations.Kind")


def require(condition: bool, fact: str) -> None:
    if not condition:
        raise AssertionError(fact)
