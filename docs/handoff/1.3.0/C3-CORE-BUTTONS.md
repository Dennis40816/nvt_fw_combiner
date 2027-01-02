# C3: Core button roles for 1.3.0

State: committed on the branch, in review. The last section holds the current facts; earlier sections describe their own patch. Implementation owner: Codex (primary agent, no delegation).
Base: `feature/1.3.x/c3-core-buttons` at `775528a05c6ced6f2c6967e93ba0ddf9bcab7978`.
Integration target: `1.3.x`; no integration or publication authority was exercised.

## Admission

- Outcome: adopt the pinned Core 0.9.20 button roles in Presentation and DistributionLauncher.
- Risk: R1, appearance only; no firmware, Application, schema, package-version or execution changes.
- Authority: owner explicitly authorized local edits and prohibited commit, push, build and tests. Another agent owns build/test execution.
- Owned paths: the two application projects, affected UiSmoke style/visual contract tests, and this local evidence record.
- Existing owner: Core `Theme/ButtonStyles.axaml` and `Theme/ThemeTokens.axaml` at `core-v0.9.20`; callers are application XAML and Launcher outcome-window construction.
- Searched: pinned Core Theme guide and ButtonStyles; all explicit Button, ToggleButton, RepeatButton, DropDownButton, SplitButton declarations and C# constructors; dynamic class additions/queries; local selectors; concept-owner index.
- Disposition: `reuse` Core roles; `reject-duplicate` local button visual rules. No production helper or alternate execution path added.
- Non-goals: ScrollStyles, other Core style includes, package/version changes, command/default-key changes, tab reordering, firmware changes, integration and release.
- Acceptance: Core owns button colours, geometry and focus; neutral cancel actions, danger discard/clear/bypass actions, accent ordinary actions; existing bindings/events/automation/tooltips/text/tab order remain.
- Narrow gate for the build agent: affected UiSmoke style/visual tests, navigation focus, shell-bar input states, launcher button/outcome coverage, and ConceptOwnerRatchetTests.
- Final gate: build-agent validation and exact-patch review before integration; no fresh build/test pass is claimed here.

## Inventory and mapping

Counts are source declaration sites, not runtime instances: 146 Button + 12 ToggleButton + 1 DropDownButton = 159 XAML sites; 4 C# construction sites. No explicit RepeatButton or SplitButton. The otherwise unused MergeIssueToggleButton subclass has no construction site; it retains its Button style key.

The pre-edit mapping was delivered in the owner conversation before edits. The complete final source-site table follows.

