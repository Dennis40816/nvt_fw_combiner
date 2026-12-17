"""Check physical constraints against complete, independently declared family maps."""

from collections import defaultdict
import json

import pytest

from scripts.check_ic_files import HERE, ROOT, Tree, fallback_schema_check, load_documents
from scripts.ic_files import Schemas
from scripts.ic_files_metadata_envelopes import ICS_WITHOUT_V2, _expected_read_revision, frozen_values


def _canonical_key(region, space):
    extent = region["range"]
    return (region["regionId"], space, extent["start"], extent["start"] + extent["length"],
            region["owner"], region["kind"], region.get("parentRegionId"))


def _source_key(region, aliases):
    return (aliases.get(region["id"], region["id"]), region["space"],
            int(region["start"], 16), int(region["end"], 16), region.get("owner"),
            region.get("kind"), aliases.get(region.get("parent"), region.get("parent")))


def test_ic_files_physical_constraints_match_complete_family_geometry():
    canonical = defaultdict(list)
    for path, family in frozen_values(ROOT)["documents"].items():
        if "/families/" not in path:
            continue
        family = _expected_read_revision(family)
        sets = {item["regionSetId"]: item for item in family.get("regionSets", [])}
        for image in family.get("imageMaps", []):
            # Family aliases and template instances are resolved by the product compiler.
            if any(identity not in sets for identity in image["regionSetIds"]):
                continue
            regions = [region for identity in image["regionSetIds"]
                       for region in sets[identity]["regions"]]
            values = {_canonical_key(region, image["addressSpaceId"]): region["writeConstraint"]
                      for region in regions}
            canonical[frozenset(values)].append(values)

    tree = Tree(HERE)
    declared = set()
    verified = set()
    for file, document in tree.documents.items():
        if not file.startswith("ic/"):
            continue
        aliases = {item["current-id"]: item["previous-id"]
                   for item in document.get("aliases", [])}
        for raw in document["layouts"]:
            if "physical-map" in raw:
                continue
            regions = [region for region in tree.layout(file, raw["id"])["regions"]
                       if region.get("origin", "map") == "map"]
            signature = frozenset(_source_key(region, aliases) for region in regions)
            # An IC without V2 data has no frozen family map to match.
            if "standard-merge" in raw["id"] and not set(document["ic"]) <= ICS_WITHOUT_V2:
                assert signature in canonical, (file, raw["id"])
            for region in regions:
                if "write-constraint" not in region:
                    continue
                identity = (file, raw["id"], region["id"])
                declared.add(identity)
                owners = canonical.get(signature, [])
                assert owners, identity
                for owner in owners:
                    assert region["write-constraint"] == owner[_source_key(region, aliases)], identity
                verified.add(identity)
    assert declared
    assert verified == declared


@pytest.mark.parametrize("schema", ["ic", "part"])
def test_ic_files_physical_constraint_schema_refuses_unknown_values(schema):
    path = HERE / "schema" / f"{schema}.schema.json"
    region_schema = json.loads(path.read_text())["$defs"]["region"]
    if not region_schema.get("$ref", "#").startswith("#"):
        # The part schema shares this definition with the IC schema. The checker resolves it the same way.
        region_schema = Schemas(path.parent).resolve(region_schema, path)[0]
    region = {"id": "header", "space": "flash", "start": "0x0", "end": "0x4",
              "access": "hidden", "write-constraint": "forbidden"}

    fallback_schema_check(region, region_schema)
    with pytest.raises(ValueError, match="structural schema check failed"):
        fallback_schema_check({**region, "write-constraint": "unknown"}, region_schema)


@pytest.mark.parametrize("ic,contract", [
    ("nt51917", "nt51917-standard-merge-gen-flash-alias"),
    ("nt51927", "nt51927-standard-merge-gen-flash"),
])
def test_ic_files_standard_aliases_keep_the_selected_member_reason(ic, contract):
    document = load_documents(HERE)[f"ic/{ic}.yaml"]
    bindings = [binding for binding in document["rules"]
                if binding["rule"] == "standard-merge"]

    assert len(bindings) == 1
    assert {binding["contract"] for binding in bindings} == {contract}


def test_ic_files_nt51919_standard_views_inherit_the_product_views():
    document = load_documents(HERE)["rules/standard-merge.yaml"]
    contracts = {contract["id"]: contract for contract in document["contracts"]}
    member = contracts["nt51919-standard-merge-gen-flash-alias"]
    views = contracts[member["extends"]]["views"]

    assert "views" not in member
    assert {view["id"] for view in views} == {"tp-source", "dp-source", "tp-output", "dp-output"}
