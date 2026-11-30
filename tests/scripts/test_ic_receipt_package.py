# Copyright (c) 2026 MSP/FW3. All rights reserved.
"""Exercise receipt package policy without building or launching a product binary."""

from pathlib import Path
import shutil
import subprocess
import unittest


ROOT = Path(__file__).resolve().parents[2]
POWERSHELL = shutil.which("pwsh") or shutil.which("powershell")


class IcReceiptPackageTests(unittest.TestCase):
    def invoke(self, body):
        if POWERSHELL is None:
            self.fail("PowerShell is required for receipt release-policy tests")
        script = "$ErrorActionPreference='Stop'; Set-StrictMode -Version Latest; "
        script += ". ./scripts/ic_receipt_package.ps1; " + body
        return subprocess.run([POWERSHELL, "-NoProfile", "-NonInteractive", "-Command", script],
                              cwd=ROOT, text=True, encoding="utf-8", errors="replace",
                              capture_output=True, check=False)

    def test_identical_digest_is_accepted(self):
        result = self.invoke("Assert-IcReceiptDigest -ExpectedDigest ('a'*64) -ActualDigest ('a'*64)")
        self.assertEqual(0, result.returncode, result.stderr)

    def test_changed_digest_is_rejected_even_with_well_formed_hashes(self):
        result = self.invoke("Assert-IcReceiptDigest -ExpectedDigest ('a'*64) -ActualDigest ('b'*64)")
        self.assertNotEqual(0, result.returncode)
        self.assertIn("differs from", result.stderr)

    def test_malformed_digest_is_rejected(self):
        result = self.invoke("Assert-IcReceiptDigest -ExpectedDigest ('A'*64) -ActualDigest ('A'*64)")
        self.assertNotEqual(0, result.returncode)

    def test_missing_new_release_receipt_is_rejected_without_executable_launch(self):
        result = self.invoke("Assert-PackageIcReceipt -Manifest ([pscustomobject]@{version='1.3.0'}) "
                             "-Provenance ([pscustomobject]@{}) -ApplicationPath unused.exe -StagingRoot unused")
        self.assertNotEqual(0, result.returncode)
        self.assertIn("missing the embedded IC receipt", result.stderr)

    def test_historical_release_without_receipt_preserves_compatibility(self):
        result = self.invoke("Assert-PackageIcReceipt -Manifest ([pscustomobject]@{version='1.2.2'}) "
                             "-Provenance ([pscustomobject]@{}) -ApplicationPath unused.exe -StagingRoot unused")
        self.assertEqual(0, result.returncode, result.stderr)

    def test_provenance_digest_is_compared_with_executable_result(self):
        result = self.invoke("function Get-EmbeddedIcReceiptDigest { return ('b'*64) }; "
                             "Assert-PackageIcReceipt -Manifest ([pscustomobject]@{version='1.3.0'}) "
                             "-Provenance ([pscustomobject]@{embeddedIcReceiptSha256=('a'*64)}) "
                             "-ApplicationPath unused.exe -StagingRoot unused")
        self.assertNotEqual(0, result.returncode)
        self.assertIn("differs from", result.stderr)

    def test_provenance_digest_matching_executable_is_accepted(self):
        result = self.invoke("function Get-EmbeddedIcReceiptDigest { return ('a'*64) }; "
                             "Assert-PackageIcReceipt -Manifest ([pscustomobject]@{version='1.3.0'}) "
                             "-Provenance ([pscustomobject]@{embeddedIcReceiptSha256=('a'*64)}) "
                             "-ApplicationPath unused.exe -StagingRoot unused")
        self.assertEqual(0, result.returncode, result.stderr)

    def test_malformed_provenance_digest_is_rejected_before_probe(self):
        for digest in ("$null", "''", "'abc'", "('A'*64)", "42", "@('a'*64)"):
            with self.subTest(digest=digest):
                result = self.invoke(
                    "function Get-EmbeddedIcReceiptDigest { throw 'probe must not run' }; "
                    "Assert-PackageIcReceipt -Manifest ([pscustomobject]@{version='1.3.0'}) "
                    f"-Provenance ([pscustomobject]@{{embeddedIcReceiptSha256={digest}}}) "
                    "-ApplicationPath unused.exe -StagingRoot unused")
                self.assertNotEqual(0, result.returncode)
                self.assertIn("malformed embedded IC receipt", result.stderr)

    def test_manifest_digest_cannot_substitute_for_missing_provenance_digest(self):
        result = self.invoke(
            "Assert-PackageIcReceipt -Manifest ([pscustomobject]@{version='1.3.0'; "
            "embeddedIcReceiptSha256=('a'*64)}) -Provenance ([pscustomobject]@{}) "
            "-ApplicationPath unused.exe -StagingRoot unused")
        self.assertNotEqual(0, result.returncode)
        self.assertIn("missing the embedded IC receipt", result.stderr)


if __name__ == "__main__":
    unittest.main()
