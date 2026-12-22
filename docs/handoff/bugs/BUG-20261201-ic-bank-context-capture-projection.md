# BUG-20261201-ic-bank-context-capture-projection: Bank reference replaces layout capture facts

Status: fixing (local patch; host verification pending)
Severity: P2
Found: 2026-12-01, primary Codex, during nfc-dynfacts at feature/1.3.0/ic-swdyn2@f35c50bff7552d4bb75b97ae4efd99467a7d9bd8
Where: IcContractProjector.Dynamic.Banks.cs
Observed: The bank materializer substitutes the outer reference identity for the layout's captured artifacts. V2 retains its layout resolution captures and binds the reference separately through IReferenceBankCompilationContext.
Expected: Preserve complete non-identity physical facts; the allowed identity-difference list must not grow.
Evidence: RuntimeReferenceBankReplaceV2CompilationContext base layout resolution and DynamicMatrix Physical.CapturedArtifacts comparison.
Owner: nfc-dynfacts
Resolution: Retain physical.CapturedArtifacts in the outer context; the existing bank context still owns the exact immutable reference. Host full comparison pending.
