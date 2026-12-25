"""The metadata family documents the current IC loader reads, written from a family's facts.

scripts/ic_targets.py calls document_text with its Family. This module imports nothing from it
and reads public members only. It goes when the loader no longer needs the documents. The compat
"metadata-documents" block also feeds other output of ic_targets.py, so remove both together.
"""

from __future__ import annotations

import json
from typing import Any, NamedTuple

# a layout record states access; a document states what may be written
WRITE_BY_ACCESS = {"explicit": "explicit-range", "whole": "whole-region", "hidden": "forbidden"}
WRITE_BY_ACCESS["read-only"] = "forbidden"


class MetadataDocument(NamedTuple):
    """compat metadata-documents, by source folder."""

    folder: str
    facts: dict[str, Any]

    @property
    def function(self) -> str:
        """The function the folder name ends in; any other folder is a Standard Merge one."""
        if self.folder.endswith("-ab-merge"):
            return "ab-merge"
        if self.folder.endswith("-ctrlram-replace-candidate"):
            return "ctrlram-replace"
        return "standard-merge"

    @property
    def path(self) -> str:
        return f"{self.folder}/families/{self.facts['file']}.json"

    @property
    def version(self) -> str:
        return self.facts["version"]

    @property
    def metadata(self) -> bool:
        return "metadata" in self.facts.get("gives", [])

    @property
    def disclosure(self) -> bool:
        return "disclosure" in self.facts.get("gives", [])


def document_text(document: MetadataDocument, family: Any) -> str:
    """One metadata family document, byte for byte as the current loader has read it."""
    return _text(_document(document, family), document.function != "ctrlram-replace")


