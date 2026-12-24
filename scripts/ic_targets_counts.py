"""A family whose CtrlRAM Replace branch follows the IC Count (N-70).

One target states several ICs, and each gets its own IC file, rules and routes. A shape runs
several Legacy Combiner commands: the CtrlRAM of each chip, the copies between them and two
gen-crc steps. One NF file is cut into a shared prefix and one body per chip.
scripts/ic_targets.py loads this class.
"""

from __future__ import annotations

import copy
import json
from typing import Any

from scripts.ic_metadata_documents import (
    MetadataDocument,
    _document_regions,
    _document_views,
    _metadata_set,
    _union,
)
from scripts.ic_targets import (
    Layout,
    Row,
    _fill,
    _hex,
    _operation,
    _region,
    _with_defaults,
    read,
)
from scripts.ic_targets_variants import Case, VariantFamily

# the chip a row name ends with, or a chip of the NF file
CHIPS = {"-master": "master", "-slave-r": "right", "-slave-l": "left"}


def _chip(name: str) -> tuple[str, str]:
    """("normal", "right") for normal-slave-r, ("window", "left") for left-window-tail."""
    for ending, chip in CHIPS.items():
        if name.endswith(ending):
            return name.removesuffix(ending), chip
    return ("window", name.split("-")[0]) if "-window-" in name else (name, "")


def _member_target(data: dict[str, Any], ic: str) -> dict[str, Any]:
    """The target as one IC of the family has it: without the rows, steps and files of others."""

    def rows(table: list[list[Any]]) -> list[list[Any]]:
        return [row for row in table if len(row) < 8 or row[7] == ic or row[7] not in data["ics"]]

    dp = rows(data["map"]["dp"]["standard"])
    names = {row[0] for row in dp}
    merge = data["standard-merge"]
    steps = [step for step in merge["steps"] if step[2] in names]
    used = {step[1] for step in steps}
    merge = merge | {
        "steps": steps,
        "inputs": {name: need for name, need in merge["inputs"].items() if name in used},
        "warn-if-uniform": [name for name in merge["warn-if-uniform"] if name in used],
    }
    return data | {
        "ics": [ic],
        "flash": data["per-ic"].get(ic, {}).get("flash", data["flash"]),
        "standard-merge": merge,
        "map": {"dp": {"standard": dp}, "tp": rows(data["map"]["tp"])},
    }


