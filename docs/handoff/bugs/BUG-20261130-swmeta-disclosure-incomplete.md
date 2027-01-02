# BUG-20261130-swmeta-disclosure-incomplete: IC disclosure still refuses the complete product

Status: fixed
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
Resolution: Fixed in #820: the production catalog requires a complete disclosure and the formal route closure loads it; incomplete input still fails closed (`MissingDisclosureProductsCannotPublishPartialCatalog`). Checked 2027-01-02 at 347bb4f16, where CI run 53094918962 passed 43 of 43 jobs. Earlier note: Unfinished task scope. Complete the missing IC declarations and summary product join through existing owners, add complete disclosure equality evidence, then run the host gates. No V2 fallback is allowed.

Current local disposition (nfc-swdisc, C# unverified): number-choice postbuild declarations,
explicit DP perspective facts, representative route/selection references and summary kind
are copied into the IC documents. Schema, loader, lock and offline migration admission
are extended. Family selection and compiled-summary projection share the V2 owners.
The complete disclosure remains refused with Disclosure.SummaryCompilation: the current
IC runtime publishes neither static nor dynamic representative compositions. The six
V2 declaration-only summaries also require the original required-slot declaration,
which a compiled plan with forced optional slots cannot replace. Native products are
never replaced with V2 artifacts, fabricated provenance, or an empty disclosure.
Offline admission passed with both schema engines; the disclosure and metadata-envelope
Python suites passed 30 tests. Status stays open. Complete equality and host C#
build/test evidence remain outstanding.

2026-12-03 disclosure lane (local patch, C# unverified): production disclosure now
joins static and dynamic catalog inputs. Declaration summaries share the original
input-slot projection with V2; compiled summaries reuse the IC map-bound compiler
and publication binding. Complete production-input equality and typed refusal tests
replace the pinned complete-inventory refusal. No IC declarations or pins changed.
The current checkout additionally contains the pre-existing NT51928 512K selection
contradiction recorded in BUG-20261203-nt51928-512k-optional-selection. Both Python
checker engines refuse it; catalog loading and host equality evidence remain blocked.