def _document(document: MetadataDocument, family: Any) -> dict[str, Any]:
    target, function, facts = family.target, document.function, document.facts
    # "members": a document shared with ICs that other target files state
    ics = sorted(facts.get("members", target.ics))
    ab, ctrlram = function == "ab-merge", function == "ctrlram-replace"
    base = document.folder.split("-")[0].upper()  # the IC a CtrlRAM Replace folder names
    names = list(facts["region-sets"])
    perfect = facts.get("perfect-map")
    cases = []  # (map id, members, region set, topology, evidence)
    capacities: dict[str, int] = {}  # the maps of a flash size other than the bank
    if ctrlram:
        ics = [ic for ic in ics if (target.chips[ic].alias_of or ic) == base]
        proof = _union(*(family.evidence(function, ic) for ic in ics))
        if target.tp_size:  # each shape has the TP work image and the full flash
            work, tail = names
            views = (("tp-work", [work], target.tp_size), ("full-flash", [work, tail], target.bank))
            first = next(iter(target.counts))
            for shape, counts in target.counts.items():
                own = _union(
                    family.evidence(function, base, first), family.evidence(function, base, shape)
                )
                for view, parts, size in views:
                    map_id = family.map_variant(function, base, shape, view=view)
                    capacities[map_id] = size
                    cases.append((map_id, ics, parts, _topology(shape, counts), own, ""))
        else:
            for (shape, counts), name in zip(target.counts.items(), names, strict=True):
                map_id = family.map_variant(function, base, shape)
                cases.append((map_id, ics, [name], _topology(shape, counts), proof, ""))
    elif perfect:  # one map for every IC
        map_id = family.compat["full-image-view"]["map"]
        cases.append((map_id, ics, names[:1], {"kind": "none"}, perfect["evidence"], ""))
    else:
        for ic in ics:
            member = family.member(ic)
            aliased = member.target.chips[ic].alias_of
            name = f"{ic.lower()}-{function}-flash" if aliased else names[0]
            proof = facts.get("map-evidence") or _union(
                member.evidence(function, ic), facts.get("also-evidence", [])
            )
            for index, fw in enumerate(member.merge_variants(function)):
                map_id = member.map_variant(function, ic, fw=fw)
                since = member.target.variants.get(fw, {}).get("from", "")
                if len(names) > 1:  # one region set per flash size
                    name, capacities[map_id] = names[index], member.sized_bank(fw)
                cases.append((map_id, [ic], [name], {"kind": "none"}, proof, since))

    if ab:
        views = [_ab_region_set(target)]
    elif ctrlram and target.tp_size:  # the TP work image, then what the full flash adds
        shape, counts = next(iter(target.counts.items()))
        rest = (target.tp_size, target.bank)
        added = _document_region("full-flash-tail", None, "unknown", "unmapped", *rest, "forbidden")
        work = _document_regions(family, base, shape, counts[0])
        views = [{"regions": work}, {"regions": [added]}]
    elif ctrlram:
        calls = [(base, shape, n[0]) for shape, n in target.counts.items()]
        views = [{"regions": _document_regions(family, *call)} for call in calls]
    else:
        sizes = family.merge_variants(function) if len(names) > 1 else [""]
        views = [{"regions": _document_regions(family, fw=fw)} for fw in sizes]
    region_sets = [
        _region_set(name, view, facts["region-sets"][name])
        for name, view in zip(names, views, strict=True)
    ]
    if kept := facts.get("sorted-keys-except"):  # today's file sorts the keys of these records
        region_sets = [_sorted_keys(record, kept) for record in region_sets]
    read_area = None
    if ctrlram and target.tp_size:  # what a TP file is read from, on every map
        read_area = _flash(target.tp_start, target.dp["tp-code"].end - target.tp_start)
    metadata_sets = [_metadata_set(document, base, row, family) for row in facts["metadata-sets"]]
    capacity = target.image if ab else target.bank
    maps = []
    for map_id, members, parts, topology, proof, since in cases:
        ic = members[0]
        chip = family.member(ic).target.chips[ic]
        skipped = chip.skips if function == "standard-merge" else []
        listed = [
            row[0]
            for row in facts["metadata-sets"]
            for member, structure in [_row_field(row[1])]
            if structure not in skipped and member in ("", ic)
        ]
        modes = perfect["modes"] if perfect else facts.get("modes", [function])
        maps.append(
            _image_map(
                map_id,
                members,
                modes,
                topology,
                capacities.get(map_id, capacity),
                parts,
                listed,
                proof,
                since,
            )
            | ({"tpReadArea": read_area} if read_area else {})
        )
    aliases = []
    if "alias" in facts:
        alias_id, reason = facts["alias"]
        ic = next(ic for ic in ics if target.chips[ic].alias_of)
        source = target.chips[ic].alias_of
        aliases.append(
            {
                "aliasId": alias_id,
                "factKind": "region-set",
                "targetMemberId": ic,
                "targetMapId": family.map_variant(function, ic),
                "targetRegionSetId": f"{ic.lower()}-{function}-flash",
                "sourceMemberId": source,
                "sourceMapId": family.map_variant(function, source),
                "sourceRegionSetId": names[0],
                "applicability": {
                    "modeIds": [function],
                    "topologyRequirement": {"kind": "none"},
                    "capacityBytes": capacity,
                },
                "reason": reason,
                "evidenceRefs": family.evidence(function, ic),
            }
        )
    relationships, full_image = [], None
    if perfect:
        relation_id, reason, proof = perfect["relationship"]
        relationships = [
            {
                "relationshipId": relation_id,
                "relationshipKind": "perfect-like-family",
                "memberIds": ics,
                "reason": reason,
                "evidenceRefs": proof,
            }
        ]
        full_image = _document_views(family)
    elif facts.get("views"):  # the full-image view of each member, on that member's own map
        full_image = []
        for ic in ics:
            map_id = family.member(ic).compat["full-image-view"]["map"]
            own = {"viewId": f"{map_id}-full-image-metadata", "mapId": map_id, "memberIds": [ic]}
            full_image += [view | own for view in _document_views(family)]
    return _content(
        document,
        facts["file"],
        ics,
        region_sets,
        metadata_sets,
        maps,
        schema="1.2" if ab else "1.1",  # region templates need 1.2
        aliases=aliases,
        relationships=relationships,
        views=full_image,
    )


def _topology(shape: str, counts: range) -> dict[str, Any]:
    if shape != "cascade":
        return {"kind": shape}
    if len(counts) == 1:
        return {"kind": "exact-count", "chipCount": counts[0]}
    return {"kind": shape, "minimumChipCount": counts[0], "maximumChipCount": counts[-1]}


