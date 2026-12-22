# BUG-20261128-ctrlram-numeric-request-execution-mode: a numeric IC request can pass preparation and fail at execution

Status: open
Severity: P3
Found: 2026-11-28, independent Claude Opus 5.5 static review of the NT51925 FW 2.0.0 IC count change on `feature/1.3.0/nt51925-fw2-ic-count`.
Where: `CompositionRunRequest.ValidateIcNumberSelection` (`src/NvtFwCombiner.Application/Composition/CompositionRunRequest.cs:404`); `BuiltInCtrlRamAuthoringAdapter.Context.cs`, which passes the raw request selection into the run context for rows whose topology source is the request.
Observed: for a CtrlRAM Replace route whose IC number policy is the single/cascade token, preparation can match a numeric request such as `2` to a selector. The run context keeps that raw `NumericSelector` selection. `ValidateIcNumberSelection` then throws because the selection mode differs from the compiled policy.
Expected: preparation and execution agree. Either preparation rejects the numeric request with a typed issue, or execution uses the selection of the accepted plan.
Evidence: static reading only. No run reproduced it. The NT51925 FW 2.0.0 row avoids it, because its execution selection comes from the accepted plan's selector token.
Owner: unassigned.
Resolution: none yet.
