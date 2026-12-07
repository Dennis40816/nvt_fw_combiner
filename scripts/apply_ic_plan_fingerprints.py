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
        format_tree,
        replace_all,
        unique_pairs,
    )
except ImportError:
    from ic_files import (
        FormatError,
        YamlDocument,
        format_tree,
        replace_all,
        unique_pairs,
    )


ROOT = Path(__file__).resolve().parents[1]
PIN_VALUE = re.compile(rb'(?m)(^ *v2-plan-fingerprint: ")[0-9a-f]*("$)')


def apply_rows(
    log: str, root: Path, *, replace_stale: bool = False, route_id: str | None = None
) -> int:
    documents = {
        path: YamlDocument(path, path.read_bytes())
        for path in sorted((root / "catalog").glob("*.yaml"))
    }
    selections = {
        (route.value["route-id"].value, index): selection
        for document in documents.values()
        for route in document.root.value["routes"].value
        for index, selection in enumerate(route.value["selections"].value)
        if route_id is None or route.value["route-id"].value == route_id
    }
    if not selections:
        raise ValueError(f"Undeclared route: {route_id}")
    seen = set()
    for line in log.splitlines():
        start = line.find('{"RouteId":')
        if start < 0:
            continue
        row = json.loads(line[start:], object_pairs_hook=unique_pairs)
        if route_id is not None and row["RouteId"] != route_id:
            continue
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
        if document.raw != document.render()
    }
    for path, (before, after) in changes.items():
        if PIN_VALUE.sub(rb'\1\2', before) != PIN_VALUE.sub(rb'\1\2', after):
            raise ValueError(f"Non-pin YAML change; refusing to write: {path}")
    replace_all(changes)
    return format_tree(root, ROOT / "scripts/ic_files_refs.json", check=False)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "log",
        type=Path,
        help="Detailed console output from the fingerprint generator test",
    )
    parser.add_argument(
        "--route-id",
        help="Apply every selection of this route only; other routes remain unchanged",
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
            route_id=args.route_id,
        )
    except (FormatError, OSError, ValueError, KeyError, TypeError) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    raise SystemExit(main())