def _sorted_keys(record: dict[str, Any], kept: list[str]) -> dict[str, Any]:
    """A region set with its keys sorted, and those of its regions but the ``kept`` ones,
    which today's file lists right after the first row. "id.range" keeps one range as made."""
    root, *rows = record["regions"]
    first = [row for row in rows if row["regionId"] in kept]
    rest = [row for row in rows if row not in first]
    ranges = {row["regionId"]: row["range"] for row in rest if f"{row['regionId']}.range" in kept}
    root, *rest = json.loads(json.dumps([root, *rest], sort_keys=True))  # nested keys too
    rest = [row | ({"range": ranges[row["regionId"]]} if row["regionId"] in ranges else {}) for row in rest]
    regions = [root, *first, *rest]
    return dict(sorted((record | {"regions": regions}).items()))


def _region_set(name: str, view: dict[str, Any], proof: list[str]) -> dict[str, Any]:
    return {"regionSetId": name, "addressSpaceId": "flash", **view, "evidenceRefs": proof}


def _image_map(
    map_id: str,
    members: list[str],
    modes: list[str],
    topology: dict[str, Any],
    capacity: int,
    region_sets: list[str],
    metadata_sets: list[str],
    proof: list[str],
    since: str = "",
) -> dict[str, Any]:
    applicability = {
        "memberIds": members,
        "modeIds": modes,
        "topologyRequirement": topology,
        "capacityBytes": capacity,
    }
    if since:  # the map of one firmware variant
        applicability["commonFirmwareVersionFrom"] = since
    return {
        "mapId": map_id,
        "addressSpaceId": "flash",
        "applicability": applicability,
        "coveragePolicy": "complete-with-explicit-gaps",
        "regionSetIds": region_sets,
        "metadataSetIds": metadata_sets,
        "evidenceRefs": proof,
    }


def _content(
    document: MetadataDocument,
    family_id: str,
    members: list[str],
    region_sets: list[dict[str, Any]],
    metadata_sets: list[dict[str, Any]],
    maps: list[dict[str, Any]],
    *,
    schema: str = "1.1",
    aliases: list[dict[str, Any]] | None = None,
    relationships: list[dict[str, Any]] | None = None,
    views: list[dict[str, Any]] | None = None,
) -> dict[str, Any]:
    """The outer record of a family document. Its evidence is what its parts state."""
    stated = [item["evidenceRefs"] for item in region_sets + maps + metadata_sets]
    return {
        "schemaVersion": schema,
        "familyId": family_id,
        "familyVersion": document.version,
        "members": [
            {"memberId": ic, "displayName": document.facts.get("display-names", {}).get(ic, ic)}
            for ic in members
        ],
        "capabilities": [],
        "regionSets": region_sets,
        "metadataSets": metadata_sets,
        "imageMaps": maps,
        "factAliases": aliases or [],
        **({"familyRelationships": relationships} if relationships else {}),
        "evidenceRefs": document.facts.get("evidence-order") or _union(*stated),
        **({"fullImageMetadataViews": views} if views is not None else {}),
    }


def _text(content: dict[str, Any], compact: bool) -> str:
    """One line, or indented as a file a person edits."""
    if compact:
        return json.dumps(content, separators=(",", ":"), ensure_ascii=False)
    return json.dumps(content, indent=2, ensure_ascii=False) + "\n"


def _document_regions(family: Any, *layout: Any, **size: Any) -> list[dict[str, Any]]:
    """The map regions of a layout, under the ids saved before the renames."""
    saved = {new: old for old, new in family.compat.get("renamed-ids", {}).items()}
    return [
        _document_region(
            saved.get(item["id"], item["id"]),
            saved.get(item.get("parent"), item.get("parent")),
            item["owner"],
            item["kind"],
            int(item["start"], 16),
            int(item["end"], 16),
            item.get("write-constraint", WRITE_BY_ACCESS[item["access"]]),
        )
        for item in family.document_records(*layout, **size)
        if item["origin"] == "map"
    ]


