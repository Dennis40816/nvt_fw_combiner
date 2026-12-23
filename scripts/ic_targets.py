"""Read the compact IC target files and expand them into one family's IC files (N-70).

Generated: the IC file, its tool runs, rules, route catalogs, projection definitions and the
metadata family documents the IC file embeds.
The build still reads profiles/ic-files. tests/scripts/test_ic_targets.py proves that what
this module generates equals the current expanded files.
"""

from __future__ import annotations

import json
import re
from collections import Counter
from pathlib import Path
from typing import Any, Iterable, Iterator, NamedTuple, NoReturn

from scripts.ic_files import YamlDocument


REPOSITORY = Path(__file__).resolve().parents[1]
ROOT = REPOSITORY / "profiles/ic-targets"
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


# ---------------------------------------------------------------- shapes of the input files
# Only this section knows the column order of a row and the keys of a target section. When the
# format changes, change it here; the generator below reads the records.


class Row(NamedTuple):
    """map: [name, start, end, kind, owner, CtrlRAM Replace, shown name, only-in]"""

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
AB_DESTINATIONS = {"ab-image": "", "bank-a.tp": "a", "bank-b.tp": "b"}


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
    """postbuild copy: [file, region]. The file "tp+low..high" is a part of the TP itself."""

    source: str
    region: str
    own: tuple[int, int] | None = None  # that part, as bank addresses


class Field(NamedTuple):
    """fields: [name, where, length, layout]. "where" takes one of four forms."""

    name: str
    length: int  # 0 (written "~"): the whole region
    layout: str
    tp_offset: int = 0  # "tp+0x100"
    address: int = 0  # 0x0401A
    region: str = ""  # a region of the map
    marker: tuple[str, int] = ("", 0)  # "marker <bytes> minus <back>": bytes, offset to start


def _map(rows: list[list[Any]]) -> list[Row]:
    return [Row(row[0] or "", *row[1:]) for row in rows]


class Target:
    """<family>.target.yaml."""

    def __init__(self, data: dict[str, Any]):
        self.ics: list[str] = data["ics"]
        self.chips = {
            ic: Chip(
                {shape: entry[shape] for shape in ("single", "cascade")},
                entry.get("alias-of"),
                entry.get("standard-merge-skips", []),
            )
            for ic, entry in data["per-ic"].items()
        }
        self.sizes = [int(size.removesuffix("K")) * 1024 for size in data["flash"]]
        self.bank, self.image = self.sizes[0], self.sizes[-1]  # one bank, the whole AB flash
        self.count_kind: str = data["ic-count"]["kind"]
        self.min_count: int = data["ic-count"]["min"]

        standard_view, ab_view = data["map"]["dp"]["standard"], data["map"]["dp"]["ab"]
        self.dp = {row.name: row for row in _map(standard_view) if row.name}
        self.dp_ab = [row for row in _map(ab_view) if row.name]
        self.tp = [row for row in _map(data["map"]["tp"]) if row.name]
        self.shown = [row for row in _map(standard_view + data["map"]["tp"]) if row.label]
        self.tp_start = self.dp["tp-code"].start

        standard, ab = data["standard-merge"], data["ab-merge"]
        custom = data["customized-merge"]
        self.merge_inputs: dict[str, dict[str, bool]] = {  # file -> required
            function: {name: need == "required" for name, need in flow["inputs"].items()}
            for function, flow in (("standard-merge", standard), ("ab-merge", ab))
        }
        self.standard_steps = [self._step(row, self.dp) for row in standard["steps"]]
        self.warn_if_uniform: list[str] = standard["warn-if-uniform"]
        self.ab_steps = [self._step(row, AB_DESTINATIONS, relocates=True) for row in ab["steps"]]
        self.a_code_only_fill: str = ab["a-code-only-fills"]
        self.fully_symmetric: bool = ab["fully-symmetric"]
        if ab["also-export-a-code-only"] != [0, self.bank]:
            raise ValueError("also-export-a-code-only must be bank A")

        replace = data["ctrlram-replace"]
        single = replace["single"]["ic-count"]
        low, high = replace["cascade"]["ic-count"].split("..")
        self.counts = {
            "single": range(single, single + 1),
            "cascade": range(int(low), int(high) + 1),
        }
        self.needs, self.needs_version = replace["needs"].split(" >= ")
        on_ab = replace["on-ab-image"]
        self.ab_banks: list[str] = on_ab["banks"]
        self.on_ab_version: str = on_ab["version"]
        self.rebase_in_bank_b = self._rebased(on_ab.get("rebase-in-bank-b"))

        flows = {"standard-merge": standard, "ab-merge": ab, "customized-merge": custom}
        self.status: dict[str, str] = {name: flow["status"] for name, flow in flows.items()}
        self.status["ctrlram-replace"] = replace["status"]
        # by workflow; CtrlRAM Replace has one profile version per shape
        self.versions: dict[str, str] = {name: flow["profile"] for name, flow in flows.items()}
        self.versions |= {shape: replace[shape]["profile"] for shape in self.counts}
        self.blocked_by: list[str] = custom["blocked-by"]
        self.names: dict[str, Any] = data["output-name"]

        postbuild = data["postbuild"]
        self.mode, self.crc = postbuild["mode"]
        self.copies = [self._copy(row) for row in postbuild["copy"]]
        self.stride: int = postbuild["diff-slots"]["stride"]
        self.used: int = postbuild["diff-slots"]["used"]
        if postbuild["diff-slots"]["count"] != "ic-count - 1":
            raise ValueError("diff-slots count: only 'ic-count - 1' is generated")
        self.backup_at: list[int] = postbuild["fwconfig-backup-at"]
        self.fields = {row[0]: self._field(row) for row in data["fields"]}
        self.dp_version = self.fields["dp-version"]
        self.tp_header = self.fields["tp-flash-header"]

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
            case ["copy", source, where] if where in destinations:
                return Step("copy", source, where)
            case ["relocate", source, list(pointers), str(shift)] if relocates:
                if not shift.startswith("+") or int(shift[1:], 16) != self.bank:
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
        source, region = row
        if not source.startswith("tp+"):
            return Copy(source, region)
        low, high = source.removeprefix("tp+").split("..")
        return Copy(source, region, (self._tp(f"tp+{low}"), self._tp(f"tp+{high}")))

    def _field(self, row: list[Any]) -> Field:
        name, where, length, layout = row
        field = Field(name, length or 0, layout)
        if isinstance(where, int):
            return field._replace(address=where)
        if where.startswith("tp+"):
            return field._replace(tp_offset=self._tp(where) - self.tp_start)
        if where.startswith("marker "):
            _, data, word, back = where.split()
            if word != "minus":
                raise ValueError(f"{name}: expected 'marker <bytes> minus <back>'")
            return field._replace(marker=(data, -int(back, 16)))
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


class MetadataDocument(NamedTuple):
    """compat metadata-documents, by source folder; the folder ends in what it describes."""

    folder: str
    facts: dict[str, Any]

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


