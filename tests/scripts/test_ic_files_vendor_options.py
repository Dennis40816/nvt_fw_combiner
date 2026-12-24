# Copyright (c) 2026 MSP/FW3. All rights reserved.
"""Vendor declaration admission and preservation of the frozen route semantics."""

from __future__ import annotations

import copy
import json
from pathlib import Path
import subprocess

import pytest

from scripts import check_ic_files as checker
from scripts import ic_files_metadata_envelopes as envelopes
from scripts import ic_files_vendor_options as vendors
from scripts.ic_files import GROUP_REFS, node_from


ROOT = Path(__file__).resolve().parents[2]
BASE = "e6cf1d0160fecc0bae7c1ed7c802425dbf3d690f"
DECLARATION = "catalog/vendor-options.yaml"
# ADR 0099 retired General Replace after BASE was frozen.
RETIRED_WORKFLOW = "general-replace"
# Item 46 renamed General Merge to Customized Merge after BASE was frozen. The route ID carries the name length.
RENAMED = (("13-general-merge", "16-customized-merge"), ("general-merge", "customized-merge"),
           ("General Merge", "Customized Merge"))
# Item 55 enables the INX footer after BASE was frozen.
ENABLED_AFTER_BASE = "NfcInxFooter"


# Apply only the 2026-12-15 owner-decided differences to an in-memory frozen row, then compare it in full.
REPLACED_PLANS = ("standard-merge-for-nt51950-standard-merge-256k", "standard-merge-for-nt51951-with-ldc")
REPLACED_CONTRACTS = ("nt51950-standard-merge-dp-perspective", "nt51951-standard-merge-with-ldc",
                      "nt51951-standard-merge-256k-with-ldc")
REASONS = {
    "Rule-scoped Standard Merge preservation for DP and TP only: retain immutable input content through the FF-initialized overlay, including extended output. Selected optional sources remain unknown. No header/CRC verification or recalculation is claimed.":
        "Rule-scoped Standard Merge preservation for DP and TP only: copy the whole DP onto the FF-initialized output, then overwrite the TP window, including extended output. Selected optional sources remain unknown. No header/CRC verification or recalculation is claimed.",
    "Rule-scoped Standard Merge preservation for every selected immutable DP, TP and optional LDC source through the FF-initialized overlay, including extended output. Differing overlaps refuse atomically. No header/CRC verification or recalculation is claimed.":
        "Rule-scoped Standard Merge preservation for every selected immutable DP, TP and optional LDC source through the FF-initialized DP base, then TP and whole-file LDC copies, including extended output. Later bytes overwrite without conflict errors or warnings. No header/CRC verification or recalculation is claimed.",
    "Rule-scoped Standard Merge provenance through the DP/TP overlay followed by optional same-address primary LDC copies selected by observed TP IC count. TP and LDC windows are disjoint, so this equals DP then LDC then TP. No header/CRC verification or recalculation is claimed.":
        "Rule-scoped Standard Merge provenance through the whole-DP base, then TP overwrite and optional same-address primary LDC overwrite selected by observed TP IC count. Overlaps produce no conflict error or warning. No header/CRC verification or recalculation is claimed.",
    "Owner-approved DP Perspective merge writes the full DP container, then the declared TP overlay only.":
        "Owner-approved DP Perspective merge writes the full DP container, then replaces only the declared TP range.",
    "Overlay the whole DP and declared TP window, then paste optional primary LDC windows at the same flash addresses. TP [0xA000, 0x37000) and LDC windows are disjoint, so this equals DP then LDC then TP; the 0x37000 page stays DP.":
        "Copy the whole DP, overwrite TP [0xA000, 0x37000), then overwrite optional primary LDC windows at the same flash addresses without conflict errors or warnings; the 0x37000 page stays DP.",
}
FINGERPRINTS = {
    "6e425a4e4c2d90f7561a3c9d228e89e5141bd6250c41951274d2ba9a8f4e5cf6": "a925d65b4a030998b6f9ef0c6b2f6a5de54bcda6dae93f6c15ba1984269bd148",
    "81d6cc6e9e08299149c48a3a68fc7095d8bdc5d016db0bccda044c8e6718578a": "4f8af6c8773a3cca71766145a33a1f359d9b087ae3d2c535c4f714ca717ebec8",
    "053fd8bfc69dd3979bf24fb3b4b01a0beff86b745ca2c90fe764f208d0fc38b9": "2f147b6cc47e888b9554aa1f5d113b71a62378bfcfadd1ef3ff0958a897aaf7e",
    "cc07b82fd8399132f5edb24f1a3530c3dd2d7a11aa34c6ac0e05375b7fc6361f": "144f560dfaa600b31cd0d12cf4b5cf126193e201f3b786beb37998b0fcba36b5",
    "8aeb0d0702dabb2ffa397c7d5ad01880081a453e303e45da2d2eb3636aa7cc3f": "8dc219da03d576a1f4d7bc42c62cc145aa31e40746378c1b7c57e98c3d5550a3",
}


