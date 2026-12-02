# BUG-20261130-user-script-missing-file-category: Unix missing documents lose their typed absence

Status: locally corrected; host execution pending
Severity: P2
Found: 2026-11-30, primary Codex runtime, while implementing lane nfc-scrimpl on feature/1.3.0/script-settings-impl.
Where: src/NvtFwCombiner.Infrastructure/UserScripts/UserScriptUserFolder.cs, ReadAsync.
Observed: RegularFileGuard.RequirePath uses lstat on Unix and wraps an absent path as IOException. Optional approval/settings/revision readers catch FileNotFoundException or DirectoryNotFoundException, so an absent document would become Unavailable instead of the declared empty initial state.
Expected: Missing optional documents retain typed absence; unsafe and inaccessible paths still fail closed.
Evidence: Source inspection of RegularFileGuard.RequirePath and UserScriptApprovalStore.ReadHashesAsync; no runtime reproduction or test pass is claimed.
Owner: nfc-scrimpl, feature/1.3.0/script-settings-impl.
Resolution: The shared folder reader now calls File.GetAttributes after link rejection and before regular-file admission. This preserves platform-neutral missing-file exceptions while retaining both path and handle guards. Empty-catalog and existing missing-version tests cover the behavior; host must execute them.
