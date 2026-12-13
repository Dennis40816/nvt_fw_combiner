"""Validate the repository's structure C IC authoring sources offline.

Ported from the delivered check_c.py structural checks. Historical source-hash
and A/C conversion comparisons belong to the conversion run, not this validator.
Only repository-owned schemas, reference inventories and baseline contracts are
read. No firmware is executed and no byte-parity assertion is made.
"""

from __future__ import annotations

import argparse
import copy
import functools
import itertools
import json
import re
import sys
from decimal import Decimal

if __package__:
    from . import ic_files_integrity as integrity_checks
    from . import ic_files_route_declarations as route_checks
    from . import ic_files_metadata_envelopes as metadata_checks
    from . import ic_files_disclosure as disclosure_checks
    from . import ic_files_version_info as version_checks
    from . import ic_files_vendor_options as vendor_checks
    from .ic_files_version_info import hx
else:
    import ic_files_integrity as integrity_checks
    import ic_files_route_declarations as route_checks
    import ic_files_metadata_envelopes as metadata_checks
    import ic_files_disclosure as disclosure_checks
    import ic_files_version_info as version_checks
    import ic_files_vendor_options as vendor_checks
    from ic_files_version_info import hx
from pathlib import Path

if __package__:
    from . import ic_files_profile_checks as profile_checks
    from .ic_files import GROUP_REFS, Schemas, YamlDocument, expand_sources, unique_pairs
else:
    import ic_files_profile_checks as profile_checks
    from ic_files import GROUP_REFS, Schemas, YamlDocument, expand_sources, unique_pairs

ROOT = Path(__file__).resolve().parents[1]
HERE = ROOT / "profiles/ic-files"
REFERENCE_PATH = Path(__file__).with_name("ic_files_structure_refs.json")
ROUTES_PATH = Path(__file__).with_name("ic_files_routes.json")
AB_INVOCATIONS_PATH = Path(__file__).with_name("ic_files_ab_invocations.json")
FOLDERS = {
    "definition": "definitions",
    "part": "parts",
    "ic": "ic",
    "rule": "rules",
    "tool": "tools",
    "routes": "catalog",
}


def load_documents(base):
    documents = {
        path.relative_to(base).as_posix(): YamlDocument(path, path.read_bytes())
        for folder in FOLDERS.values()
        for path in sorted([*(base / folder).rglob("*.yaml"), *(base / folder).rglob("*.yml")])
    }
    expand_sources(documents)
    return {path: doc.root.plain() for path, doc in documents.items()}


@functools.lru_cache(maxsize=1)
def reference_inventory():
    return read(REFERENCE_PATH)


@functools.lru_cache(maxsize=1)
def source_identity_names():
    return frozenset(reference_inventory()["sourceIdentities"])


require = profile_checks.require
reference_range = profile_checks.reference_range
builtin_view_range = profile_checks.builtin_view_range
check_bank_instances = profile_checks.check_bank_instances


def read(path):
    return json.loads(
        path.read_text(encoding="utf-8-sig"), object_pairs_hook=unique_pairs
    )


def read_contract(text):
    # Keep the raw exponent and count normalized digits without expanding the number.
    def number(token):
        value = Decimal(token)
        if not value:
            return 0
        exponent = token.lower().partition("e")[2]
        require(not exponent or -(2**31) <= int(exponent) < 2**31,
                "P836: contract exponent must fit Int32")
        require(value.adjusted() < 4096,
                "P835: normalized contract integer exceeds 4096 decimal digits")
        return int(value) if value == value.to_integral_value() else float(token)

    return json.loads(text, object_pairs_hook=unique_pairs, parse_int=number, parse_float=number)


def walk(data, path="$", key=None):
    yield path, data, key
    if isinstance(data, dict):
        for k, v in data.items():
            yield from walk(v, path + "." + k, k)
    elif isinstance(data, list):
        for i, v in enumerate(data):
            yield from walk(v, f"{path}[{i}]", key)


def fallback_schema_check(document, schema):
    """Small schema-subset evaluator, used only if jsonschema cannot import."""

    supported = {
        "$schema", "$id", "$defs", "$ref", "schema-version", "title", "description", "default",
        "type", "const", "enum", "oneOf", "anyOf", "allOf", "not", "if", "then", "else",
        "properties", "required", "additionalProperties", "minProperties",
        "items", "minItems", "maxItems", "uniqueItems", "contains",
        "minLength", "maxLength", "pattern", "minimum", "maximum", "dependentRequired",
    }

    def check_keywords(rule):
        if isinstance(rule, bool):
            return
        for keyword in rule:
            require(keyword in supported, "Unsupported schema keyword " + keyword)
        if "$ref" in rule:
            require(
                rule["$ref"].startswith("#/$defs/")
                and rule["$ref"][len("#/$defs/"):] in schema.get("$defs", {}),
                "Unsupported or dangling schema reference " + rule["$ref"],
            )
        for keyword in ("properties", "$defs"):
            for child in rule.get(keyword, {}).values():
                check_keywords(child)
        for keyword in ("items", "contains", "additionalProperties", "if", "then", "else", "not"):
            if keyword in rule:
                check_keywords(rule[keyword])
        for keyword in ("oneOf", "anyOf", "allOf"):
            for child in rule.get(keyword, []):
                check_keywords(child)

    check_keywords(schema)

    def valid(data, rule):
        if isinstance(rule, bool):
            return rule
        if "$ref" in rule:
            if not valid(data, schema["$defs"][rule["$ref"][len("#/$defs/"):]]):
                return False
        if "oneOf" in rule and sum(valid(data, x) for x in rule["oneOf"]) != 1:
            return False
        if "anyOf" in rule and not any(valid(data, x) for x in rule["anyOf"]):
            return False
        if "allOf" in rule and not all(valid(data, x) for x in rule["allOf"]):
            return False
        if "not" in rule and valid(data, rule["not"]):
            return False
        if "if" in rule:
            branch = "then" if valid(data, rule["if"]) else "else"
            if branch in rule and not valid(data, rule[branch]):
                return False
        if "const" in rule and data != rule["const"]:
            return False
        if "enum" in rule and data not in rule["enum"]:
            return False
        types = {
            "object": isinstance(data, dict),
            "array": isinstance(data, list),
            "string": isinstance(data, str),
            "integer": isinstance(data, int) and not isinstance(data, bool),
            "boolean": isinstance(data, bool),
            "null": data is None,
        }
        if "type" in rule and not any(
            types.get(t, False)
            for t in ([rule["type"]] if isinstance(rule["type"], str) else rule["type"])
        ):
            return False
        if isinstance(data, dict):
            if any(k in data and any(required not in data for required in dependencies)
                   for k, dependencies in rule.get("dependentRequired", {}).items()):
                return False
            if any(k not in data for k in rule.get("required", [])) or len(
                data
            ) < rule.get("minProperties", 0):
                return False
            props = rule.get("properties", {})
            for k, v in data.items():
                sub = props.get(k, rule.get("additionalProperties", True))
                if not valid(v, sub):
                    return False
        if isinstance(data, list):
            if (
                not rule.get("minItems", 0)
                <= len(data)
                <= rule.get("maxItems", sys.maxsize)
            ):
                return False
            if rule.get("uniqueItems") and len(
                {json.dumps(x, sort_keys=True) for x in data}
            ) != len(data):
                return False
            if not all(valid(x, rule.get("items", True)) for x in data):
                return False
            if "contains" in rule and not any(valid(x, rule["contains"]) for x in data):
                return False
        if isinstance(data, str):
            if (
                not rule.get("minLength", 0) <= len(data) <= rule.get("maxLength", sys.maxsize)
                or "pattern" in rule
                and re.search(rule["pattern"], data) is None
            ):
                return False
        if isinstance(data, int) and not isinstance(data, bool):
            if data < rule.get("minimum", -sys.maxsize) or data > rule.get(
                "maximum", sys.maxsize
            ):
                return False
        return True

    require(valid(document, schema), "Hand-written structural schema check failed")


def key(v):
    return json.dumps(v, sort_keys=True, separators=(",", ":"), ensure_ascii=False)


def by_id(xs, member):
    out = {}
    for x in xs:
        if x[member] in out:
            raise ValueError(f"Duplicate {member} {x[member]}")
        out[x[member]] = x
    return out


def index(xs):
    return {name: {k: v for k, v in x.items() if k != "id"}
            for name, x in by_id(xs, "id").items()}


def matches(w, facts):
    if isinstance(w, list):
        return all(matches(x, facts) for x in w)
    f = w["fact"]
    k = w["kind"]
    if k == "present":
        return f in facts and facts[f] is not None
    if k == "absent":
        return f not in facts or facts[f] is None
    if f not in facts:
        raise ValueError("Pending selection fact " + f)
    v = facts[f]
    if k == "equals":
        return v == w["equals"]

    def cv(x):
        return tuple(int(y) for y in x.split(".")) if isinstance(x, str) else x

    return (
        ("at-least" not in w or cv(v) >= cv(w["at-least"]))
        and ("at-most" not in w or cv(v) <= cv(w["at-most"]))
        and ("below" not in w or cv(v) < cv(w["below"]))
    )


def source_name(value):
    if not value.startswith("gap-"):
        value = re.sub(r"header-(\d+)-", r"header-bank\1-", value)
    value = value.replace("nt51927-927-", "nt51927-type927-")
    value = value.replace("@2-8-ic", "@ic-count2-through8")
    if value.startswith("gap-"):
        value = re.sub(r"(?<=-)([0-9][0-9a-f]*)(?=-|$)", r"offset\1", value)
    if value.startswith("header-dlm-crc-"):
        value = re.sub(r"(?<=-)([0-9]+)(?=-|$)", r"offset\1", value)
    if value.endswith("-output") and value.startswith(("header-crc-", "diff-ctrlram-")):
        value = re.sub(r"(?<=-)([0-9]+)(?=-|$)", r"offset\1", value)
    return value


def document_policy(path, data):
    require(
        isinstance(data, dict)
        and list(data)[0] == "schema-version"
        and type(data["schema-version"]) is int
        and data["schema-version"] == 1,
        str(path) + ": schema-version: 1 must be the first key",
    )
    if str(path).replace("\\", "/").split("/")[0] in {
        "ic",
        "parts",
        "rules",
        "definitions",
    }:
        for location, node, _ in walk(data):
            if isinstance(node, dict):
                for member in ["id", "definition", "part", "rule"]:
                    value = node.get(member)
                    if isinstance(value, str):
                        require(
                            value in source_identity_names() or not re.search(
                                r"[0-9a-fA-F]{8,}|-\d+-|range-(?:pre|steps|post)-",
                                value,
                            ),
                            str(path) + ": nonsemantic id " + value + " at " + location,
                        )


def validate_identity_aliases(documents):
    kinds = {}
    for document in documents.values():
        for kind, identity in alias_declarations(document):
            kinds.setdefault(identity, set()).add(kind)
    declared = set(kinds)
    aliases = {}
    for path, document in documents.items():
        previous_ids, current_ids = set(), set()
        for item in document.get("aliases", []):
            old, new = item["previous-id"], item["current-id"]
            require(old not in previous_ids, path + ": duplicate previous-id " + old)
            require(new not in current_ids, path + ": duplicate current-id " + new)
            previous_ids.add(old)
            current_ids.add(new)
            require(
                old in source_identity_names() or old in product_view_ids(),
                path + ": previous alias is not an immutable source declaration " + old,
            )
            require(
                new in declared,
                path + ": alias target is not a declared identity " + new,
            )
            require(not kinds.get(old, set()) & kinds.get(new, set()),
                    path + ": alias collides with a declared identity of the same kind " + old)
            require(
                old != new and source_name(old) == new,
                path + ": alias is not the published identity rename " + old,
            )
            require(
                new not in aliases or aliases[new] == old,
                "Ambiguous historical identity " + new,
            )
            aliases[new] = old
    used = {
        node for document in documents.values() for _, node, _ in walk(document)
        if isinstance(node, str)
    }
    unused = source_identity_names() - used
    require(not unused, "Unused source identity: " + ", ".join(sorted(unused)))
    return aliases


def alias_declarations(value, kind="document"):
    if isinstance(value, dict):
        if isinstance(value.get("id"), str):
            yield kind, value["id"]
        if isinstance(value.get("binding-id"), str):
            yield "metadata-bindings", value["binding-id"]
        for member, child in value.items():
            if kind == "document" and member in {"definition", "part", "rule"}:
                yield member, child
            if member != "aliases":
                yield from alias_declarations(child, member)
    elif isinstance(value, list):
        for child in value:
            yield from alias_declarations(child, kind)


@functools.lru_cache(maxsize=1)
def product_view_ids():
    return frozenset(
        node["viewId"]
        for path in (ROOT / "profiles/built-in").rglob("*.json")
        for _, node, _ in walk(read(path))
        if isinstance(node, dict) and isinstance(node.get("viewId"), str)
    )


def restore_identities(value, aliases, member=None):
    """Restore typed identity positions only. Literal values never pass through an alias map."""
    identity_members = {
        "id",
        "space",
        "region",
        "parent",
        "within",
        "definition-id",
        "metadata-membership",
        "from-fields",
        "field",
        "other",
        "span",
        "series-ref",
        "group",
        "input",
        "root",
        "rule",
        "transforms",
        "primaries",
        "complement",
        "subject",
    }
    if isinstance(value, list):
        return [restore_identities(item, aliases, member) for item in value]
    if isinstance(value, dict):
        return {
            (
                aliases.get(name, name)
                if member in {"fields", "regions", "inputs", "integrity"}
                else name
            ): restore_identities(item, aliases, name)
            for name, item in value.items()
        }
    if isinstance(value, str) and (
        member in identity_members or (member == "fact" and value.startswith("fields."))
    ):
        if value in aliases:
            return aliases[value]
        if member in {"from-fields", "fact"}:
            return ".".join(aliases.get(piece, piece) for piece in value.split("."))
    return value


def unname(v):
    if isinstance(v, list):
        return [unname(x) for x in v]
    if not isinstance(v, dict):
        return v
    return {
        k: (index([unname(x) for x in x]) if k == "fields" else unname(x))
        for k, x in v.items()
    }


def self_space(v, sid):
    if isinstance(v, list):
        return [self_space(x, sid) for x in v]
    if isinstance(v, dict):
        return {
            k: (sid if k == "space" and x == "$self" else self_space(x, sid))
            for k, x in v.items()
        }
    return v


def tool_metadata(v, tools):
    """Include the separately owned tool version/architecture and complete method table."""
    if isinstance(v, list):
        return [tool_metadata(x, tools) for x in v]
    if not isinstance(v, dict):
        return v
    out = {k: tool_metadata(x, tools) for k, x in v.items()}
    if isinstance(out.get("tool"), str):
        name = out["tool"]
        require(name in tools, "Dangling tool metadata " + name)
        data = tools[name]
        out["tool"] = {
            "id": name,
            **{
                k: copy.deepcopy(data[k])
                for k in ["version", "architecture", "platform", "methods"]
                if k in data
            },
        }
    if out.get("kind") == "vendor-footer" and isinstance(out.get("file"), str):
        out["file"] = {
            "path": out["file"],
            "methods": copy.deepcopy(tools["integrity-methods"]["methods"]),
        }
    return out


