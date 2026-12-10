# Copyright (c) 2026. All rights reserved.
"""Expand IC version authoring into the checker's existing located declarations."""

from __future__ import annotations

import copy

if __package__:
    from .ic_files_integrity import addressed
    from .ic_files_profile_checks import require
else:
    from ic_files_integrity import addressed
    from ic_files_profile_checks import require


def hx(value):
    return f"0x{value:X}"


def version_format(definitions, name):
    require(name in definitions, "Dangling version format " + name)
    definition = definitions[name]
    require(
        definition.get("length") == 3
        and definition.get("fields")
        == {
            "major": [{"byte": 1, "bits": "7:0"}],
            "minor": [{"byte": 2, "bits": "7:4"}],
            "jira": [{"byte": 0, "bits": "7:0"}, {"byte": 2, "bits": "3:0"}],
        },
        "Unsupported version format decoder " + name,
    )
    return definition


def expand_format(definition, definitions):
    if "format" not in definition:
        return definition
    fields = version_format(definitions, definition["format"])["fields"]
    expanded = {k: copy.deepcopy(v) for k, v in definition.items() if k != "format"}
    expanded["fields"] = []
    for name, part in [
        ("jira-low", fields["jira"][0]),
        ("dp-major", fields["major"][0]),
        ("dp-minor", fields["minor"][0]),
        ("jira-high", fields["jira"][1]),
    ]:
        high, low = map(int, part["bits"].split(":"))
        field = {
            "kind": "scalar",
            "id": name,
            "at": {
                "space": "$self",
                "start": hx(part["byte"]),
                "end": hx(part["byte"] + 1),
            },
            "decoder": "u8le",
            "required": False,
        }
        if (high, low) != (7, 0):
            field["bits"] = [{"bit-offset": low, "bit-length": high - low + 1}]
        expanded["fields"].append(field)
    return expanded


def declaration(document, definitions, reference):
    parts = reference.split(".")
    require(
        len(parts) in (2, 3)
        and parts[0] == "dp"
        and (len(parts) == 2 or parts[2] in {"a", "b", "single"}),
        "Unknown version bank " + reference,
    )
    sources = document.get("version-info", {}).get("dp", {})
    require(parts[1] in sources, "Dangling version source " + reference)
    source = sources[parts[1]]
    length = version_format(definitions, source["format"])["length"]
    return source, parts[-1] if len(parts) == 3 else None, length


def banks(source, layout, anchor=None):
    at = source["at"]
    if set(at) <= {"a", "b", "single"}:
        return at
    require(all(k.startswith("0x") for k in at), "Unknown version bank")
    if anchor is None:
        require(layout["size"] in at, "Dangling version capacity")
        return at[layout["size"]]
    _, start, end = anchor
    candidates = [
        b
        for b in at.values()
        if any(isinstance(p, str) and start <= int(p, 16) < end for p in b.values())
    ]
    require(len(candidates) == 1, "Ambiguous version capacity anchor")
    return candidates[0]


def expand_regions(source, layout, document, definitions):
    expanded = copy.deepcopy(source)
    for region in expanded.get("regions", []):
        if "range-from" not in region:
            continue
        declared, bank, length = declaration(
            document, definitions, region.pop("range-from")
        )
        positions = banks(declared, layout)
        require(bank in positions, "Dangling version bank")
        position = positions[bank]
        require(isinstance(position, str), "Region version position must be absolute")
        start, end = int(position, 16), int(position, 16) + length
        adjacent = [
            r
            for r in source["regions"]
            if "range-from" not in r
            and r["space"] == region["space"]
            and r.get("parent") == region.get("parent")
        ]
        require(
            any(int(r["end"], 16) == start for r in adjacent)
            and any(int(r["start"], 16) == end for r in adjacent),
            "Version range disagrees with adjacent regions",
        )
        region.update(start=hx(start), end=hx(end))
    return expanded