def _document_region(
    region_id: str, parent: str | None, owner: str, kind: str, start: int, end: int, write: str
) -> dict[str, Any]:
    return {
        "regionId": region_id,
        **({"parentRegionId": parent} if parent else {}),
        "owner": owner,
        "kind": kind,
        "range": {"start": start, "length": end - start},
        "writeConstraint": write,
        "alignment": 1,
    }


def _ab_region_set(target: Any) -> dict[str, Any]:
    """One bank as a template, placed twice."""
    bank, rows = target.bank, target.dp_ab

    def template_id(name: str) -> str:
        return name.removeprefix("X-").replace("-X-", "-").replace("X", "")

    template = [_document_region("bank", None, "system", "image", 0, bank, "explicit-range")]
    for row in rows:
        write = "whole-region" if row.owner == "tp" else "forbidden"
        write = "explicit-range" if row.kind == "command" else write
        template.append(
            _document_region(
                template_id(row.name), "bank", row.owner, row.kind, row.start, row.end, write
            )
        )
    instances = [
        {
            "instanceId": f"{letter}-bank",
            "templateId": "ab-bank",
            "baseOffset": base,
            "parentRegionId": "ab-image",
            "resolvedRegionIds": [
                {"templateRegionId": "bank", "resolvedRegionId": f"{letter}-bank"},
                *(
                    {
                        "templateRegionId": template_id(row.name),
                        "resolvedRegionId": row.name.replace("X", letter),
                    }
                    for row in rows
                ),
            ],
        }
        for letter, base in (("a", 0), ("b", bank))
    ]
    whole = (0, target.image)
    return {
        "regions": [
            _document_region("ab-image", None, "system", "image", *whole, "explicit-range")
        ],
        "regionTemplates": [{"templateId": "ab-bank", "capacityBytes": bank, "regions": template}],
        "regionInstances": instances,
    }


def _row_field(stated: str) -> tuple[str, str]:
    """A metadata set's field: "name", or "IC.name" for the one only that member's map lists."""
    member, _, name = stated.rpartition(".")
    return member, name


def _metadata_set(
    document: MetadataDocument, base: str, row: list[Any], family: Any
) -> dict[str, Any]:
    """One field as a document states it: once, or once per bank for AB Merge."""
    set_id, field_name, proof, *stated = row
    member, name = _row_field(field_name)
    if member and member not in family.target.variants:  # else it names a firmware variant
        family = family.member(member)
    ab = document.function == "ab-merge"
    copy = name.endswith("-header-copy")  # the TP header copy holds the field at its offset
    structure = name.removesuffix("-header-copy")
    if structure == "fwconfig":
        field = family.target.envelope(base)
        structure_id = field.layout
    else:
        field = family.target.fields[structure]
        structure_id = family.field_id(structure) + ("-header-copy" if copy else "")
    if ab:
        template = family.structures[structure]["ab"]
        cases = [
            (
                template.replace("{tpa|tpb}", f"tp{bank}").replace("{tp-a|tp-b}", f"tp-{bank}"),
                f"tp-{bank}-input",
            )
            for bank in "ab"
        ]
    elif document.function == "ctrlram-replace":
        cases = [(structure_id, "reference-base")]
    else:  # the file Standard Merge reads it from
        read = [
            f"{item.files[0]}-input"
            for item in family.reads
            if (item.function, item.structure) == ("standard-merge", structure)
        ]
        cases = [(structure_id, (stated or read)[0])]
    structures = []
    for identifier, binding in cases:
        locator = _locator(family.target, field, ab, copy, binding == "reference-base")
        if field.address and family.target.container:  # one address in the TP area
            region = family.region_name("tp-code")
            locator = {
                "kind": "absolute-range",
                "range": _flash(field.address, field.length),
                "allowedResultRegionId": region,
            }
        if document.function == "ctrlram-replace" and locator.get("regionId") == "tp-code":
            region = family.reference_header_region()  # a reference image names the header itself
            locator |= {"regionId": region, "allowedResultRegionId": region}
        if field.marker[0] and "marker-result-region" in document.facts:
            locator["allowedResultRegionId"] = document.facts["marker-result-region"]
        record = {"structureId": identifier, "artifactBindingId": binding}
        if name in document.facts.get("declares", []):
            record["length"] = field.length or family.target.dp_version.length
            record |= {"locator": locator} | _declared_fields(structure, field, family)
        else:
            stated_at = document.facts.get("references", {})
            reference = {"definitionReference": _reference(structure, family, stated_at)}
            # the AB header pair and compat "locator-first" list the locator first; the others
            # list the definition first
            if (ab and structure == "tp-flash-header") or structure in document.facts.get(
                "locator-first", []
            ):
                record |= {"locator": locator} | reference
            else:
                record |= reference | {"locator": locator}
        structures.append(record)
    return {"metadataSetId": set_id, "structures": structures, "evidenceRefs": proof}


