# BUG-20261225-launcher-chosen-root-start: Chosen installation root fails first launch

Status: fixing
Severity: P1
Found: 2026-12-25, Commander review, confirmed by Codex at dcfe1389a
Where: src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/StableLauncherHandoff.cs
Observed: Setup promotes a chosen root, but the owned-lease handoff is configured for the delivery default and Core returns Damaged.
Expected: First start uses the reviewed plan root while retaining exact executable custody validation.
Evidence: Core TryValidateOwnedLease compares the supplied root to its configured root, lease working directory and executable path.
Owner: Codex, feature/1.3.x/launcher-setup-messages
Resolution: The owned-lease overload creates a root-bound handoff with the same state path. Added host-level first/next entry and actual folder-picker regressions using the existing first-install fixtures. Post-promotion guidance now accounts for missing saved state.
