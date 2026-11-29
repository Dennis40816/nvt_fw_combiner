# BUG-20261129-a2-follow-pending-owner: projector overrides readiness pending classification

Status: fixed on `feature/1.3.0/ui-a2-follow`; merge pending
Severity: P2
Found: 2026-11-29, owner-supplied independent Claude static review, confirmed by primary Codex in lane `nfc-a2-follow` at `feature/1.3.0/ui-a2-follow@692df6c2edd9bf3ca8ac5fae360ad3d962e393e4`.
Where: `CapabilityActionBlocker.PendingKind`; `ActiveSessionBuildBlockerResolver.ResolvePreCompilationInputAvailability` and `Project`; `CapabilityActionReadinessResolver.AddInputBlockers` and `AddPendingInputBlockers`.
Observed: the original projector override was removed, but at `f039269b857a71ec1cc6d53c3de49c8b1b0df0d7` readiness still classifies every pending input as RequiredInput. Checking no longer publishes InspectionRunning; a transient reason with the same cause loses to the readiness entry through TryAdd.
Expected: readiness owns the classification: Checking inputs publish InspectionRunning, while empty, selected and other pending inputs retain RequiredInput. Preserve messages, actions, codes, severity, order and availability, and retain readiness precedence over duplicate transient reasons.
Evidence: frozen owner-supplied P2 finding for lane `nfc-a2-running`; static tracing of both readiness producers and the runtime-refresh path. The existing `CheckingInputUsesTheReadinessOwnersPendingKind` regression previously expected RequiredInput.
Owner: Codex primary, `feature/1.3.0/ui-a2-follow`.
Resolution: fixed. Host checks on the branch passed (Application 1903, Architecture 300, Bootstrap 154, UiSmoke 196, structure). An independent review accepted the change.