def _locator(target: Any, field: Any, ab: bool, copy: bool, reference: bool) -> dict[str, Any]:
    bank, tp_start = target.bank, target.tp_start
    if ab:  # a TP file of AB Merge is laid out like bank A
        return {
            "kind": "absolute-range",
            "range": _flash(tp_start + field.tp_offset, field.length),
            "allowedResultRegionId": "tpa-code",
        }
    if field.marker[0]:  # a reference is a whole image; a TP file is searched in its TP area
        data, offset = field.marker
        searched = _flash(0, bank) if reference else _flash(tp_start, bank - tp_start)
        if field.search:  # the target file states the one place the marker may be
            searched = _flash(field.search[0], field.search[1] - field.search[0])
        return {
            "kind": "marker-relative",
            "searchRange": searched,
            "markerHex": data,
            "selection": {"kind": "unique"},
            "resultOffset": offset,
            "allowedResultRegionId": "flash-image" if reference else "tp-code",
        }
    held = target.header_copy(target.tp_start + field.tp_offset) if copy else "tp-code"
    region, offset = held, field.tp_offset
    if field.region:  # the DP version inside its command row
        region = field.region
        offset = target.dp_version.address - target.dp[region].start
    elif field.address:  # in a row of the DP part
        row = next(
            row
            for row in target.dp.values()
            if row.start <= field.address < row.end and row.only != "full-flash"
        )
        region, offset = row.name, field.address - row.start
    return {
        "kind": "region-relative",
        "regionId": region,
        "offset": offset,
        "allowedResultRegionId": region,
    }


def _declared_fields(structure: str, field: Any, family: Any) -> dict[str, Any]:
    """A structure written in full: fields, asserts and header facts from its definition."""
    layout = family.compat["envelope-definition"] if structure == "fwconfig" else field.layout
    definition = family.definitions[layout]
    if "format" in definition:  # named bytes and bits, in the field order of the reads
        parts = family.definitions[definition["format"]]["fields"]
        names = ("jira-low", "jira-high", "dp-major", "dp-minor")
        values = parts["jira"] + parts["major"] + parts["minor"]
        places = dict(zip(names, values, strict=True))
        fields = []
        for name in family.structures[structure]["fields"]:
            high, low = (int(bit) for bit in str(places[name]["bits"]).split(":"))
            bits = None if (high, low) == (7, 0) else (low, high - low + 1)
            offset = int(str(places[name]["byte"]), 0)
            fields.append(_document_field(name, offset, 1, "u8le", bits))
    else:
        fields = []
        for item in definition["fields"]:
            start, end = (int(str(item["at"][key]), 0) for key in ("start", "end"))
            field_ = _document_field(item["id"], start, end - start, item["decoder"])
            source = {"sourceName": item["source-name"]} if "source-name" in item else {}
            fields.append({"fieldId": item["id"]} | source | field_)
    record = {
        "fields": fields,
        "assertions": [
            {"offset": int(str(item["at"]["start"]), 0), "expectedHex": item["equals"]}
            for item in definition.get("asserts", [])
        ],
    }
    if "relations" in definition:
        record["relations"] = [
            {"relationId": item["id"], "kind": item["relation"]}
            | {"sourceFieldId": item["field"], "relatedFieldId": item["other"]}
            for item in definition["relations"]
        ]
    if "semantics" in definition:
        record |= {"relations": [], "structureKind": structure}
        record["tpFlashHeader"] = _header_facts(definition)
    return record