| Type | Old class combination | Uses | Core role | Tone | Modifier |
| --- | --- | ---: | --- | --- | --- |
| `Button` | `breadcrumb reportBackLink` | 1 | `actionPrimary` | Accent | — |
| `Button` | `breadcrumb shellCrumb` | 1 | `actionPrimary` | Accent | — |
| `Button` | `command` | 5 | `retained variant` | existing | — |
| `Button` | `command issueHexButton` | 3 | `actionIconButton` | Accent | — |
| `Button` | `command issueListRow` | 1 | `retained variant` | existing | — |
| `Button` | `fileRevealAction` | 2 | `actionPrimary` | Accent | — |
| `Button` | `hexChangedBlockNavigator` | 1 | `actionPrimary` | Accent | — |
| `Button` | `hexChangedBlockRow` | 1 | `actionGhost` | Core selection | flat |
| `Button` | `launcher-action` | 1 | `actionNeutral` | Neutral | — |
| `Button` | `launcher-action launcher-primary` | 1 | `actionPrimary` | Accent | — |
| `Button` | `launcher-close` | 1 | `actionIconButton` | Neutral | — |
| `Button` | `launcher-icon` | 1 | `actionIconButton` | Accent | — |
| `Button` | `railAction` | 1 | `actionNeutral` | Neutral | floating |
| `Button` | `railAction outputRailAction` | 1 | `actionNeutral` | Neutral | floating |
| `Button` | `semanticAction` | 1 | `actionPrimary` | Accent | — |
| `Button` | `semanticAction` | 2 | `actionPrimary / actionDanger` | existing state binding | — |
| `Button` | `semanticAction browseAction` | 4 | `actionIconButton` | Accent | — |
| `Button` | `semanticAction closeButton` | 4 | `actionIconButton` | Neutral | — |
| `Button` | `semanticAction closeButton compact` | 2 | `actionIconButton` | Neutral | — |
| `Button` | `semanticAction command reportListRow` | 1 | `retained variant` | existing | — |
| `Button` | `semanticAction command settingsChildItem` | 4 | `actionGhost` | Core selection | flat + active |
| `Button` | `semanticAction command versionReleaseNotesAction` | 1 | `actionPrimary` | Accent | — |
| `Button` | `semanticAction danger` | 3 | `actionDanger` | Danger | — |
| `Button` | `semanticAction folderPickerAction` | 1 | `actionIconButton` | Accent | — |
| `Button` | `semanticAction iconButton danger` | 1 | `actionDanger + actionIconButton` | Danger | — |
| `Button` | `semanticAction iconButton danger slotClearAction` | 1 | `actionDanger + actionIconButton` | Danger | — |
| `Button` | `semanticAction iconButton shellBack` | 1 | `actionIconButton` | Accent | — |
| `Button` | `semanticAction inlineEdit` | 2 | `actionDanger + actionIconButton` | Danger | — |
| `Button` | `semanticAction inlineEdit` | 3 | `actionIconButton` | Accent | — |
| `Button` | `semanticAction inlineEdit closeIcon` | 1 | `actionDanger + actionIconButton` | Danger | — |
| `Button` | `semanticAction inlineEdit iconButton` | 1 | `actionIconButton` | Accent | — |
| `Button` | `semanticAction inlineEdit iconButton hexAsciiSearch` | 1 | `actionIconButton` | Accent | — |
| `Button` | `semanticAction inlineEdit iconButton hexGoToAddress` | 1 | `actionIconButton` | Accent | — |
| `Button` | `semanticAction inlineEdit iconButton hexInspectorAction` | 3 | `actionIconButton` | Accent | — |
| `Button` | `semanticAction inlineEdit outputNameEdit` | 8 | `actionIconButton` | Accent | — |
| `Button` | `semanticAction inlineEdit sourceEditButton` | 1 | `actionIconButton` | Accent | — |
| `Button` | `semanticAction primary` | 2 | `actionDanger` | Danger | — |
| `Button` | `semanticAction primary` | 13 | `actionPrimary` | Accent | — |
| `Button` | `semanticAction primary hexApplyChange` | 1 | `actionPrimary` | Accent | — |
| `Button` | `semanticAction primary railAction buildRailAction` | 1 | `actionPrimary` | Accent | floating |
| `Button` | `semanticAction secondary` | 6 | `actionDanger` | Danger | — |
| `Button` | `semanticAction secondary` | 18 | `actionNeutral` | Neutral | — |
| `Button` | `semanticAction secondary` | 21 | `actionPrimary` | Accent | — |
| `Button` | `semanticAction secondary iconButton` | 1 | `actionIconButton` | Accent | — |
| `Button` | `semanticAction secondary iconButton codeBlockCopy` | 2 | `actionIconButton` | Accent | — |
| `Button` | `semanticAction secondary messageCenterAction` | 1 | `actionPrimary` | Accent | — |
| `Button` | `semanticAction slotClearAction` | 1 | `actionDanger + actionIconButton` | Danger | — |
| `Button` | `semanticAction sourceAddAction` | 2 | `retained variant` | existing | — |
| `Button` | `semanticAction versionInstallAction` | 1 | `actionPrimary` | Accent | — |
| `Button` | `summaryChip` | 1 | `actionPrimary` | Accent | — |
| `Button` | `textAction` | 1 | `actionDanger` | Danger | — |
| `Button` | `textAction` | 3 | `actionPrimary` | Accent | — |
| `Button` | `textAction danger` | 1 | `actionDanger` | Danger | — |
| `Button` | `textAction danger` | 1 | `actionDanger + actionIconButton` | Danger | — |
| `Button` | `textAction neutral` | 1 | `actionNeutral` | Neutral | — |
| `DropDownButton` | `bankScope` | 1 | `retained variant` | existing | — |
| `ToggleButton` | `inlineDisclosure` | 1 | `actionGhost + actionIconButton` | Core selection | flat |
| `ToggleButton` | `inlineDisclosure buildSettingsDisclosure` | 2 | `actionGhost` | Core selection | flat |
| `ToggleButton` | `nav` | 3 | `actionGhost` | Core selection | flat |
| `ToggleButton` | `quietDisclosure` | 1 | `actionGhost` | Core selection | flat |
| `ToggleButton` | `segment versionChoice` | 4 | `actionGhost` | Core selection | flat |
| `ToggleButton` | `slotStateAction` | 1 | `actionGhost` | Core selection | flat |
| C# Button | `launcher-action` | 1 factory | `actionNeutral` | Neutral | — |
| C# Button | `outputLayoutProblem textAction danger` | 1 factory | retained multiline variant | Danger | — |
| C# Button | `layoutNodeSegment` | 1 factory | retained data graphic | existing | — |
| C# OutputLayoutDisclosureButton | `layoutNodeRow` | 1 factory | retained data-tree row | existing | — |

 Final mapping refinements: close/dismiss icons use the Core Neutral tone override (including Launcher Close). For the AB conflict choices, keeping A or B replaces the other selection, both are Danger. Consequently `semanticAction secondary` splits into 21 Accent / 18 Neutral / 6 Danger, and `semanticAction primary` into 13 Accent / 2 Danger. Destructive icon controls combine `actionDanger actionIconButton`; ordinary icons use `actionIconButton`. Text actions use `actionPrimary`, `actionNeutral` or `actionDanger`. State controls use `actionGhost flat` (`active` for Settings child buttons, checked state for ToggleButton). Floating rail actions use Core roles plus `floating`.

Old locator classes remain; conditional Core roles retain the old primary/danger markers too. Settings child selection binds both active and the existing selected marker. Report-history focus restoration and slot-state discovery keep their existing classes. The file-reveal RecognizesAccessKey=False adapter is non-visual and preserves underscores.

Core ThemeTokens and ButtonStyles are loaded in both applications. No other Core style file was added. Existing NFC colour definitions used outside Core buttons were renamed to `NfcTool*`, with the same values and all local references updated, including the two C# data renderers. This prevents Core token overrides while preserving panel, field and canvas colours. Concept-owner baseline allowances were not edited.

## Retained styles and reasons

| Surface | Sites | Reason |
| --- | ---: | --- |
| Home workflowEntry cards | 5 XAML | Composite multiline content cards; Core has no equivalent. Keep existing content/template and interaction states. |
| sourceAddAction | 2 XAML | Dashed full-width add zone; Core has no dashed content variant. |
| issueListRow | 1 XAML template | Expandable multiline diagnostic row with severity bar, divider and keyboard outline. |
| reportListRow | 1 XAML template | Multiline report table row; preserve row content structure and focus feedback. |
| bankScope DropDownButton | 1 XAML | Core 0.9.20 selectors support Button/ToggleButton, not DropDownButton; retain the existing smallest style. |
| outputLayoutProblem | 1 C# factory | Multiline problem/detail action; retain the existing scoped text-action rules, not a global textAction role. |
| layoutNodeSegment / layoutNodeRow | 2 C# factories | Address-proportional firmware data graphic and expandable data-tree header; preserve named template parts, masking, selection and diagnostics. |
| RadioButton navigation / activity filters / bank switch | existing templates | Core button roles do not support RadioButton; preserve selection automation and existing semantic templates. State-control CornerRadius/BorderThickness setters were removed; focus retains an external adorner. |
| railAction geometry, width/label motion; Settings child indentation; banner MinWidth | existing roles | Layout only. Core still owns fill, frame, radii, foreground and keyboard ring for the migrated buttons. |
| Glyph geometry and semantic slot-status icons | existing content | Geometry projects the Core foreground; slot-state icons retain their meaning-specific colours. FolderIcon retains its existing multicolour content. |

