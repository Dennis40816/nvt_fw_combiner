# INX shared output finishing (item 55 slice 2)

State: local implementation in progress; base cce59f5a4, branch feature/1.3.0/55b-footer-write.
Risk: R3 firmware-owner; local patch only, no commit or publication authorized.

## Admission

Owner request: plan.out.md rows 2, 3 (naming), 4 and 6 (projection), plus catalog/customizations.yaml NfcInxFooter.
Implementation owner: Codex primary runtime; one writer.
Owned scope: existing footer declaration/compiler/adapter, Application composition and naming, Domain footer execution, affected tests/scripts and derived identity pins.
Non-goals: input reader/stripping, Presentation, CLI option, production session wiring, workflow support changes.

Searched: `rg -n 'VendorFooter|vendor.footer|vendor-footer|INX' src/NvtFwCombiner.Application/Composition src/NvtFwCombiner.Profiles/IcFiles src/NvtFwCombiner.Infrastructure/Composition profiles/ic-files`; `rg -n 'VendorFooter|AppendVendorFooter' src/NvtFwCombiner.Domain`; `rg -n 'CompileVendorFooter|VendorCapabilityDeclaration|IsVerified|IcVendorCapability' src tests`; concept-owners.md.
Semantic owners/disposition: reuse Domain VendorFooterBuilder/Calculator and CompositionEngine mutation trace; extend Profiles vendor declaration resolution; extend Application CompositionRunService finishing and existing output naming/bundle preparation. Reject route-post duplicate footer semantics. No new algorithm or composition executor.

## Reproduction

Normal AB, CtrlRAM Replace and General Merge cannot request INX: existing loader, lowering and adapter restrict the footer to Standard Merge. Standard lowering grows the initializer by replacing it with blank initialization; that cannot preserve a Replace reference. A delivery currently slices primary bytes and has no independent footer. Existing tests explicitly assert AB refusal. Replace final validations must run against the accepted payload before finishing.

## Evidence and residual gates

Pending narrow behavioral/compiler/architecture tests and builds, then fixed-patch review (maximum two rounds). Firmware-owner approval and independent byte evidence remain integration gates. NT51929 Standard Merge checksum32 is the only declared directly evidenced combination; synthetic tests cannot promote others.

## Local implementation and review round 1

Shared Domain finishing reuses VendorFooterBuilder/Calculator and the existing mutation recorder. Application validates the unchanged accepted payload before finishing. AB slices that payload, finishes each output with the same captured time, and hashes complete delivered bytes. Profile footer post lowering and its switches were removed. The declaration resolves the feature-owned filename mark and explicit verification combinations. No production session wiring was added.

Round 1 independent reviewer: inherited session model, reviewer role, high effort, read-only, no author conversation. Frozen 44-file snapshot matched. Scoped verdict FAIL at that snapshot:

