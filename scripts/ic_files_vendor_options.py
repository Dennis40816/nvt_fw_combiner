"""Admit optional vendor references without changing route or firmware plans."""

from __future__ import annotations


def validate(tree, require):
    documents = [value for path, value in tree.documents.items() if path.startswith("catalog/")]
    vendors = [vendor for document in documents for vendor in document.get("vendors", [])]
    vendor_ids = {vendor["id"] for vendor in vendors}
    require(len(vendor_ids) == len(vendors), "Duplicate vendor id")
    capabilities = [item for document in documents for item in document.get("vendor-capabilities", [])]
    require(len({item["id"] for item in capabilities}) == len(capabilities), "Duplicate vendor capability id")
    routes = {route["route-id"]: route for document in documents for route in document["routes"]}
    for capability in capabilities:
        require(capability["vendor"] in vendor_ids, "Unknown vendor " + capability["vendor"])
        table = tree.documents.get(capability["method-table"], {})
        require(table.get("tool") == "integrity-methods", "Unknown vendor method table")
        methods = table["methods"]
        require(len({method["algorithm"] for method in methods}) == len(methods), "Duplicate vendor algorithm")
        run = capability["run"]
        require(tree.invocations.get(run, {}).get("kind") == "vendor-footer", "Unknown vendor footer run")
        for route_id in capability["route-refs"]:
            require(route_id in routes, "Unknown vendor route " + route_id)
            route = routes[route_id]
            require(route["workflow"] == "standard-merge", "Vendor route must be Standard Merge")
            for selection in route["selections"]:
                plan = next(item for item in tree.rules[selection["rule"]]["plans"] if item["id"] == selection["plan"])
                require(any(step.get("kind") == "integrity" and step.get("run") == run for step in plan.get("post", [])),
                        "Vendor route is missing its footer step")
    return len(capabilities)