class Tree:
    def __init__(self, base, force_fallback=False):
        self.base = base
        self.documents = load_documents(base)
        self.defs = {}
        self.parts = {}
        self.ics = {}
        self.rules = {}
        self.invocations = {}
        self.tools = {}
        self.engine = "fallback schema evaluator"
        self.source_aliases = {}
        self.parameter_count = 0
        for typ, folder in FOLDERS.items():
            schema = read(base / "schema" / f"{typ}.schema.json")
            resolver = Schemas(base / "schema")
            for name, definition in list(schema.get("$defs", {}).items()):
                if "$ref" in definition and not definition["$ref"].startswith("#"):
                    schema["$defs"][name] = resolver.resolve(definition, base / "schema" / f"{typ}.schema.json")[0]
            document_policy("schema/" + typ + ".schema.json", schema)
            for branch in schema.get("oneOf", [schema]):
                require(
                    "schema-version" in branch["required"]
                    and branch["properties"]["schema-version"]["const"] == 1,
                    typ + ": schema must require version 1",
                )

            def validate(d, s=schema):
                fallback_schema_check(d, s)

            if not force_fallback:
                try:
                    from jsonschema import Draft202012Validator
                except ImportError:
                    pass
                else:
                    Draft202012Validator.check_schema(schema)
                    validator = Draft202012Validator(schema)
                    validate = validator.validate
                    self.engine = "jsonschema Draft 2020-12"
            for path, data in self.documents.items():
                if not path.startswith(folder + "/"):
                    continue
                document_policy(path, data)
                try:
                    validate(data)
                except Exception as error:
                    raise ValueError(f"{path}: schema rejected: {str(error)[:750]}") from error
        for path, data in self.documents.items():
            for p, node, _ in walk(data):
                if (
                    isinstance(node, list)
                    and node
                    and all(isinstance(x, dict) and "id" in x for x in node)
                ):
                    index(node)
                if isinstance(node, dict) and {"space", "start", "end"} <= node.keys():
                    require(
                        0 <= int(node["start"], 16) < int(node["end"], 16),
                        path + ": invalid half-open range " + p,
                    )
                if isinstance(node, dict) and "when" in node:
                    conditions = (
                        node["when"]
                        if isinstance(node["when"], list)
                        else [node["when"]]
                    )
                    for w in conditions:
                        require(
                            isinstance(w, dict), path + ": when must use object form"
                        )
                        require(
                            w["kind"] != "equals" or "equals" in w,
                            path + ": equals lacks comparison",
                        )
                        require(
                            w["kind"] != "interval"
                            or any(k in w for k in ["at-least", "at-most", "below"]),
                            path + ": empty interval",
                        )
                if isinstance(node, dict) and node.get("type") == "choice":
                    require(
                        node["default"] in node["values"],
                        path + ": choice default is not declared",
                    )
                if isinstance(node, dict) and isinstance(node.get("count"), dict):
                    c = node["count"]
                    require(
                        "max" not in c or c["min"] <= c["max"],
                        path + ": invalid binding count bounds",
                    )
            if path.startswith("definitions/"):
                did = data["definition"]
                require(did not in self.defs, "Duplicate definition " + did)
                self.defs[did] = data
            elif path.startswith("parts/"):
                require(
                    data["part"] not in {x["part"] for x in self.parts.values()},
                    "Duplicate part id " + data["part"],
                )
                self.parts[path] = data
            elif path.startswith("ic/"):
                for source in data.get("version-info", {}).get("dp", {}).values():
                    version_checks.version_format(self.defs, source["format"])
                for ic in data["ic"]:
                    require(ic not in self.ics, "Duplicate IC " + ic)
                    self.ics[ic] = path
            elif path.startswith("rules/"):
                rid = data["rule"]
                require(rid not in self.rules, "Duplicate rule " + rid)
                self.rules[rid] = data
            elif path.startswith("tools/"):
                tool = data["tool"]
                require(tool not in self.tools, "Duplicate tool " + tool)
                self.tools[tool] = data
                for inv in data["invocations"]:
                    iid = inv["id"]
                    require(iid not in self.invocations, "Duplicate invocation " + iid)
                    self.invocations[iid] = {
                        k: copy.deepcopy(v) for k, v in inv.items() if k != "id"
                    }
                    if tool == "legacy-combiner":
                        parameters = index(data["parameters"])
                        self.parameter_count = len(parameters)
                        require(
                            len({key(v) for v in parameters.values()})
                            == len(parameters),
                            "Duplicate shared parameter value",
                        )
                        for command in self.invocations[iid].get("commands", []):
                            refs = command.pop("parameter-refs")
                            for field, reference in refs.items():
                                require(
                                    reference in parameters,
                                    "Dangling command parameter " + reference,
                                )
                                item = copy.deepcopy(parameters[reference])
                                mode_scope = item.pop("for-mode", None)
                                if mode_scope is not None:
                                    require(
                                        field == "crc" and mode_scope == refs["mode"],
                                        "CRC parameter belongs to a different command mode",
                                    )
                                require(
                                    len(item) == 1,
                                    "Parameter must define one typed field",
                                )
                                name, value = next(iter(item.items()))
                                require(
                                    name == field,
                                    "Parameter reference has the wrong type " + field,
                                )
                                require(
                                    name not in command,
                                    "Conflicting command parameter " + name,
                                )
                                command[name] = copy.deepcopy(value)
                            require(
                                {"family", "mode"} <= command.keys(),
                                "Command requires family and mode parameters",
                            )
        self.source_aliases = validate_identity_aliases(self.documents)
        method_codes = [x["method"] for x in self.tools["integrity-methods"]["methods"]]
        require(
            len(method_codes) == len(set(method_codes)), "Duplicate footer method code"
        )
        for inv in self.invocations.values():
            if inv["kind"] == "vendor-footer":
                require(
                    inv["file"] in self.documents,
                    "Dangling method-table file " + inv["file"],
                )
                require(
                    inv["method"] in method_codes,
                    "Dangling footer method " + inv["method"],
                )
            else:
                require(inv["tool"] in self.tools, "Dangling tool " + inv["tool"])
            artifacts = {x["id"] for x in inv.get("artifacts", [])}
            for command in inv.get("commands", []):
                require(
                    set(command.get("artifact-order", [])) <= artifacts,
                    "Dangling staged artifact argument",
                )
        metadata_checks.validate(self.documents, ROOT)
        route_checks.dynamic_checks.validate_documents(self.documents, ROOT)
        disclosure_checks.validate(self.documents, ROOT, resolve_view_contracts(self.rules))
        self.routes = route_checks.admit(self.documents, read(ROUTES_PATH),
            read(ROOT / "docs/contracts/canonical-capability-policy-v1.json")["routes"], builtin_documents(), dynamic_registrations())
        self.cases = [reference_inventory()["rejectionCase"]]
        document_policy("routes.json", self.routes)
        self.layout_cache = {}
        self.check_distinct_rules()

    def check_distinct_rules(self):
        def resolve_ids(value):
            if isinstance(value, list):
                return [resolve_ids(x) for x in value]
            if not isinstance(value, dict):
                return value
            result = {}
            for name, item in value.items():
                if name == "run":
                    require(item in self.invocations, "Dangling invocation " + item)
                    result[name] = resolve_ids(self.invocations[item])
                else:
                    result[name] = resolve_ids(item)
            return result

        seen = {}
        for name, doc in self.rules.items():
            plans = sorted(
                [
                    resolve_ids({k: v for k, v in p.items() if k != "id"})
                    for p in doc["plans"]
                ],
                key=key,
            )
            signature = key(plans)
            require(
                signature not in seen,
                "Identical resolved rule plans must share one file: "
                + name
                + " / "
                + seen.get(signature, ""),
            )
            seen[signature] = name
        return len(seen)

    def layout(self, file, lid):
        k = (file, lid)
        if k in self.layout_cache:
            return self.layout_cache[k]
        doc = self.documents[file]
        layouts = index(doc["layouts"])
        require(lid in layouts, "Dangling layout " + lid)
        lay = copy.deepcopy(layouts[lid])
        lay["id"] = lid
        for entry in lay.get("include", []):
            path = entry["file"]
            require(
                path in self.parts and ".." not in Path(path).parts,
                "Dangling or escaping include " + path,
            )
            part = self.parts[path]
            if "fact-set" in entry:
                sets = index(part.get("fact-sets", []))
                require(
                    entry["fact-set"] in sets, "Dangling fact set " + entry["fact-set"]
                )
                part = sets[entry["fact-set"]]
            for g, refs in GROUP_REFS.items():
                available = index(part.get(g, []))
                present = index(lay.get(g, []))
                for name in entry.get(refs, []):
                    require(
                        name in available,
                        "Dangling include " + path + ":" + g + "." + name,
                    )
                    require(
                        name not in present,
                        "Conflicting include; whole-record override forbidden "
                        + lid
                        + ":"
                        + g
                        + "."
                        + name,
                    )
                    lay.setdefault(g, []).append(
                        {"id": name, **copy.deepcopy(available[name])}
                    )
                    present[name] = available[name]
        if "check-order" in lay:
            checks = index(lay["checks"])
            require(
                set(lay["check-order"]) == set(checks),
                "Check order must name every check once",
            )
            lay["checks"] = [{"id": n, **checks[n]} for n in lay["check-order"]]
        lay = version_checks.expand_layout(lay, doc, self.defs)
        profile_checks.check_ab_layout(lay, file + ":" + lid)
        self.layout_cache[k] = lay
        return lay

    def located(self, placement):
        name = placement["id"]
        did = placement["definition"]
        require(did in self.defs, "Dangling definition " + did)
        f = copy.deepcopy(version_checks.expand_format(self.defs[did], self.defs))
        f.pop("definition")
        f.pop("schema-version")
        f.pop("aliases", None)
        f = unname(f)
        f = self_space(f, name)
        f["required"] = placement["required"]
        at = copy.deepcopy(placement["at"])
        if f["kind"] == "group":
            require(
                isinstance(at, dict) and at.get("kind") == "group",
                "Group requires located member collection",
            )
            for x in at["locations"]:
                require(
                    x["id"] in f.get("fields", {}), "Dangling group location " + x["id"]
                )
                f["fields"][x["id"]]["at"] = x["at"]
        elif at is not None:
            f["at"] = at
        if f["kind"] in {"structure", "scalar"}:
            require(at is not None, "Located byte field requires a locator " + name)
        for k in ["bindings", "map-selection"]:
            if k in placement:
                f[k] = copy.deepcopy(placement[k])
        for _, v, _ in walk(f):
            if isinstance(v, dict) and v.get("kind") in {"structure", "scalar"}:
                require(
                    "at" in v, "A resolved byte field is missing its located binding"
                )
        return f

    def select(self, file, bid, facts):
        doc = self.documents[file]
        bs = index(doc["rules"])
        require(bid in bs, "Dangling IC rule binding " + bid)
        b = bs[bid]
        rid = b["rule"]
        require(rid in self.rules, "Dangling rule " + rid)
        plans = index(self.rules[rid]["plans"])
        # All plan alternatives must agree on setting types/defaults for their binding.
        facts = copy.deepcopy(facts)
        if "ic-count" in facts:
            require(
                type(facts["ic-count"]) is int and facts["ic-count"] > 0,
                "IC count must be a positive integer",
            )
        links = b["plan-bindings"]
        for link in links:
            require(link["plan"] in plans, "Dangling rule plan " + link["plan"])
            for setting in (
                plans[link["plan"]]["settings"] + plans[link["plan"]]["option-defaults"]
            ):
                name = "setting." + setting["id"]
                if "default" in setting:
                    facts.setdefault(name, setting["default"])
                if setting["type"] == "choice" and name in facts:
                    require(
                        facts[name] in setting["values"],
                        "Invalid choice " + setting["id"],
                    )
                if setting["type"] == "boolean" and name in facts:
                    require(
                        type(facts[name]) is bool, "Invalid boolean " + setting["id"]
                    )
                if setting["type"] == "hex-length":
                    require(name in facts, "Missing user-requested output length")
                    value = facts[name]
                    require(
                        isinstance(value, str)
                        and re.fullmatch(r"0x[0-9A-Fa-f]+", value),
                        "Output length must be a hexadecimal byte length",
                    )
                    n = int(value, 16)
                    require(
                        int(setting["min-length"], 16)
                        <= n
                        <= int(setting["max-length"], 16),
                        "Output length outside source bounds",
                    )
        chosen = []
        for group in b["variants"]:
            selected = [c for c in group["cases"] if matches(c["when"], facts)]
            require(
                len(selected) == 1,
                f"{file}:{bid}: expected exactly one layout name, got {len(selected)}",
            )
            chosen.append(selected[0]["use"])
        require(
            len(chosen) == 1, "A binding must select one layout, never merge records"
        )
        lid = chosen[0]
        selected = [x for x in links if x["layout"] == lid]
        require(len(selected) == 1, "Layout must identify one complete plan")
        link = selected[0]
        pid = link["plan"]
        plan = copy.deepcopy(plans[pid])
        plan.pop("id", None)
        names = index(self.rules[rid]["naming"])
        require(
            link["naming-ref"] in names, "Dangling naming rule " + link["naming-ref"]
        )
        return (
            self.layout(file, lid),
            plan,
            names[link["naming-ref"]],
            facts,
            (lid, rid, pid),
        )

    def resolve(self, file, bid, facts):
        lay, plan, naming, facts, identity = self.select(file, bid, facts)
        rs = index(lay["regions"])
        size = lay["size"]
        size = facts["setting." + size["setting"]] if isinstance(size, dict) else size
        extents = {x["id"]: x["length"] for x in lay.get("extents", [])}
        extents["output"] = size

        def expand(v):
            if isinstance(v, list):
                return [expand(x) for x in v]
            if not isinstance(v, dict):
                return copy.deepcopy(v)
            if set(v) == {"ic-count", "at"}:
                at = expand(v["at"])
                require(
                    {"space", "start", "end"} <= at.keys(),
                    "Expected backup start must resolve to a layout region",
                )
                return {"ic-count": v["ic-count"], "start": at["start"]}
            if set(v) == {"extent"}:
                require(v["extent"] in extents, "Dangling extent " + v["extent"])
                return extents[v["extent"]]
            if {"space", "region"} <= v.keys():
                require(v["region"] in rs, "Dangling region " + v["region"])
                r = rs[v["region"]]
                start = int(r["start"], 16) + int(v.get("offset", "0x0"), 16)
                length = (
                    int(v["length"], 16) if "length" in v else int(r["end"], 16) - start
                )
                require(
                    length > 0
                    and start >= int(r["start"], 16)
                    and start + length <= int(r["end"], 16),
                    "Region slice out of bounds " + v["region"],
                )
                # A complete-source seed extends to the explicitly supplied source envelope.
                if (
                    plan["initial"].get("root") == v["region"]
                    and "input" in plan["initial"]
                    and "length" not in v
                    and "offset" not in v
                ):
                    inputid = plan["initial"]["input"]
                    if inputid + ".length" in facts:
                        length = facts[inputid + ".length"]
                return {
                    "space": v["space"],
                    "start": hx(start),
                    "end": hx(start + length),
                }
            return {k: expand(x) for k, x in v.items()}

        out = {
            "regions": {
                x["id"]: {k: v for k, v in x.items() if k not in {"id", "origin"}}
                for x in lay["regions"]
                if x.get("origin", "map") == "map"
            },
            "fields": {x["id"]: expand(self.located(x)) for x in lay["fields"]},
            "inputs": index(lay["inputs"]),
            "checks": expand(lay["checks"]),
            "banks": [{k: copy.deepcopy(v) for k, v in bank.items() if k != "tp-code-region"}
                      for bank in lay["banks"]],
            "settings": plan["settings"],
            "user-mappings": plan["user-mappings"],
            "option-defaults": plan["option-defaults"],
            "naming": copy.deepcopy(naming),
            "uses-inputs": copy.deepcopy(plan["uses-inputs"]),
            "sizes": copy.deepcopy(self.documents[file]["sizes"]),
        }
        if "topology" in self.documents[file]:
            out["topology"] = copy.deepcopy(self.documents[file]["topology"])
        out["initial"] = expand(plan["initial"])
        if "input" in out["initial"] and "size-without-source" in out["initial"]:
            out["initial"]["length"] = (
                hx(facts[out["initial"]["input"] + ".length"])
                if out["initial"]["input"] + ".length" in facts
                else out["initial"]["size-without-source"]
            )
        out["integrity"] = {}
        for x in lay["integrity"]:
            if "run" in x:
                require(x["run"] in self.invocations, "Dangling invocation " + x["run"])
                v = self.invocations[x["run"]]
            else:
                v = {k: v for k, v in x.items() if k != "id"}
            out["integrity"][x["id"]] = expand(v)
        active = dict(facts)
        for o in plan["option-defaults"]:
            active.setdefault("option." + o["id"], o["default"])
        for phase in ["pre", "steps", "post"]:
            out[phase] = [
                expand(s)
                for s in plan[phase]
                if "when" not in s or matches(s["when"], active)
            ]
        for k in ["bank-processing", "recompute"]:
            if k in lay:
                out[k] = expand(lay[k])

        # Expand tool references in executable use positions to compare their complete contracts.
        def run_contract(v):
            if isinstance(v, list):
                return [run_contract(x) for x in v]
            if not isinstance(v, dict):
                return v
            result = {}
            for k, x in v.items():
                if k in {"run", "finalize"} and isinstance(x, str):
                    require(x in self.invocations, "Dangling invocation " + x)
                    if k == "run" and "rule" in v:
                        parent, _, _, _, _ = self.select(file, v["rule"], facts)
                        aliases = [
                            s["id"] for s in parent["integrity"] if s.get("run") == x
                        ]
                        require(
                            len(aliases) == 1,
                            "Recompute must reference the selected existing local invocation",
                        )
                        local, _ = self.resolve(file, v["rule"], facts)
                        result[k] = local["integrity"][aliases[0]]
                    else:
                        result[k] = expand(self.invocations[x])
                else:
                    result[k] = run_contract(x)
            return result

        for phase in ["pre", "steps", "post", "recompute", "bank-processing"]:
            if phase in out:
                out[phase] = run_contract(out[phase])
        # Resolve explicit historical identities to the source vocabulary for the unchanged comparator.
        # Values, categories, array order and tool metadata remain item-for-item comparisons.
        return restore_identities(
            tool_metadata(out, self.tools), self.source_aliases
        ), identity

    def validate_links(self):
        view_contract_checks(self)
        checked = 0
        for file, doc in self.documents.items():
            if not file.startswith("ic/"):
                continue
            layouts = index(doc["layouts"])
            bindings = index(doc["rules"])
            for bid, b in bindings.items():
                require(
                    set(b["ic-refs"]) <= set(doc["ic"]),
                    "Rule binding refers to a different IC",
                )
                require(b["rule"] in self.rules, "Dangling rule " + b["rule"])
                rd = self.rules[b["rule"]]
                plans = index(rd["plans"])
                namings = index(rd["naming"])
                uses = {c["use"] for v in b["variants"] for c in v["cases"]}
                require(
                    uses == {x["layout"] for x in b["plan-bindings"]},
                    "Variant/plan layout references disagree " + bid,
                )
                require(
                    len({x["layout"] for x in b["plan-bindings"]})
                    == len(b["plan-bindings"]),
                    "Multiple complete plans for one layout " + bid,
                )
                for link in b["plan-bindings"]:
                    require(
                        link["layout"] in layouts, "Dangling layout " + link["layout"]
                    )
                    require(link["plan"] in plans, "Dangling plan " + link["plan"])
                    require(
                        link["naming-ref"] in namings,
                        "Dangling naming reference " + link["naming-ref"],
                    )
                    lay = self.layout(file, link["layout"])
                    rs = index(lay["regions"])
                    inputs = index(lay["inputs"])
                    fs = {x["id"]: self.located(x) for x in lay["fields"]}
                    plan = plans[link["plan"]]
                    self.check_integrity(lay, plan, file + ":" + lay["id"], file, {**b, "id": bid}, link)
                    checked += 1
                    require(
                        set(plan["uses-inputs"]) <= set(inputs),
                        "Rule uses undeclared input " + bid,
                    )
                    for mapping in plan["user-mappings"]:
                        require(
                            mapping["input"] in inputs,
                            "Dangling mapping input " + mapping["input"],
                        )
                        require(
                            mapping["root"] == "output-image" or mapping["root"] in rs,
                            "Dangling mapping root " + mapping["root"],
                        )
                        require(
                            set(mapping.get("allowed-regions", [])) <= set(rs),
                            "Dangling mapping region whitelist",
                        )
                    # All region references in all plans and tool contracts must exist in every bound layout.
                    surfaces = [plan] + list(fs.values()) + lay["checks"]
                    for x in lay["integrity"]:
                        if "run" in x:
                            require(
                                x["run"] in self.invocations,
                                "Dangling invocation " + x["run"],
                            )
                            surfaces.append(self.invocations[x["run"]])
                        else:
                            surfaces.append(x)
                    if "recompute" in lay:
                        r = lay["recompute"]
                        require(
                            r["rule"] in bindings,
                            "Dangling recompute rule " + r["rule"],
                        )
                        require(
                            r["run"] in self.invocations,
                            "Dangling recompute invocation " + r["run"],
                        )
                        target = bindings[r["rule"]]
                        require(
                            all(
                                p["kind"] == "ctrlram-replace"
                                for p in self.rules[target["rule"]]["plans"]
                            ),
                            "Recompute target must be CtrlRAM",
                        )
                        require(
                            any(
                                any(
                                    s.get("run") == r["run"]
                                    for s in self.layout(file, link["layout"])[
                                        "integrity"
                                    ]
                                )
                                for link in target["plan-bindings"]
                            ),
                            "Recompute must reuse an existing local invocation",
                        )
                    for bank in lay.get("bank-processing", []):
                        require(
                            bank["rule"] in bindings,
                            "Dangling bank rule " + bank["rule"],
                        )
                        require(
                            bank["bank"] in rs
                            and bank["bank"] in {b["id"] for b in lay["banks"]},
                            "Dangling bank " + bank["bank"],
                        )
                        if "finalize" in bank:
                            require(
                                bank["finalize"] in self.invocations,
                                "Dangling finalizer " + bank["finalize"],
                            )
                    check_bank_instances(lay, plan, file + ":" + lay["id"])
                    transforms = {
                        s.get("id")
                        for phase in ["pre", "steps", "post"]
                        for s in plan[phase]
                        if s["kind"] == "transform" and s.get("encoding") == "u32le"
                    }
                    for surface in surfaces:
                        for path, v, _ in walk(surface):
                            if not isinstance(v, dict):
                                continue
                            if "region" in v:
                                require(
                                    v["region"] in rs,
                                    f"{file}:{bid}:{path}: dangling region {v['region']}",
                                )
                            if v.get("kind") in {"marker", "selected"}:
                                require(
                                    v["within"] in rs,
                                    "Dangling locator result region " + v["within"],
                                )
                            if v.get("kind") == "integrity":
                                require(
                                    v["run"] in self.invocations,
                                    "Dangling rule invocation " + v["run"],
                                )
                            if "placed-write" in v:
                                pw = v["placed-write"]
                                require(
                                    pw["marker"] in fs,
                                    "Dangling placement marker " + pw["marker"],
                                )
                                loc = fs[pw["marker"]].get("at", {})
                                require(
                                    loc.get("kind") == "marker"
                                    and loc.get("match") == "unique",
                                    "Placement requires a unique actual marker locator",
                                )
                            if (
                                v.get("covers") == "unknown"
                                or v.get("algorithm") == "unknown"
                            ):
                                require(
                                    v.get("reason"),
                                    "Unknown checksum facts require a reason",
                                )
                            if "relocation" in v:
                                require(
                                    v["input"] in inputs, "Dangling relocation input"
                                )
                                require(
                                    set(v["relocation"]["transforms"]) <= transforms,
                                    "Dangling relocation transform",
                                )
                    for f in fs.values():
                        self.check_metadata(f, inputs, transforms)

                    def has_field(reference):
                        pieces = reference.removeprefix("fields.").split(".")

                        def present(scope):
                            for part in pieces:
                                if part not in scope:
                                    return False
                                scope = scope[part].get("fields", {})
                            return True

                        return present(fs)

                    for f in fs.values():
                        for _, v, _ in walk(f):
                            if (
                                isinstance(v, dict)
                                and "from-fields" in v
                                and "input" not in v
                            ):
                                refs = (
                                    v["from-fields"]
                                    if isinstance(v["from-fields"], list)
                                    else [v["from-fields"]]
                                )
                                require(
                                    all(has_field(x) for x in refs),
                                    "Dangling decoded-field reference",
                                )
                    for token in namings[link["naming-ref"]]["tokens"]:
                        if "from-fields" in token:
                            reference = token["from-fields"]
                            root = reference.removeprefix("fields.").split(".")[0]
                            # Naming may consume optional decoded run metadata. Source A explicitly
                            # supplies placeholders for unavailable DP/TP version projections. These
                            # are runtime property paths, not file/region/definition declaration IDs.
                            optional_projection = (
                                root in fs
                                and fs[root]["kind"] == "group"
                                and isinstance(token["missing"], dict)
                                and "text" in token["missing"]
                                and reference
                                == {
                                    "dpcmi-version": "fields.version-info.dp",
                                    "firmware-config-tp-version": "fields.version-info.tp",
                                }.get(token.get("formatter"))
                            )
                            require(
                                has_field(reference) or optional_projection,
                                "Dangling naming field " + reference,
                            )
                    for rid, r in rs.items():
                        if "parent" in r:
                            require(
                                r["parent"] in rs,
                                "Dangling parent region " + r["parent"],
                            )
                            p = rs[r["parent"]]
                            require(
                                r["space"] == p["space"]
                                and int(p["start"], 16)
                                <= int(r["start"], 16)
                                < int(r["end"], 16)
                                <= int(p["end"], 16),
                                "Parent containment failure " + rid,
                            )
                        if (
                            isinstance(lay["size"], str)
                            and r.get("origin", "map") == "map"
                        ):
                            require(
                                int(r["end"], 16) <= int(lay["size"], 16),
                                "Region exceeds layout " + rid,
                            )
                    for bk in lay["banks"]:
                        require(
                            bk["id"] in rs
                            and int(rs[bk["id"]]["start"], 16) == int(bk["start"], 16),
                            "Bank origin differs from region " + bk["id"],
                        )
                self.check_variant_overlap(bid, b["variants"][0]["cases"])
        return checked

    def check_integrity(self, layout, plan, context, file=None, binding=None, link=None):
        if link is None:
            require(all(i.get("kind") != "preserve" for i in layout["integrity"]),
                    context + ": Preservation requires accepted rule/layout/plan proof")
        integrity = layout["integrity"]
        for item in integrity:
            if "run" in item:
                require(item["run"] in self.invocations, "Dangling invocation " + item["run"])
        if plan["kind"] == "standard-merge":
            require(
                all(item.get("kind") != "none" for item in integrity),
                context + ": Standard Merge none lacks built-in evidence",
            )
            require(
                any(
                    (item.get("kind") in {"unknown", "preserve"} and item.get("reason"))
                    or ("run" in item
                        and self.invocations[item["run"]]["kind"] != "vendor-footer")
                    for item in integrity
                ),
                context + ": Standard Merge requires an integrity treatment",
            )
        regions = index(layout["regions"])
        extents = {item["id"]: item["length"] for item in layout.get("extents", [])}
        extents["output"] = layout["size"]
        capacities = {"output-image": layout["size"]}
        runs = []
        for item in integrity:
            if "run" in item:
                runs.append(self.invocations[item["run"]])
        for surface in [plan, *runs]:
            for _, node, _ in walk(surface):
                if isinstance(node, dict) and node.get("kind") == "initialize":
                    length = node["initial"]["length"]
                    if isinstance(length, dict) and "extent" in length:
                        require(length["extent"] in extents, "Dangling extent " + length["extent"])
                        length = extents[length["extent"]]
                    require(
                        node["to"] not in capacities or capacities[node["to"]] == length,
                        context + ": Conflicting address space capacity " + node["to"],
                    )
                    capacities[node["to"]] = length
        for run in runs:
            for write in run.get("may-write", []):
                space = write["space"]
                require(space in capacities, context + ": Undeclared integrity write address space " + space)
                if "region" in write:
                    require(write["region"] in regions, "Dangling region " + write["region"])
                    region = regions[write["region"]]
                    require(region["space"] == space, context + ": Integrity write address space mismatch " + space)
                    start = int(region["start"], 16) + int(write.get("offset", "0x0"), 16)
                    end = start + int(write["length"], 16) if "length" in write else int(region["end"], 16)
                    require(
                        int(region["start"], 16) <= start < end <= int(region["end"], 16),
                        context + ": Integrity write outside region " + write["region"],
                    )
                else:
                    start, end = int(write["start"], 16), int(write["end"], 16)
                capacity = capacities[space]
                require(
                    isinstance(capacity, str),
                    context + ": Unresolved integrity write address space " + space,
                )
                require(
                    0 <= start < end <= int(capacity, 16),
                    context + ": Integrity write outside address space " + space,
                )
        if link is not None:
            integrity_checks.effective_layout(IntegrityCheckerApi, self, file, binding, link)


    @staticmethod
    def check_metadata(f, inputs, transforms):
        fields = f.get("fields", {})
        ids = set(fields)
        spans = {x["id"] for x in f.get("spans", [])}
        series = {x["id"] for x in f.get("series", [])}
        groups = {x["id"] for x in f.get("groups", [])}
        kinds = {"field": ids, "span": spans, "series-ref": series, "group": groups}
        for r in f.get("relations", []):
            require(
                r["field"] in ids and r["other"] in ids, "Dangling metadata relation"
            )
        for s in f.get("semantics", []):
            if "id" in s:
                require(s["id"] in ids, "Dangling semantic field " + s["id"])
            if "span" in s:
                require(s["span"] in spans, "Dangling semantic span")
        for s in f.get("series", []):
            require(
                all(x["field"] in ids for x in s["entries"]), "Dangling series member"
            )
            indices = [x["index"] for x in s["entries"]]
            require(len(indices) == len(set(indices)), "Duplicate series index")
            for c in s.get("cases", []):
                require(
                    set(c["indices"]) <= set(indices), "Dangling active series index"
                )
        for g in f.get("groups", []):
            for m in g["members"]:
                for kind, n in m.items():
                    require(
                        n in (series if kind == "series-ref" else ids),
                        "Dangling group member " + n,
                    )
        for b in f.get("bindings", []):
            require(b["input"] in inputs, "Dangling metadata input " + b["input"])
            if "relocation" in b:
                require(b["relocation"]["group"] in groups, "Dangling relocation group")
                require(
                    len(set(b["relocation"]["transforms"]))
                    == len(b["relocation"]["transforms"]),
                    "Duplicate relocation transform",
                )
            else:
                require(
                    "relocation" not in b["uses"], "Relocation cannot be a read purpose"
                )
                for t in b["targets"]:
                    for kind, n in t.items():
                        require(n in kinds[kind], "Dangling binding target " + n)
        for b in f.get("map-selection", []):
            require(
                b["input"] in inputs and set(b["from-fields"]) <= ids,
                "Dangling map selection binding",
            )

    @staticmethod
    def check_variant_overlap(bid, cases):
        """An exact symbolic conjunction intersection catches ambiguities beyond sampled facts."""

        def disjoint(a, b):
            by = {}
            for w in (a if isinstance(a, list) else [a]) + (
                b if isinstance(b, list) else [b]
            ):
                by.setdefault(w["fact"], []).append(w)

            def cv(v):
                return (
                    tuple(int(x) for x in v.split("."))
                    if isinstance(v, str)
                    and v.count(".") == 2
                    and all(x.isdigit() for x in v.split("."))
                    else v
                )

            for ws in by.values():
                if any(w["kind"] == "absent" for w in ws) and any(
                    w["kind"] != "absent" for w in ws
                ):
                    return True
                eq = [w["equals"] for w in ws if w["kind"] == "equals"]
                if eq:
                    if any(x != eq[0] for x in eq):
                        return True
                    try:
                        if any(
                            "at-least" in w
                            and cv(eq[0]) < cv(w["at-least"])
                            or "at-most" in w
                            and cv(eq[0]) > cv(w["at-most"])
                            or "below" in w
                            and cv(eq[0]) >= cv(w["below"])
                            for w in ws
                        ):
                            return True
                    except TypeError:
                        raise ValueError("Incompatible fact comparison types")
                lo = [cv(w["at-least"]) for w in ws if "at-least" in w]
                hi = [cv(w["at-most"]) for w in ws if "at-most" in w]
                ex = [cv(w["below"]) for w in ws if "below" in w]
                if lo and (hi and max(lo) > min(hi) or ex and max(lo) >= min(ex)):
                    return True
            return False

        for a, b in itertools.combinations(cases, 2):
            require(disjoint(a["when"], b["when"]), bid + ": two variants can match")

    def check_routes(self):
        publications = {row["route-id"]: row for path, document in self.documents.items()
                        if path.startswith("catalog/") for row in document["routes"]}
        policy = read(ROOT / "docs/contracts/canonical-capability-policy-v1.json")[
            "routes"
        ]
        expected = {x["routeId"] for x in policy}
        routes = self.routes["routes"]
        canonical = [x["routeId"] for x in routes if "routeId" in x]
        require(len(canonical) == len(set(canonical)), "Duplicate route id")
        require(
            set(canonical) == expected and len(canonical) == 94,
            "routes.json must cover 94 exact routeId values once",
        )
        expected_ids = set(reference_inventory()["expectedRouteIds"])
        require(
            {x["expected"] for x in routes if "expected" in x} == expected_ids,
            "Expected route IDs changed",
        )
        require(len(routes) == 128, "Coverage matrix row count drift")
        require(
            len({x["id"] for x in routes}) == len(routes),
            "Duplicate new route identity",
        )
        require(
            len({x["id"] for x in self.routes["combinations"]})
            == len(self.routes["combinations"]),
            "Duplicate selectable combination ID",
        )
        by_id = {r["id"]: r for r in routes}
        for c in self.routes["combinations"]:
            require(c["route"] in by_id, "Dangling combination route mapping")
            require(
                c["ic"] == by_id[c["route"]]["ic"], "Combination maps to a different IC"
            )
            binding = next(
                b for b in self.documents[c["file"]]["rules"] if b["id"] == c["binding"]
            )
            require(
                c["ic"] in binding["ic-refs"], "Combination outside declared IC scope"
            )
            require(
                binding["rule"] == c["rule"]
                and any(
                    link["layout"] == c["layout"] and link["plan"] == c["plan"]
                    for link in binding["plan-bindings"]
                ),
                "Combination does not identify a selectable rule/layout plan",
            )
        for row in routes:
            require(
                row["selections"] or not row["status"].startswith("written"),
                "Written route has no selection " + row["id"],
            )
            for selection in row["selections"]:
                binding = next(
                    b
                    for b in self.documents[selection["file"]]["rules"]
                    if b["id"] == selection["binding"]
                )
                require(
                    row["ic"] in binding["ic-refs"],
                    "Route selected a binding of another IC",
                )
                layout, plan, _, facts, identity = self.select(
                    selection["file"], selection["binding"], selection["facts"]
                )
                if "routeId" in row:
                    route_checks.static_trace.check_membership(
                        publications[row["routeId"]], layout, plan, facts, matches)
                require(
                    identity
                    == (selection["layout"], selection["rule"], selection["plan"]),
                    "Route selection identity drift " + row["id"],
                )
        return len(canonical), len(expected_ids)


