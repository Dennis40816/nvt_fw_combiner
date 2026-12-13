# BUG-20261130-chinese-interface-leftover-english: Traditional Chinese interface keeps some English words

Status: fixed (2026-12-11, PR 903 and branch `feature/1.3.0/ui-switch-zh`)
Severity: P3
Found: 2026-11-30, Claude (claude-sonnet-5-5), while reviewing screenshots of the report and Settings pages.
Where: `src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ShellTextResources.Localized.cs` (`BackToReportLabel`, `ReportToastTitle`), `ShellTextResources.DynamicText.cs` (report history count), and the switches on the General page in `Resources/MainWindowPageTemplates.axaml`.
Observed: In Traditional Chinese the report pages show "回到 report" and "history 中有 N 份 report", the report-save toast title shows "Report", and the General page switches show "On" and "Off".
Expected: These texts follow the selected language.
Evidence: Static source inspection of the named resources, and screenshots of the Traditional Chinese interface. The two `ToggleSwitch` controls set no localized on or off content.
Owner: NFC UI line.
Resolution: PR 903 made the report texts and the report toast title follow the selected language. The two switches on the Appearance page now set `OnContent` and `OffContent` to null, with the same 42 by 24 size as the other switches in the app, so they show no English word in any language. `XamlControlStyleContractTests.SettingsPreferencesFitsMinimumTraditionalChineseWindow` checks that no visible text is left inside the switches.
