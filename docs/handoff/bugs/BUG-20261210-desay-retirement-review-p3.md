# BUG-20261210-desay-retirement-review-p3: Desay retirement admission gaps from the first independent review

Status: open
Severity: P3
Found: 2026-12-10, Claude Opus independent review, recorded by the Claude Opus fix lane, while reviewing the Desay AB format retirement, at feature/1.3.0/desay-off-call-chain@d3ec8262d
Where: `src/NvtFwCombiner.Domain/Firmware/FirmwareAbFormatPolicy.cs` (`ConfigurableFormats`, `IsRetiredFormat`); `src/NvtFwCombiner.Application/Composition/AbFormatMapResolver.cs` (retired-format check); retirement refusal paths in the IC selector, saved-rule and AB CLI tests.
Observed: The review found three gaps. The retirement keeps them unchanged; they need an owner decision.
1. A Desay image with custom recognition bytes resolves to Common without a refusal. `IsRetiredFormat` checks only the retired definition's `DefaultRecognitionValues` (0x97, 0xA6). Any other byte that a Desay customer had configured is no longer recognized and falls through to Common. Output bytes are the same today, because the removed Desay variants used the same map IDs as Common.
2. Retirement is inferred, not declared. `ConfigurableFormats` and `IsRetiredFormat` treat every retained format definition without an executable variant as retired. A format that loses its variant by mistake is also treated as retired, with no declared retirement fact to check against.
3. Refusal codes differ by entry path. All refusals are typed, but each path uses its own code: `profile.v2.builtin-bundle-load-failed`, `profile.v2.selection.not-found`, `IcFileErrorCode.DanglingReference` (IC selector), `AB_FORMAT_ROUTE_UNAVAILABLE` (format admission), and CLI exit 64 for an explicit retired profile ID versus exit 1 for a retired format byte.
Expected: The accepted "no silent fallback" rule in `AGENTS.md` (Immutable architecture and firmware rules) and the owner decision that a Desay route is refused with a typed refusal. Item 1 conflicts with "no silent fallback" for custom bytes. Item 2 should rest on a declared profile fact rather than an absence. Item 3 may be acceptable, but one documented refusal vocabulary is easier to test and explain.
Evidence: Review record `review-desay-opus1.md` (P3 section, 2026-12-10 14:39). Code: `FirmwareAbFormatPolicy.cs` `ConfigurableFormats` and `IsRetiredFormat`. Tests that pin each refusal path: `AbMergeRetiredFormatTests`, `IcRetiredAbRouteTests`, `SavedRuleCliCommandTests.RetiredFormat`, `AbMergeCliCommandTests.FormatAdmission` (`ExplicitProfileCannotSilentlySelectAnotherFormatAsync`).
Owner: unassigned; the firmware owner decides items 1 and 2, the commander routes item 3.
Resolution: none yet. The fix lane changed no behavior for these items.
