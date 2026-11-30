# BUG-20261130-swmeta-disclosure-incomplete: IC disclosure still refuses the complete product

Status: open
Severity: P1
Found: 2026-11-30, Codex (model identifier not exposed), while implementing nfc-swmeta,
  at feature/1.3.0/ic-swmeta@a5d1295f9fda4e2f0ff3c5115430e883b18bfb4d plus local patch.
Where: src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Metadata.cs
Observed: CreateCapabilityDisclosure still returns Disclosure.CompleteInventory for all eleven ICs.
  Catalog callbacks now expose that same typed refusal rather than selecting V2.
Expected: The owner's nfc-swmeta task requires a complete disclosure from IC declarations and published definitions.
Evidence: The method retains missing profile-summary declarations/compilation, number-choice declarations,
  and DP-perspective declarations. V2 computes representative summary compilations; those observed results
  have not been copied as invented declarations. No C# test was executed.
Owner: nfc-swmeta / host integration, feature/1.3.0/ic-swmeta
Resolution: Unfinished task scope. Complete the missing IC declarations and summary product join through
  existing owners, add complete disclosure equality evidence, then run the host gates. No V2 fallback is allowed.
