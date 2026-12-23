# Copyright (c) 2026 MSP/FW3. All rights reserved.
"""Build-time resource contract tests; use the repository's fixed test-area preamble."""

import contextlib
import hashlib
import importlib.util
import io
import json
from pathlib import Path
import shutil
import sys
import tempfile
from types import SimpleNamespace
import unittest
from unittest import mock

sys.dont_write_bytecode = True
REPOSITORY = Path(__file__).resolve().parents[2]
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
        self.assertEqual(88, len(lf["Files"]))
        self.assertEqual(1, lf["SchemaVersion"])
        self.assertEqual(build_receipt.loader_version(build_receipt.VERSION_CONFIG), lf["LoaderSemanticVersion"])

    def test_expansion_preserves_every_embedded_path_and_byte(self):
        # Expanded UTF-8/LF tree including the lock, schemas, customizations and vendor options,
        # minus item 44 General Replace, with the item 46 rename, item 45 Standard Merge FF fill, and the NT51951 256 KiB route removed (item 92).
        embedded = Path(self.workspace.name) / "embedded"
        build_receipt.generate(self.root, self.output, embedded)
        files = sorted((p.relative_to(embedded).as_posix(), p.read_bytes())
                       for p in embedded.rglob("*") if p.is_file())
        payload = b"".join(name.encode() + b"\0" + raw + b"\0" for name, raw in files)
        self.assertEqual("e0ff9f2a06f35903d4728e452bda35fa415d0ee9606ae2ef85b81647fba22059",
                         hashlib.sha256(payload).hexdigest())

    def test_unknown_source_loader_version_stops_before_embedding(self):
        path = self.root / "ic/nt51929.yaml"
        path.write_bytes(path.read_bytes().replace(b"loader-version: 2", b"loader-version: 3"))
        with self.assertRaisesRegex(build_receipt.ic_files.FormatError,
                                    "unsupported IC source loader version"):
            self.generate()
        self.assertFalse(self.output.exists())

    def test_regeneration_into_a_new_output_is_byte_equal(self):
        self.generate()
        original = self.output.read_bytes()
        self.output = self.output.with_name("regenerated.json")

        self.generate()

        self.assertEqual(original, self.output.read_bytes())

    def test_one_crlf_file_preserves_normalized_hash_and_receipt_bytes(self):
        path = self.root / "ic/nt51917.yaml"
        lf = path.read_bytes().replace(b"\r\n", b"\n")
        path.write_bytes(lf)
        original = self.generate()
        receipt_bytes = self.output.read_bytes()
        crlf = lf.replace(b"\n", b"\r\n")
        self.assertNotEqual(lf, crlf)
        path.write_bytes(crlf)
        self.output = self.output.with_name("crlf.json")

        actual = self.generate()

        self.assertEqual(original, actual)
        self.assertEqual(receipt_bytes, self.output.read_bytes())
        self.assertEqual(crlf, path.read_bytes())

    def test_duplicate_ic_identity_across_two_files_fails_admission(self):
        shutil.copyfile(self.root / "ic/nt51917.yaml", self.root / "ic/duplicate.yaml")

        with self.assertRaisesRegex(build_receipt.ic_files.FormatError, "duplicate id .* in ic"):
            self.generate()
        self.assertFalse(self.output.exists())

    def test_file_symlink_in_tree_fails_admission(self):
        link = self.root / "ic/link.yaml"
        try:
            link.symlink_to(self.root / "ic/nt51917.yaml")
        except (OSError, NotImplementedError) as error:
            self.skipTest(f"Operating system refused file symlink creation: {error}")

        with self.assertRaisesRegex(ValueError, "IC resource symlinks are forbidden"):
            self.generate()
        self.assertFalse(self.output.exists())

    def test_directory_symlink_in_tree_fails_admission(self):
        link = self.root / "linked"
        try:
            link.symlink_to(self.root / "ic", target_is_directory=True)
        except (OSError, NotImplementedError) as error:
            self.skipTest(f"Operating system refused directory symlink creation: {error}")

        with self.assertRaisesRegex(ValueError, "IC resource symlinks are forbidden"):
            self.generate()
        self.assertFalse(self.output.exists())

    def test_invalid_loader_semantic_version_fails_existing_formatter_admission(self):
        config = self.write_version_config("wrong\nversion")

        with mock.patch.object(build_receipt.ic_files, "__file__", str(config)):
            with self.assertRaisesRegex(build_receipt.ic_files.FormatError,
                                        "loaderSemanticVersion must be one nonempty line"):
                self.generate()
        self.assertFalse(self.output.exists())

    def test_unsupported_nonempty_loader_version_is_refused_with_both_versions(self):
        for version in ("0", "2", "unsupported-loader-version"):
            with self.subTest(version=version):
                config = self.write_version_config(version)
                with mock.patch.object(build_receipt.ic_files, "__file__", str(config)):
                    with self.assertRaises(build_receipt.ic_files.FormatError) as refusal:
                        self.generate()
                self.assertIn("expected '1'", str(refusal.exception))
                self.assertIn(f"actual {version!r}", str(refusal.exception))
                self.assertFalse(self.output.exists())

    def test_tree_digest_matches_shared_csharp_vector_including_unicode_scalar_order(self):
        vector = json.loads((REPOSITORY / "tests/NvtFwCombiner.Infrastructure.Tests/IcFiles/tree-digest-vector.json").read_text(encoding="utf-8"))
        hashes = vector["Hashes"]
        first = next(iter(hashes))
        sources = {path: SimpleNamespace(uses=list(hashes)) for path in hashes}

        actual = build_receipt.ic_files.ic_unit_sha256(first, sources, hashes, vector["LoaderSemanticVersion"])

        self.assertEqual(vector["Digest"], actual)

    def write_version_config(self, version):
        config = json.loads((REPOSITORY / "scripts/ic_files_refs.json").read_text(encoding="utf-8"))
        config["loaderSemanticVersion"] = version
        destination = Path(self.workspace.name) / "formatter/ic_files_refs.json"
        destination.parent.mkdir(parents=True, exist_ok=True)
        destination.write_text(json.dumps(config), encoding="utf-8")
        return destination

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
        sources = {entry["path"]: SimpleNamespace(uses=entry["uses"]) for entry in entries}
        hashes = {entry["path"]: entry["sha256"] for entry in entries}
        version = json.loads((REPOSITORY / "scripts/ic_files_refs.json").read_text(encoding="utf-8"))["loaderSemanticVersion"]
        for path in self.root.joinpath("ic").glob("*.yaml"):
            relative = path.relative_to(self.root).as_posix()
            ids = build_receipt.ic_files.YamlDocument(relative, path.read_bytes()).root.plain()["ic"]
            digest = build_receipt.ic_files.ic_unit_sha256(relative, sources, hashes, version)
            for identity in ids:
                self.assertEqual(digest, receipt["UnitHashes"][identity])

    def test_receipt_lengths_and_raw_hashes_match_actual_canonical_embedded_files(self):
        embedded = Path(self.workspace.name) / "embedded"
        receipt = build_receipt.generate(self.root, self.output, embedded)
        for entry in receipt["Files"]:
            with self.subTest(path=entry["Path"]):
                raw = (embedded / entry["Path"]).read_bytes()
                self.assertEqual(len(raw), entry["Length"])
                self.assertEqual(build_receipt.hashlib.sha256(raw).hexdigest(), entry["RawSha256"])
                self.assertNotIn(b"\r\n", raw)
        self.assertEqual(sorted(entry["Path"] for entry in receipt["Files"]),
                         [entry["Path"] for entry in receipt["Files"]])

    def test_check_compares_one_generation_with_all_existing_build_products(self):
        version = self.output.with_suffix(".g.cs")
        embedded = Path(self.workspace.name) / "embedded"
        build_receipt.generate(self.root, self.output, embedded)
        build_receipt.write_loader_version(version)
        with mock.patch.object(build_receipt, "generate", wraps=build_receipt.generate) as generate:
            build_receipt.check(self.root, self.output, version, embedded)
        self.assertEqual(1, generate.call_count)

    def test_check_generates_twice_when_it_lacks_an_existing_output(self):
        self.generate()
        with mock.patch.object(build_receipt, "generate", wraps=build_receipt.generate) as generate:
            build_receipt.check(self.root, self.output, None)
        self.assertEqual(2, generate.call_count)

    def test_check_refuses_changed_receipt_without_rewriting_it(self):
        self.generate()
        altered = self.output.read_bytes() + b" "
        self.output.write_bytes(altered)
        with self.assertRaisesRegex(ValueError, "differs from independently regenerated"):
            build_receipt.check(self.root, self.output, None)
        self.assertEqual(altered, self.output.read_bytes())

    def test_check_refuses_reordered_receipt_rows(self):
        receipt = self.generate()
        receipt["Files"].reverse()
        self.output.write_text(json.dumps(receipt), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "differs from independently regenerated"):
            build_receipt.check(self.root, self.output, None)

    def test_check_refuses_stale_generated_loader_version(self):
        self.generate()
        version = self.output.with_suffix(".g.cs")
        version.write_text("stale", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "differs from independently regenerated"):
            build_receipt.check(self.root, self.output, version)

    def test_check_refuses_changed_staged_resource(self):
        embedded = Path(self.workspace.name) / "embedded"
        build_receipt.generate(self.root, self.output, embedded)
        (embedded / "schema/ic.schema.json").write_bytes(b"changed")
        with self.assertRaisesRegex(ValueError, "Embedded IC resources differ"):
            build_receipt.check(self.root, self.output, None, embedded)

    def test_generation_refuses_stale_staging_without_deleting_the_extra_file(self):
        embedded = Path(self.workspace.name) / "embedded"
        build_receipt.generate(self.root, self.output, embedded)
        extra = embedded / "unexpected.txt"
        extra.write_bytes(b"preserved")
        with self.assertRaisesRegex(ValueError, "Stale generated IC resource"):
            build_receipt.generate(self.root, self.output, embedded)
        self.assertEqual(b"preserved", extra.read_bytes())

    def test_a_tree_next_to_target_files_embeds_their_documents(self):
        from scripts import ic_targets

        names = ("ic-files.lock.yaml", "ic/nt51929.yaml")
        authored = {name: (self.root / name).read_bytes() for name in names}
        alone, beside = Path(self.workspace.name) / "alone", Path(self.workspace.name) / "beside"
        build_receipt.generate(self.root, self.output, alone)
        shutil.copytree(REPOSITORY / "profiles/ic-targets", Path(self.workspace.name) / "ic-targets")
        build_receipt.generate(self.root, self.output, beside)

        for name, raw in authored.items():
            self.assertEqual(raw, (self.root / name).read_bytes())  # the authored tree is never rewritten
        # Only a document whose value changes may change bytes: every other byte is identity input.
        changed = {path.relative_to(beside).as_posix() for path in beside.rglob("*")
                   if path.is_file() and path.read_bytes() != (alone / path.relative_to(beside)).read_bytes()}
        self.assertEqual(set(names), changed)
        embedded = build_receipt.ic_files.YamlDocument("ic/nt51929.yaml", (beside / "ic/nt51929.yaml").read_bytes())
        self.assertEqual(ic_targets.built_documents(self.root)["ic/nt51929.yaml"], embedded.root.plain())

    def test_empty_source_tree_fails_closed(self):
        shutil.rmtree(self.root)
        self.root.mkdir()
        with self.assertRaisesRegex(ValueError, "Missing schema or lock"):
            self.generate()



if __name__ == "__main__":
    unittest.main()
