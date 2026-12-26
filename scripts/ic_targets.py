"""Read the compact IC target files and expand them into one family's IC files (N-70).

Generated: the IC file, its tool runs, rules, route catalogs, projection definitions and the
metadata family documents the IC file embeds.
The build takes these documents from here (eng/ic-tree/build_receipt.py). They exist only in the
built tree; profiles/ic-targets is the one place to change them.
"""

from __future__ import annotations

import json
import re
from collections import Counter
from copy import copy as shallow_copy
from functools import lru_cache
from pathlib import Path
from typing import Any, Iterable, Iterator, NamedTuple, NoReturn, Sequence

from scripts.ic_files import GROUP_REFS, YamlDocument, expand_sources, node_from
from scripts.ic_metadata_documents import MetadataDocument, document_text


REPOSITORY = Path(__file__).resolve().parents[1]
ROOT = REPOSITORY / "profiles/ic-targets"
# the one authored file the build adds to; every other built document has no authored copy
TOOL_FILE = "tools/legacy-combiner.yaml"
# structure definitions stay hand-written; the generator only reads the ids they declare
DEFINITIONS = REPOSITORY / "profiles/ic-files/definitions"

# ---------------------------------------------------------------- reader
# A small YAML subset: block mappings and lists, [ ] and { } that may span lines, comments,
# quoted strings, decimal and 0x numbers, "~" for null, true/false, yes/no. Anything else is text.
QUOTED = re.compile(r'"(?:[^"\\]|\\.)*"')
KEY = re.compile(r'([^\s:"\[\]{}]+):(?:\s+(.*))?$')
BARE = re.compile(r"[^,\[\]{}]+?(?=\s*(?:[,\[\]{}]|:(?:\s|$)|$))")
NUMBER = re.compile(r"0x[0-9A-Fa-f]+|0|[1-9][0-9]*")
WORDS = {"~": None, "true": True, "false": False, "yes": True, "no": False}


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
        return WORDS.get(text, text)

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


@lru_cache(maxsize=None)
def _definition(path: Path, raw: bytes) -> YamlDocument:
    """One parse per content. ``root.plain()`` gives each caller its own copy."""
    return YamlDocument(path, raw)


# ---------------------------------------------------------------- shapes of the input files
# Only this section knows the column order of a row and the keys of a target section. When the
# format changes, change it here; the generator below reads the records.


class Row(NamedTuple):
    """map: [name, start, end, kind, owner, CtrlRAM Replace, shown name, only-in]

    only-in: a shape, a firmware variant, or "standard-merge" / "full-flash" for a DP row that
    only that view has."""

    name: str  # "" (written "~"): no region of its own, only a shown name
    start: int
    end: int
    kind: str | None = None
    owner: str | None = None
    rule: str | None = None
    label: str | None = None
    only: str | None = None


class Chip(NamedTuple):
    """per-ic: {single, cascade, alias-of, standard-merge-skips}"""

    fw: dict[str, str]  # shape -> CtrlRAM Replace firmware branch
    alias_of: str | None
    skips: list[str]


# where an AB Merge copy writes -> the bank it lands in ("" is the whole AB image)
AB_DESTINATIONS = {"ab-image": "", "bank-a.tp": "a", "bank-b.tp": "b", "ldc-windows": ""}


class Step(NamedTuple):
    """steps: [copy, file, where] or, in ab-merge only, [relocate, file, [pointers], +shift]"""

    operation: str
    source: str
    where: str = ""
    pointers: tuple[int, ...] = ()  # relocate: the bank address of each pointer
    shift: int = 0  # relocate: added to each pointer, the distance from bank A to bank B

    @property
    def name(self) -> str:
        """The step part of operation and region ids."""
        whole = self.where == "ab-image"
        return f"{self.source}-image" if whole else self.source.replace("-", "")


class Copy(NamedTuple):
    """postbuild copy: [file, region]. The file "tp+low..high" is a part of the TP itself;
    "file+offset" copies from that offset of the file."""

    source: str
    region: str
    own: tuple[int, int] | None = None  # that part, as bank addresses
    only: str | None = None  # "cascade": only the runs of that shape copy it
    from_region: str = ""  # "region <name>": the first bytes of that region, not a file
    offset: int = 0  # "file+offset": where the copy starts in the file


class Field(NamedTuple):
    """fields: [name, where, length, layout]. "where" takes one of six forms."""

    name: str
    length: int  # 0 (written "~"): the whole region
    layout: str
    tp_offset: int = 0  # "tp+0x100"
    address: int = 0  # 0x0401A
    region: str = ""  # a region of the map
    marker: tuple[str, int] = ("", 0)  # "marker <bytes> minus <back>": bytes, offset to start
    by_count: dict[int, int] | None = None  # "{1: 0x4320A, 2: 0x4420A}": address by TP IC count
    by_ab_map: bool = False  # "ab-dp-version": the DP version place of the AB map of that count
    search: tuple[int, ...] = ()  # "marker <bytes> at <address> minus <back>": where it must be


def _map(rows: list[list[Any]]) -> list[Row]:
    return [Row(row[0] or "", *row[1:]) for row in rows]


def _shapes(flow: dict[str, Any]) -> tuple[dict[str, range], bool]:
    """The IC counts of each shape a flow states, and whether one of them has no upper end."""
    counts, open_ended = {}, False
    for shape, entry in flow.items():
        if isinstance(entry, dict) and "ic-count" in entry:
            low, dots, high = str(entry["ic-count"]).partition("..")
            counts[shape] = range(int(low), int(high or low) + 1)
            open_ended |= bool(dots) and not high  # "2..": one layout for every count
    return counts, open_ended