## Default weight and placement

No production button declares IsDefault, and no existing Enter handler supplies a fixed dialog-wide default. Adding IsDefault would change command routing and was not authorized by this appearance-only task. Core therefore cannot automatically bold a default button. No local font-weight override was introduced.

The initial Enter target is the focused safe button in these surfaces, and is left of the accepting action: AbDummyDpConfirmationModal, AbSameTpConflictModal, HexEditorInsertBytesModal, HexEditorSaveModal, NavigationClearConfirmationModal, OutputDeliveryConfirmationModal, ReplaceSelectionModal, ReportHistoryDeleteConfirmationModal, ReportModal, WorkflowContextSetupModal. These initial safe targets are not Core-bold and are not rightmost; nothing was reordered. Settings confirmation panels likewise focus the cancel/keep-editing action. MessageCenterModal and SettingsModal initially focus their close icon. Launcher Setup and its outcome window declare no default. Other source-level inline confirmations also have no IsDefault.

See BUG-20270102-core-button-default-weight for this unresolved owner-rule gap. The added isolated Core-role test verifies that an actual IsDefault role becomes SemiBold; it does not assign a new production default.

## Local inspection and remaining evidence

- `git diff --check`: passed after whitespace cleanup (repeat at handoff if the patch changes).
- Static markup comparison against the base: identical control structure and no changes to names, commands, command parameters, event handlers, automation names/IDs, tooltips, text, content or tab-order attributes.
- No build, test, verifier, package operation, commit, push or GitHub write was run.
- No before/after screenshots or native DPI result was produced. Rendered geometry, Core state timing, font resolution and all changed tests require the build agent's actual run.
- Local scoped review inspected owner reuse, remaining selectors, unsupported variants, dynamic markers and non-button palette preservation. Validation is incomplete; this record is not integration/release approval.
- Assumption: optional-preload Skip is an ordinary scheduling action, not a firmware safety bypass. AB conflict choices, reset/default restoration, script-path clearing, discards, history deletion and write-without-recalculation are Danger.

## Changed tests (complete method list)

No test method was deleted. Changes below are visual/style contracts; existing behavior checks and contrast/pixel thresholds are retained. The new Core-role method runs in both Light and Dark when the build agent executes it.

