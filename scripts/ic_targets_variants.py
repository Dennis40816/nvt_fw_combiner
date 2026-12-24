"""A family whose CtrlRAM Replace picks its firmware variant from the reference image (N-70).

The target file states "variants" (version ranges) where another family states one branch per IC.
Each variant has one CtrlRAM Replace case per shape, seen as the TP work image and, when the family
has a smaller TP image than the flash, as the full flash. scripts/ic_targets.py loads this class.
"""

from __future__ import annotations

import json
from typing import Any, Iterator, NamedTuple

from scripts.ic_metadata_documents import (
    MetadataDocument,
    _document_regions,
    _metadata_set,
    _row_field,
    _union,
    document_text,
)
from scripts.ic_targets import (
    ACCESS,
    CONTRACT_PARTS,
    LAST_SEQUENCE,
    Copy,
    Family,
    Layout,
    Row,
    _fill,
    _hex,
    _operation,
    _region,
    _rule,
)


class Case(NamedTuple):
    fw: str
    shape: str


class VariantFamily(Family):
    def __init__(self, *args: Any):
        super().__init__(*args)
        self.read_evidence = {**self.read_evidence, **self.compat.get("read-evidence", {})}
        self._derive_ids()

    def _derive_ids(self) -> None:
        """Ids that follow from the variants; the compat file states only the other ones."""
        compat, first = self.compat, next(iter(self.target.variants))
        for ic in self.target.ics:
            cascade = self._profile("ctrlram-replace", ic, "cascade", first)
            compat["naming-refs"].setdefault(ic, cascade)
        single = self._profile("ctrlram-replace", min(self.target.ics), "single", first)
        stated = compat.setdefault("rule-contracts", {})
        stated.setdefault("ctrlram-replace", {"base": single, "default": single})
        # an unused range is named by its start address; an id that says "offset" keeps the
        # spelling without it as an accepted old id
        gaps = [
            self._gap_id(start, parent)
            for case in self._cases()
            for start, _, parent in self._holes(case)
        ]
        old = {gap.replace("offset", ""): gap for gap in gaps if "offset" in gap}
        compat["renamed-ids"] = dict(sorted((old | compat.get("renamed-ids", {})).items()))

    def _gap_id(self, start: int, parent: str) -> str:
        """compat gap-ids rows: [start, id], or [start, id, parent] for a range inside a row."""
        stated = {
            (row[0], row[2] if len(row) > 2 else "flash-image"): row[1]
            for row in self.compat.get("gap-ids", [])
        }
        values = {"start": f"{start:x}", "start4": f"{start:04x}"}
        return stated.get((start, parent)) or _fill(self.compat["gap-id"], **values)

    def _word(self, shape: str) -> str:
        """The shape as ids spell it: compat "shape-names", else the shape itself."""
        return self.compat.get("shape-names", {}).get(shape, shape)

    def _step_word(self, shape: str) -> str:
        """The shape as postbuild step ids spell it: compat "step-names", else as other ids."""
        return self.compat.get("step-names", {}).get(shape) or self._word(shape)

    def _sizes_in_ids(self, ic: str) -> dict[str, str]:
        tp, flash = self._tp_area() // 1024, self.target.bank // 1024
        return {"ic": ic.lower(), "tp": f"{tp}k", "flash": f"{flash}k"}

    def _tool_value(self, key: str, template: str, ic: str, case: Case) -> str:
        """A run or command name: the compat file lists the ones the template does not give."""
        stated = self.compat["tool"].get(key, {}).get(case.fw, {}).get(case.shape)
        values = {"ic": ic.lower(), "fw": case.fw, "shape": self._word(case.shape)}
        return stated or _fill(self.compat["tool"][template], **values)

    def _invocation(self, ic: str, fw: str) -> str:
        stated = self.compat["tool"].get("invocations", {}).get(fw)
        return _fill(stated or self.compat["tool"]["invocation"], ic=ic.lower())

    # ------------------------------------------------------------ the cases
    def _cases(self, shapes: list[str] | None = None) -> list[Case]:
        shapes = shapes or list(self.target.counts)
        return [Case(fw, shape) for fw in self.target.variants for shape in shapes]

    def _views(self) -> tuple[str, ...]:
        """The first view is the one Legacy Combiner runs on; the others reuse its runs."""
        return ("tp-work", "full-flash") if self.target.tp_size else ("full-flash",)

    def _tp_area(self) -> int:
        return self.target.tp_size or self.target.bank

    def _view_size(self, view: str) -> int:
        return self._tp_area() if view == "tp-work" else self.target.bank

    def _map_size(self, layout: Layout) -> int:
        return self._view_size(layout.view) if layout.view else self.target.bank

    # ------------------------------------------------------------ ids
    def _variant_layout(self, ic: str, case: Case, view: str) -> Layout:
        templates = self.compat["id-templates"]
        count = self.target.counts[case.shape][0]
        word = self._word(case.shape)
        values = self._sizes_in_ids(ic) | {"fw": case.fw, "shape": word, "n": count}
        name = _fill(templates["ctrlram-layout"][view], **values)
        name += _fill(templates.get("layout-suffix", {}).get(case.fw, ""), **values)
        return Layout(name, ic, "ctrlram-replace", case.shape, case.fw, count, view)

    def _run_layout(self, ic: str, case: Case) -> Layout:
        return self._variant_layout(ic, case, self._views()[0])

    def layouts(self) -> Iterator[Layout]:
        ics = sorted(self.target.ics)
        for ic in ics:
            for fw in self.merge_variants("standard-merge"):
                yield self._layout("standard-merge", ic, fw=fw)
        for ic in ics:
            for case in self._cases():
                for view in self._views():
                    yield self._variant_layout(ic, case, view)
        yield from self._customized_layouts()

    def map_variant(self, function: str, ic: str, shape: str = "", fw: str = "", view: str = "") -> str:
        templates = self.compat["id-templates"]["map-variant"]
        values = self._sizes_in_ids(ic) | {"fw": fw, "shape": self._word(shape)}
        return _fill(templates[view or function], **values, variant=self._suffix(fw))

    def reference_header_region(self) -> str:
        header = self.target.tp_start + self.target.tp_header.tp_offset
        return next(
            row.name
            for row in self.target.tp
            if (row.start, row.end - row.start) == (header, self.target.tp_header.length)
        )

    def _maps_by_shape(self) -> bool:
        """One physical map per shape, where the CtrlRAM map ids name it; else one per variant."""
        return "{shape}" in self.compat["id-templates"]["map-variant"][self._views()[0]]

    def _profile(self, function: str, ic: str, shape: str = "", fw: str = "") -> str:
        templates = self.compat["id-templates"]["profile"]
        if shape:
            return _fill(templates["ctrlram"], ic=ic.lower(), fw=fw, shape=self._word(shape))
        return _fill(templates[function], ic=ic.lower())

    def _rule_id(self, ic: str, case: Case, view: str) -> str:
        profile = self._profile("ctrlram-replace", ic, case.shape, case.fw)
        variant = self.map_variant("ctrlram-replace", ic, case.shape, case.fw, view)
        return f"{profile}@{variant}"

    def _run_name(self, ic: str, case: Case) -> str:
        return self._tool_value("runs", "variant-run", ic, case)

    def field_id(self, structure: str) -> str:
        return self.compat.get("field-ids", {}).get(structure) or super().field_id(structure)

    def evidence(self, workflow: str, ic: str, case: Case | None = None) -> list[str]:
        if workflow != "ctrlram-replace":
            return super().evidence(workflow, ic)
        return [] if case is None else self.compat["evidence"][workflow][case.fw][case.shape]

    # ------------------------------------------------------------ CtrlRAM view
    def _rows_of(self, case: Case) -> list[Row]:
        here = (None, case.shape, case.fw, f"{case.fw}-{case.shape}")
        rows = (row for row in self.target.tp if row.only in here)
        return sorted(rows, key=lambda row: row.start)

    def _copies_of(self, case: Case, rows: dict[str, Row]) -> list[Copy]:
        """A copy runs where its destination exists and its shape matches."""
        return [c for c in self.target.copies if c.region in rows and c.only in (None, case.shape)]

    def _written(self, case: Case) -> list[Row]:
        """What the tool writes: the copy destinations in copy order, then the header CRC words."""
        rows = {row.name: row for row in self._rows_of(case)}
        copied = [rows[copy.region] for copy in self._copies_of(case, rows)]
        return copied + [row for row in rows.values() if "header-crc" in row.name]

    def _parents(self, rows: list[Row]) -> dict[str, str]:
        """Each row's part-of: the smallest other row around it, else the whole image."""
        parents = {}
        for row in rows:
            around = [
                other
                for other in rows
                if other.start <= row.start
                and row.end <= other.end
                and (other.start, other.end) != (row.start, row.end)
            ]
            smallest = min(around, key=lambda other: other.end - other.start, default=None)
            parents[row.name] = smallest.name if smallest else "flash-image"
        return parents

    def _holes(self, case: Case) -> list[tuple[int, int, str]]:
        """The ranges no map row covers: of the TP area, and of every row that has parts."""
        rows = self._rows_of(case)
        parents = self._parents(rows)
        around = [("flash-image", 0, self._tp_area())]
        around += [(row.name, row.start, row.end) for row in rows if row.name in parents.values()]
        holes = []
        for name, start, end in around:
            cursor = start
            for row in (row for row in rows if parents[row.name] == name):
                if row.start > cursor:
                    holes.append((cursor, row.start, name))
                cursor = max(cursor, row.end)
            if cursor < end:
                holes.append((cursor, end, name))
        return holes

    def _tp_view(self, case: Case) -> list[dict[str, Any]]:
        """The TP area by address: the map rows and the unused ranges between them."""
        rows, size = self._rows_of(case), self._tp_area()
        parents = self._parents(rows)
        areas = []
        kinds = self.compat.get("region-kinds", {})  # where today's files call a row otherwise
        for row in rows:
            access, constraint = ACCESS[row.rule]
            region = _region(
                row.name,
                (row.start, row.end),
                kind=kinds.get(row.name, row.kind),
                owner=row.owner,
                parent=parents[row.name],
                access=access,
                write_constraint=constraint,
            )
            areas.append((row.start, row.end, region))
        for start, end, parent in self._holes(case):
            region = _region(
                self._gap_id(start, parent), (start, end), kind="unmapped", owner="unknown",
                parent=parent, access="hidden",
            )
            areas.append((start, end, region))
        areas.sort(key=lambda area: (area[0], -area[1]))
        whole = _region("flash-image", (0, size), kind="image", owner="system", access="explicit")
        return [whole, *(region for _, _, region in areas)]

    def _full_flash_rows(self) -> list[dict[str, Any]]:
        """The DP rows only the full flash has."""
        template = self.compat["id-templates"]["full-flash-region"]
        return [
            _region(
                _fill(template, name=row.name),
                (row.start, row.end),
                kind=row.kind,
                owner=row.owner or "unknown",
                access="hidden",
            )
            for row in self.target.dp.values()
            if row.name != "tp-code" and row.only != "standard-merge"
        ]

    def _ctrlram(self, layout: Layout) -> list[dict[str, Any]]:
        case = Case(layout.fw, layout.shape)
        regions = self._tp_view(case)
        if layout.view == "full-flash":
            code = self.target.dp["dp-code"]
            span = (code.start, code.end)
            regions += self._full_flash_rows()
            regions.append(
                _region("initial-code-region", span, kind="code", owner="dp", access="hidden",
                        origin="operation")
            )
            space = self.compat.get("full-flash-dp-region-space", "flash")
            regions.append(_region("dp-region", span, space, origin="operation"))
        return regions + self._tool_run(self._run_layout(layout.ic, case))[1]

    # ------------------------------------------------------------ layouts
    def layout_records(self) -> list[dict[str, Any]]:
        return [self._layout_record(layout) for layout in self.layouts()]

    def _layout_record(self, layout: Layout) -> dict[str, Any]:
        if layout.function == "customized-merge":
            record = self._logical_output()
        elif layout.function == "standard-merge":
            record = super()._layout_record(layout)
            record["read-view"] = self._read_view_id(layout.fw)
        else:
            record = {
                "id": layout.id,
                "size": _hex(self._view_size(layout.view)),
                "banks": [],
                "regions": self._ctrlram(layout),
                "fields": self._fields(layout),
                "inputs": self._inputs(layout),
                "checks": [],
                "check-order": [],
                "integrity": self._integrity(layout),
            }
        record.pop("extents", None)
        # without the list every field of a layout is selected
        if layout.function != "customized-merge" and self.compat.get("metadata-membership", True):
            unlisted = ("version-info", self.target.needs)
            record["metadata-membership"] = [
                field["id"] for field in record["fields"] if field["id"] not in unlisted
            ]
        return record

    def _replace_fields(self, layout: Layout) -> dict[str, list[dict[str, Any]]]:
        """Where a variant has no header copy, TP SVN is read from the TP header itself."""
        found = super()._replace_fields(layout)
        rows = {row.name: row for row in self._rows_of(Case(layout.fw, layout.shape))}
        [record] = found["tp-svn"]
        if record["at"]["region"] not in rows:
            record["id"] = self.target.fields["tp-svn"].name
            record["at"]["region"] = self.reference_header_region()
        return found

    def _integrity(self, layout: Layout) -> list[dict[str, Any]]:
        if layout.function != "ctrlram-replace":
            return super()._integrity(layout)
        case = Case(layout.fw, layout.shape)
        run = self._run_name(layout.ic, case)
        return [
            self._unknown_header_crc([self._header_span()]),
            {"id": "vendor-footer", "run": self.shared["vendor-footer-run"]},
            {"id": run, "run": f"{run}-for-{self._run_layout(layout.ic, case).id}"},
        ]

    def _read_field(
        self, layout: Layout, structure: str, file: str, uses: list[str]
    ) -> dict[str, Any]:
        record = super()._read_field(layout, structure, file, uses)
        field, version = self.target.fields[structure], self.target.dp_version
        if field.address != version.address:
            return record
        # the DP version: version-info already says where it is, the loader expands the reference
        return {
            "id": record["id"],
            "required": False,
            "bindings": record["bindings"],
            "version": f"{version.layout}.single",
            "space": record["at"]["space"],
        }

    # ------------------------------------------------------------ the IC file
    def ic_file(self) -> dict[str, Any]:
        target = self.target
        version = target.dp_version
        owner, kind = version.layout.split(".")
        row = next(r for r in target.dp.values() if r.start <= version.address < r.end)
        at = {"single": {"region": row.name, "offset": _hex(version.address - row.start)}}
        return {
            "schema-version": self.shared["schema-version"],
            "ic": target.ics,
            "sizes": [_hex(size) for size in sorted({self._tp_area(), *target.sizes})],
            "topology": {"kind": target.count_kind, "min-count": target.min_count},
            "version-info": {owner: {kind: {"format": f"{kind}-version", "at": at}}},
            "layouts": self.layout_records(),
            "rules": self.rules(),
            "aliases": [
                {"previous-id": old, "current-id": new}
                for old, new in self.compat["renamed-ids"].items()
            ],
            "read-views": self.read_views(),
            "metadata-families": self.metadata_families(),
            "disclosure": self.disclosure(),
            "flash-maps": self.flash_maps(),
        }

    # ------------------------------------------------------------ rules
    def rules(self) -> list[dict[str, Any]]:
        rules = [
            *(
                self._merge_rule("standard-merge", ic, fw)
                for ic in self.target.ics
                for fw in self.merge_variants("standard-merge")
            ),
            *(
                self._case_rule(ic, case, view)
                for ic in self.target.ics
                for case in self._cases()
                for view in self._views()
            ),
            *self._customized_rules(),
        ]
        position = {layout.id: index for index, layout in enumerate(self.layouts())}
        return sorted(rules, key=lambda rule: position[rule["variants"][0]["cases"][0]["use"]])

    def _when(self, case: Case) -> list[dict[str, Any]]:
        counts = self.target.counts[case.shape]
        count: dict[str, Any] = {"fact": "ic-count"}
        if case.shape == "cascade" and self.target.open_cascade:
            count |= {"kind": "interval", "at-least": counts[0]}
        elif len(counts) == 1:
            count |= {"kind": "equals", "equals": counts[0]}
        else:
            count |= {"kind": "interval", "at-least": counts[0], "at-most": counts[-1]}
        version = self._version_fact(case.fw)
        return [count, version, {"fact": "reference-base", "kind": "present"}]

    def _plan_id(self, ic: str, case: Case) -> str:
        return _fill(self.compat["plans"]["ctrlram-replace"], layout=self._run_layout(ic, case).id)

    def _case_rule(self, ic: str, case: Case, view: str) -> dict[str, Any]:
        layout = self._variant_layout(ic, case, view).id
        integrity = self._preserved_header(
            self.statements["default"], ["reference-base"], [self._run_name(ic, case)]
        )
        plan = {
            "layout": layout,
            "plan": self._plan_id(ic, case),
            "naming-ref": self.compat["naming-refs"][ic],
            "integrity": [integrity],
        }
        return _rule(
            self._rule_id(ic, case, view),
            [ic],
            self.compat["rule-files"]["ctrlram-replace"],
            [{"when": self._when(case), "use": layout}],
            [plan],
            self._profile("ctrlram-replace", ic, case.shape, case.fw),
        )

    # ------------------------------------------------------------ views of the IC
    def _view_evidence(self, structure: str) -> list[str]:
        return self.compat["evidence"]["full-image-view-metadata"][structure]

    def _view_meaning(self, structure: str, use: str) -> dict[str, Any]:
        shown = self.compat["full-image-view"].get("targets", {}).get(structure)
        meaning = self.uses[use]
        return meaning if shown is None else meaning | {"targets": [f"field {name}" for name in shown]}

    def _number_choices(self, ic: str) -> list[str]:
        newest_first = reversed(list(self.target.variants))
        return list(dict.fromkeys(self._invocation(ic, fw) for fw in newest_first))

    def flash_maps(self) -> list[dict[str, Any]]:
        """The full flash, cascade: of the newest variant, or one map per variant where compat
        "flash-map-proof" states a sentence per variant."""
        proof = self.compat["flash-map-proof"]
        if "per-variant" not in proof:
            return [self._flash_map(list(self.target.variants)[-1], proof["base"])]
        ic = min(self.target.ics)
        maps = []
        for fw, sentence in proof["per-variant"].items():
            record = self._flash_map(fw, sentence, both_shapes=True)
            record["version-binding"] = self._rule_id(ic, Case(fw, "cascade"), "full-flash")
            record["use-declared-region-ranges"] = True
            maps.append(record)
        return maps

    def _flash_map(self, fw: str, sentence: str, both_shapes: bool = False) -> dict[str, Any]:
        """``both_shapes``: a row that only one shape of the variant has says so, and the
        single-chip ones are listed too, from the single-chip layout."""
        proof = self.compat["flash-map-proof"]
        case = Case(fw, "cascade")
        members = [
            {"ic": ic, "layout": self._variant_layout(ic, case, "full-flash").id}
            | ({"evidence": proof[ic]} if ic in proof else {})
            for ic in sorted(self.target.ics)
        ]
        only = (None, fw, "cascade")
        if both_shapes:
            only += (f"{fw}-single", f"{fw}-cascade")
        in_dp = [row for row in self.target.shown if not row.name or row.name in self.target.dp]
        in_tp = [row for row in self.target.shown if row not in in_dp and row.only in only]
        return {
            "members": members,
            "overview-source": proof["source"],
            "base-shape-evidence": sentence,
            "regions": [self._shown_area(row) for row in in_tp + in_dp],
        }

    def _shown_area(self, row: Row) -> dict[str, Any]:
        at: dict[str, Any] = {"space": "flash", "region": row.name}
        record: dict[str, Any] = {"display-name": row.label, "at": at}
        if not row.name or row.name in self.target.dp:  # in a DP row of the full flash
            area = self.target.dp.get(row.name) or next(
                r for r in self.target.dp.values() if r.start <= row.start and row.end <= r.end
            )
            at["region"] = _fill(self.compat["id-templates"]["full-flash-region"], name=area.name)
            if row.start > area.start:
                at["offset"] = _hex(row.start - area.start)
            if row.end < area.end:
                at["length"] = _hex(row.end - row.start)
        record |= self._shown_attributes(row.label)
        fw, _, shape = (row.only or "").partition("-")
        if shape == "cascade":
            record["visibility"] = "multi-chip-only"
        elif shape == "single":
            layout = self._variant_layout(min(self.target.ics), Case(fw, shape), self._views()[0])
            record["layout"] = layout.id
            record["alias"] = f"{row.name.split('-ctrlram')[0]}-single"
            record["visibility"] = "single-chip-only"
        for copy in self.target.copies:
            if copy.region == row.name and not copy.own and not copy.from_region:
                record["artifact"] = f"postbuild-{copy.source}"
        return record

    # ------------------------------------------------------------ metadata document
    def document_records(
        self, part: str = "", fw: str = "", shape: str = "cascade"
    ) -> list[dict[str, Any]]:
        """What a document region set lists: the TP area of one variant and shape, the full-flash
        tail, or Standard Merge."""
        if not part:
            return self._standard()
        return self._tp_view(Case(fw, shape)) if part == "tp" else self._full_flash_rows()

    def metadata_families(self) -> list[dict[str, Any]]:
        configuration = self.shared["metadata-document"]["configuration-provider"]
        return [
            {
                "source-path": document.path,
                "source-content-hash": self.pins["source-content-hash"][document.path],
                "metadata-provider": document.metadata,
                "disclosure-provider": document.disclosure,
                "configuration-provider": configuration,
                "document-json": self._document_text(document)
                if document.function == "ctrlram-replace"
                else self._merge_text(document),
            }
            for document in self._held()
        ]

    def _held(self) -> list[MetadataDocument]:
        """The documents this IC file holds."""
        return self.metadata

    def _merge_text(self, document: MetadataDocument) -> str:
        return document_text(document, self)

    def _topology(self, shape: str) -> dict[str, Any]:
        topology: dict[str, Any] = {"kind": shape}
        if shape == "cascade":
            counts = self.target.counts[shape]
            topology["minimumChipCount"] = counts[0]
            if not self.target.open_cascade:
                topology["maximumChipCount"] = counts[-1]
        return topology

    def _document_text(self, document: MetadataDocument) -> str:
        """The CtrlRAM Replace document: one region set per variant (and per shape where the map
        ids name it), plus the full-flash tail."""
        facts = document.facts
        ics = facts.get("members") or sorted(self.target.ics)
        by_shape = self._maps_by_shape()
        cases = self._cases(list(self.target.counts) if by_shape else ["cascade"])
        names = list(facts["region-sets"])
        own, tail = names[: len(cases)], names[len(cases) :]
        calls = [("tp", *case) for case in cases] + [("full",) for _ in tail]
        region_sets = [
            {
                "regionSetId": name,
                "addressSpaceId": "flash",
                "regions": _document_regions(self, *call),
                "evidenceRefs": facts["region-sets"][name],
            }
            for name, call in zip(names, calls, strict=True)
        ]
        base = document.folder.split("-")[0].upper()
        metadata_sets = [_metadata_set(document, base, row, self) for row in facts["metadata-sets"]]
        maps = []
        stated_evidence = facts.get("map-evidence")  # by variant; else that of the own region set
        pairs = list(zip(cases, own, strict=True))
        if order := facts.get("map-order"):  # where the maps are not in region set order
            pairs.sort(key=lambda pair: order.index(pair[0].shape))
        for case, own_set in pairs:
            topology = self._topology(case.shape) if by_shape else {"kind": "none"}
            for view in self._views():
                more = tail if view == "full-flash" else []
                applicability = {
                    "memberIds": ics,
                    "modeIds": [document.function],
                    "topologyRequirement": topology,
                    "capacityBytes": self._view_size(view),
                }
                record = {
                    "mapId": self.map_variant(document.function, ics[0], case.shape, case.fw, view),
                    "addressSpaceId": "flash",
                    "applicability": applicability,
                    "coveragePolicy": "complete-with-explicit-gaps",
                    "regionSetIds": [own_set, *more],
                    "metadataSetIds": [  # "variant.field": only that variant's maps list it
                        row[0]
                        for row in facts["metadata-sets"]
                        if _row_field(row[1])[0] in ("", case.fw)
                    ],
                    "evidenceRefs": _union(
                        stated_evidence[case.fw], *(facts["region-sets"][name] for name in more)
                    )
                    if stated_evidence
                    else _union(facts["region-sets"][own_set], facts.get("also-evidence", [])),
                }
                if self.target.tp_size and facts.get("tp-read-area", True):
                    area ={"addressSpaceId": "flash", "start": 0, "length": self.target.tp_size}
                    record["tpReadArea"] = area
                maps.append(record)
        stated = [item["evidenceRefs"] for item in region_sets + maps + metadata_sets]
        content = {
            "schemaVersion": "1.1",
            "familyId": facts["file"],
            "familyVersion": document.version,
            "members": [{"memberId": ic, "displayName": ic} for ic in ics],
            "capabilities": [],
            "regionSets": region_sets,
            "metadataSets": metadata_sets,
            "imageMaps": maps,
            "factAliases": [],
            "evidenceRefs": facts.get("evidence-order") or _union(*stated),
        }
        if facts.get("compact"):  # today's file keeps it on one line
            return json.dumps(content, separators=(",", ":"), ensure_ascii=False)
        return json.dumps(content, indent=2, ensure_ascii=False) + "\n"

    # ------------------------------------------------------------ postbuild
    def invocations(self) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
        runs = [
            (self.target.counts[case.shape][0] > 2, self._tool_run(self._run_layout(ic, case))[0])
            for ic in sorted(self.target.ics)
            for case in self._cases()
        ]
        few, many = (
            sorted((run for more, run in runs if more is wanted), key=lambda run: run["id"])
            for wanted in (False, True)
        )
        return few, many

    def _tool_run(self, layout: Layout) -> tuple[dict[str, Any], list[dict[str, Any]]]:
        case = Case(layout.fw, layout.shape)
        tool = self.compat["tool"]
        run = self._run_name(layout.ic, case)
        prefix = f"slice-invocation-{run}"
        rows = {row.name: row for row in self._rows_of(case)}
        labels = self.compat.get("may-write-labels", {})
        regions: list[dict[str, Any]] = []

        def add(name: str, span: tuple[int, int], space: str = "output-image") -> dict[str, str]:
            regions.append(_operation(name, span, space))
            return {"space": space, "region": name}

        stage = add(f"{prefix}-stage-output-image", (0, self._tp_area()))
        may_read = [add(f"{prefix}-may-read-flash-image-output-image", (0, self._tp_area()))]
        may_write = [
            add(
                f"{prefix}-may-write-{labels.get(row.name, row.name)}-output-image",
                (row.start, row.end),
            )
            for row in self._written(case)
        ]

        def block(
            command: str,
            block_id: str,
            space: str,
            source: tuple[int, int],
            destination: tuple[int, int],
        ) -> dict[str, Any]:
            word = tool.get("block-range-names", {}).get(block_id, block_id)  # in its range ids
            base = f"{prefix}-commands-{command}-blocks-{word}"
            return {
                "kind": "copy",
                "id": block_id,
                "overlap": "replace-existing",
                "from": add(f"{base}-from-{space}", source, space),
                "to": add(f"{base}-to-output-image", destination),
            }

        refs = {"family": tool["family-ref"], "mode": self.target.mode}
        if self.target.crc:
            refs["crc"] = f"crc-{self.target.mode.removeprefix('mode-')}-{self.target.crc}"
        command = self._tool_value("commands", "command", layout.ic, case)
        merge, final = f"{command}-merge-crc", f"{command}-header-crc"
        blocks: list[dict[str, Any]] = []
        header: tuple[tuple[int, int], tuple[int, int]] | None = None  # TP header and its copy
        for copy in self._copies_of(case, rows):
            row = rows[copy.region]
            span, length = (row.start, row.end), row.end - row.start
            if copy.own:
                header = (copy.own, span)
                blocks.append(block(merge, "header-copy", "output-image", *header))
                continue
            block_ids = tool.get("block-ids", {})
            block_id = block_ids.get(copy.region) or copy.region.split("-ctrlram")[0]
            if copy.from_region:
                start = rows[copy.from_region].start
                blocks.append(
                    block(merge, block_id, "output-image", (start, start + length), span)
                )
            else:
                source = (copy.offset, copy.offset + length)
                blocks.append(block(merge, block_id, f"postbuild-{copy.source}", source, span))
        commands = [{"id": merge, "blocks": blocks, "parameter-refs": refs}]
        if header is not None:  # copied again after the header CRC step
            commands.append(
                {
                    "id": final,
                    "parameter-refs": dict(refs),
                    "blocks": [block(final, "header-copy-final", "output-image", *header)],
                }
            )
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

    # ------------------------------------------------------------ rules file
    def rule_documents(self) -> dict[str, dict[str, Any]]:
        rule = self.compat["rule-files"]["ctrlram-replace"]
        document = {
            "schema-version": self.shared["schema-version"],
            "ic-refs": sorted(self.target.ics),
            "rule": rule,
            "naming": self._naming("ctrlram-replace"),
            "plans": self._case_plans(),
            "contracts": self._case_contracts(),
            "default-contract": self.compat["rule-contracts"]["ctrlram-replace"]["default"],
        }
        return {f"rules/{rule}.yaml": document}

    def _case_plans(self) -> list[dict[str, Any]]:
        plans = []
        for ic in sorted(self.target.ics):
            for case in self._cases():
                rows = {row.name: row for row in self._rows_of(case)}
                copied = {copy.region for copy in self._copies_of(case, rows)}
                mapping = {
                    "input": "ctrlram-source",
                    "root": "flash-image",
                    "allowed-regions": [  # an area this shape does not copy cannot be replaced
                        name for name, row in rows.items() if row.rule == "replace" and name in copied
                    ],
                    "overlap": "reject",
                    "length-policy": "exact",
                    "on-protected": "enforce",
                }
                step = {
                    "kind": "integrity",
                    "id": f"postbuild-{self._step_word(case.shape)}",
                    "run": f"{self._run_name(ic, case)}-for-{self._run_layout(ic, case).id}",
                }
                plans.append(self._ctrlram_plan(self._plan_id(ic, case), [mapping], [], [step]))
        return plans

    def _case_contracts(self) -> list[dict[str, Any]]:
        stated = self.compat["rule-contracts"]["ctrlram-replace"]
        owners = {
            self._profile("ctrlram-replace", ic, case.shape, case.fw): (ic, case)
            for shape in self.target.counts
            for ic in self.target.ics
            for case in self._cases([shape])
        }
        ids = list(dict.fromkeys([stated["base"], *owners]))
        full = {}
        for name in ids:
            ic, case = owners[name]
            proof = self.compat.get("truncation-evidence")
            if isinstance(proof, dict):  # by shape
                proof = proof.get(case.shape)
            parts = self._contract_inputs(
                "ctrlram-replace", proof or self.evidence("ctrlram-replace", ic, case)[0]
            )
            access, views = self._case_access(case)
            full[name] = parts | {"access": access, "views": views}
        base = full[stated["base"]]
        return [
            {"id": stated["base"], **base},
            *(
                {
                    "id": name,
                    "extends": stated["base"],
                    **{k: full[name][k] for k in CONTRACT_PARTS if full[name][k] != base[k]},
                }
                for name in ids[1:]
            ),
        ]

    def _case_access(
        self, case: Case
    ) -> tuple[list[dict[str, str]], list[dict[str, str]]]:
        rows = self._written(case)
        # a shown row the user cannot replace states why, and has no view
        shown = [row for row in self._rows_of(case) if row.rule in ("read", "read-tool")]
        access = [
            {
                "region": row.name,
                "access": "explicit-range" if row.rule == "replace" else ACCESS[row.rule][0],
                "reason": self._reason(row, case),
            }
            for row in rows + shown
        ]
        renamed = {**self.compat["renamed-ids"], **self.compat.get("view-ids", {})}
        views = [{"id": "processor-image", "space": "output-image", "region": "flash-image"}]
        for row in rows:
            view = f"{row.name}-output"
            views.append(
                {"id": renamed.get(view, view), "space": "output-image", "region": row.name}
            )
        return access, views

    def _reason(self, row: Row, case: Case) -> str:
        """The sentence shown when an edit of this area is refused."""
        texts = self.compat["texts"]["refusal"]
        if row.name in texts:
            return texts[row.name]
        if row.rule == "replace":
            sentence = texts.get("ctrlram") or self.shared["refusal-text"]["ctrlram"]
            return _fill(sentence, len=_hex(row.end - row.start), label=row.label)
        return texts["header-crc" if "header-crc" in row.name else row.name]

    # ------------------------------------------------------------ route catalog
    def route_documents(self) -> dict[str, dict[str, Any]]:
        """One catalog file per IC and part; compat "route-parts" names the functions whose routes
        today's files hold in another part."""
        parts = self.compat.get("route-parts", {})
        result: dict[str, dict[str, Any]] = {}
        for ic in self.target.ics:
            routes = [("standard-merge", self._merge_route("standard-merge", ic))]
            if self.target.customized:
                routes.append(("customized-merge", self._customized_route(ic)))
            for case in self._cases():
                for view in self._views():
                    routes.append(("ctrlram-replace", self._case_route(ic, case, view)))
            for function, route in routes:
                path = f"catalog/routes-{ic.lower()}-{parts.get(function, 'part1')}.yaml"
                empty = {"schema-version": self.shared["schema-version"], "routes": []}
                result.setdefault(path, empty)["routes"].append(route)
        return result

    def _candidate_blockers(self, cases: list[Case]) -> list[dict[str, Any]]:
        """compat "candidate-blockers": what keeps an unproven family from support. Its "{notes}"
        is the note of every case the profile covers."""
        stated = self.compat.get("candidate-blockers")
        if not stated:
            return []
        notes = " ".join(stated["notes"][case.fw][case.shape] for case in cases)
        return [
            {
                "blocker-id": blocker,
                "kind": kind,
                "reason": _fill(reason, notes=notes),
                "evidence-refs": stated["evidence-refs"],
            }
            for blocker, kind, reason in stated["rows"]
        ]

    def _merge_blockers(self) -> list[dict[str, Any]]:
        return self._candidate_blockers(self._cases())

    def _case_route(self, ic: str, case: Case, view: str) -> dict[str, Any]:
        shape = case.shape
        profile = self._profile_record(
            self._profile("ctrlram-replace", ic, shape, case.fw),
            self.target.versions[shape],
            "ctrlram-replace",
            ic,
            [],
        )
        profile["evidence-refs"] = self.evidence("ctrlram-replace", ic, case)
        profile["promotion"]["blockers"] += self._candidate_blockers([case])
        profile["ic-number-input-mode"] = f"{shape}-selector"
        texts = self.compat["texts"]
        sentences = self.shared["report-text"] | texts.get("report-text", {})
        words = texts["report-words"].get(case.fw, {})
        profile["static-trace"] = {
            "operations": [
                {
                    "operation-id": f"postbuild-{self._step_word(shape)}",
                    "sequence": LAST_SEQUENCE,
                    "reason": _fill(sentences[f"postbuild-{shape}"], **words),
                }
            ],
            "validations": [],
        }
        layout = self._variant_layout(ic, case, view).id
        counts = self.target.counts[shape]
        facts = {
            "reference-base": "present",
            "ctrlram-source": "present",
            "ic-count": counts[0],
            "reference-base.length": self._view_size(view),
            f"fields.{self.target.needs}": self.target.variants[case.fw]["from"],
        }
        selection = self._selection(
            self._rule_id(ic, case, view),
            layout,
            self.compat["rule-files"]["ctrlram-replace"],
            self._plan_id(ic, case),
            facts,
        )
        open_ended = shape == "cascade" and self.target.open_cascade
        count_variant = f"{counts[0]}-plus-ic" if open_ended else self._count_variant(shape)
        return self._route(
            ic,
            "ctrlram-replace",
            self.compat.get("count-variants", {}).get(shape, count_variant),
            self.map_variant("ctrlram-replace", ic, shape, case.fw, view),
            [profile],
            [selection],
            publication=self._publication(ic, "ctrlram"),
        )