class Target:
    """<family>.target.yaml."""

    def __init__(self, data: dict[str, Any]):
        self.ics: list[str] = data["ics"]
        # per-ic states the one firmware branch each shape takes; a family with "variants" lets the
        # reference's version pick the branch instead
        self.variants: dict[str, dict[str, str]] = data.get("variants", {})
        self.chips = {
            ic: Chip(
                {shape: entry[shape] for shape in ("single", "cascade") if shape in entry},
                entry.get("alias-of"),
                entry.get("standard-merge-skips", []),
            )
            for ic in self.ics
            for entry in [data.get("per-ic", {}).get(ic, {})]
        }
        self.sizes = [int(size.removesuffix("K")) * 1024 for size in data["flash"]]
        self.bank, self.image = self.sizes[0], self.sizes[-1]  # one bank, the whole AB flash
        # the TP work image CtrlRAM Replace also takes without the DP part; 0: none
        self.tp_size = int(str(data.get("tp-size", "0K")).removesuffix("K")) * 1024
        self.count_kind: str = data["ic-count"]["kind"]
        self.min_count: int = data["ic-count"]["min"]
        self.max_count: int = data["ic-count"].get("max", 0)  # 0: none stated

        standard_view, ab_view = data["map"]["dp"]["standard"], data["map"]["dp"].get("ab", [])
        self.dp = {row.name: row for row in _map(standard_view) if row.name}
        self.dp_ab = [row for row in _map(ab_view) if row.name]
        # an AB map of its own for the larger flash, where a family has one
        self.dp_ab_cascade = [
            row for row in _map(data["map"]["dp"].get("ab-cascade", [])) if row.name
        ]
        self.windows: list[list[Any]] = data["map"].get("ldc", [])  # [name, start, end, TP ICs]
        tp_view = data["map"].get("tp", [])  # a family without CtrlRAM Replace states none
        self.tp = [row for row in _map(tp_view) if row.name]
        self.shown = [row for row in _map(standard_view + tp_view) if row.label]
        self.tp_start = self.dp["tp-code"].start

        standard, ab = data["standard-merge"], data.get("ab-merge")
        custom = data.get("customized-merge")  # an IC may have none
        self.customized = custom is not None
        merges = {"standard-merge": standard} | ({"ab-merge": ab} if ab else {})
        self.merge_inputs: dict[str, dict[str, bool]] = {  # file -> required
            function: {name: need == "required" for name, need in flow["inputs"].items()}
            for function, flow in merges.items()
        }
        self.standard_steps = [
            self._step(row, [*self.dp, "dp-container"]) for row in standard["steps"]
        ]
        first = self.standard_steps[0]  # "dp-container": that file is the whole flash
        self.container = first.source if first.where == "dp-container" else ""
        self.warn_if_uniform: list[str] = standard["warn-if-uniform"]
        self.ab_steps: list[Step] = []
        flow = ab or {}
        combine = flow.get("combine", {})  # a Legacy Combiner run after the copies
        self.combine_mode: list[str] = combine.get("mode", [])
        self.taken_back = {
            word: self._tp(at) for word, at in combine.get("take-back-from-b", {}).items()
        }
        # as ctrlram-replace: "needs" names the field that picks a variant, and shapes state the
        # IC counts; here each shape has an AB map of its own, of its own flash size.
        # "accepts" is the one-line form for values that all build the same way
        needs, values = next(iter(flow.get("accepts", {}).items()), (flow.get("needs", ""), []))
        self.ab_needs: str = needs
        self.ab_variants: dict[str, dict[str, str]] = flow.get(
            "variants", {value: {"equals": value} for value in values}
        )
        self.ab_counts, self.open_ab = _shapes(flow)
        self.ab_entries = {shape: flow[shape] for shape in self.ab_counts}
        self.ab_flash = {
            shape: int(entry["flash"].removesuffix("K")) * 1024
            for shape, entry in self.ab_entries.items()
        }
        self.ab_shape = ""  # set on the view of one shape
        if ab:
            self.ab_steps = [self._step(row, AB_DESTINATIONS, relocates=True) for row in ab["steps"]]
            self.fully_symmetric: bool = ab["fully-symmetric"]
            export = ab.get("also-export-a-code-only")  # absent: this IC cannot export it
            if export and export != [0, self.bank]:
                raise ValueError("also-export-a-code-only must be bank A")
            self.a_code_only_fill: str = ab["a-code-only-fills"] if export else ""

        replace = data.get("ctrlram-replace") or {}  # a family may have no CtrlRAM Replace
        self.counts, self.open_cascade = _shapes(replace)
        self.needs, self.needs_version = replace.get("needs", " >= ").split(" >= ")
        self.ab_banks: list[str] = []  # empty: the family states no AB Replace
        if on_ab := replace.get("on-ab-image"):
            self.ab_banks = on_ab["banks"]
            self.on_ab_version: str = on_ab["version"]
            self.rebase_in_bank_b = self._rebased(on_ab.get("rebase-in-bank-b"))

        flows: dict[str, Any] = merges | ({"customized-merge": custom} if custom else {})
        self.status: dict[str, str] = {name: flow["status"] for name, flow in flows.items()}
        if replace:
            self.status["ctrlram-replace"] = replace["status"]
        # by workflow; CtrlRAM Replace has one profile version per shape
        self.versions: dict[str, str] = {name: flow["profile"] for name, flow in flows.items()}
        self.versions |= {shape: replace[shape]["profile"] for shape in self.counts}
        self.blocked_by: dict[str, list[str]] = {
            name: flow.get("blocked-by", []) for name, flow in flows.items()
        }
        self.names: dict[str, Any] = data.get("output-name", {})

        postbuild = data.get("postbuild", {})
        mode = postbuild.get("mode", [])
        self.mode, self.crc = [*mode, "", ""][:2]  # the CRC word is not always stated
        self.copies = [self._copy(row) for row in postbuild.get("copy", [])]
        if slots := postbuild.get("diff-slots"):  # without it DIFF is one file of fixed size
            self.stride: int = slots["stride"]  # one slot after another in flash
            self.file_stride: int = slots.get("file-stride", self.stride)  # ... and in the file
            self.used: int = slots["used"]
            if slots["count"] != "ic-count - 1":
                raise ValueError("diff-slots count: only 'ic-count - 1' is generated")
        self.backup_at: list[int] = postbuild.get("fwconfig-backup-at", [])  # else the tool places it
        self.fields = {row[0]: self._field(row) for row in data["fields"]}
        self.dp_version = self.fields.get("dp-version")  # None: no DP version location
        self.tp_header = self.fields.get("tp-flash-header")  # None: no TP header is stated

    def header_copy(self, address: int) -> str:
        """The first region that copies the TP part holding ``address``."""
        return next(c.region for c in self.copies if c.own and c.own[0] <= address < c.own[1])

    def envelope(self, ic: str) -> Field:
        """The FWConfig backup envelope of one IC."""
        return self.fields.get(f"fwconfig-{ic}", self.fields["fwconfig"])

    def _tp(self, text: str) -> int:
        """ "tp+0x164" as an address in the bank."""
        if not text.startswith("tp+"):
            raise ValueError(f"expected tp+offset: {text}")
        return self.tp_start + int(text.removeprefix("tp+"), 16)

    def _step(self, row: list[Any], destinations: Iterable[str], relocates: bool = False) -> Step:
        match row:
            case ["copy", source, "ldc-windows" as where]:
                return Step("windows", source, where)  # the parts of the file "map.ldc" states
            case ["copy", source, where] if where in destinations:
                return Step("copy", source, where)
            case ["replace", source, where] if where in destinations and not relocates:
                return Step("replace", source, where)
            case ["relocate", source, list(pointers), str(shift)] if relocates:
                if shift != "+bank" and (
                    not shift.startswith("+") or int(shift[1:], 16) != self.bank
                ):
                    raise ValueError(f"relocate must shift by one bank, +{_hex(self.bank)}: {row}")
                addresses = tuple(self._tp(pointer) for pointer in pointers)
                return Step("relocate", source, pointers=addresses, shift=self.bank)
        raise ValueError(f"unknown step: {row}")

    def _rebased(self, stated: list[str] | None) -> list[int]:
        """The pointers AB Replace rebases are those AB Merge relocates. Stating them again is
        optional, and then they must agree."""
        moved = [step.pointers for step in self.ab_steps if step.operation == "relocate"]
        if len(moved) != 1:
            raise ValueError("ab-merge needs exactly one relocate step")
        if stated is not None and tuple(self._tp(pointer) for pointer in stated) != moved[0]:
            raise ValueError("on-ab-image.rebase-in-bank-b differs from the ab-merge relocate step")
        return list(moved[0])

    def _copy(self, row: list[Any]) -> Copy:
        if row == ["gen-crc"]:  # a CRC step between the copies
            return Copy("gen-crc", "")
        source, region, *only = row
        if isinstance(region, int):  # an address: the map row that starts there
            region = next(item.name for item in self.tp if item.start == region)
        if source.startswith("region "):
            name = source.removeprefix("region ")
            return Copy(name, region, only=only[0] if only else None, from_region=name)
        if not source.startswith("tp+"):
            source, _, offset = source.partition("+")
            return Copy(source, region, only=only[0] if only else None, offset=int(offset or "0", 16))
        low, high = source.removeprefix("tp+").split("..")
        return Copy(source, region, (self._tp(f"tp+{low}"), self._tp(f"tp+{high}")))

    def _field(self, row: list[Any]) -> Field:
        name, where, length, layout = row
        field = Field(name, length or 0, layout)
        if isinstance(where, dict):
            return field._replace(by_count=where)
        if isinstance(where, int):
            return field._replace(address=where)
        if where == "ab-dp-version":
            return field._replace(by_ab_map=True)
        if where == "map":  # the maps say where, one row each
            return field
        if where.startswith("tp+"):
            return field._replace(tp_offset=self._tp(where) - self.tp_start)
        if where.startswith("marker "):
            _, data, *rest = where.split()
            if rest[:1] == ["at"]:
                found = int(rest[1], 16)
                field = field._replace(search=(found, found + len(data) // 2))
                rest = rest[2:]
            if len(rest) != 2 or rest[0] != "minus":
                raise ValueError(f"{name}: expected 'marker <bytes> [at <address>] minus <back>'")
            return field._replace(marker=(data, -int(rest[1], 16)))
        return field._replace(region=where)


class InputRule(NamedTuple):
    """shared inputs: [input, class, required, how long it must be, when too long]"""

    name: str
    kind: str
    required: bool
    length: str
    too_long: str


class Read(NamedTuple):
    """compat reads: [function, files, structure, uses]; files and uses are space separated."""

    function: str
    files: list[str]
    structure: str
    uses: list[str]

    @classmethod
    def of(cls, row: list[str]) -> Read:
        function, files, structure, uses = row
        return cls(function, files.split(), structure, uses.split())


class Shown(NamedTuple):
    """compat shown-name-attributes: [shown name, alias, kind, visibility, tags]"""

    name: str
    alias: str | None = None
    kind: str | None = None
    visibility: str | None = None
    tags: list[str] | None = None


# ---------------------------------------------------------------- records
# CtrlRAM Replace column of the map: (access, write constraint)
ACCESS = {
    "replace": ("explicit", None),
    "tool": ("hidden", "explicit-range"),
    "open": ("explicit", None),  # holds other rows
    "read": ("read-only", None),
    "read-tool": ("read-only", "explicit-range"),
    None: ("hidden", None),
}
# the input classes CtrlRAM Replace takes; every other input is a file of one of the merges
REPLACE_CLASSES = ("reference-image", "ctrlram-replacement")
TOO_LONG = {"warn": "coverage-warning", "reject": "reject", "truncate": "truncate-warning"}
AB_FUNCTIONS = ("ab-merge", "ab-replace")
# the rules/*.yaml files of a family -> the compat "contracts" keys their rules use
RULE_CONTRACTS = {
    "ab-merge": ("ab-merge",),
    "ab-replace": ("ab-replace",),
    "ctrlram-replace": ("ctrlram-single", "ctrlram-cascade"),
}
CONTRACT_PARTS = ("inputs", "bindings", "groups", "access", "views")
# shared "how long it must be" -> the length rule of a contract input
LENGTH_RULES = {
    "covers the TP area": "source-view-coverage",
    "covers ldc-code": "source-view-coverage",
    "exactly flash size": "exact-resolved-map-capacity",
    "exactly the map size": "exact-resolved-map-capacity",
    "at least 1 byte": "bounded",
}
# (takes many files, required) -> cardinality
CARDINALITY = {
    (False, True): "exactly-one",
    (False, False): "zero-or-one",
    (True, True): "one-or-more",
}
LAST_SEQUENCE = 2**31 - 1  # the postbuild operation is traced after every other one
NOT_MERGED = ("unmapped", "customer-information")  # DP rows Standard Merge puts no file into


class Layout(NamedTuple):
    id: str
    ic: str
    function: str
    shape: str = ""
    fw: str = ""
    ic_count: int = 1
    view: str = ""  # a CtrlRAM Replace layout: "tp-work" or "full-flash", where a family has both
    banks: str = ""  # an AB Replace layout: its bank choices, where they need two layouts


def _fill(template: str, **values: object) -> str:
    for key, value in values.items():
        template = template.replace("{" + key + "}", str(value))
    return template


def _hex(value: int) -> str:
    return f"0x{value:X}"


def _span(space: str, start: int, end: int) -> dict[str, str]:
    return {"space": space, "start": _hex(start), "end": _hex(end)}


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
    start, end = (None, None) if span is None else (_hex(span[0]), _hex(span[1]))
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


def _route_id(ic: str, workflow: str, count_variant: str, map_variant: str) -> str:
    parts = (ic.lower(), workflow, count_variant, map_variant)
    return "route" + "".join(f"-{len(part)}-{part}" for part in parts)


def _present(fact: str) -> dict[str, str]:
    return {"fact": fact, "kind": "present"}


def _once(items: Iterable[dict[str, Any]]) -> list[dict[str, Any]]:
    """The records of several families in one document: each id once, and then they agree."""
    found: dict[str, dict[str, Any]] = {}
    for item in items:
        if found.setdefault(item["id"], item) != item:
            raise ValueError(f"families disagree on {item['id']}")
    return list(found.values())


def _rule(
    rule_id: str,
    ics: list[str],
    rule: str,
    cases: list[dict[str, Any]],
    plans: list[dict[str, Any]],
    contract: str | None,
) -> dict[str, Any]:
    record = {
        "id": rule_id,
        "ic-refs": ics,
        "rule": rule,
        "variants": [{"id": "layout", "cases": cases}],
        "plan-bindings": plans,
    }
    return record if contract is None else record | {"contract": contract}


def _filled(value: Any, family: str) -> Any:
    """A shared default with {family} replaced; the other placeholders are filled where used."""
    if isinstance(value, str):
        return _fill(value, family=family)
    if isinstance(value, dict):
        return {key: _filled(item, family) for key, item in value.items()}
    return [_filled(item, family) for item in value] if isinstance(value, list) else value


def _with_defaults(defaults: Any, stated: Any, key: str = "") -> Any:
    """A family's compat value over the shared one. Mappings merge, the rows of ``reads`` and
    ``shown-name-attributes`` come after the shared rows, any other value replaces."""
    if isinstance(defaults, dict) and isinstance(stated, dict):
        merged = defaults | stated
        for name in defaults.keys() & stated.keys():
            merged[name] = _with_defaults(defaults[name], stated[name], name)
        return merged
    return defaults + stated if key in ("reads", "shown-name-attributes") else stated


def _expand_evidence(compat: dict[str, Any], ics: list[str]) -> None:
    """compat "evidence" may state the parts instead of the lists: a list is ``before``, the ids of
    its cases, then ``after``. A metadata document names a case, ``shared`` or ``every-case``."""
    parts = compat.get("evidence", {})
    if "case" not in parts:
        return

    def around(own: list[str]) -> list[str]:
        return [*parts["before"], *own, *parts["after"]]

    named = {"shared": around([]), "every-case": around(list(parts["case"].values()))}
    named |= {name: around([own]) for name, own in parts["case"].items()}
    by_variant: dict[str, dict[str, list[str]]] = {}
    for name in parts["case"]:
        fw, shape = name.split(".")
        by_variant.setdefault(fw, {})[shape] = named[name]
    compat["evidence"] = {
        "standard-merge": {ic: named["every-case"] for ic in ics},
        "ctrlram-replace": by_variant,
        "full-image-view": named["shared"],
    } | {key: value for key, value in parts.items() if key not in ("before", "after", "case")}
    for document in compat["metadata-documents"].values():
        sets = document["region-sets"].items()
        document["region-sets"] = {k: named[v] if isinstance(v, str) else v for k, v in sets}
        for key in ("map-evidence", "evidence-order"):
            if isinstance(document.get(key), str):
                document[key] = named[document[key]]


# facts a target file may state itself, read together with the compat values of the same name
TARGET_FACTS = ("standard-merge-variants", "locked-names", "shown-name-attributes")


class Block(NamedTuple):
    """One copy a tool command makes; ``word``, ``names`` and ``facts`` only name its ranges."""

    id: str
    space: str  # what it reads
    source: tuple[int, int]
    destination: tuple[int, int]  # in output-image
    word: str = ""  # in its range ids; the id unless stated
    names: tuple[str, str] | None = None  # both range ids, stated whole
    facts: Row | None = None  # what the written range is


class Family:
    def __init__(
        self,
        target: dict[str, Any],
        compat: dict[str, Any],
        shared: dict[str, Any],
        shared_compat: dict[str, Any],
        definitions: dict[str, Any],
        pins: dict[str, Any],
    ):
        self.target = Target(target)
        stated = {key: target[key] for key in TARGET_FACTS if key in target}
        self.compat = compat = _with_defaults(compat, stated)
        _expand_evidence(compat, self.target.ics)
        self.shared = shared
        self.read_evidence = shared_compat["evidence"]
        self.definitions = definitions
        self.pins = pins
        self.metadata = [MetadataDocument(*item) for item in compat["metadata-documents"].items()]
        self.input_rules = [InputRule(*row) for row in shared["inputs"]]
        self.reads = [Read.of(row) for row in compat["reads"]]
        self.uses = shared["reads"]["use"]
        self.structures = shared["reads"]["structures"]
        self.uses = _with_defaults(self.uses, compat.get("uses", {}))
        self.structures = _with_defaults(self.structures, compat.get("structures", {}))
        self.statements = shared["header-crc-statement"] | compat.get("header-crc-statement", {})
        self.logical_output = shared["logical-output"]
        # sibling families already read; shared with them, so one generation reads each one once
        self.siblings: dict[str, Family] = {}

    def evidence(self, workflow: str, ic: str, shape: str = "") -> list[str]:
        """Customized Merge states one list for every IC; CtrlRAM Replace may state one by shape."""
        stated = self.compat["evidence"][workflow]
        refs = stated if isinstance(stated, list) else stated[ic]
        return refs[shape] if shape and isinstance(refs, dict) else refs

    @classmethod
    def load(  # every family, and every sibling it asks for, reads the same definition files
        cls, name: str, root: Path = ROOT, definitions: Path = DEFINITIONS, **options: Any
    ) -> Family:
        documents = [
            _definition(path, path.read_bytes()).root.plain()
            for path in sorted(definitions.glob("*.yaml"))
        ]
        shared_compat = read(root / "shared.compat.yaml")
        stated = read(root / f"{name}.compat.yaml")
        compat = _with_defaults(_filled(shared_compat["defaults"], name), stated)
        family = cls(
            _with_shared_ctrlram(read(root / f"{name}.target.yaml"), root),
            compat,
            read(root / "shared.target.yaml"),
            shared_compat,
            {document["definition"]: document for document in documents},
            read(root / "pins" / f"{name}.yaml"),
            **options,
        )
        family.name, family.loaded_from = name, (root, definitions)
        return family

    def _sibling(self, name: str) -> Family:
        """Another family of the same target folder, for what its documents and facts share."""
        if name not in self.siblings:
            self.siblings[name] = load_family(name, *self.loaded_from)
            self.siblings[name].siblings = self.siblings
        return self.siblings[name]

    def member(self, ic: str) -> Family:
        """The family that states an IC a shared document lists."""
        return self if ic in self.target.ics else self._sibling(ic.lower())

    def _documents_owner(self) -> Family:
        """Whose family documents the merges and read views name: compat "documents-of"."""
        other = self.compat.get("documents-of")
        return self._sibling(other) if other else self

    def ic_file(self) -> dict[str, Any]:
        """Every section of the IC file that is generated. A family leaves out what it has not."""
        target = self.target
        topology = {"kind": target.count_kind, "min-count": target.min_count}
        record = {
            "schema-version": self.shared["schema-version"],
            "ic": target.ics,
            "sizes": [_hex(size) for size in sorted({*target.sizes, target.tp_size or target.bank})],
            "topology": topology | ({"max-count": target.max_count} if target.max_count else {}),
            "version-info": self._version_places(),
            "layouts": self.layout_records(),
            "rules": self.rules(),
            "binding-integrity": self.binding_integrity(),
            "aliases": [
                {"previous-id": old, "current-id": new}
                for old, new in self.compat.get("renamed-ids", {}).items()
            ],
            "read-views": self.read_views(),
            "metadata-families": self.metadata_families(),
            "physical-maps": self.physical_maps(),
            "disclosure": self.disclosure(),
            "region-containment": self.compat.get("region-containment"),
            "flash-maps": self.flash_maps(),
        }
        if written := self.compat.get("disclosure-postbuild"):
            record["disclosure-postbuild"] = {
                "source-content-hash": self.pins["source-content-hash"]["disclosure-postbuild"],
                "document-json": self._written(written),
            }
        return {key: value for key, value in record.items() if value not in (None, [])}

    def _version_places(self) -> dict[str, Any] | None:
        version = self.target.dp_version
        if version is None:
            return None
        owner, kind = version.layout.split(".")
        if not version.address:  # "map": the version row of each AB map, by flash size
            views = [self.ab_shape(shape) for shape in self.target.ab_counts] or [self]
            at = {
                _hex(view.target.image): {
                    letter: _hex(
                        next(
                            start
                            for _, start, _, row in view._bank_rows(letter, base)
                            if row.kind == "command"
                        )
                    )
                    for letter, base in (("a", 0), ("b", view.target.bank))
                }
                for view in views
            }
            if not self.target.ab_counts:  # one AB map: not by flash size
                at = at[_hex(self.target.image)]
        else:
            at = {"a": _hex(version.address), "b": _hex(self.target.bank + version.address)}
        return {owner: {kind: {"format": f"{kind}-version", "at": at}}}

    # ------------------------------------------------------------ ids
    def _layout(
        self, function: str, ic: str, shape: str = "", count: int = 1, fw: str = "", view: str = "",
        banks: str = "",
    ) -> Layout:
        templates = self.compat["id-templates"]["layout"]
        if function == "ctrlram-replace":
            fw = self.target.chips[ic].fw[shape]
            view = view or self._views()[0]
            if view:
                template = self.compat["id-templates"]["ctrlram-layout"][view]
            else:
                template = templates.get(f"ctrlram-{ic}", templates["ctrlram"])
            suffix = f"-ic-count{count}" if shape == "cascade" else ""
            template = template.replace("[-ic-count{n}]", suffix)
            name = _fill(template, fw=fw, shape=shape, ic=ic.lower())
            return Layout(name, ic, function, shape, fw, count, view)
        values = {"ic": ic.lower(), "1|2": count, "variant": self._suffix(fw), "banks": banks}
        name = _fill(templates[function], **values)
        return Layout(name, ic, function, fw=fw, ic_count=count, banks=banks)

    # ------------------------------------------------------------ CtrlRAM Replace views
    def _views(self) -> tuple[str, ...]:
        """With a TP work size, CtrlRAM Replace works on that image and on the full flash. The
        first view is the one Legacy Combiner runs on; the others reuse its runs."""
        return ("tp-work", "full-flash") if self.target.tp_size else ("",)

    def _flash_size(self) -> int:
        """The full flash a CtrlRAM Replace works on."""
        return self.target.bank

    def _view_size(self, view: str) -> int:
        work = self.target.tp_size or self.target.bank
        return work if view == "tp-work" else self._flash_size()

    # ------------------------------------------------------------ Standard Merge per variant
    def _standard_variants(self) -> dict[str, str]:
        """compat "standard-merge-variants": the firmware variants today's files state Standard
        Merge for one by one, and what each one's ids add. Most state it once."""
        return self.compat.get("standard-merge-variants") or {"": ""}

    def _suffix(self, fw: str = "") -> str:
        """What a variant adds to the Standard Merge ids; without one, the first variant's."""
        variants = self._standard_variants()
        return variants[fw] if fw in variants else next(iter(variants.values()))

    def _sized(self, fw: str) -> Family:
        """The family as the Standard Merge of one flash size sees it. A variant that is not a
        flash size is a firmware branch and changes no size."""
        if not re.fullmatch(r"\d+k", fw):
            return self
        size = int(fw.removesuffix("k")) * 1024
        renames = self.compat.get("row-names", {}).get(fw, {})
        view, target = shallow_copy(self), shallow_copy(self.target)
        view.target, target.bank = target, size
        dp = (r._replace(name=renames.get(r.name, r.name)) for r in self.target.dp.values())
        # a row may belong to one flash size only, stated like "256k" in its last column
        dp = (r for r in dp if not str(r.only).endswith("k") or r.only == fw)
        target.dp = {row.name: row for row in dp if row.end <= size}
        here = (*target.dp, "dp-container", "ldc-windows")
        target.standard_steps = [s for s in self.target.standard_steps if s.where in here]
        used = {step.source for step in target.standard_steps}
        target.warn_if_uniform = [x for x in self.target.warn_if_uniform if x in used]
        return view

    def _sources(self, fw: str) -> set[str]:
        return {step.source for step in self._sized(fw).target.standard_steps}

    def sized_bank(self, fw: str) -> int:
        return self._sized(fw).target.bank

    def region_name(self, row: str) -> str:
        """compat "region-as": the id, kind and owner today's files give a map row."""
        return self.compat.get("region-as", {}).get(row, [row])[0]

    def merge_variants(self, function: str) -> list[str]:
        if function == "standard-merge":
            return list(self._standard_variants())
        return list(self.target.ab_variants) or [""]

    def ab_shape(self, shape: str) -> Family:
        """The family as the AB map of one shape sees it: that flash size with a bank of half of
        it, that IC count, and the ids today's files give that map (compat "ab-shapes")."""
        view, target = shallow_copy(self), shallow_copy(self.target)
        view.target, target.ab_shape, target.image = target, shape, self.target.ab_flash[shape]
        stated = self.target.ab_entries[shape]  # a shape may state its own support status
        if "profile" in stated:
            target.versions = self.target.versions | {"ab-merge": stated["profile"]}
        if "blocked-by" in stated:
            target.blocked_by = self.target.blocked_by | {"ab-merge": stated["blocked-by"]}
        target.bank, target.min_count = target.image // 2, self.target.ab_counts[shape][0]
        if shape == "cascade" and self.target.dp_ab_cascade:
            target.dp_ab = self.target.dp_ab_cascade
        target.ab_steps = [
            s._replace(shift=target.bank) if s.shift else s for s in self.target.ab_steps
        ]
        view.compat = _with_defaults(self.compat, self.compat.get("ab-shapes", {}).get(shape, {}))
        return view

    def _route_map(self, function: str, ic: str) -> str:
        """The map-variant of a merge's one route."""
        if self.merge_variants(function) == [""]:
            return self.map_variant(function, ic)
        template = self.compat["id-templates"]["map-variant"][f"{function}-route"]
        return _fill(template, ic=ic.lower())

    def _variant_facts(self, fw: str) -> list[dict[str, Any]]:
        """What picks one variant's Standard Merge rule: a firmware branch by its version, a
        flash size by whether it takes each optional file."""
        if not fw:
            return []
        if fw in self.target.variants:
            return [self._version_fact(fw)]
        if fw in self.target.ab_variants:
            stated = self.target.ab_variants[fw]["equals"]
            return [{"fact": f"fields.{self.target.ab_needs}", "kind": "equals", "equals": stated}]
        return [
            {"fact": f"{name}-input", "kind": "present" if name in self._sources(fw) else "absent"}
            for name, need in self.target.merge_inputs["standard-merge"].items()
            # only a file that some flash size does not take tells the sizes apart
            if not need and any(name not in self._sources(v) for v in self._standard_variants())
        ]

    def _version_fact(self, fw: str) -> dict[str, Any]:
        limits = self.target.variants[fw]
        fact = {"fact": f"fields.{self.target.needs}", "kind": "interval"}
        fact["at-least"] = limits["from"]
        return fact | ({"below": limits["below"]} if "below" in limits else {})

    def reference_header_region(self) -> str:
        """The region of a CtrlRAM Replace reference image the TP header's fields are read from."""
        return "tp-code"

    # ------------------------------------------------------------ list order
    # The loader hashes lists in their order (CompiledComposition.IcIdentityFingerprint.cs), so
    # today's order is reproduced. layouts() and _order_by_sharing() hold those rules; rules,
    # plans and naming follow the layouts.
    def layouts(self) -> Iterator[Layout]:
        """Every layout, in the order the IC file lists them."""
        counts, ics = self.target.counts, sorted(self.target.ics)
        # 1. what came from a source profile: by source folder, then profile
        first = [
            view._layout(function, ic, fw=fw)
            for function in self.target.merge_inputs
            for view in self._merge_views(function)
            for ic in ics  # a variant picked by a field has no layout of its own
            for fw in (self.merge_variants(function) if function == "standard-merge" else [""])
        ] + [
            self._layout("ctrlram-replace", ic, shape, counts[shape][0], view=view)
            for ic in ics
            for shape in counts
            for view in self._views()
        ]
        yield from sorted(first, key=self._source_profile)
        # 2. AB Replace, by bank choice, one layout per shape: the base IC's single chip, then by IC
        cases = [(ic, shape) for ic in ics for shape in counts if self.target.ab_banks]
        cases.sort(key=lambda case: case != (self.target.ics[0], "single"))
        for banks, _ in self._bank_layouts():
            for ic, shape in cases:
                count = counts[shape][0]
                yield self._replace_view(count)._layout("ab-replace", ic, count=count, banks=banks)
        # 3. CtrlRAM Replace for the other IC counts, by IC and count
        for ic in ics:
            for shape in counts:
                for count in counts[shape][1:]:
                    for view in self._views():
                        yield self._layout("ctrlram-replace", ic, shape, count, view=view)
        # 4. Customized Merge
        yield from self._customized_layouts()

    def _merge_views(self, function: str) -> list[Family]:
        """The family as the layouts of one merge see it: AB Merge once for each AB shape."""
        shapes = self.target.ab_counts if function == "ab-merge" else ()
        return [self.ab_shape(shape) for shape in shapes] or [self]

    def _seen_by(self, layout: Layout) -> Family:
        if layout.function == "ab-merge":
            for view in self._merge_views("ab-merge"):
                if view._layout("ab-merge", layout.ic).id == layout.id:
                    return view
        if layout.function == "ab-replace":
            return self._replace_view(layout.ic_count)
        return self._sized(layout.fw)

    # ------------------------------------------------------------ AB Replace
    def _replace_view(self, count: int) -> Family:
        """The family as AB Replace of one IC Count sees it: the AB map of that shape."""
        if not self.target.ab_counts:
            return self
        return self.ab_shape(next(s for s, counts in self.target.counts.items() if count in counts))

    def _bank_layouts(self) -> list[tuple[str, list[str]]]:
        """(layout suffix, bank choices) of AB Replace. Where AB Merge ends with a Legacy
        Combiner run, bank B needs that run too, so bank A alone has a layout of its own."""
        banks = self.target.ab_banks
        if not self.target.combine_mode:
            return [("", banks)]
        groups = [[b for b in banks if b != "a"], [b for b in banks if b == "a"]]
        return [("banks-" + "-and-".join(sorted(group)), group) for group in groups if group]

    def _choice_layouts(self, ic: str, shape: str) -> list[tuple[str, str, str]]:
        """(bank choice, layout id, suffix) of each case today's files tell apart: the default
        choice first. With one layout for every choice there is one case."""
        count = self.target.counts[shape][0]
        view = self._replace_view(count)
        default = self.shared["ab-banks"]["default"]
        groups = view._bank_layouts()
        choices = sorted(self.target.ab_banks, key=lambda bank: bank != default)
        found = []
        for choice in choices if len(groups) > 1 else [default]:
            banks = next(suffix for suffix, group in groups if choice in group)
            layout = view._layout("ab-replace", ic, count=count, banks=banks).id
            found.append((choice, layout, banks))
        return found

    def _finalizer(self, ic: str) -> dict[str, str]:
        """The Legacy Combiner run of AB Merge, which AB Replace runs again for bank B."""
        run = self.compat["combine"]["run"]
        return {"id": run, "run": f"{run}-for-{self._layout('ab-merge', self._map_owner(ic)).id}"}

    def _blank_combiner_work(self) -> dict[str, Any]:
        blank = {"kind": "blank", "fill": "0x0", "length": {"extent": "ab-combiner-work-length"}}
        return {"kind": "initialize", "to": "ab-combiner-work", "initial": blank}

    def _customized_layouts(self) -> list[Layout]:
        if not self.target.customized:
            return []
        return [Layout(self.logical_output["layout"], "", "customized-merge")]

    def _source_profile(self, layout: Layout) -> tuple[str, str]:
        """(source folder, profile) a layout came from. An alias's CtrlRAM Replace profile is in
        its base IC's folder."""
        ending = f"-{layout.function}"
        if layout.function == "ctrlram-replace":
            owner = self.target.chips[layout.ic].alias_of or layout.ic
            ending = f"{owner.lower()}{ending}-candidate"
        return (
            self._metadata_folder(ending),
            self._profile(layout.function, layout.ic, layout.shape),
        )

    def _metadata_folder(self, ending: str) -> str:
        documents = (*self.metadata, *self._documents_owner().metadata)
        folders = (document.path.split("/")[0] for document in documents)
        endings = (ending, f"{ending}-candidate")
        return next(folder for folder in folders if folder.endswith(endings))

    def _order_by_sharing(self, records: list[dict[str, Any]], group: str) -> None:
        """Order one list of every layout: what only that layout holds, then the NF bytes a
        cascade keeps, then from the most to the least widely shared. Ties keep the order the
        records were made in."""
        keys = [[json.dumps(item, sort_keys=True) for item in record[group]] for record in records]
        held = Counter(key for layout in keys for key in layout)
        nf_source = self.compat["tool"].get("cascade-nf-source")
        for record, layout in zip(records, keys):
            order = sorted(
                zip(record[group], layout),
                key=lambda pair: (held[pair[1]] > 1, pair[0]["id"] != nf_source, -held[pair[1]]),
            )
            record[group] = [item for item, _ in order]

    def _merge_profile_id(self, function: str, ic: str) -> str:
        suffix = self.compat["alias-suffix"] if self.target.chips[ic].alias_of else ""
        return _fill(self.compat["id-templates"]["profile"][function], ic=ic.lower()) + suffix

    def _profile(self, function: str, ic: str, shape: str = "") -> str:
        if not shape:
            return self._merge_profile_id(function, ic)
        template, fw = self.compat["id-templates"]["profile"]["ctrlram"], self.target.chips[ic].fw[shape]
        return _fill(template, ic=ic.lower(), fw=fw, shape=shape)

    def map_variant(
        self, function: str, ic: str, shape: str = "", fw: str = "", view: str = ""
    ) -> str:
        templates = self.compat["id-templates"]["map-variant"]
        if not shape:
            return _fill(templates[function], ic=ic.lower(), variant=self._suffix(fw))
        view = view or self._views()[0]
        template = templates[view] if view else templates.get(f"ctrlram-{ic}", templates["ctrlram"])
        return _fill(template, ic=ic.lower(), fw=self.target.chips[ic].fw[shape], shape=shape)

    def _ctrlram_rule_id(self, ic: str, shape: str, view: str = "") -> str:
        return (
            f"{self._profile('ctrlram-replace', ic, shape)}@"
            f"{self.map_variant('ctrlram-replace', ic, shape, view=view)}"
        )

    def _run(self, ic: str, shape: str) -> str:
        fw = self.target.chips[ic].fw[shape]
        return _fill(self.compat["tool"]["run"], ic=ic.lower(), fw=fw, shape=shape)

    def _map_owner(self, ic: str) -> str:
        """The base IC and its aliases each name their own AB map; the others share the base's."""
        base = self.target.ics[0]
        return ic if self.target.chips[ic].alias_of == base else base

    # ------------------------------------------------------------ layouts
    def layout_records(self) -> list[dict[str, Any]]:
        """Every layout with its lists in place, as the loader holds it after its includes."""
        records = [self._seen_by(layout)._layout_record(layout) for layout in self.layouts()]
        for group in ("regions", "inputs"):
            self._order_by_sharing(records, group)
        return records

    def _layout_record(self, layout: Layout) -> dict[str, Any]:
        if layout.function == "customized-merge":
            return self._logical_output()
        ab = layout.function in AB_FUNCTIONS
        record: dict[str, Any] = {
            "id": layout.id,
            "size": _hex(
                self._view_size(layout.view) if layout.view
                else self.target.image if ab else self.target.bank
            ),
            "banks": self._banks() if ab else [],
            "regions": self.regions(layout),
            "fields": self._fields(layout),
            "inputs": self._inputs(layout),
            "checks": [],
            "check-order": [],
            "integrity": self._integrity(layout),
            "extents": [],
        }
        if ab and layout.banks not in self.compat.get("no-physical-map", []):
            record["physical-map"] = self._layout("ab-merge", self._map_owner(layout.ic)).id
        if layout.function == "ab-merge":
            record |= self._ab_merge_extras(layout)
        sizes, source = self.target.sizes, self.compat.get("other-dp-lengths")
        if layout.function == "standard-merge" and source and self.target.bank == sizes[0]:
            template = self.map_variant("standard-merge", layout.ic, fw=layout.fw)
            record |= self._envelope(source, template, "dp-container", "reject", sizes)
        if layout.function == "standard-merge" and (self.compat["full-image-view"] or {}).get("in-layouts"):
            record["read-view"] = self._read_view_id(layout.fw)
        lengths = self.compat.get("reference-lengths")
        if layout.view == "full-flash" and lengths:  # a reference of another flash size is accepted
            template = self.map_variant("ctrlram-replace", layout.ic, layout.shape, view=layout.view)
            sizes = [int(length, 16) for length in lengths]
            record |= self._envelope(
                "reference-base", template, "flash-image", "reject", sizes, "reference"
            )
        if layout.function == "ab-replace":
            record |= self._ab_replace_extras(layout)
        if layout.shape == "cascade":
            record["source-checks"] = self._source_checks(layout)
        return record

    def _logical_output(self) -> dict[str, Any]:
        """The layout Customized Merge writes into. It has no memory map."""
        output = self.logical_output
        source = output["input"]
        return {
            "id": output["layout"],
            "size": output["size"],
            "banks": [],
            "regions": [],
            "fields": [],
            "inputs": [
                {
                    "id": source["name"],
                    "kind": source["name"],
                    "required": source["required"],
                    "min-length": _hex(source["min-length"]),
                    "max-length": _hex(source["max-length"]),
                    "too-short": self.shared["too-short"],
                    "too-long": TOO_LONG[source["when-too-long"]],
                    "count": self._file_count(source["name"], source["required"]),
                }
            ],
            "checks": [],
            "check-order": [],
            "integrity": [self._unknown_header_crc([])],
            "extents": [],
        }

    def _banks(self) -> list[dict[str, str]]:
        code = next(row.name for row in self.target.dp_ab if row.owner == "tp")
        instances = self.compat.get("bank-instances", ["", ""])
        return [
            {"id": f"{x}-bank", "start": _hex(base), "tp-code-region": code.replace("X", x)}
            | ({"region-instance": instance} if instance else {})
            for x, base, instance in zip("ab", (0, self.target.bank), instances)
        ]

    def _tp_area(self) -> int:
        """How many bytes of the bank a TP file must reach."""
        return self.target.dp["tp-code"].end if self.target.container else self.target.bank

    def _map_size(self, layout: Layout) -> int:
        """The size of the reference image a layout takes."""
        if layout.view:
            return self._view_size(layout.view)
        if layout.function == "ab-replace":
            return self.target.image
        return self._flash_size()

    def _file_count(self, name: str, required: bool) -> dict[str, int]:
        least = {"min": int(required)}
        return least if name in self.shared["many-files"] else least | {"max": 1}

    def _inputs(self, layout: Layout) -> list[dict[str, Any]]:
        """Every layout lists all inputs of the family, not only those of its function."""
        target = self.target
        # only AB Replace takes a whole AB image as its reference
        size = self._map_size(layout)
        merged = {
            name: need for files in target.merge_inputs.values() for name, need in files.items()
        }
        lengths: dict[str, dict[str, Any]] = {
            **{f"covers {name}": {"min-length": _hex(row.end)} for name, row in target.dp.items()},
            "covers the TP area": {"min-length": _hex(self._tp_area())},
            "exactly flash size": {
                "sizes": [_hex(target.image)],
                "min-length": _hex(target.image),
            },
            "exactly the map size": {"sizes": [_hex(size)]},
            "whole flash": {"sizes": [_hex(target.image)]},
            "at least 1 byte": {"min-length": _hex(1)},
        }
        if target.windows:
            every = layout.function != "standard-merge"  # which takes only windows with a count
            end = max(w[2] for w in target.windows if w[3:] or every)
            lengths["covers ldc-code"] = {"min-length": _hex(end)}
        records = []
        for rule in self.input_rules:
            replaces = rule.kind in REPLACE_CLASSES
            if not (target.counts if replaces else rule.name in merged):
                continue
            if rule.name in self.compat.get("unlisted-inputs", {}).get(layout.function, []):
                continue
            required = merged.get(rule.name, rule.required)
            length = self.compat.get("input-lengths", {}).get(rule.name, rule.length)
            # a view without the named area takes any file that is not empty
            bounds = lengths.get(length, {"min-length": _hex(1)})
            # some of today's merge layouts list the smallest flash, whatever size they are
            if rule.name == "reference-base":
                if layout.function in self.compat.get("smallest-reference", []):
                    bounds = {"sizes": [_hex(target.sizes[0])]}
            records.append(
                {
                    "id": rule.name if replaces else f"{rule.name}-input",
                    "kind": rule.name,
                    "required": required,
                    **bounds,
                    "too-short": self.shared["too-short"],
                    "too-long": TOO_LONG[rule.too_long.split()[0]],
                    "count": self._file_count(rule.name, required),
                }
            )
            if rule.name == target.container:  # the file is the whole flash
                records[-1] |= {"sizes": [_hex(size)], "min-length": _hex(1), "too-long": "reject"}
        return records

    def _header_span(self) -> dict[str, str]:
        header = self.target.tp_header
        start = self.target.tp_start + header.tp_offset
        return _span("output-image", start, start + header.length)

    def _header_locations(self, shape: str = "") -> list[dict[str, str]]:
        """The TP header; where the target states none, what a CtrlRAM Replace rewrites of it."""
        if self.target.tp_header:
            return [self._header_span()]
        rows = self._written_headers(shape)
        return [_span("output-image", row.start, row.end) for row in rows]

    def _written_headers(self, shape: str) -> list[Row]:
        """The header rows Legacy Combiner rewrites in one CtrlRAM Replace shape."""
        rows = self._tp_rows(shape) if shape else []
        return [row for row in rows if row.kind == "header" and row.rule == "tool"]

    def _unknown_header_crc(self, locations: list[dict[str, str]]) -> dict[str, Any]:
        return {
            "id": "header-crc",
            "kind": "unknown",
            "reason": self.statements["unknown"],
            "write-locations": locations,
        }

    def _integrity(self, layout: Layout) -> list[dict[str, Any]]:
        records = [
            self._unknown_header_crc(self._header_locations()),
            {"id": "vendor-footer", "run": self.shared["vendor-footer-run"]},
        ]
        if layout.function == "ctrlram-replace":
            run = self._run(layout.ic, layout.shape)
            used = self._layout(layout.function, layout.ic, layout.shape, layout.ic_count)
            records[0] = self._unknown_header_crc(self._header_locations(layout.shape))
            if reason := self.statements.get("ctrlram-unknown"):
                rows = self._written_headers(layout.shape)
                views = ", ".join(f"{row.name}-output" for row in rows)
                profile = self._profile("ctrlram-replace", layout.ic, layout.shape)
                records[0]["reason"] = _fill(reason, rule=profile, views=views)
            return [{"id": run, "run": f"{run}-for-{used.id}"}, *records]
        elif layout.function == "ab-merge" and self.target.combine_mode:
            # the run writes these words of bank B; no check here covers their CRC
            run = self.compat["combine"]["run"]
            profile = self._profile("ab-merge", layout.ic)
            reason = _fill(self.statements["ab-merge"], rule=profile)
            records[0] = self._unknown_header_crc(self._taken_back_spans()) | {"reason": reason}
        elif layout.function == "ab-replace" and self.target.combine_mode:
            return [self._finalizer(layout.ic), *records]
        else:
            return records
        return [{"id": run, "run": f"{run}-for-{layout.id}"}, *records]

    def _taken_back_spans(self) -> list[dict[str, str]]:
        return [_span("output-image", *span) for *_, span in self._combine_copies()[1]]

    def _ab_replace_extras(self, layout: Layout) -> dict[str, Any]:
        extras: dict[str, Any] = {"bank-processing": self._bank_processing(layout)}
        image = self.target.image
        if self.target.combine_mode:  # the run of bank B works on a copy of both banks
            extras["extents"] = [{"id": "ab-combiner-work-length", "length": _hex(image)}]
        if "reference-lengths" in self.compat:  # only the stated ranges of a reference are used
            template = self.map_variant("ab-merge", layout.ic)
            extras |= self._envelope(
                "reference-base", template, "ab-image", "reject", [image], "reference"
            )
        return extras

    def _ab_merge_extras(self, layout: Layout) -> dict[str, Any]:
        relocated = [step.source for step in self.target.ab_steps if step.operation == "relocate"]
        combine = self.target.combine_mode  # it works on TP code, on a work copy of both banks
        length = self.target.dp["tp-code"].end if combine else self.target.bank
        extents = [{"id": f"{x}-work-length", "length": _hex(length)} for x in relocated]
        extras: dict[str, Any] = {"extents": extents}
        if combine:
            extents.append({"id": "ab-combiner-work-length", "length": _hex(self.target.image)})
        else:
            extras["mutable-space-order"] = [f"{x}-work" for x in relocated] + ["output-image"]
        if self.target.a_code_only_fill:
            filled = self.target.dp[self.target.a_code_only_fill]
            extras["additional-delivery-fill"] = _span("output-image", filled.start, filled.end)
        else:
            extras["additional-deliveries"] = []
        if seed := self.compat.get("ab-seed"):  # that file may be longer or shorter than stated
            template = self.map_variant("ab-merge", layout.ic)
            lengths = [self.target.image]
            extras |= self._envelope(seed, template, "ab-image", "resolved-map", lengths)
        return extras

    def _envelope(
        self, source: str, template: str, root: str, absent: str, lengths: list[int],
        kind: str = "merge",
    ) -> dict[str, Any]:
        """A file of another length is still accepted: only the declared ranges are used."""
        envelope = {
            "kind": kind,
            "input": f"{source}-input" if kind == "merge" else source,
            "template-map": template,
            "root-region": root,
            "when-absent": absent,
            "expected-lengths": [_hex(length) for length in lengths],
            "coverage": "declared-ranges",
            "warning-code": "DP_NONSTANDARD_SIZE_WARNING",
        }
        return {"source-envelope": envelope}

    def _bank_processing(self, layout: Layout) -> list[dict[str, Any]]:
        """AB Replace runs the CtrlRAM rule of the same IC Count on each bank."""
        shape = "single" if layout.ic_count == 1 else "cascade"
        rule = self._ctrlram_rule_id(layout.ic, shape, self._views()[-1])
        bank = self.target.bank
        # the pointers AB Merge relocated are put back after the CtrlRAM run. The header words
        # the Combiner run writes for bank B are rebased too and stay; its CRC word is no address
        pointers = [(pointer, True) for pointer in self.target.rebase_in_bank_b]
        pointers += [(at, False) for word, at in self.target.taken_back.items() if word != "crc"]
        rebases = [
            {
                "stored-at": _span("output-image", bank + pointer, bank + pointer + 4),
                "image-base": _hex(bank),
                "local-base": _hex(0),
                "restore": restore,
            }
            for pointer, restore in pointers
        ]
        edited = {"bank": "b-bank", "rule": rule, "address-rebases": rebases}
        if self.target.combine_mode:
            edited["finalize"] = self._finalizer(layout.ic)["run"]
        return [{"bank": "a-bank", "rule": rule, "address-rebases": []}, edited]

    def _source_checks(self, layout: Layout) -> list[dict[str, Any]]:
        """A cascade file must reach every active DiffDLM slot, and none may be uniform."""
        stride, used = self.target.file_stride, self.target.used
        active = layout.ic_count - 1
        codes = self.shared["diff-slot-check"]
        region = next(copy.region for copy in self.target.copies if copy.source == "diffdlm")
        minimum = active * stride
        return [
            {
                "input": "ctrlram-source",
                "target-region": region,
                "minimum-length": _hex(minimum),
                "nonuniform-ranges": [
                    _span("ctrlram-source", slot * stride, slot * stride + used)
                    for slot in range(active)
                ],
                "length-issue-code": codes["length"],
                "uniform-issue-code": codes["uniform"],
            }
        ]

    # ------------------------------------------------------------ fields
    def _fields(self, layout: Layout) -> list[dict[str, Any]]:
        if layout.function == "ctrlram-replace":
            found, order = self._replace_fields(layout), layout.function
        else:
            found = self._read_fields(layout)
            order = "ab" if layout.function in AB_FUNCTIONS else layout.function
        found["version-info"] = [self._version_info(layout)]
        names = self.compat.get("field-order", {}).get(order, found)  # else as they were found
        if unordered := set(found) - set(names):
            raise ValueError(f"{layout.id}: field-order lacks {sorted(unordered)}")
        return [record for name in names for record in found.get(name, [])]

    def _version_info(self, layout: Layout) -> dict[str, Any]:
        if layout.function not in AB_FUNCTIONS:
            return {
                "id": "version-info",
                "definition": self.shared["empty-version-info"],
                "at": {"kind": "group", "locations": []},
                "required": False,
            }
        dp = next(step.source for step in self.target.ab_steps if step.where == "ab-image")
        return {
            "id": "version-info",
            "required": False,
            "version": self.target.dp_version.layout,
            "space": f"{dp}-input" if layout.function == "ab-merge" else "reference-base",
        }

    def _replace_fields(self, layout: Layout) -> dict[str, list[dict[str, Any]]]:
        """What CtrlRAM Replace reads from the reference image."""
        svn = self.target.fields["tp-svn"]
        envelope = self.target.envelope(layout.ic)
        needs = self.target.needs
        return {
            "tp-svn": [
                {
                    "id": f"{svn.name}-header-copy",
                    "definition": svn.layout,
                    "at": {
                        "space": "reference-base",
                        "region": self.target.header_copy(self.target.tp_start + svn.tp_offset),
                        "offset": _hex(svn.tp_offset),
                        "length": _hex(svn.length),
                    },
                    "required": False,
                }
            ],
            "fwconfig": [
                {
                    "id": envelope.layout,
                    "definition": self.compat["envelope-definition"],
                    "at": self._marker(
                        envelope, "reference-base", "flash-image", (0, self.target.bank)
                    ),
                    "required": False,
                }
                | (  # named only where the definition is another one
                    {"definition-id": envelope.layout}
                    if self.compat["envelope-definition"] != envelope.layout
                    else {}
                )
            ],
            needs: [
                {
                    "id": needs,
                    "definition": f"field-{needs}-from-{envelope.layout}",
                    "at": None,
                    "required": True,
                }
            ],
        }

    def _read_fields(self, layout: Layout) -> dict[str, list[dict[str, Any]]]:
        """The fields the compat reads name, by structure. AB layouts give one per bank."""
        function = "ctrlram-replace" if layout.function == "ab-replace" else layout.function
        skips = self.target.chips[layout.ic].skips if function == "standard-merge" else []
        wanted: dict[tuple[str, str], list[str]] = {}
        for item in self.reads:
            if item.function != function or item.structure in skips:
                continue
            if item.structure not in self.target.fields:  # the target states no such field
                continue
            for file in item.files:
                wanted.setdefault((item.structure, file), []).extend(
                    # only AB Merge relocates; an AB reference already holds relocated pointers
                    use
                    for use in item.uses
                    if use != "relocation" or layout.function == "ab-merge"
                )
        fields: dict[str, list[dict[str, Any]]] = {}
        for (structure, file), uses in wanted.items():
            record = self._read_field(layout, structure, file, uses)
            fields.setdefault(structure, []).append(record)
        if layout.function == "standard-merge":
            self._dp_replace_fields(fields)
            for structure in self.compat.get("map-selection", []):  # its fields select a map
                record = fields[structure][0]
                record["map-selection"] = [
                    {key: binding[key] for key in ("id", "input")}
                    | {"from-fields": [target["field"] for target in binding["targets"]]}
                    for binding in record["bindings"]
                ]
        if layout.function in AB_FUNCTIONS and (needs := self.target.ab_needs):
            at = {"kind": "group", "locations": []}  # read through the TP fields below
            record = {"id": needs, "definition": f"field-{needs}", "at": at, "required": True}
            fields[needs] = [record]
        return fields

    def field_id(self, structure: str) -> str:
        spec = self.structures[structure]
        return spec.get("standard", spec.get("id", structure))

    def _read_field(
        self, layout: Layout, structure: str, file: str, uses: list[str]
    ) -> dict[str, Any]:
        target = self.target
        field = target.fields[structure]
        ab = layout.function in AB_FUNCTIONS
        space = "reference-base" if layout.function == "ab-replace" else f"{file}-input"
        letter = file.removeprefix("tp-") if ab and file.startswith("tp-") else ""
        word = f"tp{letter}" if letter else ""
        if letter:
            template = self.structures[structure]["ab"]
            name = _fill(template, **{"tpa|tpb": word, "tp-a|tp-b": file})
        else:
            name = self.field_id(structure)
        bound = self.compat.get("binding-names", {}).get(name, name)  # in a layout's binding ids
        bindings = [self._binding(use, field, bound, space, word) for use in uses]
        record: dict[str, Any] = {"id": name, "required": False}
        if bindings or layout.function not in AB_FUNCTIONS:  # an AB file read without a use
            record["bindings"] = bindings
        if field.region:  # a map region that holds the DP version, so it has no definition
            version = f"{target.dp_version.layout}.a"
            return record | {"version": version, "space": space, "region": field.region}
        record["definition"] = field.layout
        if field.by_count or field.by_ab_map:
            return record | {"at": self._selected(layout.function, field, space)}
        within = self.region_name("tp-code")
        if ab:  # a TP file is laid out like bank A; only the AB reference has a bank B
            row = next(row.name for row in target.dp_ab if row.owner == "tp")
            within = row.replace("X", letter if layout.function == "ab-replace" else "a")
        if field.marker[0]:
            end = target.dp["tp-code"].end if target.container else target.bank
            base = target.bank if layout.function == "ab-replace" and letter == "b" else 0
            if base and self.compat.get("marker-within-bank-a"):  # today's bank B reads
                within = row.replace("X", "a")
            record["at"] = self._marker(field, space, within, (target.tp_start, end), base)
        elif field.address and target.container:  # one address in the TP area
            span = _span(space, field.address, field.address + field.length)
            record["at"] = span | {"within": within}
        elif ab:
            bank_b = layout.function == "ab-replace" and letter == "b"
            start = (target.bank if bank_b else 0) + target.tp_start + field.tp_offset
            record["at"] = _span(space, start, start + field.length) | {"within": within}
        else:
            record["at"] = {
                "space": space,
                "region": self.region_name("tp-code"),
                "offset": _hex(field.tp_offset),
                "length": _hex(field.length),
            }
        return record

    def _selected(self, function: str, field: Field, space: str) -> dict[str, Any]:
        """A location in a file that moves with the TP IC count the TP file reports: stated per
        count, or the DP version place of the AB map for that count, searched in its 4K sector."""
        fact = self.compat["ic-count-field"][function]
        if field.by_count:
            spans = {n: _span(space, at, at + field.length) for n, at in field.by_count.items()}
            found = [(n, n, span, span) for n, span in spans.items()]
        else:
            result = {"version": f"{self.target.dp_version.layout}.a", "space": space}
            found = [
                (low, high, _span(space, at & ~0xFFF, (at & ~0xFFF) + 0x1000), result)
                for low, high, at in self._ab_version_places()
            ]
        cases = []
        for low, high, anchor, result in found:
            when = {"fact": fact, "kind": "interval", "at-least": low, "at-most": high}
            cases.append({"when": when, "anchor": anchor, "result": result})
        return {
            "kind": "selected",
            "space": space,
            "from-fields": fact,
            "length": _hex(field.length),
            "within": "ab-image" if function in AB_FUNCTIONS else "dp-container",
            "cases": cases,
        }

    def _ab_version_places(self) -> list[tuple[int, int, int]]:
        """(first and last TP IC count, bank A address of the DP version) of each AB map. The
        last map also covers every larger count a byte can report."""
        counts = self.target.ab_counts
        views = [(n[0], n[-1], self.ab_shape(shape)) for shape, n in counts.items()]
        views = views or [(self.target.min_count, 0, self)]
        views[-1] = (views[-1][0], 0xFF, views[-1][2])
        return [
            (low, high, next(at for _, at, _, row in view._bank_rows("a", 0) if row.kind == "command"))
            for low, high, view in views
        ]

    def _dp_replace_fields(self, fields: dict[str, list[dict[str, Any]]]) -> None:
        """Standard Merge layouts also carry, without bindings, the same places in the files DP
        Replace takes (compat "dp-replace-fields")."""
        twins = self.compat.get("dp-replace-fields", {})
        for structure, twin in twins.items():
            [record] = fields[structure]
            text = json.dumps({k: v for k, v in record.items() if k != "bindings"})
            text = text.replace(f'"{record["at"]["space"]}"', f'"{twin["space"]}"')
            for other, stated in twins.items():
                text = text.replace(f"fields.{self.field_id(other)}.", f"fields.{stated['id']}.")
            fields[structure].append(json.loads(text) | {"id": twin["id"]})

    def _marker(
        self, field: Field, space: str, within: str, search: tuple[int, int], base: int = 0
    ) -> dict[str, Any]:
        data, offset = field.marker
        low, high = field.search or search  # stated for bank A; bank B starts at ``base``
        return {
            "kind": "marker",
            "space": space,
            "search": _span(space, base + low, base + high),
            "bytes": data,
            "offset": offset,
            "length": _hex(field.length),
            "within": within,
            "match": "unique",
        }

    def _targets(self, field: Field, wanted: list[str] | None) -> list[dict[str, str]]:
        """What a use reads: the listed targets of the use, or the listed structure fields."""
        if wanted is None:
            names = self.structures[field.name]["fields"]
            if names == "every field":
                names = [item["id"] for item in self.definitions[field.layout]["fields"]]
            return [{"field": name} for name in names]
        targets: list[dict[str, str]] = []
        for item in wanted:
            if item == "every series":
                series = self.definitions[field.layout].get("series", [])  # some headers have none
                targets += [{"series-ref": entry["id"]} for entry in series]
            elif item == "every group":
                groups = self.definitions[field.layout]["groups"]
                targets += [{"group": entry["id"]} for entry in groups]
            else:
                kind, name = item.split(" ", 1)
                targets.append({kind: name})
        return targets

    def _binding(
        self, use: str, field: Field, name: str, space: str, bank_word: str
    ) -> dict[str, Any]:
        meaning = self.uses[use]
        template = meaning.get("ab-binding") if bank_word else None
        binding_id = _fill(template or meaning["binding"], structure=name, **{"tpa|tpb": bank_word})
        targets = self._targets(field, meaning.get("targets"))
        if use == "relocation":
            transforms = [
                f"relocate-{bank_word}-{part}" for part in self.compat["relocation-parts"]
            ]
            return {
                "id": binding_id,
                "input": space,
                "relocation": {"group": targets[0]["group"], "transforms": transforms},
            }
        return {"id": binding_id, "input": space, "targets": targets, "uses": meaning["purposes"]}

    # ------------------------------------------------------------ rules
    def rules(self) -> list[dict[str, Any]]:
        """In the order of the first layout each rule uses."""
        ics, shapes = self.target.ics, list(self.target.counts)
        rules = [
            *(
                view._merge_rule(flow, ic, fw)
                for flow in self.target.merge_inputs
                for view in self._merge_views(flow)
                for ic in ics
                for fw in self.merge_variants(flow)
            ),
            *(
                self._ctrlram_rule(ic, shape, view)
                for ic in ics
                for shape in shapes
                for view in self._views()
            ),
            *(
                self._ab_replace_rule(ic, shape)
                for ic in ics
                for shape in shapes
                if self.target.ab_banks
            ),
            *self._customized_rules(),
        ]
        position = {layout.id: index for index, layout in enumerate(self.layouts())}
        return sorted(rules, key=lambda rule: position[rule["variants"][0]["cases"][0]["use"]])

    def _contract(self, function: str, ic: str) -> str | None:
        return self.compat["contracts"].get(function, {}).get(ic)

    def _plan(
        self, function: str, layout: str, ic: str, integrity: dict[str, Any] | None = None
    ) -> dict[str, Any]:
        names = self.compat["naming-refs"]
        record = {
            "layout": layout,
            "plan": _fill(self.compat["plans"][function], layout=layout),
            "naming-ref": names.get(function, names.get(ic)),
        }
        return record if integrity is None else record | {"integrity": [integrity]}

    def _preserved_header(
        self, reason: str, sources: list[str], stages: list[str], shape: str = ""
    ) -> dict[str, Any]:
        return {
            "id": "header-crc",
            "kind": "preserve",
            "reason": reason,
            "sources": sources,
            "processor-stages": stages,
            "write-locations": self._header_locations(shape),
        }

    def _header_writers(self, function: str) -> list[str]:
        """The files a merge copies over a TP header, in step order."""
        target = self.target
        header = target.tp_start + (target.tp_header.tp_offset if target.tp_header else 0)
        if function == "standard-merge":
            headers = [header]
            spans = {name: (row.start, row.end) for name, row in target.dp.items()}
            spans["dp-container"] = (0, target.bank)
            written = [
                # a windowed file is listed too: its windows are chosen at run time
                (step.source, spans.get(step.where, (0, target.bank)))
                for step in target.standard_steps
            ]
        else:
            headers = [header, target.bank + header]
            written = [
                (step.source, self._ab_copy(step)[1])
                for step in target.ab_steps
                if step.operation == "copy"
            ]
        return [
            source for source, (low, high) in written if any(low <= at < high for at in headers)
        ]

    def _merge_rule(self, function: str, ic: str, fw: str = "") -> dict[str, Any]:
        layout = self._layout(function, ic, fw=fw).id
        profile = self._profile(function, ic)
        standard = function == "standard-merge"
        reason = (
            self.statements.get(function, self.statements["default"])
            if standard
            else _fill(self.statements["preserve"], rule=profile)
        )
        sources = [f"{source}-input" for source in self._header_writers(function)]
        # the rule applies once the (first) TP file is there
        tp = next(
            rule.name
            for rule in self.input_rules
            if rule.kind == "tp-firmware" and rule.name in self.target.merge_inputs[function]
        )
        integrity = self._preserved_header(reason, sorted(sources), [])
        lead = (standard and self.target.container) or tp  # the DP container is Standard Merge's
        when = [*self._variant_facts(fw), _present(f"{lead}-input")]
        if not standard:  # a format may not take an optional file
            without = self.target.ab_variants.get(fw, {}).get("without", [])
            when[-1:-1] = [{"fact": f"{name}-input", "kind": "absent"} for name in without]
        if not standard and self.target.combine_mode:  # the run writes the words of bank B
            integrity["processor-stages"] = [self.compat["combine"]["run"]]
            integrity["write-locations"] = self._taken_back_spans()
        if not standard and (shape := self.target.ab_shape):
            low = self.target.ab_counts[shape][0]
            open_ended = self.target.open_ab and shape == "cascade"
            kind = {"kind": "interval", "at-least": low} if open_ended else {
                "kind": "equals", "equals": low
            }
            when.insert(0, {"fact": "ic-count"} | kind)
        contract = profile if standard else self._contract(function, ic)
        return _rule(
            self._bound(profile, function, ic, fw),
            [ic],
            self.compat["rule-files"][function],
            [{"when": when, "use": layout}],
            [self._plan(function, layout, ic, integrity)],
            self.compat.get("merge-contracts", {}).get(fw, contract),
        )

    def _bound(self, profile: str, function: str, ic: str, fw: str) -> str:
        """The id of a merge rule; compat "variant-suffix" tells apart variants of one map."""
        suffix = self.compat.get("variant-suffix", {}).get(fw, "")
        return f"{profile}@{self.map_variant(function, ic, fw=fw)}{suffix}"

    def _replace_when(self, shape: str) -> list[dict[str, Any]]:
        counts = self.target.counts[shape]
        count: dict[str, Any] = {"fact": "ic-count"}
        if len(counts) == 1:
            count |= {"kind": "equals", "equals": counts[0]}
        else:
            count |= {"kind": "interval", "at-least": counts[0], "at-most": counts[-1]}
        version = {
            "fact": f"fields.{self.target.needs}",
            "kind": "interval",
            "at-least": self.target.needs_version,
        }
        return [count, version, _present("reference-base")]

    def _ctrlram_rule(self, ic: str, shape: str, view: str) -> dict[str, Any]:
        cases, plans = [], []
        # a shape with several IC Counts takes its preserved header from binding-integrity instead
        integrity = None
        if len(self.target.counts[shape]) == 1:
            sentence = self.statements[self.statements.get("ctrlram-replace", "default")]
            reason = _fill(sentence, rule=self._profile("ctrlram-replace", ic, shape))
            stages = [self._run(ic, shape)]
            integrity = self._preserved_header(reason, ["reference-base"], stages, shape)
        for count in self.target.counts[shape]:
            layout = self._layout("ctrlram-replace", ic, shape, count, view=view).id
            when = self._replace_when(shape)
            if len(self.target.counts[shape]) > 1:  # tell the cases of the counts apart
                when.append({"fact": "ic-count", "kind": "equals", "equals": count})
            cases.append({"when": when, "use": layout})
            run = self._layout("ctrlram-replace", ic, shape, count).id  # every view runs its plan
            plan = self._plan("ctrlram-replace", layout, ic, integrity)
            plans.append(plan | {"plan": _fill(self.compat["plans"]["ctrlram-replace"], layout=run)})
        return _rule(
            self._ctrlram_rule_id(ic, shape, view),
            [ic],
            self.compat["rule-files"]["ctrlram-replace"],
            cases,
            plans,
            self._contract(f"ctrlram-{shape}", ic),
        )

    def _ab_replace_rule_id(self, ic: str, shape: str) -> str:
        counts = self.target.counts[shape]
        scope = (
            f"{counts[0]}-ic" if len(counts) == 1 else f"ic-count{counts[0]}-through{counts[-1]}"
        )
        return f"ab-replace@{self._replace_view(counts[0]).map_variant('ab-merge', ic)}@{scope}"

    def _ab_replace_rule(self, ic: str, shape: str) -> dict[str, Any]:
        choices = self._choice_layouts(ic, shape)
        setting = f"setting.{self.shared['ab-banks']['setting']}"
        cases = []
        for choice, layout, _ in choices:
            when = self._replace_when(shape)
            if len(choices) > 1:
                when.append({"fact": setting, "kind": "equals", "equals": choice})
            cases.append({"when": when, "use": layout})
        plans = {
            layout: self._plan("ab-replace", layout, ic)
            | {"plan": _fill(self.compat["plans"]["ab-replace"], layout=layout, banks=banks)}
            for _, layout, banks in choices
        }
        return _rule(
            self._ab_replace_rule_id(ic, shape),
            [ic],
            self.compat["rule-files"]["ab-replace"],
            cases,
            list(plans.values()),
            self._contract("ab-replace", ic),
        )

    def _customized_rules(self) -> list[dict[str, Any]]:
        return [self._customized_rule()] if self.target.customized else []

    def _customized_rule(self) -> dict[str, Any]:
        rule = self.shared["customized-merge"]
        layout = self.logical_output["layout"]
        # "when" is one condition here, not a list: kept as today's file writes it
        cases = [{"when": _present("ic-count"), "use": layout}]
        plan = {"layout": layout, "plan": f"{rule['rule']}-for-{layout}", "naming-ref": layout}
        return _rule(rule["rule"], self.target.ics, rule["rule"], cases, [plan], rule["contract"])

    def binding_integrity(self) -> dict[str, Any] | None:
        """The preserved header of the rules with several IC Counts, stated once for all."""
        shapes = [shape for shape, counts in self.target.counts.items() if len(counts) > 1]
        if not shapes:
            return None
        bindings = [
            {
                "id": self._ctrlram_rule_id(ic, shape, view),
                "processor-stages": [self._run(ic, shape)],
            }
            for ic in self.target.ics
            for shape in shapes
            for view in self._views()
        ]
        reason = self.statements["default"]
        return {
            "bindings": sorted(bindings, key=lambda entry: entry["id"]),
            "integrity": self._preserved_header(reason, ["reference-base"], []),
        }

    # ------------------------------------------------------------ views of the IC
    def read_views(self) -> list[dict[str, Any]]:
        """The metadata a full flash image shows without a function."""
        view = self.compat["full-image-view"]
        if not view:  # the family shows no flash image without a function
            return []
        metadata = []
        for item in self.reads:
            if item.function != "full-image":
                continue
            field = self.target.fields[item.structure]
            # where DP Replace names the same place in a flash image, the view takes that name
            twin = self.compat.get("dp-replace-fields", {}).get(item.structure)
            name = twin["id"] if twin else self.field_id(item.structure)
            for use in item.uses:
                meaning = self._view_meaning(item.structure, use)
                metadata.append(
                    {
                        "binding-id": _fill(meaning["binding"], structure=name),
                        "structure-id": name,
                        "target-references": self._target_references(field, meaning),
                        "evidence-refs": self._view_evidence(item.structure),
                    }
                )
        return [
            {
                "id": self._read_view_id(fw),
                "map": _fill(view["map"], variant=self._suffix(fw)),
                "members": sorted(self.target.ics),
                "metadata": metadata or "none",
                "access": self.shared["read-view"]["access"],
                "evidence-refs": self.compat["evidence"]["full-image-view"],
                "source": self._shared_source(),
                "capacity": _hex(self._sized(fw).target.bank),
            }
            for fw in self.merge_variants("standard-merge")
        ]

    def _read_view_id(self, fw: str = "") -> str:
        """A view that shows no field is named by its map alone."""
        map_id = _fill(self.compat["full-image-view"]["map"], variant=self._suffix(fw))
        shown = any(item.function == "full-image" for item in self.reads)
        return f"{map_id}-full-image-metadata" if shown else map_id

    def _view_evidence(self, structure: str) -> list[str]:
        """Stated once for every structure, or structure by structure."""
        stated = self.compat["evidence"]["full-image-view-metadata"]
        return stated[structure] if isinstance(stated, dict) else stated

    def _shared_source(self) -> dict[str, str]:
        owner = self._documents_owner()
        return owner._source(owner._shared_document())

    def _view_meaning(self, structure: str, use: str) -> dict[str, Any]:
        """compat "full-image-view" targets: the fields the view shows, where it shows only some."""
        shown = self.compat["full-image-view"].get("targets", {}).get(structure)
        meaning = self.uses[use]
        return meaning if shown is None else meaning | {"targets": [f"field {x}" for x in shown]}

    def _target_references(self, field: Field, meaning: dict[str, Any]) -> list[dict[str, str]]:
        """The same targets as a layout binding, as metadata names them."""
        return [
            {"target-kind": "series" if kind == "series-ref" else kind, "target-id": target_id}
            for entry in self._targets(field, meaning.get("targets"))
            for kind, target_id in entry.items()
        ]

    # ------------------------------------------------------------ metadata documents
    def _shared_document(self) -> MetadataDocument:
        """The family facts every IC of it shows: its shared facts, else its Standard Merge ones."""
        shared = (d for d in self.metadata if d.folder.endswith("-shared-facts"))
        return next(shared, None) or self._merge_document("standard-merge")

    def _merge_document(self, workflow: str) -> MetadataDocument:
        endings = (f"-{workflow}", f"-{workflow}-candidate")
        return next(item for item in self.metadata if item.folder.endswith(endings))

    def _source(self, document: MetadataDocument) -> dict[str, str]:
        return {
            "family": document.facts["file"],
            "version": document.version,
            "content-hash": self.pins["source-content-hash"][document.path],
        }

    def document_records(
        self, ic: str = "", shape: str = "", count: int = 1, fw: str = ""
    ) -> list[Any]:
        """What a metadata document lists: CtrlRAM Replace of one IC, else Standard Merge."""
        if not ic:
            return self._sized(fw)._standard()
        return self._ctrlram(self._layout("ctrlram-replace", ic, shape, count))

    def metadata_families(self) -> list[dict[str, Any]]:
        configuration = self.shared["metadata-document"]["configuration-provider"]
        return [
            {
                "source-path": document.path,
                "source-content-hash": self.pins["source-content-hash"][document.path],
                "metadata-provider": document.metadata,
                "disclosure-provider": document.disclosure,
                "configuration-provider": configuration or "configuration" in document.facts.get("gives", []),
                "document-json": self._written(document.facts["written"])
                if "written" in document.facts
                else document_text(document, self),
            }
            for document in self.metadata
            if document.facts.get("generated", True)
        ]

    def written_paths(self) -> set[str]:
        """The documents kept by hand that this family embeds."""
        paths = {document.facts.get("written") for document in self.metadata}
        return (paths | {self.compat.get("disclosure-postbuild")}) - {None}

    def _written(self, path: str) -> str:
        """A document kept by hand beside the target files, embedded as it is."""
        return (self.loaded_from[0] / path).read_text(encoding="utf-8")

    def disclosure(self) -> list[dict[str, Any]]:
        defaults = self.shared["disclosure"]
        records = []
        for ic in self.target.ics:
            summaries = []
            order = self.compat.get("summary-order", list(self.target.merge_inputs))
            merges = [(w, v) for w in order for v in self._merge_views(w)]
            for workflow, view in merges:
                profile = view._profile(workflow, ic)
                variant = view.map_variant(workflow, ic)
                first = view._route_variants(workflow)[0]
                summaries.append(
                    {
                        "workflow": workflow,
                        "profile-id": profile,
                        "route-id": _route_id(ic, workflow, *view._route_name(workflow, ic, first)),
                        "selection-id": f"{profile}@{variant}",
                        "summary-kind": self._summary_kind(workflow),
                    }
                )
            records.append(
                {
                    "ic": ic,
                    "number-choice-profiles": self._number_choices(ic),
                    "dp-perspective": self.compat.get("dp-perspective", defaults["dp-perspective"]),
                    "profile-summaries": summaries,
                }
            )
        return records

    def _summary_kind(self, workflow: str) -> str:
        """compat "summary-kind": one word, or one per merge that differs from the default."""
        default = self.shared["disclosure"]["summary-kind"]
        stated = self.compat.get("summary-kind", default)
        return stated.get(workflow, default) if isinstance(stated, dict) else stated

    def _number_choices(self, ic: str) -> list[str]:
        name = _fill(self.compat["tool"]["invocation"], ic=ic.lower())
        return [name] if self.target.counts else []

    def flash_maps(self) -> list[dict[str, Any]]:
        proof = self.compat.get("flash-map-proof")
        if not proof:
            return self.compat.get("flash-maps", [])  # written by hand, kept as it is
        members = []
        for ic in sorted(self.target.ics):
            count = self.target.counts["cascade"][0]
            layout = self._layout("ctrlram-replace", ic, "cascade", count).id
            member = {"ic": ic, "layout": layout, "evidence": proof[ic]}
            if f"{ic}-base" in proof:
                member["base-shape-evidence"] = proof[f"{ic}-base"]
            members.append(member)
        return [
            {
                "members": members,
                "overview-source": proof["source"],
                "base-shape-evidence": proof["base"],
                "regions": [self._shown_region(row) for row in self.target.shown],
            }
        ]

    def _shown_region(self, row: Row) -> dict[str, Any]:
        """One named area of the flash map: a map row with a shown name."""
        target = self.target
        record: dict[str, Any] = {"display-name": row.label}
        at = {"space": "flash", "region": row.name}
        if row.name in target.dp:
            record["layout"] = self._layout("standard-merge", target.ics[0]).id
        elif not row.name:  # part of an unused range that only one IC and shape has
            ic, shape = (row.only or "").split("-")
            layout = self._layout("ctrlram-replace", ic, shape, target.counts[shape][0])
            record["layout"] = layout.id
            unused = self._unused(layout, self._tp_rows(shape))
            at["region"], _, end = next(entry for entry in unused if entry[1] == row.start)
            if row.end != end:
                at["length"] = _hex(row.end - row.start)
        record["at"] = at
        record |= self._shown_attributes(row.label)
        for copy in target.copies:
            if copy.region == row.name and not copy.own:
                record["artifact"] = f"postbuild-{copy.source}"
        return record

    def _shown_attributes(self, label: str | None) -> dict[str, Any]:
        found: dict[str, Any] = {}
        for entry in self.compat["shown-name-attributes"]:
            extra = Shown(*entry)
            if extra.name != label:
                continue
            attributes = {
                "alias": extra.alias,
                "kind": extra.kind,
                "visibility": extra.visibility,
                "tags": extra.tags,
            }
            found |= {key: value for key, value in attributes.items() if value is not None}
        # "no" in a family row takes away an attribute a shared row gave the same shown name
        return {key: value for key, value in found.items() if value is not False}

    # ------------------------------------------------------------ regions
    def regions(self, layout: Layout) -> list[dict[str, Any]]:
        if layout.function == "customized-merge":
            return []
        if layout.function == "ctrlram-replace":
            return self._ctrlram(layout)
        if layout.function == "standard-merge":
            return self._standard()
        regions = self._ab_view(physical=False)
        if layout.function == "ab-replace":
            if self.target.combine_mode:
                merge = self._layout("ab-merge", self._map_owner(layout.ic)).id
                regions += self._combine_run(merge)[1]
            writes_b = any(b != "a" for b in dict(self._bank_layouts())[layout.banks])
            for step_id, source, to, span in self._combine_copies()[1] if writes_b else []:
                regions.append(_operation(f"slice-post-{step_id}-from-{source}", span, source))
                regions.append(_operation(f"slice-post-{step_id}-to-{to}", span, to))
            return regions
        run = self._combine_run(layout.id)[1] if self.target.combine_mode else []
        return regions + self._ab_steps() + run

    def physical_maps(self) -> list[dict[str, Any]]:
        if "ab-merge" not in self.target.merge_inputs:
            return []
        owners = {self._map_owner(ic) for ic in self.target.ics}
        order = self.compat.get("physical-map-order", {})  # rows of a map, where not as made
        maps = [
            {"id": view._layout("ab-merge", ic).id, "regions": view._ab_view(physical=True)}
            for view in self._merge_views("ab-merge")
            for ic in owners
        ]
        for entry in maps:
            if names := order.get(entry["id"]):
                entry["regions"].sort(key=lambda row: names.index(row["id"]))
        return sorted(maps, key=lambda entry: entry["id"])

    def _whole_image(self) -> dict[str, Any]:
        return _region(
            "flash-image", (0, self.target.bank), kind="image", owner="system", access="explicit"
        )

    def _standard(self) -> list[dict[str, Any]]:
        """The Standard Merge view. Where the DP file is the whole flash (a "dp-container" step),
        the map rows lie inside it and only the later steps, which replace, get operations."""
        target, bank, container = self.target, self.target.bank, self.target.container
        dp = target.dp
        rows = [row for row in dp.values() if row.only != "full-flash"]
        extra = [row for row in rows if row.kind == "initial-code"]  # outside "dp-code"
        rows = [row for row in rows if row not in extra]
        if container and (end := max(row.end for row in rows)) < bank:
            rows.append(Row("unmapped-suffix", end, bank, "unmapped"))
        copies = target.standard_steps[1:] if container else target.standard_steps
        steps = {step.source: dp[step.where] for step in copies if step.operation != "windows"}
        windowed = [step.source for step in copies if step.operation == "windows"]
        written = {row.name for row in steps.values()}
        shown = self.compat.get("region-as", {})
        root = "dp-container" if container else "flash-image"
        regions = [self._whole_image()]
        if container:
            regions[0] = _region(root, (0, bank), kind="image", owner=container, access="explicit")
        for row in rows:
            around = [
                other
                for other in rows
                if other.start <= row.start
                and row.end <= other.end
                and (other.start, other.end) != (row.start, row.end)
            ]
            parent = min(around, key=lambda other: other.end - other.start).name if around else None
            name, kind, owner = shown.get(row.name, (row.name, row.kind, row.owner or "unknown"))
            hidden = row.name not in written if container else row.kind in NOT_MERGED
            regions.append(
                _region(
                    name,
                    (row.start, row.end),
                    kind=kind,
                    owner=owner,
                    parent=self.region_name(parent) if parent else root,
                    access="hidden" if hidden else "whole",
                )
            )
            if container and row.owner == "customer":  # kept from the DP file, and shown
                regions[-1]["access"] = "explicit"
        for row in extra:
            name, span = self.region_name(row.name), (row.start, row.end)
            regions.append(
                _region(name, span, kind="code", owner="dp", access="explicit", origin="operation")
            )
        code = dp["dp-code"]
        checked = steps | ({container: code} if container else {})  # the part of a file checked
        for source in target.warn_if_uniform:
            space, row = f"{source}-input", checked[source]
            name = f"slice-pre-check-non-uniform-{space}-from-{space}"
            regions.append(_operation(name, (row.start, row.end), space))
        word = self.compat.get("step-words", {}).get("replace", "replace") if container else "copy"
        for source, row in steps.items():
            name = f"slice-steps-{word}-{source}-from-{source}-input"
            regions.append(_operation(name, (row.start, row.end), f"{source}-input"))
            if not container:
                name = f"slice-steps-copy-{source}-to-output-image"
                regions.append(_operation(name, (row.start, row.end)))
        regions.append(
            _region(
                "initial-code-region",
                (code.start, code.end),
                kind="code",
                owner="dp",
                access="hidden" if container else "whole",
                origin="operation",
            )
        )
        span = (0, bank) if container else (code.start, code.end)
        regions.append(_operation("dp-region", span, f"{container or 'dp'}-input"))
        for _ in windowed:
            regions += [_operation(name, (low, high)) for name, low, high, *n in target.windows if n]
        return regions

    def _ab_view(self, *, physical: bool) -> list[dict[str, Any]]:
        """AB view of a layout, or the physical map, whose rows sit inside their own bank."""
        align = 1 if physical else None
        version = self.target.dp_version
        regions = [
            _region(
                "ab-image",
                (0, self.target.image),
                kind="image",
                owner="system",
                access="explicit",
                align=align,
            )
        ]
        # "nested": rows sit inside one another, by address, and then inside their own bank
        nested = self.compat.get("ab-view") == "nested"
        for letter, base in (("a", 0), ("b", self.target.bank)):
            regions.append(
                _region(
                    f"{letter}-bank",
                    (base, base + self.target.bank),
                    kind="image",
                    owner="system",
                    parent="ab-image",
                    access="explicit",
                    align=align,
                )
            )
            rows = self._bank_rows(letter, base, "physical" if physical else "view")
            for name, start, end, row in rows:
                command = row.kind == "command"
                # the DP version row takes its address from version-info, not from the map
                versioned = command and (
                    nested or (row.start, row.end - row.start) == (version.address, version.length)
                )
                parent = f"{letter}-bank" if physical else "ab-image"
                access = "explicit" if command else "whole" if row.owner == "tp" else "hidden"
                if nested:
                    outer = [
                        (high - low, other)
                        for other, low, high, _ in rows
                        if other != name and low <= start and end <= high
                    ]
                    parent = min(outer)[1] if outer else f"{letter}-bank"
                    holds = any(
                        inner.kind == "command" and start <= low and high <= end
                        for _, low, high, inner in rows
                    )  # the row around the version stays addressable
                    used = row.owner in ("tp", "customer")
                    access = "explicit" if command or holds or used else "hidden"
                regions.append(
                    _region(
                        name,
                        None if versioned else (start, end),
                        kind=row.kind,
                        owner=row.owner or "unknown",
                        parent=parent,
                        access=access,
                        range_from=f"{version.layout}.{letter}" if versioned else None,
                        align=align,
                    )
                )
        return regions

    def _bank_rows(
        self, letter: str, base: int, where: str = "view"
    ) -> list[tuple[str, int, int, Row]]:
        """(name, start, end, row) of one bank: an "X" row is stated for bank A and is in both
        banks; any other row is in the bank of the address it states. compat "physical-only"
        keeps a row out of the view of a layout."""
        hidden = [] if where == "physical" else self.compat.get("physical-only", [])
        rows = [
            (row.name.replace("X", letter), low + row.start, low + row.end, row)
            for row in self.target.dp_ab
            if row.name not in hidden
            and ("X" in row.name or base <= row.start < base + self.target.bank)
            for low in [base if "X" in row.name else 0]
        ]
        return rows + self._gap_rows(rows)

    def _gap_rows(
        self, rows: list[tuple[str, int, int, Row]]
    ) -> list[tuple[str, int, int, Row]]:
        """What a row that holds other rows leaves unused; compat "gap-names" gives each range,
        by its start, the id today's files use."""
        names = self.compat.get("gap-names", {})
        gaps = []
        for _, low, high, row in rows if names else []:
            inside = sorted(
                (start, end)
                for _, start, end, other in rows
                if other is not row and low <= start and end <= high
            )
            edge = low
            for start, end in [*inside, (high, high)] if inside else []:
                if start > edge:
                    name = names[_hex(edge)]
                    gaps.append((name, edge, start, Row(name, edge, start, "unmapped")))
                edge = max(edge, end)
        return gaps

    def _ab_step_id(self, name: str) -> str:
        return self.compat.get("step-ids", {}).get(name, name)

    def _combine_copies(self) -> tuple[list[tuple], list[tuple]]:
        """(step, from, to, range) of the copies around the AB Merge Combiner run: each bank
        goes into its work image, and only the stated words of bank B come back."""
        if not self.target.combine_mode:
            return [], []
        bank, work, output = self.target.bank, "ab-combiner-work", "output-image"
        banks = [
            (f"copy-{x}-bank-to-combiner-work", output, work, (base, base + bank))
            for x, base in (("a", 0), ("b", bank))
        ]
        back = [
            (f"import-postbuild-b-{word}", work, output, (bank + at, bank + at + 4))
            for word, at in self.target.taken_back.items()
        ]
        return banks, back

    def _ab_copy(self, step: Step) -> tuple[tuple[int, int], tuple[int, int]]:
        """The range an AB Merge copy reads and the range it writes."""
        bank, start = self.target.bank, self.target.tp_start
        letter = AB_DESTINATIONS[step.where]
        if not letter:
            return (0, self.target.image), (0, self.target.image)
        base = 0 if letter == "a" else bank
        end = self.target.dp["tp-code"].end
        return (start, end), (base + start, base + end)

    def _ab_steps(self) -> list[dict[str, Any]]:
        regions: list[dict[str, Any]] = []
        relocated: set[str] = set()
        for step in self.target.ab_steps:
            source, short = step.source, step.name
            if step.operation == "relocate":
                relocated.add(source)
                parts = self.compat["relocation-parts"]
                for part, address in zip(parts, step.pointers, strict=True):
                    step_id = self._ab_step_id(f"relocate-{short}-{part}")
                    for side in ("from", "to"):
                        regions.append(
                            _operation(
                                f"slice-steps-{step_id}-{side}-{source}-work",
                                (address, address + 4),
                                f"{source}-work",
                            )
                        )
                continue
            if step.operation == "windows":
                regions += [_operation(name, (low, high)) for name, low, high, *_ in self.target.windows]
                continue
            if step.where == "ab-image" and "whole-image-region" in self.compat:
                continue
            space = f"{source}-work" if source in relocated else f"{source}-input"
            copied, written = self._ab_copy(step)
            step_id = self._ab_step_id(f"copy-{short}")
            regions.append(_operation(f"slice-steps-{step_id}-from-{space}", copied, space))
            regions.append(_operation(f"slice-steps-{step_id}-to-output-image", written))
        for step_id, source, destination, span in [
            item for group in self._combine_copies() for item in group
        ]:
            regions.append(_operation(f"slice-steps-{step_id}-from-{source}", span, source))
            regions.append(_operation(f"slice-steps-{step_id}-to-{destination}", span, destination))
        return regions

    # ------------------------------------------------------------ CtrlRAM view
    def _editable_rows(self, shape: str) -> list[Row]:
        """The rows a refusal or a mapping can name: what the tool rewrites, and what the user may
        replace and this shape copies (one chip has no DiffDLM slot to copy into)."""
        copied = {
            copy.region
            for copy in self.target.copies
            if copy.source != "diffdlm" or shape == "cascade"
        }
        rows = self._tp_rows(shape)
        return [r for r in rows if r.rule == "tool" or (r.rule == "replace" and r.name in copied)]

    def _tp_rows(self, shape: str) -> list[Row]:
        rows = (row for row in self.target.tp if row.only in (None, shape))
        return sorted(rows, key=lambda row: row.start)

    def _unused(self, layout: Layout, rows: list[Row]) -> list[tuple[str, int, int]]:
        """Holes of the CtrlRAM view; the compat file names them. A map row that only gives a
        shown name to part of an unused range splits that range where the name starts."""
        gap_ids = self.compat["gap-ids"]
        names = gap_ids.get(f"{layout.shape}-{layout.ic}", gap_ids[layout.shape])
        holes, cursor = [(0, self.target.tp_start)], self.target.tp_start
        for row in rows:
            if row.start > cursor:
                holes.append((cursor, row.start))
            cursor = max(cursor, row.end)
        if cursor < self._view_size("tp-work"):
            holes.append((cursor, self._view_size("tp-work")))
        only = f"{layout.ic}-{layout.shape}"
        for point in [row.start for row in self.target.shown if not row.name and row.only == only]:
            holes = [
                piece
                for start, end in holes
                for piece in (
                    [(start, point), (point, end)] if start < point < end else [(start, end)]
                )
            ]
        if len(names) != len(holes):
            raise ValueError(f"{layout.id}: {len(holes)} unused ranges but {len(names)} gap ids")
        return [(name, start, end) for name, (start, end) in zip(names, holes)]

    def _ctrlram(self, layout: Layout) -> list[dict[str, Any]]:
        rows = self._tp_rows(layout.shape)
        tp_start, end_of_work = self.target.tp_start, self._view_size("tp-work")

        def parent(start: int) -> str:
            return "tp-region" if start >= tp_start else "flash-image"

        areas = [  # (start, end, region)
            (
                tp_start,
                end_of_work,
                _region(
                    "tp-region",
                    (tp_start, end_of_work),
                    kind="image",
                    owner="tp",
                    parent="flash-image",
                    access="hidden",
                    write_constraint="explicit-range",
                ),
            )
        ]
        for row in rows:
            access, constraint = ACCESS[row.rule]
            areas.append(
                (
                    row.start,
                    row.end,
                    _region(
                        row.name,
                        (row.start, row.end),
                        kind=row.kind,
                        owner=row.owner,
                        parent=parent(row.start),
                        access=access,
                        write_constraint=constraint,
                    ),
                )
            )
        for name, start, end in self._unused(layout, rows):
            region = _region(
                name,
                (start, end),
                kind="unmapped",
                owner="unknown",
                parent=parent(start),
                access="hidden",
            )
            areas.append((start, end, region))
        # by address; of two areas with one start, the containing one first
        areas.sort(key=lambda area: (area[0], -area[1]))
        whole = self._whole_image() | {"end": _hex(end_of_work)}
        regions = [whole, *(region for _, _, region in areas)]
        code = self.target.dp["dp-code"]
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
        if layout.view == "full-flash":
            regions += self._full_flash_rows()
        used = self._layout(layout.function, layout.ic, layout.shape, layout.ic_count)
        return regions + self._tool_run(used)[1]

    def _full_flash_rows(self) -> list[dict[str, Any]]:
        """What the full flash has beyond the TP work image: its unused tail, and the DP
        initial code written there."""
        end, size = self._view_size("tp-work"), self._flash_size()
        name = self.compat["full-flash-tail"]
        regions = [_region(name, (end, size), kind="unmapped", owner="unknown", access="hidden")]
        names = self.compat.get("region-as", {})
        for row in self.target.dp.values():
            if row.kind == "initial-code" and end <= row.start and row.end <= size:
                regions.append(
                    _region(
                        names.get(row.name, [row.name])[0],
                        (row.start, row.end),
                        kind="code",
                        owner="dp",
                        access="hidden",
                        origin="operation",
                    )
                )
        return regions

    # ------------------------------------------------------------ postbuild
    def invocations(self) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
        """Tool runs for up to two chips, and for more chips; each sorted by id."""
        runs = [
            (layout.ic_count > 2, self._tool_run(layout)[0])
            for layout in self.layouts()
            if layout.function == "ctrlram-replace" and layout.view == self._views()[0]
        ]
        if self.target.combine_mode:  # AB Merge runs the tool once, on each of its own layouts
            runs += [
                (False, view._combine_run(view._layout("ab-merge", ic).id)[0])
                for view in self._merge_views("ab-merge")
                for ic in {self._map_owner(ic) for ic in self.target.ics}
            ]
        few, many = (sorted((run for more, run in runs if more is wanted), key=lambda run: run["id"])
                     for wanted in (False, True))
        return few, many

    def _tool_run(self, layout: Layout) -> tuple[dict[str, Any], list[dict[str, Any]]]:
        """One Legacy Combiner run and the operation regions it names."""
        tool = self.compat["tool"]
        target = self.target
        ic = layout.ic.lower()
        cascade = layout.shape == "cascade"
        run = self._run(layout.ic, layout.shape)
        run_id = f"{run}-for-{layout.id}"
        prefix = f"slice-invocation-{run}"
        rows = {row.name: row for row in self._tp_rows(layout.shape)}
        stride, used = target.stride, target.used
        slots = range(layout.ic_count - 1) if cascade else range(0)

        def whole(row: Row) -> tuple[int, int]:
            return row.start, row.end

        # header CRC words, then the copy targets, then the backup or the DiffDLM slots
        written: list[tuple[str, tuple[int, int]]] = []
        by_row = tool.get("may-write-header-names") == "rows"
        for row in self._written_headers(layout.shape):
            if row.name.startswith("header-dlm-crc"):
                name = f"header-dlm-crc-index{row.start:x}-index{row.end:x}"
                written.append((row.name if by_row else name, whole(row)))
            elif row.name.startswith("header-crc"):
                name = f"header-crc-index{row.start:x}"
                written.append((row.name if by_row else name, whole(row)))
        targets = {copy.region for copy in target.copies if copy.source != "diffdlm"}
        written += [
            (row.name, whole(row))
            for row in rows.values()
            # CtrlRAM bytes the user may not replace are listed by the NF block that writes them
            if row.name in targets and (row.kind, row.rule) != ("ctrlram", "tool")
        ]
        if "fw-config-backup" in rows:
            written.append(("fw-config-backup", whole(rows["fw-config-backup"])))
        omitted = tool.get("may-write-omits", [])
        written = [entry for entry in written if entry[0] not in omitted]
        for slot in slots:
            start = rows["diff-ctrlram"].start + slot * stride
            label = f"diff-ctrlram-offset{slot * stride}bytes-length{used}bytes"
            written.append((label, (start, start + used)))

        def block(
            block_id: str,
            space: str,
            source: tuple[int, int],
            destination: tuple[int, int],
            word: str = "",
        ) -> Block:
            if cascade and block_id == "nf":
                names = tool["cascade-nf-source"], _fill(tool["cascade-nf-target"], id=run_id)
                return Block(block_id, space, source, destination, word, names, rows["nf-ctrlram"])
            return Block(block_id, space, source, destination, word)

        refs = {
            "family": tool["family-ref"],
            "mode": target.mode,
            "crc": f"crc-{target.mode.removeprefix('mode-')}-{target.crc}",
        }
        blocks: list[Block] = []
        header: list[tuple[int, int]] = []  # TP header and its copy
        for copy in target.copies:
            if copy.source == "diffdlm":
                for slot in slots:
                    offset = slot * target.file_stride
                    start = rows[copy.region].start + slot * stride
                    blocks.append(
                        block(
                            f"diff-write-{slot}",
                            "postbuild-diffdlm",
                            (offset, offset + used),
                            (start, start + used),
                            f"diff-write-index{slot}",
                        )
                    )
            elif copy.own:
                header = [copy.own, whole(rows[copy.region])]
                blocks.append(block("header-copy", "output-image", *header))
            else:
                length = rows[copy.region].end - rows[copy.region].start
                name = copy.source.removesuffix("-ctrlram")
                space = f"postbuild-{copy.source}"
                blocks.append(block(name, space, (0, length), whole(rows[copy.region])))
        final = block("header-copy-final", "output-image", *header)
        commands = [
            {"id": f"{ic}-{layout.shape}-merge-crc", "blocks": blocks, "parameter-refs": refs},
            {"id": f"{ic}-{layout.shape}-header-crc", "parameter-refs": refs, "blocks": [final]},
        ]
        area = self._view_size("tp-work")  # the Combiner stages the image it works on
        result, regions = self._legacy_run(
            run_id, prefix, area, written, commands, _fill(tool["invocation"], ic=ic)
        )
        if cascade:
            placed, backup_regions = self._backup(layout, prefix, rows["diff-ctrlram"])
            result["placed-write"] = placed
            regions = backup_regions + regions
        return result, regions

    def _legacy_run(
        self,
        run_id: str,
        prefix: str,
        area: int,
        written: list[tuple[str, tuple[int, int]]],
        commands: list[dict[str, Any]],
        invocation: str,
        space: str = "output-image",
        read: str = "flash-image",
        artifacts: Iterable[tuple[str, tuple[int, int]]] = (),
    ) -> tuple[dict[str, Any], list[dict[str, Any]]]:
        """The run record every family shares: it stages and may read ``area`` of ``space``, may
        write ``written``, runs ``commands``, whose "blocks" are Block values, and hands
        ``artifacts`` of the output to the tool as files."""
        regions: list[dict[str, Any]] = []

        def add(
            name: str, span: tuple[int, int], space: str = "output-image", row: Row | None = None
        ) -> dict[str, str]:
            regions.append(_operation(name, span, space, row))
            return {"space": space, "region": name}

        def record(command: str, block: Block) -> dict[str, Any]:
            base = f"{prefix}-commands-{command}-blocks-{block.word or block.id}"
            names = block.names or (f"{base}-from-{block.space}", f"{base}-to-output-image")
            return {
                "kind": "copy",
                "id": block.id,
                "overlap": "replace-existing",
                "from": add(names[0], block.source, block.space),
                "to": add(names[1], block.destination, row=block.facts),
            }

        stage = add(f"{prefix}-stage-{space}", (0, area), space)
        may_read = [add(f"{prefix}-may-read-{read}-{space}", (0, area), space)]
        may_write = [
            add(f"{prefix}-may-write-{label}-{space}", span, space) for label, span in written
        ]
        files = [
            {"id": name, "from": add(f"{prefix}-artifacts-{name}-from-output-image", span)}
            for name, span in artifacts
        ]
        records = [
            command  # keeps the order of its keys
            | {
                "blocks": [record(command["id"], block) for block in command["blocks"]],
                "parameter-refs": dict(command["parameter-refs"]),
            }
            for command in commands
        ]
        return {
            "id": run_id,
            "kind": "legacy-combiner-v1",
            "tool": "legacy-combiner",
            "invocation": invocation,
            "stage": stage,
            "may-read": may_read,
            "may-write": may_write,
            "pre": [],
            "commands": records,
            "artifacts": files,
        }, regions

    def _combine_run(self, layout: str) -> tuple[dict[str, Any], list[dict[str, Any]]]:
        """The Legacy Combiner run in the middle of AB Merge, on a work copy of both banks."""
        tool, bank, image = self.compat["combine"], self.target.bank, self.target.image
        mode, crc = self.target.combine_mode
        refs = {
            "family": tool["family-ref"],
            "mode": mode,
            "crc": f"crc-{mode.removeprefix('mode-')}-{crc}",
            "artifact-order": tool["artifact-order"],
            "b-offset": f"b-offset-{_hex(bank)}",
        }
        written = [
            (
                f"b-tp-code-offset{at - self.target.tp_start}bytes-length4bytes",
                (bank + at, bank + at + 4),
            )
            for at in self.target.taken_back.values()
        ]
        invocation = tool["invocation"]
        return self._legacy_run(
            f"{tool['run']}-for-{layout}",
            f"slice-invocation-{tool['run']}",
            image,
            written,
            [{"id": invocation, "blocks": [], "parameter-refs": refs}],
            invocation,
            space="ab-combiner-work",
            read="ab-image",
            artifacts=[("a-bank", (0, bank)), ("b-bank", (bank, image))],
        )

    def _backup(
        self, layout: Layout, prefix: str, diff: Row
    ) -> tuple[dict[str, Any], list[dict[str, Any]]]:
        """Where the tool may leave the FWConfig backup of a cascade."""
        envelope = self.target.envelope(layout.ic)
        starts = self.target.backup_at
        # what it writes is the map's backup row; the envelope that reads it may be longer
        rows = {row.name: row for row in self._tp_rows(layout.shape)}
        backup = rows.get("fw-config-backup")
        length = backup.end - backup.start if backup else envelope.length
        regions: list[dict[str, Any]] = []

        def add(name: str, span: tuple[int, int]) -> dict[str, str]:
            regions.append(_operation(f"{prefix}-placed-write-{name}-output-image", span))
            return {"space": "output-image", "region": regions[-1]["id"]}

        expected = [
            {
                "ic-count": count,
                "at": add(f"expected-backup-ic-count{count}", (start, start + length)),
            }
            for count, start in zip(self.target.counts["cascade"], starts, strict=True)
        ]
        first = max(starts[0], diff.start + (layout.ic_count - 1) * self.target.stride)
        within = add("within", (first, starts[-1] + length))
        return {
            "marker": envelope.layout,
            "expected-start": expected,
            "within": within,
            "length": _hex(length),
            "on-mismatch": self.compat["tool"]["backup-on-mismatch"],
        }, regions

    # ------------------------------------------------------------ rules files
    def rule_documents(self) -> dict[str, dict[str, Any]]:
        """The rules/*.yaml files of this family, by path below profiles/ic-files."""
        result = {}
        merges, replaces = self.target.merge_inputs, bool(self.target.counts)
        present = {
            "ab-merge": "ab-merge" in merges,
            "ab-replace": bool(self.target.ab_banks),
            "ctrlram-replace": replaces,
        }
        for function in (name for name in RULE_CONTRACTS if present[name]):
            rule = self.compat["rule-files"][function]
            # compat "shared-rule-files": one file also lists the ICs of these families
            others = self.compat.get("shared-rule-files", {}).get(function, [])
            families = sorted(
                [self, *map(self._sibling, others)], key=lambda family: family.target.ics[0]
            )
            # AB Merge has a plan and a contract per AB shape
            members = [view for family in families for view in family._merge_views(function)]
            document = {
                "schema-version": self.shared["schema-version"],
                "ic-refs": sorted(ic for family in families for ic in family.target.ics),
                "rule": rule,
                "naming": _once(item for member in members for item in member._naming(function)),
                "plans": _once(item for member in members for item in member._plans(function)),
                "contracts": self._contracts(function, members),
            }
            if default := self.compat["rule-contracts"][function].get("default"):
                document["default-contract"] = default
            if function == "ab-replace":
                reason = self.statements["ab-replace"]
                header = {"id": "header-crc", "kind": "preserve", "reason": reason}
                document["integrity"] = [header | {"sources": ["reference-base"]}]
            result[f"rules/{rule}.yaml"] = document
        return result

    def _naming(self, function: str) -> list[dict[str, Any]]:
        refs = self.compat["naming-refs"]
        if function == "ab-merge":
            locked = self.shared["naming"]["locked"]
            return [
                self._output_name("ab-merge", refs["ab-merge"]),
                *(self._output_name(key, key) for key in locked),
            ]
        template = self.target.names["ctrlram-replace"]
        ics = dict.fromkeys(layout.ic for layout in self.layouts() if layout.function == function)
        return [  # a CtrlRAM Replace name holds no run-time token: the IC is filled in here
            {
                "template": _fill(template, ic=ic.removeprefix("NT")),
                "locked": function in self.compat.get("locked-names", []),
                "tokens": [],
                "id": refs[ic],
            }
            for ic in ics
        ]

    def _output_name(self, key: str, naming_id: str) -> dict[str, Any]:
        """An output name the loader fills at run time, one token per {placeholder}."""
        template = self.target.names[key]
        locked = self.shared["naming"]["locked"].get(key)
        tokens = []
        for token in sorted(set(re.findall(r"\{([^}]*)\}", template))):
            if fact := self.shared["naming"]["tokens"].get(token):
                record = {"id": token, "fact": fact, "missing": "reject"}
                if not locked:  # today's file states the source kind only on editable names
                    record["source-kind"] = "unspecified"
            else:  # a version read from a file: dp-a, tp-b, ...
                missing = {"text": self.target.names["unknown"][token.split("-")[0]]}
                record = {"id": token, "fact": "unspecified", "missing": missing}
            tokens.append(record)
        return {
            "template": template,
            "locked": bool(locked),
            "tokens": tokens,
            "id": naming_id,
            "rule-id": locked["rule-id"] if locked else None,
            "artifact-type": locked["artifact-type"] if locked else "unspecified",
            "invalid-characters": "reject",
        }

    def _contract_files(self, function: str) -> list[tuple[InputRule, str, bool]]:
        """The files one function takes: (shared rule, slot id, required)."""
        merged = self.target.merge_inputs.get(function)
        files = []
        for rule in self.input_rules:
            replaces = rule.kind in REPLACE_CLASSES
            if merged is None and replaces:
                files.append((rule, rule.name, rule.required))
            elif merged is not None and rule.name in merged:
                files.append((rule, f"{rule.name}-input", merged[rule.name]))
        return files

    def _ctrlram_plan(
        self, plan_id: str, mappings: list[Any], settings: list[Any], steps: list[Any]
    ) -> dict[str, Any]:
        """A plan that edits a copy of the reference image."""
        files = [slot for _, slot, _ in self._contract_files("ctrlram-replace")]
        return {
            "id": plan_id,
            "kind": "ctrlram-replace",
            "uses-inputs": files,
            "initial": {"kind": "clone", "input": files[0], "length": {"extent": "output"}},
            "settings": settings,
            "user-mappings": mappings,
            "option-defaults": [],
            "pre": [],
            "steps": steps,
            "post": [],
        }

    def _plans(self, function: str) -> list[dict[str, Any]]:
        if function == "ab-merge":
            return [self._ab_merge_plan()]
        if function == "ab-replace":
            banks = self.shared["ab-banks"]
            if banks["default"] not in self.target.ab_banks:
                raise ValueError(f"on-ab-image.banks lacks {banks['default']}")
            setting = {"id": banks["setting"], "type": "choice", "default": banks["default"]}
            setting["values"] = self.target.ab_banks
            plans = []
            for suffix, choices in self._bank_layouts():
                plan_id = _fill(self.compat["plans"][function], banks=suffix)
                plan = self._ctrlram_plan(plan_id, [], [setting], [])
                if self.target.combine_mode:
                    plan["pre"] = [self._blank_combiner_work()]
                    writes_b = any(choice != "a" for choice in choices)
                    plan["post"] = [
                        {
                            "kind": "copy",
                            "id": step_id,
                            "overlap": "replace-existing",
                            "from": {"space": source, "region": f"slice-post-{step_id}-from-{source}"},
                            "to": {"space": to, "region": f"slice-post-{step_id}-to-{to}"},
                        }
                        for step_id, source, to, _ in (self._combine_copies()[1] if writes_b else [])
                    ]
                plans.append(plan)
            return plans
        plans = []
        for layout in self.layouts():
            if layout.function != function or layout.view != self._views()[0]:
                continue
            editable = self._editable_rows(layout.shape)
            allowed = [row.name for row in editable if row.rule == "replace"]
            mapping = {
                "input": "ctrlram-source",
                "root": "flash-image",
                "allowed-regions": allowed,
                "overlap": "reject",
                "length-policy": "exact",
                "on-protected": "enforce",
            }
            step = {
                "kind": "integrity",
                "id": f"postbuild-{layout.shape}",
                "run": f"{self._run(layout.ic, layout.shape)}-for-{layout.id}",
            }
            plan_id = _fill(self.compat["plans"][function], layout=layout.id)
            plans.append(self._ctrlram_plan(plan_id, [mapping], [], [step]))
        return plans

    def _ab_merge_plan(self) -> dict[str, Any]:
        files = self._contract_files("ab-merge")
        optional = {rule.name for rule, _, required in files if not required}
        relocated: list[str] = []
        steps: list[dict[str, Any]] = []
        for step in self.target.ab_steps:
            source, name = step.source, step.name
            if step.operation == "relocate":
                relocated.append(source)
                space = f"{source}-work"
                instances = self.compat.get("bank-instances", ["a-bank", "b-bank"])
                for part in self.compat["relocation-parts"]:
                    step_id = self._ab_step_id(f"relocate-{name}-{part}")
                    region = f"slice-steps-{step_id}"
                    steps.append(
                        {
                            "kind": "transform",
                            "id": step_id,
                            "overlap": "reject",
                            "from": {"space": space, "region": f"{region}-from-{space}"},
                            "to": {"space": space, "region": f"{region}-to-{space}"},
                            "addend": step.shift,
                            "encoding": "u32le",
                            "addend-source": {
                                "kind": "region-instance-delta",
                                "source-region-instance": instances[0],
                                "target-region-instance": instances[1],
                            },
                        }
                    )
                continue
            if step.operation == "windows":
                given = _present(f"{source}-input")
                for window, _, _, *count in self.target.windows:  # count: written for that many
                    ics = [{"fact": "tp-ic-count", "kind": "equals", "equals": n} for n in count]
                    steps.append(
                        {
                            "kind": "copy",
                            "id": f"copy-{window}",
                            "when": [given, *ics] if ics else given,
                            "overlap": "replace-existing",
                            "from": {"space": f"{source}-input", "region": window},
                            "to": {"space": "output-image", "region": window},
                        }
                    )
                continue
            space = f"{source}-work" if source in relocated else f"{source}-input"
            step_id = self._ab_step_id(f"copy-{name}")
            record: dict[str, Any] = {"kind": "copy", "id": step_id}
            if source in optional:
                record["when"] = _present(f"{source}-input")
            # the whole-image copy writes first; every later one writes over it
            record["overlap"] = "reject" if step.where == "ab-image" else "replace-existing"
            source_region = f"slice-steps-{step_id}-from-{space}"
            to = f"slice-steps-{step_id}-to-output-image"
            if step.where == "ab-image":
                source_region = self.compat.get("whole-image-region", source_region)
                to = self.compat.get("whole-image-region", to)
            record["from"] = {"space": space, "region": source_region}
            record["to"] = {"space": "output-image", "region": to}
            steps.append(record)
        layout = self._layout("ab-merge", self.target.ics[0]).id
        banks, back = self._combine_copies()
        around = [
            {
                "kind": "copy",
                "id": step_id,
                "overlap": "reject" if source == "output-image" else "replace-existing",
                "from": {"space": source, "region": f"slice-steps-{step_id}-from-{source}"},
                "to": {"space": to, "region": f"slice-steps-{step_id}-to-{to}"},
            }
            for step_id, source, to, _ in banks + back
        ]
        if banks:
            run = self.compat["combine"]["run"]
            integrity = {"kind": "integrity", "id": f"run-{run}", "run": f"{run}-for-{layout}"}
            steps += around[: len(banks)] + [integrity] + around[len(banks) :]
        work = [
            {
                "kind": "initialize",
                "to": f"{source}-work",
                "initial": {
                    "kind": "clone",
                    "input": f"{source}-input",
                    "length": {"extent": f"{source}-work-length"},
                },
            }
            for source in relocated
        ]
        if self.target.combine_mode:
            work.insert(0, self._blank_combiner_work())
        initial: dict[str, Any] = {"kind": "blank", "length": {"extent": "output"}}
        if seed := self.compat.get("ab-seed"):  # the DP AB file sets the output size
            initial |= {"input": f"{seed}-input", "root": "ab-image"}
            initial["size-without-source"] = {"extent": "output"}
        return {
            "id": _fill(self.compat["plans"]["ab-merge"], layout=layout),
            "kind": "ab-merge",
            "uses-inputs": [f"{name}-input" for name in self.target.merge_inputs["ab-merge"]],
            "initial": initial,
            "settings": [],
            "user-mappings": [],
            "option-defaults": [],
            "pre": work,
            "steps": steps,
            "post": [],
            "require-addend-source": True,
        }

    # ------------------------------------------------------------ view contracts
    def _contracts(
        self, function: str, members: Sequence[Family] = ()
    ) -> list[dict[str, Any]]:
        """One contract per profile the rules file names. The base is written in full and
        comes first; each other one states only what differs from it."""
        members = members or [self]
        stated = self.compat["rule-contracts"][function]
        named = [
            contract
            for member in members
            for key in RULE_CONTRACTS[function]
            for contract in member.compat["contracts"].get(key, {}).values()
        ]
        ids = list(dict.fromkeys([stated["base"], stated.get("default", stated["base"]), *named]))
        owners: dict[str, tuple[Family, str, str]] = {}
        for member in members:
            for ic in member.target.ics:
                if function == "ab-merge":
                    owners[member._profile(function, ic)] = (member, ic, "")
                    continue
                for shape in member.target.counts:
                    owners[member._profile("ctrlram-replace", ic, shape)] = (member, ic, shape)
        untaken: dict[str, list[str]] = {}  # the files an AB Merge variant of it does not take
        for member in members if function == "ab-merge" else []:
            for ic in member.target.ics:
                for fw, variant in member.target.ab_variants.items():
                    stated_name = member.compat.get("merge-contracts", {}).get(fw)
                    name = stated_name or member._contract(function, ic)
                    owners[name] = (member, ic, "")
                    untaken[name] = variant.get("without", [])
                    if name not in ids:
                        ids.append(name)
        full = {}
        for name in ids:
            member, ic, shape = owners[name]
            full[name] = member._contract_parts(function, ic, shape, untaken.get(name, []))
        base = full[stated["base"]]

        def restated(name: str) -> list[str]:  # parts today's file states although unchanged
            return owners[name][0].compat.get("contract-restates", {}).get(name, [])

        return [
            {"id": stated["base"], **base},
            *(
                {
                    "id": name,
                    "extends": stated["base"],
                    **{
                        key: full[name][key]
                        for key in CONTRACT_PARTS
                        if full[name][key] != base[key] or key in restated(name)
                    },
                }
                for name in ids[1:]
            ),
        ]

    def _contract_parts(
        self, function: str, ic: str, shape: str, untaken: Sequence[str] = ()
    ) -> dict[str, list[Any]]:
        proof = self.evidence("ctrlram-replace", ic, "single")  # today's files cite this run
        inputs = self._contract_inputs(function, proof[0], untaken)
        # AB Replace's contracts carry the access rows and views of AB Merge, as today's file does
        access, views = (
            self._ctrlram_access(ic, shape) if function == "ctrlram-replace" else self._ab_access()
        )
        return inputs | {"access": access, "views": views}

    def _contract_inputs(
        self, function: str, evidence: str, untaken: Sequence[str] = ()
    ) -> dict[str, list[Any]]:
        """The inputs, bindings and groups of one contract. ``evidence`` backs a truncation."""
        slot_facts = self.shared["slot"]
        inputs, bindings = [], []
        groups: dict[str, list[str]] = {}
        for rule, slot, required in self._contract_files(function):
            if rule.name in untaken:
                continue
            many = rule.name in self.shared["many-files"]
            length: dict[str, Any] = {"kind": LENGTH_RULES[rule.length]}
            if length["kind"] == "bounded":
                length |= {
                    "minimum-bytes": _hex(1),
                    "maximum-bytes": _hex(slot_facts["unbounded-max"]),
                }
            normalization: dict[str, str] = {"kind": "none"}
            action, *warning = rule.too_long.split()
            if action == "truncate":
                normalization = {
                    "kind": "truncate-ctrlram",
                    "warning-issue-code": warning[-1],
                    "evidence-ref": evidence,
                }
            inputs.append(
                {
                    "slot-id": slot,
                    "role": rule.name,
                    "artifact-class": self.compat.get("contract-classes", {}).get(rule.kind, rule.kind),
                    "required": required,
                    "cardinality": CARDINALITY[many, required],
                    "accepted-extensions": slot_facts["accepted-extensions"],
                    "acceptance": {"length-rule": length, "normalization": normalization},
                }
            )
            space, policy = (f"{slot}-template", "per-binding") if many else (slot, "singleton")
            bindings.append({"space": space, "input": slot, "policy": policy})
            if not required:
                groups.setdefault(slot_facts["optional-groups"][rule.kind], []).append(slot)
        return {
            "inputs": inputs,
            "bindings": bindings,
            "groups": [
                {"id": group, "inputs": slots, "min": 0, "max": 1, "applicable": slots}
                for group, slots in groups.items()
            ],
        }

    def _ab_access(self) -> tuple[list[dict[str, str]], list[dict[str, str]]]:
        refusal = self.compat["texts"]["refusal"]
        code = next(row.name for row in self.target.dp_ab if row.owner == "tp")
        codes = [code.replace("X", "a"), code.replace("X", "b")]
        # a Combiner run reads both banks, and each range is then named on its own
        combined = bool(self.target.combine_mode)
        banks = ["a-bank", "b-bank"] if combined else []
        access = [
            {
                "region": region,
                "access": "explicit-range" if combined or region == "ab-image" else "whole",
                "reason": refusal[region],
            }
            for region in ["ab-image", *banks, *codes]
        ]
        views = []
        for step in self.target.ab_steps:
            if step.operation != "copy":
                continue
            letter = AB_DESTINATIONS[step.where]
            region = code.replace("X", letter) if letter else "ab-image"
            if not letter:
                space = f"{step.source}-input"
                views.append({"id": f"{step.source}-source", "space": space, "region": region})
            view = f"{region if combined and letter else step.source}-output"
            views.append({"id": view, "space": "output-image", "region": region})
        for bank in banks:
            views.append({"id": f"{bank}-output", "space": "output-image", "region": bank})
        for word, at in self.target.taken_back.items():  # what the run writes back into bank B
            view = {"id": f"b-header-{word}-output", "space": "output-image", "region": codes[1]}
            views.append(view | {"offset": _hex(at - self.target.tp_start), "length": _hex(4)})
        return access, views

    def _ctrlram_access(
        self, ic: str, shape: str
    ) -> tuple[list[dict[str, str]], list[dict[str, str]]]:
        rows = self._editable_rows(shape)
        access = [
            {
                "region": row.name,
                "access": "explicit-range" if row.rule == "replace" else "hidden",
                "reason": self._refusal(ic, shape, row),
            }
            for row in rows
        ]
        renamed = self.compat["renamed-ids"]
        views = [{"id": "processor-image", "space": "output-image", "region": "flash-image"}]
        for row in rows:
            if (row.kind, row.rule) == ("ctrlram", "tool"):  # kept bytes are no output of their own
                continue
            view = f"{row.name}-output"
            views.append(
                {"id": renamed.get(view, view), "space": "output-image", "region": row.name}
            )
        return access, views

    def _refusal(self, ic: str, shape: str, row: Row) -> str:
        """The sentence shown when an edit of this area is refused."""
        texts, shared = self.compat["texts"], self.shared["refusal-text"]
        special = texts["refusal-special"]
        key = special.get(f"{ic}-{shape}.{row.name}") or special.get(
            f"{self.target.chips[ic].fw[shape]}-{shape}.{row.name}"
        )
        if key is None and row.name in texts["refusal"]:
            template = texts["refusal"][row.name]
        else:
            if key is None:
                kinds = ("header-dlm-crc", "header-crc")
                key = next((kind for kind in kinds if row.name.startswith(kind)), None)
                key = key or ("ctrlram" if row.name.endswith("-ctrlram") else row.name)
            template = shared[key] if key in shared else texts["refusal"][key]
        length = _hex(row.end - row.start)
        return _fill(template, len=length, **{"dlm-crc-count": texts["dlm-crc-count"]})

    # ------------------------------------------------------------ route catalog
    def route_documents(self) -> dict[str, dict[str, Any]]:
        """One catalog file per IC, by path below profiles/ic-files."""
        result = {}
        orders = self.compat["route-order"]
        for ic in self.target.ics:
            routes = {
                flow: [
                    view._merge_route(flow, ic, fws)
                    for view in self._merge_views(flow)
                    for fws in view._route_variants(flow)
                ]
                for flow in self.target.merge_inputs
            }
            if self.target.customized:
                routes["customized-merge"] = [self._customized_route(ic)]
            for shape in self.target.counts:
                routes[f"ctrlram-{shape}"] = [
                    # today's catalogs list the full-flash route first
                    self._ctrlram_route(ic, shape, view) for view in reversed(self._views())
                ]
                if self.target.ab_banks:
                    routes[f"ab-ctrlram-{shape}"] = [self._ab_ctrlram_route(ic, shape)]
            order = orders.get(ic, orders["default"])
            parts = order if isinstance(order[0], list) else [order]  # one list per part file
            if sorted(name for part in parts for name in part) != sorted(routes):
                raise ValueError(f"route-order of {ic} must name each of {sorted(routes)} once")
            for number, part in enumerate(parts, 1):
                result[f"catalog/routes-{ic.lower()}-part{number}.yaml"] = {
                    "schema-version": self.shared["schema-version"],
                    "routes": [route for name in part for route in routes[name]],
                }
        return result

    def _route(
        self,
        ic: str,
        workflow: str,
        count_variant: str,
        map_variant: str,
        profiles: list[dict[str, Any]],
        selections: list[dict[str, Any]],
        *,
        request: Iterable[str] = (),
        discriminators: Iterable[str] = (),
        publication: dict[str, Any] | None = None,
    ) -> dict[str, Any]:
        route_id = _route_id(ic, workflow, count_variant, map_variant)
        pins = self.pins["plan-fingerprint"].get(route_id, [])
        if len(pins) != len(selections):
            raise ValueError(f"pins: {route_id} has {len(pins)} of {len(selections)} fingerprints")
        record = {
            "route-id": route_id,
            "ic": ic,
            "workflow": workflow,
            "ic-count-variant": count_variant,
            "map-variant": map_variant,
            "request-facts": list(request),
            "discriminator-facts": list(discriminators),
            "profiles": profiles,
            "selections": [
                selection | {"v2-plan-fingerprint": pin} for selection, pin in zip(selections, pins)
            ],
        }
        return record if publication is None else record | {"dynamic-publication": publication}

    def _selection(
        self, binding: str, layout: str, rule: str, plan: str, facts: dict[str, Any]
    ) -> dict[str, Any]:
        return {
            "file": f"ic/{self.target.ics[0].lower()}.yaml",
            "binding": binding,
            "layout": layout,
            "rule": rule,
            "plan": plan,
            "facts": facts,
        }

    def _profile_record(
        self,
        profile_id: str,
        version: str,
        workflow: str,
        ic: str,
        metadata: list[dict[str, Any]],
        blockers: list[dict[str, Any]] | None = None,
    ) -> dict[str, Any]:
        return {
            "profile-id": profile_id,
            "profile-version": version,
            "promotion": {"stage": self.target.status[workflow], "blockers": blockers or []},
            "evidence-refs": self.evidence(workflow, ic),
            "source-envelope-scope": self.shared["route"]["source-envelope-scope"],
            "metadata-plan": metadata,
        }

    def _merge_profile(
        self, workflow: str, ic: str, fws: list[str] | None = None
    ) -> dict[str, Any]:
        record = self._profile_record(
            self._profile(workflow, ic),
            self.target.versions[workflow],
            workflow,
            ic,
            self._metadata_plan(workflow, ic, fws),
        )
        # a DP file (DP AB: the seed) of another length is accepted
        if {"ab-merge": "ab-seed", "standard-merge": "other-dp-lengths"}[workflow] in self.compat:
            record["source-envelope-scope"] = "profile"
        if workflow == "ab-merge":
            record["ab"] = {"fully-symmetric": self.target.fully_symmetric}
        return record

    def _metadata_source(self, workflow: str) -> dict[str, str]:
        """The family document a merge reads its metadata from."""
        owner = self._documents_owner()
        return owner._source(owner._merge_document(workflow))

    def _read_evidence(self, use: str) -> list[str]:
        return self.read_evidence.get(use, [])

    def _metadata_plan(
        self, workflow: str, ic: str, fws: list[str] | None = None
    ) -> list[dict[str, Any]]:
        """What the app reads from each input file of a merge, use by use, then file by file."""
        source = self._metadata_source(workflow)
        skips = self.target.chips[ic].skips if workflow == "standard-merge" else []
        entries = []
        wanted = [item for item in self.reads if item.function == workflow]
        fws = fws or self.merge_variants(workflow)
        for fw, item in ((fw, item) for fw in fws for item in wanted):
            if item.structure in skips or item.structure not in self.target.fields:
                continue
            map_source = source | {"map": self.map_variant(workflow, ic, fw=fw)}
            for use in item.uses:
                meaning = self.uses[use]
                if not meaning.get("routes", True):  # a binding of the layout only
                    continue
                evidence = self._read_evidence(use)
                if item.structure == "tp-flash-header":
                    evidence = self.compat.get("header-read-evidence") or (
                        self.evidence(workflow, ic) + self._read_evidence("tp-flash-header")
                    )
                for file in item.files:
                    banked = workflow == "ab-merge" and file.startswith("tp-")
                    word = f"tp{file.removeprefix('tp-')}" if banked else ""
                    if word:
                        template = self.structures[item.structure]["ab"]
                        name = _fill(template, **{"tpa|tpb": word, "tp-a|tp-b": file})
                    else:
                        name = self.field_id(item.structure)
                    field = self.target.fields[item.structure]
                    space = f"{file}-input"
                    renamed = "binding-names-in-routes" in self.compat
                    bound = self.compat["binding-names"].get(name, name) if renamed else name
                    purposes = meaning["purposes"]
                    if workflow == "standard-merge":  # this read also picks the map
                        if item.structure in self.compat.get("map-selection", []):
                            purposes = ["map-resolution", *purposes]
                    entries.append(
                        {
                            "binding-id": self._binding(use, field, bound, space, word)["id"],
                            "map-source": map_source,
                            "target-references": self._target_references(field, meaning),
                            "evidence-refs": evidence,
                            "space-id": space,
                            "structure-id": name,
                            "purposes": purposes,
                        }
                    )
        # variants of one map read the same things
        return list({(e["binding-id"], e["map-source"]["map"]): e for e in entries}.values())

    def _merge_trace(self, workflow: str, ic: str) -> dict[str, Any]:
        """The operations a report lists, and the content checks of Standard Merge."""
        texts = self.compat["texts"]
        words = texts.get("report-words", {}).get(ic, {})
        standard = workflow == "standard-merge"
        operations: list[tuple[str, str]] = []
        tens: set[str] = set()  # numbered in tens: they stay in the hundred of the step before
        for step in self.target.standard_steps if standard else self.target.ab_steps:
            if step.operation == "windows":
                for window, _, _, *count in self.target.windows:
                    if standard and not count:  # the backup windows are AB Merge only
                        continue
                    kind = f"copy-{step.name}{'-counted' if count else ''}"
                    kind = f"standard-{kind}" if standard else kind
                    operations.append((f"copy-{window}", texts["report"][kind]))
                    tens |= set() if standard else {f"copy-{window}"}
            elif step.operation == "relocate":
                operations += [
                    (
                        self._ab_step_id(f"relocate-{step.name}-{part}"),
                        _fill(texts["report"]["relocate"], part=word),
                    )
                    for part, word in self.compat["relocation-parts"].items()
                ]
            else:
                if step.where == "dp-container":
                    key = f"copy-{step.where}"
                elif step.operation == "replace":
                    word = self.compat.get("step-words", {}).get("replace", "replace")
                    key = f"{word}-{step.name}"
                else:
                    key = f"copy-{step.name}"
                name = key if standard else self._ab_step_id(key)
                operations.append((name, _fill(texts["report"][key], **words)))
        banks, back = ([], []) if standard else self._combine_copies()
        if banks:
            run = self.compat["combine"]["run"]
            names = [item[0] for item in banks] + [f"run-{run}"] + [item[0] for item in back]
            operations += [(name, texts["report"][name]) for name in names]
        tens |= {item[0] for item in back[1:]}  # the words taken back are one step
        numbers: list[int] = []
        for name, _ in operations:
            last = numbers[-1] if numbers else 0
            numbers.append(last + 10 if name in tens else last - last % 100 + 100)
        return {
            "operations": [
                {"operation-id": name, "sequence": number, "reason": reason}
                for number, (name, reason) in zip(numbers, operations, strict=True)
            ],
            "validations": [
                {
                    "rule-id": f"{source}-content-plausibility",
                    "issue-code": f"{source.upper()}_UNIFORM_CONTENT_WARNING",
                    "view-id": self.compat.get("content-views", {}).get(source, f"{source}-source"),
                }
                for source in (self.target.warn_if_uniform if standard else [])
            ],
        }

    def _merge_blockers(self, workflow: str, ic: str) -> list[dict[str, Any]]:
        """What keeps a merge profile from support; only an unproven family states any."""
        return self._stated_blockers(workflow, ic)

    def _stated_blockers(self, workflow: str, ic: str) -> list[dict[str, Any]]:
        sentences = self.compat["blocker-sentences"].get(workflow, {})
        return [
            {
                "blocker-id": blocker,
                "kind": sentences[blocker][0],
                "reason": sentences[blocker][1],
                # a third entry: the refs today's file gives this blocker, else the profile's
                "evidence-refs": (sentences[blocker][2:] or [self.evidence(workflow, ic)])[0],
            }
            for blocker in self.target.blocked_by.get(workflow, [])
        ]

    def _route_variants(self, workflow: str) -> list[list[str]]:
        """The variants each route of a merge covers. Where the DP file is the whole flash, each
        flash size is a route of its own."""
        fws = self.merge_variants(workflow)
        split = workflow == "standard-merge" and self.target.container
        return [[fw] for fw in fws] if split else [fws]

    def _route_name(self, workflow: str, ic: str, fws: list[str]) -> tuple[str, str]:
        """(IC-count variant, map variant) in a merge route's id."""
        count, shape = "selector-free", self.target.ab_shape
        if len(fws) == 1:
            route_map = self.map_variant(workflow, ic, fw=fws[0])
        else:
            route_map = self._route_map(workflow, ic)
        if workflow == "ab-merge" and shape:  # the AB map depends on the IC count
            counts = self.target.ab_counts[shape]
            open_ended = self.target.open_ab and shape == "cascade"
            count = f"{counts[0]}-plus-ic" if open_ended else f"{counts[0]}-ic"
        return count, route_map

    def _merge_route(
        self, workflow: str, ic: str, fws: list[str] | None = None
    ) -> dict[str, Any]:
        profile = self._profile(workflow, ic)
        fws = fws or self.merge_variants(workflow)
        files = self._contract_files(workflow)
        optional = [slot for _, slot, required in files if not required]
        size = self.target.bank if workflow == "standard-merge" else self.target.image
        steps = self.target.standard_steps if workflow == "standard-merge" else self.target.ab_steps
        windowed = [f"{step.name}-input" for step in steps if step.operation == "windows"]
        # one selection with every file, and one without the optional ones; then both again
        # with a file that is copied in windows
        chosen = [[slot for _, slot, _ in files if slot not in windowed]]
        if set(optional) - set(windowed):
            chosen.append([slot for _, slot, required in files if required])
        chosen += [slots + windowed for slots in chosen] if windowed else []
        unstated = self.compat.get("unstated-facts", [])
        selections = []
        choices = {
            (fw, number): choice
            for fw in fws
            for number, choice in enumerate(self._merge_selections(fw, chosen, size))
        }
        # [variant, 0: every file | 1: without the optional ones], where today's route differs
        for fw, number in self.compat.get("route-selections", {}).get(workflow, choices):
            facts, slots = choices[fw, number]
            if set(windowed) & set(slots):  # the windows are chosen by TP IC count
                counts = (row[3] for row in self.target.windows if row[3:])
                facts = facts | {"tp-ic-count": min(counts)}
            layout = self._layout(workflow, ic, fw=fw).id
            selections.append(
                self._selection(
                    self._bound(profile, workflow, ic, fw),
                    layout,
                    self.compat["rule-files"][workflow],
                    _fill(self.compat["plans"][workflow], layout=layout),
                    {k: v for k, v in facts.items() if k not in unstated}
                    | {slot: "selected" if slot in windowed else "present" for slot in slots},
                )
            )
        record = self._merge_profile(workflow, ic, fws)
        record["promotion"]["blockers"] += self._merge_blockers(workflow, ic)
        record["static-trace"] = self._merge_trace(workflow, ic)
        count, route_map = self._route_name(workflow, ic, fws)
        return self._route(
            ic,
            workflow,
            count,
            route_map,
            [record],
            selections,
            discriminators=[
                *self._merge_discriminators(fws),
                *sorted(optional, key=lambda slot: slot in windowed),
            ],
        )

    def _merge_discriminators(self, fws: list[str]) -> list[str]:
        branches = any(fw in self.target.variants for fw in fws)
        picked = [self.target.ab_needs] if any(fw in self.target.ab_variants for fw in fws) else []
        return [f"fields.{name}" for name in ([self.target.needs] if branches else []) + picked]

    def _merge_selections(
        self, fw: str, chosen: list[list[str]], size: int
    ) -> list[tuple[dict[str, Any], list[str]]]:
        """(facts, files taken) of each selection of one variant."""
        branches = self.target.variants | self.target.ab_variants
        if fw and fw not in branches:  # a flash size: only the files that reach it
            sources = {f"{source}-input" for source in self._sources(fw)}
            facts = {"ic-count": self.target.min_count, "reference-base.length": self.sized_bank(fw)}
            windowed = [slots for slots in chosen[1:] if set(slots) - set(chosen[0])]
            return [(facts, [s for s in x if s in sources]) for x in (chosen[0], *windowed)]
        facts: dict[str, Any] = {"ic-count": self.target.min_count}
        facts["reference-base.length"] = size
        if fw in self.target.ab_variants:
            facts[f"fields.{self.target.ab_needs}"] = self.target.ab_variants[fw]["equals"]
        elif fw:
            facts[f"fields.{self.target.needs}"] = self.target.variants[fw]["from"]
        return [(facts, slots) for slots in chosen]

    def _count_variant(self, shape: str) -> str:
        counts = self.target.counts[shape]
        return f"{counts[0]}-ic" if len(counts) == 1 else f"{counts[0]}-{counts[-1]}-ic"

    def _replace_profile(self, ic: str, shape: str) -> dict[str, Any]:
        record = self._profile_record(
            self._profile("ctrlram-replace", ic, shape),
            self.target.versions[shape],
            "ctrlram-replace",
            ic,
            [],
        )
        record["evidence-refs"] = self.evidence("ctrlram-replace", ic, shape)
        return record | {"ic-number-input-mode": f"{shape}-selector"}

    def _replace_facts(self, shape: str, size: int) -> dict[str, Any]:
        return {
            "reference-base": "present",
            "ctrlram-source": "present",
            "ic-count": self.target.counts[shape][0],
            "reference-base.length": size,
            f"fields.{self.target.needs}": self.target.needs_version,
        }

    def _publication(self, ic: str, function: str, shape: str = "") -> dict[str, Any]:
        """The Standard Merge route a CtrlRAM Replace result links back to, and how."""
        kind = self.compat["publishes"][ic].get(function)
        flash = self.compat.get("publishes-flash", {}).get(ic, {}).get(shape, "")
        if self.target.container:  # each flash size is a Standard Merge route of its own
            flash = flash or next(iter(self._standard_variants()))
        map_id = self.map_variant("standard-merge", ic, fw=flash)
        route_map = map_id if flash else self._route_map("standard-merge", ic)
        link = {
            "route-id": _route_id(ic, "standard-merge", "selector-free", route_map),
            "map-id": map_id,
        }
        return {
            f"{name}-routes": [link] if name == kind else []
            for name in ("report-metadata", "memory-layout")
        }

    def _ctrlram_route(self, ic: str, shape: str, view: str) -> dict[str, Any]:
        profile = self._replace_profile(ic, shape)
        reason = self.shared["report-text"][f"postbuild-{shape}"]
        profile["static-trace"] = {
            "operations": [
                {
                    "operation-id": f"postbuild-{shape}",
                    "sequence": LAST_SEQUENCE,
                    "reason": _fill(reason, **self.compat["texts"]["report-words"][ic]),
                }
            ],
            "validations": [],
        }
        count = self.target.counts[shape][0]
        layout = self._layout("ctrlram-replace", ic, shape, count, view=view).id
        run = self._layout("ctrlram-replace", ic, shape, count).id  # every view runs its plan
        selection = self._selection(
            self._ctrlram_rule_id(ic, shape, view),
            layout,
            self.compat["rule-files"]["ctrlram-replace"],
            _fill(self.compat["plans"]["ctrlram-replace"], layout=run),
            self._replace_facts(shape, self._view_size(view)),
        )
        return self._route(
            ic,
            "ctrlram-replace",
            self._count_variant(shape),
            self.map_variant("ctrlram-replace", ic, shape, view=view),
            [profile],
            [selection],
            publication=self._publication(ic, "ctrlram", shape),
        )

    def _ab_ctrlram_route(self, ic: str, shape: str) -> dict[str, Any]:
        """CtrlRAM Replace on an AB image: the AB Merge profile reads it, CtrlRAM's edits it."""
        view = self._replace_view(self.target.counts[shape][0])
        setting = f"setting.{self.shared['ab-banks']['setting']}"
        merge = view._merge_profile("ab-merge", ic)
        merge["promotion"]["blockers"] += view._merge_blockers("ab-merge", ic)
        unread = self.compat.get("unlisted-inputs", {}).get("ab-replace", [])
        merge["metadata-plan"] = [
            entry
            for entry in merge["metadata-plan"]
            if entry["space-id"].removesuffix("-input") not in unread
        ]
        selections = [
            self._selection(
                self._ab_replace_rule_id(ic, shape),
                layout,
                self.compat["rule-files"]["ab-replace"],
                _fill(self.compat["plans"]["ab-replace"], layout=layout, banks=banks),
                self._replace_facts(shape, view.target.image) | {setting: choice},
            )
            for choice, layout, banks in self._choice_layouts(ic, shape)
        ]
        fw = self.target.chips[ic].fw[shape]
        composite = self.compat["id-templates"]["profile"]["ab-ctrlram"]
        publication = self._publication(ic, "on-ab-image", shape) | {
            "composite-profile-id": _fill(composite, ic=ic.lower(), fw=fw, shape=shape),
            "composite-profile-version": self.target.on_ab_version,
        }
        return self._route(
            ic,
            "ctrlram-replace",
            self._count_variant(shape),
            view.map_variant("ab-merge", ic),
            [merge, self._replace_profile(ic, shape)],
            selections,
            publication=publication,
        )

    def _customized_route(self, ic: str) -> dict[str, Any]:
        workflow = "customized-merge"
        blockers = self._stated_blockers(workflow, ic)
        templates = self.compat["id-templates"]
        profile = self._profile_record(
            _fill(templates["profile"][workflow], ic=ic.lower()),
            self.target.versions[workflow],
            workflow,
            ic,
            [],
            blockers,
        )
        rule = self.shared["customized-merge"]
        layout = self.logical_output["layout"]
        fact = f"setting.{self.logical_output['size']['setting']}"
        selection = self._selection(
            rule["rule"],
            layout,
            rule["rule"],
            f"{rule['rule']}-for-{layout}",
            {"ic-count": self.target.min_count, fact: _hex(rule["probe-length"])},
        )
        family = self._shared_source()["family"]
        return self._route(
            ic,
            workflow,
            "not-applicable",
            templates["map-variant"][workflow],
            [profile],
            [selection],
            request=[fact],
            publication={"logical-family-id": family},
        )

    # ------------------------------------------------------------ definitions
    def definition_documents(self) -> dict[str, dict[str, Any]]:
        """The field read out of each FWConfig backup envelope, by path below profiles/ic-files."""
        needs = self.target.needs
        if not self.target.counts:  # only CtrlRAM Replace reads an envelope
            return {}
        projection = self.shared["projections"][needs]
        result = {}
        for ic in self.target.ics:
            envelope = self.target.envelope(ic).layout
            name = f"field-{needs}-from-{envelope}"
            result[f"definitions/{name}.yaml"] = {
                "schema-version": self.shared["schema-version"],
                "definition": name,
                "kind": "projection",
                "from-fields": [f"{envelope}.{field}" for field in projection["from"]],
                "decoder": projection["decoder"],
                "target": projection["target"],
            }
        return result


def _with_family_runs(authored: list, family: str, few: list, many: list) -> list:
    """Place a family's runs where the tool file has always listed them.

    The runs for up to two chips sit at the family's chip number; those for more chips are at the end.
    """
    repeated = sorted({run["id"] for run in authored} & {run["id"] for run in few + many})
    if repeated:
        raise ValueError(f"tool runs are built from the target files; remove them from {TOOL_FILE}: "
                         f"{', '.join(repeated)}")
    at = next((index for index, run in enumerate(authored) if run["id"] > family), len(authored))
    return authored[:at] + few + authored[at:] + many


def header(relative: str) -> bytes:
    """The comment lines on top of a built document."""
    source = "# NFC 1.3.0 g.1 IC source. No firmware execution or byte-parity claim.\n"
    second = {
        "parts": "# Shared records. Includes select named records; no override or deep merge.\n",
        "rules": "# Plans are complete named rule declarations; IC variants return layout names only.\n",
        "definitions": "# Local $self space is rebound to the located field id; no IC addresses are stored here.\n",
    }
    folder = relative.split("/")[0]
    if folder == "catalog":
        return b""
    return (source + second.get(folder, "")).encode("utf-8")


def render_built_documents(tree: Path, targets: Path = ROOT, shared: bool = True) -> dict[str, bytes]:
    """The files a build writes into ``tree``. Only the tool file has an authored copy."""
    rendered = {}
    for relative, value in built_documents(tree, targets, shared).items():
        path = tree / relative
        if relative == TOOL_FILE:  # keeps its authored header lines
            start = path.read_bytes()
        elif path.exists():
            raise ValueError(f"{relative} is built from {targets}; remove the hand-written copy")
        else:
            start = header(relative) + b"[]\n"
        document = YamlDocument(relative, start)
        document.root = node_from(value)
        rendered[relative] = document.render()
    return rendered


def _with_shared_ctrlram(data: dict[str, Any], root: Path) -> dict[str, Any]:
    """"ctrlram-replace: {same-map-as: <family>}" takes that family's TP work size, TP rows,
    CtrlRAM Replace facts and Combiner steps. Nothing else is inherited."""
    other = (data.get("ctrlram-replace") or {}).get("same-map-as")
    if not other:
        return data
    source = read(root / f"{other}.target.yaml")
    taken = {key: source[key] for key in ("tp-size", "ctrlram-replace", "postbuild")}
    return data | taken | {"map": data["map"] | {"tp": source["map"]["tp"]}}


def load_family(
    name: str, root: Path = ROOT, definitions: Path = DEFINITIONS, member: str = ""
) -> Family:
    """A target with "variants" picks its CtrlRAM firmware branch from the reference; one that
    cuts an NF file per chip picks it by IC Count and is one IC file per ``member`` IC."""
    data = read(root / f"{name}.target.yaml")
    if "nf-file" in data.get("postbuild", {}):
        from scripts.ic_targets_counts import CountFamily

        return CountFamily.load(name, root, definitions, member=member)
    if "variants" in data:
        from scripts.ic_targets_variants import VariantFamily

        return VariantFamily.load(name, root, definitions)
    return Family.load(name, root, definitions)


def _share_layout_records(family: str, documents: dict[str, dict[str, Any]]) -> dict[str, dict[str, Any]]:
    """Write each layout record of one family once; its layouts include it by id.

    The loader parses a part file once and reuses the records. A fact set holds one content per id,
    so a second content of the same id goes into another set.
    """
    part = f"parts/{family}.facts.yaml"
    sets: list[dict[str, dict[str, Any]]] = []  # for each fact set: group -> record id -> record

    def set_of(group: str, record: dict[str, Any]) -> str:
        for number, records in enumerate(sets, 1):
            if records.setdefault(group, {}).setdefault(record["id"], record) == record:
                return f"records-{number}"
        sets.append({group: {record["id"]: record}})
        return f"records-{len(sets)}"

    def shared(layout: dict[str, Any]) -> dict[str, Any]:
        includes: list[dict[str, Any]] = []
        for group, refs in GROUP_REFS.items():
            for record in layout.get(group, []):
                name = set_of(group, record)
                # the loader appends include by include, so a new entry at each change of set keeps the order
                if not includes or includes[-1]["fact-set"] != name:
                    includes.append({"file": part, "fact-set": name})
                includes[-1].setdefault(refs, []).append(record["id"])
        emptied = {group: [] for group in GROUP_REFS if group in layout}  # the schema asks for the keys
        return layout | emptied | {"include": includes + layout.get("include", [])}

    built = {path: document | {"layouts": [shared(layout) for layout in document["layouts"]]}
             for path, document in documents.items()}
    facts = [{"id": f"records-{number}"} | {group: list(rows.values()) for group, rows in records.items()}
             for number, records in enumerate(sets, 1)]
    return built | {part: {"schema-version": 1, "part": f"{family}.facts", "fact-sets": facts}}


def built_documents(tree: Path, targets: Path = ROOT, shared: bool = True) -> dict[str, dict[str, Any]]:
    """The documents a build takes from the target files, by path in the built tree.

    ``tree`` is the authored tree: it supplies the tool file and the structure definitions.
    A build writes each layout record once; ``shared=False`` leaves the records in their layouts.
    """
    # a target file is built once it is listed; until then its hand-written files still serve
    names = read(targets / "shared.compat.yaml")["built-families"]
    documents = {
        path.relative_to(tree).as_posix(): YamlDocument(path.relative_to(tree).as_posix(), path.read_bytes())
        for folder in ("ic", "parts", "rules", "tools", "catalog", "definitions")
        for path in sorted((tree / folder).glob("*.yaml"))
    }
    expand_sources(documents)  # the tool file is shared, so it is expanded before its runs are replaced
    tool = documents[TOOL_FILE].root.plain()
    built = {TOOL_FILE: tool}
    siblings: dict[str, Family] = {}  # gone with this call: the next one reads the targets again
    named: set[str] = set()  # the hand-kept documents the target files name
    for name in names:
        stated = read(targets / f"{name}.target.yaml")
        # a target with an NF file per chip gives one IC file for each of its ICs
        others = stated["ics"][1:] if "nf-file" in stated.get("postbuild", {}) else []
        ics = {}
        for member in ["", *others]:
            family = load_family(name, targets, tree / "definitions", member=member)
            family.siblings = siblings
            named |= family.written_paths()
            ic = (member or name).lower()
            tool["invocations"] = _with_family_runs(tool["invocations"], ic, *family.invocations())
            ics[f"ic/{ic}.yaml"] = family.ic_file()
            built |= {
                **family.rule_documents(),
                **family.route_documents(),
                **family.definition_documents(),
            }
        built |= _share_layout_records(name.lower(), ics) if shared else ics
    kept = {f"documents/{path.name}" for path in (targets / "documents").glob("*")}
    if unused := sorted(kept - named):
        raise ValueError(f"No target file names {', '.join(unused)}; remove it from {targets}")
    return built
