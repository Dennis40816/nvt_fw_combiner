# BUG-20261203-vendor-toggle-refusal-readback: Rejected switch remains visually on

Status: fixed
Severity: P2
Found: 2026-12-03, Codex primary, while fixing the vendor review findings on feature/1.3.0/ui-vendor
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/VendorOptionsSection.axaml.cs
Observed: The host's RepeatedRefusalCannotLeaveTheSwitchVisuallyEnabled fails with a visually checked switch while the port retains false.
Expected: The control displays the port's accepted value, including a silent repeated refusal.
Evidence: Host run test-vendor-1; the setter notified during the two-way binding source write.
Owner: Codex and Claude Code, feature/1.3.0/ui-vendor
Resolution: A notification queued by the view model did not help, because the binding publishes nothing when the source value is unchanged. The view now writes the accepted value back to the switch after each check change; host run test-vendor-3 (Architecture 502 and UiSmoke 498 pass).
