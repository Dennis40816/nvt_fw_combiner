# NVT FW Combiner（NFC）實作規格

> 文件狀態：`1.3.0 Development; release gates pending`
> 文件版本：`1.3.0-g.5`
> 文件基準日期：`2026-09-10`
> 產品名稱：`NVT FW Combiner`
> 短名：`NFC`
> Repository：`Dennis40816/nvt_fw_combiner`
> 可見性：`Public`（owner 於 2026-07-22 決定維持至 stable `v1.0.0` 完成；其後改為 `Private`）
> License：`MIT`（只涵蓋新 NFC 原創內容；`refcode/` 依個別來源與所有權處理）
> 本文件目的：鎖定產品、Composition 架構、資料契約、Codex 治理、CI/CD、里程碑與後續開發順序。

---

## 0. 文件使用原則

本文件 [`SPEC.md`](SPEC.md) 是 repository 內唯一的產品與高階工程規格來源。其他文件只補充特定範圍，不複製整份規格。

1. 架構決策寫入 `docs/adr/`；已核准 ADR 對其涵蓋議題優先。
2. 可執行契約以 JSON Schema、C#/Python 型別、測試、build properties 與 CI 為準。
3. root 與 nested `AGENTS.md` 只描述 agent 執行規則；不重複產品需求。
4. profile 與 golden regression 是 firmware 行為的可驗證依據；UI 顯示不能取代 byte-level 證據。
5. `refcode/` 是 immutable evidence，不可被 production project reference、編譯、執行或打包。
6. MIT scope 與 reference/third-party 邊界依 [`docs/governance/license-scope.md`](docs/governance/license-scope.md)。
7. Repository 名稱固定為 `nvt_fw_combiner`；solution/namespace 使用 `NvtFwCombiner`；產品 UI 使用 `NVT FW Combiner`。
8. `.NET SDK` 由 `global.json` pin，並由 `scripts/install-dotnet.ps1` / `.sh` 安裝。
9. `v0.1.0-dev.0` 是 init/bootstrap node；後續 tag 規則見 [`docs/governance/development-tags.md`](docs/governance/development-tags.md)。

本 baseline 不宣稱任何 IC 已達 production parity。Exact legacy `combiner.exe` version, invocation, fields, order, read ranges, write ranges, and golden evidence are supplied by the owner later. Codex must not infer CRC/header behavior from reference names alone.

## 0.1 Current owner priority

NT51925 candidate amendment (owner decision 334, 2026-10-07: 「我覺得是這樣 925 先獨立一張 map 確認完全一致才使用 perfect family」):
[ADR 0084](docs/adr/0084-restore-nt51925-standard-merge-and-ctrlram-replace.md)
restores Standard Merge and CtrlRAM Replace for NT51925 in NFC 1.2.2 from
v1.2.1, with core integration targeted at 1.3.0 and 1.2.x becoming a correction
line afterwards. NT51925 owns a separate map, family and candidate bundles.
The original amendment retained NT51923 and NT51926 v1.2.1 identities and Saved Rules resolution.
Following the owner direction of 2026-10-14 01:20, PR4b opens both NT51925
workflows for unverified candidate authoring and execution. They stay
Candidate/ContractOnly, every output name carries `_UNVERIFIED`, and every
profile promotion blocker remains. Support promotion still requires independent
Golden evidence for the declared FW versions and topologies and a separate R3
owner approval. A later family join requires the official map proving identical
facts and separate owner approval. NT51920, NT51930 and NT51931 remain retired.
This amendment does not promote support or declare a release.

The 1.3.0 IC switch requires older Customized Merge rules to be recreated.
Under the 2026-12-12 owner decision, `saved-rule validate` and `saved-rule mappings`
require the current exact parent for 2.0 files. [Saved Rule 3.0](docs/contracts/saved-composition-rule-v3.md)
checks the IC against the current Customized Merge catalog on each use.
The CLI builds a script-free 3.0 rule with `run <rule.json>` and one
`--slot name=path` per distinct slot through the same Customized Merge session.


The owner-approved `1.1.10` scope retires the dedicated `dp-replace`
experience. Active UI/CLI authoring, typed services, runtime registrations and
packaged DP profiles are removed. Old trusted declarations remain readable,
but otherwise valid compilation reaching the existing Profiles `Succeed`
boundary returns `profile.v2.plan.retired-experience` and no compiled artifact
or public plan. Earlier admission failures keep their original typed result.
The old CLI command must fail without General fallback or output/report side
effects. Historical DP Report/History identities remain readable.

This retirement preserves the single planner/executor, shared structural
Replace lowering, canonical DP/LDC/TP facts, DPCMI and Perfect relationships.
Generic full-image and CtrlRAM Reference metadata use explicit canonical family
views and the shared catalog/inspector independently of DP execution. The five
surviving experiences retain independent mutable sessions. CtrlRAM AB Replace
is a separate 1.1.10 requirement whose bank/processor write authority and
independent Golden evidence must be established before claiming support.
The [delivery checklist](docs/ui/v1.1.10-delivery.md) distinguishes local
implementation, verification, integration and remaining evidence.

The following earlier version records describe the pre-retirement baseline:

`0.10.7` is the internal final-effect candidate. By owner decision on
2026-08-24, ordinary DP Replace authoring is hidden in `0.10.7` and the initial
`1.0.0`; all profiles, compiler/executor semantics, publication/evidence facts,
and Golden regressions remain retained. Published `v1.1.0` made no decision to
retire or reopen the feature; the later owner retirement decision above supersedes that state. The
preceding `0.10.6` managed-version implementation follows the owner-approved
specification and ADR 0051. This does not waive the public `1.0.0`
release/security gates. It builds on the
completed `0.10.5` bounded lifecycle contract in ADR 0049. The
stable `v0.10.4` package preserved one Application-owned accepted-session route
for all six Merge/Replace workflows, truthful foreground catalog progress,
Dark-theme/reduced-motion presentation, and the additional duplicate-path
retirement. Its exact published package did not reproduce the controlled 700 ms
Home-window target: the recorded medians were 777.090 ms and 806.930 ms against
a 782.368 ms control, so the absolute performance gate remains an explicit
residual rather than a release-pass claim. Profiles remains the compilation
authority, Infrastructure owns adapters, Presentation and CLI consume the same
typed use cases, and Bootstrap contains composition-root/lifetime wiring only.
`v0.10.5` does not convert function availability or golden observations into
support certification and does not change profile, schema, firmware-family,
processor-protocol, report-wire, naming, or golden byte authority. Independent
`0.9.17`/`0.9.18` maintenance releases remain historical upgrade sources rather
than alternate `0.10.x` architecture authority. The remaining sequence is
maintained in [NFC Roadmap](docs/architecture/nfc_roadmap.md).
Publication is permitted only after independent review, firmware-owner
approval, protected CI, package verification, and release-owner approval; an
omitted external gate must remain explicit rather than being described as
passing.

- `v0.9.11` is the accepted predecessor for `0.9.12`; no older performance or reconstruction branch may replace that lineage.
- NT51928 non-NB references NT51927 canonical Initial Code and TP facts
  through typed `SharedFactRelationship` roles `initial-code-shared` and
  `tp-shared`; the two ICs are not a perfect family. NT51928 admits one
  `0x40000` form without LDC that directly follows the shared NT51927
  composition and one `0x80000` form with its distinct LDC
  `[0x40000,0x62000)`. Before DP retirement, Standard Merge and DP Replace each exposed one public
  capability. Standard Merge LDC absence selects the `0x40000` candidate;
  supplied LDC selects `0x80000` and must pass structural validation without
  fallback. The retired DP Replace resolved from accepted Reference length. NT51928 NB
  remains excluded.
- The approved `0.10.x` NT51950/NT51951 target exposes single and the
  owner-confirmed exact
  2-IC Cascade CtrlRAM plan with identical TP offsets. The Cascade record starts
  at `0x33200`, uses stride `0x1400`, writes only Diff CtrlRAM
  `[+0x000,+0x910)`, and preserves Diff NF `[+0x910,+0x1400)` from the
  immutable reference. The legacy outer envelope `[0x33200,0x34600)` is one
  complete record, not contiguous AE write authority. Their 256/512 KiB
  container capacities remain distinct, LDC is packaged inside DP, and AB stays
  separate.
- Common FW starts at `1.0.0`. NT51926 alone has two current runtime intervals; one-profile ICs do not block on missing or future informational version values. PID never selects a route.
- In the pre-retirement compatibility runtime, NT51930 exposes only single and
  `2–13`, while NT51927/NT51928 expose only single/2/3. The `0.10.x` target
  does not migrate NT51930; #221 removes it. For every admitted route, a decoded
  FWConfig chip count may cross-check the chosen plan and may require
  confirmation, but never silently chooses family or creates a plan.

- `v0.9.10` (`b0266f312a67d644475731153b1af82f7eadcc95`) is the only accepted predecessor for `0.9.11`. The premature `0.9.11.10` lineage is recovery evidence only and cannot be merged or released as-is.
- The measured startup lifecycle opens a meaningful Home screen first, warms immutable catalog projections on a worker thread, then materializes common page visual trees at background dispatcher priority. Warm-up cannot navigate, read user firmware, mutate a profile, launch an external processor, select support, or acquire Build authority.
- `v0.10.4` used an exact compressed single-file, self-contained `win-x64` 700 ms Home-window target on the controlled owner machine after one unscored warm-up and across five measured launches. The stable release preserved all safety and publication gates but its exact published package did not reproduce that target; the miss remains an explicit performance residual for later measured work. Shell construction cannot force canonical catalog publication, and Home workflow commands remain unavailable until the background load publishes the canonical IC/default/profile choices on the UI thread. This is a reproducible package observation, not a universal CI timing threshold.
- Main EXE at or below 70,000,000 bytes is a soft optimization target. Its hard ceiling is temporarily 100,000,000 bytes (owner decision 2026-12-09 14:22, to keep composite ReadyToRun startup performance). The ceiling returns to 80,000,000 bytes when the code-size reduction and logic-layer refactoring are complete; it may only decrease until then. Until reviewed package-size reduction is accepted, the complete release ZIP uses the temporary inclusive 134,217,728-byte ceiling from ADR 0060; required safety, profiles, processors, evidence, accessibility, and self-contained runtime content cannot be removed merely to meet a smaller number. Version 1.0.2 is a one-time fresh/manual installation and does not claim managed auto-upgrade from immutable 1.0.0 or 1.0.1.

- Post-commit background report preparation is an explicit `0.9.10` requirement. A successful Build publishes the atomically committed output identity as soon as the BIN is usable, while complete JSON, Hex Diff, and history projection continue off the dispatcher. Preview and uncommitted failures publish no artifact, and the run retains command ownership until the complete report is ready.