def location(reference, use, layout, document, definitions, anchor=None, group=False):
    source, bank, length = declaration(document, definitions, reference)
    positions = banks(source, layout, anchor)
    require(bank in positions, "Dangling version bank")
    position = positions[bank]
    space = use["space"]
    regions = {r["id"]: r for r in layout["regions"]}
    if isinstance(position, str):
        start = int(position, 16)
        result = {"space": space, "start": hx(start), "end": hx(start + length)}
    else:
        region = regions.get(position["region"])
        require(region is not None, "Dangling version region")
        start = int(region["start"], 16) + int(position["offset"], 16)
        require(start + length <= int(region["end"], 16), "Version outside region")
        result = {"space": space, **position, "length": hx(length)}
    inputs = {i["id"]: i for i in layout["inputs"]}
    if space in inputs:
        inp = inputs[space]
        bound = (
            inp.get("min-length")
            if inp.get("too-long") == "coverage-warning"
            else inp.get("max-length")
        )
        known = (
            min(int(s, 16) for s in inp["sizes"])
            if inp.get("sizes")
            else int(bound, 16)
            if bound is not None
            else None
        )
        if (layout.get("source-envelope", {}).get("input") == space
                and not inp.get("sizes") and inp.get("too-long") == "coverage-warning"):
            # Capacity-free inputs may omit optional metadata; its declared anchor stays in the template.
            known = int(layout["size"], 16)
        require(
            known is None or start + length <= known, "Version outside input length"
        )
    require(
        anchor is None or anchor[1] <= start and start + length <= anchor[2],
        "Version outside selected anchor",
    )
    if "region" in use:
        region = regions.get(use["region"])
        require(
            region is not None
            and int(region["start"], 16) <= start
            and start + length <= int(region["end"], 16),
            "Version outside anchor region",
        )
        result = {
            "space": space,
            "region": use["region"],
            "offset": hx(start - int(region["start"], 16)),
            "length": hx(length),
        }
    if group and document.get("region-containment") != "loose":
        carriers = [
            r["id"]
            for r in regions.values()
            if int(r["start"], 16) == start and int(r["end"], 16) == start + length
        ]
        require(len(carriers) == 1, "Missing version carrier region")
        result["within"] = carriers[0]
    return result


def expand_layout(layout, document, definitions):
    expanded = expand_regions(layout, layout, document, definitions)
    for field in expanded.get("fields", []):
        if "version" in field:
            reference = field["version"]
            if len(reference.split(".")) == 2:
                source, _, _ = declaration(document, definitions, reference)
                at = {
                    "kind": "group",
                    "locations": [
                        {
                            "id": "dp-" + bank,
                            "at": location(
                                reference + "." + bank,
                                field,
                                expanded,
                                document,
                                definitions,
                                group=True,
                            ),
                        }
                        for bank in banks(source, layout)
                    ],
                }
                definition = "field-version-info-dp-tp"
            else:
                at = location(reference, field, expanded, document, definitions)
                definition = "dpcmi"
            for key in ["version", "space", "region"]:
                field.pop(key, None)
            field.update(definition=definition, at=at)
            field.setdefault("required", False)
        elif (
            isinstance(field.get("at"), dict) and field["at"].get("kind") == "selected"
        ):
            for case in field["at"]["cases"]:
                result = case["result"]
                if "version" in result:
                    case["result"] = location(
                        result["version"],
                        result,
                        expanded,
                        document,
                        definitions,
                        addressed(
                            case["anchor"], {r["id"]: r for r in expanded["regions"]}
                        ),
                    )
    return expanded


