# Architecture Decision Record Index

Read the [lifecycle rules](README.md) before treating a decision as authority.
Current includes proposals, which remain under review and are not implementation
authority; partially superseded records govern only their retained scope.
Archived records are retained for historical tracing.

## Current

| Number | Title | Status | Successor | Topic |
| --- | --- | --- | --- | --- |
| 0001 | [Use Clean Architecture with explicit firmware-domain boundaries](0001-clean-architecture.md) | Accepted | — | architecture |
| 0002 | [Use a constrained external Python worker for CRC and approved header transforms](0002-external-python-crc-worker.md) | Accepted | — | processors |
| 0003 | [Use one composition engine for Merge and Replace](0003-unified-composition-engine.md) | Partially superseded | 0099 | composition |
| 0004 | [Keep Experience and Region Access Orthogonal to Execution](0004-orthogonal-experience-access-policy.md) | Partially superseded | 0099 | authoring |
| 0005 | [Model Replace personas and General layouts as authoring policies](0005-replace-personas-and-general-mapping.md) | Partially superseded | 0099 | General Replace |
| 0006 | [External Combiner Tool Runner for CRC/Header Processing](0006-external-combiner-tool-runner.md) | Accepted | — | processors |
| 0007 | [Dev0 Contract Scope, Region Model Refinements, and Saved Rule Promotion](0007-dev0-contract-scope-and-region-model.md) | Accepted | — | authoring |
| 0011 | [Extract Declared DP Ranges From Nonstandard Standard Merge Inputs](0011-standard-merge-dp-source-size-policy.md) | Partially superseded | 0045 | Standard Merge |
| 0012 | [CMI DP Metadata and NVT Backup FWConfig Selection](0012-cmi-dp-and-nvt-fwconfig-metadata.md) | Partially superseded | 0015 | metadata |
| 0013 | [TP Binary Model and Report Semantic Projection](0013-tp-binary-model-and-report-semantic-projection.md) | Partially superseded | 0015 | metadata |
| 0014 | [Raw Binary Utility Editor](0014-raw-binary-utility-editor.md) | Partially superseded | 0099 | UI |
| 0015 | [Use canonical firmware-family maps and one compiled composition boundary](0015-canonical-firmware-map-and-compiled-composition.md) | Partially superseded | 0099 | composition |
| 0016 | [Use closed typed firmware metadata values and decoding rules](0016-typed-firmware-metadata-values.md) | Accepted | — | metadata |
| 0017 | [Bind firmware fact aliases to explicit maps](0017-map-bound-fact-aliases.md) | Accepted | — | metadata |
| 0018 | [V2 Runtime Admission for the Closed Merge and DP Replace Subsets](0018-v2-runtime-admission.md) | Accepted | — | runtime admission |
| 0019 | [V2 General Merge Logical-Output Admission](0019-general-merge-logical-output-v2.md) | Accepted | — | General Merge |
| 0020 | [V2 Runtime Reference-Replace Admission](0020-v2-runtime-reference-replace.md) | Partially superseded | 0099 | Replace |
| 0022 | [Canonical Contract Schema Materialization](0022-canonical-contract-schema-materialization.md) | Accepted | — | schemas |
| 0024 | [CtrlRAM TP-BIN and Full-Flash Base Convergence](0024-ctrlram-tp-and-flash-base-convergence.md) | Accepted | — | CtrlRAM |
| 0025 | [Canonical Firmware-Family Materialization](0025-canonical-firmware-family-materialization.md) | Accepted | — | firmware families |
| 0026 | [Drive composition progress UI from typed Application phases](0026-typed-composition-run-progress.md) | Accepted | — | UI |
| 0027 | [Preserve firmware evidence during end-to-end performance remediation](0027-evidence-preserving-performance-remediation.md) | Partially superseded | 0099 | performance |
| 0028 | [Capability-Driven Shared Hex Viewport](0028-capability-driven-shared-hex-viewport.md) | Accepted | — | UI |
| 0029 | [Explicit FWConfig version write routes](0029-explicit-fwconfig-version-write-routes.md) | Accepted | — | FWConfig |
| 0030 | [Production firmware admission does not use golden hashes](0030-production-firmware-admission-without-golden-hashes.md) | Accepted | — | runtime admission |
| 0031 | [CtrlRAM routing uses IC identity, profile intervals, and build plans](0031-ctrlram-profile-intervals-and-build-plan-authority.md) | Accepted | — | CtrlRAM |
| 0032 | [Re-admit AB Code through typed production authority](0032-ab-code-production-readmission.md) | Accepted | — | AB Merge |
| 0033 | [Promote stable releases through one protected CI workflow](0033-ci-owned-stable-release-promotion.md) | Accepted | — | release |
| 0034 | [Render AB output names from execution snapshots](0034-ab-output-name-contract.md) | Partially superseded | 0036 | AB Merge |
| 0035 | [Scope AB slot-layout selection to NT51950](0035-ab-topology-operator-selection.md) | Accepted | — | AB Merge |
| 0036 | [Resolve output identity safely and render AB FlashCode names](0036-output-destination-and-ab-naming-v2.md) | Accepted | — | output naming |
| 0037 | [Deliver an optional perfect-family A FlashCode with one AB build](0037-perfect-family-ab-a-flashcode-delivery.md) | Partially superseded | 0100 | AB Merge |
| 0038 | [Versioned publication policy and evidence status](0038-versioned-publication-policy-and-evidence-status.md) | Accepted | — | publication |
| 0039 | [Separate perfect-like families from shared-part relationships](0039-perfect-like-and-shared-part-families.md) | Accepted | — | firmware families |
| 0040 | [Resolve canonical metadata definitions and artifact prerequisites by exact reference](0040-canonical-metadata-definition-references-and-prerequisites.md) | Partially superseded | 0048 | metadata |
| 0041 | [Keep perfect-family semantics and compile partial sharing through typed fact references](0041-perfect-family-and-typed-shared-fact-relationships.md) | Accepted | — | firmware families |
| 0042 | [Retire NT51920, NT51925, NT51930, and NT51931 from 0.10.x](0042-retire-nt51920-nt51925-nt51930-nt51931.md) | Accepted | — | IC support |
| 0043 | [Resolve NT51928 dual-capacity composition through one capability and selection groups](0043-nt51928-dual-capacity-and-selection-groups.md) | Accepted | — | Standard Merge |
| 0044 | [Bind General selected files to content-authoritative snapshots](0044-content-authoritative-general-selected-files.md) | Partially superseded | 0099 | General |
| 0045 | [Canonical source projections and FlashCode admission](0045-canonical-source-projections-and-flashcode-admission.md) | Partially superseded | 0099 | source projections |
| 0046 | [Separate reviewed capability identity from per-compilation identity](0046-capability-and-compilation-fingerprint-boundary.md) | Partially superseded | 0099 | identity |
| 0047 | [Application owns General occupancy and resource admission](0047-general-occupancy-and-resource-admission.md) | Partially superseded | 0099 | General |
| 0048 | [Separate headless slot readiness from inspection health](0048-headless-slot-readiness-and-compilation-identity.md) | Partially superseded | 0099 | input readiness |
| 0049 | [Unify observable preload lifecycle without unifying feature semantics](0049-unified-preload-lifecycle.md) | Partially superseded | 0099 | startup |
| 0050 | [Deliver optional output bundles through one atomic host boundary](0050-atomic-output-bundle-delivery.md) | Accepted | — | output delivery |
| 0051 | [Manage application versions through a stable launcher and side-by-side payloads](0051-managed-version-installation-and-activation.md) | Accepted | — | release |
| 0052 | [Bind CtrlRAM report metadata to an exact Standard map](0052-exact-ctrlram-report-metadata-counterpart.md) | Accepted | — | metadata |
| 0053 | [Resolve update sources through one fixed registry](0053-fixed-update-source-registry.md) | Partially superseded | 0066 | updates |
| 0055 | [Runtime Reference-Replace Supported Admission](0055-runtime-reference-replace-supported-admission.md) | Partially superseded | 0099 | Replace |
| 0056 | [Update the launcher through an immutable bootstrap trust anchor](0056-rollback-safe-launcher-self-update.md) | Accepted | — | launcher |
| 0057 | [v0.9.16 Black-box Parity Certification](0057-v0916-black-box-parity-certification.md) | Accepted | — | parity |
| 0058 | [Deliver an exact update handoff and a genuine 1.0.1 validation package](0058-release-update-handoff-and-upgrade-validation.md) | Accepted | — | release |
| 0060 | [Use one temporary complete-release-package ceiling](0060-temporary-release-package-size-ceiling.md) | Accepted | — | release |
| 0062 | [Single-entry Launcher and first-run managed Setup](0062-first-run-managed-setup.md) | Partially superseded | 0094 | launcher |
| 0063 | [Read-only managed Setup recovery diagnosis](0063-managed-setup-recovery-diagnosis.md) | Accepted | — | launcher |
| 0064 | [Explicit Windows child-handle containment](0064-windows-child-handle-containment.md) | Accepted | — | processes |
| 0065 | [Exact managed Setup recovery execution](0065-managed-setup-recovery-execution.md) | Accepted | — | launcher |
| 0066 | [Add per-version notification policy through existing update owners](0066-update-catalog-v2-notification-policy.md) | Accepted | — | updates |
| 0067 | [Synchronize one certified input-only canonical evidence case into the reviewed release snapshot](0067-release-synchronized-canonical-input-evidence.md) | Accepted | — | Golden evidence |
| 0068 | [One writer for source-derived repository files](0068-derived-file-synchronization.md) | Accepted | — | repository tooling |
| 0069 | [Application Input Diagnostic Evidence](0069-input-diagnostic-evidence.md) | Accepted | — | input diagnostics |
| 0072 | [Admit Event Buffer configuration separately from firmware effects](0072-event-buffer-format-configuration.md) | Partially superseded | 0099 | configuration |
| 0073 | [Transactional Toolchain runtime selection](0073-toolchain-runtime-selection.md) | Accepted | — | toolchain |
| 0074 | [Profile-owned AB Code symmetry](0074-profile-owned-ab-symmetry.md) | Accepted | — | AB Merge |
| 0075 | [Bounded bundle preloading inside the required catalog stage](0075-bounded-catalog-bundle-preload.md) | Accepted | — | startup |
| 0076 | [Layout-declared NVT end flag](0076-layout-declared-nvt-end-flag.md) | Proposed | — | FWConfig |
| 0077 | [Pre-built profile catalog from build-time bundle admission](0077-prebuilt-profile-catalog.md) | Partially superseded | 0088, 0099 | catalog |
| 0078 | [Predecessor comparison for 1.x releases](0078-predecessor-comparison-for-1x-releases.md) | Accepted | — | parity |
| 0079 | [Test architecture: selection groups, categories, class size and UI smoke scheduling](0079-test-architecture.md) | Accepted | — | testing |
| 0080 | [Retire capability-reuse history replay and reset the development flow](0080-governance-reset.md) | Accepted | — | governance · [clean base merge amendment](../governance/development-execution-workflow.md#review-records-after-clean-base-merges) |
| 0081 | [Bounded, observed cleanup for external tool processes](0081-external-process-cleanup.md) | Accepted | — | processes |
| 0082 | [Window close, recovery, and publication lifetime](0082-window-lifetime.md) | Accepted | — | UI |
| 0083 | [NVT Core boundary and package consumption](0083-nvt-core-boundary-and-package-consumption.md) | Accepted | — | Core packages |
| 0084 | [Prepare isolated NT51925 Standard Merge and CtrlRAM Replace candidates](0084-restore-nt51925-standard-merge-and-ctrlram-replace.md) | Partially superseded | 0099 | IC support |
| 0086 | [User scripts in Saved Rules through the staged host](0086-user-scripts-in-saved-rules.md) | Proposed | — | Saved Rules |
| 0088 | [Bind embedded IC files to the reviewed executable release](0088-embedded-ic-file-receipt.md) | Accepted | — | IC custody |
| 0089 | [Exclusive merge step](0089-exclusive-merge-step.md) | Partially superseded | 0090 | Standard Merge |
| 0090 | [Separate NT51951 LDC slot](0090-nt51951-separate-ldc-slot.md) | Accepted | — | Standard Merge |
| 0092 | [Generic vendor options port](0092-generic-vendor-options-port.md) | Partially superseded | 0100 | UI |
| 0093 | [Aggregate source size, one shared evaluation, same-batch retirement](0093-source-size-shared-evaluation-and-retirement.md) | Accepted | — | governance |
| 0094 | [Launcher startup waits](0094-launcher-startup-waits.md) | Accepted | — | launcher |
| 0095 | [Retire the unused IC file editor](0095-retire-ic-file-editor.md) | Accepted | — | IC files |
| 0096 | [Declare Customization Features in the IC catalog](0096-customization-features.md) | Proposed | — | catalog |
| 0097 | [Return pre-run refusals as results](0097-pre-run-refusal-result.md) | Accepted | — | composition |
| 0098 | [Normal AB output delivery](0098-normal-ab-output-delivery.md) | Accepted | — | output delivery |
| 0099 | [Retire General Replace](0099-retire-general-replace.md) | Accepted | — | composition |
| 0100 | [Shared FlashCode footer finishing](0100-shared-flashcode-footer-finishing.md) | Accepted | — | output finishing |
| 0103 | [Propose the output footer from a Merge input](0103-merge-input-footer-proposal.md) | Accepted | — | output finishing |

## Archived

| Number | Title | Status | Successor | Topic |
| --- | --- | --- | --- | --- |
| 0008 | [Project Canonical IC Facts Through a Read-Only Metadata Facade](0008-ic-metadata-facade.md) | Superseded | 0015 | metadata |
| 0009 | [Compile General Replace binary patches as explicit mappings](0009-general-replace-binary-patch-authoring.md) | Superseded | 0099 | General Replace |
| 0021 | [accepted-artifact snapshot consolidation amendment](0021-code-size-ratchet-accepted-artifact-amendment.md) | Superseded | 0080 | governance |
| 0021 | [Code-Size Ratchet and Convergence](0021-code-size-ratchet-and-convergence.md) | Superseded | 0080 | governance |
| 0021 | [normative appendix — current-session System Activity](0021-code-size-ratchet-system-activity-amendment.md) | Superseded | 0080 | governance |
| 0023 | [NT51926 CtrlRAM V2 TP-Work Boundary](0023-nt51926-ctrlram-v2-tp-work-boundary.md) | Superseded | 0024 | CtrlRAM |
| 0054 | [Finalize capability-reuse records against a reviewed Git state](0054-finalize-capability-reuse-records.md) | Superseded | 0080 | governance |
| 0059 | [Activate one audited trusted initial capability checkpoint](0059-trusted-initial-capability-checkpoint.md) | Superseded | 0080 | governance |
| 0061 | [Normalize tree-transparent containment merges in evidence history](0061-tree-transparent-merge-history-normalization.md) | Superseded | 0080 | governance |
| 0070 | [Separate bounded local R1 work from integration admission](0070-bounded-local-r1-continuation.md) | Superseded | 0080 | governance |
| 0071 | [Preserve change provenance with unique final integration ownership](0071-final-integration-path-ownership.md) | Superseded | 0080 | governance |
| 0087 | [One rule run service](0087-one-rule-run-service.md) | Historical | — | rule execution |
| 0091 | [Saved Rule Earlier Published Parent Identities](0091-saved-rule-earlier-published-parents.md) | Superseded | 0015 | Saved Rules |

ADR 0021 currently names three separate files; each has its own row above.
Numbering and file locations are unchanged in this index.

Run `python scripts/check_adr_index.py` from the repository root for an advisory
consistency check. It prints warnings and always exits zero; it is not a
verification or CI gate.
