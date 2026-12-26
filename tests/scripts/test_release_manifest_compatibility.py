# Copyright (c) 2026 MSP/FW3. All rights reserved.
"""Execute the packager's real manifest construction against frozen installed schemas."""

from copy import deepcopy
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import unittest

from jsonschema import Draft202012Validator

from scripts.check_ic_files import HERE, load_documents


ROOT = Path(__file__).resolve().parents[2]
FIXTURES = ROOT / "tests/scripts/fixtures/release-manifest-compat"
CORE_LICENSE_PATH = "licenses/Nvt.Core/LICENSE"


def generate_packager_documents():
    """Run the complete current construction blocks, without a publish or a copied shape."""
    powershell = shutil.which("pwsh")
    if powershell is None:
        raise RuntimeError("PowerShell 7 is required for manifest compatibility tests")
    # Extract executable AST extents, not a second hand-maintained manifest builder.
    # Include every assignment through the real serialization, including the launcher branch.
    script = r"""
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$tokens = $null; $errors = $null
$ast = [Management.Automation.Language.Parser]::ParseFile(
    (Join-Path (Get-Location) 'scripts/package.ps1'), [ref]$tokens, [ref]$errors)
if ($errors.Count) { throw ($errors | Out-String) }
$source = $ast.Extent.Text
function Get-ConstructionBlock {
    param([string]$Name)
    $assignments = @($ast.FindAll({ param($node)
        $node -is [Management.Automation.Language.AssignmentStatementAst] -and
        $node.Extent.Text.StartsWith("`$$Name = [ordered]@{", [StringComparison]::Ordinal)
    }, $true))
    if ($assignments.Count -ne 1) { throw "Missing or ambiguous construction: $Name" }
    $start = $assignments[0].Extent.StartOffset
    $writes = @($ast.FindAll({ param($node)
        $node -is [Management.Automation.Language.PipelineAst] -and
        $node.Extent.Text.StartsWith("`$$Name | ConvertTo-Json", [StringComparison]::Ordinal)
    }, $true))
    if ($writes.Count -ne 1 -or $writes[0].PipelineElements.Count -ne 3 -or
        $writes[0].PipelineElements[2].GetCommandName() -cne 'Set-Content') {
        throw "Missing or ambiguous document writer: $Name"
    }
    # Capture the exact serialized JSON in memory instead of performing the final file write.
    $end = $writes[0].PipelineElements[1].Extent.EndOffset
    return [scriptblock]::Create($source.Substring($start, $end - $start))
}
$manifestBlock = Get-ConstructionBlock -Name Manifest
$provenanceBlock = Get-ConstructionBlock -Name Provenance
$SemanticVersion = '1.3.0'; $Commit = '1' * 40; $SourceTag = 'v1.3.0'
$PackageName = 'NvtFwCombiner-v1.3.0-win-x64'
$PackageRoot = Join-Path (Get-Location) $PackageName
$ReleaseRoot = (Get-Location).Path
$SourceIdentity = 'urn:msp-fw3:nvt-fw-combiner:source'
$SbomName = "$PackageName.spdx.json"; $ProvenanceName = "$PackageName.provenance.json"
$WorkerHash = 'a' * 64; $ProfileDigest = 'b' * 64; $SchemaDigest = 'c' * 64
$IcReceiptDigest = 'd' * 64
$processorAssignment = $ast.Find({ param($node)
    $node -is [Management.Automation.Language.AssignmentStatementAst] -and
    $node.Left.Extent.Text -ceq '$ApprovedProcessorIds'
}, $true)
. ([scriptblock]::Create($processorAssignment.Extent.Text))
$payloads = [ordered]@{
    'NvtFwCombiner.exe' = 'application'
    'THIRD-PARTY-NOTICES.txt' = 'notices'
    'LICENSE.txt' = 'license'
    'licenses/Nvt.Core/LICENSE' = 'license'
    'README.txt' = 'readme'
    'external-tools/crc-worker/0.1.0/Nfc.CrcWorker.exe' = 'externalTool'
    'docs/contracts/canonical-capability-policy-v1.json' = 'capabilityPolicy'
}
$documents = foreach ($IncludeManagedLauncher in @($false, $true)) {
    $FileEntries = @($payloads.GetEnumerator() | ForEach-Object {
        [ordered]@{ path = $_.Key; size = 1; sha256 = ('e' * 64); role = $_.Value }
    })
    if ($IncludeManagedLauncher) {
        $LauncherEntry = [ordered]@{
            path = 'launcher/NvtFwCombiner.Launcher.exe'; size = 1
            sha256 = 'f' * 64; role = 'launcher'
        }
        $FileEntries += $LauncherEntry
    }
    $manifestJson = . $manifestBlock
    $provenanceJson = . $provenanceBlock
    [ordered]@{
        manifest = ($manifestJson | ConvertFrom-Json)
        provenance = ($provenanceJson | ConvertFrom-Json)
    }
}
ConvertTo-Json -InputObject @($documents) -Depth 12 -Compress
"""
    result = subprocess.run(
        [powershell, "-NoProfile", "-NonInteractive", "-Command", script],
        cwd=ROOT, capture_output=True, text=True, encoding="utf-8", check=False,
        timeout=60,
    )
    if result.returncode:
        raise RuntimeError(result.stdout + result.stderr)
    return json.loads(result.stdout)


class ReleaseManifestCompatibilityTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.documents = generate_packager_documents()
        cls.sources = json.loads((FIXTURES / "sources.json").read_text(encoding="utf-8"))
        # Restore both differences to exercise the rest of the frozen schema.
        cls.legacy_documents = deepcopy(cls.documents)
        for item in cls.legacy_documents:
            license_entry = next(entry for entry in item["manifest"]["files"] if entry["path"] == CORE_LICENSE_PATH)
            license_entry.update(path="profiles/built-in/package-trust-index.json", role="builtInProfile")

    def validators(self):
        self.assertEqual(["v1.2.0", "v1.2.1"], [source["tag"] for source in self.sources])
        for source in self.sources:
            raw = (FIXTURES / source["fixture"]).read_bytes()
            self.assertEqual(source["sha256"], hashlib.sha256(raw).hexdigest())
            self.assertEqual(40, len(source["commit"]))
            schema = json.loads(raw)
            self.assertIs(schema["additionalProperties"], False)
            Draft202012Validator.check_schema(schema)
            yield source["tag"], Draft202012Validator(schema)

    def test_approved_processor_ids_cover_the_crc_worker_and_every_ic_invocation(self):
        expected = {"nfc.crc32-mpeg2.calculate-v1"} | {
            run["invocation"]
            for path, tool in load_documents(HERE).items()
            if path.startswith("tools/")
            for run in tool["invocations"]
            if "invocation" in run
        }
        for item in self.documents:
            manifest = item["manifest"]
            with self.subTest(schema=manifest["schemaVersion"]):
                self.assertEqual(sorted(expected), manifest["approvedProcessorIds"])

    def test_installed_closed_schemas_require_profiles_and_reject_the_core_license(self):
        self.assertEqual(["1.1", "1.2"],
                         [item["manifest"]["schemaVersion"] for item in self.documents])
        for tag, validator in self.validators():
            for item, legacy in zip(self.documents, self.legacy_documents):
                manifest = item["manifest"]
                with self.subTest(tag=tag, schema=manifest["schemaVersion"]):
                    self.assertFalse(validator.is_valid(manifest))
                    previous = legacy["manifest"]
                    validator.validate(previous)
                    missing = deepcopy(manifest)
                    license_entry = next(entry for entry in missing["files"] if entry["path"] == CORE_LICENSE_PATH)
                    missing["files"].remove(license_entry)
                    self.assertFalse(validator.is_valid(missing))
                    both = deepcopy(previous)
                    both["files"].append(license_entry)
                    self.assertFalse(validator.is_valid(both))
                    self.assertNotIn("embeddedIcReceiptSha256", manifest)

    def test_current_schema_admits_only_the_exact_core_license_path_and_role(self):
        validator = Draft202012Validator(json.loads(
            (ROOT / "docs/contracts/release-manifest-v1.schema.json").read_bytes()))
        for item in self.legacy_documents:
            validator.validate(item["manifest"])
        for item in self.documents:
            manifest = item["manifest"]
            with self.subTest(schema=manifest["schemaVersion"]):
                validator.validate(manifest)
                self.assertNotIn("builtInProfile", {entry["role"] for entry in manifest["files"]})
                minimum = deepcopy(manifest)
                minimum["files"] = [e for e in minimum["files"] if e["path"] != CORE_LICENSE_PATH]
                validator.validate(minimum)
            for member, value in (("path", "licenses/Other/LICENSE"), ("role", "notices")):
                changed = deepcopy(manifest)
                entry = next(e for e in changed["files"] if e["path"] == CORE_LICENSE_PATH)
                entry[member] = value
                with self.subTest(schema=manifest["schemaVersion"], member=member):
                    self.assertFalse(validator.is_valid(changed))

    def test_new_manifest_member_is_rejected(self):
        for tag, validator in self.validators():
            for item in self.legacy_documents:
                manifest = deepcopy(item["manifest"])
                manifest["unexpectedFutureMember"] = "forbidden"
                with self.subTest(tag=tag, schema=manifest["schemaVersion"]):
                    self.assertFalse(validator.is_valid(manifest))

    def test_legacy_bundle_digests_remain_required(self):
        for tag, validator in self.validators():
            for item in self.legacy_documents:
                for member in ("embeddedProfileCatalogSha256", "embeddedSchemaBundleSha256"):
                    manifest = deepcopy(item["manifest"])
                    del manifest[member]
                    with self.subTest(tag=tag, schema=manifest["schemaVersion"], member=member):
                        self.assertFalse(validator.is_valid(manifest))

    def test_receipt_member_is_rejected_in_both_manifest_shapes(self):
        for tag, validator in self.validators():
            for item in self.legacy_documents:
                manifest = deepcopy(item["manifest"])
                manifest["embeddedIcReceiptSha256"] = "d" * 64
                with self.subTest(tag=tag, schema=manifest["schemaVersion"]):
                    self.assertFalse(validator.is_valid(manifest))

    def test_packager_places_receipt_in_existing_provenance_asset(self):
        for item in self.documents:
            with self.subTest(schema=item["manifest"]["schemaVersion"]):
                self.assertEqual("d" * 64, item["provenance"]["embeddedIcReceiptSha256"])
                self.assertEqual("1.0", item["provenance"]["schemaVersion"])
                self.assertEqual("NvtFwCombiner-v1.3.0-win-x64.provenance.json",
                                 item["manifest"]["provenanceAsset"])


if __name__ == "__main__":
    unittest.main()
