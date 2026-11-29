# BUG-20261128-issue-snapshot-runtime-pending: runtime pending becomes a terminal error

Status: fixed (in the A2 issue snapshot PR; host Application, Architecture, Bootstrap and UiSmoke narrow tests pass)
Severity: P2
Found: 2026-11-28, independent Codex reviewer (gpt-6-astra), reviewing the uncommitted PR 2 patch on `feature/1.3.0/ui-a2-snapshot` at base `dcba4fea79bb99afc4586b97f6e85038c19a9b73`.
Where: `CapabilityActionReadinessResolver.AddRuntimeBlockers`; `CapabilityActionBlocker.PendingKind`.
Observed: the public `RuntimeDependencyEntry` contract accepts `PendingInput`; the readiness owner emits its existing `RuntimeDependencyBlocked` code but loses the entry disposition. The new severity projection therefore classifies this legitimate pending state as an error.
Expected: the accepted PR 2 task separates pending reasons from terminal occurrences while preserving existing action availability and issue codes.
Evidence: independent static review of C# snapshot `cbf2b543d80f452484a23f5c6c6c5efcdd654b874c92936268ca309e78a4df34`; `RuntimeDependencyReadiness.cs` permits the typed input. No production UI occurrence or test execution was observed.
Owner: Codex primary, `feature/1.3.0/ui-a2-snapshot`.
Resolution: the local patch retains `RuntimeDependencyEntry.Readiness` on the existing blocker result without changing action availability. Added `RuntimePendingDispositionSurvivesTheActualReadinessResolver` through the real readiness resolver. Independent static re-review of C# snapshot `e6f9aa88c77afcd922774528e7230b01b1c504f8b01c176b2af414463fff4705` confirmed the correction, with a local `PASS-WITH-HUMAN-GATE` verdict. Host compilation and regression execution remain required; no test pass is claimed.
