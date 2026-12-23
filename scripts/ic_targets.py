"""Read the compact IC target files and expand their memory map and postbuild (N-70).

The build still reads profiles/ic-files. tests/scripts/test_ic_targets.py proves that what
this module generates equals the current expanded files.
"""

from __future__ import annotations

import json
import re
from pathlib import Path
from typing import Any, Iterator, NamedTuple, NoReturn


ROOT = Path(__file__).resolve().parents[1] / "profiles/ic-targets"

# ---------------------------------------------------------------- reader
# A small YAML subset: block mappings and lists, [ ] and { } that may span lines, comments,
# quoted strings, decimal and 0x numbers, "~" for null. Anything else is text.
QUOTED = re.compile(r'"(?:[^"\\]|\\.)*"')
KEY = re.compile(r'([^\s:"\[\]{}]+):(?:\s+(.*))?$')
BARE = re.compile(r"[^,\[\]{}]+?(?=\s*(?:[,\[\]{}]|:(?:\s|$)|$))")
NUMBER = re.compile(r"0x[0-9A-Fa-f]+|0|[1-9][0-9]*")


def _without_comment(line: str) -> str:
    quoted = False
    for index, char in enumerate(line):
        if char == '"' and (index == 0 or line[index - 1] != "\\"):
            quoted = not quoted
        elif char == "#" and not quoted and (index == 0 or line[index - 1] in " \t"):
            return line[:index].rstrip()
    return line.rstrip()


def _open_brackets(text: str) -> int:
    bare = QUOTED.sub('""', text)
    return bare.count("[") + bare.count("{") - bare.count("]") - bare.count("}")


class _Reader:
    def __init__(self, text: str, name: str):
        self.name = name
        self.lines: list[tuple[int, int, str]] = []  # line number, indent, content
        depth = 0
        for number, line in enumerate(text.splitlines(), 1):
            content = _without_comment(line)
            if not content:
                continue
            if depth > 0:
                first, indent, head = self.lines[-1]
                self.lines[-1] = first, indent, f"{head} {content.strip()}"
            else:
                indent = len(content) - len(content.lstrip(" "))
                self.lines.append((number, indent, content.strip()))
            depth += _open_brackets(content)
        if depth or not self.lines:
            self.fail(self.lines[-1][0] if self.lines else 1, "unclosed bracket or empty file")

    def fail(self, line: int, message: str) -> NoReturn:
        raise ValueError(f"{self.name}:{line}: {message}")

    def document(self) -> Any:
        value, end = self.block(0, self.lines[0][1])
        if end != len(self.lines):
            self.fail(self.lines[end][0], "unexpected indentation")
        return value

    def block(self, index: int, indent: int) -> tuple[Any, int]:
        is_list = self.lines[index][2].startswith("- ")
        result: Any = [] if is_list else {}
        while index < len(self.lines) and self.lines[index][1] == indent:
            number, _, content = self.lines[index]
            index += 1
            if is_list:
                if not content.startswith("- "):
                    self.fail(number, "expected a list item")
                result.append(self.value(content[2:].strip(), number))
                continue
            match = KEY.match(content)
            if match is None or match[1] in result:
                self.fail(number, "expected a new 'key: value'")
            key, tail = match[1], match[2]
            if tail:
                result[key] = self.value(tail, number)
            elif index == len(self.lines) or self.lines[index][1] <= indent:
                self.fail(number, "missing value")
            elif self.lines[index][2][0] in "[{":
                result[key] = self.value(self.lines[index][2], self.lines[index][0])
                index += 1
            else:
                result[key], index = self.block(index, self.lines[index][1])
        return result, index

    def value(self, text: str, line: int) -> Any:
        if not text.startswith(("[", "{", '"')):
            return self.scalar(text)
        value, end = self.flow(text, 0, line)
        if text[end:].strip():
            self.fail(line, "text after the value")
        return value

    def scalar(self, text: str) -> Any:
        if NUMBER.fullmatch(text):
            return int(text, 0)
        return {"~": None, "true": True, "false": False}.get(text, text)

    def flow(self, text: str, at: int, line: int) -> tuple[Any, int]:
        def skip(position: int) -> int:
            while position < len(text) and text[position] == " ":
                position += 1
            return position

        at = skip(at)
        if text[at : at + 1] in ("[", "{"):
            close = "]" if text[at] == "[" else "}"
            items: Any = [] if close == "]" else {}
            at = skip(at + 1)
            while text[at : at + 1] != close:
                value, at = self.flow(text, at, line)
                if close == "]":
                    items.append(value)
                else:
                    at = skip(at)
                    if text[at : at + 1] != ":" or value in items:
                        self.fail(line, "expected a new 'key: value' inside { }")
                    items[value], at = self.flow(text, at + 1, line)
                at = skip(at)
                if text[at : at + 1] == ",":
                    at = skip(at + 1)
                elif text[at : at + 1] != close:
                    self.fail(line, f"expected ',' or '{close}'")
            return items, at + 1
        match = QUOTED.match(text, at)
        if match:
            return json.loads(match[0]), match.end()
        match = BARE.match(text, at)
        if match is None:
            self.fail(line, "expected a value")
        return self.scalar(match[0].strip()), match.end()


