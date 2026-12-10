"""Pure comparisons of IC projections with their built-in profile owners."""

from __future__ import annotations


# Retained Desay definitions have no executable binding after retirement.
# The owner keeps these files until the separate deletion change.
CANDIDATE_PROFILE_IDS = frozenset({"nt51950-ab-merge-desay", "nt51951-ab-merge-desay"})


def require(ok, message):
    if not ok:
        raise ValueError(message)


def retained_profile_ics(profile, documents):
    """Follow the profile's version-bound maps to their explicit IC applicability."""
    binding = profile["mapBinding"]
    families = [
        d for d in documents if isinstance(d, dict)
        and d.get("familyId") == binding["familyId"]
        and d.get("familyVersion") == binding["familyVersion"]
    ]
    require(len(families) == 1, "Missing/ambiguous built-in family: " + profile["profileId"])
    maps = [m for m in families[0]["imageMaps"] if m["mapId"] in binding["mapIds"]]
    require(
        {m["mapId"] for m in maps} == set(binding["mapIds"]),
        "Retained profile map missing: " + profile["profileId"],
    )
    members = {ic for m in maps for ic in m["applicability"]["memberIds"]}
    require(members, "Retained profile has no declared IC: " + profile["profileId"])
    return members


def registered_profile_checks(tree, documents, registered):
    """Compare profile references and IC scope with product registration/map data."""
    profiles = {p["profileId"]: p for p in documents if isinstance(p, dict) and "profileId" in p}
    unregistered = profiles.keys() - registered.keys()
    used = set()
    for file, document in tree.documents.items():
        if not file.startswith("ic/"):
            continue
        for binding in document["rules"]:
            identity = binding["id"].split("@", 1)[0]
            references = {identity}
            references |= {link["naming-ref"] for link in binding["plan-bindings"] if "naming-ref" in link}
            used |= references
            context = file + ":" + binding["id"]
            require(
                not references & (unregistered - CANDIDATE_PROFILE_IDS),
                "Binding uses an unregistered built-in profile: " + context,
            )
            # Naming references reuse templates; only the binding ID selects a profile.
            if identity in profiles:
                scope = set(binding["ic-refs"])
                is_registered = identity in registered
                allowed = registered[identity] if is_registered else retained_profile_ics(profiles[identity], documents)
                require(
                    scope and scope <= allowed and scope <= set(document["ic"]),
                    "Binding IC differs from "
                    + ("built-in profile registration" if is_registered else "retained built-in profile maps")
                    + ": " + context + ":" + identity,
                )
    retained = tree.routes.get("retainedDefinitions", [])
    retained_maps = {(item["binding"].split("@", 1)[0], item["layout"]) for item in retained}
    expected_retained_maps = {(identity, map_id) for identity in CANDIDATE_PROFILE_IDS
                              for map_id in profiles[identity]["mapBinding"]["mapIds"]}
    require(len(retained) == len(retained_maps) and retained_maps == expected_retained_maps,
            "Retained profile definitions differ from their kept maps")
    require(CANDIDATE_PROFILE_IDS <= unregistered, "Retired profiles must remain unregistered")
    require(not CANDIDATE_PROFILE_IDS & used, "Retired profile binding is reachable")


def reference_range(reference, regions, context):
    require(reference.get("region") in regions, "Catalog block region missing: " + context)
    region = regions[reference["region"]]
    require(
        reference["space"] == region["space"],
        "Block/reference space differs from region: " + context,
    )
    start = int(region["start"], 16) + int(reference.get("offset", "0x0"), 16)
    end = start + int(reference["length"], 16) if "length" in reference else int(region["end"], 16)
    return reference["space"], start, end


