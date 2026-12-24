# Copyright (c) 2026. All rights reserved.
"""Apply IC catalog pins from GeneratePublishedV2PlanFingerprintRows output."""

from __future__ import annotations

import argparse
import json
from pathlib import Path
import re

try:
    from .ic_files import (
        FormatError,
        YamlDocument,
        built_beside,
        format_tree,
        replace_all,
        unique_pairs,
    )
except ImportError:
    from ic_files import (
        FormatError,
        YamlDocument,
        built_beside,
        format_tree,
        replace_all,
        unique_pairs,
    )


ROOT = Path(__file__).resolve().parents[1]
PIN_VALUE = re.compile(rb'(?m)(^ *v2-plan-fingerprint: ")[0-9a-f]*("$)')


def pin_changes(
    targets: Path, documents: dict[Path, YamlDocument]
) -> dict[Path, tuple[bytes, bytes]]:
    """The plan-fingerprint section, always last, of each <targets>/pins/<family>.yaml: every
    route whose selections use ic/<family>.yaml, as the catalog documents now state them."""
    changes = {}
    routes = [route for document in documents.values() for route in document.root.plain()["routes"]]
    for path in sorted((targets / "pins").glob("*.yaml")):
        own = f"ic/{path.stem}.yaml"
        lines = []
        for route in routes:
            pins = [s["v2-plan-fingerprint"] for s in route["selections"] if s["file"] == own]
            if not pins:
                continue
            if len(pins) != len(route["selections"]):
                raise ValueError(f"Route uses more than one IC file: {route['route-id']}")
            lines.append(f"  {route['route-id']}: {json.dumps(pins)}\n")
        before = path.read_bytes()
        head, section, _ = before.partition(b"\nplan-fingerprint:\n")
        if not section or not lines:
            raise ValueError(f"No plan-fingerprint section or no route for it: {path}")
        after = head + section + "".join(lines).encode("utf-8")
        if before != after:
            changes[path] = before, after
    return changes


def catalog_documents(root: Path) -> tuple[dict[Path, YamlDocument], set[Path]]:
    """Every catalog of the built tree in path order, and the paths that exist only in a build."""
    authored = {path: path.read_bytes() for path in (root / "catalog").glob("*.yaml")}
    built = {root / name: raw for name, raw in built_beside(root).items() if name.startswith("catalog/")}
    documents = {path: YamlDocument(path, raw) for path, raw in sorted({**authored, **built}.items())}
    return documents, set(built)


def apply_rows(
    log: str, root: Path, *, replace_stale: bool = False, targets: Path | None = None
) -> int:
    # Catalogs that exist only in a build take their pins from <targets>; they are not written.
    documents, built = catalog_documents(root)
    selections = {
        (route.value["route-id"].value, index): selection
        for document in documents.values()
        for route in document.root.value["routes"].value
        for index, selection in enumerate(route.value["selections"].value)
    }
    seen = set()
    for line in log.splitlines():
        start = line.find('{"RouteId":')
        if start < 0:
            continue
        row = json.loads(line[start:], object_pairs_hook=unique_pairs)
        key = row["RouteId"], row["SelectionIndex"]
        if key in seen or key not in selections:
            raise ValueError(f"Duplicate or undeclared selection: {key}")
        seen.add(key)
        selection = selections[key].value
        for field, printed in (
            ("file", "File"),
            ("binding", "Binding"),
            ("layout", "Layout"),
            ("plan", "Plan"),
        ):
            if selection[field].value != row[printed]:
                raise ValueError(f"Selection identity differs: {key}, {field}")
        pin = row["V2PlanFingerprint"]
        if (
            row["Status"] != "PASS"
            or not isinstance(pin, str)
            or not re.fullmatch(r"[0-9a-f]{64}", pin)
        ):
            raise ValueError(f"V2 comparison did not pass: {key}: {row['Detail']}")
        current = selection["v2-plan-fingerprint"]
        if current.value and current.value != pin and not replace_stale:
            raise ValueError(f"Existing pin differs; refusing to overwrite: {key}")
        current.value = pin
    if seen != selections.keys():
        raise ValueError(
            f"Incomplete generator output: {len(seen)} of {len(selections)} selections"
        )
    changes = {
        path: (document.raw, document.render())
        for path, document in documents.items()
        if path not in built and document.raw != document.render()
    }
    for path, (before, after) in changes.items():
        if PIN_VALUE.sub(rb'\1\2', before) != PIN_VALUE.sub(rb'\1\2', after):
            raise ValueError(f"Non-pin YAML change; refusing to write: {path}")
    pins = {} if targets is None else pin_changes(targets, documents)
    replace_all({**changes, **pins})
    return format_tree(root, ROOT / "scripts/ic_files_refs.json", check=False)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "log",
        type=Path,
        help="Detailed console output from the fingerprint generator test",
    )
    parser.add_argument(
        "--replace-stale",
        action="store_true",
        help="Replace existing pins after reviewing the cause of each V2 plan change",
    )
    args = parser.parse_args()
    try:
        return apply_rows(
            args.log.read_text(encoding="utf-8-sig"),
            ROOT / "profiles/ic-files",
            replace_stale=args.replace_stale,
            targets=ROOT / "profiles/ic-targets",
        )
    except (FormatError, OSError, ValueError, KeyError, TypeError) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    raise SystemExit(main())