def expected_standard_merge(path, document):
    if path in ("ic/nt51950.yaml", "ic/nt51951.yaml"):
        for binding in document["rules"]:
            if "-standard-merge-dp-perspective@" in binding["id"]:
                for link in binding["plan-bindings"]:
                    for declaration in link.get("integrity", []):
                        if declaration["id"] == "header-crc":
                            declaration["reason"] = REASONS[declaration["reason"]]
    elif path == "rules/standard-merge.yaml":
        for plan in document["plans"]:
            if plan["id"] in REPLACED_PLANS:
                assert plan["steps"][0] == {
                    "kind": "overlay", "id": "overlay-selected-inputs", "overlap": "reject",
                    "from": [{"space": "dp-input"},
                             {"space": "tp-input", "region": "slice-steps-overlay-tp-from-tp-input"}],
                    "to": {"space": "output-image", "region": "dp-container"}, "from-fields": [],
                }
                plan["steps"][:1] = [
                    {"kind": "copy", "id": "copy-dp-container", "overlap": "reject",
                     "from": {"space": "dp-input", "region": "dp-container"},
                     "to": {"space": "output-image", "region": "dp-container"}},
                    {"kind": "copy", "id": "overlay-tp", "overlap": "replace-existing",
                     "from": {"space": "tp-input", "region": "slice-steps-overlay-tp-from-tp-input"},
                     "to": {"space": "output-image", "region": "slice-steps-overlay-tp-from-tp-input"}},
                ]
        for contract in document["contracts"]:
            if contract["id"] in REPLACED_CONTRACTS:
                for access in contract["access"]:
                    if access["region"] == "dp-container":
                        access["reason"] = REASONS[access["reason"]]
    elif path.startswith("catalog/"):
        for route in document["routes"]:
            if route["ic"] not in ("NT51950", "NT51951") or route["workflow"] != "standard-merge":
                continue
            operations = route["profiles"][0]["static-trace"]["operations"]
            assert operations[0] == {"operation-id": "overlay-selected-inputs", "sequence": 100,
                                     "reason": "Overlay all selected immutable inputs at their own addresses."}
            if route["selections"][0]["plan"] not in REPLACED_PLANS:
                operations[0]["reason"] = "Exclusive merge of all selected immutable inputs at their own addresses."
                continue
            for selection in route["selections"]:
                selection["v2-plan-fingerprint"] = FINGERPRINTS[selection["v2-plan-fingerprint"]]
            for operation in operations[1:]:
                assert operation["reason"] == "Paste the optional primary LDC window at the same flash address for the observed TP IC count."
                operation["sequence"] += 100
                operation["reason"] = "Replace the optional primary LDC window after DP and TP."
            operations[:1] = [
                {"operation-id": "copy-dp-container", "sequence": 100,
                 "reason": f"Copy the selected {route['ic']} full DP Perspective container into the output image."},
                {"operation-id": "overlay-tp", "sequence": 200,
                 "reason": "Overlay owner-approved TP firmware while retaining DP customer information outside the overlay."},
            ]
    return document


# Item 93 hangs the TP areas under tp-region after BASE was frozen:
# file -> (TP start, TP end, prefix gap, new first TP gap, old prefix end, tp-region precedes the prefix gap).
TP_REGION_PARTS = {
    "parts/nt51929.facts.yaml": (0x7000, 0x40000, "gap-prefix-offset0000", "gap-7000", "0x7100", False),
    "parts/nt51950.facts.yaml": (0xA000, 0x37000, "gap-prefix-offset00000", "gap-a000", "0xA11C", True),
}