def add_rejections(reject):
    """Use the checker's existing negative-case runner for the new vocabulary."""
    file, layout = "ic/nt51929.yaml", "nt51929-ab-merge-512k-ab-merge-ic-count1"

    def source(tree):
        return tree.documents[file]["version-info"]["dp"]["initial-code"]

    def region(tree):
        return next(
            r
            for facts in tree.parts["parts/nt51929.facts.yaml"]["fact-sets"]
            for r in facts.get("regions", [])
            if r.get("range-from") == "dp.initial-code.a"
        )

    def check(tree):
        tree.layout(file, layout)

    reject(
        "version unknown format",
        lambda t: source(t).update(format="missing"),
        check,
        "Dangling version format",
    )
    reject(
        "version unknown bank",
        lambda t: region(t).update({"range-from": "dp.initial-code.c"}),
        check,
        "Unknown version bank",
    )
    reject(
        "version undeclared source",
        lambda t: region(t).update({"range-from": "dp.missing.a"}),
        check,
        "Dangling version source",
    )
    reject(
        "version decoder layout",
        lambda t: t.defs["initial-code-version"]["fields"]["major"][0].update(byte=0),
        check,
        "Unsupported version format decoder",
    )
    reject(
        "version adjacent boundaries",
        lambda t: source(t)["at"].update(a="0x401B"),
        check,
        "Version range disagrees with adjacent regions",
    )

    def shorten_input(tree):
        declared = next(
            i
            for facts in tree.parts["parts/nt51929.facts.yaml"]["fact-sets"]
            for i in facts.get("inputs", [])
            if i["id"] == "dp-ab-input"
        )
        declared["sizes"] = ["0x4401B"]

    reject("version input length", shorten_input, check, "Version outside input length")

    def move_selected(tree):
        tree.documents["ic/nt51951.yaml"]["version-info"]["dp"]["initial-code"]["at"][
            "a"
        ] = "0x6016"

    reject(
        "version selected anchor",
        move_selected,
        lambda t: t.layout("ic/nt51951.yaml", "nt51951-standard-merge-512k"),
        "Version outside selected anchor",
    )


def compare_base(base):
    """Compare every compiled declaration, including tool contracts, with a Git base."""
    import subprocess
    from pathlib import Path
    from tempfile import TemporaryDirectory

    from check_ic_files import Tree, differences

    repository = Path(__file__).resolve().parents[1]
    root = repository / "profiles/ic-files"
    current = Tree(root)
    paths = subprocess.run(
        ["git", "ls-tree", "-r", "--name-only", base, "--", "profiles/ic-files"],
        cwd=repository,
        check=True,
        capture_output=True,
        text=True,
    ).stdout.splitlines()

    def snapshot(tree):
        result = {}
        for path, document in tree.documents.items():
            if not path.startswith("ic/"):
                continue
            result[path] = {
                k: copy.deepcopy(v)
                for k, v in document.items()
                if k not in {"layouts", "physical-maps", "version-info"}
            }
            result[path]["layouts"] = {}
            physical = {m["id"]: m for m in document.get("physical-maps", [])}
            for raw in document["layouts"]:
                layout = copy.deepcopy(tree.layout(path, raw["id"]))
                layout.pop("include", None)
                layout["regions"] = {r["id"]: r for r in layout["regions"]}
                layout["fields"] = {
                    f["id"]: {
                        "definition": f["definition"],
                        "definition-id": f.get("definition-id"),
                        "resolved": tree.located(f),
                    }
                    for f in layout["fields"]
                }
                if "physical-map" in layout:
                    model = expand_regions(
                        physical[layout["physical-map"]], raw, document, tree.defs
                    )
                    layout["physical-regions"] = {r["id"]: r for r in model["regions"]}
                result[path]["layouts"][raw["id"]] = layout
        result["rules"] = {
            p: d for p, d in tree.documents.items() if p.startswith("rules/")
        }
        result["routes"] = {
            p: d for p, d in tree.documents.items() if p.startswith("catalog/")
        }
        result["tools"] = tree.tools
        result["invocations"] = tree.invocations
        return result

    with TemporaryDirectory(prefix="nfc-version-compare-") as temporary:
        previous_root = Path(temporary)
        for path in paths:
            relative = Path(path).relative_to("profiles/ic-files")
            if relative.parts[0] not in {
                "ic",
                "parts",
                "definitions",
                "rules",
                "tools",
                "catalog",
                "schema",
            } or not path.endswith((".yaml", ".yml", ".json")):
                continue
            raw = subprocess.run(
                ["git", "show", f"{base}:{path}"],
                cwd=repository,
                check=True,
                capture_output=True,
            ).stdout
            target = previous_root / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(raw)
        before = snapshot(Tree(previous_root))
    after = snapshot(current)
    delta = differences(before, after)
    require(
        not delta, "Expanded model changed:\n" + "\n".join(str(d) for d in delta[:30])
    )
    count = sum(len(v["layouts"]) for p, v in after.items() if p.startswith("ic/"))
    print(
        f"PASS version authoring model equivalence: {count} layouts; every located field, physical region, IC fact, rule, route, tool and resolved invocation; base {base}"
    )


if __name__ == "__main__":
    import argparse

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--compare-base", required=True)
    compare_base(parser.parse_args().compare_base)