# ---------------------------------------------------------------- records
# CtrlRAM Replace column of the map: (access, write constraint)
ACCESS = {
    "replace": ("explicit", None),
    "tool": ("hidden", "explicit-range"),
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


# ---------------------------------------------------------------- metadata document records
# a layout record states access; a document states what may be written
WRITE_BY_ACCESS = {"explicit": "explicit-range", "whole": "whole-region", "hidden": "forbidden"}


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


def _document_field(
    name: str, offset: int, width: int, decoder: str, bits: tuple[int, int] | None = None
) -> dict[str, Any]:
    record = {"fieldId": name, "offset": offset, "widthBytes": width}
    number = {"encoding": "unsigned-integer", "byteOrder": "little"}
    record |= {"encoding": "bytes"} if decoder == "bytes" else number
    if bits:
        record["bitSlice"] = {"leastSignificantBit": bits[0], "bitCount": bits[1]}
    return record


def _flash(start: int, length: int) -> dict[str, Any]:
    return {"addressSpaceId": "flash", "start": start, "length": length}


def _union(*lists: list[str]) -> list[str]:
    return list(dict.fromkeys(item for items in lists for item in items))


def _header_facts(definition: dict[str, Any]) -> dict[str, Any]:
    """What the TP flash header definition says about its fields, in a document's words."""
    spans = []
    for span in definition["spans"]:
        start, end = (int(str(span["at"][key]), 0) for key in ("start", "end"))
        spans.append({"spanId": span["id"], "range": {"start": start, "length": end - start}})
    indexes = {
        entry["field"]: entry["index"]
        for series in definition["series"]
        for entry in series["entries"]
    }
    semantics = []
    for item in definition["semantics"]:
        row = {"fieldId": item["id"], "spanId": item["span"]}
        row |= {"subject": item["subject"], "role": item["role"]}
        if "space" in item:
            row["storedAddress"] = {"addressSpaceId": item["space"], "basis": item["basis"]}
        if item["id"] in indexes:
            row["logicalIndex"] = indexes[item["id"]]
        semantics.append(row)
    series = [
        {
            "seriesId": entry["id"],
            "members": [
                {"index": member["index"], "fieldId": member["field"]}
                for member in entry["entries"]
            ],
            "applicability": [
                {"icCount": case["when"]["equals"], "activeIndices": case["indices"]}
                for case in entry["cases"]
            ],
        }
        for entry in definition["series"]
    ]
    groups = [
        {
            "groupId": group["id"],
            "fieldIds": [item["field"] for item in group["members"] if "field" in item],
            "seriesIds": [item["series-ref"] for item in group["members"] if "series-ref" in item],
        }
        for group in definition["groups"]
    ]
    return {
        "spans": spans,
        "fieldSemantics": semantics,
        "fieldSeries": series,
        "fieldGroups": groups,
    }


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
        self.compat = compat
        self.shared = shared
        self.read_evidence = shared_compat["evidence"]
        self.definitions = definitions
        self.pins = pins
        self.metadata = [MetadataDocument(*item) for item in compat["metadata-documents"].items()]
        self.input_rules = [InputRule(*row) for row in shared["inputs"]]
        self.reads = [Read.of(row) for row in compat["reads"]]
        self.uses = shared["reads"]["use"]
        self.structures = shared["reads"]["structures"]
        self.statements = shared["header-crc-statement"]
        self.logical_output = shared["logical-output"]

    def evidence(self, workflow: str, ic: str) -> list[str]:
        """Customized Merge states one list for every IC."""
        stated = self.compat["evidence"][workflow]
        return stated if isinstance(stated, list) else stated[ic]

    @classmethod
    def load(cls, name: str, root: Path = ROOT, definitions: Path = DEFINITIONS) -> Family:
        documents = [
            YamlDocument(path, path.read_bytes()).root.plain()
            for path in sorted(definitions.glob("*.yaml"))
        ]
        compat = read(root / f"{name}.compat.yaml")
        return cls(
            read(root / f"{name}.target.yaml"),
            compat,
            read(root / "shared.target.yaml"),
            read(root / "shared.compat.yaml"),
            {document["definition"]: document for document in documents},
            read(root / "pins" / f"{name}.yaml"),
        )

    def ic_file(self) -> dict[str, Any]:
        """Every section of the IC file that is generated."""
        target = self.target
        version = target.dp_version
        owner, kind = version.layout.split(".")
        at = {"a": _hex(version.address), "b": _hex(target.bank + version.address)}
        return {
            "schema-version": self.shared["schema-version"],
            "ic": target.ics,
            "sizes": [_hex(size) for size in target.sizes],
            "topology": {"kind": target.count_kind, "min-count": target.min_count},
            "version-info": {owner: {kind: {"format": f"{kind}-version", "at": at}}},
            "layouts": self.layout_records(),
            "rules": self.rules(),
            "binding-integrity": self.binding_integrity(),
            "aliases": [
                {"previous-id": old, "current-id": new}
                for old, new in self.compat["renamed-ids"].items()
            ],
            "read-views": self.read_views(),
            "metadata-families": self.metadata_families(),
            "physical-maps": self.physical_maps(),
            "disclosure": self.disclosure(),
            "flash-maps": self.flash_maps(),
        }

    # ------------------------------------------------------------ ids
    def _layout(self, function: str, ic: str, shape: str = "", count: int = 1) -> Layout:
        templates = self.compat["id-templates"]["layout"]
        if function == "ctrlram-replace":
            fw = self.target.chips[ic].fw[shape]
            template = templates.get(f"ctrlram-{ic}", templates["ctrlram"])
            suffix = f"-ic-count{count}" if shape == "cascade" else ""
            template = template.replace("[-ic-count{n}]", suffix)
            name = _fill(template, fw=fw, shape=shape, ic=ic.lower())
            return Layout(name, ic, function, shape, fw, count)
        name = _fill(templates[function], ic=ic.lower(), **{"1|2": count})
        return Layout(name, ic, function, ic_count=count)

    # ------------------------------------------------------------ list order
    # The loader hashes lists in their order (CompiledComposition.IcIdentityFingerprint.cs), so
    # today's order is reproduced. layouts() and _order_by_sharing() hold those rules; rules,
    # plans and naming follow the layouts.
    def layouts(self) -> Iterator[Layout]:
        """Every layout, in the order the IC file lists them."""
        counts, ics = self.target.counts, sorted(self.target.ics)
        # 1. what came from a source profile: by source folder, then profile
        first = [
            self._layout(function, ic) for function in self.target.merge_inputs for ic in ics
        ] + [
            self._layout("ctrlram-replace", ic, shape, counts[shape][0])
            for ic in ics
            for shape in counts
        ]
        yield from sorted(first, key=self._source_profile)
        # 2. AB Replace, one layout per shape: the base IC's single chip, then by IC
        cases = [(ic, shape) for ic in ics for shape in counts]
        for ic, shape in sorted(cases, key=lambda case: case != (self.target.ics[0], "single")):
            yield self._layout("ab-replace", ic, count=counts[shape][0])
        # 3. CtrlRAM Replace for the other IC counts, by IC and count
        for ic in ics:
            for shape in counts:
                for count in counts[shape][1:]:
                    yield self._layout("ctrlram-replace", ic, shape, count)
        # 4. Customized Merge
        yield Layout(self.logical_output["layout"], "", "customized-merge")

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
        folders = (document.path.split("/")[0] for document in self.metadata)
        return next(folder for folder in folders if folder.endswith(ending))

    def _order_by_sharing(self, records: list[dict[str, Any]], group: str) -> None:
        """Order one list of every layout: what only that layout holds, then the NF bytes a
        cascade keeps, then from the most to the least widely shared. Ties keep the order the
        records were made in."""
        keys = [[json.dumps(item, sort_keys=True) for item in record[group]] for record in records]
        held = Counter(key for layout in keys for key in layout)
        nf_source = self.compat["tool"]["cascade-nf-source"]
        for record, layout in zip(records, keys):
            order = sorted(
                zip(record[group], layout),
                key=lambda pair: (held[pair[1]] > 1, pair[0]["id"] != nf_source, -held[pair[1]]),
            )
            record[group] = [item for item, _ in order]

    def _profile(self, function: str, ic: str, shape: str = "") -> str:
        templates = self.compat["id-templates"]["profile"]
        chip = self.target.chips[ic]
        if shape:
            return _fill(templates["ctrlram"], ic=ic.lower(), fw=chip.fw[shape], shape=shape)
        suffix = self.compat["alias-suffix"] if chip.alias_of else ""
        return _fill(templates[function], ic=ic.lower()) + suffix

    def _map_variant(self, function: str, ic: str, shape: str = "") -> str:
        templates = self.compat["id-templates"]["map-variant"]
        if not shape:
            return _fill(templates[function], ic=ic.lower())
        template = templates.get(f"ctrlram-{ic}", templates["ctrlram"])
        return _fill(template, ic=ic.lower(), fw=self.target.chips[ic].fw[shape], shape=shape)

    def _ctrlram_rule_id(self, ic: str, shape: str) -> str:
        return (
            f"{self._profile('ctrlram-replace', ic, shape)}@"
            f"{self._map_variant('ctrlram-replace', ic, shape)}"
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
        records = [self._layout_record(layout) for layout in self.layouts()]
        for group in ("regions", "inputs"):
            self._order_by_sharing(records, group)
        return records

    def _layout_record(self, layout: Layout) -> dict[str, Any]:
        if layout.function == "customized-merge":
            return self._logical_output()
        ab = layout.function in AB_FUNCTIONS
        record: dict[str, Any] = {
            "id": layout.id,
            "size": _hex(self.target.image if ab else self.target.bank),
            "banks": self._banks() if ab else [],
            "regions": self.regions(layout),
            "fields": self._fields(layout),
            "inputs": self._inputs(layout),
            "checks": [],
            "check-order": [],
            "integrity": self._integrity(layout),
            "extents": [],
        }
        if ab:
            record["physical-map"] = self._layout("ab-merge", self._map_owner(layout.ic)).id
        if layout.function == "ab-merge":
            record |= self._ab_merge_extras()
        if layout.function == "ab-replace":
            record["bank-processing"] = self._bank_processing(layout)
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
        return [
            {"id": f"{x}-bank", "start": _hex(base), "tp-code-region": code.replace("X", x)}
            for x, base in (("a", 0), ("b", self.target.bank))
        ]

    def _file_count(self, name: str, required: bool) -> dict[str, int]:
        least = {"min": int(required)}
        return least if name in self.shared["many-files"] else least | {"max": 1}

    def _inputs(self, layout: Layout) -> list[dict[str, Any]]:
        """Every layout lists all inputs of the family, not only those of its function."""
        target = self.target
        # only AB Replace takes a whole AB image as its reference
        size = target.image if layout.function == "ab-replace" else target.bank
        merged = {
            name: need for files in target.merge_inputs.values() for name, need in files.items()
        }
        lengths: dict[str, dict[str, Any]] = {
            "covers the TP area": {"min-length": _hex(target.bank)},
            "covers dp-code": {"min-length": _hex(target.dp["dp-code"].end)},
            "exactly flash size": {
                "sizes": [_hex(target.image)],
                "min-length": _hex(target.image),
            },
            "exactly the map size": {"sizes": [_hex(size)]},
            "at least 1 byte": {"min-length": _hex(1)},
        }
        records = []
        for rule in self.input_rules:
            replaces = rule.kind in REPLACE_CLASSES
            if not replaces and rule.name not in merged:
                continue
            required = merged.get(rule.name, rule.required)
            records.append(
                {
                    "id": rule.name if replaces else f"{rule.name}-input",
                    "kind": rule.name,
                    "required": required,
                    **lengths[rule.length],
                    "too-short": self.shared["too-short"],
                    "too-long": TOO_LONG[rule.too_long.split()[0]],
                    "count": self._file_count(rule.name, required),
                }
            )
        return records

    def _header_span(self) -> dict[str, str]:
        header = self.target.tp_header
        start = self.target.tp_start + header.tp_offset
        return _span("output-image", start, start + header.length)

    def _unknown_header_crc(self, locations: list[dict[str, str]]) -> dict[str, Any]:
        return {
            "id": "header-crc",
            "kind": "unknown",
            "reason": self.statements["unknown"],
            "write-locations": locations,
        }

    def _integrity(self, layout: Layout) -> list[dict[str, Any]]:
        records = [
            self._unknown_header_crc([self._header_span()]),
            {"id": "vendor-footer", "run": self.shared["vendor-footer-run"]},
        ]
        if layout.function != "ctrlram-replace":
            return records
        run = self._run(layout.ic, layout.shape)
        return [{"id": run, "run": f"{run}-for-{layout.id}"}, *records]

    def _ab_merge_extras(self) -> dict[str, Any]:
        relocated = [step.source for step in self.target.ab_steps if step.operation == "relocate"]
        filled = self.target.dp[self.target.a_code_only_fill]
        return {
            "extents": [
                {"id": f"{source}-work-length", "length": _hex(self.target.bank)}
                for source in relocated
            ],
            "mutable-space-order": [f"{source}-work" for source in relocated] + ["output-image"],
            "additional-delivery-fill": _span("output-image", filled.start, filled.end),
        }

    def _bank_processing(self, layout: Layout) -> list[dict[str, Any]]:
        """AB Replace runs the CtrlRAM rule of the same IC Count on each bank."""
        rule = self._ctrlram_rule_id(layout.ic, "single" if layout.ic_count == 1 else "cascade")
        bank = self.target.bank
        rebases = [
            {
                "stored-at": _span("output-image", bank + pointer, bank + pointer + 4),
                "image-base": _hex(bank),
                "local-base": _hex(0),
                "restore": True,
            }
            for pointer in self.target.rebase_in_bank_b
        ]
        return [
            {"bank": "a-bank", "rule": rule, "address-rebases": []},
            {"bank": "b-bank", "rule": rule, "address-rebases": rebases},
        ]

    def _source_checks(self, layout: Layout) -> list[dict[str, Any]]:
        """A cascade file must reach every active DiffDLM slot, and none may be uniform."""
        stride, used = self.target.stride, self.target.used
        active = layout.ic_count - 1
        codes = self.shared["diff-slot-check"]
        return [
            {
                "input": "ctrlram-source",
                "target-region": next(
                    copy.region for copy in self.target.copies if copy.source == "diffdlm"
                ),
                "minimum-length": _hex(active * stride),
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
        names = self.compat["field-order"][order]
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
                        "region": next(copy.region for copy in self.target.copies if copy.own),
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
                    "definition-id": envelope.layout,
                }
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
        return fields

    def _field_id(self, structure: str) -> str:
        spec = self.structures[structure]
        return spec.get("standard", spec.get("id", structure))

    def _read_field(
        self, layout: Layout, structure: str, file: str, uses: list[str]
    ) -> dict[str, Any]:
        target = self.target
        field = target.fields[structure]
        ab = layout.function in AB_FUNCTIONS
        space = "reference-base" if layout.function == "ab-replace" else f"{file}-input"
        letter = file.removeprefix("tp-") if ab else ""
        word = f"tp{letter}" if ab else ""
        if ab:
            template = self.structures[structure]["ab"]
            name = _fill(template, **{"tpa|tpb": word, "tp-a|tp-b": file})
        else:
            name = self._field_id(structure)
        bindings = [self._binding(use, field, name, space, word) for use in uses]
        record: dict[str, Any] = {"id": name, "required": False, "bindings": bindings}
        if field.region:  # a map region that holds the DP version, so it has no definition
            version = f"{target.dp_version.layout}.a"
            return record | {"version": version, "space": space, "region": field.region}
        record["definition"] = field.layout
        if field.marker[0]:
            search = (target.tp_start, target.bank)
            record["at"] = self._marker(field, space, "tp-code", search)
        elif ab:
            # a TP file is laid out like bank A; only the AB reference has a bank B
            bank_b = layout.function == "ab-replace" and letter == "b"
            start = (target.bank if bank_b else 0) + target.tp_start + field.tp_offset
            within = f"{word}-code" if layout.function == "ab-replace" else "tpa-code"
            record["at"] = _span(space, start, start + field.length) | {"within": within}
        else:
            record["at"] = {
                "space": space,
                "region": "tp-code",
                "offset": _hex(field.tp_offset),
                "length": _hex(field.length),
            }
        return record

    def _marker(
        self, field: Field, space: str, within: str, search: tuple[int, int]
    ) -> dict[str, Any]:
        data, offset = field.marker
        return {
            "kind": "marker",
            "space": space,
            "search": _span(space, *search),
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
                series = self.definitions[field.layout]["series"]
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
        ics, shapes = self.target.ics, ("single", "cascade")
        rules = [
            *(self._merge_rule(flow, ic) for flow in self.target.merge_inputs for ic in ics),
            *(self._ctrlram_rule(ic, shape) for ic in ics for shape in shapes),
            *(self._ab_replace_rule(ic, shape) for ic in ics for shape in shapes),
            self._customized_rule(),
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
        self, reason: str, sources: list[str], stages: list[str]
    ) -> dict[str, Any]:
        return {
            "id": "header-crc",
            "kind": "preserve",
            "reason": reason,
            "sources": sources,
            "processor-stages": stages,
            "write-locations": [self._header_span()],
        }

    def _header_writers(self, function: str) -> list[str]:
        """The files a merge copies over a TP header, in step order."""
        target = self.target
        header = target.tp_start + target.tp_header.tp_offset
        if function == "standard-merge":
            headers = [header]
            written = [
                (step.source, (target.dp[step.where].start, target.dp[step.where].end))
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

    def _merge_rule(self, function: str, ic: str) -> dict[str, Any]:
        layout = self._layout(function, ic).id
        profile = self._profile(function, ic)
        standard = function == "standard-merge"
        reason = (
            self.statements["default"]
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
        integrity = self._preserved_header(reason, sources, [])
        return _rule(
            f"{profile}@{self._map_variant(function, ic)}",
            [ic],
            self.compat["rule-files"][function],
            [{"when": [_present(f"{tp}-input")], "use": layout}],
            [self._plan(function, layout, ic, integrity)],
            profile if standard else self._contract(function, ic),
        )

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

    def _ctrlram_rule(self, ic: str, shape: str) -> dict[str, Any]:
        cases, plans = [], []
        # a cascade takes its preserved header from binding-integrity instead
        integrity = None
        if shape == "single":
            reason = self.statements["default"]
            integrity = self._preserved_header(reason, ["reference-base"], [self._run(ic, shape)])
        for count in self.target.counts[shape]:
            layout = self._layout("ctrlram-replace", ic, shape, count).id
            when = self._replace_when(shape)
            if shape == "cascade":
                when.append({"fact": "ic-count", "kind": "equals", "equals": count})
            cases.append({"when": when, "use": layout})
            plans.append(self._plan("ctrlram-replace", layout, ic, integrity))
        return _rule(
            self._ctrlram_rule_id(ic, shape),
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
        return f"ab-replace@{self._map_variant('ab-merge', ic)}@{scope}"

    def _ab_replace_rule(self, ic: str, shape: str) -> dict[str, Any]:
        layout = self._layout("ab-replace", ic, count=self.target.counts[shape][0]).id
        return _rule(
            self._ab_replace_rule_id(ic, shape),
            [ic],
            self.compat["rule-files"]["ab-replace"],
            [{"when": self._replace_when(shape), "use": layout}],
            [self._plan("ab-replace", layout, ic)],
            self._contract("ab-replace", ic),
        )

    def _customized_rule(self) -> dict[str, Any]:
        rule = self.shared["customized-merge"]
        layout = self.logical_output["layout"]
        # "when" is one condition here, not a list: kept as today's file writes it
        cases = [{"when": _present("ic-count"), "use": layout}]
        plan = {"layout": layout, "plan": f"{rule['rule']}-for-{layout}", "naming-ref": layout}
        return _rule(rule["rule"], self.target.ics, rule["rule"], cases, [plan], rule["contract"])

    def binding_integrity(self) -> dict[str, Any]:
        """The preserved header of the cascade rules, stated once for all of them."""
        bindings = [
            {
                "id": self._ctrlram_rule_id(ic, "cascade"),
                "processor-stages": [self._run(ic, "cascade")],
            }
            for ic in self.target.ics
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
        metadata = []
        for item in self.reads:
            if item.function != "full-image":
                continue
            field = self.target.fields[item.structure]
            name = self._field_id(item.structure)
            for use in item.uses:
                meaning = self.uses[use]
                metadata.append(
                    {
                        "binding-id": _fill(meaning["binding"], structure=name),
                        "structure-id": name,
                        "target-references": self._target_references(field, meaning),
                        "evidence-refs": self.compat["evidence"]["full-image-view-metadata"],
                    }
                )
        return [
            {
                "id": f"{view['map']}-full-image-metadata",
                "map": view["map"],
                "members": sorted(self.target.ics),
                "metadata": metadata,
                "access": self.shared["read-view"]["access"],
                "evidence-refs": self.compat["evidence"]["full-image-view"],
                "source": self._source(self._shared_document()),
                "capacity": _hex(self.target.bank),
            }
        ]

    def _target_references(self, field: Field, meaning: dict[str, Any]) -> list[dict[str, str]]:
        """The same targets as a layout binding, as metadata names them."""
        return [
            {"target-kind": "series" if kind == "series-ref" else kind, "target-id": target_id}
            for entry in self._targets(field, meaning.get("targets"))
            for kind, target_id in entry.items()
        ]

    # ------------------------------------------------------------ metadata documents
    def _shared_document(self) -> MetadataDocument:
        """The family facts every IC of it shows: the one document that gives disclosure."""
        return next(document for document in self.metadata if document.disclosure)

    def _source(self, document: MetadataDocument) -> dict[str, str]:
        return {
            "family": document.facts["file"],
            "version": document.version,
            "content-hash": self.pins["source-content-hash"][document.path],
        }

    def metadata_families(self) -> list[dict[str, Any]]:
        configuration = self.shared["metadata-document"]["configuration-provider"]
        return [
            {
                "source-path": document.path,
                "source-content-hash": self.pins["source-content-hash"][document.path],
                "metadata-provider": document.metadata,
                "disclosure-provider": document.disclosure,
                "configuration-provider": configuration,
                "document-json": self._document_text(document),
            }
            for document in self.metadata
        ]

    def _document_text(self, document: MetadataDocument) -> str:
        """One metadata family document, byte for byte as the current loader has read it."""
        content = self._document(document)
        if document.folder.endswith("-ctrlram-replace-candidate"):
            return json.dumps(content, indent=2, ensure_ascii=False) + "\n"
        return json.dumps(content, separators=(",", ":"), ensure_ascii=False)

    def _document(self, document: MetadataDocument) -> dict[str, Any]:
        facts, ics = document.facts, sorted(self.target.ics)
        ab = document.folder.endswith("-ab-merge")
        ctrlram = document.folder.endswith("-ctrlram-replace-candidate")
        function = "ab-merge" if ab else "ctrlram-replace" if ctrlram else "standard-merge"
        base = document.folder.split("-")[0].upper()  # the IC a CtrlRAM Replace folder names
        names = list(facts["region-sets"])
        perfect = facts.get("perfect-map")
        cases = []  # (map id, members, region set, topology, evidence)
        if ctrlram:
            ics = [ic for ic in ics if (self.target.chips[ic].alias_of or ic) == base]
            proof = _union(*(self.evidence(function, ic) for ic in ics))
            for (shape, counts), name in zip(self.target.counts.items(), names, strict=True):
                topology = {"kind": shape}
                if shape == "cascade":
                    topology |= {"minimumChipCount": counts[0], "maximumChipCount": counts[-1]}
                cases.append((self._map_variant(function, base, shape), ics, name, topology, proof))
        elif perfect:  # one map for every IC
            map_id = self.compat["full-image-view"]["map"]
            cases.append((map_id, ics, names[0], {"kind": "none"}, perfect["evidence"]))
        else:
            for ic in ics:
                aliased = self.target.chips[ic].alias_of
                name = f"{ic.lower()}-{function}-flash" if aliased else names[0]
                proof = self.evidence(function, ic)
                cases.append((self._map_variant(function, ic), [ic], name, {"kind": "none"}, proof))

        if ab:
            views = [self._ab_region_set()]
        elif ctrlram:
            views = [
                self._ctrlram(self._layout(function, base, shape, counts[0]))
                for shape, counts in self.target.counts.items()
            ]
            views = [{"regions": self._document_regions(records)} for records in views]
        else:
            views = [{"regions": self._document_regions(self._standard())}]
        region_sets = [
            {"regionSetId": name, "addressSpaceId": "flash", **view}
            | {"evidenceRefs": facts["region-sets"][name]}
            for name, view in zip(names, views, strict=True)
        ]
        metadata_sets = [self._metadata_set(document, base, row) for row in facts["metadata-sets"]]
        capacity = self.target.image if ab else self.target.bank
        maps = []
        for map_id, members, name, topology, proof in cases:
            skipped = self.target.chips[members[0]].skips if function == "standard-merge" else []
            applicability = {
                "memberIds": members,
                "modeIds": perfect["modes"] if perfect else [function],
                "topologyRequirement": topology,
                "capacityBytes": capacity,
            }
            maps.append(
                {
                    "mapId": map_id,
                    "addressSpaceId": "flash",
                    "applicability": applicability,
                    "coveragePolicy": "complete-with-explicit-gaps",
                    "regionSetIds": [name],
                    "metadataSetIds": [
                        row[0] for row in facts["metadata-sets"] if row[1] not in skipped
                    ],
                    "evidenceRefs": proof,
                }
            )
        aliases = []
        if "alias" in facts:
            alias_id, reason = facts["alias"]
            ic = next(ic for ic in ics if self.target.chips[ic].alias_of)
            source = self.target.chips[ic].alias_of
            aliases.append(
                {
                    "aliasId": alias_id,
                    "factKind": "region-set",
                    "targetMemberId": ic,
                    "targetMapId": self._map_variant(function, ic),
                    "targetRegionSetId": f"{ic.lower()}-{function}-flash",
                    "sourceMemberId": source,
                    "sourceMapId": self._map_variant(function, source),
                    "sourceRegionSetId": names[0],
                    "applicability": {
                        "modeIds": [function],
                        "topologyRequirement": {"kind": "none"},
                        "capacityBytes": capacity,
                    },
                    "reason": reason,
                    "evidenceRefs": self.evidence(function, ic),
                }
            )
        relationships, full_image = {}, {}
        if perfect:
            relation_id, reason, proof = perfect["relationship"]
            relationship = {
                "relationshipId": relation_id,
                "relationshipKind": "perfect-like-family",
                "memberIds": ics,
                "reason": reason,
                "evidenceRefs": proof,
            }
            relationships = {"familyRelationships": [relationship]}
            full_image = {"fullImageMetadataViews": self._document_views()}
        stated = [item["evidenceRefs"] for item in region_sets + maps + metadata_sets]
        return {
            "schemaVersion": "1.2" if ab else "1.1",  # region templates need 1.2
            "familyId": facts["file"],
            "familyVersion": document.version,
            "members": [{"memberId": ic, "displayName": ic} for ic in ics],
            "capabilities": [],
            "regionSets": region_sets,
            "metadataSets": metadata_sets,
            "imageMaps": maps,
            "factAliases": aliases,
            **relationships,
            "evidenceRefs": facts.get("evidence-order") or _union(*stated),
            **full_image,
        }

    def _document_regions(self, records: list[dict[str, Any]]) -> list[dict[str, Any]]:
        """The map regions of a layout, under the ids saved before the renames."""
        saved = {new: old for old, new in self.compat["renamed-ids"].items()}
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
            for item in records
            if item["origin"] == "map"
        ]

    def _ab_region_set(self) -> dict[str, Any]:
        """One bank as a template, placed twice."""
        bank, rows = self.target.bank, self.target.dp_ab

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
        whole = (0, self.target.image)
        return {
            "regions": [
                _document_region("ab-image", None, "system", "image", *whole, "explicit-range")
            ],
            "regionTemplates": [
                {"templateId": "ab-bank", "capacityBytes": bank, "regions": template}
            ],
            "regionInstances": instances,
        }

    def _metadata_set(
        self, document: MetadataDocument, base: str, row: list[Any]
    ) -> dict[str, Any]:
        """One field as a document states it: once, or once per bank for AB Merge."""
        set_id, name, proof, *stated = row
        ab = document.folder.endswith("-ab-merge")
        copy = name.endswith("-header-copy")  # the TP header copy holds the field at its offset
        structure = name.removesuffix("-header-copy")
        if structure == "fwconfig":
            field = self.target.envelope(base)
            structure_id = field.layout
        else:
            field = self.target.fields[structure]
            structure_id = self._field_id(structure) + ("-header-copy" if copy else "")
        if ab:
            template = self.structures[structure]["ab"]
            cases = [
                (
                    _fill(template, **{"tpa|tpb": f"tp{bank}", "tp-a|tp-b": f"tp-{bank}"}),
                    f"tp-{bank}-input",
                )
                for bank in "ab"
            ]
        elif document.folder.endswith("-ctrlram-replace-candidate"):
            cases = [(structure_id, "reference-base")]
        else:  # the file Standard Merge reads it from
            read = [
                f"{item.files[0]}-input"
                for item in self.reads
                if (item.function, item.structure) == ("standard-merge", structure)
            ]
            cases = [(structure_id, (stated or read)[0])]
        structures = []
        for identifier, binding in cases:
            locator = self._locator(field, ab, copy, binding == "reference-base")
            record = {"structureId": identifier, "artifactBindingId": binding}
            if name in document.facts.get("declares", []):
                record["length"] = field.length or self.target.dp_version.length
                record |= {"locator": locator} | self._declared_fields(structure, field)
            else:
                reference = {"definitionReference": self._reference(structure)}
                # the AB header pair lists its locator first; the others list the definition first
                if ab and structure == "tp-flash-header":
                    record |= {"locator": locator} | reference
                else:
                    record |= reference | {"locator": locator}
            structures.append(record)
        return {"metadataSetId": set_id, "structures": structures, "evidenceRefs": proof}

    def _locator(self, field: Field, ab: bool, copy: bool, reference: bool) -> dict[str, Any]:
        bank, tp_start = self.target.bank, self.target.tp_start
        if ab:  # a TP file of AB Merge is laid out like bank A
            return {
                "kind": "absolute-range",
                "range": _flash(tp_start + field.tp_offset, field.length),
                "allowedResultRegionId": "tpa-code",
            }
        if field.marker[0]:  # a reference is a whole image; a TP file is searched in its TP area
            data, offset = field.marker
            return {
                "kind": "marker-relative",
                "searchRange": _flash(0, bank) if reference else _flash(tp_start, bank - tp_start),
                "markerHex": data,
                "selection": {"kind": "unique"},
                "resultOffset": offset,
                "allowedResultRegionId": "flash-image" if reference else "tp-code",
            }
        region, offset = ("header-copy" if copy else "tp-code"), field.tp_offset
        if field.region:  # the DP version inside its command row
            region = field.region
            offset = self.target.dp_version.address - self.target.dp[region].start
        return {
            "kind": "region-relative",
            "regionId": region,
            "offset": offset,
            "allowedResultRegionId": region,
        }

    def _declared_fields(self, structure: str, field: Field) -> dict[str, Any]:
        """A structure written in full: fields, asserts and header facts from its definition."""
        layout = self.compat["envelope-definition"] if structure == "fwconfig" else field.layout
        definition = self.definitions[layout]
        if "format" in definition:  # named bytes and bits, in the field order of the reads
            parts = self.definitions[definition["format"]]["fields"]
            names = ("jira-low", "jira-high", "dp-major", "dp-minor")
            values = parts["jira"] + parts["major"] + parts["minor"]
            places = dict(zip(names, values, strict=True))
            fields = []
            for name in self.structures[structure]["fields"]:
                high, low = (int(bit) for bit in str(places[name]["bits"]).split(":"))
                bits = None if (high, low) == (7, 0) else (low, high - low + 1)
                offset = int(str(places[name]["byte"]), 0)
                fields.append(_document_field(name, offset, 1, "u8le", bits))
        else:
            fields = []
            for item in definition["fields"]:
                start, end = (int(str(item["at"][key]), 0) for key in ("start", "end"))
                decoder = item["decoder"]
                fields.append(_document_field(item["id"], start, end - start, decoder))
        record = {
            "fields": fields,
            "assertions": [
                {"offset": int(str(item["at"]["start"]), 0), "expectedHex": item["equals"]}
                for item in definition.get("asserts", [])
            ],
        }
        if "semantics" in definition:
            record |= {"relations": [], "structureKind": structure}
            record["tpFlashHeader"] = _header_facts(definition)
        return record

    def _reference(self, structure: str) -> dict[str, str]:
        """The document that declares a structure: one of this family, else another family's."""
        home = next(
            (item for item in self.metadata if structure in item.facts.get("declares", [])), None
        )
        if home:
            family, version, key = home.facts["file"], home.version, home.path
        else:
            family, version = self.compat["other-family-documents"][structure]
            key = family
        return {
            "familyId": family,
            "familyVersion": version,
            "familyContentHash": self.pins["source-content-hash"][key],
            "structureId": self._field_id(structure),
        }

    def _document_views(self) -> list[dict[str, Any]]:
        """read_views() in a document's words."""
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
                    for item in view["metadata"]
                ],
                "evidenceRefs": view["evidence-refs"],
            }
            for view in self.read_views()
        ]

    def disclosure(self) -> list[dict[str, Any]]:
        defaults = self.shared["disclosure"]
        records = []
        for ic in self.target.ics:
            summaries = []
            for workflow in self.target.merge_inputs:
                profile = self._profile(workflow, ic)
                variant = self._map_variant(workflow, ic)
                summaries.append(
                    {
                        "workflow": workflow,
                        "profile-id": profile,
                        "route-id": _route_id(ic, workflow, "selector-free", variant),
                        "selection-id": f"{profile}@{variant}",
                        "summary-kind": defaults["summary-kind"],
                    }
                )
            invocation = _fill(self.compat["tool"]["invocation"], ic=ic.lower())
            records.append(
                {
                    "ic": ic,
                    "number-choice-profiles": [invocation],
                    "dp-perspective": defaults["dp-perspective"],
                    "profile-summaries": summaries,
                }
            )
        return records

    def flash_maps(self) -> list[dict[str, Any]]:
        proof = self.compat["flash-map-proof"]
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
        for entry in self.compat["shown-name-attributes"]:
            extra = Shown(*entry)
            if extra.name != row.label:
                continue
            attributes = {
                "alias": extra.alias,
                "kind": extra.kind,
                "visibility": extra.visibility,
                "tags": extra.tags,
            }
            record |= {key: value for key, value in attributes.items() if value is not None}
        for copy in target.copies:
            if copy.region == row.name and not copy.own:
                record["artifact"] = f"postbuild-{copy.source}"
        return record

    # ------------------------------------------------------------ regions
    def regions(self, layout: Layout) -> list[dict[str, Any]]:
        if layout.function == "customized-merge":
            return []
        if layout.function == "ctrlram-replace":
            return self._ctrlram(layout)
        if layout.function == "standard-merge":
            return self._standard()
        regions = self._ab_view(physical=False)
        return regions + self._ab_steps() if layout.function == "ab-merge" else regions

    def physical_maps(self) -> list[dict[str, Any]]:
        owners = {self._map_owner(ic) for ic in self.target.ics}
        return sorted(
            (
                {"id": self._layout("ab-merge", ic).id, "regions": self._ab_view(physical=True)}
                for ic in owners
            ),
            key=lambda entry: entry["id"],
        )

    def _whole_image(self) -> dict[str, Any]:
        return _region(
            "flash-image", (0, self.target.bank), kind="image", owner="system", access="explicit"
        )

    def _standard(self) -> list[dict[str, Any]]:
        dp = self.target.dp
        regions = [self._whole_image()]
        for row in dp.values():
            around = [
                other
                for other in dp.values()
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
        steps = {step.source: dp[step.where] for step in self.target.standard_steps}
        for source in self.target.warn_if_uniform:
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
        code = dp["dp-code"]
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
            for row in self.target.dp_ab:
                command = row.kind == "command"
                # the DP version row takes its address from version-info, not from the map
                versioned = command and (row.start, row.end) == (
                    version.address,
                    version.address + version.length,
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
                        range_from=f"{version.layout}.{letter}" if versioned else None,
                        align=align,
                    )
                )
        return regions

    def _ab_copy(self, step: Step) -> tuple[tuple[int, int], tuple[int, int]]:
        """The range an AB Merge copy reads and the range it writes."""
        bank, start = self.target.bank, self.target.tp_start
        letter = AB_DESTINATIONS[step.where]
        if not letter:
            return (0, self.target.image), (0, self.target.image)
        base = 0 if letter == "a" else bank
        return (start, bank), (base + start, base + bank)

    def _ab_steps(self) -> list[dict[str, Any]]:
        regions: list[dict[str, Any]] = []
        relocated: set[str] = set()
        for step in self.target.ab_steps:
            source, short = step.source, step.name
            if step.operation == "relocate":
                relocated.add(source)
                parts = self.compat["relocation-parts"]
                for part, address in zip(parts, step.pointers, strict=True):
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
            copied, written = self._ab_copy(step)
            regions.append(_operation(f"slice-steps-copy-{short}-from-{space}", copied, space))
            regions.append(_operation(f"slice-steps-copy-{short}-to-output-image", written))
        return regions

    # ------------------------------------------------------------ CtrlRAM view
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
        if cursor < self.target.bank:
            holes.append((cursor, self.target.bank))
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
        tp_start = self.target.tp_start

        def parent(start: int) -> str:
            return "tp-region" if start >= tp_start else "flash-image"

        areas = [  # (start, end, region)
            (
                tp_start,
                self.target.bank,
                _region(
                    "tp-region",
                    (tp_start, self.target.bank),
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
        regions = [self._whole_image(), *(region for _, _, region in areas)]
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
        target = self.target
        ic = layout.ic.lower()
        cascade = layout.shape == "cascade"
        run = self._run(layout.ic, layout.shape)
        run_id = f"{run}-for-{layout.id}"
        prefix = f"slice-invocation-{run}"
        rows = {row.name: row for row in self._tp_rows(layout.shape)}
        stride, used = target.stride, target.used
        slots = range(layout.ic_count - 1) if cascade else range(0)
        regions: list[dict[str, Any]] = []

        def add(
            name: str, span: tuple[int, int], space: str = "output-image", row: Row | None = None
        ) -> dict[str, str]:
            regions.append(_operation(name, span, space, row))
            return {"space": space, "region": name}

        def whole(row: Row) -> tuple[int, int]:
            return row.start, row.end

        stage = add(f"{prefix}-stage-output-image", (0, target.bank))
        may_read = [add(f"{prefix}-may-read-flash-image-output-image", (0, target.bank))]

        may_write: list[dict[str, str]] = []

        def writes(label: str, span: tuple[int, int]) -> None:
            may_write.append(add(f"{prefix}-may-write-{label}-output-image", span))

        # header CRC words, then the copy targets, then the backup or the DiffDLM slots
        for row in rows.values():
            if row.name.startswith("header-dlm-crc"):
                writes(f"header-dlm-crc-index{row.start:x}-index{row.end:x}", whole(row))
            elif row.name.startswith("header-crc"):
                writes(f"header-crc-index{row.start:x}", whole(row))
        targets = {copy.region for copy in target.copies if copy.source != "diffdlm"}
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
            destination: tuple[int, int],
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
                "to": add(names[1], destination, row=facts),
            }

        refs = {
            "family": tool["family-ref"],
            "mode": target.mode,
            "crc": f"crc-{target.mode.removeprefix('mode-')}-{target.crc}",
        }
        merge = f"{ic}-{layout.shape}-merge-crc"
        final = f"{ic}-{layout.shape}-header-crc"
        blocks: list[dict[str, Any]] = []
        header: list[tuple[int, int]] = []  # TP header and its copy
        for copy in target.copies:
            if copy.source == "diffdlm":
                for slot in slots:
                    offset = slot * stride
                    start = rows[copy.region].start + offset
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
            elif copy.own:
                header = [copy.own, whole(rows[copy.region])]
                blocks.append(block(merge, "header-copy", "header-copy", "output-image", *header))
            else:
                length = rows[copy.region].end - rows[copy.region].start
                name = copy.source.removesuffix("-ctrlram")
                blocks.append(
                    block(
                        merge,
                        name,
                        name,
                        f"postbuild-{copy.source}",
                        (0, length),
                        whole(rows[copy.region]),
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
            regions = backup_regions + regions
        return result, regions

    def _backup(
        self, layout: Layout, prefix: str, diff: Row
    ) -> tuple[dict[str, Any], list[dict[str, Any]]]:
        """Where the tool may leave the FWConfig backup of a cascade."""
        envelope = self.target.envelope(layout.ic)
        starts = self.target.backup_at
        regions: list[dict[str, Any]] = []

        def add(name: str, span: tuple[int, int]) -> dict[str, str]:
            regions.append(_operation(f"{prefix}-placed-write-{name}-output-image", span))
            return {"space": "output-image", "region": regions[-1]["id"]}

        expected = [
            {
                "ic-count": count,
                "at": add(f"expected-backup-ic-count{count}", (start, start + envelope.length)),
            }
            for count, start in zip(self.target.counts["cascade"], starts, strict=True)
        ]
        first = max(starts[0], diff.start + (layout.ic_count - 1) * self.target.stride)
        within = add("within", (first, starts[-1] + envelope.length))
        return {
            "marker": envelope.layout,
            "expected-start": expected,
            "within": within,
            "length": _hex(envelope.length),
            "on-mismatch": self.compat["tool"]["backup-on-mismatch"],
        }, regions

    # ------------------------------------------------------------ rules files
    def rule_documents(self) -> dict[str, dict[str, Any]]:
        """The rules/*.yaml files of this family, by path below profiles/ic-files."""
        result = {}
        for function in RULE_CONTRACTS:
            rule = self.compat["rule-files"][function]
            document = {
                "schema-version": self.shared["schema-version"],
                "ic-refs": sorted(self.target.ics),
                "rule": rule,
                "naming": self._naming(function),
                "plans": self._plans(function),
                "contracts": self._contracts(function),
                "default-contract": self.compat["rule-contracts"][function]["default"],
            }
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
                "locked": False,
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
            return [self._ctrlram_plan(self.compat["plans"][function], [], [setting], [])]
        plans = []
        for layout in self.layouts():
            if layout.function != function:
                continue
            allowed = [row.name for row in self._tp_rows(layout.shape) if row.rule == "replace"]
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
                for part in self.compat["relocation-parts"]:
                    region = f"slice-steps-relocate-{name}-{part}"
                    steps.append(
                        {
                            "kind": "transform",
                            "id": f"relocate-{name}-{part}",
                            "overlap": "reject",
                            "from": {"space": space, "region": f"{region}-from-{space}"},
                            "to": {"space": space, "region": f"{region}-to-{space}"},
                            "addend": step.shift,
                            "encoding": "u32le",
                            "addend-source": {
                                "kind": "region-instance-delta",
                                "source-region-instance": "a-bank",
                                "target-region-instance": "b-bank",
                            },
                        }
                    )
                continue
            space = f"{source}-work" if source in relocated else f"{source}-input"
            record: dict[str, Any] = {"kind": "copy", "id": f"copy-{name}"}
            if source in optional:
                record["when"] = _present(f"{source}-input")
            # the whole-image copy writes first; every later one writes over it
            record["overlap"] = "reject" if step.where == "ab-image" else "replace-existing"
            record["from"] = {"space": space, "region": f"slice-steps-copy-{name}-from-{space}"}
            to = f"slice-steps-copy-{name}-to-output-image"
            record["to"] = {"space": "output-image", "region": to}
            steps.append(record)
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
        return {
            "id": self.compat["plans"]["ab-merge"],
            "kind": "ab-merge",
            "uses-inputs": [slot for _, slot, _ in files],
            "initial": {"kind": "blank", "length": {"extent": "output"}},
            "settings": [],
            "user-mappings": [],
            "option-defaults": [],
            "pre": work,
            "steps": steps,
            "post": [],
            "require-addend-source": True,
        }

    # ------------------------------------------------------------ view contracts
    def _contracts(self, function: str) -> list[dict[str, Any]]:
        """One contract per profile the rules file names. The base is written in full and
        comes first; each other one states only what differs from it."""
        stated = self.compat["rule-contracts"][function]
        named = [
            contract
            for key in RULE_CONTRACTS[function]
            for contract in self.compat["contracts"].get(key, {}).values()
        ]
        ids = list(dict.fromkeys([stated["base"], stated["default"], *named]))
        if function == "ab-merge":
            owners = {self._profile(function, ic): (ic, "") for ic in self.target.ics}
        else:
            owners = {
                self._profile("ctrlram-replace", ic, shape): (ic, shape)
                for ic in self.target.ics
                for shape in self.target.counts
            }
        full = {name: self._contract_parts(function, *owners[name]) for name in ids}
        base = full[stated["base"]]
        return [
            {"id": stated["base"], **base},
            *(
                {
                    "id": name,
                    "extends": stated["base"],
                    **{
                        key: full[name][key]
                        for key in CONTRACT_PARTS
                        if full[name][key] != base[key]
                    },
                }
                for name in ids[1:]
            ),
        ]

    def _contract_parts(self, function: str, ic: str, shape: str) -> dict[str, list[Any]]:
        slot_facts = self.shared["slot"]
        inputs, bindings = [], []
        groups: dict[str, list[str]] = {}
        for rule, slot, required in self._contract_files(function):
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
                    "evidence-ref": self.evidence("ctrlram-replace", ic)[0],
                }
            inputs.append(
                {
                    "slot-id": slot,
                    "role": rule.name,
                    "artifact-class": rule.kind,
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
        # AB Replace's contracts carry the access rows and views of AB Merge, as today's file does
        access, views = (
            self._ctrlram_access(ic, shape) if function == "ctrlram-replace" else self._ab_access()
        )
        return {
            "inputs": inputs,
            "bindings": bindings,
            "groups": [
                {"id": group, "inputs": slots, "min": 0, "max": 1, "applicable": slots}
                for group, slots in groups.items()
            ],
            "access": access,
            "views": views,
        }

    def _ab_access(self) -> tuple[list[dict[str, str]], list[dict[str, str]]]:
        refusal = self.compat["texts"]["refusal"]
        code = next(row.name for row in self.target.dp_ab if row.owner == "tp")
        regions = ["ab-image", code.replace("X", "a"), code.replace("X", "b")]
        access = [
            {
                "region": region,
                "access": "explicit-range" if region == "ab-image" else "whole",
                "reason": refusal[region],
            }
            for region in regions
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
            view = f"{step.source}-output"
            views.append({"id": view, "space": "output-image", "region": region})
        return access, views

    def _ctrlram_access(
        self, ic: str, shape: str
    ) -> tuple[list[dict[str, str]], list[dict[str, str]]]:
        rows = [row for row in self._tp_rows(shape) if row.rule is not None]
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
            template = shared[key]
        length = _hex(row.end - row.start)
        return _fill(template, len=length, **{"dlm-crc-count": texts["dlm-crc-count"]})

    # ------------------------------------------------------------ route catalog
    def route_documents(self) -> dict[str, dict[str, Any]]:
        """One catalog file per IC, by path below profiles/ic-files."""
        result = {}
        orders = self.compat["route-order"]
        for ic in self.target.ics:
            routes = {
                "ab-merge": self._merge_route("ab-merge", ic),
                "standard-merge": self._merge_route("standard-merge", ic),
                "customized-merge": self._customized_route(ic),
            }
            for shape in self.target.counts:
                routes[f"ctrlram-{shape}"] = self._ctrlram_route(ic, shape)
                routes[f"ab-ctrlram-{shape}"] = self._ab_ctrlram_route(ic, shape)
            order = orders.get(ic, orders["default"])
            if sorted(order) != sorted(routes):
                raise ValueError(f"route-order of {ic} must name each of {sorted(routes)} once")
            result[f"catalog/routes-{ic.lower()}-part1.yaml"] = {
                "schema-version": self.shared["schema-version"],
                "routes": [routes[name] for name in order],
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

    def _merge_profile(self, workflow: str, ic: str) -> dict[str, Any]:
        record = self._profile_record(
            self._profile(workflow, ic),
            self.target.versions[workflow],
            workflow,
            ic,
            self._metadata_plan(workflow, ic),
        )
        if workflow == "ab-merge":
            record["ab"] = {"fully-symmetric": self.target.fully_symmetric}
        return record

    def _metadata_plan(self, workflow: str, ic: str) -> list[dict[str, Any]]:
        """What the app reads from each input file of a merge, use by use, then file by file."""
        document = next(
            document
            for document in self.metadata
            if document.path.split("/")[0].endswith(f"-{workflow}")
        )
        map_source = self._source(document) | {"map": self._map_variant(workflow, ic)}
        skips = self.target.chips[ic].skips if workflow == "standard-merge" else []
        entries = []
        for item in self.reads:
            if item.function != workflow or item.structure in skips:
                continue
            for use in item.uses:
                meaning = self.uses[use]
                evidence = self.read_evidence.get(use, [])
                if item.structure == "tp-flash-header":
                    evidence = (
                        self.evidence(workflow, ic) + self.read_evidence["tp-flash-header"]
                    )
                for file in item.files:
                    word = f"tp{file.removeprefix('tp-')}" if workflow == "ab-merge" else ""
                    if word:
                        template = self.structures[item.structure]["ab"]
                        name = _fill(template, **{"tpa|tpb": word, "tp-a|tp-b": file})
                    else:
                        name = self._field_id(item.structure)
                    field = self.target.fields[item.structure]
                    space = f"{file}-input"
                    entries.append(
                        {
                            "binding-id": self._binding(use, field, name, space, word)["id"],
                            "map-source": map_source,
                            "target-references": self._target_references(field, meaning),
                            "evidence-refs": evidence,
                            "space-id": space,
                            "structure-id": name,
                            "purposes": meaning["purposes"],
                        }
                    )
        return entries

    def _merge_trace(self, workflow: str, ic: str) -> dict[str, Any]:
        """The operations a report lists, and the content checks of Standard Merge."""
        texts = self.compat["texts"]
        words = texts["report-words"][ic]
        standard = workflow == "standard-merge"
        operations: list[tuple[str, str]] = []
        for step in self.target.standard_steps if standard else self.target.ab_steps:
            if step.operation == "relocate":
                operations += [
                    (
                        f"relocate-{step.name}-{part}",
                        _fill(texts["report"]["relocate"], part=word),
                    )
                    for part, word in self.compat["relocation-parts"].items()
                ]
            else:
                key = f"copy-{step.name}"
                operations.append((key, _fill(texts["report"][key], **words)))
        return {
            "operations": [
                {"operation-id": name, "sequence": 100 * number, "reason": reason}
                for number, (name, reason) in enumerate(operations, 1)
            ],
            "validations": [
                {
                    "rule-id": f"{source}-content-plausibility",
                    "issue-code": f"{source.upper()}_UNIFORM_CONTENT_WARNING",
                    "view-id": f"{source}-source",
                }
                for source in (self.target.warn_if_uniform if standard else [])
            ],
        }

    def _merge_route(self, workflow: str, ic: str) -> dict[str, Any]:
        profile = self._profile(workflow, ic)
        variant = self._map_variant(workflow, ic)
        layout = self._layout(workflow, ic).id
        files = self._contract_files(workflow)
        optional = [slot for _, slot, required in files if not required]
        size = self.target.bank if workflow == "standard-merge" else self.target.image
        # one selection with every file, and one without the optional ones
        chosen = [[slot for _, slot, _ in files]]
        if optional:
            chosen.append([slot for _, slot, required in files if required])
        selections = [
            self._selection(
                f"{profile}@{variant}",
                layout,
                self.compat["rule-files"][workflow],
                _fill(self.compat["plans"][workflow], layout=layout),
                {"ic-count": self.target.min_count, "reference-base.length": size}
                | {slot: "present" for slot in slots},
            )
            for slots in chosen
        ]
        record = self._merge_profile(workflow, ic)
        record["static-trace"] = self._merge_trace(workflow, ic)
        return self._route(
            ic,
            workflow,
            "selector-free",
            variant,
            [record],
            selections,
            discriminators=optional,
        )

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
        return record | {"ic-number-input-mode": f"{shape}-selector"}

    def _replace_facts(self, shape: str, size: int) -> dict[str, Any]:
        return {
            "reference-base": "present",
            "ctrlram-source": "present",
            "ic-count": self.target.counts[shape][0],
            "reference-base.length": size,
            f"fields.{self.target.needs}": self.target.needs_version,
        }

    def _publication(self, ic: str, function: str) -> dict[str, Any]:
        """The Standard Merge route a CtrlRAM Replace result links back to, and how."""
        kind = self.compat["publishes"][ic].get(function)
        variant = self._map_variant("standard-merge", ic)
        link = {
            "route-id": _route_id(ic, "standard-merge", "selector-free", variant),
            "map-id": variant,
        }
        return {
            f"{name}-routes": [link] if name == kind else []
            for name in ("report-metadata", "memory-layout")
        }

    def _ctrlram_route(self, ic: str, shape: str) -> dict[str, Any]:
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
        layout = self._layout("ctrlram-replace", ic, shape, self.target.counts[shape][0]).id
        selection = self._selection(
            self._ctrlram_rule_id(ic, shape),
            layout,
            self.compat["rule-files"]["ctrlram-replace"],
            _fill(self.compat["plans"]["ctrlram-replace"], layout=layout),
            self._replace_facts(shape, self.target.bank),
        )
        return self._route(
            ic,
            "ctrlram-replace",
            self._count_variant(shape),
            self._map_variant("ctrlram-replace", ic, shape),
            [profile],
            [selection],
            publication=self._publication(ic, "ctrlram"),
        )

    def _ab_ctrlram_route(self, ic: str, shape: str) -> dict[str, Any]:
        """CtrlRAM Replace on an AB image: the AB Merge profile reads it, CtrlRAM's edits it."""
        layout = self._layout("ab-replace", ic, count=self.target.counts[shape][0]).id
        banks = self.shared["ab-banks"]
        selection = self._selection(
            self._ab_replace_rule_id(ic, shape),
            layout,
            self.compat["rule-files"]["ab-replace"],
            _fill(self.compat["plans"]["ab-replace"], layout=layout),
            self._replace_facts(shape, self.target.image)
            | {f"setting.{banks['setting']}": banks["default"]},
        )
        fw = self.target.chips[ic].fw[shape]
        composite = self.compat["id-templates"]["profile"]["ab-ctrlram"]
        publication = self._publication(ic, "on-ab-image") | {
            "composite-profile-id": _fill(composite, ic=ic.lower(), fw=fw, shape=shape),
            "composite-profile-version": self.target.on_ab_version,
        }
        return self._route(
            ic,
            "ctrlram-replace",
            self._count_variant(shape),
            self._map_variant("ab-merge", ic),
            [self._merge_profile("ab-merge", ic), self._replace_profile(ic, shape)],
            [selection],
            publication=publication,
        )

    def _customized_route(self, ic: str) -> dict[str, Any]:
        workflow = "customized-merge"
        sentences = self.compat["blocker-sentences"][workflow]
        blockers = [
            {
                "blocker-id": blocker,
                "kind": sentences[blocker][0],
                "reason": sentences[blocker][1],
                "evidence-refs": self.evidence(workflow, ic),
            }
            for blocker in self.target.blocked_by
        ]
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
        family = self._shared_document().facts["file"]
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