def expect_tp_region_facts(path, source):
    """Applies only the declared TP region move to a frozen facts file, before its includes are expanded."""
    start, end, prefix, first_gap, prefix_end, tp_first = TP_REGION_PARTS[path]
    document = source.root.plain()
    # tp-code is the whole-area region of the DP layouts and keeps its parent.
    moved = added = 0
    for fact_set in document["fact-sets"]:
        regions = fact_set.get("regions", [])
        for region in regions:
            if (region.get("parent") == "flash-image" and region["id"] not in (prefix, "tp-code")
                    and start <= int(region["start"], 16) and int(region["end"], 16) <= end):
                region["parent"] = "tp-region"
                moved += 1
        for at, region in enumerate(regions):
            if region["id"] == prefix and region["end"] == prefix_end:
                region["end"] = f"0x{start:X}"
                parent = {**region, "id": "tp-region", "start": f"0x{start:X}", "end": f"0x{end:X}",
                          "kind": "image", "owner": "tp", "write-constraint": "explicit-range"}
                gap = {**region, "id": first_gap, "start": f"0x{start:X}", "end": prefix_end, "parent": "tp-region"}
                regions[at:at + 1] = [parent, region, gap] if tp_first else [region, parent, gap]
                added += 1
                break
    assert moved and added == 1, path
    source.root = node_from(document, 1)


def expected_tp_families(document):
    for family in document.get("metadata-families", []):
        declared = json.loads(family["document-json"])
        envelopes.apply_tp_region_graph(declared)
        family["document-json"] = json.dumps(declared)
    return document


# Item 93 adds operation labels only; the frozen physical maps and rule contracts stay intact.
# (file, fact-set) -> (Initial Code start, end, access, DP input space).
DP_REGION_FACTS = {
    ("nt51917.facts", "shared-regions-full-flash-unmapped-tail"): (0x3C000, 0x40000, "hidden", "flash"),
    ("nt51917.facts", "shared-regions-and-fields-dpcmi"): (0x3C000, 0x40000, "whole", "dp-input"),
    ("nt51923.facts", "shared-regions-dp-code"): (0x3E000, 0x40000, "hidden", "dp-input"),
    ("nt51925.facts", "shared-regions-full-flash-dp-code"): (0x3E000, 0x40000, "hidden", "flash"),
    ("nt51925.facts", "shared-regions-and-fields-dpcmi"): (0x3E000, 0x40000, "whole", "dp-input"),
    ("nt51926.facts", "shared-regions-full-flash-dp-code"): (0x3E000, 0x40000, "hidden", "flash"),
    ("nt51927.dp-code", None): (0x3C000, 0x40000, "whole", "dp-input"),
    ("nt51927.facts", "shared-regions-full-flash-unmapped-tail"): (0x3C000, 0x40000, "hidden", "flash"),
    ("nt51927.facts", "shared-regions-and-fields-dpcmi"): (0x3C000, 0x40000, "whole", "dp-input"),
    ("nt51928.facts", "shared-regions-preserved-non-tp-tail"): (0x3C000, 0x40000, "hidden", "flash"),
    ("nt51929.facts", "shared-regions-and-fields-nf-ctrlram"): (0, 0x6000, "hidden", "flash"),
    ("nt51929.facts", "shared-regions-and-fields-dpcmi"): (0, 0x6000, "whole", "dp-input"),
    ("nt51950.facts", "shared-regions-and-fields-gap-a120"): (0, 0xA000, "hidden", "flash"),
    ("nt51950.facts", "shared-regions-and-fields-tp-svn"): (0, 0xA000, "hidden", None),
    ("nt51951.facts", "shared-regions-and-fields-tp-svn"): (0, 0xA000, "hidden", None),
    ("nt51951.facts", "shared-regions-and-fields-gap-a120"): (0, 0xA000, "hidden", "flash"),
}


