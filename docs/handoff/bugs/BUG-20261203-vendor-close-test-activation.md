# BUG-20261203-vendor-close-test-activation: Synthetic Click does not invoke the bound command

Status: fixed
Severity: P2
Found: 2026-12-03, Codex primary, while fixing the vendor review findings on feature/1.3.0/ui-vendor
Where: tests/NvtFwCombiner.UiSmoke.Tests/VendorOptionsDialogTests.Lifetime.cs
Observed: All four Cancel/Close cases remain open after RaiseEvent(Button.ClickEvent); Escape and Continue pass in the host run.
Expected: Exercise the real button activation and preserve the opening-value restoration assertions.
Evidence: Host run test-vendor-1; both buttons use Command bindings, while RaiseEvent bypasses Button.OnClick command execution.
Owner: Codex and Claude Code, feature/1.3.0/ui-vendor
Resolution: The tests activate the buttons by keyboard, so the bound command runs; host run test-vendor-3 (Architecture 502 and UiSmoke 498 pass).
