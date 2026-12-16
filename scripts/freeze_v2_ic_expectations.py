# Copyright (c) 2026. All rights reserved.
"""Freeze the retired V2 inputs consumed by the IC declaration cross-checks."""

from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[1]
BASE = "f03e79a38d4e1e837e11a3bf5468fb23d0848585"
PREFIX = "profiles/built-in/"
OUTPUT = ROOT / "scripts/ic_files_v2_frozen.json"


def generate():
    """Read immutable Git objects; never consult candidate IC declarations."""
    def show(path):
        return subprocess.run(
            ["git", "show", f"{BASE}:{path}"], cwd=ROOT,
            capture_output=True, check=True,
        ).stdout

    paths = subprocess.run(
        ["git", "ls-tree", "-r", "--name-only", BASE, PREFIX], cwd=ROOT,
        capture_output=True, check=True,
    ).stdout.decode("utf-8").splitlines()
    documents, hashes = {}, {}
    for path in sorted(paths):
        if not path.endswith(".json") or not any(
            folder in path for folder in ("/profiles/", "/families/")
        ):
            continue
        raw = show(path)
        document = json.loads(raw)
        if "/profiles/" in path:
            # No check consumes the schema or composition discriminator.
            document = {key: value for key, value in document.items()
                        if key not in {"schemaVersion", "compositionKind"}}
        else:
            # Metadata envelopes compare complete family facts and the original hash.
            hashes[path.removeprefix(PREFIX)] = hashlib.sha256(raw).hexdigest()
        documents[path.removeprefix(PREFIX)] = document
    trust = json.loads(show(PREFIX + "package-trust-index.json"))
    bundles = [{key: value for key, value in bundle.items() if key in {
        "bundleDirectory", "runtimeRegistrations", "metadataProviderFamilies",
        "familyDisclosureFamilies",
    }} for bundle in trust["bundles"]]
    frozen = {
        "source": {"base": BASE, "command": "python scripts/freeze_v2_ic_expectations.py"},
        "documents": documents,
        "familyHashes": hashes,
        "bundles": bundles,
    }
    return (json.dumps(frozen, ensure_ascii=False, sort_keys=True, indent=2) + "\n").encode("utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    args.output.write_bytes(generate())


if __name__ == "__main__":
    main()
