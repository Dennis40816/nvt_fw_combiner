# BUG-20261213-bank-inspection-optional-version: V2 bank inspection requires an undeclared version

Status: fixed
Severity: P2
Found: 2026-12-13, Codex GPT-6, tracing #969 CI on `feature/1.3.0/35-accepted-inspection` at `afcddec64`.
Where: `src/NvtFwCombiner.Application/InputInspection/CompiledReferenceBankInspection.cs:50`
Observed: Moving observation into inspection made `Single()` throw for a local `reference` role with static naming.
Expected: `V2BankInspectionDoesNotApplyLayoutSourceEnvelopeWarning` completes without a layout warning.
Evidence: The CI stack reaches `observed.Versions.Single()`. The observation service returns an empty list for this role.
Owner: Codex, `feature/1.3.0/35-accepted-inspection`
Resolution: The local patch retains a version when present and continues projecting bank findings. Fixed 2026-12-13 by PC-Worker1 in the commit that adds this file. Release build passes; Application tests 2555/2555 and Bootstrap AbCtrlRam tests 67/67 pass.