def parse(text: str, name: str = "<target>") -> Any:
    return _Reader(text, name).document()


def read(path: Path) -> Any:
    return parse(path.read_text(encoding="utf-8"), path.name)


# ---------------------------------------------------------------- layouts
# CtrlRAM Replace column of the map: (access, write constraint)
ACCESS = {
    "replace": ("explicit", None),
    "tool": ("hidden", "explicit-range"),
    None: ("hidden", None),
}


class Row(NamedTuple):
    name: str
    start: int
    end: int
    kind: str | None = None
    owner: str | None = None
    rule: str | None = None
    label: str | None = None
    only: str | None = None


class Layout(NamedTuple):
    id: str
    ic: str
    function: str
    shape: str = ""
    fw: str = ""
    ic_count: int = 1


def _fill(template: str, **values: object) -> str:
    for key, value in values.items():
        template = template.replace("{" + key + "}", str(value))
    return template


def _region(
    region_id: str,
    span: tuple[int, int] | None,
    space: str = "flash",
    *,
    kind: str | None = None,
    owner: str | None = None,
    parent: str | None = None,
    access: str | None = None,
    origin: str = "map",
    write_constraint: str | None = None,
    range_from: str | None = None,
    align: int | None = None,
) -> dict[str, Any]:
    start, end = (None, None) if span is None else (f"0x{span[0]:X}", f"0x{span[1]:X}")
    facts = {
        "id": region_id,
        "space": space,
        "start": start,
        "end": end,
        "kind": kind,
        "owner": owner,
        "parent": parent,
        "access": access,
        "origin": origin,
        "write-constraint": write_constraint,
        "range-from": range_from,
        "align": align,
    }
    return {key: value for key, value in facts.items() if value is not None}


def _operation(
    name: str, span: tuple[int, int], space: str = "output-image", row: Row | None = None
) -> dict[str, Any]:
    """A range one step reads or writes. With a row it also carries that row's CtrlRAM facts."""
    if row is None:
        return _region(name, span, space, origin="operation")
    return _region(
        name,
        span,
        space,
        origin="operation",
        kind=row.kind,
        owner=row.owner,
        access=ACCESS[row.rule][0],
    )


def _rows(rows: list[list[Any]]) -> list[Row]:
    return [Row(*row) for row in rows if row[0] is not None]  # "~" only names part of a row


