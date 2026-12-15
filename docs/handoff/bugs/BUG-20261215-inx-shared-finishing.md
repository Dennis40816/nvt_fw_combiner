# INX shared output finishing (item 55 slice 2)

State: implemented; base cce59f5a4, branch feature/1.3.0/55b-footer-write.
Risk: R3 firmware-owner.

## Admission

Owner request: plan.out.md rows 2, 3 (naming), 4 and 6 (projection), plus catalog/customizations.yaml NfcInxFooter.
Implementation owner: Codex primary runtime; one writer.
Owned scope: existing footer declaration/compiler/adapter, Application composition and naming, Domain footer execution, affected tests/scripts and derived identity pins.
Non-goals: input reader/stripping, Presentation, CLI option, production session wiring, workflow support changes.

Searched: `rg -n 'VendorFooter|vendor.footer|vendor-footer|INX' src/NvtFwCombiner.Application/Composition src/NvtFwCombiner.Profiles/IcFiles src/NvtFwCombiner.Infrastructure/Composition profiles/ic-files`; `rg -n 'VendorFooter|AppendVendorFooter' src/NvtFwCombiner.Domain`; `rg -n 'CompileVendorFooter|VendorCapabilityDeclaration|IsVerified|IcVendorCapability' src tests`; concept-owners.md.
Semantic owners/disposition: reuse Domain VendorFooterBuilder/Calculator and CompositionEngine mutation trace; extend Profiles vendor declaration resolution; extend Application CompositionRunService finishing and existing output naming/bundle preparation. Reject route-post duplicate footer semantics. No new algorithm or composition executor.

## Reproduction

Normal AB, CtrlRAM Replace and General Merge cannot request INX: existing loader, lowering and adapter restrict the footer to Standard Merge. Standard lowering grows the initializer by replacing it with blank initialization; that cannot preserve a Replace reference. A delivery currently slices primary bytes and has no independent footer. Existing tests explicitly assert AB refusal. Replace final validations must run against the accepted payload before finishing.

## Implementation

Shared Domain finishing reuses VendorFooterBuilder/Calculator and the existing mutation recorder.
Application validates the unchanged accepted payload before finishing. AB slices that payload,
finishes each output with the same captured time, and hashes complete delivered bytes. The compiler
footer lowering was removed. The declaration resolves the feature-owned filename mark and the
explicit verification combinations. No production session wiring was added.

The Standard Merge footer setting and post step are removed with the lowering, and
`NfcInxFooter` is on for the ICs that declare the footer. Every capability fingerprint
of an IC-file route includes the IC tree digest, so any IC file change moves all of them:
with the previous pins the product catalog did not load (`capability.catalog.source-invalid`,
2026-12-15). The policy, output baseline recipes, Golden manifest and testdata pin are
re-pinned in this change. Only identity values change.

Duplication: copies added 1 (`_INX` naming, one shared owner); copies removed 1 (footer lowering).
Footer algorithms added 0, removed 0.

A second review of the branch found three footer-on defects. A TP-only CtrlRAM Replace output got
a footer, because the declaration listed the `-tp-work` routes and that output names no artifact
type. The declaration now lists the 70 FlashCode routes only. A bundle with custom names dropped
those names when the footer mark was added. The Report hex diff refused a snapshot because the
payload is 16 bytes shorter than the reported output. Each has a test or a guarded comment.

## Review

Static review by the implementation runtime: two rounds, last round PASS-WITH-HUMAN-GATE. Local
build, test and pre-push results are reported in the pull request. Firmware-owner approval and
independent byte evidence remain integration gates. NT51929 Standard Merge checksum32 is the only
declared directly evidenced combination; synthetic tests do not promote others.