def _document_field(
    name: str, offset: int, width: int, decoder: str, bits: tuple[int, int] | None = None
) -> dict[str, Any]:
    record = {"fieldId": name, "offset": offset, "widthBytes": width}
    number = {"encoding": "unsigned-integer", "byteOrder": "little"}
    record |= {"encoding": "bytes"} if decoder == "bytes" else number
    if bits:
        record["bitSlice"] = {"leastSignificantBit": bits[0], "bitCount": bits[1]}
    return record


def _header_facts(definition: dict[str, Any]) -> dict[str, Any]:
    """What the TP flash header definition says about its fields, in a document's words."""
    spans = []
    for span in definition["spans"]:
        start, end = (int(str(span["at"][key]), 0) for key in ("start", "end"))
        spans.append({"spanId": span["id"], "range": {"start": start, "length": end - start}})
    indexes = {
        entry["field"]: entry["index"]
        for series in definition.get("series", [])  # some headers have none
        for entry in series["entries"]
    }
    fields = []
    for item in definition["semantics"]:
        row = {"fieldId": item["id"], "spanId": item["span"]}
        row |= {"subject": item["subject"], "role": item["role"]}
        if "logical-index" in item:
            row["logicalIndex"] = item["logical-index"]
        if "space" in item:
            row["storedAddress"] = {"addressSpaceId": item["space"], "basis": item["basis"]}
        if item["id"] in indexes:
            row["logicalIndex"] = indexes[item["id"]]
        fields.append(row)
    series = [
        {
            "seriesId": entry["id"],
            "members": [{"index": m["index"], "fieldId": m["field"]} for m in entry["entries"]],
            "applicability": [
                {"icCount": case["when"]["equals"], "activeIndices": case["indices"]}
                for case in entry["cases"]
            ],
        }
        for entry in definition.get("series", [])
    ]
    groups = [
        {
            "groupId": group["id"],
            "fieldIds": [item["field"] for item in group["members"] if "field" in item],
            "seriesIds": [item["series-ref"] for item in group["members"] if "series-ref" in item],
        }
        for group in definition["groups"]
    ]
    return {"spans": spans, "fieldSemantics": fields, "fieldSeries": series, "fieldGroups": groups}


def _reference(structure: str, family: Any, stated: dict[str, list[str]]) -> dict[str, str]:
    """The document that declares a structure: one of this family, else another family's.
    ``stated``: a document that names another one."""
    home = next(
        (item for item in family.metadata if structure in item.facts.get("declares", [])), None
    )
    if home and structure not in stated:
        family_id = home.facts.get("family-id", home.facts["file"])
        version, key = home.version, home.path
    else:
        family_id, version = (family.compat["other-family-documents"] | stated)[structure]
        key = family_id
    return {
        "familyId": family_id,
        "familyVersion": version,
        "familyContentHash": family.pins["source-content-hash"][key],
        "structureId": family.field_id(structure),
    }


def _document_views(family: Any) -> list[dict[str, Any]]:
    """The full-image views in a document's words."""
    return [
        {
            "viewId": view["id"],
            "mapId": view["map"],
            "memberIds": view["members"],
            "metadataBindings": [
                {
                    "bindingId": item["binding-id"],
                    "structureId": item["structure-id"],
                    "targetReferences": [
                        {"targetKind": ref["target-kind"], "targetId": ref["target-id"]}
                        for ref in item["target-references"]
                    ],
                    "evidenceRefs": item["evidence-refs"],
                }
                for item in ([] if view["metadata"] == "none" else view["metadata"])
            ],
            "evidenceRefs": view["evidence-refs"],
        }
        for view in family.read_views()
    ]


def _flash(start: int, length: int) -> dict[str, Any]:
    return {"addressSpaceId": "flash", "start": start, "length": length}


def _union(*lists: list[str]) -> list[str]:
    return list(dict.fromkeys(item for items in lists for item in items))
