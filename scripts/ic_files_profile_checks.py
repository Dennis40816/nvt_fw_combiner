"""Pure comparisons of IC projections with their built-in profile owners."""

from __future__ import annotations


def require(ok, message):
    if not ok:
        raise ValueError(message)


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
    else:
        raise ValueError("Unsupported processor view selector: " + kind)
    return view["spaceId"], start, start + length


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
        if instances:
            require(
                starts == instances,
                "Bank region instances differ from built-in map: " + context,
            )


def check_general_access(tree, binding, link, plan, layout, profile, context, region_maps):
    """Compare General Replace mappings and naming against the selected profile."""
    require(
        plan["kind"] == "general-replace",
        "General Replace plan kind differs from built-in experience: " + context,
    )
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


def check_staged_sources(run, stage, views, regions, layout_regions, context):
    """Compare ordered source and target address spaces and half-open ranges."""
    copies = [
        (reference_range(c["from"], layout_regions, context),
         reference_range(c["to"], layout_regions, context))
        for c in run.get("staged-sources", [])
    ]
    bindings = stage["stagedSourceBindings"]
    targets = [builtin_view_range(views[b["targetViewId"]], regions) for b in bindings]
    sources = [builtin_view_range(views[b["sourceViewId"]], regions) for b in bindings]
    require(
        [c[1] for c in copies] == targets,
        "Staged source targets differ from built-in profile: " + context,
    )
    require(
        [c[0] for c in copies] == sources,
        "Staged sources differ from built-in profile: " + context,
    )