def builtin_region_set(region_set):
    """Project FirmwareRegionSet / FirmwareRegionInstance.ExpandRegions declarations.

    Geometry belongs to those Domain owners: explicit resolved IDs, template
    relative ranges plus the declared instance base; never derive bank names.
    """
    regions = {r['regionId']: {**r['range'], 'space': region_set['addressSpaceId']}
               for r in region_set['regions']}
    templates = {t['templateId']: t for t in region_set.get('regionTemplates', [])}
    for instance in region_set.get('regionInstances', []):
        require(instance['templateId'] in templates, 'Bank template missing')
        template = templates[instance['templateId']]
        bindings = {b['templateRegionId']: b['resolvedRegionId'] for b in instance['resolvedRegionIds']}
        require(len(bindings) == len(instance['resolvedRegionIds'])
                and set(bindings) == {r['regionId'] for r in template['regions']}
                and len(set(bindings.values())) == len(bindings), 'Bank template bindings incomplete or duplicated')
        base = instance['baseOffset']
        require(0 <= base <= (2**63 - 1) - template['capacityBytes'], 'Bank instance range overflow')
        for relative in template['regions']:
            name = bindings[relative['regionId']]
            bounds = relative['range']
            require(0 <= bounds['start'] < bounds['start'] + bounds['length'] <= template['capacityBytes'],
                    'Bank template range outside capacity')
            require(name not in regions, 'Duplicate expanded bank region ' + name)
            regions[name] = {'space': region_set['addressSpaceId'],
                             'start': base + bounds['start'], 'length': bounds['length'],
                             'instance': instance['instanceId'], 'template-region': relative['regionId'],
                             'relative-start': bounds['start']}
    return regions


def builtin_view_range(view, regions):
    selector = view["selector"]
    kind = selector["kind"]
    if kind == "space-range":
        bounds = selector["range"]
        start, length = bounds["start"], bounds["length"]
    elif kind in {"map-region", "map-region-slice"}:
        bounds = regions[selector["regionId"]]
        start = bounds["start"] + selector.get("offset", 0)
        length = selector.get("length", bounds["length"])
        require(0 <= selector.get("offset", 0) and start + length <= bounds["start"] + bounds["length"],
                "Built-in view escapes map region")
    elif kind == "region-template-range":
        matches = [r for r in regions.values() if r.get('instance') == selector['regionInstanceId']
                   and r.get('template-region') == selector['templateRegionId']]
        require(len(matches) == 1, "Unresolved bank template view")
        start, length = matches[0]['relative-start'], matches[0]['length']
    else:
        raise ValueError("Unsupported processor view selector: " + kind)
    require(0 <= start < start + length <= 2**63 - 1, "Invalid built-in view range")
    return view["spaceId"], start, start + length


def check_ab_layout(layout, context):
    """Resolve the schema-required TP references without copying any IC geometry."""
    banks = layout["banks"]
    if not banks and not layout.get("bank-processing"):
        return
    require(len(banks) == 2, "Missing A/B TP code declarations: " + context)
    regions = {region["id"]: region for region in layout["regions"]}
    for bank in banks:
        identity = bank.get("tp-code-region")
        require(identity is not None, "Missing tp-code-region: " + context + ":" + bank["id"])
        require(identity in regions, "Dangling TP code region: " + context + ":" + identity)
        require(bank["id"] in regions, "Dangling bank region: " + context + ":" + bank["id"])
        tp, container = regions[identity], regions[bank["id"]]
        require(tp.get("origin", "map") == "map" and tp.get("owner") == "tp"
                and tp.get("kind") == "code"
                and int(container["start"], 16) <= int(tp["start"], 16)
                < int(tp["end"], 16) <= int(container["end"], 16),
                "Invalid TP code region: " + context + ":" + identity)
        require(tp["space"] == container["space"],
                "TP code region space differs from bank: " + context + ":" + identity)


def bank_starts(layout, context):
    starts = {}
    for bank in layout["banks"]:
        instance = bank.get("region-instance", bank["id"])
        require(instance not in starts, "Duplicate bank region instance " + instance + ": " + context)
        starts[instance] = int(bank["start"], 16)
    return starts


