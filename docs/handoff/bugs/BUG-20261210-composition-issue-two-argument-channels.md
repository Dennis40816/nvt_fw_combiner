# BUG-20261210-composition-issue-two-argument-channels: CompositionIssue stores message arguments in two ways

Status: open
Severity: P3
Found: 2026-12-10, Claude Sonnet 5.5 (PC-NFC), while fixing an independent review of review of #841, at feature/1.3.0/review-1210-fixes@db1a4792e
Where: `src/NvtFwCombiner.Domain/Composition/CompositionIssue.cs:28` and `:31`
Observed: `MessageArguments` (a dictionary, used only by the overlap issue) and `Arguments` (an ordered list, added by #841) both carry message arguments. A new issue type must pick one, and renderers and report JSON must handle both.
Expected: One argument owner per issue, per the one-concept-one-implementation rule.
Evidence: Code reading; review report r4 finding F2.
Owner: PC-NFC, feature/1.3.0/review-1210-fixes
Resolution: Not fixed in this branch. Merge the two channels in refactor N-73.
