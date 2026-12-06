# Copyright (c) 2026. All rights reserved.
"""Helpers for one NFC user-script invocation. This module provides no sandbox."""

import json
from pathlib import Path
import sys

_folder = Path(sys.argv[1]).resolve().parent
_request = json.loads((_folder / "request.json").read_text(encoding="utf-8"))
if _request["protocolVersion"] != 1:
    raise ValueError("Unsupported NFC user-script protocol")
_work = bytearray((_folder / "work.bin").read_bytes())
_warnings = []


def input_bytes(name):
    """Read an original staged input by its exact protocol slot/binding name."""
    for item in _request["inputs"]:
        if item["slot"] == name:
            return (_folder / item["path"]).read_bytes()
    raise KeyError(f"Unknown input binding: {name}")


def output(name):
    """Return the current work image as a fixed-length view; the host audits writes."""
    if name != _request["outputKeyword"]:
        raise KeyError(f"Unknown output keyword: {name}; expected work")
    return memoryview(_work)


def region(name):
    """Return a bounded memoryview; hidden regions fail and read-only views reject writes."""
    item = next((entry for entry in _request["regions"] if entry["name"] == name), None)
    if item is None or item["access"] == "hidden":
        raise KeyError(name)
    if item["addressSpace"] != "work" or not 0 <= item["start"] < item["end"] <= len(_work):
        raise ValueError("Region is outside the work address space")
    view = memoryview(_work)[item["start"] : item["end"]]
    if item["access"] == "read-only":
        return view.toreadonly()
    if item["access"] != "write":
        raise ValueError("Unsupported region access")
    return view


def field(name):
    """Return the caller-decoded field value, including None when unavailable."""
    for item in _request["fields"]:
        if item["name"] == name:
            return item["value"]
    raise KeyError(name)


def warn(message, region=None):
    """Append a warning, optionally attached to a declared region."""
    if not isinstance(message, str) or not message.strip():
        raise ValueError("Warning message must be a non-empty string")
    warning = {"message": message}
    if region is not None:
        if region not in {entry["name"] for entry in _request["regions"]}:
            raise KeyError(region)
        warning["region"] = region
    _warnings.append(warning)


def save():
    """Persist work.bin and result.json. The host independently audits all writes."""
    result = json.dumps({"warnings": _warnings, "notes": []}, ensure_ascii=False).encode("utf-8")
    if len(result) > 64 * 1024:
        raise ValueError("result.json exceeds 64 KB")
    (_folder / "work.bin").write_bytes(_work)
    (_folder / "result.json").write_bytes(result)
