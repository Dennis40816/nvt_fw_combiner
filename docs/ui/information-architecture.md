# UI Information Architecture

This document defines the owner-approved UI direction for the first usable NVT FW Combiner interface. It must help users and engineers understand the product model without embedding firmware semantics in XAML, ViewModels, or temporary handlers.

## Owner direction

- Style: modern, minimal, and work-focused.
- Information density: show the smallest useful amount of information; reduce reading cost before adding secondary explanations.
- Home: the first screen has primary workflow cards for Replace and Merge plus a separate `Util Tools` Hex Editor entry. Settings is top navigation, not a workflow card.
- Page separation: Replace pages show Replace-only controls; Merge pages show Merge-only controls. Shared components are reused, but workflow content is not mixed.
- Workflow device context: IC and Number live in one fixed context area below the header on Merge and Replace pages. The raw Hex Editor has no firmware context.
- Breadcrumb navigation: the context bar includes a clickable history path so multi-level Settings pages can return to any earlier level.
- Shared visualization: Merge and Replace use the same Memory coverage before/after component in the same page location; the area is visual-first and table-supported.
- Workspace layout: Merge and Replace use a left primary workspace and a right inspector. Readiness, validation, and processor status live in the inspector instead of floating as sparse cards.
- Active state: top navigation and workflow mode selection must visibly show the active page/mode.
- Button system: navigation uses low-noise active tabs, workflow mode uses rounded pill segmented controls, Home quick jumps use command rows, and disabled Preview/Build/Report actions stay visually light.
- Inputs: firmware files are represented as slot cards.
- Replace must consume the explicit shared Number selector before region choices and processor readiness. Two-option profiles use text choices such as `single`/`cascade`; profiles with three or more concrete count choices use numeric selection, with future room for Other/custom exceptions.
- Reports: Preview/Build opens a report modal for diagnostics and evidence review.
- Report review: the shell may load a structured run report JSON and render it as a readable summary panel. This is a review surface for existing reports, not firmware file execution.
- UI launch control: the desktop process accepts `--page home|settings|merge|replace|hex-editor`, `--load-report <path>` or `--report <path>`, and `--open-report` so repeatable review can open a page or report modal from command line. These arguments only shape UI state and load existing report JSON; they never execute firmware composition or change profile policy.
- Explicit input startup supports Standard Merge, AB Merge and CtrlRAM Replace through the same Home context and Browse inspection owners. See [desktop input startup](#desktop-input-startup) for arguments and canonical examples.
- Saved Rules: hidden in the first UI release until the saved-rule workflow is implemented and reviewed.
- Localization: UI implementation uses a bilingual English/Chinese-ready text architecture, with English as the initial default.
- Typography: Inter for Latin/English UI text; Microsoft JhengHei UI for Traditional Chinese on Windows, falling back to Noto Sans CJK TC, Noto Sans TC, and Segoe UI.
- UI priority: core/Application/CLI behavior leads; UI binds to application services after the C# core is ready.

## Desktop input startup

Added to the local `1.1.10` development checkout on 2026-09-20. These commands
open the desktop UI and inspect explicitly supplied inputs. They never invoke
Preview or Build. IC, Number, slots, format and readiness still come from the
current canonical catalog and Application services. Unsupported choices,
missing files, invalid configuration and firmware mismatch remain visible;
the startup loader does not confirm prompts on the user's behalf.

Standard Merge syntax was added locally on 2026-09-24. All options are required;
it opens Merge / Standard and selects DP and TP through the ordinary inspection owner:

```text
NvtFwCombiner.Desktop.exe --workflow standard-merge --ic <IC> --ic-num <Number> --dp <DP.bin> --tp <TP.bin>
```

For the canonical NT51926 example, run `scripts\open-golden-example.cmd nt51926-gen-flash`
from CMD at the repository root. The script checks the manifest-backed input hashes,
builds the current Desktop and opens it without Preview or Build. Run it with
`--list` to see available case IDs or `--dry-run` to inspect the launch command.

AB syntax (all options are required; `--option=value` is also supported):

```text
NvtFwCombiner.Desktop.exe --workflow ab-merge --ic <IC> --ic-num <Number> --dp <DP_AB.bin> --tp-a <TP_A.bin> --tp-b <TP_B.bin>
```

AB opens Merge / AB Code with Dummy DP Off and independent TP selections.
Pass the same path twice when both inputs should use one file; startup does not
enable the linked same-TP convenience. `--page merge` is optional. Duplicate
options, CtrlRAM input options, other pages, Settings, report loading and
unknown arguments are rejected. A real input failure, configuration blocker,
context mismatch or cancellation stops further automatic selections. An
incomplete-pair AB readiness state waits for the remaining explicit inputs.

Existing CtrlRAM syntax remains:

```text
NvtFwCombiner.Desktop.exe --workflow ctrlram-replace --ic <IC> --ic-num <Number> --base <Flash.bin> --ctrlram <slot-id>=<CtrlRAM.bin>
```

Repeat `--ctrlram` for distinct slots. All three workflows require an empty, ready
Home session. For a visible Number selector, the token must be a current choice,
such as `single` or `cascade`; a context with no Number selector requires the
literal `single`. Startup does not infer the token from filenames or golden topology.

### NT51950 AB canonical examples from CMD

Run from the repository root in **cmd.exe**, after building the current Desktop
project. `NFC_APP` points to that build; substitute a current executable path
when using another build directory. These fixtures must exist locally (including
Git LFS payloads); no download or fixture creation is performed by the app.

```bat
set "NFC_APP=%CD%\src\NvtFwCombiner.Desktop\bin\Debug\net10.0\NvtFwCombiner.Desktop.exe"
set "NFC_CASE=%CD%\testdata\golden\canonical\NT51950\ab-merge\boe-d82t80\topology-unscoped\nt51950-ab-boe-d82t80\inputs"
start "" "%NFC_APP%" --workflow ab-merge --ic NT51950 --ic-num single --dp "%NFC_CASE%\NT51950TT_Initial Code_BOE_AS172QD0-B00 2560x1600_BOE only_PD fixed pixelonoff_D82_20260616.bin" --tp-a "%NFC_CASE%\nt51950_fw_T80.bin" --tp-b "%NFC_CASE%\nt51950_fw_T80.bin"
```

For Hiway, use the same `NFC_APP` and these commands:

```bat
set "NFC_CASE=%CD%\testdata\golden\canonical\NT51950\ab-merge\hiway-d82t80\topology-unscoped\nt51950-ab-hiway-d82t80\inputs"
start "" "%NFC_APP%" --workflow ab-merge --ic NT51950 --ic-num single --dp "%NFC_CASE%\NT51950TT_Initial Code_BOE_AS172QD0-B00 2560x1600_NiOHiway_D82_20260616.bin" --tp-a "%NFC_CASE%\nt51950_fw_T80.bin" --tp-b "%NFC_CASE%\nt51950_fw_T80.bin"
```

Paths and input roles come from the canonical
[BOE case](../../testdata/golden/canonical/NT51950/ab-merge/boe-d82t80/topology-unscoped/nt51950-ab-boe-d82t80/provenance/case.json)
and [Hiway case](../../testdata/golden/canonical/NT51950/ab-merge/hiway-d82t80/topology-unscoped/nt51950-ab-hiway-d82t80/provenance/case.json).
Both historic DP inputs are **524288 bytes (512 KiB / `0x80000`)**. The current
NT51950 Single route requires at least this two-bank transport size for both
recognized Event Buffer formats. A larger DP is preserved through the output
and receives a nonstandard-size warning; a shorter DP is blocked. The
Desay-specific runtime geometry is disabled; NT51950 Cascade and NT51951
require at least 1 MiB. Input diagnostics follow the selected profile. The explicit
`single` context is a current UI selection, not a topology certification from
the manifests' `topology-unscoped` record. Opening these inputs verifies UI
preload only, not golden output parity, support promotion or release readiness.

## Navigation model

| Page | Purpose | First production content | Must not contain |
| --- | --- | --- | --- |
| Home | Clean launcher | workflow groups for Replace, Merge, and Util Tools | Memory coverage, reports, mixed workflow controls, IC/Number context |
| Settings | Configure folders, profile packs, strictness, theme, diagnostics access | compact settings groups, profile catalog status, log/report access | direct GitHub secret editing, firmware mutation logic |
| Merge | Standard / AB Code merge entry point | mode selector exposing Standard and canonical authorable AB profiles, shared IC/profile context, slot cards, visual-first memory coverage preview, preview/build actions | Replace controls, hard-coded copy/offset rules |
| Replace | CtrlRAM Replace entry point; General Replace retired by ADR 0099; DP Replace retained but hidden by canonical policy through the initial `1.0.0` | shared IC/IC Count context, persona selector, base/reference slot cards, overlay slot cards, visual-first memory coverage preview, preview/build actions | Merge controls, region authorization logic in UI; reopening DP Replace contrary to the owner's retirement decision (implementation allocation below) |
| Hex Editor | Raw BIN utility | source BIN, compact bounded 16-byte viewport with full-document scrollbar, in-memory edits, original rows, undo/redo, confirmed Save As | IC/Number context, Flash Map, profile restrictions, CRC/postbuild, General Replace, firmware report |

2026-09-09 planning update: the owner decided to retire DP Replace;
implementation is allocated to
[`1.1.6`](../architecture/nfc_roadmap.md#dp-replace-retirement--owner-decision-2026-09-09).
This supersedes the earlier unallocated decision, not the current retained
implementation. Shared metadata/family migration and compatibility checks must
precede runtime removal; the linked roadmap owns that TODO.

## Production shell constraints

- UI data for ICs, Number choices, profiles, flash-map regions, and processor readiness must come from application/profile catalogs or application service results.
- ViewModels must not read firmware bytes directly.
- ViewModels must not call `combiner.exe` or Python workers directly.
- ViewModels must not implement range validation.
- Operation language must stay aligned with `SPEC.md` and `docs/architecture/*`.
- Status labels must distinguish wired, pending, disabled, and unsupported production states.

## Page hierarchy

```text
Shell
  Header: product, page navigation, support state
  Context bar: breadcrumb history, workflow IC/Number only on Merge and Replace
  Content region
    Home launcher: Replace | Merge | Util Tools Hex Editor
    Settings page
    Merge page
    Replace page
    Hex Editor page
  Status bar: profile catalog, validation state, diagnostics/log shortcut
```

## Required UX concepts

- Build automatically performs Preview validation before committing output; the Preview action remains available as an explicit dry run.
- Risky processors show readiness before execution.
- Current implementation priority is Standard Merge, canonical authorable AB Merge, and CtrlRAM Replace. DP Replace remains regression-retained but hidden from ordinary authoring through the initial `1.0.0` release.
- IC and Number remain in the same fixed Device context location across Merge and Replace, and are hidden on Home, Settings, and Hex Editor.
- Breadcrumb history stays visible across Home, Settings, Merge, Replace, and Hex Editor so users can return to earlier page levels.
- Replace UI requires shared Number selection before showing profile-specific regions. First UI should render two-option IC count choices as text and render three-or-more concrete count choices as numeric selection, with future room for Other/custom exceptions.
- Changing IC or Number invalidates workflow-local state that depends on profile context: available modes, selected profile, slot cards, memory coverage, validation issues, and build readiness must be refreshed before Preview or Build can run.
- Saved Rules controls remain hidden in the first UI release.
- Reports and diagnostics are secondary surfaces opened from Preview/Build report modals; Settings may expose diagnostics configuration/export, but not run-specific evidence as a top-level page. The report modal may link to a dedicated in-modal History view, but history entries must not be rendered inline above the current report by default. Until the modal/history surface is complete, the shell may provide a non-navigational `Load report JSON` action that renders existing report JSON into a compact review panel.
- Reports must tie UI state, operation trace, external processor invocation, mutation ranges, and output hash via `runId`.
- Merge and Replace report modals must be persisted into a history view. History entries need the operation step list, IC/IC-num context, input/output hashes, external Combiner command sequence, warnings, artifact path, one-click clear, and local size warning/cleanup affordance so a user can audit or prune what happened after closing the modal.
- Terminal/log panes are read-only and sanitized.
- The shared Memory coverage area must support before/after display for both Merge and Replace without moving position between pages.
- Memory coverage should read as a light memory-layout component with direct labels
  and inspectable details, not as a dominant dark banner. A compact legend is
  conditional: show it only when multiple non-obvious states lack an adjacent
  self-labeling list.
- Display strings must be structured for bilingual English/Chinese support.
- Technical fixed-width content such as addresses, byte values, hashes, and terminal snippets should use Cascadia Mono, then Consolas as fallback.

## Resolved UI decisions

- Home uses Replace, Merge, and Util Tools Hex Editor cards; Settings remains top navigation.
- Replace quick jumps expose CtrlRAM and General; DP Replace has no ordinary-authoring entry while the retained capability is hidden.
- Merge quick jumps expose Standard and AB Code when the canonical catalog declares an authorable route.
- Memory coverage is visual-first with table support.
- Workflow pages use left workspace plus right inspector.
- Navigation and mode controls expose active selection state.
- Buttons use distinct nav, rounded mode-pill segment, command-row, action, and disabled-action styles instead of one generic button treatment.
- Inputs use slot cards.
- Diagnostics and evidence are shown through Preview/Build report modals.
- Existing report JSON can be loaded into a readable review panel for audit/debugging.
- IC and Number use a shared workflow Device context row that stays in the same location on Merge and Replace pages.
- Breadcrumb history is the always-visible navigation context for Home, Settings, Merge, and Replace.
- Replace consumes the shared Number selector.
- The UI uses a bilingual English/Chinese-ready architecture.
- Saved Rules is hidden in the first UI release.
- The initial default language is English.
- The Avalonia UI font stack is fonts:Inter#Inter, Microsoft JhengHei UI, Noto Sans CJK TC, Noto Sans TC, and Segoe UI; technical fixed-width values use Cascadia Mono or Consolas.

## Open UI decisions for review

No open owner decisions are currently recorded for the first production shell.
