# Copyright (c) 2026. All rights reserved.
"""Exact V2 operation traces for published map-bound and ordinary CtrlRAM routes."""

from __future__ import annotations

import copy


def required(row, profile):
    return ((row["workflow"] == "standard-merge"
             and len(row["selections"]) == 1 and not profile.get("sourceEnvelopeBinding"))
            or row["workflow"] == "ab-merge"
            or (row["workflow"] == "ctrlram-replace" and len(row["profiles"]) == 1))


def value(profile):
    return {
        "operations": [{"operation-id": item["operationId"], "sequence": item["sequence"],
                        "reason": item["reason"]} for item in profile["operations"]],
        "validations": [{"rule-id": item["ruleId"], "issue-code": item["issueCode"],
                         "view-id": item["viewId"]} for item in profile.get("validations", [])],
    }


def rejection_cases(documents, checked_copy, policy, builtin_documents, admit):
    paths = [("static-trace",), ("static-trace", "operations"),
             *[("static-trace", "operations", 0, key)
               for key in ("operation-id", "sequence", "reason")],
             ("static-trace", "validations"),
             *[("static-trace", "validations", 0, key)
               for key in ("rule-id", "issue-code", "view-id")]]
    rejected = []
    for field_path in paths:
        found = None
        for file, document in documents.items():
            if not file.startswith("catalog/"):
                continue
            for row_index, row in enumerate(document["routes"]):
                for profile_index, profile in enumerate(row["profiles"]):
                    original = profile
                    try:
                        for key in field_path:
                            original = original[key]
                    except (KeyError, IndexError):
                        continue
                    found = file, row_index, profile_index, original
                    break
                if found:
                    break
            if found:
                break
        if found is None:
            raise ValueError("Missing trace negative-control witness: " + str(field_path))
        file, row_index, profile_index, original = found
        for mode in ("missing", "wrong", "extra"):
            sample = copy.deepcopy(documents)
            parent = sample[file]["routes"][row_index]["profiles"][profile_index]
            for key in field_path[:-1]:
                parent = parent[key]
            key = field_path[-1]
            if mode == "missing":
                del parent[key]
            elif mode == "wrong":
                parent[key] = original + 1 if isinstance(original, int) else "wrong-trace"
            elif isinstance(original, list):
                parent[key] = original + [copy.deepcopy(original[0]) if original else "extra"]
            elif isinstance(original, dict):
                parent[key] = {**original, "unexpected": True}
            else:
                parent["unexpected-" + str(key)] = copy.deepcopy(original)
            name = "static trace " + ".".join(map(str, field_path)) + " " + mode
            try:
                admit(sample, checked_copy, policy, builtin_documents)
            except ValueError as error:
                if "Profile provenance differs from V2" not in str(error):
                    raise ValueError("Unexpected trace rejection: " + str(error)) from error
                rejected.append(name)
            else:
                raise ValueError("Negative case accepted: " + name)
    return rejected