class Family:
    def __init__(self, target: dict[str, Any], compat: dict[str, Any]):
        self.target = target
        self.compat = compat
        self.bank = int(target["flash"][0].removesuffix("K")) * 1024
        self.dp = {row.name: row for row in _rows(target["map"]["dp"]["standard"])}
        self.tp_start = self.dp["tp-code"].start
        low, high = target["ctrlram-replace"]["cascade"]["ic-count"].split("..")
        self.cascade_counts = range(int(low), int(high) + 1)

    @classmethod
    def load(cls, name: str, root: Path = ROOT) -> Family:
        return cls(read(root / f"{name}.target.yaml"), read(root / f"{name}.compat.yaml"))

    def layouts(self) -> Iterator[Layout]:
        templates = self.compat["id-templates"]["layout"]
        for ic in self.target["ics"]:
            low = ic.lower()
            yield Layout(_fill(templates["standard-merge"], ic=low), ic, "standard-merge")
            yield Layout(_fill(templates["ab-merge"], ic=low), ic, "ab-merge")
            for count in (1, 2):
                name = _fill(templates["ab-replace"].replace("{1|2}", str(count)), ic=low)
                yield Layout(name, ic, "ab-replace", ic_count=count)
            template = templates.get(f"ctrlram-{ic}", templates["ctrlram"])
            for shape, counts in (("single", [1]), ("cascade", self.cascade_counts)):
                fw = self.target["per-ic"][ic][shape]
                for count in counts:
                    suffix = f"-ic-count{count}" if shape == "cascade" else ""
                    name = _fill(
                        template.replace("[-ic-count{n}]", suffix), fw=fw, shape=shape, ic=low
                    )
                    yield Layout(name, ic, "ctrlram-replace", shape, fw, count)

    def regions(self, layout: Layout) -> list[dict[str, Any]]:
        if layout.function == "ctrlram-replace":
            return self._ctrlram(layout)
        if layout.function == "standard-merge":
            return self._standard()
        regions = self._ab_view(physical=False)
        return regions + self._ab_steps() if layout.function == "ab-merge" else regions

    def physical_maps(self) -> list[dict[str, Any]]:
        """The base IC and its aliases each name their own AB map; the other members share it."""
        base = self.target["ics"][0]
        template = self.compat["id-templates"]["layout"]["ab-merge"]
        owners = [
            ic
            for ic in self.target["ics"]
            if ic == base or self.target["per-ic"][ic].get("alias-of") == base
        ]
        return sorted(
            (
                {"id": _fill(template, ic=ic.lower()), "regions": self._ab_view(physical=True)}
                for ic in owners
            ),
            key=lambda entry: entry["id"],
        )

    # ------------------------------------------------------------ views
    def _whole_image(self) -> dict[str, Any]:
        return _region(
            "flash-image", (0, self.bank), kind="image", owner="system", access="explicit"
        )

    def _standard(self) -> list[dict[str, Any]]:
        regions = [self._whole_image()]
        for row in self.dp.values():
            around = [
                other
                for other in self.dp.values()
                if other.start <= row.start
                and row.end <= other.end
                and (other.start, other.end) != (row.start, row.end)
            ]
            parent = min(around, key=lambda other: other.end - other.start).name if around else None
            regions.append(
                _region(
                    row.name,
                    (row.start, row.end),
                    kind=row.kind,
                    owner=row.owner or "unknown",
                    parent=parent or "flash-image",
                    access="hidden" if row.kind == "unmapped" else "whole",
                )
            )
        code = self.dp["dp-code"]
        regions.append(
            _region(
                "initial-code-region",
                (code.start, code.end),
                kind="code",
                owner="dp",
                access="whole",
                origin="operation",
            )
        )
        regions.append(_operation("dp-region", (code.start, code.end), "dp-input"))
        steps = {
            source: self.dp[where] for _, source, where in self.target["standard-merge"]["steps"]
        }
        for source in self.target["standard-merge"]["warn-if-uniform"]:
            space = f"{source}-input"
            regions.append(
                _operation(
                    f"slice-pre-check-non-uniform-{space}-from-{space}",
                    (steps[source].start, steps[source].end),
                    space,
                )
            )
        for source, row in steps.items():
            regions.append(
                _operation(
                    f"slice-steps-copy-{source}-from-{source}-input",
                    (row.start, row.end),
                    f"{source}-input",
                )
            )
            regions.append(
                _operation(f"slice-steps-copy-{source}-to-output-image", (row.start, row.end))
            )
        return regions

    def _ab_view(self, *, physical: bool) -> list[dict[str, Any]]:
        """AB view of a layout, or the physical map, whose rows sit inside their own bank."""
        align = 1 if physical else None
        version = next(field for field in self.target["fields"] if field[0] == "dp-version")
        regions = [
            _region(
                "ab-image",
                (0, 2 * self.bank),
                kind="image",
                owner="system",
                access="explicit",
                align=align,
            )
        ]
        for letter, base in (("a", 0), ("b", self.bank)):
            regions.append(
                _region(
                    f"{letter}-bank",
                    (base, base + self.bank),
                    kind="image",
                    owner="system",
                    parent="ab-image",
                    access="explicit",
                    align=align,
                )
            )
            for row in _rows(self.target["map"]["dp"]["ab"]):
                command = row.kind == "command"
                # the DP version row takes its address from version-info, not from the map
                versioned = command and (row.start, row.end) == (
                    version[1],
                    version[1] + version[2],
                )
                span = None if versioned else (base + row.start, base + row.end)
                regions.append(
                    _region(
                        row.name.replace("X", letter),
                        span,
                        kind=row.kind,
                        owner=row.owner,
                        parent=f"{letter}-bank" if physical else "ab-image",
                        access="explicit"
                        if command
                        else "whole"
                        if row.owner == "tp"
                        else "hidden",
                        range_from=f"{version[3]}.{letter}" if versioned else None,
                        align=align,
                    )
                )
        return regions

    def _ab_steps(self) -> list[dict[str, Any]]:
        regions: list[dict[str, Any]] = []
        relocated: set[str] = set()
        for operation, source, where, *_ in self.target["ab-merge"]["steps"]:
            short = source.replace("-", "")
            if operation == "relocate":
                relocated.add(source)
                for part, pointer in zip(self.compat["relocation-parts"], where, strict=True):
                    address = self.tp_start + int(pointer.removeprefix("tp+"), 16)
                    for side in ("from", "to"):
                        regions.append(
                            _operation(
                                f"slice-steps-relocate-{short}-{part}-{side}-{source}-work",
                                (address, address + 4),
                                f"{source}-work",
                            )
                        )
                continue
            space = f"{source}-work" if source in relocated else f"{source}-input"
            name = "dp-ab-image" if source == "dp-ab" else short
            if where == "ab-image":
                copied = written = (0, 2 * self.bank)
            else:  # bank-a.tp or bank-b.tp
                base = 0 if where == "bank-a.tp" else self.bank
                copied = (self.tp_start, self.bank)
                written = (base + self.tp_start, base + self.bank)
            regions.append(_operation(f"slice-steps-copy-{name}-from-{space}", copied, space))
            regions.append(_operation(f"slice-steps-copy-{name}-to-output-image", written))
        return regions

    # ------------------------------------------------------------ CtrlRAM view
    def _tp_rows(self, shape: str) -> list[Row]:
        rows = _rows(self.target["map"]["tp"])
        return sorted((row for row in rows if row.only in (None, shape)), key=lambda row: row.start)

    def _unused(self, layout: Layout, rows: list[Row]) -> list[tuple[str, int, int]]:
        """Holes of the CtrlRAM view. The compat file names them; "@" marks a split point."""
        gap_ids = self.compat["gap-ids"]
        names = gap_ids.get(f"{layout.shape}-{layout.ic}", gap_ids[layout.shape])
        holes, cursor = [(0, self.tp_start)], self.tp_start
        for row in rows:
            if row.start > cursor:
                holes.append((cursor, row.start))
            cursor = max(cursor, row.end)
        if cursor < self.bank:
            holes.append((cursor, self.bank))
        for name in names:
            if "@" in name:
                point = int(name.split("@")[1], 16)
                holes = [
                    piece
                    for start, end in holes
                    for piece in (
                        [(start, point), (point, end)] if start < point < end else [(start, end)]
                    )
                ]
        if len(names) != len(holes):
            raise ValueError(f"{layout.id}: {len(holes)} unused ranges but {len(names)} gap ids")
        return [(name.split("@")[0], start, end) for name, (start, end) in zip(names, holes)]

    def _ctrlram(self, layout: Layout) -> list[dict[str, Any]]:
        rows = self._tp_rows(layout.shape)

        def parent(start: int) -> str:
            return "tp-region" if start >= self.tp_start else "flash-image"

        regions = [
            self._whole_image(),
            _region(
                "tp-region",
                (self.tp_start, self.bank),
                kind="image",
                owner="tp",
                parent="flash-image",
                access="hidden",
                write_constraint="explicit-range",
            ),
        ]
        for row in rows:
            access, constraint = ACCESS[row.rule]
            regions.append(
                _region(
                    row.name,
                    (row.start, row.end),
                    kind=row.kind,
                    owner=row.owner,
                    parent=parent(row.start),
                    access=access,
                    write_constraint=constraint,
                )
            )
        for name, start, end in self._unused(layout, rows):
            regions.append(
                _region(
                    name,
                    (start, end),
                    kind="unmapped",
                    owner="unknown",
                    parent=parent(start),
                    access="hidden",
                )
            )
        code = self.dp["dp-code"]
        regions.append(
            _region(
                "initial-code-region",
                (code.start, code.end),
                kind="code",
                owner="dp",
                access="hidden",
                origin="operation",
            )
        )
        regions.append(_region("dp-region", (code.start, code.end), origin="operation"))
        return regions + self._tool_run(layout)[1]

    # ------------------------------------------------------------ postbuild
    def invocations(self) -> list[dict[str, Any]]:
        """Tool runs in the order of today's file: up to two chips first, then by id."""
        runs = [
            (layout.ic_count > 2, self._tool_run(layout)[0])
            for layout in self.layouts()
            if layout.function == "ctrlram-replace"
        ]
        return [run for _, run in sorted(runs, key=lambda item: (item[0], item[1]["id"]))]

    def _tool_run(self, layout: Layout) -> tuple[dict[str, Any], list[dict[str, Any]]]:
        """One Legacy Combiner run and the operation regions it names."""
        tool = self.compat["tool"]
        postbuild = self.target["postbuild"]
        ic = layout.ic.lower()
        cascade = layout.shape == "cascade"
        run = _fill(tool["run"], ic=ic, fw=layout.fw, shape=layout.shape)
        run_id = f"{run}-for-{layout.id}"
        prefix = f"slice-invocation-{run}"
        rows = {row.name: row for row in self._tp_rows(layout.shape)}
        stride = postbuild["diff-slots"]["stride"]
        used = postbuild["diff-slots"]["used"]
        slots = range(layout.ic_count - 1) if cascade else range(0)
        regions: list[dict[str, Any]] = []

        def add(
            name: str, span: tuple[int, int], space: str = "output-image", row: Row | None = None
        ) -> dict[str, str]:
            regions.append(_operation(name, span, space, row))
            return {"space": space, "region": name}

        def whole(row: Row) -> tuple[int, int]:
            return row.start, row.end

        stage = add(f"{prefix}-stage-output-image", (0, self.bank))
        may_read = [add(f"{prefix}-may-read-flash-image-output-image", (0, self.bank))]

        may_write: list[dict[str, str]] = []

        def writes(label: str, span: tuple[int, int]) -> None:
            may_write.append(add(f"{prefix}-may-write-{label}-output-image", span))

        # header CRC words, then the copy targets, then the backup or the DiffDLM slots
        for row in rows.values():
            if row.name.startswith("header-dlm-crc"):
                writes(f"header-dlm-crc-index{row.start:x}-index{row.end:x}", whole(row))
            elif row.name.startswith("header-crc"):
                writes(f"header-crc-index{row.start:x}", whole(row))
        targets = {target for source, target in postbuild["copy"] if source != "diffdlm"}
        for row in rows.values():
            if row.name in targets:
                writes(row.name, whole(row))
        if "fw-config-backup" in rows:
            writes("fw-config-backup", whole(rows["fw-config-backup"]))
        for slot in slots:
            start = rows["diff-ctrlram"].start + slot * stride
            writes(
                f"diff-ctrlram-offset{slot * stride}bytes-length{used}bytes", (start, start + used)
            )

        def block(
            command: str,
            block_id: str,
            label: str,
            space: str,
            source: tuple[int, int],
            target: tuple[int, int],
        ) -> dict[str, Any]:
            base = f"{prefix}-commands-{command}-blocks-{label}"
            names = f"{base}-from-{space}", f"{base}-to-output-image"
            facts = None
            if cascade and block_id == "nf":
                names = tool["cascade-nf-source"], _fill(tool["cascade-nf-target"], id=run_id)
                facts = rows["nf-ctrlram"]
            return {
                "kind": "copy",
                "id": block_id,
                "overlap": "replace-existing",
                "from": add(names[0], source, space),
                "to": add(names[1], target, row=facts),
            }

        mode, crc = postbuild["mode"]
        refs = {
            "family": tool["family-ref"],
            "mode": mode,
            "crc": f"crc-{mode.removeprefix('mode-')}-{crc}",
        }
        merge = f"{ic}-{layout.shape}-merge-crc"
        final = f"{ic}-{layout.shape}-header-crc"
        blocks: list[dict[str, Any]] = []
        header: list[tuple[int, int]] = []  # TP header and its copy
        for source, target in postbuild["copy"]:
            if source == "diffdlm":
                for slot in slots:
                    offset = slot * stride
                    start = rows[target].start + offset
                    blocks.append(
                        block(
                            merge,
                            f"diff-write-{slot}",
                            f"diff-write-index{slot}",
                            "postbuild-diffdlm",
                            (offset, offset + used),
                            (start, start + used),
                        )
                    )
            elif source.startswith("tp+"):
                low, high = (
                    self.tp_start + int(part, 16) for part in source.removeprefix("tp+").split("..")
                )
                header = [(low, high), whole(rows[target])]
                blocks.append(block(merge, "header-copy", "header-copy", "output-image", *header))
            else:
                length = rows[target].end - rows[target].start
                name = source.removesuffix("-ctrlram")
                blocks.append(
                    block(
                        merge, name, name, f"postbuild-{source}", (0, length), whole(rows[target])
                    )
                )
        commands = [
            {"id": merge, "blocks": blocks, "parameter-refs": refs},
            {
                "id": final,
                "parameter-refs": dict(refs),
                "blocks": [
                    block(final, "header-copy-final", "header-copy-final", "output-image", *header)
                ],
            },
        ]
        result = {
            "id": run_id,
            "kind": "legacy-combiner-v1",
            "tool": "legacy-combiner",
            "invocation": _fill(tool["invocation"], ic=ic),
            "stage": stage,
            "may-read": may_read,
            "may-write": may_write,
            "pre": [],
            "commands": commands,
            "artifacts": [],
        }
        if cascade:
            placed, backup_regions = self._backup(layout, prefix, rows["diff-ctrlram"])
            result["placed-write"] = placed
            regions += backup_regions
        return result, regions

    def _backup(
        self, layout: Layout, prefix: str, diff: Row
    ) -> tuple[dict[str, Any], list[dict[str, Any]]]:
        """Where the tool may leave the FWConfig backup of a cascade."""
        fields = {field[0]: field for field in self.target["fields"]}
        _, _, length, marker = fields.get(f"fwconfig-{layout.ic}", fields["fwconfig"])
        postbuild = self.target["postbuild"]
        starts = postbuild["fwconfig-backup-at"]
        regions: list[dict[str, Any]] = []

        def add(name: str, span: tuple[int, int]) -> dict[str, str]:
            regions.append(_operation(f"{prefix}-placed-write-{name}-output-image", span))
            return {"space": "output-image", "region": regions[-1]["id"]}

        expected = [
            {
                "ic-count": count,
                "at": add(f"expected-backup-ic-count{count}", (start, start + length)),
            }
            for count, start in zip(self.cascade_counts, starts, strict=True)
        ]
        first = max(
            starts[0], diff.start + (layout.ic_count - 1) * postbuild["diff-slots"]["stride"]
        )
        within = add("within", (first, starts[-1] + length))
        return {
            "marker": marker,
            "expected-start": expected,
            "within": within,
            "length": f"0x{length:X}",
            "on-mismatch": self.compat["tool"]["backup-on-mismatch"],
        }, regions