def resolve_view_contracts(rules):
    """Resolve and validate the IC-owned view contracts for all offline consumers."""
    contracts = {}
    for rid, rule in rules.items():
        resolved = {}
        declarations = index(rule.get("contracts", []))
        for cid, declared in declarations.items():
            parent = declared.get("extends")
            if parent is not None:
                require(parent in resolved and "extends" not in declarations[parent],
                        "Dangling or nested contract default " + str(parent))
                declared = {**resolved[parent], **declared}
            require(all(k in declared for k in ("inputs", "bindings", "groups", "access", "views")),
                    "Missing contract declarations " + cid)
            inputs = {item["slot-id"]: item for item in declared["inputs"]}
            require(len(inputs) == len(declared["inputs"]), "Duplicate contract input " + cid)
            spaces = [item["space"] for item in declared["bindings"]]
            require(len(spaces) == len(set(spaces)), "Duplicate contract space " + cid)
            for item in inputs.values():
                extensions = item["accepted-extensions"]
                require(extensions and len(extensions) == len(set(extensions)) and
                        all(re.fullmatch(r"\.[A-Za-z0-9]+", extension) for extension in extensions),
                        "Invalid accepted extension " + cid)
            for item in declared["bindings"]:
                require(item["input"] in inputs, "Dangling contract input " + item["input"])
            bound_inputs = {item["input"] for item in declared["bindings"]}
            for input_id in inputs:
                require(input_id in bound_inputs, "Unbound contract input " + cid + ":" + input_id)
            for group in declared["groups"]:
                require(set(group["inputs"]) <= set(inputs) and
                        set(group["applicable"]) <= set(group["inputs"]),
                        "Dangling contract group " + group["id"])
            index(declared["groups"])
            index(declared["views"])
            regions = [item["region"] for item in declared["access"]]
            require(len(regions) == len(set(regions)), "Duplicate access declaration " + cid)
            resolved[cid] = declared
        require(rule.get("default-contract") is None or rule["default-contract"] in resolved,
                "Dangling default contract " + rid)
        contracts[rid] = resolved
    return contracts


def view_contract_checks(tree):
    """Check declaration references; firmware policy remains with Profiles/Domain."""
    contracts = resolve_view_contracts(tree.rules)
    for file, doc in tree.documents.items():
        if not file.startswith("ic/"):
            continue
        physical = index(doc.get("physical-maps", []))
        views = index(doc.get("read-views", []))
        for view_id, view in views.items():
            require(view["access"] == "read-only" and set(view["members"]) <= set(doc["ic"]),
                    "Invalid read-only view " + view_id)
            if view["metadata"] != "none":
                ids = [item["binding-id"] for item in view["metadata"]]
                require(ids and len(ids) == len(set(ids)), "Duplicate read metadata " + view_id)
        for layout in doc["layouts"]:
            require(layout.get("read-view") is None or layout["read-view"] in views,
                    "Unknown read view " + layout.get("read-view", ""))
            require(layout.get("physical-map") is None or layout["physical-map"] in physical,
                    "Unknown physical map " + layout.get("physical-map", ""))
        for binding in doc["rules"]:
            rule = tree.rules[binding["rule"]]
            cid = binding.get("contract", rule.get("default-contract"))
            if cid is None:
                continue
            require(cid in contracts[binding["rule"]], "Unknown contract " + cid)
            contract = contracts[binding["rule"]][cid]
            for link in binding["plan-bindings"]:
                layout = tree.layout(file, link["layout"])
                regions = index(version_checks.expand_regions(physical[layout["physical-map"]], layout, doc, tree.defs)["regions"] if "physical-map" in layout
                                else layout.get("regions", []))
                for access in contract["access"]:
                    require(access["region"] in regions, "Unknown access region " + access["region"])
                    children = access.get("allowed-regions", [])
                    require(access["reason"].strip() and
                            ((access["access"] == "parts" and children) or
                             (access["access"] != "parts" and not children)),
                            "Invalid access reason or subregions " + cid)
                    require(all(child in regions and regions[child].get("parent") == access["region"]
                                for child in children), "Unknown allowed subregion " + cid)
                for view in contract["views"]:
                    require("region" not in view or view["region"] in regions,
                            "Unknown view region " + view["id"])
                    region = regions.get(view.get("region"))
                    if region and region.get("origin") == "operation" and region["space"] == view["space"]:
                        source = index(layout["inputs"]).get(view["space"])
                        if source:
                            _, start, end = reference_range(view, regions, view["id"])
                            limit = min(source.get("sizes") or [source["min-length"]], key=lambda s: int(s, 16))
                            require(start < end <= int(limit, 16), "Source view exceeds input " + view["id"])


