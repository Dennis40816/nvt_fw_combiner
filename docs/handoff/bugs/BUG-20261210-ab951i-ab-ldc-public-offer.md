# BUG-20261210-ab951i-ab-ldc-public-offer: NT51951 AB offers an LDC input that the AB page and the 1.3.0 contract do not accept

Status: fixed
Severity: P1
Found: 2026-12-10, Claude Code, while merging 1.3.0 (db1a4792e) into feature/1.3.0/nt51951-overlay-ab at 451c722d1
Where: profiles/ic-files/catalog/routes-nt51951-part1.yaml (AB route selections with `ldc-input: present`); src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ShellTextResources.DynamicText.cs `GetAbSlotTitle`; tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.DeliveredInspection.ParityTests.cs
Observed: The branch's public NT51951 AB selections offer `ldc-input`. The AB page knows only the `dp-ab`, `tp-a` and `tp-b` roles, so every NT51951 AB authoring refresh throws `Unknown AB input role 'ldc'` (UiSmoke `AbTpCountErrorsBlockSlotsAndRecover`, three NT51951 cases). The 1.3.0 test `DeliveredInspectionLdcOffersRejectChangedMembership(ab-merge, nt51951-ab-merge-1024k)` fails: offered members 1 expected, 2 actual.
Expected: 1.3.0 ADR 0090 and its test keep the AB LDC declaration closed until the AB work is accepted. The branch's AB Merge decision of 2026-12-09 accepts an optional LDC AB image. A public offer also needs an AB page slot for it.
Evidence: ab951i-pin1 logs in the ic-ab951 test area. The LDC selections come from c6cca9bb7; 1.3.0 did not change `GetAbSlotTitle`.
Owner: project owner (decision); then the PR-B writer
Resolution: Fixed in 5a0d5a2ee: reuse the Standard Merge LDC slot wording and style, preserve optional selection in Application, and align inspection membership with ADR 0090 (2026-12-09); ab951k-final-pin1 passes the three NT51951 recovery cases, bilingual text and exact membership tests.