| File | Test | Why |
| --- | --- | --- |
| `AvaloniaApplicationResourceTests.cs` | `ThemeTokensResolveFromTheApplicationResourceTree` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `BuildCompletionToastTests.cs` | `ToastHasStrongFrameAndEntersWithSlideAndFade` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `HexEditorBorderRoleTests.cs` | `DataOutlineUsesItsStateRoleAndRetainsGeometry` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `LocalStateSaveNoticeTests.cs` | `NoticeMatchesApprovedStatusRowGeometry` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `NavigationFocusIndicatorTests.cs` | `HomeKeepsKeyboardFocusWhileMergeBecomesSelectedWithADistinctIndicator` | Read Core focus adorners, ring colour and geometry; preserve keyboard transitions and rendered-pixel thresholds. |
| `NavigationFocusIndicatorTests.cs` | `KeyboardFocusOnSelectedPageKeepsRingSeparateFromUnderline` | Read Core focus adorners, ring colour and geometry; preserve keyboard transitions and rendered-pixel thresholds. |
| `NavigationFocusIndicatorTests.cs` | `UnderlineAndGapRegionsNeverOverlapAtAnyRenderScaling` | Read Core focus adorners, ring colour and geometry; preserve keyboard transitions and rendered-pixel thresholds. |
| `OutputLayoutIntegratedBehaviorTests.cs` | `ConflictShowsBothSourcesExactOverlapAndNavigableProblems` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `ReportToastLayerTests.cs` | `SavedReportToastIsDrawnAboveTheOpenReportWindow` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `ShellBarBackButtonStateTests.cs` | `BackButtonAndHomeCrumbHaveNoFrameAndFillOnHover` | Read Core focus adorners, ring colour and geometry; preserve keyboard transitions and rendered-pixel thresholds. |
| `ShellBarBackButtonStateTests.cs` | `DisabledBackButtonOnlyChangesTheArrowColour` | Read Core focus adorners, ring colour and geometry; preserve keyboard transitions and rendered-pixel thresholds. |
| `VersionManagementSettingsTests.VersionManagement.cs` | `VersionChangeShowsProgressUntilCompletion` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.Borders.cs` | `FullPerimeterThinOutlinesUseTwoPixels` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.Build.cs` | `FirmwareMismatchUsesSharedAccessibleNoticeSurface` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.Build.cs` | `BuildActionsUseExpandableAccessibleRailStyleWithoutTooltips` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.Build.cs` | `MergeAndReplaceShareTheFloatingBuildActions` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.Buttons.cs` | `SemanticButtonsShareOpenPillsAndKeepExplicitStructuralGeometry` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.Buttons.cs` | `EveryButtonDeclaresAnOwnedVisualRole` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.Buttons.cs` | `ButtonRolesPreserveHitSizesAndRenderMissingStates` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.Buttons.cs` | `FileRevealActionShowsUnderscoresInFileNames` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.Buttons.cs` | `SemanticButtonFocusUsesFocusVisibleWithoutAPlainFocusSelector` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.CtrlRamBaseInspected.cs` | `CtrlRamBaseInspectedStateKeepsApprovedSelectorGeometry` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.DarkTheme.cs` | `LauncherPrimaryActionKeepsReadableCoreLabel` | Replace the removed launcher style assertion with the Core role assertion; preserve every contrast threshold. |
| `XamlControlStyleContractTests.FirmwareSlotExperience.cs` | `FirmwareSlotUsesOneFocusablePinnableSemanticStateSurface` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.FirmwareSlotExperience.cs` | `FirmwareSlotFactsUseApprovedBorderlessResponsiveGrid` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.FirmwareSlotExperience.cs` | `FirmwareSlotSemanticActionOwnsEveryInteractiveVisualState` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.FolderButtons.cs` | `FolderButtonsShareIconSizeAndLocalizedTooltips` | Read Core RoleBorder and public roles; update visual expectations to Core states while retaining interaction, accessibility and localization checks. |
| `XamlControlStyleContractTests.HexViewport.cs` | `HexEditorInspectorUsesCompactTopAlignedLayout` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.InputLayout.cs` | `FirmwareSlotCardUsesApprovedResponsiveFactLayout` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.InputLayout.cs` | `FirmwareSlotCardKeepsApprovedResponsiveFactGeometry` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.InputLayout.cs` | `FirmwareSlotBrowseSelectorUsesSharedOpticalCenterAcrossThemesAndBreakpoints` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.IssueCards.cs` | `IssueBadgeUsesCompactCardOnKeyboardFocus` | Read Core RoleBorder and public roles; update visual expectations to Core states while retaining interaction, accessibility and localization checks. |
| `XamlControlStyleContractTests.OutputDelivery.cs` | `OutputDeliveryConfirmationUsesOneAccessibleSharedModal` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.PrimaryAliases.cs` | `PrimaryActionsRenderSharedRoleStates` | Read Core RoleBorder and public roles; update visual expectations to Core states while retaining interaction, accessibility and localization checks. |
| `XamlControlStyleContractTests.Report.cs` | `ReportDetailUsesOneBreadcrumbBackRoute` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.Scripts.cs` | `SettingsChildRowsUseOneFlatSelectionStyleAndRemoveUnusedDocumentStyles` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.SemanticStates.cs` | `FirmwareSlotFactsUseSharedNormalAndWarningVisualStates` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.SemanticStates.cs` | `FirmwareSlotCompletionUsesOrderedSharedVisualStates` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.SemanticStates.cs` | `FirmwareSlotIconsUseSharedCategoryVisualStates` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.SettingsModal.cs` | `SettingsVersionReferenceGeometryMatchesInBothThemes` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.SettingsModal.cs` | `SettingsReferenceRailMatchesApprovedStructure` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.SettingsModal.cs` | `SettingsReferenceTokensAndInternalColumnsAreLocked` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.SettingsModal.cs` | `SettingsVersionSourceActionsMatchApprovedOptionA` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.SettingsModal.cs` | `SettingsVersionSelfTestMatchesApprovedHeadingReference` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.SettingsModal.cs` | `UpperRightCloseEntriesUseDedicatedCircularControl` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.SettingsModal.cs` | `VersionCheckingRingRendersForThemeAndMotionPreference` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.SettingsVersionInteractions.cs` | `SettingsVersionSourceAndNotesRespectTransactionsAndViewport` | Read Core RoleBorder and public roles; update visual expectations to Core states while retaining interaction, accessibility and localization checks. |
| `XamlControlStyleContractTests.Startup.cs` | `CatalogWarmupUsesAccessibleRetryableForegroundLoadingSurface` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.cs` | `SharedControlStyleLibraryIsIncludedByTheApplication` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.cs` | `HomeUtilityCardUsesOneLineSummaryAndHoverDetail` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.cs` | `BuildSettingsUsesTypedCtrlRamPreserveOrEditChoice` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.cs` | `SharedControlStylesOwnTheCommonXamlRoles` | Update the removed local style/class contract to Core roles or the renamed NFC-owned non-button palette; retain the existing behavior/layout assertions. |
| `XamlControlStyleContractTests.CoreButtons.cs` | `CoreTextAndIconRolesOwnAllInteractionStatesAndDefaultWeight` | New Light/Dark coverage for Core text/icon rest, hover, press, focus, disabled state and IsDefault font weight. |
| `XamlControlStyleContractTests.Buttons.cs` | `ButtonActionsDeclareTheirExistingRole` (InlineData) | Update every expected class combination to the selected Core role, including Danger for AB selection replacement. |
| `XamlControlStyleContractTests.FramelessIcons.cs` | `FolderActionsStayFramelessAcrossPagesAndInputStates` (shared assertion helpers) | Read RoleBorder, Core 1 DIP hover/pressed outline and external focus adorner; preserve state activation, disabled geometry and pointer/keyboard assertions. |
| `XamlControlStyleContractTests.PrimaryAliases.cs` | `VersionRowsRenderSharedSecondaryStates` (shared assertion helper) | Ordinary version actions now use the Accent text role in all five states; preserve row count, enabled state, width and captures. |

## Frozen local review checkpoint

- Source/test patch identity: SHA-256 `5e63624870bebe7bd9e33c75391dd2d58992757d4751293349b95d67df4c0695` over sorted changed source/test path names and bytes (including the new CoreButtons test file), with NUL separators; base remains `775528a05c6ced6f2c6967e93ba0ddf9bcab7978`.
- Reviewer: Codex primary agent, author self-review of the local patch, not an independent review record.
- Scoped Polytail: PASS-WITH-HUMAN-GATE for the static local review. Residual gates are build-agent execution, Light/Dark render review and the default-weight decision recorded in the bug ledger. This is not a passing build/test or integration/release verdict.
- Static inspection: all edited AXAML parsed; no missing `NfcTool*` definitions; no remaining duplicate Core theme-token definitions; Core-role button declarations contain no local fill/frame/radius/height/padding/weight overrides; C# delimiter inspection found no imbalance. Command/event/automation/tooltip/text/tab-order markup and control structure match the base.
- `git diff --check` was clean at the final checkpoint. No package/project version or concept-owner baseline file changed.
- Test inventory: 56 methods/cases are listed above, including changes through InlineData or shared visual assertion helpers. No behavior test method was removed, no contrast minimum was lowered, and rendered-focus pixel thresholds were retained. Shell-bar ring sampling moved to the separate top band to support Core's pill outline without counting label/selection pixels.

### 2027-01-02 Compiler and architecture-test corrections

State: local, uncommitted; build/test execution is owned by another agent.
Base/head: unchanged at `775528a05c6ced6f2c6967e93ba0ddf9bcab7978` on `feature/1.3.x/c3-core-buttons`.
Implementation/review: Codex primary agent, scoped author static review only; no delegation.
Authority: edit files only. The owner explicitly prohibited builds, tests, commits and pushes for this session.
Risk: R1 test corrections; no production, firmware, byte, range, order, integrity, support, profile or public-contract change.
Scope: the 11 smoke-test files and two architecture-test files named below, this checkpoint and the two linked bug records.

- [Compiler diagnostics](../bugs/BUG-20270102-core-button-test-compilation.md): fix the actual types, captures and analyzer/style violations. All ten `Assert.IsAssignableFrom` calls become `Assert.IsType<T>(value, exactMatch: false)`. FontWeight is compared numerically as an enum. Shell focus checks the actual attached adorner's border colour, retaining the 30-pixel minimum and existing tolerance.
- [Architecture markup](../bugs/BUG-20270102-core-button-architecture-markup.md): both failures pin old markup, not broken application boundaries. Update the complete affected class expectations, including later assertions reached after the first failure and report-breadcrumb ordering. The old 44-DIP/pill setters belonged to the retired local `ToggleButton.segment` styles; replace those source-markup checks with Core ButtonStyles inclusion, retired-selector absence and independent navigation-indicator ownership. Runtime geometry/state assertions remain in the smoke tests.
- Preserve the reviewer's `FirmwareSlotExperienceStyles.axaml` text colours without editing that file. Preserve every case and assertion in `SlotStatusKeepsItsMeaningColourOnTheCoreRole`; only its explicit local types and formatting changed.
- Inspection: read the two complete affected architecture methods, the reported smoke-test locations and helpers/callers, current markup, Avalonia 12.1.1 package API documentation, and the scoped diff. `git diff --check` passed. No build, test, verifier, analyzer, formatter, commit, push or publication ran.
- Scoped Polytail: `PASS-WITH-HUMAN-GATE` for static review only. Build/analyzer execution, the affected UiSmoke and Architecture tests, and the earlier visual/default-weight gates remain outstanding. The earlier frozen patch hash does not identify this corrected snapshot.
- Corrected 13-test-file snapshot: SHA-256 `611800151deb195a633f3b0d40bb6f3f47611dc25e0f8454d2dac1cabd85a9fe` over sorted repository-relative path names and file bytes, each followed by NUL. Scoped test source size: base 4,798 lines, current 4,717 lines, net -81; these totals include the pre-existing C3 patch and are not this correction session's delta. No production file was edited in this correction session.

#### Final diagnostic checklist

Locations below refer to the owner's original diagnostics, before the edits shifted lines. Each row was rechecked by source inspection; it is not a compiler/test result. `XamlControlStyleContractTests.` is abbreviated as `Xaml.` in this table.

| Original file/location | Diagnostic | Local correction |
| --- | --- | --- |
| ShellBarBackButtonStateTests.cs(122,26) | CS1503 | Compare the ring Color with an attached adorner border brush Color. |
| ShellBarBackButtonStateTests.cs(122,32) | CS1503 | Remove the incompatible BoxShadows operand. |
| ShellBarBackButtonStateTests.cs(148,14) | IDE0062 | Make AssertState static; it uses only parameters and static helpers. |
| ShellBarBackButtonStateTests.cs(3,1) | IDE0005 | Replace the unused Presenters import with the used Primitives import. |
| Xaml.Buttons.cs(203,25) | xUnit2032 | Use IsType with exactMatch false. |
| Xaml.Buttons.cs(204,25) | xUnit2032 | Use IsType with exactMatch false. |
| Xaml.Buttons.cs(356,62) | CS8820 | Allow the predicate to capture reveal; retain the template-parent constraint. |
| Xaml.CoreButtons.cs(102,36) | IDE0055 | Expand the Window initializer. |
| Xaml.CoreButtons.cs(102,38) | IDE0055 | Place Content on its own indented line. |
| Xaml.CoreButtons.cs(102,56) | IDE0055 | Place Width on its own indented line. |
| Xaml.CoreButtons.cs(102,69) | IDE0055 | Place Height on its own indented line. |
| Xaml.CoreButtons.cs(103,86) | IDE0055 | Put the initializer terminator on its own line. |
| Xaml.CoreButtons.cs(114,33) | xUnit2032 | Use IsType with exactMatch false. |
| Xaml.CoreButtons.cs(115,33) | xUnit2032 | Use IsType with exactMatch false. |
| Xaml.CoreButtons.cs(116,47) | CS1061 | Cast button.FontWeight to int; retain the strict less-than comparison. |
| Xaml.CoreButtons.cs(116,76) | CS1061 | Cast FontWeight.SemiBold to int. |
| Xaml.CoreButtons.cs(137,33) | xUnit2032 | Use IsType with exactMatch false. |
| Xaml.CoreButtons.cs(138,33) | xUnit2032 | Use IsType with exactMatch false. |
| Xaml.CoreButtons.cs(18,5) | IDE0022 | Give CoreButtonFrame a block body. |
| Xaml.CoreButtons.cs(71,32) | IDE0055 | Expand the Window initializer in the retained reviewer test. |
| Xaml.CoreButtons.cs(71,34) | IDE0055 | Place Content on its own indented line. |
| Xaml.CoreButtons.cs(71,52) | IDE0055 | Place Width on its own indented line. |
| Xaml.CoreButtons.cs(71,65) | IDE0055 | Place Height on its own indented line. |
| Xaml.CoreButtons.cs(72,82) | IDE0055 | Put the initializer terminator on its own line. |
| Xaml.FirmwareSlotExperience.cs(111,9) | IDE0008 | Declare XElement explicitly; also declare the parsed XDocument explicitly. |
| Xaml.FirmwareSlotExperience.cs(55,16) | IDE0059 | Remove the unused buttonStyles read; retain AssertCoreButtonIncludes. |
| Xaml.FolderButtons.cs(4,1) | IDE0005 | Remove the unused Presenters import. |
| Xaml.FramelessIcons.cs(117,25) | xUnit2032 | Use IsType with exactMatch false. |
| Xaml.FramelessIcons.cs(163,25) | xUnit2032 | Use IsType with exactMatch false. |
| Xaml.FramelessIcons.cs(164,25) | xUnit2032 | Use IsType with exactMatch false. |
| Xaml.InputLayout.cs(5,1) | IDE0005 | Remove the unused Presenters import. |
| Xaml.IssueCards.cs(270,29) | xUnit2032 | Use IsType with exactMatch false. |
| Xaml.IssueCards.cs(4,1) | IDE0005 | Remove the unused Presenters import. |
| Xaml.PrimaryAliases.cs(3,1) | IDE0005 | Remove the unused Presenters import. |
| Xaml.PrimaryAliases.cs(83,64) | IDE0060 | Remove primary and update both callers; retain the existing floating-based state expectations. |
| Xaml.SettingsModal.cs(5,1) | IDE0005 | Remove the unused Presenters import. |
| Xaml.SettingsVersionInteractions.cs(7,1) | IDE0005 | Remove the unused Presenters import. |
| PresentationBoundaryTests.ShellSurface.cs(103) | Architecture failure | Update all affected Core-role markup expectations and the retired local-style contract; retain page isolation, commands and breadcrumb ordering. |
| HostInfrastructureBoundaryTests.LauncherBootstrap.cs(164) | Architecture failure | Expect launcher-icon plus actionIconButton; retain the Bootstrap-owned composition graph assertions. |


### 2027-01-02 UiSmoke failure correction admission

State: local; source pinned to 885427eb3 on feature/1.3.x/c3-core-buttons.
Implementation owner: Codex primary agent (GPT-6); no delegation.
Risk: R1 presentation and test correction. No firmware, byte, range, order,
integrity, profile, support, package, API or schema change.
Outcome: classify the supplied 103 failing cases / 36 methods against the Core
button roles; retain exact assertions and repair lost readability/reachability.
Non-goals: redesign, Core changes, firmware changes, integration or publication.
Owned mutable surfaces: affected Presentation XAML/styles, UiSmoke assertions,
this checkpoint and scoped bug-ledger records. Launcher source remains read-only.
Owner search: inspected Core Theme/ButtonStyles.axaml, ButtonToneTokens.axaml,
ThemeTokens.axaml and NFC MainWindowButtonStyles, FirmwareSlotCard,
MainWindow, OutputDeliveryConfirmationModal, MessageCenterStyles and their
UiSmoke callers. Concept-owner index contains no button/layout owner.
Semantic owners/disposition: reuse Core for role geometry, tones, transitions,
focus and active states; extend-owner NFC fileRevealAction for multiline file
content, NFC local-save Retry for its text action, NFC radio navigation for its
existing focus frame, NFC notification badge for its contrasting caption, and
NFC Build Settings for fitting Vendor above consent. No second role theme or
new application/firmware decision path is introduced.
Acceptance: all 36 methods accounted for; Core expectations exact and sourced
from existing resources where used; B regressions keep their assertions; no
assertion deletion, tolerance increase, skip, or weakened exact type check.
Evidence: supplied c3-failures.md and c3-test3-full.log plus static source review.
Narrow gate: affected UiSmoke methods; final gate: UiSmoke and owner before/after
screen review. Neither is run here: the owner explicitly prohibits builds,
tests, dotnet, network, commits, pushes and branch changes. No passing execution
or screenshot claim is authorized. Changes stay in the current working tree.

#### Method dispositions (static, not execution results)

30 A, 6 B, 0 C. The supplied failing cases remain the red evidence.

| Method | Class | Cause | Local correction |
| --- | --- | --- | --- |
| ThemeTokensResolveFromTheApplicationResourceTree | A | Core and NFC now use separate control/tool border names. | Assert no overlap; retain resource resolution and instance identity checks. |
| RowLayoutIsStableInBothThemes | A | The Core icon is 32 high; the adjacent input stays 34. | Assert each exact height independently; observe the disabled endpoint without motion. |
| ThreeExpandedScriptsKeepVendorAboveConsent | B | 32-high disclosures increase consent space and overflow Vendor by 5 DIP. | Cap expanded consent details at 128 instead of 160; keep the viewport test unchanged. |
| SetupPathPencilIsCompactAndOutsideThePathField | A | Core icon width is 32 instead of 34. | Shift the same 0.5 DIP interval to 32; retain the external-field check. |
| BundlePrimaryNameRemainsEditableAndIndependent | A | The Core frame is RoleBorder and a checked flat disclosure has a selected fill. | Inspect RoleBorder and exact selected/hover resources; retain rename and keyboard behavior. |
| OutputDeliveryModalRemainsEnabledInProductionHost | A | Core has no named PART_ContentPresenter frame. | Inspect RoleBorder and retain the rendered hover-change assertion without animation. |
| LdcStatesKeepOptionalGuidanceAndExistingSemanticCards | A | The reported grey is an enabled danger transition intermediate, not the danger endpoint. | Select reducedMotion before state changes; keep the danger-red and semantic assertions. |
| NoticeMatchesApprovedStatusRowGeometry | B | Retry text is clipped by a fixed icon role; its height/radius also use retired values. | Use a Core text action; retain content-fit/glyph/tooltip tests and adapt exact role expectations. |
| CtrlRamBuildSettingsMatchesApprovedA3T2Reference | A | Core closes at 32 and no longer forces Medium weight on version choices. | Expect 32 and Normal for the two choice controls; retain input weights and geometry checks. |
| HistoryTrashDeletesOnlyTargetAndPersists | A | Core trash bounds are 32 square instead of 36. | Expect 32 square and compute the measured center at 16; retain deletion/persistence checks. |
| RunReportsShowsDirectListAndFullWidthNavigation | A | Core horizontal padding and regular weight make the English import action 126 wide. | Expect 126 with the original tolerance; keep table and navigation fit assertions. |
| SettingsConfigWithoutCatalogCaptureShowsFlatSelectedChild | A | Core active flat selection replaces the old template selection bar. | Assert the actual RoleBorder selected-fill color. |
| SettingsParentsShareExpansionAndChildrenKeepKeyboardNavigation | A | Core flat children use fill, no internal border, and an external focus ring. | Assert actual fills and attached focus ring; expect the borderless 28 DIP text offset. |
| SettingsScriptsCaptureUsesCatalogDataAndApprovedRoles | A | Core drag-handle height is 32 instead of 34. | Expect 32; retain row height, metadata, alignment and viewport checks. |
| TrashContextsCapture | B | A local enabled glyph brush masks the Core danger hover/press colors; disabled reads also race motion. | Bind TrashIcon to its parent foreground; retain exact resource identities for every state. |
| BackButtonAndHomeCrumbHaveNoFrameAndFillOnHover | A | Exact color assertions read the 120 ms Core transition. | Select Core reducedMotion; keep every color, frame and focus-pixel assertion. |
| DisabledBackButtonOnlyChangesTheArrowColour | A | The arrow is sampled before its disabled foreground transition finishes. | Select Core reducedMotion; keep the exact disabled arrow color. |
| SystemActivitySelectionsPreserveNavigationAndHistory | B | Unsupported radio navigation gained a redundant focus adorner and lost its frame. | Restore the NFC radio focus/frame contract; keep this test unchanged. |
| VersionChangeShowsProgressUntilCompletion | A | The named local presenter and opaque disabled fill were retired. | Inspect RoleBorder, exact transparent fill and disabled foreground identity without motion. |
| CoreTextAndIconRolesOwnAllInteractionStatesAndDefaultWeight | A | The role state test samples transition starts. | Select Core reducedMotion; retain all endpoint, focus and default-weight checks. |
| EventBufferFormatReferenceGeometryRendersInBothThemes | A | The explicit 24-wide remove action now has Core height 32. | Expect 24 by 32; retain chip visibility/fit and danger-color checks. |
| FirmwareSlotBrowseSelectorUsesSharedOpticalCenterAcrossThemesAndBreakpoints | A | The brush transition produces an immutable intermediate. | Select reducedMotion before changing enabled state; retain exact SolidColorBrush checks. |
| FirmwareSlotCardKeepsApprovedResponsiveFactGeometry | A | Core fixes Height and MinHeight, rather than MaxHeight. | Assert exact Height=32; retain both measured bounds and layout checks. |
| FolderActionsStayFramelessAcrossPagesAndInputStates | A | Hover reads an intermediate fill alpha. | Use reducedMotion in the shared endpoint helper; retain exact Core state resources. |
| FolderButtonsShareIconSizeAndLocalizedTooltips | A | Danger hover/disabled checks run during Core transitions. | Use reducedMotion on the test host/helper; keep exact resource and localization checks. |
| MessageCenterActivityReferenceGeometryMatchesInBothThemes | B | Removing the non-Core radio frame moves its content left by 2 DIP. | Restore the 2 DIP radio frame; keep the approved axes test unchanged. |
| OutputDeliveryConfirmationUsesOneAccessibleSharedModal | A | The exact class string now includes actionPrimary. | Update the complete expected class string. |
| PrimaryActionsRenderSharedRoleStates | A | Exact fill assertions sample transition starts; disabled text-role fill is Transparent. | Use reducedMotion and exact Core transparent disabled fill; keep all states. |
| ScriptInterpretersStructureRetainsMetadataAndAddsPathRecovery | A | Core owns height, so there is no local Height attribute. | Assert absent local Height and present icon role; retain exact local width. |
| SelectorWrappedTitleAndFilenameKeepReadableGaps | B | Core MaxLines=1 plus fixed height truncates long file content. | Allow automatic file-action height and unlimited untrimmed wrapped content; keep the test unchanged. |
| SettingsReferenceTokensAndInternalColumnsAreLocked | A | The helper only reads the first of several matching radio styles. | Read the last effective Height and FontSize setters across all exact matching styles. |
| SettingsVersionReferenceGeometryMatchesInBothThemes | A | The top Core action is 4 DIP shorter. | Move downstream exact Y anchors up 4 DIP; preserve dimensions and tolerances. |
| SettingsVersionSourceAndNotesRespectTransactionsAndViewport | A | The checked fill is sampled during release from the pressed state. | Observe the exact selected endpoint without motion and with the pointer away; retain transactions and viewport checks. |
| SharedThemeTokensHaveUniqueDefinitionsAndOwnMigratedViews | A | Two NFC definitions lost their final consumers. | Remove only the two unused definitions in both themes; keep the unused-token assertion unchanged. |
| SlotStatusKeepsItsMeaningColourOnTheCoreRole | A | All seven failures reach the disabled foreground assertion while transitioning. | Use reducedMotion; keep all seven semantic colors and checked/disabled assertions unchanged. |
| VersionRowsRenderSharedSecondaryStates | A | Transparent disabled fill differs exactly from the alpha-zero accent rest brush. | Expect Core Transparent and stable endpoint states; retain exact text and frame checks. |

Additional visible regression found outside the 36 methods: the active diagnostic
count inherited its action foreground on the danger-red badge. Its caption now
uses Core PrimaryLabelBrush. No rendered badge-color assertion was available in
the supplied failures; before/after inspection remains required.

Bug ledger: BUG-20270102-core-button-transition-observations,
BUG-20270102-core-button-vendor-viewport, BUG-20270102-core-button-file-wrap,
BUG-20270102-core-button-retry-content, BUG-20270102-core-button-radio-frame,
BUG-20270102-core-button-trash-hover, BUG-20270102-core-button-diagnostic-badge,
BUG-20270102-core-button-stale-smoke-contracts.

Changed styles/animations: no production motion removed. Core brush transitions
remain 120 ms; endpoint tests use Core's existing reducedMotion selector. Removed
only the TrashIcon enabled brush override and the redundant radio adorner;
restored the non-Core radio frame/radius. No copy of Core's button theme was added.
The filename exception extends the existing fileRevealAction because full file
content must be readable; Core still owns its tones, frame and focus states.

Prior visual audit statements above describe their original patch. This local
correction supersedes the removed-radio-frame and file-content statements only;
the earlier no-IsDefault/default-weight limitation remains open.

#### Static local review checkpoint

Task base: 885427eb3. During final inspection, another process created snapshot
commit 6ddef652b (message: "wip: snapshot of the UiSmoke failure fixes while they
are in progress"). This runtime executed no commit, push, fetch or branch change
and did not undo that snapshot. The table above describes the complete local
file result against the original task base, including the snapshot and residual
working-tree changes; it is not an integration or publication claim.

Source/test patch SHA-256: `b377071e16df0dcef8fef7f4e62c04790b03bec2ef30ebfe2aad72180f0de4e1`
over sorted changed source/test repository-relative paths and bytes, each
followed by NUL, against the task base. Reviewer: Codex primary agent, author
self-review only; no independent or executed review is claimed. The complete
task diff contains 33 source/test paths. The eight new bug records were included
in the external snapshot; the final checkpoint and comment cleanup remain local.

Inspection: reviewed role definitions, current callers and the scoped diff;
parsed all 6 changed AXAML files; reconciled all 36 supplied method names
against the disposition table. `git diff --check 885427eb3` and working-tree
`git diff --check` are clean. Inspection is not a compiler, analyzer, verifier,
test or rendered result. Existing frame/brush checks moved into CoreButtonFrame
or AssertBrush still execute their exact assertions; no case, assertion
requirement, tolerance or skip was removed/weakened.

Production source size (tracked nonblank src/**/*.cs and src/**/*.axaml):
task base 138,301, local 138,295, net -6. No production C# was changed.
Byte/range/order/integrity/support, Domain/Application contracts, profile/schema,
package pins and Core source are unchanged. Existing Core owners are reused;
NFC content exceptions remain in their existing presentation owners.

Scoped Polytail: PASS-WITH-HUMAN-GATE for static author review only. Required
remaining evidence: affected UiSmoke execution (including all supplied cases
and shared content consumers), compiler/analyzer checks, exact-patch independent
review where required for integration, and owner approval of complete before/
after Light/Dark, English/Traditional Chinese screens and interaction states.
This runtime performed no build, dotnet, tests, verifier, network, commit, push,
branch change, integration or publication. The supplied failures are prior red
evidence at their recorded source, not a new run on this patch. This checkpoint
is not integration-ready or an assertion that all 103 cases now pass.

## Corrections after the screen comparison (2027-01-02, Claude)

These replace the statements above that they contradict.

- Red is only for actions that discard, clear, delete, remove or restore defaults. The Hex Editor "Choose output" and the two AB same-TP choices are accent actions: they write a new file or pick one input. "Restore defaults" stays red because it replaces the draft values.
- The edited-blocks count is not a Core role. Its caution ring marks unsaved edits, and it keeps the 1.3.x style.
- Core roles are 32 high with 14 px side padding. The file name on an input card keeps its 22 px minimum height, and "Details" keeps its left edge, its 2 px padding and its 11 px text.
- Setup glyphs keep their old sizes: close 18 px, edit location 16 px. The shell back arrow keeps font size 18.
- The Find ASCII glyph is grey while the search box is empty: the command is disabled, and the role shows it.
- The branch changes three files under `src` with C# code: one class name in the Setup window and two renamed tool tokens.

## Corrections after the Claude review (2027-01-02, Claude)

- Core cuts every TextBlock logically below a role button to one line. That includes tooltip and flyout content. One application style in `MainWindowButtonStyles.axaml` wraps them again. Core should own this rule.
- The toolchain candidate button shows a path above a version, so it takes an automatic height.
- A button with no Core role (cards, data rows, output layout parts) keeps the project template and no focus adorner. The style names those classes one by one, so a button inside a framework template keeps its own theme.
- The narrow Merge issue toggle is its own Button type and now uses `actionPrimary`.
- The main window carries `reducedMotion` while the setting is on, so no role button fades.
- The full UI test suite takes about 30 minutes on the laptop: 3785 passed.

## Corrections before the owner review (2027-01-02, Claude)

- The floating Build button uses the neutral floating role, not the filled primary one. Its arrow stays accent while enabled.
- A selected Settings sub-item shows the same left bar as the other rows. Its row starts at the sidebar edge.
- Open in Core: there is no unselected button role with an accent frame. The floating modifier ignores the button tone.
- Bug ledger: BUG-20270102-core-button-filled-build, BUG-20270102-core-button-sidebar-mark.