def differences(a, b, path="$"):
    if type(a) is not type(b):
        return [{"path": path, "a": a, "c": b}]
    if isinstance(a, dict):
        out = []
        for k in sorted(set(a) | set(b)):
            if k not in a:
                out.append({"path": path + "." + k, "a": "<missing>", "c": b[k]})
            elif k not in b:
                out.append({"path": path + "." + k, "a": a[k], "c": "<missing>"})
            else:
                out.extend(differences(a[k], b[k], path + "." + k))
        return out
    if isinstance(a, list):
        out = []
        for i in range(max(len(a), len(b))):
            if i >= len(a):
                out.append({"path": f"{path}[{i}]", "a": "<missing>", "c": b[i]})
            elif i >= len(b):
                out.append({"path": f"{path}[{i}]", "a": a[i], "c": "<missing>"})
            else:
                out.extend(differences(a[i], b[i], f"{path}[{i}]"))
        return out
    return [] if a == b else [{"path": path, "a": a, "c": b}]


def general_merge_checks(tree):
    policy = read(ROOT / "docs/contracts/canonical-capability-policy-v1.json")["routes"]
    recipes = {
        r["routeId"]: r
        for r in read(ROOT / "docs/references/g0-output-baseline/recipes.json")[
            "recipes"
        ]
    }
    checked = 0
    for route in policy:
        if route["workflowId"] != "general-merge":
            continue
        file = tree.ics[route["icId"]]
        recipe = recipes[route["routeId"]]
        facts = {"ic-count": 1, "setting.requested-output-length": hx(recipe["size"])}
        profile = read(
            ROOT / reference_inventory()["generalMergeProfiles"][route["icId"]]
        )
        layout, _, _, _, _ = tree.select(file, "general-merge", facts)
        stages = profile["processorStages"]
        for item in layout["integrity"]:
            if "run" not in item:
                continue
            run = tree.invocations[item["run"]]
            require(
                any(
                    item["id"] == stage["processorStageId"]
                    and run.get("invocation") == stage["invocationProfileId"]
                    for stage in stages
                ),
                "Integrity run absent from built-in processor stages: " + route["routeId"],
            )
        result, _ = tree.resolve(file, "general-merge", facts)
        source_bound = profile["inputSlots"][0]["acceptance"]["lengthRule"]
        lengths = [
            item for item in result["settings"] if item["id"] == "requested-output-length"
        ]
        require(len(lengths) == 1, "General Merge declares one output length setting")
        setting = lengths[0]
        require(
            (int(setting["min-length"], 16), int(setting["max-length"], 16))
            == (source_bound["minimumBytes"], source_bound["maximumBytes"]),
            "General Merge setting bounds differ from the source in-memory length contract",
        )
        require(
            result["naming"]["template"].replace("{ic}", route["icId"].lower())
            == profile["output"]["fileNameTemplate"],
            "General Merge filename differs from the source profile",
        )
        require(
            result["user-mappings"][0]["root"] == "output-image"
            and result["user-mappings"][0]["overlap"] == "reject",
            "General Merge must preserve the logical output space and reject overlap",
        )
        require(
            int(result["initial"]["length"], 16) == recipe["size"]
            and int(result["initial"]["fill"], 16) == recipe["fill"],
            "General Merge baseline output extent/fill changed",
        )
        require(
            recipe["size"]
            > max(x["targetStart"] + x["length"] for x in recipe["bindings"]),
            "Baseline no longer exercises extent independent of mapping ends",
        )
        for length in ["0x0", "0x80000000", "4", "0x+4", "0x4 "]:
            try:
                tree.resolve(
                    file,
                    "general-merge",
                    {"ic-count": 1, "setting.requested-output-length": length},
                )
            except ValueError as error:
                expected = (
                    "Output length outside source bounds"
                    if length in {"0x0", "0x80000000"}
                    else "Output length must be a hexadecimal byte length"
                )
                require(str(error) == expected, "Unexpected output length rejection: " + str(error))
            else:
                raise ValueError(
                    "Invalid General Merge output length accepted " + length
                )
        checked += 1
    require(checked == 10, "Expected ten canonical General Merge recipes")
    pending = [
        r
        for r in tree.routes["routes"]
        if r["workflow"].lower().replace(" ", "-").startswith("general-merge")
    ]
    require(
        len(pending) == checked and all(r["status"] == "written" for r in pending),
        "General Merge approval status drift",
    )
    return checked


@functools.lru_cache(maxsize=1)
def dynamic_registrations():
    return [registration for bundle in read(ROOT / "profiles/built-in/package-trust-index.json")["bundles"]
            for registration in bundle.get("runtimeRegistrations", [])]


@functools.lru_cache(maxsize=1)
def builtin_documents():
    documents = [read_contract(path.read_text(encoding="utf-8-sig"))
                 for path in sorted((ROOT / "profiles/built-in").rglob("*.json"))]
    for document in documents:
        if "imageMaps" in document:
            check_family_evidence(document)
    return documents


def layout_uses(tree, file, layout):
    """Collect consumers without counting declarations as their own uses."""
    document = tree.documents[file]
    surfaces = [layout.get(k, []) for k in ("fields", "checks", "integrity", "bank-processing", "recompute")]
    for binding in document["rules"]:
        for link in binding["plan-bindings"]:
            if link["layout"] == layout["id"]:
                rule = tree.rules[binding["rule"]]
                surfaces += [next(p for p in rule["plans"] if p["id"] == link["plan"]), rule["naming"], binding["variants"]]
    for field in layout.get("fields", []):
        surfaces.append(tree.located(field))
    pending = list(surfaces)
    visited = set()
    while pending:
        surface = pending.pop()
        yield surface
        for _, value, name in walk(surface):
            if name in {"run", "finalize"} and isinstance(value, str) and value in tree.invocations and value not in visited:
                visited.add(value)
                pending.append(tree.invocations[value])


def declaration_usage_checks(tree):
    selected = set()
    selected_records = set()
    record_uses = {}
    count = 0
    for file, document in tree.documents.items():
        if not file.startswith("ic/"):
            continue
        fixed_sizes = {int(l["size"], 16) for l in document["layouts"] if isinstance(l["size"], str)}
        require(fixed_sizes == {int(s, 16) for s in document["sizes"]}, "IC sizes differ from fixed layout sizes: " + file)
        for raw in document["layouts"]:
            layout = tree.layout(file, raw["id"])
            context = file + ":" + raw["id"]
            origins = {(group, r["id"]): (file, raw["id"], group, r["id"]) for group in ("inputs", "extents", "regions") for r in raw.get(group, [])}
            for entry in raw.get("include", []):
                if any(entry.get(refs) for refs in GROUP_REFS.values()):
                    selected.add((entry["file"], entry.get("fact-set")))
                for group, refs in GROUP_REFS.items():
                    selected_records.update((entry["file"], entry.get("fact-set"), group, name) for name in entry.get(refs, []))
                    origins.update({(group, name): (entry["file"], entry.get("fact-set"), group, name) for name in entry.get(refs, [])})
            consumers = [node for surface in layout_uses(tree, file, layout) for _, node, _ in walk(surface)]
            strings = {node for node in consumers if isinstance(node, str)}
            for group in ("inputs", "extents", "regions"):
                for item in layout.get(group, []):
                    name = item["id"]
                    if group == "regions" and not name.startswith("slice-"):
                        continue
                    if group == "inputs":
                        used = any(s == name or s.startswith(name + ".") for s in strings)
                    elif group == "extents":
                        used = any(isinstance(n, dict) and n.get("extent") == name for n in consumers)
                    else:
                        used = name in strings
                    origin = origins.get((group, name), (file, raw["id"], group, name))
                    # A shared declaration is live only through one of its selecting
                    # layouts, not an unrelated declaration with the same public ID.
                    record_uses[origin] = record_uses.get(origin, False) or used
            count += 1
    for (file, scope, group, name), used in record_uses.items():
        label = {"inputs": "input", "extents": "extent", "regions": "private slice"}[group]
        require(used, "Unused " + label + ": " + file + ":" + str(scope) + ":" + name)
    for file, part in tree.parts.items():
        for facts in part.get("fact-sets", []):
            require((file, facts["id"]) in selected, "Unused fact set: " + file + ":" + facts["id"])
        for facts in [part, *part.get("fact-sets", [])]:
            fact_set = facts.get("id")
            for group, label in [("inputs", "input"), ("extents", "extent"), ("regions", "private slice")]:
                for record in facts.get(group, []):
                    if group != "regions" or record["id"].startswith("slice-"):
                        require((file, fact_set, group, record["id"]) in selected_records, "Unused " + label + ": " + file + ":" + record["id"])
    return count


def builtin_regions(profile, layout):
    """Read map coordinates from the existing family rather than the IC projection."""
    families = [d for d in builtin_documents() if isinstance(d, dict) and d.get("familyId") == profile["mapBinding"]["familyId"] and d.get("familyVersion") == profile["mapBinding"]["familyVersion"]]
    require(len(families) == 1, "Missing/ambiguous built-in family: " + profile["profileId"])
    family = families[0]
    maps = [m for m in family["imageMaps"] if m["mapId"] in profile["mapBinding"]["mapIds"] and m["applicability"]["capacityBytes"] == int(layout["size"], 16)]
    require(maps, "No built-in map for layout capacity: " + layout["id"])
    # Same-capacity maps must agree on every region consumed by these contracts.
    results = []
    for image in maps:
        aliases = {a["targetRegionSetId"]: a["sourceRegionSetId"] for a in family.get("factAliases", []) if a["factKind"] == "region-set" and a["targetMapId"] == image["mapId"]}
        sets = {aliases.get(name, name) for name in image["regionSetIds"]}
        results.append({name: bounds for s in family["regionSets"] if s["regionSetId"] in sets for name, bounds in profile_checks.builtin_region_set(s).items()})
    return results


def builtin_instances(profile, layout):
    """Read region instance bases of each map that has the layout capacity."""
    family = next(d for d in builtin_documents() if isinstance(d, dict) and d.get("familyId") == profile["mapBinding"]["familyId"] and d.get("familyVersion") == profile["mapBinding"]["familyVersion"])
    results = []
    for image in family["imageMaps"]:
        if image["mapId"] in profile["mapBinding"]["mapIds"] and image["applicability"]["capacityBytes"] == int(layout["size"], 16):
            # An aliased set takes its instances from the source region set.
            aliases = {a["targetRegionSetId"]: a["sourceRegionSetId"] for a in family.get("factAliases", []) if a["factKind"] == "region-set" and a["targetMapId"] == image["mapId"]}
            sets = {aliases.get(name, name) for name in image["regionSetIds"]}
            results.append({i["instanceId"]: i["baseOffset"] for s in family["regionSets"] if s["regionSetId"] in sets for i in s.get("regionInstances", [])})
    return results


def check_stage_contract(tree, profile, layout, document, file, stage_ids=None):
    if isinstance(layout["size"], str):
        for regions in builtin_regions(profile, layout):
            views = {v["viewId"]: v for v in profile["views"]}
            layout_regions = {r["id"]: r for r in layout["regions"]}
            inputs = {i["id"]: i for i in layout["inputs"]}
            for slot in profile["inputSlots"]:
                if stage_ids is None and slot["acceptance"]["lengthRule"]["kind"] == "exact-resolved-map-capacity":
                    slot_id = "reference-base" if slot["slotId"] == "reference" else slot["slotId"]
                    require(slot_id in inputs, "Missing built-in exact-capacity input: " + slot_id)
                    # An absent sizes list is not an exact-length declaration;
                    # DP source envelopes remain owned by the host policy.
                    if "sizes" in inputs[slot_id]:
                        require(inputs[slot_id]["sizes"] == [layout["size"]], "Input sizes differ from built-in exact capacity: " + file + ":" + layout["id"] + ":" + slot["slotId"])
            for stage in profile["processorStages"]:
                if stage_ids is not None and stage["processorStageId"] not in stage_ids:
                    continue
                item = next(i for i in layout["integrity"] if i["id"] == stage["processorStageId"])
                run = tree.invocations[item["run"]]
                context = file + ":" + layout["id"] + ":" + item["id"]
                # The IC files have no declaration for staged sources, so a built-in stage must not need one.
                require(not stage["stagedSourceBindings"], "Built-in staged sources have no IC file declaration: " + context)
                for field, view_ids in [("may-read", stage["allowedReadViewIds"]), ("may-write", stage["allowedWriteViewIds"])]:
                    expected_ranges = [builtin_view_range(views[v], regions) for v in view_ids]
                    policy = invocation_policy(run)
                    if field == "may-write" and policy is not None and any(b["id"].startswith("diff-write-") for cmd in run["commands"] for b in cmd["blocks"]):
                        # Built-in cascade views are static envelopes. The host narrows
                        # DiffDLM writes to active payloads by IC Count, excluding NF tails
                        # and inactive records; placed-write owns Backup independently.
                        low = policy["targetBase"]
                        high = policy["firmwareConfigBackupAuthority"]["start"] + policy["firmwareConfigBackupAuthority"]["length"]
                        expected_ranges = [r for r in expected_ranges if r[2] <= low or r[1] >= high]
                        count = invocation_ic_count(document, layout["id"], policy)
                        expected_ranges += [("output-image", b["targetStart"], b["targetStart"] + b["targetLength"]) for b in expanded_diff_blocks(policy, count)]
                    actual_ranges = [reference_range(r, layout_regions, context) for r in run[field]]
                    require(sorted(actual_ranges) == sorted(expected_ranges), "Processor " + field + " ranges differ from built-in profile: " + context + "; expected=" + repr(sorted(expected_ranges)) + "; actual=" + repr(sorted(actual_ranges)))



class IntegrityCheckerApi:
    reference_inventory = staticmethod(reference_inventory)
    check_bank_instances = staticmethod(check_bank_instances)
    builtin_documents = staticmethod(builtin_documents)
    builtin_regions = staticmethod(builtin_regions)
    builtin_view_range = staticmethod(builtin_view_range)
    check_stage_contract = staticmethod(check_stage_contract)

def registered_profile_ics():
    index = read(ROOT / "profiles/built-in/package-trust-index.json")
    registered = {}
    for bundle in index["bundles"]:
        for item in bundle["runtimeRegistrations"]:
            registered.setdefault(item["profileId"], set()).add(item["icId"])
    return registered


def registered_profile_checks(tree):
    profile_checks.registered_profile_checks(tree, builtin_documents(), registered_profile_ics())


def processor_stage_checks(tree):
    registered_profile_checks(tree)
    profiles = {}
    for profile in builtin_documents():
        if not isinstance(profile, dict) or "profileId" not in profile:
            continue
        identity = profile["profileId"]
        require(identity not in profiles, "Duplicate built-in profileId " + identity)
        profiles[identity] = profile
    require(profiles, "No built-in profiles available for stage comparison")
    checked = 0
    pairs = 0
    not_compared = []
    compared_invocations = set()
    compared_stages = set()
    for file, document in tree.documents.items():
        if not file.startswith("ic/"):
            continue
        for binding in document["rules"]:
            identity = binding["id"].split("@", 1)[0]
            if identity not in profiles:
                not_compared.append(file + ":" + binding["id"])
                continue
            expected = {
                (stage["processorStageId"], stage["kind"], stage.get("invocationProfileId"))
                for stage in profiles[identity]["processorStages"]
            }
            for link in binding["plan-bindings"]:
                layout = tree.layout(file, link["layout"])
                actual = set()
                for item in layout["integrity"]:
                    if "run" not in item:
                        continue
                    require(item["run"] in tree.invocations, "Dangling invocation " + item["run"])
                    run = tree.invocations[item["run"]]
                    # Optional vendor footers are resolved by the footer contract,
                    # independently of the profile's processorStages collection.
                    if run["kind"] != "vendor-footer":
                        actual.add((item["id"], run["kind"], run.get("invocation")))
                require(
                    actual == expected,
                    "Integrity runs differ from built-in processor stages: "
                    + file + ":" + binding["id"] + ":" + link["layout"]
                    + "; extra=" + repr(sorted(actual - expected))
                    + "; missing=" + repr(sorted(expected - actual)),
                )
                profile = profiles[identity]
                check_stage_contract(tree, profile, layout, document, file)
                context = file + ":" + layout["id"]
                if isinstance(layout["size"], str):
                    profile_checks.check_builtin_bank_instances(
                        layout, builtin_instances(profile, layout), context,
                    )
                plan = next(p for p in tree.rules[binding["rule"]]["plans"] if p["id"] == link["plan"])
                require(
                    plan["kind"] == profile["experience"]["experienceId"],
                    "Plan kind differs from built-in experience: " + context + ":" + plan["id"],
                )
                if plan["kind"] == "general-replace":
                    profile_checks.check_general_access(
                        tree, binding, link, plan, layout, profile, context,
                        builtin_regions(profile, layout),
                    )
                if plan["kind"] == "ctrlram-replace":
                    profile_checks.check_ctrlram_access(
                        plan, layout, profile, context, builtin_regions(profile, layout),
                    )
                pairs += 1
            checked += 1
    # Local/General/bank bindings may reuse a stage without a same-ID profile.
    # Their stage ID, invocation owner and capacity must still match a built-in contract.
    for file, document in tree.documents.items():
        if not file.startswith("ic/"):
            continue
        for raw in document["layouts"]:
            layout = tree.layout(file, raw["id"])
            if not isinstance(layout["size"], str):
                continue
            for item in layout["integrity"]:
                if "run" not in item:
                    continue
                run = tree.invocations[item["run"]]
                candidates = [p for p in profiles.values() if any(s["processorStageId"] == item["id"] and s.get("invocationProfileId") == run.get("invocation") for s in p["processorStages"])]
                if not candidates:
                    continue
                failures = []
                for profile in candidates:
                    try:
                        check_stage_contract(tree, profile, layout, document, file, {item["id"]})
                    except (ValueError, KeyError) as error:
                        failures.append(str(error))
                    else:
                        break
                else:
                    context = file + ":" + layout["id"] + ":" + item["id"]
                    staged_refusal = "Built-in staged sources have no IC file declaration: " + context
                    if all(failure == staged_refusal for failure in failures):
                        raise ValueError(staged_refusal)
                    raise ValueError("Processor reused stage ranges differ from built-in profile: " + context + "; " + "; ".join(failures))
                compared_invocations.add(item["run"])
                compared_stages.add(item["id"])
    return checked, pairs, not_compared, len(compared_invocations), len(compared_stages)