def expect_dp_operation_regions(path, source):
    """Apply the declared DP labels before frozen includes and copies expand."""
    document = source.root.plain()
    for row in document.get("fact-sets", document.get("layouts", [document])):
        regions = row.get("regions", [])
        bounds = DP_REGION_FACTS.get((document.get("part"), row.get("id")))
        if path in ("ic/nt51923.yaml", "ic/nt51926.yaml") and "standard-merge" in row.get("id", ""):
            bounds = (0x3E000, 0x40000, "whole", "dp-input")
        if bounds is not None:
            start, end, access, dp_space = bounds
            regions.append({
                "id": "initial-code-region", "space": "flash", "start": f"0x{start:X}", "end": f"0x{end:X}",
                "kind": "code", "owner": "dp", "access": access, "origin": "operation",
            })
            if dp_space is not None:
                regions.append({"id": "dp-region", "space": dp_space, "start": f"0x{start:X}",
                                "end": f"0x{end:X}", "origin": "operation"})
        if document.get("part") == "nt51950.facts" and row.get("id") == "shared-regions-full-flash-tail":
            regions.append({"id": "initial-code-region-after-tp", "space": "flash", "start": "0x38000",
                            "end": "0x3E000", "kind": "code", "owner": "dp", "access": "hidden", "origin": "operation"})
        if path in ("ic/nt51950.yaml", "ic/nt51951.yaml") and "standard-merge" in row.get("id", ""):
            container = next(region for region in regions if region["id"] == "dp-container")
            regions.append({"id": "dp-region", "space": "dp-input", "start": "0x0",
                            "end": container["end"], "origin": "operation"})
            if path == "ic/nt51950.yaml" and row["id"] == "nt51950-standard-merge-256k":
                regions.append({"id": "initial-code-region-after-tp", "space": "flash", "start": "0x38000",
                                "end": "0x3E000", "kind": "code", "owner": "dp", "access": "explicit", "origin": "operation"})
        for include in row.get("include", []):
            if include["file"] == "parts/nt51927.dp-code.yaml":
                include["region-refs"].extend(["initial-code-region", "dp-region"])
    source.root = node_from(document, 1)


# The NT51951 AB layouts name the DP bytes behind each TP after BASE was frozen. Each child sits right after its parent.
# parent -> children as (id, start, end, kind, owner, access).
NAMED_DP_REGIONS = {
    "a-dp-after-tp": [
        ("a-customer-info", "0x37000", "0x38000", "data", "customer", "explicit"),
        ("a-dp-after-customer-info", "0x38000", "0x40000", "unmapped", "unknown", "hidden"),
        ("a-dp-header-backup", "0x40000", "0x41000", "data", "dp", "hidden"),
        ("a-dp-after-header-backup", "0x41000", "0x80000", "unmapped", "unknown", "hidden"),
    ],
    "b-dp-after-tp": [
        ("b-customer-info", "0xB7000", "0xB8000", "data", "customer", "explicit"),
        ("b-dp-after-customer-info", "0xB8000", "0x100000", "unmapped", "unknown", "hidden"),
    ],
}


def expect_named_dp_regions(source, family_source=None):
    """Adds the declared named children to frozen NT51951 AB facts, maps and metadata."""
    document = source.root.plain()
    physical = "physical-maps" in document
    if physical:
        for layout in document["layouts"]:
            if layout.get("banks"):
                layout["physical-map"] = document["physical-maps"][0]["id"]
    added = 0
    for fact_set in document["physical-maps"] if physical else document["fact-sets"]:
        regions = fact_set.get("regions", [])
        for parent, children in NAMED_DP_REGIONS.items():
            at = next((index for index, region in enumerate(regions) if region["id"] == parent), None)
            if at is None:
                continue
            if physical:
                children = list(children)
                if parent == "a-dp-after-tp":
                    children[-1:] = [
                        ("ldc-primary", "0x41000", "0x5E000", "data", "ldc", "hidden"),
                        ("a-unmapped-after-ldc", "0x5E000", "0x80000", "unmapped", "unknown", "hidden"),
                    ]
                else:
                    children[-1:] = [
                        ("b-dp-after-customer-info", "0xB8000", "0xC0000", "unmapped", "unknown", "hidden"),
                        ("ldc-backup", "0xC0000", "0xE1000", "data", "ldc", "hidden"),
                        ("b-unmapped-after-ldc", "0xE1000", "0x100000", "unmapped", "unknown", "hidden"),
                    ]
            regions[at + 1:at + 1] = [
                {"id": child, "space": "flash", "start": start, "end": end, "kind": kind, "owner": owner,
                 "parent": parent, "access": access, **({"align": 1} if physical else {}), "origin": "map"}
                for child, start, end, kind, owner, access in children]
            added += len(children)
    assert added == (9 if physical else 6), added
    source.root = node_from(document, 1)
    if family_source is not None:
        families = family_source.root.plain()
        family = families["metadata-families"][0]
        declared = json.loads(family["document-json"])
        assert declared["familyId"] == "nt51950-ab-merge"
        base = next(group for group in declared["regionSets"]
                    if group["regionSetId"] == "nt51951-ab-merge-1024k-seed-and-placement")
        declared["regionSets"].append({
            "regionSetId": "nt51951-ab-bank-tails", "addressSpaceId": "flash",
            "regions": [
                {"regionId": region["id"], "parentRegionId": region["parent"],
                 "owner": region["owner"], "kind": region["kind"],
                 "range": {"start": int(region["start"], 16),
                           "length": int(region["end"], 16) - int(region["start"], 16)},
                 "writeConstraint": "explicit-range" if region["access"] == "explicit" else "forbidden",
                 "alignment": 1}
                for region in document["physical-maps"][0]["regions"]
                if region.get("parent") in NAMED_DP_REGIONS],
            "evidenceRefs": base["evidenceRefs"],
        })
        image = next(image for image in declared["imageMaps"] if image["mapId"] == "nt51951-ab-merge-1024k")
        image["regionSetIds"].append("nt51951-ab-bank-tails")
        family["document-json"] = json.dumps(declared)
        family_source.root = node_from(families, 1)