def check_bank_instances(layout, plan, context):
    """Resolve each relocation addend against the layout's bank instances."""
    starts = bank_starts(layout, context)
    require(plan["kind"] != "ab-merge" or bool(starts),
            "Missing A/B TP code declarations: " + context)
    require(
        plan["kind"] != "ab-merge" or plan.get("require-addend-source") is True,
        "AB Merge plan must require an addend source: " + context,
    )
    for phase in ["pre", "steps", "post"]:
        for step in plan[phase]:
            if step["kind"] != "transform":
                continue
            source = step.get("addend-source")
            require(
                source is not None or not plan.get("require-addend-source"),
                "Transform has no addend source: " + context + ":" + step.get("id", ""),
            )
            if source is None:
                continue
            names = [source["source-region-instance"], source["target-region-instance"]]
            require(
                set(names) <= set(starts),
                "Dangling addend region instance: " + context + ":" + step.get("id", ""),
            )
            require(
                starts[names[1]] - starts[names[0]] == step["addend"],
                "Addend differs from the bank instance delta: " + context + ":" + step.get("id", ""),
            )


def check_builtin_bank_instances(layout, instance_maps, context):
    """Require the complete instance identity/base set for every banked map."""
    starts = bank_starts(layout, context)
    for instances in instance_maps:
        require(
            starts == instances,
            "Bank region instances differ from built-in map: " + context,
        )


def check_general_access(tree, binding, link, plan, layout, profile, context, region_maps):
    """Compare General Replace mappings and naming against the selected profile."""
    require(plan["user-mappings"], "General Replace requires a user mapping: " + context)
    allowed = {
        rule["regionId"] for rule in profile["regionAccessRules"]
        if rule["access"] == "explicit-range"
    }
    output_spaces = [s["spaceId"] for s in profile["spaces"] if s["kind"] == "output-image"]
    require(len(output_spaces) == 1, "General Replace needs one built-in output space: " + context)
    for mapping in plan["user-mappings"]:
        require(
            mapping["root"] == output_spaces[0],
            "General Replace mapping root differs from built-in profile: " + context,
        )
        require(
            set(mapping.get("allowed-regions", [])) == allowed
            and len(mapping["allowed-regions"]) == len(allowed),
            "General Replace regions differ from built-in access rules: " + context,
        )
    layout_regions = {r["id"]: r for r in layout["regions"]}
    require(
        allowed <= layout_regions.keys(),
        "General Replace allowed region missing from layout: " + context,
    )
    for regions in region_maps:
        for identity in sorted(allowed):
            region, bounds = layout_regions[identity], regions[identity]
            require(
                region["space"] == bounds["space"]
                and (int(region["start"], 16), int(region["end"], 16))
                == (bounds["start"], bounds["start"] + bounds["length"]),
                "General Replace region range differs from built-in map: " + context + ":" + identity,
            )
    naming = next(
        n for n in tree.rules[binding["rule"]]["naming"] if n["id"] == link["naming-ref"]
    )
    require(
        naming["template"] == profile["output"]["fileNameTemplate"],
        "General Replace naming differs from built-in profile: " + context,
    )
    require(
        naming["locked"] == (not profile["output"]["allowOverride"]),
        "General Replace naming lock differs from built-in profile: " + context,
    )


def check_ctrlram_access(plan, layout, profile, context, built_in_regions):
    """Compare CtrlRAM target geometry and access with the bound profile."""
    allowed = {r["regionId"] for r in profile["regionAccessRules"] if r["access"] == "explicit-range"}
    require(plan["user-mappings"], "CtrlRAM Replace requires a user mapping: " + context)
    built_in_regions = list(built_in_regions)
    actual_regions = {r["id"]: r for r in layout["regions"]}
    for mapping in plan["user-mappings"]:
        require(mapping.get("allowed-regions"), "CtrlRAM mapping requires allowed regions: " + context)
        targets = [actual_regions[name] for name in mapping["allowed-regions"]]
        require(
            all(r.get("owner") == "tp" and r.get("kind") == "ctrlram" and r.get("access") == "explicit" and r["space"] == "flash" for r in targets),
            "CtrlRAM mapping requires explicit physical TP CtrlRAM: " + context,
        )
        actual = sorted((int(r["start"], 16), int(r["end"], 16)) for r in targets)
        for regions in built_in_regions:
            expected = sorted((regions[name]["start"], regions[name]["start"] + regions[name]["length"]) for name in allowed)
            require(actual == expected, "CtrlRAM mapping targets differ from built-in access rules: " + context)