@functools.lru_cache(maxsize=1)
def postbuild_catalog():
    return read(ROOT / "profiles/built-in/ctrlram-postbuild-v2/catalog.json")


def invocation_policy(run):
    catalog = postbuild_catalog()
    profile = next((p for p in catalog["profiles"] if p["processorId"] == run.get("invocation")), {})
    return next((p for p in catalog["diffDlmPolicies"] if p["policyId"] == profile.get("diffDlmPolicyId")), None)


def invocation_ic_count(document, layout_id, policy):
    counts = set()
    for binding in document["rules"]:
        for variant in binding["variants"]:
            for case in variant["cases"]:
                if case["use"] != layout_id:
                    continue
                conditions = case["when"] if isinstance(case["when"], list) else [case["when"]]
                counts.update(w["equals"] for w in conditions if w.get("fact") == "ic-count" and w["kind"] == "equals" and isinstance(w["equals"], int))
    if not counts and policy["minimumIcCount"] == policy["maximumIcCount"]:
        counts.add(policy["minimumIcCount"])
    require(len(counts) == 1, "Catalog expansion needs one declared IC Count: " + layout_id)
    count = next(iter(counts))
    require(policy["minimumIcCount"] <= count <= policy["maximumIcCount"], "Catalog IC Count out of bounds: " + layout_id)
    return count


def expanded_diff_blocks(policy, count):
    return [{
        "blockId": "diff-write-" + str(i),
        "sourceOffset": i * policy["sourceRecordStride"] + policy["writableRange"]["start"],
        "targetStart": policy["targetBase"] + i * policy["targetRecordStride"] + policy["writableRange"]["start"],
        "targetLength": policy["writableRange"]["length"],
        "stagedArtifactId": policy["stagedArtifactId"],
    } for i in range(count + policy["activeRecordCountOffset"])]


def catalog_invocations(tree):
    profiles = {p["processorId"]: p for p in postbuild_catalog()["profiles"]}
    ab = read(AB_INVOCATIONS_PATH)["invocations"]
    expected = {}
    for identity, run in tree.invocations.items():
        if run["kind"] == "vendor-footer":
            continue
        owner = run.get("invocation")
        if owner in ab:
            commands = run.get("commands", [])
            require(len(commands) == 1 and commands[0] == {"id": owner, "blocks": [], **ab[owner]}, "AB invocation differs from catalog: " + identity)
            continue
        require(owner in profiles, "Unknown invocation catalog owner: " + identity)
        profile = profiles[owner]
        sequences = [v for k, v in profile.items() if k.endswith("Commands")]
        actual = [c["id"] for c in run.get("commands", [])]
        matches = [s for s in sequences if [c["commandId"] for c in s] == actual]
        require(matches, "Catalog invocation command list differs: " + identity + "; actual=" + repr(actual))
        expected[identity] = matches[0]
        for actual_command, command in zip(run["commands"], matches[0]):
            require((actual_command["family"], actual_command["mode"], actual_command.get("crc")) == (command["family"], command["modeArgument"], command.get("crcArgument")), "Catalog invocation mode/CRC differs: " + identity + ":" + command["commandId"])
    return expected


