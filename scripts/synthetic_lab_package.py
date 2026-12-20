"""Deterministic synthetic release ZIP writing for local lab generators."""

import hashlib
import zipfile
from pathlib import Path


def _checksum_document(files: dict[str, bytes], manifest: bytes) -> bytes:
    entries = [
        *[(path, hashlib.sha256(data).hexdigest()) for path, data in files.items()],
        ("RELEASE-MANIFEST.json", hashlib.sha256(manifest).hexdigest()),
    ]
    return "".join(
        f"{digest}  {path}\n" for path, digest in sorted(entries)
    ).encode("utf-8")


def write_package(
    path: Path, version: str, files: dict[str, bytes], manifest: bytes,
    timestamp: tuple[int, int, int, int, int, int],
) -> None:
    root = f"NvtFwCombiner-v{version}-win-x64"
    checksums = _checksum_document(files, manifest)
    with zipfile.ZipFile(path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        inventory = [
            ("RELEASE-MANIFEST.json", manifest),
            ("SHA256SUMS.txt", checksums),
            *sorted(files.items()),
        ]
        for relative, data in inventory:
            entry = zipfile.ZipInfo(f"{root}/{relative}", timestamp)
            entry.compress_type = zipfile.ZIP_DEFLATED
            entry.external_attr = 0o100644 << 16
            archive.writestr(entry, data)
