# BUG-20261227-layout-conflict-sources: Conflict hides another source

Status: fixed
Severity: P2
Found: 2026-12-27, a headless probe on 1.3.x@d967d7d5a (Claude), traced by Codex
Where: src/NvtFwCombiner.Application/MemoryLayout/MemoryLayoutProjector.DisplayTree.cs:75
Observed: With the first two sources overlapping, the third source can disappear.
Expected: The tree includes all sources and marks only conflict participants.
Evidence: The draft projection filtered rows by intersection membership even when the accepted layout predated the third source.
Owner: Codex, feature/1.3.x/refused-range-notice
Resolution: Local tree change verified by OverlapKeepsTheUninvolvedSourceInTheLayoutTree.