class CountFamily(VariantFamily):
    def __init__(
        self, target: dict[str, Any], compat: dict[str, Any], *facts: Any, member: str = ""
    ):
        ic = member or target["ics"][0]
        compat = _with_defaults(compat, compat["per-ic"].get(ic, {}))
        stated = compat["metadata-documents"]  # "like": the document the other keys are of
        compat["metadata-documents"] = {
            name: _with_defaults(stated.get(value.get("like"), {}), value)
            for name, value in stated.items()
        }
        super().__init__(_member_target(target, ic), compat, *facts)
        self.nf = target["postbuild"]["nf-file"]
        self.gen_crc = target["postbuild"]["mode"][1:]  # the mode and word of the gen-crc step
        self.target.versions |= self.compat.get("profile-versions", {})
        if layout := self.compat.get("envelope-id"):
            fields = self.target.fields
            fields["fwconfig"] = fields["fwconfig"]._replace(layout=layout)
        self.uses = _with_defaults(self.uses, self.compat.get("uses", {}))
        self.structures = _with_defaults(self.structures, self.compat.get("structures", {}))

    @classmethod
    def load(cls, name: str, root: Any, definitions: Any, **options: Any) -> Any:
        family: Any = super().load(name, root, definitions, **options)
        if family.ic != name.upper():  # one pins file of fingerprints per IC file
            family.pins |= read(root / "pins" / f"{family.ic.lower()}.yaml")
        return family

    # ------------------------------------------------------------ ids
    @property
    def ic(self) -> str:
        return self.target.ics[0]

    def _sizes_in_ids(self, ic: str) -> dict[str, str]:
        base = (self.target.chips[self.ic].alias_of or self.ic).lower()
        return super()._sizes_in_ids(ic) | {"base": base}

    def _layout(
        self, function: str, ic: str, shape: str = "", count: int = 1, fw: str = ""
    ) -> Layout:
        template = self.compat["id-templates"]["layout"][function]
        values = self._sizes_in_ids(ic) | {
            "variant": self._suffix(fw),
            "profile": self._profile(function, ic),
        }
        return Layout(_fill(template, **values), ic, function, fw=fw, ic_count=count)

    def _profile(self, function: str, ic: str, shape: str = "", fw: str = "") -> str:
        name = super()._profile(function, ic, shape, fw)
        alias = function == "standard-merge" and self.target.chips[ic].alias_of
        return name + self.compat["alias-suffix"] if alias else name

    def _derive_ids(self) -> None:
        labels, counts = self.compat["fw-labels"], self.target.counts
        self.target.variants = {labels[s]: {"from": self.target.needs_version} for s in counts}
        first, two, *_ = [self._profile("ctrlram-replace", self.ic, s, labels[s]) for s in counts]
        # a rule that names no contract takes the two-chip one, which also names the output
        self.compat["naming-refs"].setdefault(self.ic, two)
        self.compat["rule-contracts"] = {"ctrlram-replace": {"base": first, "default": two}}
        self.compat["rule-files"]["ctrlram-replace"] = f"ctrlram-replace.{self.ic.lower()}"
        super()._derive_ids()

    # ------------------------------------------------------------ cases
    def _cases(self, shapes: list[str] | None = None) -> list[Case]:
        return [Case(self.compat["fw-labels"][s], s) for s in shapes or self.target.counts]

    def _applies(self, only: str | None, shape: str) -> bool:
        return only in (None, shape) or (only == "cascade" and self.target.counts[shape][0] > 1)

    def _rows_of(self, case: Case) -> list[Row]:
        rows = (row for row in self.target.tp if self._applies(row.only, case.shape))
        return sorted(rows, key=lambda row: row.start)

    def _copies_of(self, case: Case, rows: dict[str, Row]) -> list[Any]:
        return [
            c for c in self.target.copies if c.region in rows and self._applies(c.only, case.shape)
        ]

    def _written(self, case: Case) -> list[Row]:
        return [row for row in self._rows_of(case) if row.rule in ("replace", "tool")]

    def _reason(self, row: Row, case: Case) -> str:
        """compat "refusal" states what differs by shape; "cascade" is every shape above one chip."""
        texts = self.compat["texts"]["refusal"]
        kind, chip = _chip(row.name)
        groups = [texts.get(case.shape, {})]
        if self.target.counts[case.shape][0] > 1:
            groups.append(texts.get("cascade", {}))
        for stated in groups:
            for key in (row.name, kind):
                if key in stated:
                    return _fill(stated[key], len=_hex(row.end - row.start), chip=chip)
        if "header-crc" in row.name:
            return self.shared["refusal-text"]["header-crc"]
        return super()._reason(row, case)

    # ------------------------------------------------------------ sizes
    def _view_size(self, view: str) -> int:
        return self._tp_area() if view == "tp-work" else self.target.image

    def _map_size(self, layout: Layout) -> int:
        return self._view_size(layout.view) if layout.view else self.target.image

    def _full_flash_rows(self) -> list[dict[str, Any]]:
        span = (self._tp_area(), self.target.image)
        name = self.compat["full-flash-tail"]
        return [_region(name, span, kind="unmapped", owner="unknown", access="hidden")]

    # ------------------------------------------------------------ Standard Merge per flash size
    def _sized(self, fw: str) -> CountFamily:
        """The family as the Standard Merge of one flash size sees it."""
        if not fw:
            return self
        size = int(fw.removesuffix("k")) * 1024
        renames = self.compat.get("row-names", {}).get(fw, {})
        view, target = copy.copy(self), copy.copy(self.target)
        view.target, target.bank = target, size
        dp = (r._replace(name=renames.get(r.name, r.name)) for r in self.target.dp.values())
        target.dp = {row.name: row for row in dp if row.end <= size}
        target.standard_steps = [s for s in self.target.standard_steps if s.where in target.dp]
        used = {step.source for step in target.standard_steps}
        target.warn_if_uniform = [x for x in self.target.warn_if_uniform if x in used]
        return view

    def _sources(self, fw: str) -> set[str]:
        return {step.source for step in self._sized(fw).target.standard_steps}

    def _layout_record(self, layout: Layout) -> dict[str, Any]:
        sized = self._sized(layout.fw) if layout.function == "standard-merge" else self
        record = VariantFamily._layout_record(sized, layout)
        if not layout.fw:  # one read view needs no naming
            record.pop("read-view", None)
        if layout.function == "standard-merge":
            for region in record["regions"]:
                if region["id"] in self.compat.get("unstated-origin", []):
                    del region["origin"]
        return record

    def _version_fact(self, fw: str) -> dict[str, Any]:
        if fw in self.compat["fw-labels"].values():
            return super()._version_fact(fw)
        # a flash size: whether its Standard Merge takes the optional file
        [name] = [n for n, need in self.target.merge_inputs["standard-merge"].items() if not need]
        kind = "present" if name in self._sources(fw) else "absent"
        return {"fact": f"{name}-input", "kind": kind}

    def _merge_rule(self, function: str, ic: str, fw: str = "") -> dict[str, Any]:
        rule = super()._merge_rule(function, ic, fw)
        if contract := self.compat.get("merge-contracts", {}).get(fw):
            rule["contract"] = contract
        return rule

    def _merge_discriminators(self, fws: list[str]) -> list[str]:
        return []

    def _merge_selections(
        self, fw: str, chosen: list[list[str]], size: int
    ) -> list[tuple[dict[str, Any], list[str]]]:
        if not fw:
            return super()._merge_selections(fw, chosen, size)
        sources = {f"{source}-input" for source in self._sources(fw)}
        facts = {"ic-count": self.target.min_count, "reference-base.length": self._sized(fw).target.bank}
        return [(facts, [slot for slot in chosen[0] if slot in sources])]

    def _merge_trace(self, workflow: str, ic: str) -> dict[str, Any]:
        """What only some flash sizes do names those layouts."""
        trace = super()._merge_trace(workflow, ic)
        for name, need in self.target.merge_inputs[workflow].items():
            if need:
                continue
            layouts = [
                self._layout(workflow, ic, fw=fw).id
                for fw in self.merge_variants(workflow)
                if name in self._sources(fw)
            ]
            for item in trace["operations"] + trace["validations"]:
                if name in (item.get("operation-id", "")[5:], item.get("rule-id", "").split("-")[0]):
                    item["layouts"] = layouts
        return trace

    # ------------------------------------------------------------ routes
    def invocations(self) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
        few, many = super().invocations()  # today's tool file lists them as one group
        return sorted(few + many, key=lambda run: run["id"]), []

    def _customized_route(self, ic: str) -> dict[str, Any]:
        route = super()._customized_route(ic)  # names the Standard Merge document, not shared facts
        family = self._source(self._merge_document("standard-merge"))["family"]
        route["dynamic-publication"]["logical-family-id"] = family
        return route

    def _publication(self, ic: str, function: str) -> dict[str, Any]:
        record = super()._publication(ic, function)
        largest = self.merge_variants("standard-merge")[-1]
        for link in record["report-metadata-routes"]:
            link["map-id"] = self.map_variant("standard-merge", ic, fw=largest)
        return record

    def _case_route(self, ic: str, case: Case, view: str) -> dict[str, Any]:
        route = super()._case_route(ic, case, view)
        one = self.target.counts[case.shape][0] == 1
        mode = "single-selector" if one else "numeric-selector"
        route["profiles"][0]["ic-number-input-mode"] = mode
        return route

    def definition_documents(self) -> dict[str, dict[str, Any]]:
        """An envelope is written by the IC it is named after."""
        documents = super().definition_documents()
        return {path: value for path, value in documents.items() if self.ic.lower() in path}

    # ------------------------------------------------------------ postbuild
    def _commands(self, case: Case, rows: dict[str, Row]) -> list[tuple[str, list[tuple]]]:
        """(command, [(block, space read, range read, range written)]) in postbuild order."""
        bodies = [CHIPS[f"-{name}"] for name in self.nf["bodies"][case.shape]]
        commands: list[tuple[str, list[tuple]]] = []
        crc_steps = 0
        for item in self.target.copies:
            if not self._applies(item.only, case.shape):
                continue
            if item.source == "gen-crc":
                crc_steps += 1
                commands.append((f"crc-{crc_steps}", []))
                continue
            if item.region not in rows:
                continue
            row, space = rows[item.region], "output-image"
            kind, chip = _chip(row.name)
            span = (row.start, row.end)
            if item.own:
                name = row.name
                if kind == "window":
                    name = f"copy-{chip}-window"
                elif chip:  # a header copy, refreshed once the CRC words are written
                    name = f"header-refresh-{chip}" if crc_steps else f"header-{chip}"
                written = (row.start, row.start + item.own[1] - item.own[0])
                blocks = [(name, space, item.own, written)]
            elif item.from_region:
                name = row.name.removesuffix("-copy")
                start = rows[item.from_region].start
                blocks = [(name, space, (start, start + row.end - row.start), span)]
            else:
                name, space, block = f"{chip}-ctrlram", f"postbuild-{item.source}", f"{kind}-{chip}"
                index = bodies.index(chip) if kind == "nf" else 0
                if index:  # a later chip takes the shared prefix, then its own body
                    prefix, body = self.nf["prefix"], self.nf["body"]
                    read = (prefix + index * body, prefix + (index + 1) * body)
                    blocks = [
                        (f"{block}-prefix", space, (0, prefix), (row.start, row.start + prefix)),
                        (f"{block}-body", space, read, (row.start + prefix, row.end)),
                    ]
                else:
                    read = (item.offset, item.offset + row.end - row.start)
                    blocks = [(block, space, read, span)]
            if commands and commands[-1][0] == name:
                commands[-1][1].extend(blocks)
            else:
                commands.append((name, blocks))
        return commands

    def _tool_run(self, layout: Layout) -> tuple[dict[str, Any], list[dict[str, Any]]]:
        case = Case(layout.fw, layout.shape)
        run = self._run_name(layout.ic, case)
        prefix = f"slice-invocation-{run}"
        rows = {row.name: row for row in self._rows_of(case)}
        regions: list[dict[str, Any]] = []

        def add(name: str, span: tuple[int, int], space: str = "output-image") -> dict[str, str]:
            regions.append(_operation(name, span, space))
            return {"space": space, "region": name}

        whole = (0, self._tp_area())
        stage = add(f"{prefix}-stage-output-image", whole)
        may_read = [add(f"{prefix}-may-read-flash-image-output-image", whole)]
        may_write = [
            add(f"{prefix}-may-write-{row.name}-output-image", (row.start, row.end))
            for row in self._written(case)
        ]
        tool = self.compat["tool"]
        refs = {"family": tool["family-ref"], "mode": self.target.mode}
        mode, word = self.gen_crc
        crc = f"crc-{mode.removeprefix('mode-')}-{word}"
        gen_crc = {"family": tool["crc-family-ref"], "mode": mode, "crc": crc}
        commands = []
        for name, blocks in self._commands(case, rows):
            word = tool["count-words"][case.shape]
            command = _fill(tool["command"], ic=layout.ic.lower(), count=word, name=name)
            records = []
            for block, space, source, destination in (
                [("base", "output-image", whole, whole), *blocks] if blocks else []
            ):
                region = f"{prefix}-commands-{command}-blocks-{block}"
                records.append(
                    {
                        "kind": "copy",
                        "id": block,
                        "overlap": "replace-existing",
                        "from": add(f"{region}-from-{space}", source, space),
                        "to": add(f"{region}-to-output-image", destination),
                    }
                )
            parameters = refs if blocks else gen_crc
            commands.append({"id": command, "blocks": records, "parameter-refs": parameters})
        result = {
            "id": f"{run}-for-{layout.id}",
            "kind": "legacy-combiner-v1",
            "tool": "legacy-combiner",
            "invocation": self._invocation(layout.ic, case.fw),
            "stage": stage,
            "may-read": may_read,
            "may-write": may_write,
            "pre": [],
            "commands": commands,
            "artifacts": [],
        }
        return result, regions

    # ------------------------------------------------------------ views of the IC
    def _read_view_id(self, fw: str = "") -> str:
        map_id = _fill(self.compat["full-image-view"]["map"], variant=self._suffix(fw))
        return f"{map_id}-full-image-metadata"

    def read_views(self) -> list[dict[str, Any]]:
        views = super().read_views()
        for view, fw in zip(views, self.merge_variants("standard-merge")):
            view["capacity"] = _hex(self._sized(fw).target.bank)
        return views

    def flash_maps(self) -> list[dict[str, Any]]:
        """One map of the three-chip full flash, for every IC that compat "flash-map-proof" lists."""
        proof = self.compat.get("flash-map-proof")
        if not proof:
            return []
        shape = list(self.target.counts)[-1]
        [case] = self._cases([shape])
        members = [
            {"ic": ic, "layout": self.member(ic)._variant_layout(ic, case, "full-flash").id}
            | proof["members"][ic]
            for ic in sorted(proof["members"])
        ]
        largest = self.merge_variants("standard-merge")[-1]
        view = self._sized(largest)
        rows = sorted(self.target.shown, key=lambda row: bool(not row.name or row.name in view.target.dp))
        regions = []
        for row in rows:
            record: dict[str, Any] = {"display-name": row.label}
            record["at"] = at = {"space": "flash", "region": row.name}
            record |= self._shown_attributes(row.label)
            if not row.name or row.name in view.target.dp:  # as the largest Standard Merge names it
                area = next(
                    r for r in view.target.dp.values() if r.start <= row.start and row.end <= r.end
                )
                record["layout"] = self._layout("standard-merge", self.ic, fw=largest).id
                at["region"] = area.name
                if row.start > area.start:
                    at["offset"] = _hex(row.start - area.start)
            elif row.only:
                record |= {"visibility": proof["visibility"][row.only], "tags": ["slave"]}
            for item in self.target.copies:
                if item.region == row.name != "" and not item.own and not item.from_region:
                    record["artifact"] = f"postbuild-{item.source}"
            regions.append(record)
        return [
            {
                "members": members,
                "overview-source": proof["source"],
                "base-shape-evidence": proof["base"],
                "regions": regions,
            }
        ]

    # ------------------------------------------------------------ metadata documents
    def ic_file(self) -> dict[str, Any]:
        return {key: value for key, value in super().ic_file().items() if value != []}

    def member(self, ic: str) -> CountFamily:
        if ic == self.ic:
            return self
        return CountFamily.load(self.name, *self.loaded_from, member=ic)

    def _held(self) -> list[MetadataDocument]:
        return [document for document in self.metadata if document.facts["in"] == self.ic]

    def _merge_document(self, workflow: str) -> MetadataDocument:
        """The Standard Merge document named after this IC, or after the one it is an alias of."""
        base = self._sizes_in_ids(self.ic)["base"]
        return next(d for d in self.metadata if d.folder == f"{base}-{workflow}")

    def _shared_document(self) -> MetadataDocument:
        for document in self.metadata:
            if document.folder.endswith("-shared-facts") and self.ic in document.facts["members"]:
                return document
        return self._merge_document("standard-merge")

    def _source(self, document: MetadataDocument) -> dict[str, str]:
        facts = document.facts
        return super()._source(document) | {"family": facts.get("family-id", facts["file"])}

    def _topology(self, shape: str) -> dict[str, Any]:
        count = self.target.counts[shape][0]
        return {"kind": "single"} if count == 1 else {"kind": "exact-count", "chipCount": count}

    def document_records(
        self, part: str = "", fw: str = "", shape: str = "cascade"
    ) -> list[dict[str, Any]]:
        return super().document_records(part, fw, shape) if part else self._sized(fw)._standard()

    def _merge_text(self, document: MetadataDocument) -> str:
        """A Standard Merge or shared-facts document: the compat file states which rows and ICs
        each region set and map has, the facts themselves come from the target."""
        facts = document.facts
        region_sets = []
        for name, (ic, fw, ids, proof) in facts["region-sets"].items():
            regions = _document_regions(self.member(ic), "", fw)
            chosen = [region for region in regions if not ids or region["regionId"] in ids]
            region_sets.append(
                {"regionSetId": name, "addressSpaceId": "flash", "regions": chosen}
                | {"evidenceRefs": proof}
            )
        base = document.folder.split("-")[0].upper()
        rows = [[name, *row] for name, row in facts["metadata-sets"].items()]
        metadata_sets = [_metadata_set(document, base, row, self) for row in rows]
        maps = [
            {
                "mapId": map_id,
                "addressSpaceId": "flash",
                "applicability": {
                    "memberIds": members,
                    "modeIds": modes,
                    "topologyRequirement": {"kind": "none"},
                    "capacityBytes": size,
                },
                "coveragePolicy": "complete-with-explicit-gaps",
                "regionSetIds": sets,
                "metadataSetIds": list(facts["metadata-sets"]),
                "evidenceRefs": proof,
            }
            for map_id, members, modes, size, sets, proof in facts["maps"]
        ]
        content: dict[str, Any] = {
            "schemaVersion": "1.1",
            "familyId": facts.get("family-id", facts["file"]),
            "familyVersion": document.version,
            "members": [{"memberId": ic, "displayName": ic} for ic in facts["members"]],
            "capabilities": [],
            "regionSets": region_sets,
            "metadataSets": metadata_sets,
            "imageMaps": maps,
            "factAliases": [self._fact_alias(row) for row in facts.get("aliases", [])],
        }
        if relations := facts.get("relationships"):
            mapped = [item["mapId"] for item in maps]
            content["familyRelationships"] = [
                self._relationship([name, *row], mapped) for name, row in relations.items()
            ]
        stated = [item["evidenceRefs"] for item in region_sets + maps + metadata_sets]
        content["evidenceRefs"] = facts.get("evidence-order") or _union(*stated)
        if viewed := facts.get("member-views"):
            views = [view for ic in viewed for view in _document_views(self.member(ic))]
            content["fullImageMetadataViews"] = views
        return json.dumps(content, separators=(",", ":"), ensure_ascii=False)

    def _fact_alias(self, row: list[Any]) -> dict[str, Any]:
        alias_id, target, source, sets, modes, size, reason, proof = row
        return {
            "aliasId": alias_id,
            "factKind": "region-set",
            "targetMemberId": target[0],
            "targetMapId": target[1],
            "targetRegionSetId": sets[0],
            "sourceMemberId": source[0],
            "sourceMapId": source[1],
            "sourceRegionSetId": sets[1],
            "applicability": {
                "modeIds": modes,
                "topologyRequirement": {"kind": "none"},
                "capacityBytes": size,
            },
            "reason": reason,
            "evidenceRefs": proof,
        }

    def _relationship(self, row: list[Any], maps: list[str]) -> dict[str, Any]:
        """id: [members, shared fact as [role, kind, id] or ~ (perfect alike), reason, evidence]"""
        relation, members, fact, reason, proof = row
        kind = "perfect-like-family" if fact is None else "shared-fact-relationship"
        record = {"relationshipId": relation, "relationshipKind": kind, "memberIds": members}
        if fact is not None:
            role, kind, fact_id = fact
            record |= {
                "role": role,
                "applicability": {"mapIds": maps},
                "sharedFactReferences": [{"factKind": kind, "factId": fact_id}],
            }
        return record | {"reason": reason, "evidenceRefs": proof}
