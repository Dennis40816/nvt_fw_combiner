# Copyright (c) 2026 MSP/FW3. All rights reserved.
"""Build-time resource contract tests; use the repository's fixed test-area preamble."""

import contextlib
import importlib.util
import io
import json
from pathlib import Path
import shutil
import sys
import tempfile
import unittest

sys.dont_write_bytecode = True
REPOSITORY = Path(__file__).resolve().parents[3]
spec = importlib.util.spec_from_file_location("build_receipt", REPOSITORY / "eng/ic-tree/build_receipt.py")
build_receipt = importlib.util.module_from_spec(spec)
spec.loader.exec_module(build_receipt)


class BuildReceiptTests(unittest.TestCase):
    def setUp(self):
        self.workspace = tempfile.TemporaryDirectory(prefix="nfc-ic-resource-")
        self.addCleanup(self.workspace.cleanup)
        self.root = Path(self.workspace.name) / "tree"
        self.output = Path(self.workspace.name) / "generated/receipt.json"
        shutil.copytree(REPOSITORY / "profiles/ic-files", self.root)

    def generate(self):
        with contextlib.redirect_stdout(io.StringIO()):
            return build_receipt.generate(self.root, self.output)

    def lock(self):
        return build_receipt.ic_files.YamlDocument(
            "ic-files.lock.yaml", (self.root / "ic-files.lock.yaml").read_bytes()).root.plain()

    def write_lock(self, entries):
        document = build_receipt.ic_files.YamlDocument("ic-files.lock.yaml", b"[]\n")
        document.root = build_receipt.ic_files.node_from(entries)
        (self.root / "ic-files.lock.yaml").write_bytes(document.render())

    def test_lf_and_crlf_have_identical_receipts(self):
        for path in self.root.rglob("*"):
            if path.is_file():
                path.write_bytes(path.read_bytes().replace(b"\r\n", b"\n"))
        lf = self.generate()
        for path in self.root.rglob("*"):
            if path.is_file():
                path.write_bytes(path.read_bytes().replace(b"\n", b"\r\n"))
        self.assertEqual(lf, self.generate())
        self.assertEqual(67, len(lf["Files"]))
        self.assertEqual(1, lf["SchemaVersion"])

    def test_missing_lock_entry_fails_build_admission(self):
        self.write_lock(self.lock()[1:])
        with self.assertRaises(ValueError):
            self.generate()

    def test_stale_lock_hash_fails_build_admission(self):
        entries = self.lock()
        entries[0]["sha256"] = "0" * 64
        self.write_lock(entries)
        with self.assertRaises(ValueError):
            self.generate()

    def test_stale_dependency_edges_fail_build_admission(self):
        entries = self.lock()
        entry = next(entry for entry in entries if entry["uses"])
        entry["uses"] = []
        self.write_lock(entries)
        with self.assertRaises(ValueError):
            self.generate()

    def test_extra_resource_fails_build_admission(self):
        (self.root / "unexpected.txt").write_text("unlisted", encoding="utf-8")
        with self.assertRaises(ValueError):
            self.generate()

    def test_missing_source_fails_build_admission(self):
        (self.root / self.lock()[0]["path"]).unlink()
        with self.assertRaises((ValueError, build_receipt.ic_files.FormatError)):
            self.generate()

    def test_missing_schema_fails_build_admission(self):
        (self.root / "schema/ic.schema.json").unlink()
        with self.assertRaises(ValueError):
            self.generate()

    def test_invalid_utf8_fails_build_admission(self):
        (self.root / self.lock()[0]["path"]).write_bytes(b"\xc3\x28")
        with self.assertRaises(UnicodeError):
            self.generate()

    def test_unit_digests_use_the_existing_h3_owner(self):
        receipt = self.generate()
        entries = self.lock()
        sources = {entry["path"]: build_receipt.SimpleNamespace(uses=entry["uses"]) for entry in entries}
        hashes = {entry["path"]: entry["sha256"] for entry in entries}
        version = json.loads((REPOSITORY / "scripts/ic_files_refs.json").read_text(encoding="utf-8"))["loaderSemanticVersion"]
        for path in self.root.joinpath("ic").glob("*.yaml"):
            relative = path.relative_to(self.root).as_posix()
            ids = build_receipt.ic_files.YamlDocument(relative, path.read_bytes()).root.plain()["ic"]
            digest = build_receipt.ic_files.ic_unit_sha256(relative, sources, hashes, version)
            for identity in ids:
                self.assertEqual(digest, receipt["UnitHashes"][identity])


if __name__ == "__main__":
    unittest.main()