# NT51951 Standard Merge names the LDC bytes after BASE was frozen. The 0x42000 page between the two parts stays unnamed.
# (id, start, end, kind, owner) inside the frozen unmapped suffix, which now starts where the last one ends.
STANDARD_MERGE_LDC_REGIONS = (
    ("unmapped-before-ldc", 0x38000, 0x41000, "unmapped", "unknown"),
    ("ldc-primary-low", 0x41000, 0x42000, "data", "ldc"),
    ("unmapped-between-ldc", 0x42000, 0x43000, "unmapped", "unknown"),
    ("ldc-primary-high", 0x43000, 0x5E000, "data", "ldc"),
)
LDC_SUFFIX_START = 0x5E000


def expect_standard_merge_ldc_regions(source, family_source):
    """Adds the LDC ranges to the frozen NT51951 Standard Merge layouts and gives their maps their own DP sets."""
    document = source.root.plain()
    families = family_source.root.plain()
    [family] = [family for family in families["metadata-families"]
                if family["source-path"].endswith("/nt51950-nt51951-dp-perspective.json")]
    declared = json.loads(family["document-json"])
    for size in ("512k", "1024k"):
        [layout] = [layout for layout in document["layouts"] if layout.get("id") == f"nt51951-standard-merge-{size}"]
        [at] = [index for index, region in enumerate(layout["regions"]) if region["id"] == "unmapped-suffix"]
        suffix = layout["regions"][at]
        assert suffix["start"] == "0x38000", suffix
        layout["regions"][at:at + 1] = [
            {**suffix, "id": name, "start": f"0x{start:X}", "end": f"0x{end:X}", "kind": kind, "owner": owner}
            for name, start, end, kind, owner in STANDARD_MERGE_LDC_REGIONS
        ] + [{**suffix, "start": f"0x{LDC_SUFFIX_START:X}"}]

        [shared] = [item for item in declared["regionSets"] if item["regionSetId"] == f"dp-perspective-{size}"]
        own = copy.deepcopy(shared)
        own["regionSetId"] = f"nt51951-dp-perspective-{size}"
        [at] = [index for index, region in enumerate(own["regions"]) if region["regionId"] == "unmapped-suffix"]
        suffix = own["regions"][at]
        end = suffix["range"]["start"] + suffix["range"]["length"]
        assert suffix["range"]["start"] == 0x38000, suffix
        own["regions"][at:at + 1] = [
            {**suffix, "regionId": name, "owner": owner, "kind": kind,
             "range": {"start": start, "length": stop - start}}
            for name, start, stop, kind, owner in STANDARD_MERGE_LDC_REGIONS
        ] + [{**suffix, "range": {"start": LDC_SUFFIX_START, "length": end - LDC_SUFFIX_START}}]
        declared["regionSets"].append(own)
        [image] = [image for image in declared["imageMaps"] if image["mapId"] == f"nt51951-standard-merge-{size}"]
        image["regionSetIds"][image["regionSetIds"].index(f"dp-perspective-{size}")] = own["regionSetId"]
    family["document-json"] = json.dumps(declared)
    source.root = node_from(document, 1)
    family_source.root = node_from(families, 1)


def renamed(raw):
    for old, new in RENAMED:
        raw = raw.replace(old.encode(), new.encode())
    return raw


def removal_only(current, frozen):
    """True when current equals frozen with some mapping keys or list items removed."""
    if isinstance(current, dict) and isinstance(frozen, dict):
        return current.keys() <= frozen.keys() and all(removal_only(current[key], frozen[key]) for key in current)
    if isinstance(current, list) and isinstance(frozen, list):
        remaining = iter(frozen)
        return all(any(removal_only(item, candidate) for candidate in remaining) for item in current)
    return current == frozen


