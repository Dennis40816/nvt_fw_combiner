# BUG-20261203-rule-value-display-duplication: Scalar display owners disagree on flags

Status: fixed
Severity: P2
Found: 2026-12-03, Codex primary, while fixing the vendor review findings on feature/1.3.0/ui-vendor
Where: Presentation ViewModels IcFileChangeRow and VendorOptionsText
Observed: Duplicate scalar switches display flags as lowercase in IC changes and title case in vendor arguments.
Expected: The existing IC display contract applies to both: literal text, invariant integer, true/false, em dash for null and rejection of an unknown kind.
Evidence: Source comparison of Display and FormatArgument; no CodeGraph index is present.
Owner: Codex and Claude Code, feature/1.3.0/ui-vendor
Resolution: One RuleValue formatter serves both callers; host run test-vendor-3 (Architecture 502 and UiSmoke 498 pass).