- P1: the old LocalDate test still called removed WithVendorFooterCompilation. Migrated it to the shared run service, asserted unchanged compilation identity and marked name.
- P1 (static C# inference, not compiled): overloaded Apply with target-typed new could be ambiguous. Made OutputNameResolution explicit.
- P2: predecessor ADR amendment links. Disposition: the owner's explicit instruction forbids appending old ADRs. The active index now marks 0037/0092 partially superseded by 0100; the new amendment states retained and replaced scope. Old ADR files were not edited.

A final inspection also reused VendorOptionsSession's existing checksum32 selection default: projection supplies the declared choices and no selection; the session owns choosing its default.

## Executed evidence and blockers

- `python -B scripts/ic_files.py fmt --root profiles/ic-files`: succeeded, refreshed the vendor declaration, Standard rule and lock (3 files). This is mechanical formatting/lock generation, not firmware execution.
- UTF-8 decoding of all changed/new files and Python AST parsing: succeeded.
- `git --no-pager -c core.safecrlf=false diff --check`: passed.
- Source nonblank lines (src C#/AXAML): base 180460, local 180497, net +37.
- `pwsh -NoProfile -File out/run-n55b.ps1 -Phase red`: stopped at queue registration with access denied to D:/NvtFwCombiner-TestArea/pc-heavy-work-queue.md. No restore, build or test started. Escalated retry was rejected by the execution tool with `approval request failed` before process creation. No slot was obtained and no heavy command was started.
- No red/green runtime proof, 0-warning build, fresh behavior pass or Golden pass is claimed. The final commands are prepared in out/verify-n55b.ps1 (behavior, architecture, python and pins phases); each registers the queue, obtains a slot and uses only offline NuGet sources before executing.

The user-level test root query was empty in the restricted process; its existing process-level declaration is D:/NvtFwCombiner-TestArea and its temp child exists. The runner keeps that existing root unless the user-level declaration is readable. No new test root or user environment setting was created.

## Pending identity evidence

The IC lock is regenerated. V2 plan/capability pins have not been regenerated or certified: GeneratePublishedV2PlanFingerprintRows in Bootstrap.Tests cannot run without a heavy slot. The normal owner command is that test with detailed console output, followed (only for proven moved pins) by scripts/apply_ic_plan_fingerprints.py --replace-stale and the IC formatter. Inspect profiles/ic-files/catalog/*.yaml `v2-plan-fingerprint`, docs/contracts/canonical-capability-policy-v1.json, CanonicalCatalogSnapshotDigestTests and retained source-fingerprint assertions for changes from Standard rule UnitH3/tree identity. If the canonical policy changes, synchronize the existing reviewed-source-pins provider and its declared consumers. Do not invent pins or alter expected firmware bytes. Unregenerated identity pins and unexecuted gates block integration.

Searched: footer algorithm/execution (`VendorFooter|AppendVendorFooter`) reused Domain CompositionEngine.VendorFooter and VendorFooterBuilder/Calculator; naming (`rg -n 'ValidateCommitReceipt|BundleDelivery' src/NvtFwCombiner.Application/Composition -g 'CompositionRunService*.cs'`) extended the existing CompositionOutputPreparation/BundleIntent/RunService owners; projection (`CompileVendorFooter|IsVerified|IcVendorCapability`) extended the canonical loader/projector and reused VendorOptionsSession defaults.
Duplication: copies added 1 (_INX naming implementation, one shared owner); copies removed 1 (route-post footer lowering). Footer algorithms added 0, removed 0.

## Final review and local handoff

Round 2 (final, maximum two rounds): PASS-WITH-HUMAN-GATE for static review only. Reviewer compared all 49 entries in out/55b-review-round2.json with zero mismatches, checked the migrated caller, explicit overload, authority index/new amendment and session-owned default. No new concrete normal-use P0-P2 finding was identified. Builds, tests, Golden and identity regeneration remain BLOCKED, not passed. This patch is not integration-ready. No commit, push, GitHub write, download, main-checkout edit, credential access or edit to .github/nvt-testdata was performed.

Final C# import inspection read every touched existing C# file in full as UTF-8, checked the imported namespaces against the touched code, removed the displaced profile import, and found no duplicate using directives. Compiler confirmation remains blocked. Only evidence metadata was appended after the frozen review; production source remains unchanged.

### Required narrow gates (prepared, not executed)

| Project / command | Filter / scope |
| --- | --- |
| Application.Tests | FlashCodeFooterFinishingTests; PreviewUsesOneCapturedLocalTimeForFooter; FooterFinishingRetainsNamingPublicationAndCapabilityPin; CompositionExecutionBundleDeliveryTests; CompositionOutputBundleProposerTests |
| ProfileContract.Tests | IcVendorOptionsDeclarationTests; IcRuleIntegrity |
| Bootstrap.Tests | VendorFooterSharedHostTests; AbFooterFinishesEachPublishedFlashCode; IcPublishedPlanFingerprintTests |
| Architecture.Tests | VendorFooterPorts; VendorOptionsSession; SingleExecutionPort; ConceptOwnerRatchet |
| `python -B -m pytest` | tests/scripts/test_ic_files_vendor_options.py; tests/scripts/test_ic_files_rule_integrity.py |

The final scoped runner is out/verify-n55b.ps1. It performs queue registration and slot acquisition before any restore/build/test, then offline locked restore, explicit builds and filtered tests. The pins phase runs GeneratePublishedV2PlanFingerprintRows with detailed output. The queue access failure happened before every heavy action; no final-code build/test was possible in this environment. Required Golden execution remains distinct from synthetic byte evidence and a skipped or omitted case cannot be reported as passing.

### Blocked-file overlaps

| File | Concurrent owner |
| --- | --- |
| `docs/contracts/ui-ports-v1.md` | #1007, item46 |
| `profiles/ic-files/ic-files.lock.yaml` | item46, item45 |
| `profiles/ic-files/rules/standard-merge.yaml` | item45 |
| `profiles/ic-files/schema/routes.schema.json` | item46 |
| `scripts/ic_files_integrity.py` | item46 |
| `src/NvtFwCombiner.Application/Composition/CompositionExecutionExperience.cs` | item46 |
| `src/NvtFwCombiner.Profiles/IcFiles/IcRuleBinder.cs` | #1007 |

No changed path matched #1010 or #1015 in the supplied blocked-files snapshot. Changes to overlapping files are limited to footer authority, finishing, naming/verification projection or the mechanical lock.
