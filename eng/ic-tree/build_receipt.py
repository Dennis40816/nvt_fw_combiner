# Copyright (c) 2026 MSP/FW3. All rights reserved.
"""Validate embedded inputs through the existing formatter and emit its receipt."""

from __future__ import annotations

import argparse
import contextlib
from dataclasses import replace
import hashlib
import io
import json
from pathlib import Path
import sys
import tempfile

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
sys.path.insert(1, str(Path(__file__).resolve().parents[2]))  # the target reader is in the scripts package
import ic_files  # noqa: E402


SCHEMAS = {f"schema/{kind}.schema.json" for kind in
           ("ic", "part", "rule", "definition", "tool", "override", "routes")}
FOLDERS = {"ic", "parts", "rules", "definitions", "tools", "catalog"}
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
               "// Generated from scripts/ic_files_refs.json; do not edit.\n\n"
               "namespace NvtFwCombiner.Infrastructure.IcFiles;\n\n"
               "internal sealed partial class BuiltInIcTreeSource\n{\n"
               f"    internal const string LoaderSemanticVersion = {json.dumps(version)};\n"
               "    internal const int ReceiptSchemaVersion = 1;\n"
               "}\n").encode("utf-8")
    output.parent.mkdir(parents=True, exist_ok=True)
    if not output.exists() or output.read_bytes() != payload:
        output.write_bytes(payload)


def take_target_documents(staged: Path, targets: Path, config: Path) -> dict:
    """Write the documents generated from ``targets`` over the staged copy and lock it again."""
    from scripts import ic_targets

    for relative, value in ic_targets.built_documents(staged, targets).items():
        path = staged / relative
        # Keep the file's own header lines: a document with the same value then keeps its bytes.
        document = ic_files.YamlDocument(relative, path.read_bytes())
        document.root = ic_files.node_from(value)
        path.write_bytes(document.render())
    with contextlib.redirect_stdout(io.StringIO()):  # formatting reports every file it rewrites
        return ic_files.prepare_tree(staged, config, False)


def generate(root: Path, output: Path, embedded_output: Path | None = None) -> dict:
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
        sources = ic_files.prepare_tree(normalized, config, True)
        if sources is None:
            raise ValueError("IC lock, H1, dependency or canonical format mismatch")
        # A tree next to target files is built from them for the families they describe. The
        # authored tree has passed its lock and format checks above; only the copy changes.
        targets = root.parent / "ic-targets"
        if targets.is_dir():
            sources = take_target_documents(normalized, targets, config)
            files["ic-files.lock.yaml"] = (normalized / "ic-files.lock.yaml").read_bytes()
    entries = ic_files.YamlDocument("ic-files.lock.yaml", files["ic-files.lock.yaml"]).root.plain()
    hashes = {entry["path"]: entry["sha256"] for entry in entries}
    if set(hashes) | SCHEMAS | {"ic-files.lock.yaml"} != files.keys():
        raise ValueError("IC lock inventory differs from embedded inputs")
    units: dict[str, str] = {}
    versions: set[int] = set()
    for path, source in sources.items():
        files[path] = source.document.render()
        document = source.document.root.plain()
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
    union[first] = replace(sources[first], uses=set(sources))
    receipt = {
        "TreeDigest": ic_files.ic_unit_sha256(first, union, hashes, version),
        "SchemaVersion": 1,
        "LoaderSemanticVersion": version,
        "Files": [{"Path": path, "Length": len(files[path]),
                   "RawSha256": hashlib.sha256(files[path]).hexdigest(),
                   "Sha256": hashes.get(path) or hashlib.sha256(files[path]).hexdigest(),
                   "Locked": path in hashes} for path in sorted(files)],
        "UnitHashes": units,
    }
    payload = (json.dumps(receipt, ensure_ascii=True, sort_keys=True, indent=2) + "\n").encode("utf-8")
    if not output.exists() or output.read_bytes() != payload:
        output.write_bytes(payload)
    if embedded_output is not None:
        embedded_output.mkdir(parents=True, exist_ok=True)
        for path in embedded_output.rglob("*"):
            if path.is_symlink():
                raise ValueError("Generated IC resource symlinks are forbidden")
            if path.is_file() and path.relative_to(embedded_output).as_posix() not in files:
                raise ValueError("Stale generated IC resource; clean the build output before generation")
        for relative, raw in files.items():
            destination = embedded_output / relative
            destination.parent.mkdir(parents=True, exist_ok=True)
            if not destination.exists() or destination.read_bytes() != raw:
                destination.write_bytes(raw)
    return receipt


def check(root: Path, output: Path | None, version_output: Path | None,
          embedded_output: Path | None = None) -> None:
    """Regenerate in private staging and compare with the optional build outputs."""
    with tempfile.TemporaryDirectory(prefix="ic-receipt-check-") as directory:
        staging = Path(directory)
        first, second = staging / "first.json", staging / "second.json"
        first_version, second_version = staging / "first.g.cs", staging / "second.g.cs"
        first_files = staging / "first-files"
        generate(root, first, first_files)
        write_loader_version(first_version)
        # Matching both existing outputs with one regeneration already proves reproducibility.
        if output is None or embedded_output is None:
            generate(root, second)
            write_loader_version(second_version)
            if first.read_bytes() != second.read_bytes() or first_version.read_bytes() != second_version.read_bytes():
                raise ValueError("IC receipt generation is not deterministic")
        for existing, regenerated in ((output, first), (version_output, first_version)):
            if existing is not None and existing.read_bytes() != regenerated.read_bytes():
                raise ValueError("IC generated output differs from independently regenerated sources")
        if embedded_output is not None:
            expected = {path.relative_to(first_files).as_posix(): path.read_bytes()
                        for path in first_files.rglob("*") if path.is_file()}
            actual = {path.relative_to(embedded_output).as_posix(): path.read_bytes()
                      for path in embedded_output.rglob("*") if path.is_file()}
            if actual != expected:
                raise ValueError("Embedded IC resources differ from independently regenerated sources")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, required=True)
    parser.add_argument("--output", type=Path)
    parser.add_argument("--loader-version-output", type=Path)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--embedded-output", type=Path)
    args = parser.parse_args()
    try:
        if args.check:
            check(args.root, args.output, args.loader_version_output, args.embedded_output)
            return 0
        if args.output is None:
            parser.error("--output is required unless --check is used")
        generate(args.root, args.output, args.embedded_output)
        if args.loader_version_output is not None:
            write_loader_version(args.loader_version_output)
        return 0
    except (OSError, UnicodeError, ValueError, ic_files.FormatError) as error:
        print(f"IC resource admission failed: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