def catalog_geometry_checks(tree, expected_invocations):
    checked = set()
    for file, document in tree.documents.items():
        if not file.startswith("ic/"):
            continue
        for raw in document["layouts"]:
            layout = tree.layout(file, raw["id"])
            regions = {r["id"]: r for r in layout["regions"]}
            for item in layout["integrity"]:
                identity = item.get("run")
                if identity not in expected_invocations:
                    continue
                run = tree.invocations[identity]
                policy = invocation_policy(run)
                cascade = any(c["commandId"] == p["commandId"] for c in expected_invocations[identity] for profile in postbuild_catalog()["profiles"] for p in profile["cascadeCommands"])
                count = invocation_ic_count(document, raw["id"], policy) if policy and cascade else None
                require("placed-write" not in run or count is not None, "Placed-write requires a cascade policy: " + identity)
                for command, expected in zip(run["commands"], expected_invocations[identity]):
                    context = file + ":" + raw["id"] + ":" + command["id"]
                    blocks = []
                    for block in expected["blocks"]:
                        blocks += expanded_diff_blocks(policy, count) if count is not None and block.get("stagedArtifactId") == policy["stagedArtifactId"] else [block]
                    require([b["id"] for b in command["blocks"]] == [b["blockId"] for b in blocks], "Catalog block order differs: " + context)
                    for actual, authority in zip(command["blocks"], blocks):
                        context_block = context + ":" + actual["id"]
                        require(all(set(actual[side]) == {"space", "region"} for side in ("from", "to")), "Catalog block reference must name a complete region: " + context_block)
                        source_space = authority.get("stagedArtifactId", "output-image")
                        expected_source = (source_space, authority["sourceOffset"], authority["sourceOffset"] + authority["targetLength"])
                        expected_target = ("output-image", authority["targetStart"], authority["targetStart"] + authority["targetLength"])
                        require(actual["kind"] == "copy" and actual["overlap"] == "replace-existing" and reference_range(actual["from"], regions, context_block) == expected_source and reference_range(actual["to"], regions, context_block) == expected_target, "Catalog block geometry differs: " + context_block)
                if count is not None:
                    placement = run.get("placed-write", {})
                    authority = policy["firmwareConfigBackupAuthority"]
                    within = reference_range(placement["within"], regions, identity) if "within" in placement else None
                    expected_starts = []
                    for ic_count in range(policy["minimumIcCount"], policy["maximumIcCount"] + 1):
                        end = policy["targetBase"] + (ic_count + policy["activeRecordCountOffset"]) * policy["targetRecordStride"]
                        alignment = policy["firmwareConfigBackupAlignment"]
                        start = policy.get("fixedFirmwareConfigBackupStart", (end + alignment - 1) // alignment * alignment)
                        expected_starts.append((ic_count, ("output-image", start, start + policy["firmwareConfigBackupLength"])))
                    starts = [(x["ic-count"], reference_range(x["at"], regions, identity)) for x in placement.get("expected-start", [])]
                    active_end = policy["targetBase"] + (count + policy["activeRecordCountOffset"]) * policy["targetRecordStride"]
                    authority_start = policy.get("fixedFirmwareConfigBackupStart", max(active_end, authority["start"]))
                    require(starts == expected_starts and within == ("output-image", authority_start, authority["start"] + authority["length"]) and int(placement.get("length", "0x0"), 16) == policy["firmwareConfigBackupLength"], "Placed-write differs from catalog policy: " + identity)
                checked.add(identity)
    require(checked == set(expected_invocations), "Catalog invocation has no consuming layout")


def cascade_command_checks(tree):
    """Compare cascade NF membership/geometry and block order with the catalog."""
    catalog = postbuild_catalog()
    expected_invocations = catalog_invocations(tree)
    commands = {}
    diff_commands = set()
    for profile in catalog["profiles"]:
        for command in profile["cascadeCommands"]:
            identity = command["commandId"]
            require(identity not in commands, "Duplicate catalog cascade command " + identity)
            commands[identity] = command
            if profile.get("diffDlmPolicyId"):
                diff_commands.add(identity)

    checked = set()
    nf_count = 0
    for invocation, run in tree.invocations.items():
        for command in run.get("commands", []):
            identity = command["id"]
            if identity not in commands:
                require("-cascade-" not in identity, "Unknown catalog cascade command " + identity)
                continue
            context = invocation + ":" + identity
            expected = commands[identity]["blocks"]
            expected_nf = [b["blockId"] for b in expected if b.get("stagedArtifactId") == "postbuild-nf-ctrlram"]
            actual_nf = [b["id"] for b in command["blocks"] if b["from"]["space"] == "postbuild-nf-ctrlram"]
            require(
                actual_nf == expected_nf,
                "Cascade NF blocks differ from catalog: " + context
                + "; expected=" + repr(expected_nf) + "; actual=" + repr(actual_nf),
            )
            actual_order = []
            diff_ids = []
            for block in command["blocks"]:
                block_id = block["id"]
                # DiffDLM records expand the catalog's single maximum-envelope
                # template in place. No other ID or order difference is ignored.
                if identity in diff_commands and re.fullmatch(r"diff-write-\d+", block_id):
                    diff_ids.append(block_id)
                    if not actual_order or actual_order[-1] != "diff":
                        actual_order.append("diff")
                else:
                    actual_order.append(block_id)
            require(
                diff_ids == ["diff-write-" + str(i) for i in range(len(diff_ids))],
                "Cascade DiffDLM record order differs from catalog expansion: " + context,
            )
            require(
                actual_order == [b["blockId"] for b in expected],
                "Cascade block order differs from catalog: " + context,
            )
            checked.add((invocation, identity))
            nf_count += len(actual_nf)
    require(
        {identity for _, identity in checked} == set(commands),
        "Catalog cascade commands missing from IC invocations",
    )

    layouts = 0
    for file, document in tree.documents.items():
        if not file.startswith("ic/"):
            continue
        for raw in document["layouts"]:
            layout = tree.layout(file, raw["id"])
            regions = {region["id"]: region for region in layout["regions"]}
            used = False
            for item in layout["integrity"]:
                for command in tree.invocations.get(item.get("run"), {}).get("commands", []):
                    if command["id"] not in commands:
                        continue
                    used = True
                    expected = {b["blockId"]: b for b in commands[command["id"]]["blocks"]}
                    for block in command["blocks"]:
                        if block["from"]["space"] != "postbuild-nf-ctrlram":
                            continue
                        context = file + ":" + raw["id"] + ":" + command["id"] + ":" + block["id"]
                        source = regions.get(block["from"]["region"])
                        target = regions.get(block["to"]["region"])
                        require(source is not None and target is not None, "Cascade NF region missing: " + context)
                        authority = expected[block["id"]]
                        require(
                            source["space"] == authority["stagedArtifactId"]
                            and int(source["start"], 16) == authority["sourceOffset"]
                            and int(source["end"], 16) == authority["sourceOffset"] + authority["targetLength"]
                            and block["to"]["space"] == "output-image"
                            and int(target["start"], 16) == authority["targetStart"]
                            and int(target["end"], 16) == authority["targetStart"] + authority["targetLength"],
                            "Cascade NF geometry differs from catalog: " + context,
                        )
            layouts += used
    catalog_geometry_checks(tree, expected_invocations)
    return len(commands), len(checked), nf_count, layouts


def rejection_cases(tree):
    rejected = []

    def reject(name, mutate, check, message):
        sample = copy.deepcopy(tree)
        sample.layout_cache = {}
        mutate(sample)
        try:
            check(sample)
        except ValueError as error:
            require(message in str(error), "Unexpected negative rejection for " + name + ": " + str(error))
            rejected.append(name)
        else:
            raise ValueError("Negative case accepted: " + name)

    def missing_integrity(t):
        layout = t.layout("ic/nt51951.yaml", "nt51951-standard-merge-256k")
        layout["integrity"] = [x for x in layout["integrity"] if x["id"] != "header-crc"]

    reject(
        "Standard Merge missing integrity treatment", missing_integrity,
        lambda t: t.validate_links(), "Standard Merge requires an integrity treatment",
    )

    def outside_workspace(t):
        layout = t.layout("ic/nt51950.yaml", "nt51950-ab-merge-512k-ab-merge-banks")
        run = next(x["run"] for x in layout["integrity"] if x["id"] == "nt51950-ab-combiner")
        region = t.invocations[run]["may-write"][0]["region"]
        next(x for x in layout["regions"] if x["id"] == region)["end"] = "0x80001"

    reject(
        "integrity write outside workspace", outside_workspace,
        lambda t: t.validate_links(), "Integrity write outside address space ab-combiner-work",
    )

    def missing_nf(t):
        command = next(
            command for run in t.invocations.values() for command in run.get("commands", [])
            if command["id"] == "nt51929-cascade-merge-crc"
        )
        command["blocks"] = [block for block in command["blocks"] if block["id"] != "nf"]

    def extra_nf(t):
        command = next(
            command for run in t.invocations.values() for command in run.get("commands", [])
            if command["id"] == "nt51929-cascade-header-crc"
        )
        command["blocks"].append({
            "id": "unexpected-nf", "kind": "copy", "overlap": "replace-existing",
            "from": {"space": "postbuild-nf-ctrlram", "region": "postbuild-nf-ctrlram-bytes"},
            "to": {"space": "output-image", "region": "nf-ctrlram"},
        })

    reject("cascade missing NF block", missing_nf, cascade_command_checks, "Cascade NF blocks differ from catalog")
    reject("cascade extra NF block", extra_nf, cascade_command_checks, "Cascade NF blocks differ from catalog")

    first = next(
        (file, b, link)
        for file, d in tree.documents.items()
        if file.startswith("ic/")
        for b in d["rules"]
        for link in b["plan-bindings"]
        if tree.rules[b["rule"]]["plans"][0]["pre"]
        and tree.rules[b["rule"]]["plans"][0]["pre"][0]["kind"] == "check-non-uniform"
    )
    file, b, link = first
    rid = b["rule"]
    pid = link["plan"]

    def dangling(t):
        p = next(x for x in t.rules[rid]["plans"] if x["id"] == pid)
        p["pre"][0]["from"]["region"] = "absent-region"

    reject("dangling region id", dangling, lambda t: t.validate_links(), "dangling region absent-region")

    def missing(t):
        # Freeze this resolved layout into the IC and remove one region used by its rule.
        lay = copy.deepcopy(t.layout(file, link["layout"]))
        lay.pop("include", None)
        p = next(x for x in t.rules[rid]["plans"] if x["id"] == pid)
        used = p["pre"][0]["from"]["region"]
        lay["regions"] = [r for r in lay["regions"] if r["id"] != used]
        doc = t.documents[file]
        doc["layouts"] = [lay if x["id"] == lay["id"] else x for x in doc["layouts"]]
        t.layout_cache = {}

    reject("layout missing a rule region", missing, lambda t: t.validate_links(), "dangling region " + next(x for x in tree.rules[rid]["plans"] if x["id"] == pid)["pre"][0]["from"]["region"])

    def ambiguous(t):
        r = next(x for x in t.documents[file]["rules"] if x["id"] == b["id"])
        r["variants"][0]["cases"].append(copy.deepcopy(r["variants"][0]["cases"][0]))

    reject("two variants matching", ambiguous, lambda t: t.validate_links(), "two variants can match")
    reject(
        "duplicate route id",
        lambda t: t.routes["routes"].append(
            copy.deepcopy(next(x for x in t.routes["routes"] if "routeId" in x))
        ),
        lambda t: t.check_routes(),
        "Duplicate route id",
    )
    reject(
        "written route without a selection",
        lambda t: next(
            x for x in t.routes["routes"] if x["status"] == "written" and x["selections"]
        ).update(selections=[]),
        lambda t: t.check_routes(),
        "Written route has no selection ",
    )
    case = next(c for c in tree.cases if c["binding"].find("ctrlram-replace") >= 0)
    expected, _ = tree.resolve(case["file"], case["binding"], case["facts"])
    modified = copy.deepcopy(tree)
    modified.layout_cache = {}
    lay, _, _, _, _ = modified.select(case["file"], case["binding"], case["facts"])
    invocation = next(
        s["run"]
        for s in lay["integrity"]
        if "run" in s and modified.invocations[s["run"]].get("commands")
    )
    modified.invocations[invocation]["commands"][0]["mode"] += "-negative-case"
    actual, _ = modified.resolve(case["file"], case["binding"], case["facts"])
    require(
        differences(expected, actual), "Equivalence accepted a changed command mode"
    )
    rejected.append("equivalence detects changed command mode")
    modified = copy.deepcopy(tree)
    modified.layout_cache = {}
    lay = copy.deepcopy(modified.layout(case["file"], case["layout"]))
    at = next(
        v
        for _, v, _ in walk(lay["fields"])
        if isinstance(v, dict) and {"space", "start", "end"} <= v.keys()
    )
    at["start"] = hx(int(at["start"], 16) + 1)
    modified.layout_cache[(case["file"], case["layout"])] = lay
    actual, _ = modified.resolve(case["file"], case["binding"], case["facts"])
    require(
        differences(expected, actual), "Equivalence accepted a changed field location"
    )
    rejected.append("equivalence detects changed field location")
    sample = next(
        (path, data) for path, data in tree.documents.items() if path.startswith("ic/")
    )
    path, data = sample
    for name, mutate in [
        ("missing schema version", lambda d: d.pop("schema-version")),
        (
            "schema version not first",
            lambda d: d.update({"schema-version": d.pop("schema-version")}),
        ),
        ("boolean schema version", lambda d: d.update({"schema-version": True})),
        (
            "hexadecimal id suffix",
            lambda d: d["layouts"][0].update({"id": "layout-deadbeef"}),
        ),
        (
            "sequence-number id",
            lambda d: d["layouts"][0].update({"id": "layout-12-output"}),
        ),
    ]:
        modified = copy.deepcopy(data)
        mutate(modified)
        try:
            document_policy(path, modified)
        except ValueError as error:
            expected_message = (
                "schema-version: 1 must be the first key"
                if "schema version" in name
                else "nonsemantic id"
            )
            require(expected_message in str(error), "Unexpected document policy rejection: " + str(error))
            rejected.append(name)
        else:
            raise ValueError("Negative document policy case accepted: " + name)
    schema = read(tree.base / "schema/tool.schema.json")
    raw = copy.deepcopy(tree.documents["tools/legacy-combiner.yaml"])
    command = raw["invocations"][0]["commands"][0]
    command["mode"] = "INLINE_PARAMETER_NOT_ALLOWED"
    for engine in ["fallback", "jsonschema"]:
        if engine == "fallback":
            error_type = ValueError
            message = "Hand-written structural schema check failed"
        else:
            try:
                from jsonschema import Draft202012Validator, ValidationError
            except ImportError:
                continue
            error_type = ValidationError
        try:
            if engine == "fallback":
                fallback_schema_check(raw, schema)
            else:
                Draft202012Validator(schema).validate(raw)
        except error_type as error:
            if engine == "jsonschema":
                pending = [error]
                messages = []
                while pending:
                    current = pending.pop()
                    messages.append(current.message)
                    pending.extend(current.context)
                require(
                    "Additional properties are not allowed ('mode' was unexpected)" in messages,
                    "Unexpected inline parameter rejection: " + error.message,
                )
            else:
                require(str(error) == message, "Unexpected inline parameter rejection: " + str(error))
            rejected.append(engine + " rejects inline command parameters")
        else:
            raise ValueError("Inline command parameter accepted: " + engine)

    def duplicate_rule(t):
        name = next(iter(t.rules))
        t.rules["duplicate-rule"] = copy.deepcopy(t.rules[name])

    reject(
        "duplicate resolved rule body",
        duplicate_rule,
        lambda t: t.check_distinct_rules(),
        "Identical resolved rule plans must share one file",
    )
    for name, old, new in [
        ("alias cannot conceal tool version", "1.13.0", "9.99.0"),
        ("alias cannot conceal CRC", "CRC8", "CRC8_CHANGED"),
        ("alias cannot conceal address", "0x40000", "0x40100"),
        (
            "alias cannot conceal naming template",
            "{ic}-general-merge.bin",
            "changed.bin",
        ),
    ]:
        modified = copy.deepcopy(tree.documents)
        modified["tools/legacy-combiner.yaml"].setdefault("aliases", []).append(
            {"previous-id": old, "current-id": new}
        )
        try:
            validate_identity_aliases(modified)
        except ValueError as error:
            require("previous alias is not an immutable source declaration " + old in str(error), "Unexpected alias rejection: " + str(error))
            rejected.append(name)
        else:
            raise ValueError("Nonidentity alias accepted: " + name)
    current, previous = next(iter(tree.source_aliases.items()))
    values = {
        "version": current,
        "crc": current,
        "start": current,
        "end": current,
        "template": current,
        "fill": current,
        "scalar": current,
        "addend": current,
        "text": current,
        "equals": current,
    }
    require(
        restore_identities(values, tree.source_aliases) == values,
        "Identity restoration rewrote a literal value position",
    )
    require(
        restore_identities(
            {"fields": {current: {"from-fields": "fields." + current}}},
            tree.source_aliases,
        )
        == {"fields": {previous: {"from-fields": "fields." + previous}}},
        "Identity restoration lost a typed declaration/reference",
    )
    rejected.append("identity aliases leave literal value positions unchanged")
    modified = copy.deepcopy(tree)
    modified.layout_cache = {}
    modified.tools["legacy-combiner"]["version"] = "9.99.0"
    actual, _ = modified.resolve(case["file"], case["binding"], case["facts"])
    require(
        differences(expected, actual), "Equivalence accepted a changed tool version"
    )
    rejected.append("equivalence detects changed tool version")
    modified = copy.deepcopy(tree)
    modified.layout_cache = {}
    command = next(
        command
        for command in modified.invocations[invocation]["commands"]
        if "crc" in command
    )
    command["crc"] += "-negative-case"
    actual, _ = modified.resolve(case["file"], case["binding"], case["facts"])
    require(differences(expected, actual), "Equivalence accepted a changed CRC token")
    rejected.append("equivalence detects changed CRC token")
    modified = copy.deepcopy(tree)
    modified.layout_cache = {}
    selected = modified.documents[case["file"]]["rules"]
    binding = next(x for x in selected if x["id"] == case["binding"])
    naming_id = next(
        x["naming-ref"]
        for x in binding["plan-bindings"]
        if x["layout"] == case["layout"]
    )
    naming = next(
        x for x in modified.rules[binding["rule"]]["naming"] if x["id"] == naming_id
    )
    naming["template"] += "-negative-case"
    actual, _ = modified.resolve(case["file"], case["binding"], case["facts"])
    require(
        differences(expected, actual), "Equivalence accepted a changed naming template"
    )
    rejected.append("equivalence detects changed naming template")
    version_checks.add_rejections(reject)
    return rejected


@functools.cache
def family_schemas():
    contracts = ROOT / "docs/contracts"
    full = read(contracts / "firmware-family-v1.3-full-image-metadata.schema.json")
    common = read(contracts / "firmware-family-v1.3-common-fw-version.schema.json")
    ab = read(contracts / "firmware-family-v1.2-ab-format.schema.json")
    # Both successor schemas retain wire version 1.1. The IC read revision
    # adds a TP read area with the same addressed-range contract as locators.
    full["$defs"]["applicability"]["properties"]["commonFirmwareVersionFrom"] = (
        common["$defs"]["applicability"]["properties"]["commonFirmwareVersionFrom"])
    full["$defs"]["imageMap"]["properties"]["tpReadArea"] = {"$ref": "#/$defs/addressedRange"}
    return {s["properties"]["schemaVersion"]["const"]: s for s in (full, ab)}


def contains(bounds, start, length):
    return bounds["start"] <= start and start + length <= bounds["start"] + bounds["length"]


def check_projection(name, fields, relations):
    """Widths consumed by the typed metadata readers, in bytes."""
    if name == "firmware-config-general-parameters":
        byte_fields = (
            "tp-firmware-version tp-firmware-version-complement sensor-count-x sensor-count-y "
            "maximum-operable-fingers report-irq-type tp-firmware-subversion observed-ic-count "
            "outermost-ic-master-enable cascade-enable common-firmware-major-version "
            "common-firmware-minor-version common-firmware-additional-version"
        ).split()
        if "event-buffer-format-version" in fields:
            byte_fields.append("event-buffer-format-version")
        words = ("display-resolution-x", "display-resolution-y", "tp-resolution-x", "tp-resolution-y", "pid")
        require(relations.get("firmware-version-complement") ==
                ("tp-firmware-version", "tp-firmware-version-complement"), "Missing FWConfig complement")
    elif name == "dpcmi":
        byte_fields, words = ["jira-low", "dp-major", "dp-minor", "jira-high"], []
        require(all(fields.get(k, ())[2:] == (4,) for k in ("dp-minor", "jira-high")), "DPCMI nibble width")
    elif name == "ldc-version":
        byte_fields, words = ["ldc-version"], []
    elif name == "tp-svn":
        require(all(fields.get(k, ())[:2] == ("bytes", width)
                    for k, width in (("svn-flags", 1), ("svn-revision", 3))), "TP SVN projection")
        return
    else:
        return
    for width, names in ((1, byte_fields), (2, words)):
        for field in names:
            require(fields.get(field, ())[:2] == ("unsigned-integer", width),
                    f"Invalid {name} projection field {field}")


def check_header(header, fields, length):
    spans = by_id(header["spans"], "spanId")
    semantics = by_id(header["fieldSemantics"], "fieldId")
    require(semantics.keys() == fields.keys(), "Header semantics must cover every field")
    for span in spans.values():
        bounds = span["range"]
        require(bounds["start"] + bounds["length"] <= length, "Header span exceeds definition")
    end = 0
    for name, field in sorted(fields.items(), key=lambda pair: pair[1]["offset"]):
        semantic = semantics[name]
        require(field["offset"] >= end, "Overlapping header fields")
        end = field["offset"] + field["widthBytes"]
        span = spans.get(semantic["spanId"])
        require(span and contains(span["range"], field["offset"], field["widthBytes"]), "Invalid header span")
        basis = {"destination-address": "absolute", "tp-bin-start-address": "tp-bin-offset"}
        require(semantic.get("storedAddress", {}).get("basis") == basis.get(semantic["role"]),
                "Header address basis differs from role")
    series = by_id(header["fieldSeries"], "seriesId")
    used = set()
    for item in series.values():
        members = by_id(item["members"], "index")
        for i, member in members.items():
            name = member["fieldId"]
            require(name not in used and semantics.get(name, {}).get("logicalIndex") == i, "Invalid series index")
            used.add(name)
        for row in by_id(item["applicability"], "icCount").values():
            require(set(row["activeIndices"]) <= members.keys(), "Unknown active index")
    for group in by_id(header["fieldGroups"], "groupId").values():
        names = list(group["fieldIds"])
        for ref in group["seriesIds"]:
            require(ref in series, "Unknown header series")
            names.extend(member["fieldId"] for member in series[ref]["members"])
        require(set(names) <= fields.keys() and len(names) == len(set(names)), "Invalid header group fields")


def check_definition(s):
    fields = by_id(s["fields"], "fieldId")
    shapes = {}
    for name, field in fields.items():
        width = field["widthBytes"]
        require(field["offset"] + width <= s["length"], "Metadata field range exceeds definition: " + name)
        bits = field.get("bitSlice", {})
        require(bits.get("leastSignificantBit", 0) + bits.get("bitCount", 0) <= 8 * width, "Invalid bit slice")
        shapes[name] = (field["encoding"], width, bits.get("bitCount"))
    for assertion in s["assertions"]:
        expected = bytes.fromhex(assertion["expectedHex"])
        require(assertion["offset"] + len(expected) <= s["length"], "Assertion exceeds metadata length")
        if "maskHex" in assertion:
            mask = bytes.fromhex(assertion["maskHex"])
            require(len(mask) == len(expected) and all(v & ~m == 0 for v, m in zip(expected, mask)),
                    "Invalid assertion mask")
    relations = {}
    for name, relation in by_id(s.get("relations", []), "relationId").items():
        a, b = relation["sourceFieldId"], relation["relatedFieldId"]
        require(a != b and a in fields and b in fields and shapes[a] == shapes[b]
                and shapes[a][0] == "unsigned-integer" and shapes[a][2] is None, "Invalid relation fields")
        relations[name] = (a, b)
    check_projection(s["structureId"], shapes, relations)
    if "tpFlashHeader" in s:
        check_header(s["tpFlashHeader"], fields, s["length"])


def check_family_locator(s, structures, definitions, regions, image):
    locator = s["locator"]
    length = definitions[s["structureId"]]["length"]
    allowed = regions.get(locator["allowedResultRegionId"])
    require(allowed, "Unknown locator allowed region")
    kind = locator["kind"]
    if kind == "absolute-range":
        bounds = locator["range"]
        require(bounds["length"] == length and contains(allowed, bounds["start"], length), "Invalid absolute locator")
    elif kind == "region-relative":
        base = regions.get(locator["regionId"])
        require(base, "Unknown relative locator region")
        start = base["start"] + locator["offset"]
        require(contains(base, start, length) and contains(allowed, start, length), "Relative locator escapes region")
    elif kind == "marker-relative":
        search = locator["searchRange"]
        starts = search["length"] - len(bytes.fromhex(locator["markerHex"])) + 1
        last = search["start"] + starts - 1 + locator["resultOffset"]
        require(0 <= last <= 2**63 - 1 - length, "Marker result outside address range")
        selection = locator.get("selection", {})
        require(selection.get("expectedMatchCount", 1) <= starts, "Marker count exceeds available starts")
        require(selection.get("kind") != "terminal-match" or definitions[s["structureId"]]["assertions"],
                "Terminal marker requires assertion")
    else:
        prerequisite = locator["prerequisiteStructureId"]
        require(prerequisite in structures, "Missing prerequisite structure")
        require(any(f["fieldId"] == locator["prerequisiteFieldId"] and f["encoding"] == "unsigned-integer"
                    for f in definitions[prerequisite]["fields"]), "Invalid prerequisite field")
        previous = -1
        for branch in sorted(locator["branches"], key=lambda b: b["minimumValue"]):
            require(previous < branch["minimumValue"] <= branch["maximumValue"], "Invalid locator intervals")
            previous = branch["maximumValue"]
            anchor = branch["anchorRange"]
            start = anchor["start"] + locator["resultOffset"]
            require(contains(anchor, start, length) and contains(allowed, start, length), "Selected locator escapes anchor")
    for _, bounds, _ in walk(locator):
        if isinstance(bounds, dict) and "addressSpaceId" in bounds:
            require(bounds["addressSpaceId"] == image["addressSpaceId"]
                    and bounds["start"] + bounds["length"] <= image["applicability"]["capacityBytes"],
                    "Locator range outside map")


def check_ab_variants(policy, maps, selected, definitions, regions):
    formats = by_id(policy["formats"], "uniqueId")
    require(policy["commonFormatId"] not in formats, "Reserved A/B format")
    values = [v for f in formats.values() for v in f["defaultRecognitionValues"]]
    require(len(values) == len(set(values)), "Duplicate A/B recognition value")
    primary = policy["primaryBindings"]
    a, b = primary["tpAStructureId"], primary["tpBStructureId"]
    groups, contexts = {}, {}
    for variant in policy["variants"]:
        member, fmt, mid = variant["memberId"], variant["formatId"], variant["mapId"]
        require(mid in maps and (fmt in formats or fmt == policy["commonFormatId"]), "Unknown A/B map or format")
        scope = maps[mid]["applicability"]
        require(member in scope["memberIds"] and "ab-merge" in scope["modeIds"], "Invalid A/B applicability")
        groups.setdefault((member, fmt), []).append(scope["topologyRequirement"])
        pair = selected[mid]
        require(a in pair and b in pair and definitions[a] is definitions[b]
                and pair[a]["artifactBindingId"] != pair[b]["artifactBindingId"], "Invalid A/B primary pair")
        for name in (a, b):
            locator = pair[name]["locator"]
            context = (maps[mid]["addressSpaceId"], regions[mid][locator["allowedResultRegionId"]])
            require(contexts.setdefault((member, name), context) == context, "Inconsistent A/B primary region")
    definition = definitions[a]
    require(any(f["fieldId"] == primary["fieldId"] and f["widthBytes"] == 1
                and f["encoding"] == "unsigned-integer" and "bitSlice" not in f for f in definition["fields"]),
            "Invalid A/B primary field")
    require(primary["relationId"] in {r["relationId"] for r in definition.get("relations", [])},
            "Missing A/B primary relation")
    for group in groups.values():
        baselines = by_id((x for x in group if x["kind"] != "exact-count"), "kind")
        require("none" not in baselines or len(group) == 1, "Mixed A/B topology")
        if "cascade" in baselines:
            require(baselines["cascade"] == {"kind": "cascade", "minimumChipCount": 2}, "Invalid A/B cascade")
        for count in by_id((x for x in group if x["kind"] == "exact-count"), "chipCount"):
            require(("single" if count == 1 else "cascade") in baselines, "A/B override lacks compatible baseline")


def check_relationships(family, maps, selected, definitions, regions):
    perfect, shared = set(), set()
    for rel in by_id(family.get("familyRelationships", []), "relationshipId").values():
        members = set(rel["memberIds"])
        if rel["relationshipKind"] == "perfect-like-family":
            require(perfect.isdisjoint(members), "Overlapping perfect families")
            perfect.update(members)
            scopes = [set(m["applicability"]["memberIds"]) for m in maps.values()]
            require(any(members <= scope for scope in scopes)
                    and all(not members & scope or members <= scope for scope in scopes), "Partial perfect family")
            continue
        ids = rel["applicability"]["mapIds"]
        require(set(ids) <= maps.keys() and
                {x for mid in ids for x in maps[mid]["applicability"]["memberIds"]} == members,
                "Shared relationship member mismatch")
        for fact in rel["sharedFactReferences"]:
            name = fact["factId"]
            values = []
            for mid in ids:
                identity = mid, fact["factKind"], name
                require(identity not in shared, "Duplicate shared fact")
                shared.add(identity)
                if fact["factKind"] == "region":
                    values.append(regions[mid].get(name))
                else:
                    values.extend(definitions[s] for s in selected[mid] if definitions[s]["structureId"] == name)
            require(len(values) == len(ids) and values[0] and all(x == values[0] for x in values),
                    "Missing or inconsistent shared fact " + name)
    require(not any(a[k] in perfect for a in family["factAliases"] for k in ("sourceMemberId", "targetMemberId"))
            and not any(c["memberId"] in perfect for c in family["capabilities"]), "Member-specific perfect family fact")


def check_region_owner(region):
    owners = {"ctrlram": "tp", "customer-information": "customer", "reserved": "reserved", "unmapped": "unknown"}
    if region["kind"] in owners:
        require(region["owner"] == owners[region["kind"]], "Invalid region owner for " + region["kind"])


def check_family_maps(family, definitions):
    members = by_id(family["members"], "memberId")
    maps = by_id(family["imageMaps"], "mapId")
    metadata = by_id(family["metadataSets"], "metadataSetId")
    sets = {}
    for name, group in by_id(family["regionSets"], "regionSetId").items():
        by_id(group["regions"], "regionId")
        for region in group["regions"]:
            check_region_owner(region)
        by_id(group.get("regionInstances", []), "instanceId")
        for template in by_id(group.get("regionTemplates", []), "templateId").values():
            local = by_id(template["regions"], "regionId")
            for r in local.values():
                check_region_owner(r)
                if "parentRegionId" in r:
                    parent = local.get(r["parentRegionId"])
                    require(parent and contains(parent["range"], **r["range"]), "Invalid template parent")
        sets[name] = profile_checks.builtin_region_set(group)
        for region in group["regions"]:
            sets[name][region["regionId"]]["declaration"] = region
    aliases, metadata_aliases = {}, {}
    for alias in family["factAliases"]:
        scope = alias["applicability"]
        for side in ("source", "target"):
            image = maps[alias[side + "MapId"]]["applicability"]
            require(alias[side + "MemberId"] in image["memberIds"] and
                    all(image.get(k) == v for k, v in scope.items()), "Invalid alias applicability")
        if alias["factKind"] == "region-set":
            aliases[alias["targetMapId"], alias["targetRegionSetId"]] = alias["sourceRegionSetId"]
        if alias["factKind"] == "metadata-set":
            metadata_aliases[alias["targetMapId"], alias["targetMemberId"], alias["targetMetadataSetId"]] = (
                alias["sourceMetadataSetId"])
    regions, selected, slots = {}, {}, {}
    used = set()
    for mid, image in maps.items():
        scope = image["applicability"]
        require(set(scope["memberIds"]) <= members.keys(), "Unknown map member")
        topology = scope["topologyRequirement"]
        if "maximumChipCount" in topology:
            require(topology["minimumChipCount"] <= topology["maximumChipCount"], "Inverted cascade counts")
        capacity, space = scope["capacityBytes"], image["addressSpaceId"]
        if "tpReadArea" in image:
            area = image["tpReadArea"]
            require(area["addressSpaceId"] == space and area["start"] + area["length"] <= capacity,
                    "Invalid TP read area")
        regions[mid] = {}
        for name in image["regionSetIds"]:
            group = sets[aliases.get((mid, name), name)]
            require(all(r["space"] == space and r["start"] + r["length"] <= capacity for r in group.values()),
                    "Invalid map address space or capacity: " + mid)
            require(regions[mid].keys().isdisjoint(group), "Duplicate map region")
            regions[mid].update(group)
        set_ids = []
        for sid in image["metadataSetIds"]:
            sources = {metadata_aliases.get((mid, member, sid), sid) for member in scope["memberIds"]}
            require(len(sources) == 1 and sources <= metadata.keys(), "Ambiguous or unknown metadata set " + sid)
            set_ids.extend(sources)
        used.update(set_ids)
        structures = by_id((s for sid in set_ids for s in metadata[sid]["structures"]), "structureId")
        selected[mid] = structures
        check_predicates(scope, structures, definitions)
        markers = [s["locator"] for s in structures.values() if s["locator"].get("markerHex") == "004e5654"]
        flags = [m["searchRange"] for m in markers if m["searchRange"]["length"] == 4
                 and m["resultOffset"] == -0xFFC and m.get("selection", {}).get("kind") == "unique"]
        if flags:
            require(len(flags) == len(markers) and all(f == flags[0] for f in flags), "Inconsistent NVT end flag")
            if "tpReadArea" in image:
                require(contains(image["tpReadArea"], flags[0]["start"], 4), "TP read area misses end flag")
        for s in structures.values():
            check_family_locator(s, structures, definitions, regions[mid], image)
            seen = set()
            while "prerequisiteStructureId" in s["locator"]:
                require(s["structureId"] not in seen, "Metadata prerequisite cycle")
                seen.add(s["structureId"])
                s = structures[s["locator"]["prerequisiteStructureId"]]
        for member, mode in itertools.product(scope["memberIds"], scope["modeIds"]):
            slots.setdefault((member, mode, key(topology), capacity), []).append(mid)
    require(used == metadata.keys(), "Unreferenced metadata set")
    for alias in family["factAliases"]:
        source, target = alias["sourceMapId"], alias["targetMapId"]
        for scope in (alias["applicability"], maps[source]["applicability"], maps[target]["applicability"]):
            for predicate in scope.get("metadataPredicates", []):
                name = predicate["metadataStructureId"]
                require(name in selected[source] and name in selected[target], "Alias predicate structure mismatch")
    facts = set()
    for fact in family["capabilities"]:
        mid, member = fact["mapId"], fact["memberId"]
        require(mid in maps and member in maps[mid]["applicability"]["memberIds"], "Invalid capability member or map")
        identity = mid, member, fact["capabilityFactId"]
        require(identity not in facts, "Duplicate capability fact")
        facts.add(identity)
        check_predicates(fact["applicability"], selected[mid], definitions)
    bindings = set()
    for ids in slots.values():
        versions = [maps[mid]["applicability"].get("commonFirmwareVersionFrom") for mid in ids]
        if any(versions):
            values = [tuple(map(int, (v or "1.0.0").split("."))) for v in versions]
            require(values[0] == (1, 0, 0) and values == sorted(set(values)), "Invalid Common FW version slots")
            require(not family["factAliases"], "Version slots cannot use aliases")
            for mid in ids:
                name = "firmware-config-general-parameters"
                require(name in selected[mid] and definitions[name]["structureId"] == name, "Missing FWConfig anchor")
                bindings.add(selected[mid][name]["artifactBindingId"])
    require(len(bindings) <= 1, "Common FW artifact varies")
    views = set()
    for view in by_id(family.get("fullImageMetadataViews", []), "viewId").values():
        mid = view["mapId"]
        for member in view["memberIds"]:
            require(member in maps[mid]["applicability"]["memberIds"] and (mid, member) not in views,
                    "Invalid full-image view member")
            views.add((mid, member))
        by_id(view["metadataBindings"], "bindingId")
        entries = by_id(view["metadataBindings"], "structureId")
        for name, entry in entries.items():
            require(name in selected[mid], "Unknown view structure")
            locator = selected[mid][name]["locator"]
            require(locator.get("prerequisiteStructureId", name) in entries, "Missing view prerequisite")
            fields = {x["fieldId"] for x in definitions[name]["fields"]}
            require(all(t["targetKind"] == "field" and t["targetId"] in fields for t in entry["targetReferences"]),
                    "Unknown view target")
    check_relationships(family, maps, selected, definitions, regions)
    if "abFormatPolicy" in family:
        check_ab_variants(family["abFormatPolicy"], maps, selected, definitions, regions)


def check_family_evidence(family):
    require(not family["capabilities"] and
            not any(a["factKind"] == "capability" for a in family["factAliases"]),
            "P810/P812: verify capability satisfiability and image-map containment for "
            + family["familyId"])
    for item in family["imageMaps"] + family["factAliases"]:
        for predicate in item["applicability"].get("metadataPredicates", []):
            require(not any(type(v) in (int, float) for v in predicate["expectedValues"]),
                    "P835/P836: verify numeric predicate digit and exponent bounds for "
                    + family["familyId"])


def check_families(envelopes):
    providers = {}
    full_images = set()
    for envelope, family in envelopes:
        schema = family_schemas().get(family["schemaVersion"])
        require(schema, "Unsupported embedded family schema")
        try:
            fallback_schema_check(family, schema)
        except ValueError as error:
            raise ValueError(f"{envelope['source-path']}: {error}") from error
        if envelope["metadata-provider"]:
            providers[family["familyId"], family["familyVersion"], envelope["source-content-hash"]] = family
        capacities = {m["mapId"]: m["applicability"]["capacityBytes"] for m in family["imageMaps"]}
        for view in family.get("fullImageMetadataViews", []):
            for member in view["memberIds"]:
                slot = (member, capacities[view["mapId"]])
                require(slot not in full_images, "Ambiguous full-image metadata plan")
                full_images.add(slot)

    for _, family in envelopes:
        structures = by_id((s for group in family["metadataSets"] for s in group["structures"]), "structureId")
        definitions = {}
        for name, s in structures.items():
            if "definitionReference" not in s:
                check_definition(s)
            seen = set()
            while "definitionReference" in s:
                ref = s["definitionReference"]
                identity = ref["familyId"], ref["familyVersion"], ref["familyContentHash"]
                require((identity, ref["structureId"]) not in seen, "Metadata definition cycle")
                seen.add((identity, ref["structureId"]))
                provider = providers.get(identity)
                matches = [x for m in provider["metadataSets"] for x in m["structures"]
                           if x["structureId"] == ref["structureId"]] if provider else []
                require(len(matches) == 1, "Invalid metadata definition reference: " + name)
                s = matches[0]
            definitions[name] = s
        check_family_maps(family, definitions)
        check_family_evidence(family)


def check_naming(naming, rule):
    tokens = naming["tokens"]
    template = naming["template"]
    require(re.fullmatch(r"(?:[^{}]|\{[^{}]+\})*", template)
            and set(re.findall(r"\{([^{}]+)\}", template)) == {t["id"] for t in tokens},
            "Invalid naming template " + naming["id"])
    require(not tokens or {"artifact-type", "invalid-characters"} <= naming.keys(), "Missing naming contract")
    for token in tokens:
        source = token.get("source-kind") or token.get("fact") or token.get("formatter")
        facts = {"unspecified", "compiled-ic", "run-date-local", "run-date-utc"}
        metadata = source in {"dpcmi-version", "firmware-config-tp-version"}
        require(token.get("fact", "unspecified") in facts and (source in facts or metadata)
                and not ("source-kind" in token and "from-fields" in token), "Invalid naming token source")
        require(bool(token.get("metadata-bindings")) == metadata == bool(token.get("metadata-space")),
                "Invalid naming token metadata")
    if rule == "general-merge":
        require(naming.get("rule-id") is None and naming.get("artifact-type") == "unspecified"
                and naming.get("invalid-characters") == "reject" and len(tokens) == 1
                and tokens[0].get("fact") == "compiled-ic" and tokens[0].get("formatter") == "lowercase"
                and tokens[0]["missing"] == "reject", "Invalid General naming")


def check_located_fields(tree, layout):
    regions = index(layout["regions"])
    located = {x["id"]: tree.located(x) for x in layout["fields"]}
    require(set(layout.get("metadata-membership", [])) <= located.keys(), "Unknown metadata membership")
    for placement in layout["fields"]:
        name = placement["id"]
        f = located[name]
        if f["kind"] != "structure":
            require("definition-id" not in placement, "Only structures have a definition-id")
            if f["kind"] == "group":
                for policy in f.get("format-policy", []):
                    require(len(set(policy["primaries"])) == len(policy["primaries"]) == 2, "Invalid format primaries")
                continue
            refs = f["from-fields"]
            require(f["kind"] == "projection" and f["decoder"] == "common-fw-version"
                    and f["target"] == "common-firmware-version" and len(set(refs)) == len(refs) == 3,
                    "Invalid Common FW projection")
            for ref in refs:
                parent, _, field = ref.partition(".")
                require(located.get(parent, {}).get("fields", {}).get(field, {}).get("decoder") in ("u8le", "u8be"),
                        "Invalid Common FW component " + ref)
            continue
        at = f["at"]
        length = int(at["length"], 16) if "length" in at else int(at["end"], 16) - int(at["start"], 16)
        if at.get("kind") == "marker":
            search = at["search"]
            require(search["space"] == at["space"], "Invalid marker search space")
            require((at["match"] == "unique") == ("match-count" not in at), "Invalid marker match count")
            start = int(search["end"], 16) - len(bytes.fromhex(at["bytes"])) + at["offset"]
            require(0 <= start <= 2**63 - 1 - length, "Marker range overflow")
        elif at.get("kind") == "selected":
            ref = at["from-fields"].split(".")
            require(len(ref) == 3 and ref[0] == "fields"
                    and located.get(ref[1], {}).get("fields", {}).get(ref[2], {}).get("decoder", "").startswith("u"),
                    "Invalid selected locator prerequisite")
            offsets = set()
            for case in at["cases"]:
                when, result, anchor = case["when"], case["result"], case["anchor"]
                require(when["kind"] == "interval" and when["fact"] == at["from-fields"]
                        and when["at-least"] <= when["at-most"] and anchor["space"] == result["space"] == at["space"]
                        and int(result["end"], 16) - int(result["start"], 16) == length, "Invalid selected locator")
                offsets.add(int(result["start"], 16) - int(anchor["start"], 16))
            require(len(offsets) == 1, "Selected locator needs one common offset")
        elif "region" in at:
            base = regions[at["region"]]
            start = int(base["start"], 16) + int(at.get("offset", "0"), 16)
            require(int(base["start"], 16) <= start and start + length <= int(base["end"], 16),
                    "Relative field outside region")
            if "within" in at:
                require(at["within"] in regions, "Unknown relative locator region")
        else:
            region = regions.get(at.get("within"))
            require(region and int(region["start"], 16) <= int(at["start"], 16)
                    and int(at["end"], 16) <= int(region["end"], 16), "Absolute field outside region")
        if layout["banks"] and at["space"] == "reference-base":
            require("start" in at or at.get("kind") == "marker", "Invalid bank locator")
            bounds = at.get("search", at)
            start, end = int(bounds["start"], 16), int(bounds["end"], 16)
            banks = sorted(layout["banks"], key=lambda b: int(b["start"], 16))
            tp = regions[banks[0]["tp-code-region"]]
            owners = [b for b in banks if int(regions[b["tp-code-region"]]["start"], 16) <= start
                      and end <= int(regions[b["tp-code-region"]]["end"], 16)]
            require(len(owners) == 1, "Ambiguous bank locator")
            base = int(owners[0]["start"], 16)
            require(int(tp["start"], 16) <= start - base and end - base <= int(tp["end"], 16),
                    "Bank-local locator outside TP")
        shapes = {}
        for field, item in f["fields"].items():
            pos, decoder = item["at"], item["decoder"]
            width = int(pos["end"], 16) - int(pos["start"], 16)
            require(item["kind"] == "scalar" and pos["space"] == name and int(pos["end"], 16) <= length,
                    "Invalid structure field range " + field)
            numeric = re.fullmatch(r"(u24|[ui](?:8|16|32))(le|be)", decoder)
            require(item.get("encoding", decoder) == decoder and
                    (decoder in ("bytes", "printable-ascii") or numeric and int(decoder[1:-2]) == width * 8),
                    "Invalid field decoder " + field)
            bits = item.get("bits", [])
            if bits:
                require(len(bits) == 1 and decoder.startswith("u")
                        and bits[0]["bit-offset"] + bits[0]["bit-length"] <= width * 8,
                        "Invalid bit slice")
            shapes[field] = ("unsigned-integer" if decoder.startswith("u") else decoder,
                             width, bits[0]["bit-length"] if bits else None)
        for assertion in f.get("asserts", []):
            pos = assertion["at"]
            require(pos["space"] == name and int(pos["end"], 16) <= length
                    and int(pos["end"], 16) - int(pos["start"], 16) == len(bytes.fromhex(assertion["equals"])),
                    "Invalid assertion length")
        relations = {r["id"]: (r["field"], r["other"]) for r in f.get("relations", [])}
        for relation in f.get("relations", []):
            a, b = relations[relation["id"]]
            require(relation["relation"] == "bitwise-complement" and a != b and shapes[a] == shapes[b]
                    and shapes[a][0] == "unsigned-integer" and shapes[a][2] is None, "Invalid IC field relation")
        check_projection(placement["definition"], shapes, relations)
        for binding in f.get("bindings", []):
            uses, targets = binding.get("uses", []), binding.get("targets", [])
            require(set(uses) <= {"map-resolution", "validation", "output-naming", "display", "version", "inspection",
                                  "formatting", "copy", "relocation", "integrity", "processor", "memory-projection",
                                  "report-classification"} and len({key(t) for t in targets}) == len(targets),
                    "Invalid binding uses or targets")
        if f.get("semantics") or f.get("series") or f.get("groups"):
            require(f.get("spans"), "Missing TP header spans")
            semantics = family_schemas()["1.1"]["$defs"]["tpFlashHeaderFieldSemantics"]["properties"]
            for item in f["semantics"]:
                require(all(item[k] in semantics[k]["enum"] for k in ("subject", "role")), "Unknown header semantics")
                basis = {"destination-address": "absolute", "tp-bin-start-address": "tp-bin-offset"}.get(item["role"])
                require(item.get("basis") == basis and bool(item.get("space")) == bool(basis), "Invalid stored address")
            for series in f.get("series", []):
                require(all(c["when"]["fact"] == "ic-count" and c["when"]["kind"] == "equals"
                            for c in series["cases"]), "Invalid header series condition")


def check_layouts(tree, doc, layouts):
    topology = doc.get("topology", {})
    if "max-count" in topology:
        require(topology["min-count"] <= topology["max-count"], "Inverted topology counts")
    for source in doc.get("version-info", {}).get("dp", {}).values():
        length = version_checks.version_format(tree.defs, source["format"])["length"]
        for _, value, bank in walk(source["at"]):
            if bank in ("a", "b", "single") and isinstance(value, str):
                require(int(value, 16) <= 2**63 - 1 - length, "IC version range overflow")
    for view in doc.get("read-views", []):
        if view["metadata"] != "none":
            by_id(view["metadata"], "structure-id")
    physical = index(doc.get("physical-maps", []))
    props = family_schemas()["1.1"]["$defs"]["region"]["properties"]
    logical = {link["layout"] for rule in doc["rules"] if rule["rule"] == "general-merge"
               for link in rule["plan-bindings"]}
    for layout in layouts:
        if layout["id"] in logical:
            source = index(layout["inputs"]).get("source")
            require(source and source["required"] and source["kind"] == "source" and source["count"] == {"min": 1}
                    and int(source["min-length"], 16) == 1 and int(source["max-length"], 16) == 2**31 - 1
                    and not source.get("sizes") and "padding" not in source and source["too-short"] == "reject"
                    and source["too-long"] in ("coverage-warning", "reject"), "Invalid General source")
            continue
        require(isinstance(layout["size"], str), "Missing physical size")
        if "physical-map" in layout:
            regions = version_checks.expand_regions(physical[layout["physical-map"]], layout, doc, tree.defs)["regions"]
        else:
            regions = [r for r in layout["regions"] if r.get("origin", "map") == "map"]
        require(len({r["space"] for r in regions}) == 1, "Expected one physical address space")
        for region in regions:
            for field in ("owner", "kind"):
                require(region.get(field) in props[field]["enum"], "Unknown region " + field)
            check_region_owner(region)
            require(int(region["end"], 16) <= int(layout["size"], 16) < 2**63, "Physical range overflow")
        if layout["banks"]:
            bounds = index(layout["regions"])
            bank_sizes = {int(bounds[b["id"]]["end"], 16) - int(b["start"], 16) for b in layout["banks"]}
            require(len(layout["banks"]) == 2 and len(bank_sizes) == 1 and
                    all(int(bounds[b["id"]]["end"], 16) <= int(layout["size"], 16)
                    for b in layout["banks"]), "Unequal or oversized banks")
        check_located_fields(tree, layout)


def check_postbuild(catalog):
    def plain(name):
        require(name.strip() and name not in (".", "..") and not set(name) & set("/\\:"),
                "Expected plain file name: " + name)

    policies = by_id(catalog["diffDlmPolicies"], "policyId")
    for policy in policies.values():
        plain(policy["sourceFileName"])
        plain(policy["independentNfSourceFileName"])
        minimum = policy["minimumIcCount"]
        require(2 <= minimum <= policy["maximumIcCount"] and -minimum < policy["activeRecordCountOffset"] < 0,
                "Invalid DiffDLM active counts")
        alignment = policy["firmwareConfigBackupAlignment"]
        require(alignment > 0 and not alignment & (alignment - 1) and policy["firmwareConfigBackupLength"] > 0
                and policy.get("fixedFirmwareConfigBackupStart", 0) >= 0, "Invalid backup geometry")
        masks = policy["preservationMasks"]
        require(masks and all(m["kind"] == "keep-reference" for m in masks), "Missing keep-reference mask")
        ranges = [policy["writableRange"], *(m["range"] for m in masks)]
        cursor = 0
        for bounds in sorted(ranges, key=lambda r: r["start"]):
            require(bounds["start"] == cursor and bounds["length"] > 0, "Gap or overlap in DiffDLM coverage")
            cursor += bounds["length"]
        require(policy["targetBase"] >= 0 and cursor == policy["sourceRecordStride"] == policy["targetRecordStride"],
                "DiffDLM coverage differs from stride")
        refs = policy["evidenceRefs"]
        require(refs and all(r.strip() for r in refs) and len(refs) == len(set(refs)), "Invalid DiffDLM evidence")
    branches = {"single": "singleCommands", "cascade": "cascadeCommands",
                "two-chip": "twoChipCommands", "three-chip": "threeChipCommands"}
    for profile in catalog["profiles"]:
        plain(profile["firmwareFileName"])
        selectors = profile["planSelectors"]
        require(any(s["branch"] == "single" for s in selectors), "Missing single branch")
        selected = {branches[s["branch"]] for s in selectors}
        for branch in branches.values():
            if branch not in selected and branch not in profile and branch in ("twoChipCommands", "threeChipCommands"):
                continue
            require(profile.get(branch), "Empty postbuild branch " + branch)
            for cmd in profile[branch]:
                require(cmd["family"] == "crc-only-mode" or cmd["blocks"], "Missing command blocks")
                for block in cmd["blocks"]:
                    plain(block["sourceFileName"])
                    require(block["sourceOffset"] >= 0, "Negative block source offset")
                    kind = block["sourceKind"]
                    if kind == "staged-artifact" or "stagedArtifactId" in block:
                        require(kind in ("staged-file", "staged-artifact") and
                                re.fullmatch(r"[a-z][a-z0-9]*(?:-[a-z0-9]+)*", block.get("stagedArtifactId", "")),
                                "Invalid staged artifact")
        if "diffDlmPolicyId" in profile:
            policy = policies[profile["diffDlmPolicyId"]]
            require(sum(b["sourceKind"] == "staged-file" and b["sourceFileName"] == policy["sourceFileName"]
                        and b.get("stagedArtifactId") == policy["stagedArtifactId"]
                        for cmd in profile["cascadeCommands"] for b in cmd["blocks"]) == 1,
                    "Expected one DiffDLM template block")
            for s in selectors:
                if s["branch"] == "cascade":
                    require(s.get("minimumCount", 2) <= policy["maximumIcCount"]
                            and s.get("maximumCount", sys.maxsize) >= policy["minimumIcCount"],
                            "Cascade selector misses DiffDLM policy")


def check_publications(tree, rows, policy, envelopes):
    policies = by_id(policy, "routeId")
    contracts = resolve_view_contracts(tree.rules)
    for rule in tree.rules.values():
        for plan in rule["plans"]:
            if plan["kind"] == "ctrlram-replace" and plan["user-mappings"]:
                runs = [step["run"] for phase in ("pre", "steps", "post") for step in plan[phase]
                        if step["kind"] == "integrity" and tree.invocations[step["run"]].get("commands")]
                require(len(runs) == 1, "CtrlRAM postbuild requires one processor: " + plan["id"])
    axes, ab_routes, standard, templates = set(), {}, {}, {}
    traces = {}
    for row in rows:
        ic, workflow, count, variant = axis = tuple(row[k] for k in ("ic", "workflow", "ic-count-variant", "map-variant"))
        require(axis not in axes and all(re.fullmatch("[a-z0-9]+(?:-[a-z0-9]+)*", x)
                for x in (ic.lower(), workflow, count, variant)), "Invalid or duplicate route axes")
        axes.add(axis)
        decisions = policies[row["route-id"]]
        require(decisions["authoring"]["value"] == "available", "Route unavailable for authoring: " + row["route-id"])
        publication = row.get("dynamic-publication", {})
        require(("logical-family-id" not in publication or workflow == "general-merge")
                and (workflow == "ctrlram-replace" or not publication.keys() &
                     {"composite-profile-id", "report-metadata-routes", "memory-layout-routes"}),
                "Invalid publication workflow")
        for profile in row["profiles"]:
            promotion = profile["promotion"]
            require(promotion["stage"] != "supported" or not promotion["blockers"], "Supported profile has blockers")
            by_id(promotion["blockers"], "blocker-id")
            plan = profile["metadata-plan"]
            require(len({(m["map-source"]["map"], m["binding-id"]) for m in plan}) == len(plan),
                    "Duplicate metadata binding in one map")
        if workflow == "ab-merge":
            # Discovery groups all multi-chip selections before choosing the format.
            topology = {"selector-free": "none", "1-ic": "single", "2-ic": "cascade", "2-plus-ic": "cascade"}.get(count)
            require(topology and (ic, topology) not in ab_routes,
                    "Ambiguous or invalid A/B topology")
            require(len(row["profiles"]) == 1 and "ab" in row["profiles"][0], "Expected one A/B definition")
            ab_routes[ic, topology] = {m["map-source"]["map"] for m in row["profiles"][0]["metadata-plan"]}
        for s in row["selections"]:
            rule = tree.rules[s["rule"]]
            plan = index(rule["plans"])[s["plan"]]
            trace_key = (ic, s["file"], s["binding"])
            if workflow != "ctrlram-replace" or not plan["user-mappings"]:
                trace_key += (s["layout"], s["plan"])
                if workflow != "ab-merge":
                    trace_key += (key(s["facts"]),)
            matches = traces.setdefault(trace_key, set())
            matches.update((row["route-id"], p["profile-id"]) for p in row["profiles"] if "static-trace" in p)
            require(len(matches) <= 1, "Ambiguous static trace")
            binding = index(tree.documents[s["file"]]["rules"])[s["binding"]]
            layout = tree.layout(s["file"], s["layout"])
            cid = binding.get("contract", rule.get("default-contract"))
            require(cid in contracts[s["rule"]], "Missing published view contract")
            contract = contracts[s["rule"]][cid]
            slots = {i["slot-id"]: i for i in contract["inputs"]}
            spaces = {b["space"]: b for b in contract["bindings"]}
            for space, b in spaces.items():
                require(space not in slots or b["input"] == space, "Ambiguous input binding")
            if workflow in ("ctrlram-replace", "general-replace"):
                require(set(plan["uses-inputs"]) <= {b.get("source-input", b["input"]) for b in spaces.values()},
                        "Missing request input binding")
            if workflow in ("ab-merge", "standard-merge"):
                require(all(i["acceptance"]["length-rule"]["kind"] in
                            ("exact-bytes", "exact-resolved-map-capacity", "source-view-coverage")
                            for i in slots.values()), "Unsupported discovery length")
            if workflow == "general-merge":
                require(plan["initial"]["kind"] == "blank" and not contract["access"] and not contract["views"],
                        "General Merge must use a blank logical output")
            if workflow == "ab-merge":
                roles = {i["role"] for i in slots.values()}
                require(layout["banks"] and {"tp-a", "tp-b"} <= roles <= {"tp-a", "tp-b", "dp-ab", "ldc"},
                        "Invalid A/B bank or input role")
                require(any(n.get("artifact-type") == "tp-firmware" for n in rule["naming"]), "Missing TP firmware naming")
            if workflow == "ctrlram-replace":
                source = slots["ctrlram-source"]
                require(source["acceptance"]["normalization"]["kind"] == "truncate-ctrlram"
                        and source["artifact-class"] == "ctrlram-replacement"
                        and index(layout["inputs"])["ctrlram-source"]["too-long"] == "truncate-warning",
                        "Invalid CtrlRAM truncation")
            if workflow == "ctrlram-replace" and layout.get("bank-processing"):
                require(decisions["publication"]["value"] == "candidate" and decisions["evidence"]["value"] == "contract-only",
                        "Invalid bank publication")
            fields = index(layout["fields"])
            for profile in row["profiles"]:
                require(all(m["structure-id"] in fields for m in profile["metadata-plan"]), "Unknown plan structure")
            if "source-envelope" in layout:
                envelope = layout["source-envelope"]
                sources = [slots[b["input"]] for b in spaces.values()
                           if b.get("source-input", b["input"]) == envelope["input"]]
                require(sources and all(i["artifact-class"] in ("reference-image", "dp-firmware") for i in sources),
                        "Invalid source envelope input")
                if workflow == "standard-merge":
                    require(templates.setdefault(ic, envelope) == envelope, "Conflicting Standard templates")
            if workflow == "standard-merge":
                standard.setdefault(ic, {}).setdefault(variant, set()).add(int(layout["size"], 16))
    for ic, template in templates.items():
        routes = standard[ic]
        require(template["template-map"] in routes, "Missing Standard template route")
        lengths = [int(x, 16) for x in template["expected-lengths"]]
        require(all(len(v) == 1 for v in routes.values()) and len(routes) == len(lengths) == len(set(lengths))
                and {n for v in routes.values() for n in v} == set(lengths), "Invalid Standard capacities")
    for _, family in envelopes:
        topologies = {m["mapId"]: m["applicability"]["topologyRequirement"]["kind"] for m in family["imageMaps"]}
        for variant in family.get("abFormatPolicy", {}).get("variants", []):
            mid = variant["mapId"]
            require(mid in ab_routes.get((variant["memberId"], topologies[mid]), set()), "Missing A/B variant route")


def check_flash_maps(profiles):
    for profile in profiles:
        prefix = profile["tpPrefixLength"]
        require(prefix > 0, "Invalid TP prefix")
        require(profile["fullFlashCapacities"] and min(profile["fullFlashCapacities"]) >= prefix,
                "Flash capacity shorter than TP prefix")
        require(profile["regions"], "Flash map needs regions")


def check_banks(tree, file, layout):
    regions = index(layout["regions"])
    delivery = ("dp-a-before-cmi", "a-cmi-dp-version", "dp-a-after-cmi", "tpa-code")
    if all(name in regions for name in delivery):
        end = 0
        for name in delivery:
            require(int(regions[name]["start"], 16) == end, "Non-contiguous A-bank delivery")
            end = int(regions[name]["end"], 16)
        require(end <= int(layout["size"], 16), "A-bank exceeds capacity")
    processing = layout.get("bank-processing", [])
    if not processing:
        return
    doc = tree.documents[file]
    partial = any("finalize" in bank for bank in processing)
    capacities = set()
    for bank in processing:
        bounds = regions[bank["bank"]]
        base = int(bounds["start"], 16)
        if partial and base:
            fields = [(int(r["stored-at"]["start"], 16) - base, int(r["stored-at"]["end"], 16) - base)
                      for r in bank["address-rebases"]]
            require(sorted(fields) == [(n, n + 4) for n in (0xA100, 0xA110, 0xA120)], "Invalid partial header rebases")
        binding = index(doc["rules"])[bank["rule"]]
        for link in binding["plan-bindings"]:
            local = tree.layout(file, link["layout"])
            capacity = int(local["size"], 16)
            capacities.add(capacity)
            require(0 < capacity <= int(bounds["end"], 16) - base, "Invalid bank local capacity")
            if partial:
                continue
            facts = {tree.source_aliases.get(r["id"], r["id"]): r for r in local["regions"]}
            require(int(facts["fw-config-source"]["start"], 16) + 0x1000 <= capacity, "Bank cannot fit FWConfig page")
            if local.get("source-checks"):
                policy = next(p for item in local["integrity"] if "run" in item
                              if (p := invocation_policy(tree.invocations[item["run"]])))
                count = invocation_ic_count(doc, local["id"], policy)
                crc = facts.get("header-dlm-crc-7128-7144")
                require(count <= 8 and crc and int(crc["start"], 16) == 0x7128
                        and int(crc["end"], 16) >= 0x7128 + (count - 1) * 4, "Invalid bank CRC envelope")
    require(len(capacities) == 1, "Bank local capacity differs")


def check_predicates(scope, structures, definitions):
    for predicate in scope.get("metadataPredicates", []):
        name = predicate["metadataStructureId"]
        require(name in structures, "Unknown predicate structure")
        fields = by_id(definitions[name]["fields"], "fieldId")
        field = fields.get(predicate["fieldId"])
        require(field, "Unknown predicate field")
        values = predicate["expectedValues"]
        require(predicate["operator"] == "one-of" or len(values) == 1, "Expected one predicate value")
        width = field["widthBytes"]
        for v in values:
            if field["encoding"] == "bytes":
                valid = isinstance(v, str) and len(v) == 2 * width and re.fullmatch("[0-9a-f]+", v)
            elif field["encoding"] == "printable-ascii":
                valid = isinstance(v, str) and len(v) == width and v.isascii() and v.isprintable()
            else:
                bits = field.get("bitSlice", {}).get("bitCount", 8 * width)
                minimum = -(1 << (bits - 1)) if field["encoding"] == "signed-integer" else 0
                valid = type(v) is int and minimum <= v < minimum + (1 << bits)
            require(valid, "Unrepresentable predicate value for " + field["fieldId"])


def check_saved_rule_declarations(registry, sources):
    # The registry is compiled into the host. IC-file aliases are unrelated to saved-rule history.
    require(re.search(r"\bCurrent\s*\{[^}]+\}\s*=\s*new\(\s*CurrentVersion,\s*\[\s*\]\s*\)", registry),
            "P866: verify that every shipped saved-rule migration emits version + 1")
    history = re.compile(r"\bSavedRuleIdHistory\s*\.\s*Create\s*\((?!\s*\[\s*\]\s*,\s*\[\s*\]\s*,)")
    require(not any(history.search(source) for source in sources),
            "P879/P880: verify saved-rule history kinds, IDs, nonblank reasons and unique IDs per kind")


def check_runtime_census_reads():
    """Ratchet dynamic-read sites after consolidating three competing census loops."""
    folder = ROOT / "tests/NvtFwCombiner.Bootstrap.Tests/IcFiles"
    paths = {path for stem in ("IcRuntimeSourceTests", "IcRuntimePhysicalContextTests",
                              "IcRouteDeclarationTests") for path in folder.glob(stem + "*.cs")}
    reads = sum(len(re.findall(r"\.ReadDynamicRoute\s*\(", path.read_text(encoding="utf-8")))
                for path in paths)
    require(reads <= 3, "Runtime census dynamic-read sites increased: " + str(reads))
    return reads


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=HERE)
    parser.add_argument("--force-fallback", action="store_true")
    args = parser.parse_args(argv)
    print("PASS runtime census read-site ratchet:", check_runtime_census_reads(), "<= 3")
    registry = ROOT / "src/NvtFwCombiner.Profiles/SavedRules/SavedRuleMigrationRegistry.cs"
    sources = (path.read_text(encoding="utf-8") for path in (ROOT / "src").rglob("*.cs")
               if "obj" not in path.parts and "bin" not in path.parts)
    check_saved_rule_declarations(registry.read_text(encoding="utf-8"), sources)
    print("PASS no shipped saved-rule migrations or ID history")
    tree = Tree(args.root.resolve(), args.force_fallback)
    print("Engine:", tree.engine, "; restricted offline YAML reader")
    print("PASS schemas:", len(tree.documents), "documents / 6 document types")
    families = [(e, read_contract(e["document-json"])) for doc in tree.documents.values()
                for e in doc.get("metadata-families", [])]
    check_families(families)
    print("PASS embedded family schemas, references and geometry:", len(families))
    links = tree.validate_links()
    print("PASS vendor capabilities:", vendor_checks.validate(tree, require))
    for name, rule in tree.rules.items():
        for naming in rule["naming"]:
            check_naming(naming, name)
    for file, doc in tree.documents.items():
        if file.startswith("ic/"):
            layouts = [tree.layout(file, item["id"]) for item in doc["layouts"]]
            check_layouts(tree, doc, layouts)
            for layout in layouts:
                if layout["banks"]:
                    check_banks(tree, file, layout)
    print("PASS IC layout, metadata and naming contracts")
    check_postbuild(postbuild_catalog())
    check_flash_maps(read(ROOT / "profiles/built-in/ctrlram-postbuild-v2/flash-map.json")["profiles"])
    rows = [row for path, doc in tree.documents.items() if path.startswith("catalog/") for row in doc["routes"]]
    check_publications(tree, rows, read(ROOT / "docs/contracts/canonical-capability-policy-v1.json")["routes"], families)
    print("PASS postbuild and publication contracts:", len(rows), "routes")
    print(
        "PASS ID index, references, region use, metadata, bank/recompute bindings:",
        links,
        "rule/layout pairs",
    )
    print("PASS declaration use and IC sizes:", declaration_usage_checks(tree), "layouts")
    print(
        "PASS routes: %d canonical routeId values once; %d exact expected IDs"
        % tree.check_routes()
    )
    print(
        "PASS schema-version first key and meaningful ids; shared tool parameters:",
        tree.parameter_count,
    )
    print(
        "PASS General Merge:",
        general_merge_checks(tree),
        "baseline request extents retained; 10 owner-approved typed settings",
    )
    bindings, pairs, not_compared, invocations, stages = processor_stage_checks(tree)
    print("PASS built-in processor stages:", bindings, "bindings;", pairs, "rule/layout pairs")
    print("PASS built-in stage coverage:", invocations, "distinct invocations /", stages, "stage IDs")
    commands, instances, nf_blocks, layouts = cascade_command_checks(tree)
    print(
        "PASS cascade catalog:", commands, "command IDs;", instances,
        "invocation/command instances;", nf_blocks, "NF blocks;", layouts, "layouts",
    )
    print("NOT COMPARED (no same-id built-in profile):", len(not_compared), "bindings")
    for binding in not_compared:
        print("  NOT COMPARED:", binding)
    rejected = rejection_cases(tree)
    rejected += route_checks.rejection_cases(tree.documents, read(ROUTES_PATH),
        read(ROOT / "docs/contracts/canonical-capability-policy-v1.json")["routes"], builtin_documents(), dynamic_registrations())
    print("PASS negative controls:", len(rejected),
          "; ".join(case for case in rejected if not case.startswith("dynamic ")))
    print("PASS dynamic negative controls:", sum(case.startswith("dynamic ") for case in rejected))
    print(
        "RESULT: PASS (IC source structure/data only; no firmware execution or A/C conversion comparison)"
    )
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as error:
        print("FAIL:", error, file=sys.stderr)
        raise SystemExit(1)
