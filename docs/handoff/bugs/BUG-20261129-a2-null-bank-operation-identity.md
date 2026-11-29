# BUG-20261129-a2-null-bank-operation-identity: null bank operation identities disagree

Status: fixed (in the A2 issue snapshot PR; host narrow tests pass)
Severity: P3
Found: 2026-11-29, independent Claude Opus static review; confirmed by primary Codex static inspection in lane `nfc-a2-fix2` at `feature/1.3.0/ui-a2-snapshot@9e0df39efb7f9787f5bc12bbfe72d7843a676a09`.
Where: `CompiledReferenceBankInspection.Inspect` versus `VerifiedBankReferenceInputs.ProjectIssue`.
Observed: a null local operation ID stays null in bank inspection, while the existing issue projection emits `<bank>/`. Input and naming/admission causes for that finding consequently have different location identities.
Expected: inspection uses the same existing bank-prefix projection, including null local IDs, without changing the issue projection already used by UI, CLI and reports. A local finding without an operation ID now carries the bare `<bank>/` prefix; only the snapshot location builders read it. A local finding without an operation ID now carries the bare `<bank>/` prefix; only the snapshot location builders read it.
Evidence: static comparison of the nullable conditional in bank inspection with `VerifiedBankReferenceInputs.ProjectOperationId`; the latter already accepts null and returns the bank prefix. No test execution is authorized in this lane.
Owner: Codex primary, `feature/1.3.0/ui-a2-snapshot`.
Resolution: fixed in review fixes round 2 of the A2 issue snapshot PR. Host build, Application, Architecture, Bootstrap and UiSmoke narrow tests pass; an independent incremental review accepted it.
