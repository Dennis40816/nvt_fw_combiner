# Copyright (c) 2026. All rights reserved.
"""Verify IC disclosure declarations against their explicit migration owners offline."""

from __future__ import annotations

import hashlib
import json
from pathlib import Path


def validate(documents: dict, repository: Path) -> None:
    owners = repository / "profiles" / "built-in"
    trust = json.loads((owners / "package-trust-index.json").read_text(encoding="utf-8"))
    original = (owners / "ctrlram-postbuild-v2" / "catalog.json").read_bytes()
    postbuild = json.loads(original)
    registrations = [r for b in trust["bundles"] for r in b.get("runtimeRegistrations", [])
                     if r["workflowId"] in ("standard-merge", "ab-merge")]
    profiles = {p["profileId"]: p for b in trust["bundles"]
                for path in (owners / b["bundleDirectory"] / "profiles").glob("*.json")
                for p in [json.loads(path.read_text(encoding="utf-8"))]}
    families = {family["familyId"]: family for b in trust["bundles"]
                for path in (owners / b["bundleDirectory"] / "families").glob("*.json")
                for family in [json.loads(path.read_text(encoding="utf-8"))]}
    declaration_profiles = {identity for identity, profile in profiles.items()
                            if profile.get("sourceEnvelopeBinding") is not None or
                            any("commonFirmwareVersionFrom" in image_map.get("applicability", {})
                                for image_map in families.get(profile.get("mapBinding", {}).get("familyId"), {})
                                .get("imageMaps", []))}
    routes = {r["route-id"]: r for path, doc in documents.items() if path.startswith("catalog/")
              for r in doc["routes"]}
    all_ids = {ic for path, doc in documents.items() if path.startswith("ic/") for ic in doc["ic"]}
    found = set()
    envelopes = []
    for path, document in documents.items():
        if not path.startswith("ic/"):
            continue
        if "disclosure-postbuild" in document:
            envelopes.append(document["disclosure-postbuild"])
        for row in document.get("disclosure", []):
            ic = row["ic"]
            require(ic in document["ic"] and ic not in found, "Disclosure.IcIdentity")
            found.add(ic)
            expected = [p["processorId"] for p in postbuild["profiles"]
                        if p["icId"] == ic and p.get("availability", "runtime") == "runtime"]
            require(row.get("number-choice-profiles") == expected, "Disclosure.NumberChoiceDeclarations")
            standard = next(r for r in registrations if r["icId"] == ic and r["workflowId"] == "standard-merge")
            profile = profiles[standard["profileId"]]
            binding = profile["mapBinding"]
            dp = (len(binding["mapIds"]) > 1 and
                  {"tp-overlay", "customer-info"} <= set(binding["requiredRegionIds"]))
            require(row.get("dp-perspective") is dp, "Disclosure.DpPerspectiveDeclaration")
            expected_profiles = {(r["workflowId"], r["profileId"]) for r in registrations if r["icId"] == ic}
            summaries = row.get("profile-summaries", [])
            require(len(summaries) == len(expected_profiles) and
                    {(s["workflow"], s["profile-id"]) for s in summaries} == expected_profiles,
                    "Disclosure.ProfileSummaryDeclarations")
            for summary in summaries:
                expected_kind = "declaration" if summary["profile-id"] in declaration_profiles else "compiled"
                require(summary.get("summary-kind") == expected_kind, "Disclosure.ProfileSummaryDeclarations.Kind")
                route = routes.get(summary["route-id"])
                require(route is not None and route["ic"] == ic and route["workflow"] == summary["workflow"] and
                        any(p["profile-id"] == summary["profile-id"] for p in route["profiles"]),
                        "Disclosure.ProfileSummaryDeclarations.Route")
                selected = [s for s in route["selections"] if s["binding"] == summary["selection-id"]]
                require(len(selected) == 1, "Disclosure.ProfileSummaryDeclarations.Selection")
                selected = selected[0]
                layout = next(x for x in documents[selected["file"]]["layouts"] if x["id"] == selected["layout"])
                declaration = profiles[summary["profile-id"]]
                envelope = declaration.get("sourceEnvelopeBinding")
                if envelope is not None:
                    require(layout.get("source-envelope", {}).get("template-map") == envelope["layoutTemplateMapId"],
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
    require(len(envelopes) == 1, "Disclosure.NumberChoiceDeclarations.PostbuildEnvelope")
    envelope = envelopes[0]
    canonical = original.replace(b"\r\n", b"\n")
    require(envelope["document-json"].encode("utf-8").replace(b"\r\n", b"\n") == canonical and
            envelope["source-content-hash"] == hashlib.sha256(canonical).hexdigest(),
            "Disclosure.NumberChoiceDeclarations.PostbuildEnvelope")


def require(condition: bool, fact: str) -> None:
    if not condition:
        raise AssertionError(fact)
