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
        self.targets = Path(self.workspace.name) / "ic-targets"
        shutil.copytree(REPOSITORY / "profiles/ic-targets", self.targets)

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
        from scripts import ic_targets

        # every authored file, plus each file the build takes from a target
        expected = {path.relative_to(self.root).as_posix() for path in self.root.rglob("*") if path.is_file()}
        expected |= set(ic_targets.built_documents(self.root, self.targets))
        for path in self.root.rglob("*"):
            if path.is_file():
                path.write_bytes(path.read_bytes().replace(b"\n", b"\r\n"))
        self.assertEqual(lf, self.generate())
        self.assertEqual(sorted(expected), sorted(entry["Path"] for entry in lf["Files"]))
        self.assertEqual(1, lf["SchemaVersion"])
        self.assertEqual(build_receipt.loader_version(build_receipt.VERSION_CONFIG), lf["LoaderSemanticVersion"])

    def test_a_document_no_target_names_stops_the_build(self):
        (self.targets / "documents/unused.json").write_text("{}", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "No target file names documents/unused.json"):
            self.generate()

    def test_the_built_tree_keeps_its_digest(self):
        # The one pin of the shipped IC data: it moves only with an intended data, expansion or spelling change.
        from scripts import ic_targets

        embedded = Path(self.workspace.name) / "embedded"
        receipt = build_receipt.generate(self.root, self.output, embedded)
        built = {entry["Path"]: entry["RawSha256"] for entry in receipt["Files"]}
        with_targets = sorted(ic_targets.built_documents(self.root, self.targets))
        self.assertEqual("62d6374edf1f56c0e67e8ba10d1ed0b947daf0c18cba15de16dfb2ad6df11f8b",
                         receipt["TreeDigest"],
                         "documents built from profiles/ic-targets are now:\n"
                         + "\n".join(f"  {built[path]}  {path}" for path in with_targets))
        # A unit hash enters the capability fingerprint of every route of its IC, and the digest above does
        # too. When one of them moves, the published fingerprints have to be issued again. Replacing only the
        # value here leaves a catalog that no longer loads.
        units = {
            "NT51917": "db8e7cf9f7291b6f46489f085e92c304ce3859639ea8cff365239e6a6e1ad38b",
            "NT51919": "94e75336dee9c0820441528173395fa5bbc4e150e34c7019fafb673fbba36cce",
            "NT51923": "ede07b45bd4a8004da96cf2ec52cc590c6d87affc9971b0dd5a701d236440242",
            "NT51925": "938623a4d095b5547d1c9b30711ac2d0b3b6d0663ed43c844c53195b21b2cebc",
            "NT51926": "7dc4100470ebadb14dc18176e634e71eaa6047511c64c82ca779b755958db117",
            "NT51927": "98dca75621c6ad337a48cc99393316ad00594b8cbf5d6933090905694fdab599",
            "NT51928": "48a94e2ecb45a91c06b52d99c5528a70facd49e2897ba1ec6e9f31eff3093c91",
            "NT51928BT": "1c19b0c1b8b79fca5b9b85a53099f3e242f42dae202638884063587b8c47d931",
            "NT51929": "94e75336dee9c0820441528173395fa5bbc4e150e34c7019fafb673fbba36cce",
            "NT51932": "94e75336dee9c0820441528173395fa5bbc4e150e34c7019fafb673fbba36cce",
            "NT51950": "0bbd3ef6f4f49cd4e60ce49b506751a334508148401c413dbd22ec2e97bc6877",
            "NT51951": "a2f16a0250185ca7a0c3e77d1c5cd54c0c51cb07d698a2cfc8a5195bd0f20d04",
        }
        self.assertEqual(units, receipt["UnitHashes"], "a unit hash moved: issue the capability fingerprints again")
        # Schemas are copied, not locked, so the tree digest does not cover them. They have their own pin,
        # over the files found in the folder, so an added or removed schema moves it too.
        schemas = sorted(path.relative_to(self.root).as_posix()
                         for path in (self.root / "schema").rglob("*") if path.is_file())
        hashes = {schema: hashlib.sha256((self.root / schema).read_bytes().replace(b"\r\n", b"\n")).hexdigest()
                  for schema in schemas}
        rows = "".join(f"{schema} {hashes[schema]}\n" for schema in schemas)
        self.assertEqual("164afedb4f0756f82258a1f923ae8e3505cbc3efa543a69b8385c6860589b286",
                         hashlib.sha256(rows.encode("utf-8")).hexdigest(),
                         "schema files are now:\n" + "\n".join(f"  {hashes[schema]}  {schema}" for schema in schemas))
        for schema in schemas:
            with self.subTest(schema=schema):
                self.assertEqual((self.root / schema).read_bytes().replace(b"\r\n", b"\n"),
                                 (embedded / schema).read_bytes())

    def test_unknown_source_loader_version_stops_before_embedding(self):
        path = self.root / "rules/standard-merge.yaml"
        path.write_bytes(path.read_bytes().replace(b"loader-version: 2", b"loader-version: 3"))
        with self.assertRaisesRegex(build_receipt.ic_files.FormatError,
                                    "unsupported IC source loader version"):
            self.generate()
        self.assertFalse(self.output.exists())

    def test_one_crlf_file_preserves_normalized_hash_and_receipt_bytes(self):
        path = self.root / "rules/standard-merge.yaml"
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
        # an authored copy of an IC that a target already states
        from scripts import ic_targets

        copy = self.root / "ic/duplicate.yaml"
        copy.parent.mkdir(exist_ok=True)
        document = build_receipt.ic_files.YamlDocument("ic/duplicate.yaml", b"[]\n")
        document.root = build_receipt.ic_files.node_from(
            ic_targets.built_documents(self.root, self.targets)["ic/nt51917.yaml"])
        copy.write_bytes(document.render())

        with self.assertRaisesRegex(build_receipt.ic_files.FormatError, "duplicate id .* in ic"):
            self.generate()
        self.assertFalse(self.output.exists())

    def test_file_symlink_in_tree_fails_admission(self):
        link = self.root / "rules/link.yaml"
        try:
            link.symlink_to(self.root / "rules/standard-merge.yaml")
        except (OSError, NotImplementedError) as error:
            self.skipTest(f"Operating system refused file symlink creation: {error}")

        with self.assertRaisesRegex(ValueError, "IC resource symlinks are forbidden"):
            self.generate()
        self.assertFalse(self.output.exists())

    def test_directory_symlink_in_tree_fails_admission(self):
        link = self.root / "linked"
        try:
            link.symlink_to(self.root / "rules", target_is_directory=True)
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
        embedded = Path(self.workspace.name) / "embedded"
        receipt = build_receipt.generate(self.root, self.output, embedded)
        entries = build_receipt.ic_files.YamlDocument(
            "ic-files.lock.yaml", (embedded / "ic-files.lock.yaml").read_bytes()).root.plain()
        sources = {entry["path"]: SimpleNamespace(uses=entry["uses"]) for entry in entries}
        hashes = {entry["path"]: entry["sha256"] for entry in entries}
        version = json.loads((REPOSITORY / "scripts/ic_files_refs.json").read_text(encoding="utf-8"))["loaderSemanticVersion"]
        identities = []
        for path in embedded.joinpath("ic").glob("*.yaml"):
            relative = path.relative_to(embedded).as_posix()
            ids = build_receipt.ic_files.YamlDocument(relative, path.read_bytes()).root.plain()["ic"]
            digest = build_receipt.ic_files.ic_unit_sha256(relative, sources, hashes, version)
            for identity in ids:
                self.assertEqual(digest, receipt["UnitHashes"][identity])
            identities.extend(ids)
        self.assertEqual(sorted(receipt["UnitHashes"]), sorted(identities))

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

    def test_documents_of_the_target_files_are_built_and_the_authored_tree_is_not_rewritten(self):
        authored = {path: path.read_bytes() for path in self.root.rglob("*") if path.is_file()}
        embedded = Path(self.workspace.name) / "embedded"

        receipt = build_receipt.generate(self.root, self.output, embedded)

        self.assertEqual(authored, {path: path.read_bytes() for path in self.root.rglob("*") if path.is_file()})
        self.assertIn("ic/nt51929.yaml", [entry["Path"] for entry in receipt["Files"]])
        self.assertIn("NT51932", receipt["UnitHashes"])

    def test_a_missing_target_folder_is_refused_by_name(self):
        shutil.rmtree(self.targets)

        with self.assertRaisesRegex(ValueError, "Missing IC target folder: .*ic-targets"):
            self.generate()
        self.assertFalse(self.output.exists())

    def test_a_hand_written_copy_of_a_built_document_is_refused(self):
        name = "definitions/field-common-fw-version-from-nt51929-fwconfig-envelope.yaml"
        embedded = Path(self.workspace.name) / "embedded"
        build_receipt.generate(self.root, self.output, embedded)
        shutil.copyfile(embedded / name, self.root / name)

        with self.assertRaisesRegex(ValueError, f"{name} is built from"):
            self.generate()

    def test_empty_source_tree_fails_closed(self):
        shutil.rmtree(self.root)
        self.root.mkdir()
        with self.assertRaisesRegex(ValueError, "Missing schema or lock"):
            self.generate()

    def compare_command(self, before, after):
        arguments = ["build_receipt.py", "--compare", str(before), str(after)]
        with mock.patch.object(sys, "argv", arguments), contextlib.redirect_stdout(io.StringIO()) as shown, \
                contextlib.redirect_stderr(io.StringIO()) as refused:
            return build_receipt.main(), shown.getvalue().splitlines(), refused.getvalue()

    def test_compare_lists_what_differs_between_two_receipts(self):
        receipt = self.generate()
        other = self.output.with_name("other.json")
        other.write_bytes(self.output.read_bytes())
        self.assertEqual((0, ["IC receipts have the same TreeDigest and file bytes"], ""),
                         self.compare_command(self.output, other))
        old_digest = receipt["TreeDigest"]
        changed, removed = receipt["Files"][0], receipt["Files"].pop()
        changed["RawSha256"] = "0" * 64
        receipt["Files"].append({"Path": "zz/added.yaml", "RawSha256": "1" * 64})
        receipt["TreeDigest"] = "2" * 64
        other.write_text(json.dumps(receipt), encoding="utf-8")

        code, lines, _ = self.compare_command(self.output, other)

        self.assertEqual(1, code)
        self.assertEqual([f"TreeDigest: {old_digest} -> {'2' * 64}", *sorted(
            [f"changed: {changed['Path']}", f"removed: {removed['Path']}", "added: zz/added.yaml"],
            key=lambda line: line.split(": ", 1)[1])], lines)

    def test_compare_refuses_a_file_that_is_not_a_receipt(self):
        other = self.output.with_name("other.json")
        other.parent.mkdir(parents=True, exist_ok=True)
        for text, reason in (("{}", "Not an IC build receipt"), ('{"TreeDigest": "0", "Files": []}', "lists no file")):
            with self.subTest(text=text):
                other.write_text(text, encoding="utf-8")
                code, lines, refused = self.compare_command(other, other)
                self.assertEqual((1, []), (code, lines))
                self.assertIn(reason, refused)



if __name__ == "__main__":
    unittest.main()
