# Copyright (c) 2026 MSP/FW3. All rights reserved.
"""Validate embedded inputs through the existing formatter and emit its receipt."""

from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import sys
import tempfile
from types import SimpleNamespace

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
import ic_files  # noqa: E402


SCHEMAS = {f"schema/{kind}.schema.json" for kind in
           ("ic", "part", "rule", "definition", "tool", "override")}
FOLDERS = {"ic", "parts", "rules", "definitions", "tools"}
VERSION_CONFIG = Path(__file__).resolve().parents[2] / "scripts/ic_files_refs.json"


def loader_version(config: Path) -> str:
    version = json.loads(config.read_text(encoding="utf-8"))["loaderSemanticVersion"]
    if not isinstance(version, str) or not version or "\n" in version or "\r" in version:
        raise ic_files.FormatError(config, 1, "loaderSemanticVersion must be one nonempty line")
    expected = json.loads(VERSION_CONFIG.read_text(encoding="utf-8"))["loaderSemanticVersion"]
    if version != expected:
        raise ic_files.FormatError(config, 1,
                                   f"unsupported loader semantic version: expected {expected!r}, actual {version!r}")
    return version


def write_loader_version(output: Path) -> None:
    version = loader_version(VERSION_CONFIG)
    payload = ("// Copyright (c) 2026 MSP/FW3. All rights reserved.\n"
               "// Generated from scripts/ic_files_refs.json; do not edit.\n"
               "namespace NvtFwCombiner.Infrastructure.IcFiles;\n"
               "internal sealed partial class BuiltInIcTreeSource\n{\n"
               f"    internal const string LoaderSemanticVersion = {json.dumps(version)};\n"
               "}\n").encode("utf-8")
    output.parent.mkdir(parents=True, exist_ok=True)
    if not output.exists() or output.read_bytes() != payload:
        output.write_bytes(payload)


def generate(root: Path, output: Path) -> dict:
    root = root.resolve()
    files: dict[str, bytes] = {}
    for path in sorted(root.rglob("*")):
        if path.is_symlink():
            raise ValueError("IC resource symlinks are forbidden")
        if not path.is_file():
            continue
        relative = path.relative_to(root).as_posix()
        if relative not in SCHEMAS | {"ic-files.lock.yaml"} and not (
            relative.split("/")[0] in FOLDERS and path.suffix in {".yaml", ".yml"}
        ):
            raise ValueError(f"Unlisted resource kind: {relative}")
        files[relative] = path.read_bytes().decode("utf-8").replace("\r\n", "\n").encode("utf-8")
    if len({path.casefold() for path in files}) != len(files):
        raise ValueError("Case-colliding IC resources")
    if not SCHEMAS | {"ic-files.lock.yaml"} <= files.keys():
        raise ValueError("Missing schema or lock resource")
    config = Path(ic_files.__file__).with_name("ic_files_refs.json")
    version = loader_version(config)
    output.parent.mkdir(parents=True, exist_ok=True)
    # Work only on a normalized private copy. Never rewrite authoring inputs.
    with tempfile.TemporaryDirectory(prefix="ic-receipt-", dir=output.parent) as directory:
        normalized = Path(directory)
        for relative, raw in files.items():
            destination = normalized / relative
            destination.parent.mkdir(parents=True, exist_ok=True)
            destination.write_bytes(raw)
        if ic_files.format_tree(normalized, config, True) != 0:
            raise ValueError("IC lock, H1, dependency or canonical format mismatch")
    entries = ic_files.YamlDocument("ic-files.lock.yaml", files["ic-files.lock.yaml"]).root.plain()
    hashes = {entry["path"]: entry["sha256"] for entry in entries}
    if set(hashes) | SCHEMAS | {"ic-files.lock.yaml"} != files.keys():
        raise ValueError("IC lock inventory differs from embedded inputs")
    sources = {entry["path"]: SimpleNamespace(uses=entry["uses"]) for entry in entries}
    units: dict[str, str] = {}
    versions: set[int] = set()
    for path in hashes:
        document = ic_files.YamlDocument(path, files[path]).root.plain()
        schema_version = document["schema-version"]
        if type(schema_version) is not int:
            raise ValueError("IC schema version must be an integer")
        versions.add(schema_version)
        if path.startswith("ic/"):
            digest = ic_files.ic_unit_sha256(path, sources, hashes, version)
            for identity in document["ic"]:
                if identity in units:
                    raise ValueError("Duplicate IC identity")
                units[identity] = digest
    if versions != {1}:
        raise ValueError("Unsupported or mixed IC schema versions")
    # H3 over the union of all locked source closures uses the existing H3 owner.
    first = min(sources)
    union = dict(sources)
    union[first] = SimpleNamespace(uses=list(sources))
    receipt = {
        "TreeDigest": ic_files.ic_unit_sha256(first, union, hashes, version),
        "SchemaVersion": 1,
        "LoaderSemanticVersion": version,
        "Files": [{"Path": path, "Sha256": hashes.get(path) or hashlib.sha256(raw).hexdigest(),
                   "Locked": path in hashes} for path, raw in files.items()],
        "UnitHashes": units,
    }
    payload = (json.dumps(receipt, ensure_ascii=True, sort_keys=True, indent=2) + "\n").encode("utf-8")
    if not output.exists() or output.read_bytes() != payload:
        output.write_bytes(payload)
    return receipt


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--loader-version-output", type=Path)
    args = parser.parse_args()
    try:
        generate(args.root, args.output)
        if args.loader_version_output is not None:
            write_loader_version(args.loader_version_output)
        return 0
    except (OSError, UnicodeError, ValueError, ic_files.FormatError) as error:
        print(f"IC resource admission failed: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