def comparable(document):
    """Reads embedded family JSON as data and drops sections newer than the base. A content hash follows its JSON."""
    document = copy.deepcopy(document)
    # Flash-map display rows were added after the frozen base; check_flash_maps owns them.
    document.pop("flash-maps", None)
    for family in document.get("metadata-families", []):
        family["document-json"] = json.loads(family["document-json"])
        del family["source-content-hash"]
    return document


# The built IC file of this family writes each layout out; the frozen base included part records.
BUILT_IC = "ic/nt51929.yaml"


def with_included_records(path, documents):
    """The IC file of the built family with each layout's included records written out."""
    document = copy.deepcopy(documents[path])
    if path != BUILT_IC:
        return document
    for layout in document["layouts"]:
        for group in GROUP_REFS:  # a built layout spells every list
            layout.setdefault(group, [])
        for include in layout.pop("include", []):
            source = documents[include["file"]]
            if "fact-set" in include:
                source = next(item for item in source["fact-sets"] if item["id"] == include["fact-set"])
            for group, refs in GROUP_REFS.items():
                records = {record["id"]: record for record in source.get(group, [])}
                layout[group].extend(records[name] for name in include.get(refs, []))
    return document


def catalog_routes(documents):
    return [route for path, document in documents.items() if path.startswith("catalog/")
            for route in document["routes"]]


@pytest.fixture(scope="module")
def tree():
    return checker.Tree(checker.HERE)


def test_declared_routes_are_every_retained_flashcode_route(tree):
    assert vendors.validate(tree, checker.require) == 1
    declaration = tree.documents[DECLARATION]
    capability, = declaration["vendor-capabilities"]
    assert declaration["vendors"] == [{"id": "inx", "kind": "panel-maker", "display-name": "INX"}]
    routes = [route for path, document in tree.documents.items()
              if path.startswith("catalog/") for route in document["routes"]]
    # A TP-only work route writes no FlashCode, so it declares no footer.
    assert set(capability["route-refs"]) == {
        route["route-id"] for route in routes if "-tp-work" not in route["route-id"]}
    assert len(capability["route-refs"]) == 72


@pytest.mark.parametrize("field,value,message", [
    ("vendor", "unknown", "Unknown vendor"),
    ("method-table", "tools/missing.yaml", "Unknown vendor method table"),
    ("run", "unknown", "Unknown vendor footer run"),
    ("route-refs", ["unknown"], "Unknown vendor route"),
])
def test_unknown_references_fail_closed(tree, field, value, message):
    changed = copy.deepcopy(tree)
    changed.documents[DECLARATION]["vendor-capabilities"][0][field] = value
    with pytest.raises(ValueError, match=message):
        vendors.validate(changed, checker.require)


def test_absent_declarations_offer_nothing(tree):
    changed = copy.deepcopy(tree)
    del changed.documents[DECLARATION]
    assert vendors.validate(changed, checker.require) == 0


@pytest.mark.parametrize("fallback", [False, True])
def test_schema_rejects_unknown_vendor_kind_capability_and_method(tree, fallback):
    from jsonschema import Draft202012Validator, ValidationError
    schema = checker.read(checker.HERE / "schema/routes.schema.json")
    for field, value in [("kind", "unknown"), ("type", "unknown")]:
        declaration = copy.deepcopy(tree.documents[DECLARATION])
        declaration["vendors" if field == "kind" else "vendor-capabilities"][0][field] = value
        with pytest.raises(ValueError if fallback else ValidationError):
            if fallback:
                checker.fallback_schema_check(declaration, schema)
            else:
                Draft202012Validator(schema).validate(declaration)
    methods = copy.deepcopy(tree.documents["tools/integrity-methods.yaml"])
    methods["methods"][0]["algorithm"] = "unknown"
    schema = checker.read(checker.HERE / "schema/tool.schema.json")
    if fallback:
        with pytest.raises(ValueError):
            checker.fallback_schema_check(methods, schema)
    else:
        from jsonschema import Draft202012Validator, ValidationError
        with pytest.raises(ValidationError):
            Draft202012Validator(schema).validate(methods)