- AB Code architecture was re-admitted under ADR 0032 in `v0.9.14`. The `0.9.15` release scope exposes only the declared NT51919/NT51929/NT51932, NT51950 `1 IC`/`Cascade`, and selector-free NT51951 function-open profiles through the shared Application boundary. Typed profile authority, exact ranges, relocation/integrity contracts, direct golden evidence, and firmware-owner approval still gate support certification and release; metadata cannot admit, select, or promote a route.
- In AB Normal mode (Dummy DP Off), NT51919, NT51929, NT51932, NT51950, and NT51951 must initialize from a full submitted DP_AB container before applying profile-declared TPA/TPB overlays. NT51919/NT51929/NT51932 consume one owner-declared `PerfectFamilyRelationship` firmware definition; requested-member evidence and publication remain explicit. This direction does not infer NT51950/NT51951 ranges, topology branches, CRC behavior, output sizes, or support promotion from Normal Merge.
- `v1.1.4` adds explicitly selected AB Dummy DP for NT51919/NT51929/NT51932, NT51950 single/cascade and selector-free NT51951, excluding NT51952. It defaults Off. Enabling requires confirmation that Dummy Byte `0xFF` replaces all non-TP output; Cancel leaves state unchanged. Confirmation clears only the DP selection, never its source file, disables DP input and preserves TP selections and same-TP behavior. Switching Off does not restore DP selection. The existing profile/compiler/planner/executor retains the approved TP placements, relocation and processor semantics while all non-TP output, including gaps and tails, is `0xFF`; absent DP never implicitly enables this mode. The [accepted Dummy map inventory](docs/ui/v1.1.x-ab-dummy-dp-handoff.md) owns the detailed ranges. Independent complete-output map-based tests and exact-write-range review verify Dummy behavior without claiming certified Dummy Golden or support promotion; AB Normal/Off retains its existing Golden obligations and firmware-owner gates.
- The first `v0.9.14` AB pilot treats NT51919/NT51929/NT51932 as one owner-confirmed perfect family whose AB layout is version-independent and whose route does not depend on IC Number. Its exact 512 KiB DP_AB container exposes DP1 `[0x00000,0x40000)` and DP2 `[0x40000,0x80000)`; both banks reuse the same IC-owned three-byte CMI DP layout through separate typed views. TPA and TPB each require the complete compiled 256 KiB TP-native source view, may use the same or different firmware versions, and must each expose its own decoded TP version. Version metadata is informational and cannot select or reject the route; unreadable metadata displays `Unknown` plus a non-blocking warning. A shorter input remains Build-blocking because it does not cover the compiled required end. A compatible FlashCode may supply either TP view; non-authoritative trailing bytes are ignored without mutating the source, while the report preserves the actual source identity and accepted execution snapshot.
- Firmware ranges, aliases, metadata locators, capability evidence, workflow profiles, and execution promotion must converge through the embedded IC files (ADR 0088) and one compiled composition boundary defined by ADR 0015. Migration preserves current promotion stages and blockers; map coverage never grants Build authority.
- The 1.1.10 [TP count admission amendment](docs/adr/0035-ab-topology-operator-selection.md#2026-09-21-amendment-tp-count-validity-and-ab-pair-equality) requires each compiled `TpFirmware` input to expose a readable positive IC Count from its accepted source prefix. Zero and unreadable counts are distinct blocking errors in authoring and execution. Only AB compares TPA/TPB counts for equality; raw CtrlRAM sections, ReferenceImage and arbitrary General inputs retain their declared contracts.
- Normal/Standard Merge includes NT51950 and NT51951 through the DP Perspective selected-container policy. Current owner golden cases are recorded; firmware-owner sign-off is still required before production promotion.
- From 1.3.0, every AB Merge Build whose current profile permits Dummy DP also saves the Dummy DP intermediate by default, without an opt-out. Normal mode publishes the normal image and the intermediate as one required delivery; explicit Dummy mode publishes only its existing output, and profiles that do not permit Dummy retain one normal output. The intermediate uses the same accepted TP snapshots, topology, compiled Dummy map, processors, validations and naming renderer as explicit Dummy mode. Primary filename/path overrides apply only to the primary image; the intermediate keeps its canonical Dummy filename in the same destination. Equal primary/intermediate names are rejected. Both outputs must pass input/reference/report alias protection. A loose intermediate follows the same overwrite policy as the primary output: an existing file is replaced only where the primary could be replaced, and a read-only one is refused before anything is published. Both images form one required delivery: a compilation or validation failure publishes neither. Bundle delivery promotes both at once. Loose delivery of two files is not atomic: it publishes the intermediate first and the primary image last, so a new primary image never exists without its intermediate. An existing primary output that is read-only is refused before anything is published. If the primary replacement fails, the app removes the intermediate it created, or restores the earlier intermediate it replaced, and the earlier primary output stays unchanged. If that removal or restore fails, the refusal names the leftover path. If the process stops between the two moves, the intermediate can remain without a new primary image. Cancellation is honored before publication starts and not between the two moves. The Report retains the intermediate filename, byte length and SHA-256 in its delivery manifest. AB CtrlRAM Replace is outside this change.
- In AB Dummy DP, both DP filename tokens are `Dummy`, with no claimed DP version or source hash. Report records the compiled `0xFF` initialization provenance and one informational non-TP-fill message. TP tokens, local date and effective overrides are unchanged; AB Normal with unreadable DP metadata still uses its existing placeholder and warning.
- CtrlRAM Replace requires legacy `combiner.exe` CRC/header recalculation after replacement. Combiner `1.14.0` is imported under `external-tools/legacy-combiner/1.14.0/` and is pinned by SHA-256 manifest.
- Owner-provided postbuild scripts are the behavioral truth for CtrlRAM Replace command order; mmap files explain offsets and sizes; TP Overview is the documentation baseline to correct when it conflicts with postbuild/mmap evidence.
- CtrlRAM postbuild command sequences must be generated as structured command/argv data and tested against the hsi Combiner guide, not assembled as one shell command string. NT51927 requires explicit single, 2IC, and 3IC Replace branches.
- Output naming is profile-owned and resolves the selected canonical IC plus accepted execution snapshots. AB follows ADR 0036's `NT519xx_FlashCode_A_DmmmmTvvvv_B_DmmmmTvvvv_yyyyMMdd.bin` form; its DP tokens use CMI Reg16h-18h facts and its TP tokens use validated FW version/sub-version bytes. Every mode uses the local calendar date of the running computer at the one run-start instant, and the effective user override as its public output/report identity. An existing output may be atomically replaced only when it is not any selected input path. UI never infers version bytes from file names.
- NT51950/NT51951 normal Merge uses an absolute DP copy, then replace steps for TP and selected primary LDC windows without conflict failures or warnings. The NT51951 256 KiB Standard Merge route, including its LDC selection, is removed (owner decision Q291, 2026-12-15). No route uses exclusive merge; only the mechanism and its tests remain. Absolute means `CopyRange` with `reject`; replace means `ReplaceRange` or `replace-existing`; exclusive means `ExclusiveMerge`; the former DP Replace preservation contract below is historical. Standard Merge DP inputs are limited to the owner-confirmed DP Perspective sizes `0x40000`, `0x80000`, and `0x100000` for NT51950, and `0x80000` and `0x100000` for NT51951; the Standard Merge output has the length of the longest captured DP or TP file. A longer TP extends the output; TP bytes outside the TP replace range are not copied, and no length check or warning applies. Bounded NT51951 LDC copies on 512k/1024k do not extend output. Historically, before its 1.1.10 retirement, DP Replace derived its work length from the selected base firmware length, which must be one of `0x40000`, `0x80000`, or `0x100000`; never hard-code the maximum container as the base. The replacement DP must exactly equal that selected base capacity (`0x40000↔0x40000`, `0x80000↔0x80000`, or `0x100000↔0x100000`); shorter-input padding and cross-capacity pairs are not admitted. The confirmed TP replace range is `0x0A000-0x36FFF (len 0x2D000)`; `0x37000-0x37FFF (len 0x1000)` is customer info and must not be overwritten by the TP replace step.
- Other Standard Merge profiles extract only their declared DP source views. A DP artifact that
  reaches every required end offset may have an arbitrary total length; non-authoritative trailing
  bytes are ignored. An outer-length warning exists only when the profile explicitly declares
  optional complete-container diagnostics. Initial Code, DP, TP, LDC, TPA, and TPB are
  address-bearing section sources: each must cover every profile-declared
  source/metadata/validation read, and a compatible same-IC FlashCode may
  provide the same window. An outer-size ceiling is Application resource
  policy, not TP firmware geometry. NT51950/NT51951 remain the exception where
  the operation consumes a full DP container and requires exact
  selected-map/topology capacity.
- NT51917 follows the complete NT51927 perfect-family definition, and NT51919
  follows the complete NT51929 perfect-family definition. NT51928 non-NB
  references only explicitly declared NT51927 Initial Code and TP facts through
  `initial-code-shared` and `tp-shared`; every NT51928 CtrlRAM route, IC Count,
  processor, evidence, and support decision remains separately profile-declared.
  NT51928 NB is a separate IC and must not inherit either scope unless
  explicitly approved.
- The pre-retirement compatibility runtime had a trusted V2 DP Replace route
  for all 13 formerly selectable ICs. The `0.10.x` target retains only the
  non-retired profile set; #221 removes NT51920/NT51925/NT51930/NT51931 rather
  than migrating those routes. Retained Gen Flash routes clone an accepted
  same-IC Standard/Normal Reference FlashCode before applying only selected
  canonical replacements. NT51928 non-NB accepts declared `0x40000` and
  `0x80000` Reference variants. The former has no applicable LDC; the latter
  permits independently optional Initial Code `[0x3C000,0x40000)` and LDC
  `[0x40000,0x62000)` replacements but requires at least one selection.
  Authoring availability does not by itself grant a public support claim.
- FlashCode is a complete resolved container with required DP/Initial Code and
  TP parts; LDC exists only in variants that declare it. There is no single
  FlashCode magic signature. Application classifies only after IC/capability
  resolution and requires exact declared container capacity, complete compiled
  DP and TP source coverage, and satisfied profile-declared warning-only
  non-uniform checks for both DP/Initial Code and TP. A full-length Initial
  Code whose TP view is a repeated-byte placeholder is therefore `Unknown`,
  not FlashCode. The NVT marker, ASCII `519xx`, CMI, PID,
  version/complement, length, and non-uniform checks are independent
  profile-declared evidence or validation signals and none alone chooses IC,
  family, route, map, support, or publication. Inconclusive classification is
  `Unknown`; a section source may still be admitted when its own declared
  window and validations pass.
- NT51920, NT51925, NT51930, and NT51931 are retired from the `0.10.x`
  production capability set by the owner-approved retirement contract. Their
  former DiffDLM ranges remain historical evidence only and cannot be migrated,
  inferred, or exposed by a compatibility fallback.
- The approved `0.10.x` DiffDLM Replace target treats an AE-provided DiffDLM
  artifact as full-stride records
  whose NF tails may contain invalid uniform filler, never as a contiguous
  replacement for an interleaved target envelope. Every DiffDLM declaration
  must bind both its writable DLM subranges
  and its preservation-mask subranges; the non-overlapping union must exactly
  cover each active target record. A missing, `unknown`, overlapping, or
  incomplete preservation mask makes the route unavailable and cannot compile
  or Build. The compiled plan must scatter each declared source record only
  into its IC-owned Diff DLM subrange and preserve every masked byte from the
  immutable reference; source NF bytes are never mutation authority.
  NT51919/NT51929/NT51932 share the first owner-confirmed geometry: both source
  and target records have stride `0x1400`, Diff DLM
  `[recordBase, recordBase + 0x0B90)`, and preserved Diff NF
  `[recordBase + 0x0B90, recordBase + 0x1400)`. Cascade IC Count `N` requires
  exactly `N - 1` active DLM subranges, and every required `0x0B90` source
  subrange must contain more than one distinct byte; validation covers all
  required records, not only the first. With target record zero at
  `diffBase`, the active DiffDLM envelope is
  `[diffBase, diffBase + (N - 1) * 0x1400)`. Bytes in AE records after that
  active source prefix are inactive dummy content: they are not copied, do not
  gain mutation authority, and cannot enlarge the compiled DiffDLM source/read
  or scatter/write set. Every inactive target record remains byte-identical to
  the immutable reference except for a separately declared postbuild write.
  The AE input must contain the complete active source prefix
  `(N - 1) * 0x1400`; reaching only the final active `0x0B90` DLM end is
  insufficient because the preserved NF tail is still part of that source
  record's admission boundary. Bytes after the complete active prefix are
  ignored and receive no read or write authority. Repeated-byte active DLM
  rejection is a compiled `InputLoad` validation over the same immutable
  accepted artifact snapshot used by execution; a separate path preflight is
  not authoritative.
  Only the NT51919/NT51929/NT51932 and NT51950/NT51951 families currently have
  owner-confirmed Cascade DiffDLM records containing a preserved Diff NF
  subrange. Those Cascade authoring routes must hide the independent NF CtrlRAM
  selector. This is an authoring safeguard, not removal of postbuild NF
  processing: the declared postbuild `NF_Ctrlram.bin` argument/stage remains
  active and must use its profile-resolved, non-user-selected staged source. No
  hidden or stale UI selection may feed it. Their Single plans, other IC
  families, and other non-Diff-NF plans retain their declared NF selector
  behavior. Future user-selectable NF0/NF1/... authoring and `DiffNFMerge.exe`
  remain separately owner-gated.
  The NT51919/NT51929/NT51932 pattern is named **Dynamic DiffDLM**:
  postbuild—not Replace scatter—owns
  placement of the FWConfig Backup. The runtime expected Backup start is
  `AlignUp(diffBase + (N - 1) * 0x1400, 0x1000)`. After an attempted
  Preview/Build, the host locates the unique NVT Backup and compares its actual
  start with that expected address. A different actual address inside the
  profile-declared bounded Backup-placement authority produces a Build Report
  warning; a missing/ambiguous Backup, out-of-bounds placement, or processor
  mutation outside declared authority still fails closed. Alignment never
  infers the Backup length, source range, or processor write envelope.
  The maximum seven-record DiffDLM layout envelope is
  `[0x2D100,0x35D00)`, but bytes after the count-resolved active-record end
  are inactive record capacity, not a permanently reserved DLM-only region.
  Postbuild may place the count-derived FWConfig Backup inside that inactive
  capacity; for example, 4 IC predicts Backup `[0x31000,0x32000)`.
  `[0x35D00,0x37000)` is only the static upper authority extension needed to
  contain the 8-IC Backup `[0x36000,0x37000)`. It is not a fixed FWConfig
  Backup region. The broad placement-candidate range is not blanket mutation
  authority: after postbuild locates the unique actual Backup, only the
  immutable Reference Backup envelope and that actual Backup envelope may
  differ inside the candidate range. The original envelope may be cleared
  during relocation; the actual envelope may be written. Every other inactive
  DLM, Diff NF, inter-record, and upper-extension byte must remain identical to
  the immutable Reference or the run fails closed.
  NT51950/NT51951 use the same active-record/NF-preservation mechanism, but are
  **fixed-layout DiffDLM**, not Dynamic DiffDLM. Their independent geometry is
  target record zero `0x33200`, stride `0x1400`, writable Diff CtrlRAM
  `[+0x000,+0x910)`, and preserved Diff NF `[+0x910,+0x1400)`. Their map fixes
  the NVT End Flag at `0x36FFC`; its terminal `T` is `0x36FFF`, so the canonical
  FWConfig Backup start is always `0x36000`. Postbuild copies the primary
  FWConfig at `0x22200` into that fixed Backup; Replace does not relocate it.
  Their current Cascade applicability is exactly 2 IC. Wider counts and the
  NT51929-family count-derived Backup placement formula are not inferred.
- FW Register ranges are first-class map evidence. REG Replace is represented as a pending capability over those regions, but remains without an executable profile or UI exposure until owner evidence is approved. CtrlRAM Replace is the only executable Replace workflow. The dedicated DP experience is retired in 1.1.10; its canonical firmware facts and historical records remain.
- Merge and Replace runs must produce a report modal after Preview/Build and persist run history. The report must show each operation step, input/output hashes, IC/IC-num context, normalized ranges, external Combiner command sequence, processor result, warnings, and final artifact path.
- Per-IC Merge/Replace flowcharts live in [`docs/architecture/ic-workflow-flowcharts.md`](docs/architecture/ic-workflow-flowcharts.md). Any change to built-in merge profiles, replace profiles, CtrlRAM postbuild catalog, 950/951 DP policy, or supported IC workflow matrix must update that reference in the same change.
- Real firmware golden evidence is still required before declaring end-to-end CtrlRAM Replace parity for a production IC profile.
- Replace UI must include an explicit IC num selector/input so users can bind the replace flow to the correct IC profile before region choices or processor readiness are shown. Profiles with only `single`/`cascade` choices should use text labels. Profiles with three or more concrete IC-count choices should use numeric selection, with room for an Other/custom option for future exceptions.

## 1. 背景與問題定義

目前有兩組重要 reference asset：

1. `ab_code_combiner` Python：具有 DP_AB、TPA、TPB 合併、TPB relocation、版本命名，以及部分 IC 的 CRC/header 線索。
2. `Dennis40816/NFCG` 私有 prototype：已驗證 profile-driven merge、logical view、operation、validation、preview/build、Excel/profile、hook、CLI/Web/Desktop 與 golden regression 概念。

新工具不是重寫單一 script，而是建立可擴充的 firmware image composition platform。架構鎖定：

- **Merge**：由指定容量與填充值建立 blank image，再從一或多個來源合成新 image。
- **Replace**：必須先載入完整 reference/base BIN，clone 成 mutable work image 後再修改。
- initializer 完成後，兩者共用同一個 `CompositionEngine`、planner、operation algebra、validation、processor pipeline、mutation report 與 atomic output writer。
- CRC/header processing is performed by approved external processors. Production CRC/header transforms may call versioned legacy `combiner.exe` tools such as `1.9` or `1.10`; the Python worker is only the current pure CRC calculation prototype and optional future adapter, not the sole production path.
- Every external transform receives only a host-created staging copy, such as `work.bin`, and host infrastructure must independently diff the result and reject changes outside declared write ranges.
- CRC/header applicability 以 `IC + mode + stage` 的 `IntegrityDisposition`、processor declaration、external tool binding 與 golden evidence 表達；`unknown` 絕不等同 `none`。

### 1.1 產品 Experience

Merge：

- `standard-merge`：固定 profile 的正常合併。Current `0.10.x` priority covers retained normal DP/TP merge flows and NT51950/NT51951 DP Perspective golden cases. NT51930 flash-map data is pre-retirement evidence only; #221 removes its production route. Support exposure remains gated by firmware-owner sign-off.
- `ab-merge`：固定 profile 的 A/B bank 合併、relocation 與 integrity stages。
- `customized-merge`：一或多個 BIN，使用者以 memory map drag、mapping table 或精確手動輸入設定 source/target ranges。

Replace：

- `ctrlram-replace`：只操作 physical `owner = tp`、`kind = ctrlram` 的 named regions，或完全由
  這類 regions 組成的 approved groups。

- `Hex Editor`（`0.9.0`）：由 Home 的 `Util Tools` 獨立入口開啟，是無 firmware 語意的 raw BIN 工具。它將最多 `0x800000` bytes 的來源讀取一次到私有記憶體，可 overwrite/fill、單筆或 bounded multi-byte insert、delete、undo/redo，並以確認後的 Save As 輸出新 BIN；不會讀取或修改 IC、profile、Flash Map、CRC、postbuild 或 report。

Experience 只控制 catalog、UI authoring policy 與 profile compile constraints。Executor 不依 `experienceId` 寫 workflow-specific branch。

### 1.2 核心風險

真正風險是 address-space、range、offset basis、初始化來源、region ownership、atomicity、覆寫順序、processor authority、CRC/header 計算順序與 profile evolution。這些規則必須成為 typed domain model 與可驗證資料，不得散落在 UI handler、Python one-off script、legacy `combiner.exe` wrapper 或未受控 custom code。

## 2. 參考來源與整合定位

### 2.1 使用者提供的規格草案

原始規格已定義三個主要 workflow：Normal Merge、AB Code Merge、Replace，並要求 Settings、profile-driven memory model、preview、traceability 與 golden sample regression。

### 2.2 Standard merge Python reference

從 `Dennis40816/NFCG` 的 reference testdata 擷取唯一需要的 standard merge Python source snapshot：

```text
refcode/gen_flash_bin_v2/
```

定位：

- 作為 behavior evidence、golden parity 對照、range/offset 來源之一。
- 不作 production dependency。
- 不編譯、不執行、不打包。

### 2.3 AB combiner Python reference

從使用者提供與 `NFCG` reference testdata 擷取 AB combiner snapshot：

```text
refcode/ab_code_combiner/
```

定位：

- 作為 AB layout、TPB relocation、版本命名、既有 header/CRC 線索與 test evidence。
- 只在 reference/golden analysis 階段使用。
- Production runtime 以 C# CompositionEngine 與 approved external processor runners 執行。

### 2.4 不導入 TypeScript codebase

`flashcode` / `NFCG` TypeScript codebase 不放入 `refcode/`。可在文件中引用其 architectural lessons，但不得複製為 source snapshot，也不得在新 repo 形成 TS runtime dependency。

### 2.5 `refcode/` 最終允許內容

`refcode/` 只允許以下兩個 owner-approved Python evidence directories：

```text
gen_flash_bin_v2/
ab_code_combiner/
```

CI rejects unapproved top-level snapshots, `.ts/.tsx/.js` files, firmware BINs, caches, virtual environments, and build outputs. Confidential FlashMap, postbuild, and memory-map evidence is identified by IDs in `docs/references/confidential-references.json` for review; approved runtime binaries belong under `external-tools/` and are pinned by manifest.

### 2.6 外部規範來源

Codex 與 agent governance 主要參考：

- OpenAI Codex `AGENTS.md` discovery 與 precedence。
- OpenAI Codex repository-scoped `.codex/config.toml`。
- OpenAI Agent Skills 與 `.agents/skills/<name>/SKILL.md`。
- `agents.md` 開放格式。
- `openai/codex`、`apache/airflow`、`temporalio/sdk-java` 的 AGENTS 實務。

原則不是複製任何大型 repository 的全部規則，而是抽取共同有效模式：可執行命令、明確邊界、就近覆寫、避免 context bloat、測試完成條件、reviewable change size 與安全禁區。

---

## 3. 產品目標

### 3.1 必須達成

1. 所有支援 IC/mode 的輸出可與核准 golden output byte-for-byte 相等。
2. 所有 range 使用明確的 half-open 語意 `[start, end)`，禁止混用 inclusive end。
3. Standard/AB/Customized Merge 與 CtrlRAM Replace 共用同一套 composition primitives 與 executor。
4. Merge/Replace 的根本差異只由 `ImageInitialization` 表達：`blank` 或 `reference`。
5. UI、CLI、測試都呼叫同一個 application core；UI drag/drop 只建立 typed mappings，不直接修改 bytes。
6. 所有 byte mutation 都要有 operation id、operation provenance、來源/目標 address space、target range、原因、前後 hash 與 changed ranges。
7. External processors may transform only a host-created staging copy. The host owns executable resolution, SHA-256 verification, write-range policy, independent diff verification, and atomic promotion.
8. 每個 IC/mode/stage 都要明確宣告 integrity disposition、processor id、tool binding when applicable、read/write ranges and evidence；`unknown` 不得成為 supported profile。
9. production runtime 離線可用，不依賴網路、GitHub、系統 Python 或 package registry。
10. release 產物最小化、可重現、可驗證 SHA-256，且不含 private inputs、unmanifested firmware 或 generated firmware outputs；owner-approved golden fixture BINs may ship only under the manifest-declared `reference/` payload。
11. Codex 可從 root/nested AGENTS、repo skills、project config 與單一 verify command 得到一致規則；`polytail` 必須在完成與 review 前阻擋低品質 AI code。
12. 新增 IC/mode 時主要修改 profile、processor/tool declaration 與 golden test，不新增 one-off merge/replace script。規劃中的自動 IC 匯入只能產生待審核的 bundle 與驗證報告；不得從任意 BIN 推斷 range、CRC/header、alias 或 FW Config 規則，也不得自行提升 support/promotion。

### 3.2 品質目標

| 指標 | Beta milestone target | 1.0 milestone target |
| --- | ---: | ---: |
| Golden cases 通過率 | 100% 已宣告案例 | 100% 支援矩陣 |
| Domain/Application line coverage | ≥ 85% | ≥ 90% |
| External processor adapter coverage | ≥ 95% | ≥ 95% |
| Domain/Application branch coverage | ≥ 80% | ≥ 85% |
| 未處理 analyzer warning | 0 | 0 |
| 未說明的 output overlap | 0 | 0 |
| processor 範圍外寫入 | 0 | 0 |
| release smoke failure | 0 | 0 |
| P0/P1 known defects | 0 | 0 |

The coverage percentages above are milestone targets, not currently enforced
.NET gates. Ticket #171 must first record executed .NET/Python line and branch
baselines, then make CI prevent overall regression and apply a non-decreasing
changed-module ratchet. Its reviewed target is `85%` line / `80%` branch for
new or substantially changed Domain/Application code. A repository-wide
fail-under is promoted only after its collector, baseline, exclusions, and
performance are reviewed. Coverage 不是正確性的替代品；golden regression、
property test、contract test、architecture test、independent staging diff 與
human firmware review 同樣是 release gate。

### 3.3 非目標

第一階段不包含：

- Firmware compiler/linker。
- 線上 telemetry 或自動上傳 firmware。
- app 內任意 Python/script editor。
- 未受 schema 約束的 plugin marketplace。
- 將 Excel 當成 runtime merge engine。
- 允許 Python、`combiner.exe` 或任何 external processor 直接修改使用者原始 BIN、正式 output path 或 profile 未宣告的 range。
- 以「Custom」名義繞過 range、overlap、processor、golden 或 trace policy。

### 3.4 設計與交付流程

每個 feature、IC/mode 或 firmware semantic change 必須依序通過以下 stage；不得從 UI 直接跳到 byte mutation：

```text
Evidence inventory
  -> canonical memory/integrity/tool facts
  -> ADR/schema/profile proposal
  -> domain invariants and threat analysis
  -> synthetic/unit/property tests
  -> deterministic composition plan
  -> infrastructure/worker/tool adapter
  -> private golden parity
  -> UI/CLI rendering
  -> polytail audit
  -> package/security smoke
  -> human sign-off and release
```

| Stage | 主要輸入 | 必要輸出 | Gate |
| --- | --- | --- | --- |
| 1. Evidence | Python refs、legacy combiner versions、owner memory sheet、existing golden hashes | source/tool manifest、integrity matrix、uncertainty list | 來源/ownership 可追蹤 |
| 2. Canonical facts | legacy offsets、copy order、CRC/header facts | half-open range table、address space、atomicity、processor order | firmware owner review |
| 3. Contract design | facts + use case | ADR、JSON Schema/profile version、issue codes | architecture review |
| 4. Domain implementation | approved contract | immutable value objects、operation algebra、unit/property tests | architecture tests |
| 5. Orchestration | domain + ports | deterministic Preview/Build use cases、trace report | preview/build parity |
| 6. External adapters | port contracts | filesystem/process/profile/report/staging adapters | timeout/path/diff/security tests |
| 7. Parity | approved private vectors | byte equality、SHA-256、mutation report | golden sign-off |
| 8. Experience | stable application API | Avalonia/CLI flows、custom mapping editor、accessibility | UI/headless smoke |
| 9. Distribution | green protected CI | minimal package、SBOM、provenance、clean-machine smoke | release approval |

Change risk class：

- `R0`：純文件或無 runtime 影響的 tooling；1 位 reviewer。
- `R1`：一般 implementation，不變更 public/firmware contract；1 位 reviewer。
- `R2`：architecture、profile/schema、process protocol、tool manifest、dependency；至少 1 位 domain owner，必要時 ADR。
- `R3`：range/offset/patch/CRC/header/order/golden/security/release；2 位 human reviewers，必須有 byte-level evidence，禁止 agent auto-merge。

尚未確認的 firmware fact 不得以 placeholder 默默進 production profile；以 explicit `unknown` evidence state、open decision 或 unsupported catalog state保留。

## 4. 現有 `ab_code_combiner` 行為盤點

`ab_code_combiner` reference 的主要行為：

- output size：`0x80000`。
- B bank offset：`0x40000`。
- DP_AB source：`DP_AB/`，TPA source：`TPA/`，TPB source：`TPB/`。
- output 初始化：原 script 使用 `0x00`。
- DP_AB copy：複製到 output 起始。
- TPA copy：source `0x07000..0x40000` 到 target `0x07000..0x40000`。
- TPB relocation patch：`0x7164`、`0x7168`、`0x716C` little-endian u32 加 `0x40000`。
- TPB copy：source `0x07000..0x40000` 到 target `0x47000..0x80000`。
- version parsing：retired reference parser used compact DP A/B offsets
  `0x67/0x68`；reference TP FW version parsing used the last `NVT` + `T address - 0xFFF`.
- output naming：`{PROJECT_NAME}_Flashcode_A_{dpA}{tpA}_B_{dpB}{tpB}_{yyyyMMdd}.bin`。

The compact offsets are historical reference provenance, not current production
authority. Current AB DPCMI resolution uses its per-bank CMD Page ranges
`[0x401A,0x401D)` and `[0x4401A,0x4401D)`.

### 4.1 必須 profile 化的 facts

| Fact | Profile / Contract location |
| --- | --- |
| output size | resolved firmware map capacity |
| fill byte | output/work `spaces[].initializer.fillByte` |
| DP_AB / split DP input mode | separate profile modes |
| logical views | `views[]` |
| copy order | `operations[].sequence` |
| TPB relocation | checked `transform-scalar` operations |
| CRC/header rewrite | `run-processor` + closed legacy-combiner stage and allowed views |
| output naming | `output` + metadata bindings/version extractors |
| expected compare policy | `validations[]` |

The reference's "last `NVT`" behavior is legacy evidence only. The canonical
FWConfig Backup rule for all executable profiles is exactly one complete
`00 4E 56 54` marker, with the Backup start at its terminal `T - 0xFFF`.
Where a layout declares its NVT end flag (ADR 0076; currently every
NT51950/NT51951 Standard, DP Replace, General, CtrlRAM and AB layout, at
`0x36FFC` of each bank or TP input), only that position counts and a marker
anywhere else is neither counted nor rejected. Only layouts in the named
migration inventory resolve without a declaration; they keep their existing
template locators and existing compatibility read. A declaration that cannot
be resolved makes the Backup unreadable instead of searching the whole image.
Zero or multiple counted markers fail closed with
`Expected exactly one NVT marker (00 4E 56 54), but found {count}.`

For an NT51919/NT51929/NT51932 Cascade **Dynamic DiffDLM** run, the canonical
runtime postcondition additionally compares this marker-derived actual Backup start
with `AlignUp(diffBase + (IC Count - 1) * recordStride, 0x1000)`. Placement is
performed by the declared postbuild processor, never by the Replace scatter
plan. A mismatch inside the processor's bounded Backup-placement write
authority is a typed Build Report warning rather than an authoring/readiness
blocker; placement or mutation outside that authority remains a hard processor
failure. That bounded authority may overlap the inactive suffix of the maximum
DiffDLM record envelope: `[0x35D00,0x37000)` is only its upper extension, not
the Backup itself. Placement-candidate authority and permitted final mutation
are distinct: the final audit permits only the original Reference Backup
envelope plus the marker-derived actual Backup envelope, and compares every
other candidate byte to the immutable Reference. NT51950/NT51951 have no
count-derived placement formula: their
  declared End Flag `0x36FFC` fixes the marker-derived Backup start at
  `0x36000`. A different location is a fixed-map/postbuild contract violation,
  not the Dynamic DiffDLM warning case.

### 4.2 Legacy combiner.exe CRC/Header path

Production CRC/header behavior may require multiple legacy `combiner.exe` versions. These are not modeled as Python worker source files and not as arbitrary user-selected commands.

Required model:

- v2 profile declares `run-processor` referencing a closed `legacy-combiner-v1` stage;
- the stage declares `toolBindingId`, registered `invocationProfileId`, read/write views, purpose,
  transform authority, integrity disposition, evidence, and fail-closed policy;
- tool manifest declares exact executable version, SHA-256, input mode, arguments, timeout, and platform;
- infrastructure materializes a host-owned temporary `work.bin`;
- legacy combiner reads/writes only inside the staging directory;
- host independently validates all resulting byte changes.

See [`docs/adr/0006-external-combiner-tool-runner.md`](docs/adr/0006-external-combiner-tool-runner.md), [`docs/contracts/external-combiner-tool-manifest-v1.md`](docs/contracts/external-combiner-tool-manifest-v1.md), and [`docs/architecture/external-combiner-tool-runner.md`](docs/architecture/external-combiner-tool-runner.md).

### 4.3 Known current reference risks

1. `patch_b_code` 直接修改輸入 `bytearray`；同一 instance 重跑會再次 relocation，非 idempotent。
2. CRC/header algorithm、legacy combiner version、read/write ranges、byte order 與 execution order 尚未形成完整 processor/tool contract。
3. Nullable CRC config 無法區分 `unknown`、`none`、verify-only 與 rewrite。
4. 若 external processor 直接取得使用者路徑，將繞過 operation trace、write-range policy 與 atomic output；必須改為 host-owned staging copy。
5. `version.py` 部分讀取缺少一致 bounds validation。
6. log 是 console text，缺少 machine-readable report 與 issue code。
7. output date 直接讀系統時間，測試必須額外控制 clock。
8. README/sample status 可能 drift；文件不可取代 executable evidence。
9. Standard/AB/Replace/General 若各自建立 executor，未來 IC 會產生平行語意與大規模重構。
10. external process timeout、relative-path confinement、symlink/reparse protection、stdout protocol、版本協商與 integrity check 尚未全部實作。

## 5. 技術選型

### 5.1 主程式

| 項目 | 選擇 | 規則 |
| --- | --- | --- |
| Language | C# | nullable、warnings as errors |
| Runtime | `.NET 10` LTS | `global.json` pin SDK patch；不跨 feature band |
| UI | Avalonia 12 | 首要 target Windows x64；保留跨平台能力 |
| UI pattern | MVVM | View 不含 composition/firmware semantics |
| DI/hosting | `Microsoft.Extensions.*` | Composition root 集中於 Bootstrap project |
| MVVM toolkit | `CommunityToolkit.Mvvm` | 不自製 notification framework |
| Serialization | `System.Text.Json` source generation | 禁止 dynamic JSON 作為 domain model |
| Tests | xUnit | 優先 hand-written fake，避免不必要 mocking framework |
| Architecture tests | ArchUnitNET 或等效 reflection test | 鎖定 dependency direction |
| Logging | structured logging provider | user log 與 machine report 分離 |

實際建庫時以 `global.json`、`Directory.Packages.props` 與 lock file 鎖定精確版本。

### 5.2 CRC/Header external processing

| Item | Baseline | Rule |
| --- | --- | --- |
| Production transform path | External processor runner | Supports approved legacy `combiner.exe` versions such as `1.9` and `1.10` |
| Pure CRC helper | `tools/crc-worker` Protocol 1.0 | stdin/stdout JSON calculation only |
| Tool manifest | JSON Schema | exact version string, executable name, SHA-256, argument template, timeout |
| Staging file | host-created `work.bin` | no user path, no original BIN mutation |
| Packaging | release manifest controlled | do not commit real executables unless owner explicitly approves |
| Test | fake combiner + golden fixtures | timeout/path/diff/security cases are mandatory |

The current Python worker is a constrained pure CRC calculation prototype. It is not the sole production CRC/Header system. Production rewrite behavior must go through the external processor/tool runner and host-side independent diff verification.

`nfc-review` 已正式定義為 repository skill：`.agents/skills/nfc-review/SKILL.md`。它用來防止 AI 產生 architecture drift、duplicate logic、fake tests、placeholder、silent error、broad suppression 與不可 review 的 code；不是第三方同名 package，也不是 Pylint 的別名。

### 5.3 Profile 與契約格式

- Built-in IC 資料：`profiles/ic-files` 的 YAML IC files。build 時嵌入 executable，由
  [ADR 0088](docs/adr/0088-embedded-ic-file-receipt.md) 的 receipt 綁定到 release。profile bundle
  loader、registry 與 prebuilt catalog 已在 1.3.0 移除。`composition-profile-v1` compiler 已在 0.9.9 退役。
- Schema：JSON Schema Draft 2020-12。
- Human authoring：直接編輯 YAML IC files；後續可加入 Excel importer/compiler。
- Automated IC intake（規劃於 0.9.4）：輸入必須是宣告完整的 IC intake manifest 與其檔案；輸出只能是 candidate bundle、materialization/validation report 與待補 evidence 清單。它不得成為 runtime source of truth，不得掃描未宣告的目錄、網路或使用者 BIN，也不得直接變更已核准 profile、support catalog 或 promotion。
- Customized Merge：UI 或 CLI產生 typed mapping overlay，可保存成 versioned saved rule/profile fragment；不得產生 script、shell command 或 executable path。Saved-rule inspection projects the same typed mappings without execution. A 2.0 rule references one exact separately installed Trusted Parent. A 3.0 rule checks the selected IC against the current catalog. Local authoring files may be edited and saved in place. For catalog promotion, semantic changes require a new hash and Draft. Installed Catalog versions stay read-only and republication requires a new rule version.
- Processor/tool recipe：JSON/typed declaration，與 memory mapping 分離但由 profile 明確引用。
- Reports：JSON；UI 顯示由 typed report 轉換。
- Spec/ADR/guide：Markdown。
- CSV/Excel：只作 import/export，不作 runtime source of truth。

## 6. 架構風格

採用 Clean Architecture + Ports and Adapters；核心是單一 `CompositionEngine`。

```mermaid
flowchart LR
    UI[Avalonia UI] --> APP[Application Use Cases]
    CLI[CLI] --> APP
    APP --> DOMAIN[Domain / Composition Engine]
    APP --> PORTS[Ports]
    INFRA[Infrastructure Adapters] --> PORTS
    PROFILE[Profile Compiler/Registry] --> DOMAIN
    TOOL[External combiner.exe runner] -. staged transform .-> INFRA
    PY[Python CRC worker] -. pure calculate .-> INFRA
```

### 6.1 Dependency direction

```text
NvtFwCombiner.Domain
  <- NvtFwCombiner.Contracts
  <- NvtFwCombiner.Application
  <- NvtFwCombiner.Infrastructure
  <- NvtFwCombiner.Presentation.Avalonia
  <- NvtFwCombiner.Cli
  <- NvtFwCombiner.Bootstrap
```

規則：

- `Domain` 不依賴 filesystem、process、UI、JSON serializer、Avalonia 或 logging implementation。
- `Application` 只依賴 Domain、Contracts 與 ports。
- `Infrastructure` 實作 filesystem、profile loading、report writer、staging workspace、external process、clock、hashing、diff verification。
- `Presentation`/`Cli` 只建立 typed request，不自行解讀或修改 firmware offsets。
- `Bootstrap` 是唯一 composition root。
- `refcode` 不可被任何 project reference。
- 不建立 `MergeExecutor`、`ReplaceExecutor`、`CustomExecutor` 三套 mutation engine；workflow family 只影響 initialization、catalog 與 UI convenience。

### 6.2 專案分層責任

| Project | 責任 | 禁止內容 |
| --- | --- | --- |
| `NvtFwCombiner.Domain` | range、address spaces、regions、operation algebra、plan、issue、trace | I/O、process、Avalonia |
| `NvtFwCombiner.Contracts` | serializable profile/request/report/protocol/tool DTO | composition execution |
| `NvtFwCombiner.Application` | preview/build orchestration、policy、ports、diff verdict | UI、direct filesystem/process |
| `NvtFwCombiner.Infrastructure` | file/profile/report/process/staging/tool adapters | 重複 firmware semantics |
| `NvtFwCombiner.Profiles` | schema compiler、built-in profiles、catalog | UI-specific behavior |
| `NvtFwCombiner.Presentation.Avalonia` | Views、ViewModels、mapping editor、state rendering | byte mutation |
| `NvtFwCombiner.Cli` | automation surface | 另一套 executor |
| `NvtFwCombiner.Bootstrap` | DI、startup、settings wiring | firmware rules |

### 6.3 Architecture test 必須驗證

- Domain 不 reference 其他 NFC project。
- Application 不 reference Infrastructure/Presentation/Avalonia。
- Infrastructure 不 reference Presentation。
- ViewModel 不直接使用 `File.*`、`Process.*` 或 binary mutation helper。
- 所有 workflow 都依賴同一 `ICompositionEngine`/use case。
- 所有 external processor invocation 都有 declared read/write ranges、target address space、tool binding when applicable。
- External processor adapter 不可接收 user-selected arbitrary executable/path。
- 所有 public application use case 回傳 structured result，不直接寫 console。

## 7. 核心 Domain Model

完整 variable catalog 見 [`docs/architecture/canonical-variable-model.md`](docs/architecture/canonical-variable-model.md)。核心模型刻意把「如何建立 image」、「使用者是誰」與「UI 有多少自由度」拆成正交維度。

### 7.1 Stable typed primitives

```text
ByteRange
  start
  length
  endExclusive

AddressSpace
  id
  kind: input-artifact | work-buffer | output-image
  capacity: resolved-map | fixed

MutableSpaceInitialization
  kind: blank | clone
  fillByte?
  sourceSlotId?

FirmwareRegion
  regionId
  parentRegionId?
  addressSpaceId
  range
  owner
  kind
  writeConstraint
  alignment

LogicalView
  viewId
  spaceId
  map region, region slice, or space-relative range

CompositionOperation
  operationId
  sequence
  kind: copy-range | replace-range | fill-range | patch-scalar |
        transform-scalar | run-processor | exclusive-merge (compiled plans only, ADR 0089)
  sourceViewId?
  targetViewId?
  overlapPolicy
  reason

ProcessorStage
  kind: crc-worker-v1 | legacy-combiner-v1
  authority / integrityDisposition
  purpose
  allowedReadViewIds[] / allowedWriteViewIds[]
  registered calculation set OR trusted tool binding + invocation profile
  failurePolicy
```

### 7.2 Profile top-level model

```text
CompositionProfile
  schemaVersion: 2.0
  profileId
  profileVersion
  promotion
  compositionKind
  experience
  mapBinding
  inputSlots[]
  spaces[]
  views[]
  metadataBindings[]
  regionAccessRules[]
  operations[]
  validations[]
  processorStages[]
  output
  evidenceRefs[]

CompositionRequest
  runId
  compiledComposition
  immutableInputBindings{}
  outputOptions

CompositionPlan
  initialization
  orderedOperations[]
  occupancySegments[]
  processorInvocations[]
  validations[]

CompositionResult
  status
  outputBytes/hash/name
  versionTokens[]
  issues[]
  mutations[]
  report
```

### 7.3 Address spaces and ownership

| Address space | Mutable | Owner |
| --- | --- | --- |
| `input-artifact` | No | artifact loader |
| `work-buffer` | Yes | one execution run |
| `output-image` | Yes | one execution run |
| `worker-staging-file` | Yes, isolated | infrastructure adapter |

Every range names its address space. Original input and reference base are immutable.

### 7.4 Canonical region classification

```text
FirmwareRegion
  regionId
  parentRegionId?
  addressSpaceId
  owner                     // system, dp, tp, ldc, register, customer, ...
  kind                      // code, header, command, ctrlram, customer-information, ...
  range
  writeConstraint: forbidden | whole-region | declared-subregions | explicit-range
  alignment
```

Experience-specific access is separate：

```text
RegionAccessRule
  regionId or approved selector
  access: hidden | read-only | whole | parts | explicit-range
  allowedPartIds[]
  reason
```

This keeps the CtrlRAM Replace access policy independent of the shared memory map.

### 7.5 Detailed Authoring and Operation Rules

The supported Replace/Merge authoring policies, operation algebra, integrity authority, and range invariants are maintained in [Experience and Operation Rules](docs/specs/experience-and-operation-rules.md). This includes the ADR 0014 raw-BIN Hex Editor exception.

## 8. Profile Schema

The accepted semantic contracts are [firmware-family-v1](docs/contracts/firmware-family-v1.md) and
[composition-profile-v2](docs/contracts/composition-profile-v2.md). Built-in profiles are the embedded
IC files bound to the release by [ADR 0088](docs/adr/0088-embedded-ic-file-receipt.md). The
[profile-bundle-v1](docs/contracts/profile-bundle-v1.md) loaders were removed in 1.3.0.
Product-level expectations are in [Profile Schema Summary](docs/specs/profile-schema.md).

## 9. External Processor Protocols

The canonical CRC worker contracts are [Protocol 1](docs/contracts/crc-worker-v1.md) and the [staged transform draft](docs/contracts/crc-worker-transform-v2-draft.md). The product safety rules, host boundary, and acceptance expectations are in [External Processor Protocols](docs/specs/external-processor-protocols.md).

## 10. Unified Composition Pipeline

### 10.1 Shared stages

```text
Load profile and IC definition
→ bind artifacts
→ validate experience access and inputs
→ initialize blank/reference image
→ compile deterministic plan
→ execute ordered operations
→ run approved processors/tools
→ validate mutations and integrity
→ generate report/name/hash
→ atomically commit output
```

Preview runs the applicable plan, validation and processor dry-run steps without committing output.
Previously published plan-only diagnostic reports remain readable.

### 10.2 Merge vs Replace

| Dimension | Merge | Replace |
| --- | --- | --- |
| `compositionKind` | `merge` | `replace` |
| initialization | blank capacity + fill byte | immutable reference BIN clone |
| required base | none | exactly one reference base |
| normal mutation | copy/fill/patch/process | replace/copy/patch/process |
| common engine | yes | yes |

### 10.2.1 Input size mismatch, padding, and truncation

Profile address spaces distinguish the minimum required readable end from an
expected outer length. For an address-bearing section source, the required end
is the maximum end-exclusive byte used by selected source views, metadata,
validations, and processor reads. A supplied BIN shorter than the required end is accepted
only when the profile explicitly declares an input padding byte for that
immutable source/replacement address space and the profile has no CRC/header/
processor dependency. Runtime/request address spaces cannot declare padding or
normalization policy. The engine pads or normalizes only a transient execution
snapshot; source BIN files are never modified. Unapproved oversized input still
fails closed.

Legacy compatibility profiles may declare a reviewed declared-prefix oversize policy
only when all source views, metadata extraction, and processor reads are bounded
inside that prefix. The actual source hash and length remain report evidence;
the execution snapshot exposes only the declared span and reports ignored
trailing bytes. This policy never grants padding, never changes operation ranges,
and never applies because a UI label or filename resembles an approved profile.
The first `v0.9.14` AB compatibility pilot used this policy for DP_AB beyond
`0x80000` and TPA/TPB beyond `0x40000`. ADR 0045 retains bounded section
projection for TPA/TPB but requires a complete DP AB seed to match a declared
container variant; current built-ins use the generic source-view contract below
rather than this workflow-named compatibility rule.

ADR 0045 supersedes workflow-named section admission with one generic
source-view-coverage contract. Initial Code, DP, TP, LDC, TPA, and TPB normally
use address-aligned firmware coordinates. TPA copies the same coordinates;
TPB reads the same TP-native source window and writes it at the resolved bank
placement delta, with stored-address relocation remaining a separate scalar
transform. Only current compact CtrlRAM replacement payloads normally map
source byte `0` to a nonzero built-in firmware target. Dynamic DiffDLM remains
a CtrlRAM-specific masked scatter, not another general mapping kind.

Whole-container authority is separate from a range projection. Replace
Reference and DP AB/AB seed inputs must match one declared complete-container
variant because bytes outside later section writes remain output authority.
Source-view coverage cannot weaken those exact-capacity gates. General
Merge may still explicitly author From File Start mappings; that is a
user mapping preset, not an inferred built-in firmware rule.

DP-only Replace flows that do not require CRC/header recalculation may use profile-declared padding.
CtrlRAM Replace flows cannot declare input padding for shorter input. Because owner evidence shows
CtrlRAM BINs commonly exceed the declared memory size, `ctrlram-replace` profiles may instead declare
oversized-input truncation on immutable CtrlRAM replacement/source spaces only when every affected
target resolves to a physical region with `owner = tp` and `kind = ctrlram`. Truncation keeps the
leading declared bytes, discards trailing bytes, and emits an
`input.address-space.truncated` report diagnostic so UI/CLI can show a prompt.

For reference-initialized Replace, the reference/base firmware address space must always be exact length and cannot declare input padding or truncation. Mutable work buffers also cannot declare input padding or truncation. Padding and truncation apply only to eligible immutable replacement source address spaces.

Preview and build reports must preserve the actual supplied input size and hash. Reports should also make padded/truncated byte counts visible once the report schema grows dedicated fields; until then, truncation uses a structured report issue.

### 10.3 Standard Merge

Fixed profile inputs and mappings. The user selects IC/mode and BINs; profile owns ranges, output naming and post-processing.

### 10.4 AB Merge

Fixed A/B bank model with explicit logical views, TPA/TPB work buffers, target banks, checked scalar
relocation, integrity stages, and comparisons. DP_AB and split DPA/DPB are distinct profile shapes,
not runtime guessing. The shared architecture is active; executable AB profiles remain R3-gated by
owner ranges, Combiner 1.13 B-code behavior, and golden evidence.

### 10.5 Customized Merge

Home lists Customized Merge after Standard Merge and AB Code. The Merge Mode
menu shows Standard, AB Code and Customized for ICs that admit all three.
The CLI command and workflow ID are `customized-merge`. Only persisted
[reports](docs/contracts/composition-report-v1.md) and
[Saved Rule v2 documents](docs/contracts/saved-composition-rule-v2.md#exact-parent-binding)
recognize the former ID.

Customized Merge is an advanced authoring surface, not a separate executor. User rows compile to
checked `copy-range` operations; fixed profile stages may add the other closed primitives. Dragging a
range in UI is equivalent to editing typed mapping data. `customized-merge preview` and
`customized-merge build` accept manual mappings only. `saved-rule validate` and `saved-rule mappings`
inspect v2 and v3 documents without executing them. `run` binds v3 slots to files and builds
the resulting draft. It refuses rules with scripts before reading any BIN.
The Desktop Customized Merge page opens and saves script-free
[3.0 rules](docs/contracts/saved-composition-rule-v3.md). Every slot must have
a BIN before Preview or Build. In Input files, Open rule asks before replacing
populated sources and refuses a rule with scripts, naming them. Save rule is
available once the ranges are complete: Save writes to the current file, or asks
for a path on the first save, and Save as… always asks for a path. Both actions
are disabled during a run. Saving keeps existing slot names. A row without a
slot gets one from its file name, shared by rows that select the same file and
made distinct with `-2`, `-3` and so on.

One immutable Customized Merge initializer owns the exact positive output capacity and blank fill byte
for an authoring revision. Fill accepts the complete `0x00..0xFF` byte domain and defaults to
`0xFF` only when omitted. Standard and AB Merge inherit the same Domain-owned default and
accept one session-only typed fill override; CLI exposes it as `--fill`. The override affects
blank output initialization only. Input empty-byte detection and private AB scratch fills
retain their existing contracts. Replace keeps its immutable reference initialization.
UI, CLI, profile compilation, Preview/Build identity, reports, and Saved
Rules v2 and v3 consume that same value.

### 10.6 Replace experiences

- CtrlRAM Replace：只允許 physical `owner = tp`、`kind = ctrlram` regions 或完全由它們組成的
  approved groups。

The pre-retirement compatibility runtime implemented 31 modeled CtrlRAM
interval/plan pairs. The `0.10.x` target does not preserve that inventory:
#221 removes NT51920/NT51925/NT51930/NT51931 and #194 must not migrate or
re-expose them. After the separate 1.1.10 DP experience retirement, retained
CtrlRAM Replace executable/regression scope covers
NT51917, NT51919, NT51923, NT51926, NT51927, NT51928 non-NB, NT51929,
NT51932, NT51950, and NT51951. NT51919/NT51929 follow the NT51932 fact scope.
NT51928 non-NB shares only the explicitly referenced NT51927 Initial Code and
TP facts while retaining distinct LDC/container facts; its separately declared
CtrlRAM single/2IC/3IC profiles, IC Count applicability, processors, evidence,
and support gates are not inherited through that relationship. NT51951 follows
NT51950 TP authority with a distinct container capacity. Remaining release gates are per-plan direct
expected-output evidence where recorded, independent R3 review, firmware-owner
support promotion, canonical verification, and CI; they do not reintroduce
golden identity as production admission.

### 10.7 Dev0 C# implementation milestone

`0.1.0-dev.0` implementation work starts with small, testable C# primitives:

1. `ByteRange` half-open range invariant。
2. `ByteDiff` compact changed-range detection。
3. `ChangedRangePolicy` for allowed write-range verdict。
4. `ExternalCombinerToolManifest` DTO and manifest validator。
5. Tests for range semantics, diff behavior, combiner version string handling, and manifest rejection cases。

The milestone intentionally does not claim real firmware copy/replace parity until owner-approved IC facts and golden evidence exist.

## 11. UI 設計

Initial UI shell must expose the workflow taxonomy without embedding firmware rules. Actual firmware operations are introduced after application core stabilizes.

Desktop capture currently supports only a saved run report:
`NvtFwCombiner.Desktop.exe --report <file> --open-report --capture <path.png> [--overwrite-capture]`.
Value options also accept `--name=value`.
The destination must be a new `.png` file in an existing parent folder given by its real path.
`--overwrite-capture` permits atomic replacement of an existing destination,
but never permits overwriting or aliasing the report, version-manager state file,
explicitly configured local registry paths, or History/preferences files.
Capture exits after completion: `0` = committed PNG; `1` = expected load/draw/save failure;
`64` = refused request (invalid/unsupported options, target or destination);
`70` = unexpected exception, cancellation or the 300-second capture deadline.
`--help` alone prints public usage and exits `0` before host composition or window creation.
Strict UI parsing and these capture/help exit codes apply only when `--capture` or `--help` is present.
The 300-second deadline starts when MainWindow opens and covers required startup, report loading,
target readiness, layout/frame and draw/save; host composition before the window opens is outside it.
Without `--capture` or `--help`, ordinary interactive launches are unchanged.

### 11.1 Top-level navigation

Top-level navigation uses top tabs.

- Settings：profile/catalog/tool folders, strictness, theme, diagnostics entry。
- Merge。
- Replace。

A compact right-side Message Center affordance is a shell utility, not a fourth
top-level product tab. It opens two separately modeled views: immutable
Preview/Build Run Reports and refreshable System Information/Diagnostics.
Sharing the entry, container, visual hierarchy, and localization never merges
their contracts, persistence, or lifecycle.

Reports and diagnostics are secondary surfaces. Preview/Build reports and diagnostics open in a report modal; Settings may expose diagnostics configuration/export. Saved Rules is hidden in the first UI release until the saved-rule workflow is implemented and reviewed. CLI Saved Rule validation and mapping inspection do not create a first-level Saved Rules navigation entry. These surfaces are not first-level navigation entries unless explicitly expanded by the owner.

### 11.2 Merge page

 Must support Standard, AB, and General at the product taxonomy level, but current implementation priority is Standard/normal Merge. In `0.9.15`, AB UI is function-open only for the declared NT51919/NT51929/NT51932 route, NT51950 `1 IC`/`Cascade`, and selector-free NT51951; it compiles the selected typed profile and remains certification-neutral until its independent R3 gates close. General mode provides mapping table + optional visual memory map editor. Every UI edit compiles to typed mapping override. Merge uses slot cards for firmware inputs and the same fixed-position Memory coverage before/after area as Replace. Memory coverage is visual-first; tables are supporting detail. NT51950 normal Merge profiles accept only DP sizes `0x40000`, `0x80000`, and `0x100000`; NT51951 accepts only `0x80000` and `0x100000`. Both produce the longest-input output length stated above, use absolute DP and replace TP/primary LDC steps, and use the confirmed TP range `0x0A000-0x36FFF (len 0x2D000)`.

### 11.3 Replace page

CtrlRAM Replace is the only Replace experience.

The UI must make atomicity visible: whole-only, declared-parts, or explicit-range. Replace uses slot cards for firmware inputs and the same fixed-position Memory coverage before/after area as Merge. Retired DP projections are absent. Shared input, cancellation, layout and report behavior must retain regression coverage through surviving workflows. Memory coverage is visual-first; tables are supporting detail. Replace must expose an explicit IC num selector/input before profile regions and processor readiness are shown. IC num mode is profile-declared: two-option profiles use text choices such as `single` and `cascade`; three-or-more concrete IC-count profiles use numeric count selection with future room for Other/custom exceptions.

### 11.4 Preview/Build separation

This is target acceptance for the later ticketed authoring-session and runtime
readiness migration, not a claim about the `0.10.0` runtime. Once those slices
land, Build automatically runs the same validation path as Preview before
committing output. Preview remains available once IC/mode/IC Count context is
sufficient to perform a meaningful diagnostic run, even when inputs,
compilation, range policy, processor/tool readiness, or integrity disposition
will produce a blocked Preview report. Build is then enabled only when
capability, required-input, and runtime-dependency readiness are current.
Evidence status is not a Build switch. Both actions revalidate at execution
time and fail closed through that run's report when state changes after the UI
check.

Before a run, a disabled Build action shows an exclamation status on a
hoverable/focusable outer affordance. Hover or keyboard focus uses the existing
restrained animation to reveal the current highest-priority check-time blocker
and `+N` when more blockers exist. This readiness hint does not create a
report. Disabled controls are not made interactive; the wrapper/icon owns
pointer and focus behavior. Screen readers receive the same reason, and
reduced-motion retains the static icon/text without animation. A report is
created only by an actual Preview or Build run and contains that run's
validation, processor, mutation, or other runtime issues.

Preview/Build reports and diagnostics open in a report modal after the action completes or fails; they are not first-level pages. The UI must be structured for bilingual English/Chinese text resources rather than hard-coded display strings. The initial default language is English.

While Preview or Build is active, the shell shows one accessible typed lifecycle stepper and a
restrained indeterminate activity bar beside the selected IC/mode context. The current Application-
owned step and lifecycle ordinal are visible; it must not invent percentage completion when the
composition/external-tool contracts do not expose byte-level progress. A reduced-motion preference
keeps the same static step and accessible live status while removing the indeterminate animation.
CtrlRAM Replace remains one logical run across validation, replacement, and the approved Postbuild
sequence; approved external processes execute headlessly and never open user-visible console windows.
After a successful Build atomically commits its BIN, the progress surface distinguishes the usable
artifact from the still-running background report preparation. The complete report modal opens only
after JSON, Hex Diff, and history projection are ready; Preview and failed or cancelled Build paths
must never announce a committed artifact.

### 11.5 Typography and localization defaults

- Initial default language: English. Traditional Chinese is supported through the same text-resource architecture, not through duplicated XAML or ViewModel strings.
- Latin/English UI text: Inter. It is the primary app font because it is already bundled through `Avalonia.Fonts.Inter`, reads clearly in dense controls, and keeps numeric labels stable.
- Traditional Chinese UI text: Microsoft JhengHei UI on Windows, with Noto Sans CJK TC and Noto Sans TC as fallback families. This keeps CJK text clear in compact tool surfaces and avoids decorative display fonts.
- Technical fixed-width content such as addresses, hex bytes, CRC values, hashes, and terminal snippets should use Cascadia Mono, then Consolas as fallback.
- The general UI font stack is `fonts:Inter#Inter, Microsoft JhengHei UI, Noto Sans CJK TC, Noto Sans TC, Segoe UI` in Avalonia. Do not introduce additional decorative fonts in the product UI without owner approval.

## 12. Versioning, branching, and review

- `main` is the stable branch. Code progresses to `main` only through reviewed merge/PR。
- `0.1.0` is a development branch for bootstrap/core work。
- `v0.1.0-dev.0` is a bootstrap node tag, not a user release。
- Stable release tags use `vX.Y.Z` only。
- Risk class `R3` changes require human firmware review and byte evidence。

The owner requested review participation. Assistant/Codex review should focus on architecture boundaries, contract drift, fake tests, unsafe process execution, accidental original BIN mutation, and unsupported CRC/Header assumptions.

## 13. Dev0 Done Criteria

`0.1.0-dev.0` is acceptable when:

- Repository structure, AGENTS, skills, CI, installer scripts and release skeleton exist。
- Solution builds with pinned .NET 10 SDK。
- Avalonia shell and CLI doctor run。
- CRC worker Protocol 1 tests pass。
- Domain range/diff policy tests pass。
- External combiner runner contract and validator tests exist。
- No source file treats `combiner.exe` version as float。
- No production code references `refcode`。
- `python scripts/verify.py --all` passes in CI or equivalent environment。

## 14. Next Milestones

- `0.1.x–0.5.0`：bootstrap, composition core, Standard Merge parity, and DP/CtrlRAM Replace beta。
- `0.6.0–0.7.0`：unified workflow data model, General Merge/Replace, saved rules, and deferred AB work only after owner reactivation。
- `0.8.0`：packaging/performance。
- `0.9.0`：stable Util Tools raw-BIN Hex Editor milestone；後續 UAT 修正進入 `0.9.x`。
- `0.10.0`：完成 IC-first maintainability architecture inventory、canonical terminology、後續 promotion 流程、驗證標準與 ticket dependency planning；不在本版本一次搬動 production ownership。
- Subsequent `0.10.x`：依核准 dependency graph 逐一交付可獨立驗證的 vertical slices；版本號在 ticket graph 核准後分配，不由本規格預先猜測。
- `1.0.0`：signed-off support matrix。

## 15. 0.10.x Maintainability Program Specification

Status: owner-approved on 2026-07-25. This section records the accepted
architecture workshop outcome and is the source for the `0.10.x` dependency
plan and its linked GitHub tickets. Approval does not by itself authorize a
production refactor, a firmware fact change, support promotion, or release.

### 15.1 Problem Statement

NFC can perform the current workflows, but many concepts are maintained through
separate catalogs, Workbench projections, ViewModel state, formatters, controls,
and workflow-specific helpers. IC facts, artifact metadata, topology/count
selection, memory presentation, output naming, input inspection, and readiness
can therefore acquire more than one effective owner. The result is repeated
code, stale mode state, inconsistent UI binding, ambiguous terminology, and a
high review burden whenever an IC or workflow changes.

The repository also has substantial tests and golden evidence, but it cannot
yet produce one route-level answer to “which executable workflow variants are
protected by direct golden, approved alias, synthetic oracle, contract-only
coverage, or no independent evidence.” Declared test count is not measured
line/branch coverage, and the canonical verifier retains avoidable duplicated
CI ownership and serial critical-path work.

The maintainability program must reduce these sources of divergence without
changing firmware bytes opportunistically, weakening human/evidence gates,
redesigning the accepted Hex Editor, or moving the whole refactor into one
release.

### 15.2 Solution

`0.10.0` defines the target architecture, canonical terminology, promotion
workflow, migration invariants, and validation standards. Production changes
then move through small vertical slices across later `0.10.x` releases.

The target architecture starts from the selected IC and user-facing IC Count,
resolves one immutable capability snapshot, compiles one composition, and
projects every workflow, metadata inspection, memory view, output name, UI
state, and report from canonical referenced definitions. A concept is defined
once and reused through typed references; resolved plans add applicability,
readiness, and per-run state but never copy firmware ranges, fields, formatters,
or processor authority.

Each implementation slice first characterizes its current external behavior,
makes an explicit disposition for every observed behavior, and only then
moves one responsibility through one compatibility seam, proves the required
byte/report/state/UI parity, and deletes the old owner only after every caller
and evidence gate has moved. The approved ticket dependency graph determines
implementation order. Owner release decisions recorded in this spec and the
version-governance documents determine which dependency-complete slices belong
to each `0.10.x` version.

### 15.3 User Stories

1. As a firmware operator, I want to select an IC and understandable IC Count, so that I never need to interpret internal topology terminology.
2. As a firmware operator, I want each selected IC/count combination to expose only applicable workflows, slots, metadata, and integrity routes, so that unavailable behavior cannot appear usable.
3. As a firmware operator, I want switching between Standard Merge, AB Merge, Customized Merge, and CtrlRAM Replace to restore only compatible state, so that data from a previous mode cannot leak into the current page.
4. As a firmware operator, I want stale background inspection results rejected after an IC, count, slot, or file change, so that the UI cannot publish obsolete facts.
5. As a firmware operator, I want a missing prerequisite to say which input must be loaded, so that a topology-dependent DP inspection can say `TP input pending` instead of showing an unexplained gray value.
6. As a firmware operator, I want each file slot to remain compact while showing Checking, Verified, Warning, or Error through consistent icons and surfaces, so that status is clear without repeated badges.
7. As a keyboard or screen-reader user, I want the same slot reason and next action available through focus and accessible descriptions, so that hover is never the sole information channel.
8. As a firmware operator, I want report failures and warnings to start with one plain-language outcome, impact, and action, so that technical details do not hide the primary problem.
9. As a firmware operator, I want an oversized CtrlRAM input warning to say that trailing bytes were ignored, so that truncation behavior is immediately understandable.
10. As a firmware operator, I want Memory Layout to use one consistent role palette and separate state effects, so that DP, TP, TP Backup, LDC, General data, Reserved data, and CtrlRAM subtypes retain stable meanings.
11. As a firmware operator, I want unresolved placement shown as a non-geometric pending item, so that the application never draws a guessed range.
12. As a firmware operator, I want Standard Merge to show Pending or Will Write, AB Merge to show DP AB plus TP Normal/TP Backup placement, and Replace to show Kept or Will Replace, so that the visual language matches the workflow.
13. As a firmware operator, I want Changed and Unchanged to appear only after Preview or Build comparison, so that intent is not confused with observed bytes.
14. As a firmware operator, I want CtrlRAM regions labeled by subtype and IC/endpoint without a redundant legend, so that multi-IC layouts remain readable.
15. As a firmware operator, I want Header, Header Copy, and CRC details kept in technical reports rather than colored as primary Memory Layout content, so that the layout emphasizes the data I selected.
16. As a firmware operator, I want output names derived from the accepted inspection snapshot, so that filename metadata matches the bytes actually used by execution.
17. As a firmware operator, I want explicit output overrides and automatic names to share one safe destination policy, so that outputs may replace unrelated prior outputs but never a selected input.
18. As a firmware operator, I want the existing Hex Editor appearance, navigation, editing, search, history, and Save As behavior preserved, so that maintainability work does not degrade a successful tool.
19. As a report reader, I want Hex Diff to reuse the same high-performance read-only viewport foundation, so that reports and the editor share rendering quality without sharing mutation authority.
20. As a BIN inspector user, I want metadata structures formatted through the same read-only viewer and formatter pipeline, so that identical bytes are not interpreted differently by each screen.
21. As a CLI user, I want the same IC resolution, mapping draft, inspection, validation, naming, and composition contracts as the UI, so that automation and desktop behavior cannot diverge.
22. As a Customized Merge user, I want one Start + Length
    range editor with a derived read-only inclusive end and selected files
    bound to accepted length and SHA-256 snapshots through explicit
    Reload/Rebind, so that every surface uses the same half-open ranges and
    same-size mutation cannot silently change validation, Preview, or Build
    bytes.
23. As a Saved Rule user, I want mappings to round-trip through the same typed draft used by UI and CLI, so that saving a rule cannot silently lose unsupported semantics.
24. As a firmware profile author, I want an IC to be the root of artifact, map, IC-count, metadata, workflow, and integrity resolution, so that related facts are discoverable through one coherent model.
25. As a firmware profile author, I want DP represented as required Initial Code plus optional LDC and TP represented separately, so that artifact structure matches firmware meaning.
26. As a firmware profile author, I want each artifact or part to declare zero or more metadata structures once, so that locators, fields, ranges, and formatter definitions are not copied into inspection plans.
27. As a firmware profile author, I want DPCMI to be the sole Initial Code structure that derives DP Version and Jira, so that a legacy DP-version locator cannot become a competing physical authority.
28. As a firmware profile author, I want the all-IC FirmwareConfig General Parameters structure modeled once and reused for typed TP FW, Common FW, PID, observed IC Count, sensor totals, Display/TP resolution, maximum-finger, report-IRQ, and outermost-IC-master facts, so that each consumer does not decode the same prefix independently.
29. As a firmware profile author, I want TP Flash Header represented as a common metadata structure with named spans, fields, series, groups, and instances, so that inspection, relocation, integrity, copy, and reporting reference the same geometry.
30. As a firmware profile author, I want every physically declared repeated CRC field retained while applicability marks it Active, Unused, or Unknown, so that field existence is not mistaken for mutation authority.
31. As a firmware profile author, I want `PerfectFamilyRelationship` to own one complete firmware definition while every partial relationship uses one typed, fact-scoped `SharedFactRelationship` with a readable role, so adding TP Flash Header or DiffDLM sharing does not require another relationship class and cannot leak unrelated facts.
32. As a firmware profile author, I want symmetric AB layouts instantiated from one bank-relative definition where evidence supports it, so that A and B ranges are not duplicated.
33. As a firmware profile author, I want irregular NT51950/NT51951 AB layouts to model only the opaque seed, required anchors, and TP paste mappings execution needs, so that the model does not invent unnecessary internal structure. Since decision 192 (2026-09-29), the TP complement is declared as coarse owner-declared DP regions; DP-internal structure is still not modeled.
34. As a firmware owner, I want TP BIN positions, final Flash positions, encoded Header addresses, and TP Backup placement distance to be distinct typed concepts, so that relocation cannot add an offset twice or mutate the wrong bytes.
35. As a firmware owner, I want POSTBUILD transport scope separated from semantic write authority, so that an external processor may receive a staged bank container without gaining permission to change DP.
36. As a firmware owner, I want TP Normal to remain immutable and TP Backup relocation/POSTBUILD to touch only explicitly declared fields, so that AB processing remains bounded by evidence.
37. As a firmware owner, I want missing DPCMI mappings and missing independent golden routes reported as evidence gaps, so that architecture completion cannot be confused with support certification.
38. As an application maintainer, I want one immutable resolved capability root with typed child models and one resolution token, so that children from different selections cannot be mixed.
39. As an application maintainer, I want capability, artifact, metadata, composition, and readiness projections to reference canonical definitions, so that a convenient DTO cannot become a second firmware model.
40. As an application maintainer, I want capability availability, evidence status, input readiness, and runtime dependency readiness modeled separately, so that one ambiguous `IsReady` flag cannot control unrelated decisions.
41. As an application maintainer, I want a refreshable runtime dependency snapshot, so that installing or correcting an external tool does not require restarting after a cached missing result.
42. As a UI maintainer, I want one slot-state model, one information-card anatomy, one range control, one semantic button system, and one theme-role palette, so that padding, alignment, interaction, and accessibility are not reimplemented by every mode.
43. As a UI maintainer, I want Presentation to receive typed semantic roles rather than labels, HEX colors, or pixel widths from Bootstrap, so that localization and responsive layout do not alter firmware meaning.
44. As a test maintainer, I want one workflow-regression matrix projected
    from the canonical capability authority, so that selectable, executable,
    evidenced, and published routes cannot drift across independent lists.
45. As a firmware operator, I want DiffDLM shown as one compact Memory Layout
    segment whose hover/focus card says how many active Diff NF segments are
    kept and can disclose their exact IC/block/source/target ranges, so internal
    masking remains inspectable without splitting the primary layout bar.
46. As a test maintainer, I want an executed .NET/Python coverage baseline and non-decreasing changed-module ratchet, so that test count cannot be presented as coverage.
47. As a test maintainer, I want a changed-input oracle for every migrated mapping family, so that a self-replacement case cannot conceal a no-op implementation.
48. As a CI maintainer, I want the canonical verifier to run safe top-level lanes with bounded concurrency and isolated logs, so that verification is faster without becoming nondeterministic.
49. As a CI maintainer, I want a single low-memory serial fallback and measured lane timings, so that concurrency claims remain reproducible on local Windows and CI.
50. As a reviewer, I want each refactor ticket to move one responsibility through one named compatibility seam, so that architecture, byte, UI, and deletion consequences remain reviewable.
51. As a reviewer, I want old owners deleted only after all callers migrate and evidence classifications do not regress, so that a cleanup cannot silently remove protection.
52. As a release owner, I want later `0.10.x` version allocation decided from an approved dependency graph, risk, evidence, and review size, so that arbitrary version buckets do not drive architecture.
53. As a future IC-authoring UI designer, I want trusted bundles to use typed IDs, hashes, versions, and reviewable candidates, so that UI-assisted authoring can be added later without allowing runtime self-promotion.
54. As a migration reviewer, I want every characterized behavior classified
    before it becomes a parity gate, so that known defects are not preserved as
    compatibility contracts and uncertain firmware behavior is not guessed.
55. As a repository owner, I want every Core slice to exhaust its reviewed,
    evidence-backed deletion ledger under exact descending ratchets, so that
    duplicated owners and compatibility paths are actually deleted rather than
    reorganized into equally large replacement modules or retained to chase an
    unsupported numeric forecast.
56. As an NT51928 operator, I want one Standard Merge
    capability to resolve either the shared `0x40000` no-LDC form or the
    `0x80000` LDC form, so container differences do not create duplicate
    profiles, routes, or Support Matrix rows. The former DP Replace portion
    of this story is retired in 1.1.10; its canonical container facts remain.
57. As a firmware operator, I want an applicable replacement group to require
    at least one selected part while leaving each member optional, and I want a
    uniform Initial Code/DP/TP/LDC region reported as a warning rather than a Build
    blocker, so optional composition and firmware plausibility remain distinct
    from execution safety.

### 15.4 Implementation Decisions

#### Program and migration boundary

1. `0.10.0` is an architecture, terminology, evidence-inventory, process, and
   validation-planning release. It does not contain the complete production
   restructuring.
2. Later work is divided into independently reviewable vertical slices. Each
   slice has one behavioral goal, one compatibility seam, one deletion
   boundary, one narrow test set, and an explicit final verification gate.
3. The initial planning approval fixed no exact post-`0.10.0` allocation.
   Ticket planning first established dependencies; the latest owner decision
   records `v0.10.1` as the headless foundation, `v0.10.2` as the canonical
   desktop-adoption and first compatibility-deletion checkpoint through #254,
   `v0.10.3` as the complete remaining refactoring graph through #197,
   `v0.10.4` as its simplification audit plus the measured Home-window startup
   target whose stable package retained an explicit 700 ms miss, `v0.10.5` as
   unified preload performance control, and `v0.10.6` as the configured-path
   managed-version experience whose owner-approved contract is
   `docs/specs/v0.10.6-version-management.md` and accepted ADR 0051.
   Release grouping never bypasses dependency or evidence gates.
4. A slice may introduce a compatibility adapter temporarily, but it must name
   the callers that remain and the evidence required for deletion. A permanent
   parallel owner is not an acceptable endpoint.

#### Canonical ownership and resolution

5. The selected IC is the query root. User-facing selection is always labeled
   `IC Count`; internal topology constraints may express Single, generic
   Cascade, exact count, or count range.
6. Application owns one read-only `ResolvedCapability` query/session snapshot
   with a `CapabilitySelection`, trusted provenance,
   `CapabilityFingerprint`, and `ResolutionToken`. It references the existing
   Domain `ResolvedFirmwareImageMap` when physical resolution is available and
   a `CompiledComposition` when compilation has succeeded. It neither replaces
   nor duplicates those types: `ResolvedFirmwareImageMap` remains physical
   resolution authority and `CompiledComposition` remains sole execution
   authority. Strongly typed children may be consumed independently but cannot
   be mixed across roots.
   `CapabilityFingerprint` deterministically identifies the complete reviewed
   capability definition, including its closed allowed map variants,
   selection-group and compiler semantics, artifacts, metadata, workflow,
   integrity, and processor constraints. The exact selected map/topology,
   selected slots, General mappings/initializer, and selected processor plan
   belong instead to the resulting `CompilationFingerprint` on the sole
   `CompiledComposition`. It excludes authoring policy, evidence, publication,
   current authoring values, and current-machine runtime dependency state.
   Those inputs retain their own version/hash provenance. Every catalog publication creates a new
   `ResolutionToken`, even when the firmware fingerprint is unchanged, so
   action availability and presentation are re-evaluated without discarding
   reusable firmware-inspection cache entries.
   `CanonicalCapabilityCatalog` is the one logical authority for exact
   IC/workflow/IC Count/map-variant routes. It references canonical trusted
   definitions and keeps route authoring availability, execution admission,
   evidence classification, and publication/support status as four independent
   facts. It does not copy firmware facts. A `ResolvedCapability` is its
   selection-scoped Application projection; `SupportMatrix` is its enumerated
   reporting/CI projection. Neither projection is an independently maintained
   support list.
   Dynamic publication recomputes `CapabilityFingerprint` from its compilation
   contract and rejects an incoherent supplied fingerprint. Binding the exact
   compiler result rejects missing selection groups, logical-family drift,
   processor drift, or missing typed selector/plan/report bindings. Runtime
   processor authority is derived only from the compiled invocation; report
   projection/source identity is derived only from metadata-plan entries with
   the declared report-classification purpose. For CtrlRAM, a reportful
   runtime registration also names one exact same-IC Standard-profile map;
   startup admission materializes that exact map through the canonical profile
   compiler before publishing any CtrlRAM route. Missing, extraneous, unknown,
   cross-IC, or same-capacity substitute maps fail closed. The actual metadata
   plan contributes its resolved map id to compilation admission, so it cannot
   drift from the reviewed capability binding. The postbuild proof is bound
   to the exact `CompilationFingerprint`, planner-derived write sections,
   complete compiler mappings, processor-authorized resolved write views, typed
   postbuild validation authority, and metadata-located firmware-version
   backup fields.
   Routes whose reviewed profile has no report-classification entry omit those
   report bindings and must omit the counterpart declaration. The IC files'
   route publication owns only the cross-workflow counterpart reference; the
   Standard profile/family and profile compiler remain the sole owners of map
   geometry, metadata purpose, and materialization. No raw adapter binding may
   compensate for another owner's missing semantics.
   Preview and Build require the same compiled object instance retained by the
   accepted `ResolvedCapability`; matching fingerprint strings do not permit
   cross-publication substitution.
7. `ResolvedArtifactPlan`, `ResolvedMetadataPlan`, and
   `ResolvedCompositionCapability` retain canonical references plus
   applicability, prerequisites, readiness, and permitted per-run state. They
   never copy firmware ranges, artifact parts, metadata fields, formatter
   definitions, behavior bindings, processor declarations, or integrity routes.
8. Memory Layout is a transient pure projection from the resolved canonical
   definition, authoring state, and optional compiled composition. It is not a
   persisted resolved child or another map authority.
9. Trusted IC, artifact, map, relationship, metadata, workflow, and integrity
   definitions converge into typed, versioned IC files whose embedded receipt
   closes their hashes. Runtime reads only the current schema; legacy conversion
   is explicit, offline, and temporary. A future UI may create untrusted
   candidate IC files but cannot approve or promote them.

#### Capability authority, admission, and portable onboarding

- Application owns the runtime `CanonicalCapabilityCatalog` query and join
  policy. Profiles owns trusted firmware-definition normalization, map
  resolution, and canonical compilation. Infrastructure reads and hash-validates
  trusted IC files, authoring policy, evidence, and publication data through
  ports. Bootstrap performs DI/composition wiring only. UI and CLI query
  Application and never maintain a private IC list or deserialize profile files.
- The catalog joins typed references to independently owned facts. The embedded
  IC file receipt binds exact bytes; composition profiles declare firmware
  behavior; exact-route authoring policy declares one shared
  `Available`/`Unavailable` result for UI and CLI; evidence classifies regression
  authority; publication policy classifies the support claim. UI and CLI cannot
  override or diverge from that result. Presence in any one source never implies
  a fact owned by another source. A missing authoring-policy entry is a
  fail-closed materialization error, not an implicit `Unavailable`. During
  migration only a named legacy adapter may report that omission as `Missing`;
  it cannot expose Build, and the route cannot become canonical until the policy
  is explicit.
- Normal Merge/Replace authoring selectors and normal CLI list/help output
  enumerate only exact routes whose shared authoring policy is `Available`.
  `Unavailable` routes are not shown as disabled clutter on authoring pages and
  cannot execute when requested directly; CLI returns a stable typed
  unavailable issue. Support Matrix remains the complete transparency surface
  and lists both values with policy provenance/reason so an intentional
  `Unavailable` cannot be confused with missing data.
- Every canonical exact route also has one explicit versioned
  `PublicationStatus`, such as `Supported`, `Candidate`, `Internal`, or
  `TestOnly`. Missing publication policy is a fail-closed materialization error,
  never an implicit `Internal` or `Unsupported`. #195 completed the migration:
  every canonical route now carries one of the four explicit decisions, the
  conservative non-public baseline is `Internal`, and the legacy
  `Unclassified` enum/value is rejected at policy intake.
  `EvidenceStatus.Missing` remains a valid explicit evidence result and is not
  treated as missing publication data.
- Stable `RouteId` identifies only the logical exact route: IC, workflow,
  IC Count variant, and map variant. Integrity/processor, artifact/metadata,
  operation, and other firmware-semantic revisions do not create duplicate
  logical rows; they participate in `CapabilityFingerprint`. Authoring,
  publication, and evidence decisions pin both `RouteId` and the expected
  fingerprint. A fingerprint change makes every prior decision stale and
  non-authoritative until explicitly reviewed/superseded. In particular, an old
  `Available` authoring decision cannot keep Build enabled for changed firmware
  semantics; authoring, support, and evidence never carry forward
  automatically.
  For a capability whose accepted definition owns a closed map-variant set,
  such as NT51928 dual capacity, the route map axis identifies that reviewed
  set. Changing the set stales `CapabilityFingerprint`; selecting one admitted
  member belongs to `CompilationFingerprint` and does not create a second
  Support Matrix row.
- Execution admission is not a hand-authored catalog boolean. The canonical
  compiler proves it by producing a valid `CompiledComposition` that is eligible
  for engine execution. Runtime dependency readiness is a separate refreshable
  environment result and never mutates trusted facts. Build availability is
  derived from shared authoring availability, execution admission, input
  readiness, and runtime dependency readiness; evidence and publication status
  remain certification/release facts.
- A valid current-fingerprint route may resolve `EvidenceStatus.Missing` and
  still Build when authoring, execution, input, and runtime-dependency gates are
  ready. That result produces a critical certification inconsistency for
  Support Matrix/System Information and blocks support promotion, CI/release,
  and formal certification; it does not become a hidden byte-execution switch.
  A new `Supported` decision must pin the current fingerprint and satisfy the
  route/risk-specific evidence and human gate—there is no single global evidence
  rank suitable for every workflow. Malformed, required-but-absent, or
  hash-invalid evidence/policy source data is instead a catalog integrity
  failure and follows the last-known-good/cold-start fail-closed rules.
- By the end of `0.10.x`, adding an IC that uses the existing closed vocabulary
  is data-only onboarding: versioned IC files declare IC identity,
  perfect-family membership or typed shared-fact relationships, maps and IC Count
  applicability, artifacts, metadata structures, workflow profiles, and
  evidence references; the release build embeds the reviewed bytes and binds
  them with its receipt.
  Compiler/Domain/Application/Bootstrap/CLI production code may branch only on
  closed semantic kinds, never IC, family, or workflow identity/name.
  Single/Cascade, IC Count, topology, map, capacity, and family variation are
  definition/applicability data. Behavior outside the existing vocabulary
  requires one reusable reviewed primitive with coordinated schema, Domain,
  compiler, fingerprint, conformance, and evidence updates; an IC-specific
  workaround is forbidden. Manifest-pinned external processors remain
  constrained adapters rather than compiler plugins.
  Deterministic validation, resolution, compilation, fingerprints, conformance
  tests, and golden vectors must be host- and language-neutral. They cannot
  depend on Avalonia, Workbench DTOs, C# reflection, or private UI state.
- IC files cannot supply executable code, scripts, dynamic assemblies, or
  arbitrary processor implementations. New firmware semantics require a
  reviewed version of the closed schema/domain vocabulary. Approved external
  processors remain manifest-pinned host adapters selected only by canonical
  compiled declarations.
- A later IC-authoring UI may create, validate, and export an untrusted
  candidate. It cannot mutate the live catalog or promote itself. Independent
  review, CI/evidence, and the required firmware-owner gate promote exact bytes
  by admitting the IC files into a reviewed release build; runtime then
  atomically publishes a new immutable catalog snapshot. `Trusted`, `execution-admitted`, and
  `published/supported` remain independent conditions. An exact-route key is
  unique: duplicate entries or conflicting definition identities/hashes never
  use load order, version preference, or last-write-wins. They reject the new
  snapshot. A running process retains its last-known-good snapshot; a cold start
  with no valid snapshot blocks every Build and exposes a typed catalog
  diagnostic through Application to both UI and CLI.
- Catalog publication is explicit and deterministic. A process materializes the
  trusted catalog at startup and may replace it only through one Application
  `Reload Catalog` command. Runtime filesystem watching and implicit hot reload
  are forbidden. Reload validates a complete candidate catalog before one
  atomic publication; failure retains the last-known-good snapshot and updates
  the separate system diagnostic. A later authoring UI may request this same
  command only after its reviewed promotion has completed
  atomically. Each CLI process loads the current trusted catalog at startup.

#### NT51929 Standard Merge canonical tracer

- The first ownership-migration tracer is exactly `NT51929 + Standard Merge`.
  It proves the IC-neutral Application catalog/query/command seam, canonical
  resolution snapshot, existing `CompiledComposition` execution boundary, CLI
  route, report trace, output naming inputs, and one temporary Workbench
  delegation without changing desktop layout.
- The approved fixed output/map length is `0x40000`, not `0x80000`: DP occupies
  `[0x0000, 0x6000)`, `[0x6000, 0x7000)` is the explicit gap, and TP occupies
  `[0x7000, 0x40000)`. The compiled workflow contains exactly `copy-tp` and
  `copy-dp`, with no processor stage. `0x80000` belongs to NT51929 AB Merge and
  must not leak into this tracer.
- Processor behavior is route-specific. NT51929 Standard Merge has no
  POSTBUILD; NT51929 CtrlRAM Replace uses the approved legacy Combiner
  POSTBUILD for its applicable Single/Cascade routes; NT51929 AB Merge has no
  external processor but relocates its declared TP Backup scalar fields. A
  catalog must never infer one of these facts from the IC identity alone.
- The tracer has no NT51929-specific contract type, service, or executable
  branch. Current NT51929 Standard Merge Workbench callers delegate to the same
  Application seam used by CLI. Standard Merge for the NT51919/NT51929/NT51932
  perfect family resolves DPCMI solely from CMD1 Page 0 `[0x401A,0x401D)`;
  AB retains its existing per-bank CMD Page resolution and General has no DPCMI
  reader. There is no fallback or second executable owner. Standard Merge
  tracing is complete under CMD Page authority. The proposed DP Replace tracer
  migration was cancelled by the 1.1.10 retirement; surviving full-image
  inspection uses canonical family views and the shared metadata owner.
  Remaining headless-route tracer work retains its separate scope.

#### Application use-case boundary

- Issue #195 retired `WorkbenchCompositionService` after proving zero UI, CLI,
  production, and executable-test callers. Capability query, authoring-session,
  inspection, memory projection, output naming, planning, and execution now
  have focused owners; no replacement all-workflow facade is permitted.
- NFC is not a supported .NET SDK at this stage. Bootstrap, Presentation,
  ViewModel, and other implementation C# types do not gain compatibility
  authority merely because they are declared `public`; they may change or be
  deleted after repository callers, bindings, and tests migrate. The refactor
  does not retain indefinite shims for unknown DLL consumers.
- All executable routes ultimately converge on one current IC file/
  profile compiler path. Legacy C# built-in profiles, legacy compilation
  identity/admission, `LegacyRuntimeExecutable`, and their catalogs are
  migration seams rather than a permanent second runtime. `CompiledComposition`
  remains the sole execution artifact. An affected R3 owner is deleted only
  after its route-level evidence gate permits it.
- Approved external `combiner.exe` processors are not the legacy runtime being
  retired. They remain manifest-pinned, staged, range-constrained adapters
  whenever the current trusted profile explicitly declares them.
- UI and CLI consume a small set of focused Application use-case contracts for
  capability/session resolution, input inspection, Preview/Build execution,
  and typed result/report retrieval. They do not consume a replacement
  `IWorkbenchEverything` facade, workflow-specific execution services, or
  Bootstrap-owned firmware DTOs.
- Bootstrap owns DI and composition wiring only. Each migration slice names the
  remaining facade callers and lowers the facade aggregate ratchet; the final
  slice proves zero callers and removes the facade.
- The 2026-08-09 owner amendment authorizes the complete legacy-architecture
  retirement to cross Application, Bootstrap, CLI, and Presentation contract
  boundaries. It supersedes #233's former no-Application/Contracts-redesign
  non-goal only for this named retirement program. The independently reviewed
  #352 Bootstrap/CLI reduction remains a stable predecessor and is not expanded
  into the cross-layer change. Each retirement slice first moves live UI and
  CLI callers to the canonical capability/session/inspection/Preview-Build/
  typed-report contracts, then deletes the displaced owner in the same
  dependency-ordered program. It may reshape the minimum canonical contract
  needed by those callers, but it cannot introduce another Workbench facade,
  compatibility service hierarchy, Bootstrap semantic owner, or indefinite
  forwarding shim. UI layout and observable CLI behavior remain unchanged;
  firmware facts, ranges, output bytes, processor authority, evidence, and
  support state remain under their existing R2/R3 gates.
- The 2026-08-09 terminal naming decision treats `Workbench` as a retired
  migration-compatibility architecture, not a firmware/domain or durable
  product concept. Completion requires zero `Workbench*` symbols in production
  Application, Bootstrap, CLI, and Presentation source. Presentation preserves
  the same visible workflows through Presentation-local ViewModels and the
  canonical Application contracts; it cannot retain or rename the old
  cross-layer DTO/facade graph. Historical specifications, ADRs, changelog
  entries, and migration evidence may retain the word only when they clearly
  describe the retired architecture. A zero-name result is not sufficient by
  itself: architecture guards must also prove that equivalent semantic owners
  or broad facades were not recreated under another name.
- The 2026-08-09 canonical lifecycle-contract decision replaces the legacy
  all-purpose `WorkbenchRunResult` boundary with three focused Application
  owners. `ActiveSessionSnapshot` is the only accepted-session, draft,
  capability, and compilation-identity snapshot;
  `CapabilityActionReadinessSnapshot` is the only Preview/Build readiness
  result; and `CompositionRunResult` plus its typed `CompositionRunReport` is
  the only execution result/report boundary consumed by UI and CLI. A rejected
  or unavailable action is a typed readiness or
  diagnostic/report outcome and cannot be represented as a fabricated
  execution result. Bootstrap cannot serialize an Application report into JSON
  for an in-process CLI or Presentation consumer to parse again. Exact
  capability and accepted draft state remain owned by the accepted session and
  are not copied into an execution result. Delivery facts or other live data
  that exist only on the retired result may be added to the existing focused
  canonical result/report contract, but cannot justify another aggregate
  facade or result envelope.
- The 2026-08-09 shared-execution decision requires every workflow to enter the
  same Application Preview/Build boundary from an exact accepted
  `ActiveSessionSnapshot` and a minimal typed request. Workflow-specific
  Bootstrap execution gateways such as Standard Merge, AB Merge, DP Replace,
  CtrlRAM Replace, and Customized Merge `Run*` methods are
  migration-only and are deleted. Firmware-semantic selections, including
  topology, IC-number policy, CtrlRAM firmware-version edits, General mappings,
  naming admission, and the compiled processor plan, must already be bound to
  the accepted typed draft, exact capability, or compiled composition before
  execution. Only host delivery intent, such as a selected output destination
  or optional additional delivery destination, may remain in the minimal Build
  request. Preview and Build consume the same accepted session, input
  identities, output-naming admission, capability fingerprint, and compilation
  fingerprint; Presentation and CLI cannot own workflow runners of their own.
- Complete retirement is byte-preserving. For every repository-declared or
  owner-approved BIN golden available at the independently reviewed #352
  baseline (`6ba7217299c3e2ddb1c38467e6f288d5710ffef1`), the refactored path must
  produce the identical complete output byte sequence, output size, lowercase
  SHA-256, naming tokens, mutation trace, and external-processor outcome from
  the same input fixture identities. Expected output, expected hash, padding,
  header, CRC, or tolerated range cannot be edited merely to make the
  refactoring pass. Any difference is a firmware-semantic change, stops this
  retirement program, and requires separate R3 authority and independent
  evidence rather than a golden update inside the refactor.
- The 2026-08-09 inspection-ownership decision permits one canonical
  Application inspection publication for each exact authoring revision. The
  publication is bound to the catalog resolution token, capability and
  compilation fingerprints, immutable artifact identities, typed draft, and
  per-slot results exposed through `ActiveSessionSnapshot.InputSlotStatuses`
  and its derived-publication evidence. Presentation, CLI, output naming,
  memory presentation, Preview, and Build consume that same accepted snapshot;
  they cannot reopen paths, repeat metadata decoding, rebuild readiness, or
  reinterpret a slot independently. Inspection is invalidated only by a file
  selection or content-identity change, typed draft change, catalog/publication
  revision change, or explicit Reload. Bootstrap path-based inspection,
  `FirmwareInspectionAdapter`, `WorkbenchFirmwareInspection*`, and equivalent
  duplicate inspection DTOs/services are migration-only and are deleted.
  **Dated clarification (2026-11-29; decisions 203 and 311):** This clarification
  supersedes the words "cannot reopen paths" above for one identity check at
  Build start, in the desktop application and in the CLI. Before admission,
  Standard Merge, AB Merge and CtrlRAM Replace Build compare each selected
  path's current length and SHA-256 with its accepted stamp and refuse any
  difference. Execution uses accepted bytes; current path content never enters
  execution. Preview does not check paths. There is no repeat metadata decode
  or Build-confirmation lease reread.
  **Dated clarification (2026-11-30, owner decision 16:27):** Customized Merge
  (shown as Customized Merge) checks current length and SHA-256 at Build start,
  once per distinct selected path, using identity-only inspection. A changed
  length or SHA-256 produces one nonblocking
  `authoring.general.selected-file-changed` warning per selected row. Missing,
  unreadable or unstable paths produce
  `authoring.general.selected-file-unavailable`, without a fabricated current
  hash. All affected rows are reported together; cancellation remains cancellation.
  Warnings carry row id, plain file name and accepted/current SHA prefixes
  (12 lowercase hexadecimal characters; unavailable current prefix is empty).
  Execution always uses accepted bytes. Preview and preparation perform no
  additional identity check; explicit selection/Reload still captures content.
  Each Build checks afresh: restored accepted content or a new selection clears
  the warning. Typed issue snapshots, Application report JSON and CLI text retain
  the warnings. This supersedes ADR 0044's Customized Merge run-bound reread/refusal
  wording and its references in ADRs 0048 and 0049. No other workflow's checks,
  output bytes, names or write ranges change.
- The 2026-08-09 memory-projection decision makes the Application
  `MemoryLayoutProjector` the only owner of semantic memory and input-slot
  projection. It consumes the exact accepted session and its canonical
  capability/compiled composition and publishes a typed `MemoryLayoutSnapshot`.
  Missing live client data is added minimally to that canonical projection, not
  recomputed in an adapter. Presentation owns only labels, localization,
  styling, display ordering, visibility, and interaction. It cannot calculate
  firmware addresses, ranges, region groups, required/optional membership,
  retained coverage, or compiled slot selection. Bootstrap
  `CompositionMemoryProjection*`, `ICompositionMemoryPresentation`,
  `WorkbenchMemory*`, and workflow-specific slot projections are deleted while
  preserving the current visible layout and exact compiled ranges/selection.
- The 2026-08-09 owner-wide single-path rule applies to every production module
  in this retirement, not only execution or memory projection. Catalog
  publication/resolution, authoring session state, inspection, readiness,
  compilation/planning, memory projection, output naming, Preview/Build,
  reporting, and delivery each have exactly one authoritative semantic owner
  and one executable route. Presentation and CLI consume the same typed
  Application route; Bootstrap and Infrastructure may perform only their
  declared wiring or adapter duties. A forwarding adapter cannot contain a
  fallback, re-resolution, reinspection, policy branch, semantic projection,
  or compatibility implementation. Each migration slice moves every live
  caller and deletes the displaced route in the same dependency-ordered
  program. Completion requires source/call-graph guards proving both zero
  legacy routes and the absence of renamed parallel implementations.
- The 2026-08-09 output-naming decision makes
  `CompositionRunService.ResolveOutputNameAsync` and
  `CompiledOutputNameResolver` the only production naming path. Naming consumes
  the exact accepted session, canonical inspection publication, compiled
  naming plan, and declared effective date once. Preview returns the typed
  naming result and admission identity; Build reuses that exact accepted result
  and rejects a changed session, artifact identity, authoring revision,
  publication token, capability fingerprint, or compilation fingerprint rather
  than re-reading or re-deriving a name. A manual filename override remains
  typed host Build intent and cannot alter profile naming semantics. CtrlRAM
  firmware-version edits or other semantic naming inputs must first be part of
  the accepted typed draft/session. Bootstrap `CompositionOutputNaming*`,
  `WorkbenchOutputName*`, path-backed naming helpers, and UI/CLI workflow
  auto-name preflights are deleted while preserving the exact displayed name
  and all golden naming tokens.
- The 2026-08-09 catalog-ownership decision establishes one publication chain:
  an Infrastructure adapter loads and trust-validates immutable bundle source;
  Profiles alone normalizes profiles, resolves map/profile semantics, and
  compiles canonical definitions; Application's
  `CanonicalCapabilityCatalog` alone publishes, reloads, caches, and resolves
  fixed or dynamic `ResolvedCapability` routes and issues each
  `ResolutionToken`; accepted sessions consume that publication. Narrow ports
  invert the loader/compiler dependencies where required. Bootstrap only
  registers those implementations. It cannot materialize routes, maps,
  fingerprints, or fallback lookup state, retain a second cache, or project a
  second catalog. Presentation and CLI query only the Application snapshot.
  `CanonicalCapabilityCatalogMigrationSource`, Bootstrap
  `CanonicalCapabilityResolution*`, `CanonicalCapabilityProjection*`, and
  equivalent route/materialization owners are deleted rather than renamed.
- The 2026-08-09 authoring-state decision makes `AuthoringSessionState` and
  `CompiledAuthoringWorkflowService` the only production mutation path. The
  desktop owns exactly one isolated session for each surviving workflow (five
  after the 1.1.10 DP retirement, formerly six); a
  CLI invocation owns an isolated ephemeral session. IC, IC Count, slot,
  typed-draft, and Reload changes enter the same typed Application command
  path. One accepted user mutation advances `AuthoringRevision` exactly once
  and the same owner invalidates every stale inspection, readiness, naming,
  and memory publication. Presentation retains only display and
  interaction state and cannot mutate or rebuild the canonical session. UI and
  CLI use the same commands and queries. Bootstrap `CompositionPlanningAdapter*`,
  workflow-specific `ICompositionAuthoringExperience`/
  `ICompositionAuthoringSession` methods, `Workbench*InputProjection`, and
  equivalent slot/draft reconstruction are deleted. Merge/Replace session-set
  wrappers are also deleted when they provide only grouping; Presentation owns
  the five surviving session instances directly rather than introducing another aggregate.
- The 2026-08-09 report-and-delivery decision makes
  `CompositionRunResult`/`CompositionRunReport` the complete typed outcome of
  the shared Build path. Profiles and the compiled composition declare each
  optional delivery artifact, its source `ByteRange`, kind, and naming policy.
  This narrow canonical delivery vocabulary may require a coordinated,
  versioned composition-profile schema, Domain, compiler, and fingerprint
  extension because the pre-retirement runtime reconstructs A FlashCode
  delivery in Bootstrap. It may only encode the existing reviewed behavior and
  cannot change route admission, firmware geometry, output bytes, naming
  tokens, or processor execution.
  A caller supplies only whether to deliver and the adapter-owned destination;
  it cannot change the kind or range. Application extracts the artifact from
  the already-produced immutable output bytes and commits primary and optional
  outputs through the output-writer port without reopening inputs, compiling,
  or executing a processor again. The result reports every committed artifact
  and delivery failure in typed form. Presentation and CLI consume that typed
  report. JSON is serialized once only at an explicitly requested external
  report-file boundary and preserves the existing schema, fields, and CLI
  presentation; it cannot be an in-process transport. Bootstrap report
  serialization/parsing, `IAbMergeDeliveryPlanning`,
  `AbMergeAFlashCodeExportService`, `WorkbenchAbAFlashCodeDeliveryPlan`,
  `WorkbenchDeliveryArtifact`, and CLI report-JSON parsers are deleted.
- The owner-approved vendor dialog design of 2026-12-02 adds one optional Vendor
  section after output settings in the shared Build confirmation. Its drop-down
  groups panel makers, Tier 1 and OEM in that order, with None first and selected
  by default. Feature rows appear only after selecting a vendor. The footer
  switch defaults off; its method drop-down appears only while on and defaults
  to the published checksum32 value. In the GUI, Standard Merge and AB Merge turn
  the switch on when the deciding input has an INX footer with method 0x0: DP, or
  TP when DP has none. Only the switch turns off a footer proposed from an input;
  selecting vendor None does not. The Merge CLI is unchanged: it adds a footer
  only with `--inx-footer <method>`. See
  [ADR 0103](docs/adr/0103-merge-input-footer-proposal.md).
  The output size row shows the complete
  length supplied by the port. An unverified method turns the bottom status
  line into a warning with a triangle icon. The section is hidden when no vendor
  capability is declared; a declared but unavailable switch is disabled with its
  reason in a tooltip. Cancel, Escape and close restore opening values, while
  Continue keeps accepted writes. Nothing is saved across sessions. While the
  dialog is open, the host keeps the IC and mode fixed, and a setting the dialog
  has changed stays writable until close so Cancel can restore its opening
  value through the same setters. A new IC or mode starts with no vendor selected.
  [ADR 0092](docs/adr/0092-generic-vendor-options-port.md) and
  [UI data ports v1](docs/contracts/ui-ports-v1.md#c5-generic-vendor-options)
  own the port and staged implementation boundary; data/schema and Standard
  Merge wiring remain unbuilt, and None activates no vendor capability.
- The 2026-08-09 outer-boundary decision makes Bootstrap a composition root
  only. Presentation does not reference Bootstrap; CLI parsing, diagnostics,
  and console rendering live in `NvtFwCombiner.Cli`; both clients invoke the
  same focused Application commands and queries. Bootstrap owns only startup,
  dependency registration, lifetime/disposal, and platform-adapter selection.
  It exposes no callable workflow method, static semantic adapter, service
  locator, cache, or client DTO. `WorkbenchHostServices`,
  `CompositionExperienceAdapters*`, `CompositionExecutionPort`, and equivalent
  forwarding shells are deleted. A Presentation-local immutable dependency bag
  is permitted only when it has no methods, cache, state transition, fallback,
  or policy; otherwise ViewModels receive focused ports directly. Tests use the
  canonical Application use case or the real composition root rather than a
  public Bootstrap convenience gateway. Moving CLI-owned presentation code out
  of Bootstrap is reported as relocation, not claimed as a code-size reduction.
- The 2026-08-09 external-processor decision distinguishes required external
  protocol compatibility from the retired application architecture. A
  supported legacy Combiner.exe protocol adapter may remain only when its
  wire/argv/staging contract is genuinely distinct. Every compiled processor
  operation follows one route: its Profiles-owned compiled processor plan
  enters Application `IExternalProcessor`, the staged external processor host
  selects exactly one registered protocol adapter, and the adapter uses the shared
  staging, process, diff, declared-range, assertion, cleanup, and audit safety
  owners. Runtime `LegacyCombinerPostbuildPlanner` and any IC/workflow-based
  command-plan reconstruction are deleted; the command plan is fixed during
  Profiles compilation. Common host behavior cannot be copied between protocol
  adapters, and a compiled operation cannot fall back to a second adapter.
- The 2026-08-09 compatibility decision classifies public Workbench and
  Bootstrap migration APIs as accidental CLR surface of the desktop
  application, not a supported SDK. They, their constructors, and their methods
  are deleted with their final callers. The retirement cannot retain
  `[Obsolete]` wrappers, type forwarders, compatibility assemblies, or dual old
  and new entry points, and repository tests migrate to the canonical contract
  rather than keeping production compatibility code. Durable compatibility is
  limited to explicitly governed external surfaces: CLI commands/options/exit
  behavior and observable text, Saved Rule and report JSON schemas, profile
  bundle and firmware-family contracts, external-processor protocols, and user
  file/settings formats. UI behavior and golden outputs remain unchanged. Any
  evidenced repository-external CLR consumer stops the affected deletion for
  separate owner review; it does not justify a speculative shim.
- The 2026-08-09 migration decision requires vertical retirement slices rather
  than an additive replacement foundation. Every mergeable slice adds only the
  minimum canonical contract, migrates all named live UI/CLI callers, deletes
  the displaced owner and forwarding path, lowers the exact ratchets in the
  same commit, and is net-negative for both runtime and full production source.
  Cross-assembly relocation is reported separately. Temporary adapters or dual
  paths may exist only in unmerged feature-branch intermediate commits and
  cannot enter `0.10.x`. The dependency order is catalog publication/resolution;
  authoring session plus canonical inspection; memory plus output naming;
  shared Preview/Build plus typed result/report/delivery; CLI and Presentation
  caller convergence; then Bootstrap wiring-only and terminal zero-symbol/
  renamed-path cleanup. Each slice runs proportional architecture, Polytail,
  and golden evidence; the terminal slice runs the complete verifier, all
  available BIN goldens, and zero-legacy/parallel-owner guards. A candidate that
  cannot remain behavior-compatible and proportionately net-negative stops,
  records its residual, and yields to the next slice rather than weakening
  semantics or adding compatibility architecture.

#### Artifact, metadata, and firmware vocabulary

10. DP is a logical artifact containing required Initial Code and an optional
    declared LDC part. TP is a separate logical artifact. Physical placement is
    resolved by IC, map, IC Count, and artifact instance. NT51927/NT51928 share
    only explicitly referenced Initial Code and TP facts through
    `SharedFactRelationship`; NT51928 retains its distinct LDC and complete
    container facts. NT51928 Standard Merge resolves one `0x40000` shared
    Initial-Code/TP variant when LDC is absent and one `0x80000` variant when
    LDC is selected. Before retirement, NT51928 DP Replace resolved those
    variants from accepted Reference length. The surviving Standard capability
    does not duplicate public routes or Support Matrix rows.
11. An artifact or part declares metadata structures once. The common
    inspection plan contains structure references and resolved state only; a
    common inspector and formatter read the accepted immutable snapshot.
12. DPCMI is one Initial Code metadata structure. Standard Merge for the
    NT51919/NT51929/NT51932 perfect family has the sole absolute locator
    `[0x401A,0x401D)`, rooted at the declared CMD1 Page 0 anchor
    `[0x4004,0x401D)` plus `0x16`. AB retains per-bank CMD Page locators
    `[0x401A,0x401D)` and `[0x4401A,0x4401D)`; General has no DPCMI reader.
    DP Version and Jira are derived fields, not alternate locator authorities.
    Compact `[0x66,0x69)` bytes are historical-only and are never a runtime
    fallback or release authority. The owner-certified NT51929
    `certified-metadata-inputs` observations record existing DPCMI facts only;
    they add no profile, route, expected output, parity, or support claim.
13. FirmwareConfig is one all-IC structure. Its General Parameters use one
    declared prefix `[0x000, 0x029)`. IC Count is the unsigned byte
    `u8Chip_Num` at structure-relative offset `0x017`; it is not a TP Flash
    Header field. TP FW, Common FW, PID, observed IC Count,
    X/Y sensor totals, Display and TP resolution, maximum operable fingers,
    report IRQ type, and whether the outermost IC is used as Master are typed
    fields from that structure. Runtime requires exactly one counted NVT
    marker (only the declared end flag counts where a layout declares it, ADR
    0076) and reports the counted marker count when that invariant fails. It also
    applies one shared zero-value policy. When a resolved workflow does not use
    IC Count for topology, ranges, or placement, `Chip_Num = 0` emits warning
    `firmware-config.chip-count-zero` with the operator action
    `Confirm that FWConfig Chip_Num at offset 0x17 is configured correctly`;
    Build remains enabled. When exact IC Count controls the plan—at minimum
    NT51950 AB Code and NT51919/NT51929/NT51932 Dynamic DiffDLM—the same fact
    emits blocking `firmware-config.chip-count-required` and no minimum count
    may be fabricated. UI slot/check-time readiness and CLI use the same typed
    issue; Build hover exposes blockers, while the run Report records warnings
    and runtime failures. System Info remains environment diagnostics and is
    not the owner of firmware-input issues. Later FWConfig
    sections remain out of the initial target model. A map or artifact may
    supply a different locator binding, but it cannot redefine the field table.
    `u8IRQ_Type` retains its raw byte and exposes the known meanings
    `0x00 = ATTN edge falling`, `0x01 = ATTN edge rising`,
    `0x10 = level low`, and `0x11 = level high`; an unknown byte remains
    readable and owner-unknown. `u8BC_EN` has the binary domain `0` or `1`,
    with only `1` selecting the outermost IC as Master; other bytes remain
    readable but invalid. `u8CascadeEn` remains a raw unsigned byte until its
    value meanings are owner-approved.
14. TP Flash Header is a `tp-flash-header` metadata structure with named spans,
    fields, repeated series, semantic groups, and resolved instances.
    Its initial model declares readable field geometry and semantics only:
    it has no field-value admission assertions. CRCs, addresses, sizes, build
    options, `same-code`, and `cascade-info` values are decoded as stored.
    Inspection, formatting, copy, relocation, integrity, processor authority,
    memory projection, and report classification reference it rather than
    restating offsets.
    The four bytes at TP start + `0x24` are the separate read-only TP SVN
    stamp, not a TP Flash Header field. Byte 0 holds only the owner flags
    `0x80` LOCAL_BUILD, `0x40` DIFF_EXIST and `0x20` NO_SVN_RECORD; bytes 1-3
    hold six BCD revision digits. One `tp-svn` definition is declared once and
    every TP code declares its own locator: each Standard TP input, each AB TP
    A/B input, and bank A and bank B of an AB Reference. Undefined flag bits
    (byte 0 `& 0x1F`) and an all-zero stamp are its only anomalies; `0x60`
    with a nonzero revision is a normal Jenkins build. The SVN copy inside
    the byte-code Header copy is modeled separately and read-only as
    `tp-svn-header-copy` at the declared Header copy region + `0x24` of each
    CtrlRAM Replace layout (bank-local in AB images; NT51926 per declared
    firmware-version variant); it is never displayed, compared with the main
    stamp or treated as a diagnostic. FWConfig `u8AutoBuildSvnVer1-4`,
    including their FWConfig Backup copy, are neither read nor shown as TP
    SVN.
15. TP BIN offset, Flash image offset, Header stored address, and TP Backup
    placement delta are distinct typed concepts. Their definitions and allowed
    arithmetic are owned by the canonical firmware-coordinate vocabulary.
16. Repeated CRC/header fields remain present as physical facts and are marked
    Active, Unused, or Unknown for a resolution. Applicability never grants
    write authority; a workflow behavior binding must reference the exact
    field/span/group and declare its execution owner and evidence.
17. `PerfectFamilyRelationship` owns one complete modeled firmware definition and
    forbids member-specific semantic overrides; member identity, evidence, and
    publication remain separate. Every partial relationship uses one
    `SharedFactRelationship` contract with a readable role, typed canonical fact
    references, applicability, reason, and evidence. Roles such as
    `initial-code-shared`, `tp-shared`, or `tp-flash-header-shared` remain
    author-facing vocabulary, not separate runtime classes or schema
    discriminators. Sharing one fact never imports LDC, another part, support,
    publication, processor, topology, or workflow authority.

#### AB and external mutation boundaries

18. Canonical terms are `AB Merge`, `DP AB`, `TP Normal` (`TPA`), `TP Backup`
    (`TPB`), `A Bank`, `B Bank`, and `AB FlashCode`. “A Code” and “B Code” are
    not canonical artifact names.
19. Symmetric NT51929-family AB layout uses one instance-relative bank
    definition instantiated at A and B bases. NT51950/NT51951 use
    topology-resolved seed containers, required anchors, and named TP paste
    mappings without modeling unused internal DP/LDC ordering.
20. TPA remains immutable and is pasted byte-for-byte. TPB relocation uses one
    resolved placement delta for block placement and only the explicitly
    selected stored start-address fields.
21. Current NT51929-family TPB placement delta is `+0x40000`; current NT51950
    AB variants use `+0x40000` for the 512 KiB single-IC variant and `+0x80000`
    for the 1 MiB cascade variant; NT51951 uses `+0x80000`. These accepted facts
    remain subject to the normal firmware evidence and profile promotion gates.
22. Among current AB profiles, POSTBUILD is declared only for NT51950/NT51951
    and is TP-only. A staged A/B transport container does not grant DP mutation
    authority. Host diff verification accepts only the exact declared TPB
    header/address/CRC writes.

#### Authoring state and shared application contracts

23. Application owns the host-independent `AuthoringSessionState` model and
    transition policy, including IC/IC Count selection, slot-definition
    references, mapping drafts, `AuthoringRevision`, compatibility preservation,
    and derived-state invalidation. The desktop Presentation owns exactly four
    metadata-only in-memory instances—Standard Merge, AB Merge, Customized Merge,
    and CtrlRAM Replace—plus page, disclosure,
    hover, file-picker, and localized display state. CLI creates an ephemeral
    instance over the same Application contract; Application does not maintain
    a process-global mutable session store.
24. IC or IC Count changes revise the current mode session, increment an
    authoring revision, preserve only compatible user selections, and
    invalidate derived inspection, preview, validation, and output state.
25. Authoring sessions do not retain complete BIN payloads. The active
    inspection snapshot owns bounded immutable bytes; report history and Hex
    Editor documents have separate lifetimes.
26. An asynchronous result may publish only when its resolution token,
    authoring revision, slot definition identity, and file identity/stamp still
    match. A completed result projected against compiled input authority also
    matches the exact `CompilationFingerprint`; another compilation under the
    same capability cannot retain terminal input health. A typed unreadable
    result instead matches the exact selected path and retains a null
    `FileStamp`; selecting another path makes it stale. Background worker
    generation is a separate cancellation/stale-suppression lifetime and never
    substitutes for authoring revision. The #182 DP pilot's dedicated
    Presentation revision adapter is deleted by #208 when all six desktop
    workflows adopt their canonical `AuthoringSessionState` instances.
27. Repeated file inputs use one typed `AuthoringSlotState`, normalization
    capability, validation projection, formatter, and visual control. The
    Application-owned per-slot result keeps prerequisite/selection readiness
    (`NotApplicable`, `PendingInput`, `Blocked`, or `Ready`) independent from
    selected-artifact inspection health (`Checking`, `Verified`, `Warning`, or
    `Error`). `PendingInput` identifies the exact prerequisite, returns a typed
    `LoadArtifactFirst` action, and sets `CanSelect = false` for an independent
    dependent-slot transition. An atomic headless request may supply both
    prerequisite and dependent artifacts and is evaluated order-independently.
    `Checking` is transient: a current selected artifact reaches `Verified`,
    `Warning`, or `Error`, or its stale result is rejected. `Verified` means
    only that the immutable source satisfies the current compiled input
    contract; it does not claim POSTBUILD, CRC/Header, final output integrity,
    evidence, publication, or support.
    Before a prerequisite permits one unique compilation, readiness binds a
    reviewed dynamic route or deterministic reviewed discovery capability, its
    resolution token and capability fingerprint, the authoring revision, and a
    compiler-owned discovery slot while its compilation fingerprint remains
    absent. The discovery map cannot masquerade as the current compilation.
    If one canonical publication still represents prerequisite-selected map
    variants as separate reviewed exact capabilities, it publishes a typed
    transition proof containing the discovery route/capability and the closed
    allowed exact `RouteId`/`CapabilityFingerprint` member set under that same
    `ResolutionToken`. Only a null-compilation discovery lease may use the
    proof; an exact lease cannot cross members, and token reload, non-member,
    wrong capability, partial batch, or swapped slot identity is stale without
    partial publication. The proof is not another fingerprint and is retired
    when canonical policy publishes those variants as one reviewed dynamic
    capability.
    Unreadable prerequisites and compilation failures publish typed `Blocked`
    readiness with `CorrectSelection`; they do not publish `Checking` or
    terminal inspection health. `Checking` and every terminal inspection state
    require the exact non-null `CompilationFingerprint`.
    The selected-file lifecycle is not stored in the immutable artifact
    definition. An explicit selection group may reference individually optional
    `zero-or-one` slots and own a minimum/maximum selected count across only the
    members applicable to the resolved map. As a historical pre-retirement
    example, NT51928 DP Replace grouped Initial
    Code and LDC with selected count `1..2`; before Reference inspection both
    dependent members are `PendingInput` with selection disabled. A `0x40000`
    Reference enables Initial Code as the sole required member, makes LDC
    `NotApplicable`, and keeps the visible LDC slot annotated `Reference length
    does not include LDC`; a `0x80000` Reference enables both group members.
    Switching Reference variants revises the session and rejects stale/manual
    bindings.
    Canonical public, profile, CLI, report, and UI terminology is `LDC`;
    new contracts do not introduce `LD` aliases.
28. Customized Merge uses one `AuthoringMappingState`, one
    invariant range codec, one Start + Length editor, and one typed draft shared
    by UI, CLI, Saved Rules, validation, memory projection, and compilation.
    File-backed rows expose only two authoring presets over the same operation:
    Source Slice (`sourceStart + targetStart + length`) and From File Start
    (`sourceStart = 0 + targetStart + length`). **Use full file length** only
    materializes the inspected length into the draft; compilation never
    re-derives it.
    Each accepted file uses one content-authoritative `FileStamp` of byte
    length plus SHA-256. Explicit selection/Reload/Rebind updates that identity
    and invalidates derived publications while preserving editable rows.
    Customized Merge Build warns about external path changes and executes accepted
    bytes under the 2026-11-30 clarification above. A materialized full-file length never silently follows
    a changed file.
    One output occupancy ledger rejects every intersection between
    user-authored file mapping target ranges and reports
    both mapping ids plus the exact half-open intersection. A profile-owned
    POSTBUILD stage is outside this authored-overlap ledger and retains its own
    compiled sequence and write-authority audit.
    General admission intersects Application technical ceilings with exact Trusted
    Parent semantic and slot limits. UI/CLI do not own separate
    limits; unreferenced file tails are allowed unless the whole file violates
    the technical ceiling or resolved slot contract.
    Customized Merge owns one positive logical-output capacity and one blank fill
    byte (`0x00..0xFF`, omitted/default `0xFF`) as compilation/Preview identity.
    A reproducible Customized Merge Saved Rule closes over both. Rules for the
    retired Replace experience fail validation. A 2.0 Customized Merge rule whose
    recorded parent no longer matches the installed IC definitions must be
    reviewed and saved again against the current parent. The rule may only
    narrow its authority. Local user-owned rule JSON supports Save-in-place. A
    semantic edit changes the canonical rule hash, returns to Draft, invalidates
    prior approvals/evidence/promotion, and requires a new version to publish.
    Catalog-managed rules are read-only and Edit creates a separate working
    copy. Historical reports retain exact rule id/version/hash/parent identity.
    Legacy inclusive-end JSON translates once at an outer importer. Current UI,
    CLI, Application, and Domain see only half-open Start + Length. V1 Saved
    Rule runtime and workflow-specific DTO/parser adapters are removed only
    after v2 initializer/parent-authority, round-trip, negative, parity, and
    required golden gates pass; every temporary adapter declares callers and
    executable deletion gates.
29. Shared `AuthoringAvailability`, compiler-proved `ExecutionAdmission`,
    `EvidenceStatus`, `PublicationStatus`, `InputReadiness`, and refreshable
    `RuntimeDependencyReadiness` are independent results. Build requires
    `Available` authoring, admitted execution, ready inputs, and ready runtime
    dependencies. Evidence/publication remain certification/release facts.
30. Runtime processor discovery is refreshable and cannot permanently cache a
    missing or invalid tool for the process lifetime. Preview may emit a
    blocked report without invoking mutation when a required dependency is
    unavailable. Check-time Preview/Build availability itself never creates a
    Run Report. A genuinely absent required input (`PendingInput`) blocks
    Preview; a supplied but invalid input (`Blocked`) remains diagnostically
    previewable while Build stays unavailable.
31. Structural artifact admission remains blocking when a selected file is
    unreadable, cannot cover a required read, would create an out-of-bounds
    operation, or is a complete-container input whose length matches no
    declared variant. Initial Code, DP, TP, LDC, TPA, and TPB section slots use
    address-bearing source-view coverage rather than an exact outer-size gate;
    compatible same-IC FlashCode may provide those views. Replace Reference
    and complete DP AB seeds remain exact. Built-in source-byte-zero to nonzero
    target projection is reserved for compact CtrlRAM payloads; TPB instead
    uses its TP-native source window plus a resolved bank placement delta.
    A profile may separately
    attach a warning-only `non-uniform-region` plausibility rule to one
    canonical Initial Code, DP, TP, or LDC source view. A view with only one
    distinct byte emits the same typed warning through Application, UI, CLI,
    Preview, and Build Report but does not alter map resolution, selection,
    execution admission, or output bytes. The rule is explicit per profile and
    is never inferred globally from artifact class, filename, or hash.
    Standard Merge, AB Merge, and CtrlRAM Replace publish this
    terminal inspection health through the same Application result and reuse
    the compiler-owned input contract. Existing AB valid/warning/blocking
    behavior is migrated rather than copied. CtrlRAM's concrete binding length
    plus `truncate-ctrlram` normalization provides declared-prefix behavior: a
    short binding blocks and accepted ignored trailing bytes warn; that source
    health remains separate from POSTBUILD/runtime dependency readiness.
    Presentation and CLI consume the typed result and never derive a
    Base-first, TP-first, IC, map, topology, length, or validation rule.

Runtime readiness is valid only for the exact tuple `(RouteId,
CapabilityFingerprint, CompilationFingerprint, ResolutionToken, AuthoringRevision,
RuntimeDependencyGeneration)`. Every refresh receives the current
environment-owned generation explicitly; there is no implicit/default
generation and no revision-zero compatibility overload in the canonical
contract. Ordinary Preview/Build attempts acquire the current coherent
generation; they do not create a replacement generation and therefore do not
invalidate one another. The explicit runtime-dependency refresh command
publishes a new generation. A probe
that finishes for an older generation is stale and cannot enable or execute
Preview/Build. The processor executor and readiness provider used by one
attempt come from the same generation-coherent environment lease; the executor
continues to perform its normal manifest/hash checks at mutation time.

CtrlRAM authoring and execution resolve the exact dynamic canonical capability
before readiness is evaluated. Processor/tool references come only from that
capability's `CompiledComposition`, and the same publication token, capability
fingerprint, compilation fingerprint, and authoring revision reach Preview and
Build. The former `AuthoringRevision(0)` compiled-route bridge is deleted and
must not be restored as a second admission or dependency catalog.

CtrlRAM Base inspection automatically distinguishes Standard TP Code, Standard
FlashCode and the existing trusted NT51929 AB FlashCode through the Application
artifact-classification owner. Classification uses one immutable capture and
the current canonical publication. Exact maps and declared bank ranges constrain
inspection; capacity, filenames, marker counts or successful compilation alone
do not identify the format. A recognized AB structure with invalid bank metadata
or header/address relationships is terminal and must not fall back to Standard.
A recognized format without an available exact Replace route remains unsupported.
Presentation consumes the typed result and offers no manual Standard/AB override.

#### Shared presentation

31. File slots, information cards, range input, buttons, issue summaries,
    palettes, and status icon behavior are shared Presentation capabilities.
    Workflows declare semantic differences rather than copying layout,
    padding, margin, alignment, localization, or accessibility behavior.
32. `MainWindowViewModel` remains only as a shallow shell for top-level
    navigation, current-page selection, global language/theme, and composition
    and lifetime of focused child ViewModels. Merge, Replace, Report, History,
    Settings, Build Result, and workflow-session presentation move behind
    focused children. The shell does not own IC/IC Count rules, slot
    compatibility, firmware metadata, mappings, processor readiness, report
    parsing, or Build policy. Splitting more partial files without moving these
    responsibilities is not a completed refactor, and a generic replacement
    god ViewModel is forbidden.
33. Compact fact grids use stacked, left-aligned label/value cells in one to
    three responsive columns. Producers declare primary/detail presentation
    priority from typed observations and slot role, independent of list order
    or translated labels. TP/Base primary facts are available TP bank versions,
    PID, Common FW, Event Buffer Format and TP SVN (`TP SVN (A)`/`TP SVN (B)`
    for an AB Reference); DP slots prioritize DP Version and Jira. TP SVN shows
    only its raw four bytes followed by a 12 px value icon: an outline
    information circle whose tooltip lists `Flags:` and `Revision:`, or the
    shared warning triangle whose tooltip first states the anomaly; the fact
    keeps ordinary styling. IC Count and Base DP metadata use quiet Details
    disclosure. Warning, pending and error facts remain visible. File
    identity precedes facts;
    right-centered picker actions do not move when Details expands. The
    owner-approved 2026-09-22 v7 layout supersedes the four-primary-fact limit.
    Flash Reference facts come from its read-only inspection. AB facts identify
    both declared banks independently of replacement selection; observing a bank
    does not select it for writing. Equal typed PID/Common/count facts may share
    an A/B label; differing facts keep separate bank labels. Missing, unreadable
    and undeclared facts remain distinguishable and are never synthesized from
    the other bank or selected mode. Undeclared fields use Details disclosure.
34. Empty slots show the requirement. Selected slots replace requirement
    badges with one semantic state icon/surface. Hover, keyboard focus, and
    assistive technology expose the same localized reason and next action.
35. Report issues retain stable codes and technical evidence but lead with a
    localized one-line outcome, impact, and action.
    The shell Message Center presents Run Reports/History and System
    Information/Diagnostics as separate sections. Run Reports remain immutable
    execution audit snapshots and retain their existing report JSON/history
    authority. System information is a refreshable Application-owned status
    snapshot for catalog/trust, application version, runtime dependencies, and
    current typed diagnostics; it is never inserted into run report JSON or
    report history. Normal system facts do not create notification badges.
    Blocking system diagnostics badge the Message Center and may also produce a
    concise global blocker that links to the exact diagnostic. System status is
    re-probed at process start and owns one contract-bounded in-memory activity
    list for the current session. Diagnostic activation/resolution and
    privacy-filtered user operations such as page, workflow context, input slot,
    Preview, and Build actions share that sole owner. The default view shows
    important events; Debug activity appears only after explicit operator
    expansion. Resolved issues stop contributing to the active badge but may
    remain in that bounded list. Raw paths, filenames, user identifiers, and
    multiline values are forbidden activity fields. System events are not
    persisted automatically. An explicit
    `Export Diagnostics` action may write a versioned, privacy-filtered
    diagnostic JSON for support; it is not a Build Report.
36. Every page derives Preview and Build availability from one typed action
    readiness projection. Before execution, disabled Build uses an exclamation
    on a hoverable/focusable outer affordance; the existing restrained animation
    reveals the highest-priority current check-time blocker plus `+N`. The same
    reason is available to keyboard and assistive technology, while
    reduced-motion keeps it static. This hint is not a report. Only an actual
    Preview or Build run creates a report containing that run's issues.
37. One pure Memory Layout projector emits typed ranges, roles, dispositions,
    pending prerequisites, and diagnostics. One responsive renderer owns
    geometry, theme colors, patterns, icons, focus, selection, and text.
38. `MemoryContentRole` selects primary fill. Workflow intent, endpoint/bank
    identity, diagnostics, observed change, selection, and focus use orthogonal
    effects. Profiles and Application results never carry HEX colors or pixel
    widths.
    Customized Merge renders blank output as a low-emphasis neutral fine-dot
    surface with the exact blank byte in its summary; it never calls blank
    bytes `Kept`. Selected mappings are `WillWrite`. Mapping conflicts mark only the exact
    intersection with Error state and name both mapping ids. A compact legend
    appears only when multiple non-obvious states lack an adjacent self-labeling
    list; segment/supporting hover and focus cards remain the primary
    explanation.
39. CRC, Header, and Header Copy do not receive primary Memory Layout roles.
    They remain trace/safety facts and appear visually only through a report
    issue when necessary.
40. Memory Layout renders DiffDLM as one segment. For
    `PreserveActiveDiffNf`, its compact hover/focus card says that the selected
    DiffDLM is replaced except for `N` kept active Diff NF segments. A quiet
    details affordance may open a lateral side panel listing each kept IC,
    zero-based block index, artifact-relative range, resolved Flash range, and
    `Kept from Reference` state. Pointer hover, keyboard focus, click-to-pin,
    screen-reader description, `Esc`, reduced motion, and edge-aware left/right
    placement expose equivalent information without a large expansion arrow.
    `FullArtifactReplace` shows `Entire DiffDLM` and has no kept-segment panel.
41. One Presentation-owned read-only Hex Viewport accepts a bounded immutable
    snapshot and emits source-neutral interaction intents. Hex Editor composes
    edit/history/search/save adapters around it; Report Diff and BIN Inspector
    remain read-only adapters. Report Diff selects only declared changed ranges,
    renders complete persisted before/output replay bytes plus two aligned
    context rows on each side, and permits scrolling only inside that selected
    semantic range. Its compact Changed-ranges accordion shows Why and Result;
    byte comparison belongs only to the viewport. Historical replay never
    rereads source paths, and a legacy report without complete replay bytes
    reports the preview unavailable. Replay context planes and their changed
    slices remain bound to persisted SHA-256 evidence. BIN Inspector accepts
    one resolution/revision/hash-bound Application snapshot of resolved
    metadata instances and immutable bytes, formats facts through the common
    Application formatter, and never infers IC/map/topology/slot context from
    bytes.
42. Hex extraction is not a redesign. It must preserve the current custom-drawn
    16-byte-row appearance, features, accessibility, and equal-or-better
    measured performance.
43. Output naming compiles from one canonical rule and resolves tokens from the
    same accepted inspection snapshot as execution. The normal skeleton is
    `{IC}_{OutputType}_{VersionInfo}_{Date}.bin`; output-specific version
    formatting and missing-token behavior are explicit.
44. Output folder selection, explicit override, protected-path comparison, and
    atomic commit remain host/infrastructure responsibilities separate from
    firmware naming semantics.

#### Promotion and planning workflow

Before an implementation goal or ticket rewrite is approved, unresolved
architecture and terminology are closed through skill `nfc-grill-with-docs`.
Its hybrid interview asks firmware, R3 and architecture decisions one at a time;
related or low-risk decisions may share a round of at most four questions,
each with a recommendation. It writes every accepted result immediately to its
canonical specification/architecture owner through the current
`nfc-architecture-change` and `nfc-to-spec` authorities. The former standalone
`domain-modeling` workflow is not restored; its terminology consistency,
concrete IC/IC Count stress cases, and canonical-document ownership rules are
part of `nfc-grill-with-docs`. Ticket bodies and dependency edges are synchronized
after the grill closes so issues do not become a competing draft specification.

44. Product intent, user-visible terminology, workflow requirements, and global
    validation policy are recorded in this canonical specification.
45. A durable cross-cutting decision that changes layers, public boundaries,
    ownership, dependency direction, or a difficult-to-reverse trade-off is
    promoted to an independently reviewed ADR.
46. A serializable request, report, profile, family, bundle, saved-rule, worker,
    or external-tool shape is promoted as matching contract prose, schema,
    examples, compatibility rules, and contract tests in one slice.
47. IC ranges, topology/count applicability, metadata locators, integrity
    behavior, processor read/write authority, and support state are promoted
    only through trusted profiles/bundles with provenance, independent evidence,
    and the required firmware-owner gate.
48. UI semantics are promoted as typed Application outcomes plus localized,
    accessible Presentation behavior and focused UI/smoke evidence; UI code
    never becomes firmware authority.
49. After owner approval of this spec, ticket planning creates a tracer-bullet
    dependency graph. Each ticket names its risk, authority, affected routes,
    acceptance behavior, narrow tests, final gate, reviewers, evidence gaps,
    and `Blocked by` dependencies.
50. Version allocation happens only after the ticket graph is approved. The
    owner selects a bounded dependency-ready frontier for the next release;
    subsequent releases repeat the same selection rather than receiving
    speculative buckets in advance.

### 15.5 Testing Decisions

1. Tests assert externally observable behavior at the highest stable seam
   available. New seams are introduced only when an existing seam cannot
   characterize or protect the migration.
2. Before the first production ownership move, generate `SupportMatrix` as a
   projection of `CanonicalCapabilityCatalog`. During migration its denominator
   is the union of current executable registries, UI-selectable catalogs, and
   publication/support catalogs; every divergence must be explicitly
   classified. Each route reports authoring availability, execution admission,
   publication/support status, and one evidence classification:
   `DirectGolden`, `ApprovedAlias`, `SyntheticOracle`, `ContractOnly`, or
   `Missing`. UI-selectable but non-executable routes fail the gate.
   Executable but authoring-unavailable routes remain explicit rows with
   authoring-policy provenance and an independent publication classification
   rather than being silently omitted.
   An authoring/publication/evidence decision whose expected fingerprint does
   not match the current route is stale. Stale authoring cannot expose Build,
   and stale publication/evidence cannot satisfy their gates.
   `Supported` plus a valid `EvidenceStatus.Missing` row is a critical
   certification inconsistency: it blocks CI/release/support promotion but does
   not alter the independent Build expression.
3. A migration slice keeps the executable route denominator stable and cannot
   downgrade an evidence classification.
4. The workflow-regression matrix also reports whether each route still
   compiles through legacy, current trusted-bundle, or both paths. The final
   convergence gate requires zero executable routes whose only or alternate
   NFC profile/compiler authority is legacy; approved external processors are
   classified separately.
5. Record actual .NET and Python line/branch coverage baselines before applying
   a non-decreasing changed-module ratchet. Test-method count and corpus size
   are inventory data, not coverage percentages. CI then prevents overall
   regression and applies `85%` line / `80%` branch as the minimum target for
   new or substantially changed Domain/Application code. The global Beta/1.0
   targets become fail-under gates only after the collector, baseline,
   exclusions, and performance are reviewed.
6. Standard Merge and AB byte behavior use approved full-output golden vectors
   where available. Fact-scoped aliases remain explicit and cannot be presented
   as direct product evidence.
7. Surviving mapping-family migrations require at least one changed-input
   oracle that would fail for a no-op executor; self-replacement alone is
   insufficient.
8. CtrlRAM Replace processor migrations require command
   closure, declared read/write authority, host staging-diff tests, and direct
   or independently differential byte evidence before deleting the old R3
   owner.
9. Domain tests cover half-open ranges, typed coordinate arithmetic,
   applicability, alias resolution, immutable snapshots, fingerprints, and
   fail-closed unknown states.
10. Application tests cover session restoration, IC/count changes, stale-result
    rejection, per-child `NotApplicable`/`PendingInput`/`Blocked`/`Ready`
    outcomes, file reinspection, mapping round trips,
    naming tokens, Preview/Build parity, report summaries, catalog cold-start
    diagnostics, last-known-good refresh behavior, and the separation between
    refreshable system status and immutable run reports.
11. Contract slices update prose, schema, examples, compatibility behavior, and
    materialization tests together.
12. Architecture tests protect dependency direction, one executor, canonical
    definition ownership, UI/CLI convergence, absence of UI-owned firmware
    logic, a shallow `MainWindowViewModel` shell boundary, and deletion of a
    superseded owner after migration. Each UI migration slice proves that the
    moved responsibility is absent from the shell and covered through the
    focused child/state seam; a lower line count alone is not evidence.
    Internal C# source/API baselines are not compatibility gates unless a
    separate accepted contract explicitly promotes them.
13. Presentation tests cover slot states, keyboard/focus/assistive descriptions,
    information-card responsiveness, semantic theme roles, high contrast,
    reduced motion, representative Memory Layout states, and the shared action
    readiness affordance. They prove a disabled Build exposes the same blocker
    through hover, focus, and accessibility; the affordance does not create a
    report; and Preview/Build reports contain only issues from the actual run.
    Message Center tests prove Run Reports and System Information use separate
    models/lifecycles, normal system facts do not create badge noise, a fatal
    cold-start diagnostic remains readable and focusable, and the same blocker
    is reachable from the global hint and disabled Build affordance. They also
    prove session-event bounds, default-important/explicit-Debug disclosure,
    privacy-safe user-action capture, resolved-badge clearing, restart re-probe,
    privacy-filtered diagnostic export, and absence of automatic persistence
    into Report History.
14. Hex Viewport extraction requires visual/interaction parity and measured
    scrolling, selection, search, edit, diff, allocation, and bounded-snapshot
    performance against the current editor baseline.
15. Verification performance work measures local Windows, PR CI, package
    preview, and release-candidate lane timings. It does not claim a multiple
    speedup without evidence.
16. The canonical verifier remains the only repository verification entry
    point. Full verification may run bounded independent lanes concurrently,
    must retain deterministic isolated logs and one aggregate verdict, and
    provides a serial fallback for low-memory diagnosis.
17. Every slice runs formatting and its narrowest meaningful tests first,
    applies Polytail, receives the required independent review, and then runs
    the canonical final gate appropriate to its risk.
18. R2 slices require architecture/contract review. R3 slices additionally
    require firmware-owner review and byte-level evidence before merge or
    support promotion.
19. Release completion still requires protected CI, package verification,
    clean-Windows smoke, provenance/SBOM checks, and explicit release-owner
    approval. Refactoring never weakens these gates.
20. Every characterized behavior receives exactly one disposition before a
    migration parity claim: `RequiredInvariant`, `KnownDefect`,
    `EvidenceRequired`, or `ApprovedChange`. Only `RequiredInvariant` is a pure
    parity blocker. `KnownDefect` is protected by a regression test for the
    corrected result and is fixed in an explicit slice; it is not copied into a
    replacement owner. `EvidenceRequired` remains fail-closed and cannot
    authorize a firmware change. `ApprovedChange` records the accepted old/new
    behavior and tests the new contract.
21. The non-UI/test production-code measurement, frozen baseline, exact
    descending ratchets, and anti-gaming constraints are owned by
    [`ADR 0021`](docs/adr/0021-code-size-ratchet-and-convergence.md).
    Ticket #171 must make that exact measurement executable through the existing
    canonical verifier. Every migration slice records its production delta and
    deletes superseded ownership when its caller/evidence gate permits. After
    Workbench/parallel-catalog deletion and legacy-runtime retirement, a
    dedicated Canonical Core Convergence phase owns remaining simplification
    through four independently reviewable slices: Domain + Profiles,
    Application, Bootstrap + CLI, and Infrastructure + Contracts + CRC worker.
    Each slice declares a line-addressed caller/deletion ledger, tests,
    disposition for every retained candidate, and exact measured delta; shared
    registries/schemas have one writer, and no slice mixes in new product
    functionality or UI layout work. A Core PR must lower every affected
    ratchet and the runtime total in the same commit, so cross-slice relocation
    cannot pass. The four slices must sum exactly to runtime total; an
    unallocated runtime source root fails rather than creating a fifth
    ownership bucket.
    Owner amendment on 2026-08-13 grants PL-02 (#374) one non-transferable
    accounting rebaseline because it deletes Presentation-owned filesystem I/O,
    which the four-slice runtime metric excludes, and moves that responsibility
    to the counted Application port and Infrastructure adapter. The exact
    candidate lowers full production from 97,306 to 97,303 lines while runtime
    changes from 67,186 to 67,371: Application 29,383 to 29,404, Bootstrap plus
    CLI plus Desktop 3,255 to 3,267, and Infrastructure plus Contracts plus CRC
    worker 13,929 to 14,081. The displaced Presentation owner is deleted in the
    same PR. These exact values become the new descending ratchets; they create
    no reusable growth budget and do not authorize another excluded-to-counted
    relocation. Golden, coverage, firmware, report-wire, architecture, and
    full-production-net-negative gates remain unchanged.
    Owner amendment on 2026-08-13 grants PL-04 (#376) one further
    non-transferable accounting exception for truthful startup-report byte
    progress. The prior bounded local-file port exposed no progress contract;
    PL-04 adds a typed observer with stable admitted totals and distinct observer
    failure handling. Preserving the complete lifecycle implementation and the
    non-obvious Decision 31 contract documentation changes full production from
    97,297 to 97,426,
    while runtime changes from 67,371 to 67,404: Application 29,404 to 29,410
    and Infrastructure plus Contracts plus CRC worker 14,081 to 14,108;
    Domain plus Profiles remains 20,619 and Bootstrap plus CLI plus Desktop
    remains 3,267. These exact values immediately become descending ratchets.
    The +129 full-production and +33 runtime deltas are the complete, named
    PL-04 exception. They create no reusable allowance, authorize no cross-slice
    relocation, and preserve firmware, report-wire, Golden, coverage, and all
    later descending-ratchet gates.
    Owner amendment on 2026-08-13 grants PL-05 (#377) one named,
    non-transferable accounting exception. The original 170/145 planning
    envelope omitted the bounded filesystem traversal, stable-handle and hash
    validation, typed request/publication generations, last-known-good state,
    generation-zero blocked readiness, and the shared startup/refresh/CLI
    adoption required to replace the synchronous Bootstrap factory safely.
    The exact implementation removes 250 and adds 984 physical nonblank
    production lines: full production changes from 97,426 to 98,160 and
    runtime from 67,404 to 68,018. The runtime slices become Domain plus
    Profiles 20,619, Application 29,585, Bootstrap plus CLI plus Desktop 3,074,
    and Infrastructure plus Contracts plus CRC worker 14,740. These exact
    values immediately become descending ratchets. The +734 full-production
    and +614 runtime deltas are usable by PL-05 only; they authorize no later
    growth, no cross-slice relocation, and no firmware, processor-protocol,
    Golden, report-wire, coverage, or release-gate weakening.
    A separate owner-requested Message Center readability amendment on
    2026-08-13 changes only Presentation XAML. Four aligned two-column fact
    cards replace the mixed three-column System Information grid, and Current
    Report and Report History become two equal action cards. The exact 67 added
    and 38 removed physical nonblank lines change full production from 98,160
    to 98,189 while runtime and every counted slice remain unchanged. This
    visual-only +29 is not reusable and changes no report, diagnostics,
    firmware, profile, schema, processor, Golden, or persistence contract.
    Owner-approved implementation decision on 2026-08-18 grants the Settings,
    input-card, button, and memory-visualization readability closure one named,
    non-transferable accounting amendment. The exact implementation removes
    673 and adds 2,103 physical nonblank production lines, net +1,430: full
    production changes from 98,133 to 99,563, while runtime changes from 67,981
    to 68,109 through typed canonical CtrlRAM family roles and Application memory
    projection facts. Application becomes 29,668;
    Domain plus Profiles becomes 20,634,
    Bootstrap plus CLI plus Desktop remains 3,074, and Infrastructure plus
    Contracts plus CRC worker remains 14,733. The Presentation growth owns
    aligned memory columns, one-item-per-source range grouping, truthful protected-region/source projection,
    complete English/Traditional Chinese plan and slot text, responsive input
    cards, and project-owned button/focus visuals. These exact values become
    descending ratchets immediately. The amendment creates no reusable budget,
    changes no profile, range, firmware byte, operation, support, Golden,
    report-wire, processor, or release contract, and cannot fund later work.
    Owner-approved implementation on 2026-08-19 applies the accepted Memory
    Layout redesign mockup to the shared Presentation renderer. After the
    shared-spacing correction lowered the full-production ratchet to 99,562,
    the direct available-width proportional panel, flat selected CtrlRAM rows,
    quiet Base firmware/readiness rows, and correlated pointer/keyboard
    emphasis change full production to 99,804 nonblank lines. Runtime remains
    68,109, and all four counted runtime slices remain unchanged. This exact
    visual-only +242 amendment is non-transferable and creates no reusable
    allowance. It changes no Application memory projection, profile, range,
    firmware byte, operation, processor, support, Golden, report-wire, or
    release authority.
    Owner-approved implementation on 2026-08-19 also isolates selected-file
    inspection by one captured `(Merge | Replace, mode)` owner. Removing the
    mixed-page refresh path and adding fail-closed admission, owner-specific
    lifecycle invalidation, and stale-callback publication guards changes full
    production from 99,804 to 99,892 nonblank lines. Runtime remains 68,109,
    and all four counted runtime slices remain unchanged. This exact +88
    Presentation-only architecture amendment is non-transferable and creates
    no reusable allowance. It changes no Application inspection authority,
    profile, range, firmware byte, operation, output naming, processor,
    support, Golden, report-wire, or release contract.
    Owner-approved continuation on 2026-08-20 closes the remaining strict
    page-owned device/downstream binding slices, the typed `Waiting for TP BIN`
    prerequisite projection, the approved shared four-column slot-facts grid,
    and the v0.9.15-compatible typed Standard Merge output-name contract. From
    the preceding 99,892 / 68,109 checkpoint, the exact result is 100,157 full
    production and 68,174 runtime nonblank lines: Domain plus Profiles lowers
    from 20,634 to 20,632; Application changes from 29,668 to 29,672;
    Bootstrap plus CLI plus Desktop changes from 3,074 to 3,105; and
    Infrastructure plus Contracts plus CRC worker changes from 14,733 to
    14,765. The remaining +200 full-production lines are Presentation. This
    exact, named amendment is non-transferable and creates no reusable budget.
    It authorizes only the recorded page-isolation, pending-reason, slot-layout,
    trusted profile/family reference, capability-publication, and output-naming
    parity work. It changes no firmware range, operation order, output byte,
    CRC/header behavior, processor, support claim, Golden expected bytes,
    report-wire schema, or release contract. These exact values immediately
    resume descending-only enforcement.
    Owner-approved remaining-TODO closure on 2026-08-20 grants the Settings
    modal, shared Build Settings, exact atomic output bundle, selected AB
    additional delivery, DP Replace naming-safe frontier, and Memory Layout
    interaction lifecycle one named, non-transferable accounting amendment.
    From the preceding 100,157 / 68,174 checkpoint, the exact frozen source is
    102,977 full-production and 70,057 runtime nonblank lines. Domain plus
    Profiles remains 20,632; Application becomes 30,691; Bootstrap plus CLI
    plus Desktop becomes 3,378; and Infrastructure plus Contracts plus CRC
    worker becomes 15,356. The remaining 937-line delta is Presentation.
    These values immediately become descending ratchets and create no reusable
    allowance. The amendment is limited to typed accepted-session admission,
    host delivery/receipt/report provenance, mode-aware pre-Build UI,
    localization/accessibility, and their fail-closed regressions. It changes
    no firmware range, operation order, output byte, CRC/header behavior,
    processor protocol, support claim, or Golden expected bytes; the six safe
    DP Replace profiles change only their already-approved typed output-name
    publication, while the recorded R3-gated profiles remain static.
    Owner-approved current-session System Activity on 2026-08-22 replaces the
    former bounded diagnostic-transition list with one Application-owned,
    privacy-filtered activity list and implements the accepted 1,536 by 864
    Message Center reference in both themes. Relative to its exact preceding
    checkpoint, full production changes from 109,213 to 109,849 and runtime
    from 74,937 to 75,135: Domain plus Profiles remains 20,632; Application
    changes from 33,225 to 33,423; Bootstrap plus CLI plus Desktop remains
    3,503; Infrastructure plus Contracts plus CRC worker remains 17,577; and
    the remaining +438 is Presentation. The exact allowances become 6,952
    full, 5,078 runtime, and 2,732 Application above the frozen base. This
    amendment is non-transferable, creates no second history/persistence/report
    owner, and does not close or fund the subsequent whole-repository
    single-implementation, layering, unused-module, or code-size audit.
    Owner amendment on 2026-08-08 supersedes the earlier 44,000 total and
    18,000/12,000/7,500/5,500 slice completion caps. The dated numbers remain
    planning history after the merged #230 checkpoint at `ad672900` showed that
    no compatible, evidence-backed deletion ledger could close the remaining
    numeric gap. Every mutually compatible, evidence-backed, in-scope candidate
    with a proportionate implementation, verification, and evidence cost and a
    net-negative result is completed. A safe candidate is not skipped solely
    because its individual reduction is small. An unimplemented de minimis
    candidate must show that its total implementation, verification, and
    evidence cost is disproportionate to its maintenance benefit. Every other
    retained candidate is explicitly classified as a durable contract, another
    ticket's authority, or evidence/R3 blocked; a cross-scope disposition names
    its owning layer and existing issue when one exists. A slice completes only
    when no unclassified or still-eligible candidate remains and its full
    behavioral, golden, architecture, and measurement evidence passes.
    Owner amendment on 2026-08-06 permits a bounded Application caller
    migration before #230 closes only as a #230-owned same-PR exception when
    that caller is the last blocker to deleting a named Domain + Profiles
    compatibility surface. The caller migration and zero-caller deletion land
    in the same PR; no measured slice may grow, and both the deleted-owner
    ratchet and runtime total must fall. This exception is not independent #231
    execution; broad #231 implementation begins only after #230 closes and the
    owner separately approves its intake. The exception adds no Application
    semantic mirror, UI or Bootstrap behavior, cap reallocation, or
    migration-only PR that keeps the superseded surface alive.
    #197 verifies completed slice ledgers, latest exact ratchets, slice-sum
    integrity, and all existing integration/release gates. It does not activate
    a separate numeric final-target mode.
    Merged PR #278 commit `4dddf1a2822ee74a343d2b20a565115d745313ae`
    is the 72,750-line post-headless pre-Core baseline. Before #229 freezes
    Core-entry ratchets, cumulative positive counted growth is capped at 2,000
    lines, negative deltas do not refill that allowance, and the metric may not
    exceed 74,750. Ticket #214 may consume at most 1,300 counted net lines.
    Presentation exclusion cannot be used to hide runtime ownership, and this
    temporary envelope does not increase the final gate or integration reserve.
    Owner decision on 2026-08-04 grants #208 one non-transferable exception:
    its reviewed tree may raise the pre-Core high-water mark exactly to 75,481
    counted runtime lines. This consumes no reusable allowance, does not refill
    after deletion, and does not authorize any other pre-Core growth. #254 is
    the immediate next implementation ticket and records the superseded
    General/Saved Rule reduction. Those dated limits remain measurement history;
    the 2026-08-08 amendment supersedes them as completion gates.
    Every Canonical Core Convergence PR must reduce both its slice and total
    metric and may not create temporary deletion debt. An earlier R3
    firmware/route migration may temporarily grow only when a golden,
    firmware-owner evidence gate, or unmigrated caller prevents safe deletion;
    its existing issue/PR must name the old symbols, callers, added lines,
    blocker, deletion ticket, and latest deletion milestone. Unclosed debt
    blocks #194, #195, or #196 as applicable; no separate runtime debt model or
    unowned TODO is permitted.
22. One firmware fact has at most three firmware-semantic forms: a
    Contracts-owned serialized DTO, one Domain-owned canonical immutable
    definition, and a resolved/compiled reference containing only definition
    identity, selected applicability, resolved/per-run state, and execution
    identity. Profiles may use private ephemeral normalization/validation
    state, but it cannot expose or persist a second semantic model.
    Bootstrap/Workbench, Application, Presentation, and CLI may carry ids,
    typed readiness/status, decoded or formatted values, and issues; they may
    not mirror fields, ranges, locators, formatters, operations, processors, or
    integrity facts. Accidental public implementation classes are not a
    compatibility contract and receive no shim after repository callers move.
23. Convergence tests preserve golden bytes/hashes, exact mutation ranges,
    operation traces, public CLI/UI behavior, typed issue codes, failure
    conditions, coverage ratchets, and required R3 evidence. Tests bound only
    to legacy filenames, implementation types, partial-file counts, source
    strings, or source positions are deleted after equivalent behavioral and
    architecture coverage exists. Old/new differential tests are temporary
    migration evidence with a deletion milestone; they cannot retain the old
    production runtime after zero authority/callers. Their durable assertions
    become fixed golden, approved synthetic-oracle, or contract-sentinel
    evidence. Tests remain outside the production-line metric, but duplicate
    equivalent test trees do not remain indefinitely and no evidence or
    coverage gate is weakened.
24. Content identity uses one versioned deterministic fingerprint chain:
    trusted document exact-byte hash, canonical definition hash,
    `CapabilityFingerprint`, `CompilationFingerprint`, then run/Preview
    identity. Trust admission verifies the separately pinned SHA-256 of the
    exact raw document bytes before deserialization; no line-ending, whitespace,
    encoding, or property-order normalization may satisfy that trust check.
    From canonical definition hashing upward, one language-neutral canonical
    encoding applies. Each level references the lower-level hash and adds only
    its own state; it never reserializes the same fields, ranges, locators,
    operations, processors, or integrity facts. Reflection,
    runtime/dictionary order, C# type names, storage paths, and JSON paths
    cannot influence semantic identities, and IC/family/workflow-specific hash
    builders are forbidden. `RouteId`, `ResolutionToken`, `AuthoringRevision`,
    and `FileStamp` retain their separate accepted meanings outside the
    firmware-semantic fingerprint chain. `FileStamp` captures one selected
    external file's accepted byte length and SHA-256; path and filesystem
    timestamp are non-authoritative hints. It is not a canonical-definition
    hash or `CapabilityFingerprint`. A semantic
    fingerprint-format change bumps its version, makes pinned policy stale, and
    requires reviewed repinning plus cross-language vectors.
25. Every runtime invariant has one validating owner. Schema/Contracts intake
    owns serialized shape, required fields, primitive types, closed
    discriminators, and local bounds. Domain canonical construction owns
    firmware-semantic ranges, overlap, reference kinds, cycles, applicability,
    family/topology rules, and definition completeness. Resolution/compiler
    owns only unique selection and lowering against an already valid
    definition. Application owns current inputs, authoring revision, readiness,
    stale-result identity, and runtime dependencies. The processor host owns
    staging, actual before/after mutation, declared write authority, and tool
    identity. Downstream layers consume typed validated results rather than
    duplicate rules, messages, or issue codes. Boundary assertions/tests remain
    valid, and the engine/host still enforce their local memory-safety and
    execution preconditions. Those checks reject invalid state without becoming
    alternate firmware-fact, policy, or diagnostic owners. An unvalidated DTO
    cannot bypass canonical construction.
26. Application exposes capability-centered use cases only: capability
    resolution/query, shared authoring-session transition, selected-artifact
    inspection, Preview/Build, typed report retrieval, and runtime-dependency
    refresh. Standard/AB/Customized Merge and CtrlRAM Replace vary by
    canonical definitions, authoring/slot policy, typed child drafts, and
    compiled operations; they do not retain separate service/request/result
    hierarchies. General mapping and CtrlRAM selections may be typed child state
    but cannot create a second readiness/execution/report pipeline. UI and CLI
    consume these same contracts, and Bootstrap retains wiring only.
27. External processors use one shared staged execution host and one adapter
    per reviewed executable protocol family, never per IC, family, workflow,
    topology, or stage. Canonical processor-plan data owns processor/protocol
    identity, tokenized command reference, staging bindings, declared
    read/write ranges, and tool version/hash. The compiled plan carries a typed
    stage; Infrastructure owns manifest resolution, timeout/cancellation,
    process cleanup, before/after diff, and mutation enforcement. An IC using an
    existing protocol changes no production C#. A new executable protocol
    requires one R2/R3-reviewed adapter and cannot be an IC runner or plugin.
28. Caches are optional bounded performance adapters and cannot affect
    resolution, Build bytes, readiness, diagnostics, evidence, publication, or
    support. The admitted categories are immutable trusted-catalog snapshot,
    artifact-inspection cache, bounded Hex viewport/page cache, and
    runtime-dependency snapshot. Keys use complete applicable definition/hash,
    `CapabilityFingerprint`, `FileStamp`, selection/topology identity, and
    environment generation; IC/mode/filename alone is invalid. `FileStamp` is
    the accepted complete-file byte length plus SHA-256; path, display name,
    existence, and last-write time cannot define it. Authoring state
    stores selected-file identity/revision rather than full BIN/cache ownership,
    and UI/workflows cannot create parallel caches. Every cache has explicit
    capacity/lifetime, invalidation owner, and stale-publication tests; clearing
    all caches recomputes through the same canonical path without fallback.
29. GitHub issue/PR state is the sole live execution-status authority.
    Repository dependency documents retain stable approved outcomes, edges,
    waves, and topological depth but not `done`, open/closed, or current
    frontier snapshots. Status reports query GitHub in UTF-8 and are not
    committed; offline build/verification never requires GitHub. Because
    feature PRs merge to a non-default integration branch, the merge checklist
    explicitly updates/closes the issue and records the PR rather than relying
    on `Closes #N`.
30. The Core Convergence entry change, after Workbench/parallel-catalog and
    legacy runtime deletion, freezes the measured baseline for all four slices
    and enables exact descending slice ratchets through `scripts/verify.py`.
    Every Core PR lowers each affected slice ratchet and the total, except for
    the dated, non-transferable PL-02, PL-04, PL-05, PL-00 semantic-control,
    and Message Center
    readability owner amendments recorded in Decision 21 and ADR 0021; moving
    equivalent logic between slices cannot pass. Each named amendment
    immediately freezes its exact replacement ratchets and cannot fund later
    work. Final integration enforces the
    latest exact ratchets, slice-sum integrity, completed candidate ledgers,
    and existing release gates through that same verifier, with no second
    command or CI entry point.
31. Documentation convergence removes boilerplate XML summaries that merely
    restate names and repeated comments on forwarding constructors/properties,
    migration mirrors, or accidental-public implementation types. The useful
    information moves to the canonical contract/type owner. Persisted schemas,
    reusable public boundaries, firmware coordinates/ranges, CRC/Header and
    mutation authority, owner evidence, known limitations, fail-closed
    rationale, non-obvious algorithms, security, processor, lifetime, and
    concurrency invariants remain documented. Physical-line compression,
    information loss, or moving logic/docs into excluded generated output is
    forbidden anti-gaming.
32. Within one accepted operation/revision, expensive work is evaluated once
    and shared as an immutable result: one document parse/normalization per
    catalog publication, one capability resolution per matching authoring
    revision/token, one artifact inspection per matching file stamp/definition
    hash, one compile and engine execution per Preview/Build, and one execution
    per declared processor stage. Naming, Memory Layout, reports, UI, and CLI
    consume those results and cannot reread/re-resolve/recompile/rerun. This is
    orchestration, not global-cache correctness. Verification prefers
    deterministic work counts, byte parity, bounded allocations, and unique
    test ownership; stable timing ratchets require a reproducible baseline.

### 15.6 Out of Scope

- Performing the complete production refactor in `0.10.0`.
- Preassigning every design area to a guessed `0.10.x` version before ticket
  dependencies and review sizes are approved.
- Changing any firmware range, offset, operation order, CRC/header algorithm,
  processor authority, or golden expected output through this planning spec.
- Re-admitting NT51920/NT51925/NT51930/NT51931 or using their historical DPCMI,
  map, processor, or golden facts as production authority without a new
  owner-approved admission contract.
- Inferring perfect-like membership, or treating an Initial-Code/TP shared
  relationship as permission to inherit another part, support, publication,
  topology, processor, or workflow fact.
- Replacing the unified composition engine with workflow-specific executors.
- Creating a separate TP Header catalog, DP Version locator, Memory Layout map,
  UI firmware model, or report-only firmware authority.
- Redesigning or reducing the current Hex Editor feature set.
- Shipping a trusted-bundle authoring UI in the near term; only the model needed
  to enable a later reviewed UI is included.
- Loading executable IC plugins, arbitrary scripts, or dynamic assemblies from
  an IC bundle.
- Using parallel verification to reorder dependent build/test steps or conceal
  nondeterministic tests.
- Moving, overwriting, or redefining the stable `v0.9.15`/`v0.9.16` release
  lineage, tags, or assets.

### 15.7 Further Notes

The program-level architecture workshop is approved. Before implementation of
the first canonical tracer, a focused consistency grill is reopened for its
remaining policy/terminology details. Confirmed results in this section are
normative immediately; unresolved details cannot be guessed in code or copied
into ticket acceptance criteria. Exact version allocation is an owner release
decision rather than unresolved architecture. The owner made the next
allocation on 2026-08-02; the approved sequence is:

```text
approved specification and consistency grill
  -> approved GitHub tickets and dependency edges
  -> allocate the dependency-ready frontier to the next 0.10.x release
  -> implement, review, verify, record production delta, and delete old ownership slice by slice
  -> delete Workbench/parallel catalogs and retire the legacy runtime
  -> complete four independently reviewable Canonical Core Convergence candidate ledgers under exact ratchets
  -> pass the #197 integration, evidence, and release gates
```

Owner decision on 2026-08-04 allocates the reviewed state through #254 to
`v0.10.2`: the canonical desktop routes, shallow shell, shared read-only Hex
viewport, and first General/Saved Rule compatibility deletion form a stable,
support-neutral checkpoint. The complete remaining approved refactoring graph
through #197 moves to `v0.10.3`, which is tagged only after the full canonical
refactor, reviewed residual ledgers, and exact ratchet gates are complete.
`v0.10.4` then performed a fresh simplification/ownership audit of that result
and measured the exact packaged Home startup against a 700 ms target without
synchronously publishing the canonical catalog before the first window. The
stable package retained the measured miss as an explicit residual. `v0.10.5`
owns the broader performance work that unifies every preload behind one
observable, cancellable, bounded, and user-controllable lifecycle; and
`v0.10.6` owns the configured-path update experience.

The owner approved the `v0.10.6` installation model on 2026-08-21: a stable
launcher/updater remains outside side-by-side version directories; a candidate
is staged and verified before its version directory is admitted; activation
changes one host-owned active-version reference atomically and then relaunches
the selected executable. The running executable is never overwritten in
place. Verified locally installed versions remain selectable while the update
source is offline, providing the basis for rollback. Development must first
exercise discovery, install, switching, offline selection, and recovery using
the isolated local source `artifacts/version-update-source-lab/` before any
network-share trial. That workspace path is test infrastructure, not a shipped
default or production authority.

The owner approved content-based, location-independent source verification on
2026-08-21. The configured update folder is the administrative trust boundary;
moving the complete folder to another local path, drive letter, or UNC location
must not invalidate identical content. A versioned catalog may use only safe
relative paths and pins every admitted package by file name, byte length, and
SHA-256. Admission also verifies the package's inner release manifest and
closed file allowlist. `Verified` means these integrity and closed-package
checks passed; it does not claim a publisher signature. `v0.10.6` adds no
package signing or key-management system, and absolute source paths or folder
names are never package identity.

Package verification and extraction allow at most 4,096 entries and 512 MiB of
actual expanded bytes per pass. Declared ZIP entry lengths are only early
rejection evidence: each nonnegative length is compared to the remaining budget
before aggregate addition so forged or ZIP64 metadata cannot overflow out of
the typed fail-closed result. Installed inventory independently enforces the
same ceiling over actual manifest, checksum, and payload bytes.

Launcher/update state is a separate versioned local document under the existing
per-user application-data root. It owns the configured source, active-version
reference, admitted installed-version inventory, and recovery journal. A
portable (unmanaged) application folder uses its own copy of that document,
keyed by the normalized folder path. Those fields must not be added to the
existing cross-version `preferences.v1.json` or `report-history.v1.json`
documents: switching to an older application must not erase or reinterpret
launcher state. Existing shell preference and report-history formats remain
unchanged by the updater.

The owner approved installed-version integrity inventory and explicit damaged
cleanup on 2026-08-21. The Version page summarizes healthy and damaged installed
counts. Opening or refreshing that page and every switch attempt verify the
candidate managed version against its admitted package identity, inner release
manifest, closed safe-relative-path allowlist, file lengths, and SHA-256. A
missing, changed, unreadable, unsafe, or unexpected package file marks the
version `Damaged`; a damaged version is never launchable or switchable.

Every non-active installed version exposes an explicit trash-can icon so the
user, not an automatic retention rule, chooses which version to remove. The
destructive icon is red and also has localized text/tooltip, accessible name,
keyboard operation, and explicit confirmation; meaning cannot depend on red
alone. The active version is undeletable. Deleting the recorded last-known-good
version is permitted only after an additional warning that automatic rollback
will be unavailable until another version is recorded healthy. The launcher
resolves and guards the exact version directory beneath its managed root before
removal and must reject traversal, link/reparse escape, root, or outside-root
targets.

The default healthy installed-version retention reminder is `3`. It is a soft
threshold, not a deletion limit. After a successful update makes the healthy
installed count exceed three, the Version page prompts the user to review and
optionally delete individually selected non-active versions. `Keep all` is a
valid outcome and the successful update remains installed. No healthy or
damaged installed version is pruned automatically. Damaged versions are listed
separately and do not consume the healthy reminder count. Failed or cancelled
staging is cleaned automatically; every installed-version deletion remains an
explicit user action.

The owner approved non-blocking startup discovery and explicit update consent
on 2026-08-21. The usable main window is not gated by update-source access,
catalog parsing, hashing, or package verification. After the main window is
available, discovery runs in the background and projects its state through the
typed update service. The update-source field's leading status segment shows
the rotating progress ring while checking. Offline, unavailable, malformed, or
unverified results update Version-page status only and never fail startup or
open an interrupting dialog.

Only a catalog entry newer than the running version whose catalog and package
verification fully pass may open an update confirmation window. The dialog
identifies the version, exposes its release notes, and offers Update or Later;
installation never begins without Update consent. At most one automatic update
prompt is shown per application session. Later suppresses further automatic
prompts in that session without disabling manual Check now.

The owner approved bounded activation readiness and automatic startup rollback
on 2026-08-21. Activation remains pending until the selected application
process reports an authenticated one-use ready handshake to its launcher after
the usable main window and required local startup state are available. If the
process cannot start, exits before ready, or misses the bounded ready deadline,
the launcher atomically restores the recorded last-known-good reference and
starts that version. The failed candidate is not recorded healthy or offered as
switchable until repaired or reinstalled.

Once ready succeeds, later runtime crashes do not trigger automatic version
rollback. The user retains explicit Version-page switching. This prevents
launcher crash-loop oscillation and defines ready as startup health rather than
a claim that every later firmware workflow has succeeded.

The owner approved the first-managed-distribution boundary on 2026-08-21. The
`0.10.x` line is the internal upgrade, switching, and rollback proving ground;
the final managed `1.0.0` package is the only initial version distributed to
end users. No released `0.10.5` portable installation is converted in place and
no one-time migration executable is built. The local lab may seed managed
`0.10.x` fixtures to prove upgrade into `0.10.6` and later candidates using the
same launcher and package contracts intended for `1.0.0`; that evidence does
not claim self-adoption by an unmanaged portable directory.

The detailed `v0.10.6` catalog bounds, configuration compatibility,
retention/recovery, network/share behavior, layer ownership, and release impact
are consolidated in owner-approved
`docs/specs/v0.10.6-version-management.md` and accepted ADR 0051. No product
behavior decision remains open; implementation and evidence proceed through the
approved dependency ledger without changing earlier ticket dependencies or
authorizing guessed scope.

Historical NT51920/NT51931 DPCMI locator evidence (`0x3E014` and `0x3E018`)
remains traceability-only. #177 does not migrate either IC, and #221 removes
NT51920/NT51925/NT51930/NT51931 from the `0.10.x` production capability set.
Any later re-admission requires a new owner-approved contract and cannot be
derived from those locators.

All production inspection, slot-fact, and output-naming consumers resolve the
canonical DPCMI structure selected by the capability. Its result—including a
typed read failure—is final. `GenFlashVersionCatalog` and its differential
adapter tests are deleted after parity and zero-caller proof; #195 retains only
the separate Workbench-facade deletion gate and must not restore another
metadata locator/catalog.

The tracer's authoring-policy model is closed: each exact route declares
`Available` or `Unavailable`, and UI and CLI must always expose the same result.
There is no authoring-surface override or test-only authoring state.
`Internal`, `Candidate`, and `TestOnly` remain publication classifications and
cannot be reused to change authoring availability. Omission is `Missing` and
fail-closed, never another spelling of `Unavailable`.

The `0.10.0` planning conditions are satisfied: the owner approved this spec,
the canonical firmware-coordinate vocabulary, and the dependency graph. The
GitHub tickets listed in the repository dependency plan are published;
`ready-for-agent` is applied only where specification and evidence intake are
complete, while evidence-gated tickets such as #188 remain unready. The
repository copy of the titles, dependency depths, and exact `Blocked by` edges
is
[`docs/governance/0.10.x-ticket-dependency-plan.md`](docs/governance/0.10.x-ticket-dependency-plan.md).
Those edges still determine the implementation frontier, and publication does
not authorize a ticket to bypass its evidence, review, branch, or release gate.

### 15.8 Canonical Core Convergence Approved Specification

Status: owner-approved on 2026-07-28. The owner accepted each underlying design
decision during the consistency grill and then approved this consolidated
specification for ticket synchronization. Approval does not authorize
implementation, apply `ready-for-agent`, promote support, or publish a release.
The detailed normative rules remain in section 15.4 and the referenced ADRs;
this subsection is their reviewable intake summary, not a second firmware-fact
owner.

#### Problem and intended outcome

Prerequisite vertical slices can establish the canonical runtime while leaving
duplicate DTOs, validators, workflow services, fingerprints, caches, processor
wrappers, Workbench projections, and implementation-shaped tests behind. That
would preserve the current maintenance burden even if every feature still
works or a planning number appears improved.

Canonical Core Convergence must therefore delete superseded ownership after the
headless, Workbench, and legacy-runtime migrations; retain one semantic and
execution path; preserve all accepted behavior and firmware evidence; and make
exact descending ratchets plus the reviewed candidate-ledger completion
contract executable through the existing verifier and ticket evidence.

#### Necessary user stories

1. As a maintainer, I want each firmware fact and invariant to have one
   canonical representation and validating owner, so fixes cannot diverge
   across layers.
2. As an IC author, I want an IC using the existing semantic vocabulary to be
   onboarded through reviewed trusted data without production C# branches.
3. As a UI or CLI maintainer, I want both surfaces to consume the same
   capability-centered Application results, so inspection, readiness, Preview,
   Build, naming, and reports cannot execute twice or disagree.
4. As a firmware owner, I want external processors constrained by one staged
   host and reviewed protocol-family adapters, so IC variation cannot create
   undeclared executable or mutation authority.
5. As a reviewer, I want implementation-shaped duplicate tests and temporary
   differential seams removed only after stable behavioral, golden, mutation,
   and architecture evidence replaces them.
6. As the repository owner, I want the four Core slices and total production
   metric to ratchet downward while every compatible, evidence-backed deletion
   candidate is exhausted or explicitly dispositioned, so improvement is
   verified rather than presented as a reorganized duplicate architecture or
   an unsupported forecast.

#### Scope and explicit non-goals

The scope is one umbrella delivered through the four independently reviewable
Domain + Profiles, Application, Bootstrap + CLI, and Infrastructure +
Contracts + CRC worker slices defined in ADR 0021. It includes canonical-form
convergence, validator ownership, language-neutral fingerprinting,
capability-centered Application contracts, processor-host consolidation,
bounded optional caches, behavioral-test convergence, documentation cleanup,
single-evaluation orchestration, and descending code-size ratchets.

It excludes UI layout changes, new product features, new IC firmware facts,
support promotion, release publication, external executable plugins, a second
verifier, physical-line minification, and any weakening of byte, golden,
security, coverage, accessibility, or human-review gates.

#### Canonical owners and affected layers

- Contracts owns serialized shape; Domain owns one immutable firmware-semantic
  definition and its semantic validation.
- Profiles normalizes trusted input privately and compiles through the closed
  vocabulary without exposing a second semantic model.
- Application owns capability-centered resolution, authoring, inspection,
  Preview/Build, report retrieval, readiness, and stale-result policy.
- Infrastructure owns trust/document loading and one staged processor host with
  protocol-family adapters; Bootstrap owns wiring; UI and CLI are consumers.
- Historical scope: when this section was written, ADR 0021 owned
  measurement, exact slice/total ratchets, candidate completion, and
  anti-gaming policy. The current size rule is
  [ADR 0080 item 17](docs/adr/0080-governance-reset.md#size-and-agent-instructions)
  as amended by
  [ADR 0093](docs/adr/0093-source-size-shared-evaluation-and-retirement.md).
  `scripts/verify.py` remains the only verification entry point.

#### Functional and failure requirements

Implementation must satisfy decisions 22 through 32 in section 15.5 and their
referenced ADR amendments. In particular, one firmware fact has no more than
the serialized DTO, canonical Domain definition, and reference-only
resolved/compiled form; compiler branching is limited to closed semantic kinds;
exact-byte trust admission feeds one versioned language-neutral semantic
fingerprint chain; each invariant has one semantic owner without removing local
engine/host safety checks; and each accepted operation/revision evaluates
parse, resolution, inspection, compilation/engine execution, and processor
stages no more than once at their declared identity seam.

Unknown or unvalidated definitions, stale identity, missing processor
authority, cache-key ambiguity, duplicate exact-route ownership, an
unclassified eligible deletion candidate, or a slice that fails to lower both
its own and total metric fails closed. Cache disable or clear must only cause
canonical recomputation and must not change bytes, readiness, diagnostics,
evidence, publication, or support.

#### Compatibility, firmware, support, security, and release impact

Repository-internal accidental public implementation types receive no
compatibility shims after callers migrate. Durable serialized contracts and
documented external boundaries retain their normal compatibility policy.
Firmware ranges, operation order, CRC/Header behavior, mutation authority, and
golden bytes do not change through this convergence specification. Evidence and
publication remain independent facts; neither code reduction nor architectural
completion promotes support. Existing processor manifest/hash, staging,
timeout, cleanup, and before/after mutation enforcement remain mandatory.
Release gates remain unchanged and downstream of convergence.

#### Testing and evidence plan

Each slice records its entry measurement, callers, deletion list, affected
semantic owners, narrow tests, architecture checks, production delta, and final
measurement. Its residual ledger gives every retained candidate a reviewed
durable-contract, later-ticket, evidence/R3, or disproportionate-risk/cost
disposition. Durable evidence covers fixed golden bytes/hashes, exact mutation
ranges, operation traces, typed failures, UI/CLI observable behavior,
cross-language fingerprint vectors, validation-boundary tests, stale/cache
tests, deterministic work counts, bounded allocations, dependency direction,
and zero callers for deleted owners. Timing becomes a gate only after a stable
reproducible baseline. The canonical structure and final verifier gates remain
mandatory at the risk level declared by the affected authority.

#### Open decisions and remaining gates

No architecture or terminology decision remains open from this grill. Owner
amendment on 2026-08-08 replaced the disproven numeric completion caps with the
maximum-practical, evidence-backed candidate-ledger contract while retaining
all exact ratchets and anti-gaming rules. `$nfc-to-tickets` synchronizes umbrella
#229, ownership-bounded slices #230-#233, and the #197 dependency to that
amendment. Each ticket remains outside implementation intake until the owner
separately approves its exact scope for `ready-for-agent`. Route-specific R3
golden or firmware-owner evidence remains an implementation gate, not an
unresolved architecture decision.

### 15.9 Complete Legacy Architecture Retirement

Status: completed by the stable `v0.10.3` release. The owner accepted the
individual architecture decisions, approved and completed LAR-01..12 and
LAR-00, and closed #197's verifier, Golden, review, package, CI, and release
gates before publishing tag `v0.10.3` from commit
`6301049e59432b093abe2bea676d0e223fa488cd`.
The reviewable draft is
[`docs/specs/0.10.x-legacy-architecture-retirement.md`](docs/specs/0.10.x-legacy-architecture-retirement.md),
and its exact baseline/size assessment is
[`docs/governance/0.10.x-legacy-architecture-retirement-size-assessment.md`](docs/governance/0.10.x-legacy-architecture-retirement-size-assessment.md).

The terminal outcome is zero production Workbench or renamed-equivalent
facades, one semantic/execution path per module, Application contracts shared
by UI and CLI, Presentation independent of Bootstrap, and Bootstrap reduced to
composition wiring and lifetime. Every repository-declared or owner-approved
BIN golden at PR #352 commit
`6ba7217299c3e2ddb1c38467e6f288d5710ffef1` remains exact full-byte evidence.
The measured direct legacy surface was 14,543 nonblank lines of gross
retirement surface, not promised net savings. The terminal implementation is
67,433 runtime and 96,044 full-production nonblank lines: exact reductions of
1,334 and 1,454 from the predecessor. The former 7,800–10,200 planning range
is superseded because it overestimated how much unique trust, route,
admission, reporting, delivery, and processor behavior could be deleted rather
than relocated to its canonical owner. Exact gross/add/net and slice closure
are recorded in the size assessment.

The owner approved the `$nfc-to-tickets` graph on 2026-08-09. Stable repository
planning ids LAR-01 through LAR-12 owned the vertical implementation slices and
LAR-00 owned aggregate completion; their exact blocker graph remains in
`docs/governance/0.10.x-ticket-dependency-plan.md` as completed traceability.
The governed review/PR/merge/release sequence closed on the stable `v0.10.3`
tag. Support promotion, profile/schema implementation, and firmware-semantic
mutation were outside that release and remain controlled by their own evidence
gates.

### 15.10 Unified Preload Lifecycle

Status: owner-approved on 2026-08-13. Detailed scope, failure behavior, evidence,
and the approved `PL-*` implementation graph are in
[`docs/specs/v0.10.5-unified-preload-lifecycle.md`](docs/specs/v0.10.5-unified-preload-lifecycle.md),
with durable architecture authority in
[`ADR 0049`](docs/adr/0049-unified-preload-lifecycle.md).

`v0.10.5` distinguishes preload from demand-driven execution. The canonical
catalog, report/history restore, startup diagnostics, deferred view work, and
external environment discovery are preload candidates. Selected-file metadata
and inspection are selection-triggered preparation with an independent workflow
generation. Shell preferences remain a bounded first-frame prerequisite, while
Preview, Build, processor execution, and run-bound metadata retain their existing
typed Application progress and are not absorbed into shell startup.

Presentation owns one shell preload lifecycle—generation, cancellation, closed
stage order, concurrency budget, progress, retry, skip, and cancel—but never
interprets feature semantics. Application and Infrastructure retain their typed
catalog, diagnostics, inspection, filesystem, and external-runtime ownership.
The catalog is the sole required blocking stage; independent optional failures
remain visible and cannot suppress later work. Numeric percentage represents
validated completed work units rather than guessed elapsed time. All work is
bounded, cancellation-cooperative, stale-safe, and deleted from its former path
after migration.

The release is firmware- and support-neutral. Existing CLI behavior, report and
Saved Rule formats, profiles/schemas, processor protocols, BIN bytes/hashes/
names, Golden evidence, and publication truth remain unchanged. Any difference
stops the implementation slice and returns to its normal owner/evidence gate.
