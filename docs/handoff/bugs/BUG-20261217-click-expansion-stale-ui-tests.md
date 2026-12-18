# BUG-20261217-click-expansion-stale-ui-tests: UI smoke assertions still use hover expansion

Status: fixed
Severity: P2
Found: 2026-12-17, Codex/GPT-6, while investigating PR #1058 CI at b099e14d4.
Where: `CustomizedMergeMappingTests`, `MemoryLegendRailHighlightTests`, `CtrlRamMemoryLayoutTests`.
Observed: Six cases across four test methods fail after the click-to-expand change.
Expected: The approved memory-layout brief and v11 mock require rows and bars to toggle expansion on click; hover changes no open path. Leaves expand to their existing facts.
Evidence: CI fails the passive-row assertion, two AB mapping-highlight cases, the CtrlRAM inline-target lookup, and the three-chip endpoint highlight. `OutputLayoutDetails.Show` already renders facts for leaves; the old unconditional zoom-bar assertion also describes the previous detail hierarchy.
Owner: Codex/GPT-6, `feature/1.3.0/ui-layout-click-expand`.
Resolution: Replace the passive-row assertion with focusable disclosure and expansion-state checks; click before asserting mapping highlights; keep the selected path after pointer exit and collapse on another click. Reuse the existing disclosure provider, mapping lookups and detail assertions. Leaves show their published addresses, sizes and sources directly instead of requiring the previous zoom hierarchy. No production change or firmware-byte impact.

Verification: On the final local test patch over b099e14d4, the heavy-slot runner's restricted local copy passed the requested UiSmoke filter (1286 passed, 0 failed, 0 skipped), Architecture (588 passed, 0 failed, 0 skipped), format and build (0 warnings, 0 errors). `git diff --check` passed. Structure was explicitly not run because its existing validators read directories forbidden by the run instructions. The local runner copy also keeps screenshot output in this worktree and omits package seeding from other worktrees. Logs: `.tmp/mlab-ci-restricted-final.log`. Source size: 160528 nonblank lines before and after; net 0.

Searched: `Mapping`, `Disclosure`, `Open`, `TargetFor`, `AssertDetails` in the existing panel, detail renderer and test hosts. Reused `OutputLayoutPanelTestHost.MappingFor`, `LineFor`, `Open`, `AssertDetails`, and the existing `IExpandCollapseProvider` implementation. Disposition: reuse. Duplication: copies added 0, copies removed 0; no new interaction, renderer or helper implementation.