def test_every_existing_semantic_source_and_resolved_route_matches_frozen_base(tree):
    baseline = copy.deepcopy(tree)
    del baseline.documents[DECLARATION]
    # NT51928BT was added after BASE; its files have no frozen counterpart.
    added = {path for path in baseline.documents
             if subprocess.run(["git", "cat-file", "-e",
                                f"{BASE}:profiles/ic-files/{path.replace('customized-merge', 'general-merge')}"], cwd=ROOT,
                               capture_output=True).returncode != 0}
    assert added == {"ic/nt51928bt.yaml", "catalog/routes-nt51928bt-part1.yaml",
                     "rules/standard-merge.nt51928bt.yaml"}
    for path in added:
        del baseline.documents[path]
    frozen = {}
    for path in baseline.documents:
        frozen_path = path.replace("customized-merge", "general-merge")
        raw = subprocess.run(["git", "--no-pager", "show", f"{BASE}:profiles/ic-files/{frozen_path}"], cwd=ROOT,
                             capture_output=True, check=True).stdout
        frozen[path] = checker.YamlDocument(path, renamed(raw))
    for path in TP_REGION_PARTS:
        expect_tp_region_facts(path, frozen[path])
    for path, source in frozen.items():
        expect_dp_operation_regions(path, source)
    expect_named_dp_regions(frozen["parts/nt51951.facts.yaml"])
    expect_named_dp_regions(frozen["ic/nt51951.yaml"], frozen["ic/nt51950.yaml"])
    expect_standard_merge_ldc_regions(frozen["ic/nt51951.yaml"], frozen["ic/nt51950.yaml"])
    checker.expand_sources(frozen)
    frozen = {path: expected_tp_families(expected_standard_merge(path, document.root.plain()))
              for path, document in frozen.items()}
    # Item 45 changes only Standard Merge blank fill; frozen V2 data stays immutable.
    fill_pins = {
        "4e92a4ee286b6dbd3aa000bacfd199e750cd2576a92b08b2ec7577ac20eb3eae":
            "5c5d21b6b8c41093e2242bc0f791b3975d1282a8f030a82f6583c47ffebf743b",
        "f46d18fc383bc34c45c2b8a8a3631eeb4c8450f397f1804f7d8438220b43947a":
            "54eb2ce415d2d889bc80a2f4c582e2e740e2fb980e7657b8fc683f8997edf5aa",
        "830cd2bad7aa8e63c140788c16e78395cf702a4a220c4e682aa846db6dcc9d13":
            "7317a49f7cfa90971dac60e9cf10ffb285a164b550c4c299c20d243cfa44dfe7",
        "661c5c5a583e6dbf1186ead8eab2275e0d910b281b8ec815d42dbc9391b217d9":
            "344ed18c8f90265845728dcf4d857e4c748187973cf839174d815c1c5a1affd9",
        "b27dcd24b75355beaba75405e0e36ba6de40d829ddbace9b7daebb0e9543ec63":
            "cb530b383b7bc0056093970c310bbbf217eb8b4ffb82a8b215d536bf25353761",
    }
    standard = frozen["rules/standard-merge.yaml"]
    changed_plans = [plan for plan in standard["plans"] if plan["initial"].get("fill") == "0x0"]
    assert len(changed_plans) == 3
    for plan in changed_plans:
        assert plan["kind"] == "standard-merge"
        plan["initial"]["fill"] = "0xFF"
    changed_pins = 0
    for route in catalog_routes(frozen):
        for selection in route["selections"]:
            if selection["v2-plan-fingerprint"] in fill_pins:
                assert route["workflow"] == "standard-merge"
                selection["v2-plan-fingerprint"] = fill_pins[selection["v2-plan-fingerprint"]]
                changed_pins += 1
    assert changed_pins == 11
    # Customized Merge now defaults to FF; retain the frozen source and plan identities above.
    customized = frozen["rules/customized-merge.yaml"]["plans"][0]["initial"]
    assert customized["fill"] == "0x0"
    customized["fill"] = "0xFF"
    fill_setting = frozen["rules/customized-merge.yaml"]["plans"][0]["settings"][0]
    assert fill_setting == {"id": "requested-fill-byte", "type": "fill-byte", "default": 0}
    fill_setting["default"] = 255
    # N-118 inherits the same FF fill and fill-setting default from the shared owner.
    for path in ("rules/ab-merge.nt51929.yaml", "rules/ab-merge.nt51950.yaml",
                 "rules/ab-merge.nt51951.yaml", "rules/customized-merge.yaml", "rules/standard-merge.yaml"):
        for plan in frozen[path]["plans"]:
            assert plan["initial"].pop("fill") == "0xFF"
    assert fill_setting.pop("default") == 255
    for route in catalog_routes(frozen):
        if route["workflow"] == "customized-merge":
            selection = route["selections"][0]
            assert selection["v2-plan-fingerprint"] == "e5510ab1d21bfe907a61451e38209406ecd41b7c64b4eeaa196999d6911858ca"
            selection["v2-plan-fingerprint"] = "8d5bb3ab76255fc9229e3f32532bd49701a65ce36f865c2fcf444113e53a5e6d"
    # Item 55 appends the footer in the shared finishing step, so no Standard Merge plan keeps its own footer step.
    footer_plans = [plan for plan in standard["plans"] if plan["settings"]]
    assert len(footer_plans) == 6
    for plan in footer_plans:
        assert plan["settings"] == [{"id": "vendor-footer", "type": "boolean", "default": False}]
        assert [step["run"] for step in plan["post"]] == ["vendor-footer-for-nt51951-ab-desay-1024k"]
        plan["settings"], plan["post"] = [], []
    # Retiring NT51951 256 KiB moves its DP-perspective envelope and disclosure row to the 512 KiB layout.
    standard["plans"] = [plan for plan in standard["plans"] if plan["id"] != "standard-merge-for-nt51951-256k-with-ldc"]
    standard["contracts"] = [contract for contract in standard["contracts"]
                             if contract["id"] != "nt51951-standard-merge-256k-with-ldc"]
    for path, document in frozen.items():
        if path.startswith("catalog/"):
            document["routes"] = [route for route in document["routes"] if not route["route-id"].endswith(
                "nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k")]
    nt51951 = frozen["ic/nt51951.yaml"]
    nt51951["sizes"] = [size for size in nt51951["sizes"] if size != "0x40000"]
    layouts = {layout["id"]: layout for layout in nt51951["layouts"]}
    envelope = copy.deepcopy(layouts["nt51951-standard-merge-256k"]["source-envelope"])
    envelope["template-map"] = "nt51951-standard-merge-512k"
    envelope["expected-lengths"] = ["0x80000", "0x100000"]
    layouts["nt51951-standard-merge-512k"]["source-envelope"] = envelope
    for entry in nt51951["disclosure"]:
        for summary in entry["profile-summaries"]:
            for key in ("route-id", "selection-id"):
                summary[key] = summary[key].replace("standard-merge-256k", "standard-merge-512k")
    # Q349 fills the customer region of the A code only file for these three ICs.
    ab_layouts = {layout["id"]: layout for layout in frozen["ic/nt51929.yaml"]["layouts"]}
    for ic in ("nt51919", "nt51929", "nt51932"):
        ab_layouts[f"{ic}-ab-merge-512k-ab-merge-ic-count1"]["additional-delivery-fill"] = {
            "space": "output-image", "start": "0x6000", "end": "0x7000"}
    features = baseline.documents["catalog/customizations.yaml"]["features"]
    [enabled] = [feature for feature in features if feature["id"] == ENABLED_AFTER_BASE]
    assert set(enabled.pop("by-ic").values()) == {True}
    for path, document in frozen.items():
        if path.startswith("rules/"):
            assert baseline.documents[path] == document, path
        else:
            assert removal_only(comparable(baseline.documents[path]),
                                comparable(with_included_records(path, frozen))), path
    routes = catalog_routes(baseline.documents)
    retired = [route for route in catalog_routes(frozen) if route["workflow"] == RETIRED_WORKFLOW]
    assert [route for route in catalog_routes(frozen) if route["workflow"] != RETIRED_WORKFLOW] == routes
    assert len(retired) == 1
    baseline.layout_cache = {}
    baseline.documents = frozen
    baseline.defs = {document["definition"]: document for path, document in frozen.items() if path.startswith("definitions/")}
    baseline.parts = {path: document for path, document in frozen.items() if path.startswith("parts/")}
    baseline.rules = {document["rule"]: document for path, document in frozen.items() if path.startswith("rules/")}
    assert len(routes) == 92
    for route in routes:
        for selection in route["selections"]:
            arguments = (selection["file"], selection["binding"], selection["facts"])
            expected = baseline.resolve(*arguments)
            actual = tree.resolve(*arguments)
            # ADR 0099 removed the unused General Replace source declaration from shared layouts.
            # Require its absence, then restore its exact frozen value on the current side for full comparison.
            if route["workflow"] != "customized-merge" and "source" in expected[0]["inputs"]:
                assert "source" not in actual[0]["inputs"], route["route-id"]
                actual[0]["inputs"]["source"] = {
                    "kind": "source", "required": True, "min-length": "0x1",
                    "too-short": "reject", "too-long": "coverage-warning", "count": {"min": 1},
                }
            assert expected == actual, route["route-id"]
