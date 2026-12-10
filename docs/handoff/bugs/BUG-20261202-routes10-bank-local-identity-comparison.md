# BUG-20261202-routes10-bank-local-identity-comparison: Complete composition comparison equates different source fingerprint formats

Status: open
Severity: P1
Found: 2026-12-02, primary Codex, during nfc-routes10, at feature/1.3.0/ic-routes10@b1ce59c8eb6f695296a70df730056280c129529f.
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcContractProjection.Comparison.cs:64; src/NvtFwCombiner.Domain/Composition/CompiledComposition.IcIdentityFingerprint.cs:78.
Observed: Three cascade AB Replace routes report Validations[0].Bank.LocalComposition.CompilationFingerprint differences. The generic public-property comparer recursively reaches an identity-bearing CompiledComposition. V2 uses the profile-v2.v5 format and profile-bundle identity; IC uses ic-physical.v2 and embedded IC identity. Those hashes intentionally differ even for equal execution semantics.
Expected: Preserve source identity and compare execution and complete contract semantics under an explicitly accepted cross-source comparison boundary. Equal bytes or plans must not erase provenance.
Evidence: Host routes-rt17.txt at 8ddbfc37c records the three cascade failures. CompiledComposition.IcIdentityFingerprint.cs:11-20 dispatches separate fingerprint formats; CompiledComposition.Fingerprint.cs:72 and 131 serialize source authority and IC identity. This difference is independent of the single-topology two-byte mapping/proof failure.
Owner: unassigned; comparison-contract decision required.
Resolution: Unresolved. No fingerprint, expected hash or comparison was changed. A recursive reuse of the existing complete semantic comparisons, with independent source identity checks and mutation negatives, requires owner confirmation under the lane's prohibition on relaxing comparisons.
