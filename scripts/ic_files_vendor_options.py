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
        for combination in capability.get("verified-combinations", []):
            require(any(routes[r]["ic"] == combination["ic"] and routes[r]["workflow"] == combination["workflow"]
                        for r in capability["route-refs"]), "Unknown verified vendor combination")
            require(set(combination["methods"]) <= {method["algorithm"] for method in methods},
                    "Unknown verified vendor method")
    return len(capabilities)
