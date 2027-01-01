# Changelog

All notable changes to NVT FW Combiner are documented here. The project follows Semantic Versioning and the Keep a Changelog section model.

Released entries describe the state at publication. For current future-version
assignments, use the [canonical roadmap](docs/architecture/nfc_roadmap.md).

## [1.3.0] - Unreleased

### Summary

You can now try Standard Merge and CtrlRAM Replace on NT51925, and Standard Merge on NT51928BT. Normal AB Merge saves a separate TP file alongside the FlashCode. NT51951 AB Merge now accepts an optional LDC BIN. On NT51950 and NT51951, Standard Merge pastes the TP BIN over the DP BIN in its TP area. Without LDC, NT51951 Standard Merge still accepts a 256 KiB DP BIN. NFC now warns about its size.

Standard Merge now fills the areas that no input writes with `0xFF`. On several ICs, 1.2.1 used `0x00` there, so the output bytes differ from 1.2.1 (item 24).

Standard Merge and AB Merge now recognize INX footers on input files. In Desktop, a checksum32 footer can turn on Append footer automatically. On NT51919, NT51929 and NT51932, the optional A code only file now uses the selected fill byte in the customer area.

Desktop now shows where each input goes in the output. You can open an input error in a read-only Hex view when its location is known.

General Merge is now called Customized Merge. Update command-line jobs to use `customized-merge` with explicit mappings. Desktop can save a 3.0 Saved Rule with the global scripts you want to skip. The command line can build from the rule and reports which scripts it skipped. Scripts that run still need your consent for each build. Recreate 1.2.1 rules in the 3.0 format or use explicit mappings. General Replace has been removed. Existing run reports remain readable.

Install the complete 1.3.0 package. The 1.2.0 and 1.2.1 updaters reject the new license file path. Each portable folder now has its own update settings. Setup lets you check an unavailable update source again.

### Product changes

#### 1. NT51925 can be used for experimental builds

- Before → After: 1.2.1 could not build NT51925 images. Standard Merge and DP/CtrlRAM Replace now accept NT51925, including Common FW 1.x and 2.0.0 or later. NFC selects the layout from the firmware version and chip count. Common FW 1.x Cascade also allows replacing the S0 CtrlRAM.
- Affected: NT51925 Standard Merge, DP/CtrlRAM Replace, IC selection and Support Matrix.
- Support status: Experimental. This change does not certify NT51925 for production use.
- Compatibility: NT51925 output names always include `_UNVERIFIED`, and a custom output file name is refused. For Common FW 2.0.0 DP/CtrlRAM Replace, the chip count comes from the Base BIN.
- Verification: Tests cover layout selection, chip count, replacement and the filename marker. One Common FW 2.0.0 Standard Merge case compares the entire BIN with a reference output.
- Limitations: The Common FW 2.0.0 replacement comparison allows differences in four CRC words. Other combinations lack equivalent reference comparisons. Check the output before production use. AB Merge is unavailable for NT51925. The nine NT51925 combinations have no 1.2.1 comparison because that version cannot build them (comparison record `RP-1.3.0-02`).

#### 2. Output layouts are easier to inspect

- Changed: CtrlRAM Replace is now named DP/CtrlRAM Replace in Desktop, CLI messages and reports. This rename adds no Initial Code or LDC merge operation and leaves the layout unchanged.
- Before → After: The output layout replaces the coverage bar and popup. It shows the main input areas and where each one lands in the output. Select an area to see its details below the row. You can zoom in on CtrlRAM and switch banks.
- The NT51923 multi-chip layout now shows both DIFF CtrlRAM regions. Both use the same DiffDLM file.
- The NT51951 output layout names the LDC areas in AB Merge and Standard Merge. The AB layout also labels the DP areas before and after TP in both banks. With two TP ICs, Standard Merge still shows the 4 KiB page between its two LDC areas as DP. This changes the display, not the output bytes.
- The CtrlRAM Replace verification notice now has an opaque background so you can read it over the page.
- Selecting an area used to dim the text in other rows. Now only the background fades. Addresses in rows with conflicts are easier to read, and keyboard focus is easier to see.
- In Customized Merge, overlapping mappings now show every source in Output Layout. An invalid address or length can leave the last valid ranges on screen with their file names. Changing the source file or removing a row clears those old ranges.

- Affected: Merge and CtrlRAM Replace output layout displays.
- Support status: No additional IC is certified by this display change.
- Compatibility: Inspecting or expanding the layout does not edit the BIN. A failed file inspection clears the previous layout.
- Verification: Existing display and interaction tests cover layout groups, positions, bank selection and stale-layout removal.
- Limitations: A visible layout does not mean you can build with a rejected mapping. Correct the highlighted range first.

#### 3. Input problems show the file and location to check

- Before → After: Desktop now groups blocking input errors in Issues. In Customized Merge, also check the mapping rows for errors. Select a byte location to open a read-only Hex view. Merge shows each warning separately when you confirm the output.
- In a wide window, Merge shows Issues beside Build. In a narrow window, it moves Issues to the bottom. An expanded issue stays open through refreshes and language changes until the issue clears.
- When Issues explains an error, the input card shows a red Error marker and the layout shows a count. An AB chip-count mismatch counts once across DP_AB, TPA and TPB. Errors without an Issues entry keep their explanation on the card.
- A short input message identifies the blocked step and its planned output range. A CtrlRAM Base size error shows the actual and allowed lengths. Desktop explains minimum Common FW requirements in the selected language.
- Input cards, Issues, Build settings and reports now explain the problem, show the relevant file, value or range when known and suggest a next step. A marked AB version location opened from Issues is labeled Read only.
- Build settings used to list every output name when one was invalid. It now identifies the rejected name and whether it belongs to the main output or the additional A FlashCode. A general warning names the input to check. Point to the warning to see its diagnostic code when available.
- In Customized Merge, a rejected range used to leave inspection unfinished with a Retry prompt. Inspection now finishes and shows the range to correct. Browse and Remove stay in place when a message makes a source card taller.
- CtrlRAM inputs selected before the Base BIN now wait for it. A Merge card waiting for TP explains whether it needs the Common FW version or the IC count.
- If another program locks the output file, Standard Merge and Customized Merge report the write failure. For an exclusive lock on an existing output, the CLI now returns exit code `1` instead of `70`. Close the file and try again.

- Affected: Merge and CtrlRAM Replace inspection, issue lists and output confirmation.
- Support status: Error reporting does not change which ICs can be used.
- Compatibility: Opening an issue location does not modify its source file. File names retain underscores, and short BIN messages name the affected input.
- Verification: Existing tests cover issue grouping, source locations, Hex navigation and confirmation warnings.
- Limitations: A problem without a known byte location cannot offer a Hex location.

#### 4. Builds stop when selected files have changed

- Before → After: A file could change on disk after selection while the screen still showed its earlier inspection. Standard Merge, AB Merge and CtrlRAM Replace now check the selected file's length and SHA-256 before writing output. Changed or unreadable inputs are identified and must be selected again. If one input cannot be read, other readable inputs remain available, reducing unnecessary reselection.
- When you use the same file path for more than one input, Build now reads it once for this check and compares the result with each selection.
- Affected: Standard Merge, AB Merge and CtrlRAM Replace in Desktop and the command line.
- Support status: Available ICs are unchanged.
- Compatibility: Select the file again to accept its new contents. Clearing AB Merge or changing CtrlRAM inputs also invalidates the previous preparation, so an older result cannot replace the new state.
- Verification: Existing tests cover changed and unreadable files, retained readable inputs, clearing AB preparation and changing CtrlRAM context.
- Limitations: Customized Merge warns if a selected file changes or becomes unreadable. Build uses the previously accepted contents. Select the file again to use its new contents.

#### 5. Firmware information can be read when the end marker has moved

- Before → After: Firmware information could be unreadable when the expected TP end-marker position did not contain the marker. NFC now checks the permitted TP area for a valid marker when the expected position misses. This allows firmware information to be read for those inputs instead of failing solely because of the old position.
- Affected: Reading TP information when the end marker has moved within the permitted TP area. NT51950 and NT51951 Standard Merge can build with such a TP input and show a warning. A moved marker never permits a version edit, and CtrlRAM Replace can refuse such a Base.
- Support status: Finding a marker does not certify a new IC or firmware layout.
- Compatibility: Multi-chip and NT51925 CtrlRAM builds now accept version edits when the version fields are writable. The search stays within the permitted TP area. Inputs without one valid, unambiguous result are refused where that information is required.
- Verification: Existing tests cover fallback positions, missing or ambiguous markers, bank-specific reads and refused version writes.
- Limitations: A readable version alone does not mean that an otherwise unsupported image can be built. A version edit is still refused when the marker was found only at a moved position.

#### 6. AB Merge saves the TP file in the output folder

- Before → After: Every normal AB Merge now also saves a TP file named `NT{ic}_TPFW_A_{tp-a}_B_{tp-b}_{date}.bin`. It contains TP A and TP B in their AB positions, with the rest filled with `0xFF` by default. Saving this file does not change the main FlashCode.
- An input copy with the same name as the TP output now receives a suffix, so both files can be saved in the bundle. With `--loose-files`, the CLI lists the TP file alongside the primary output. The report records both output hashes.
- On NT51919, NT51929 and NT51932, the optional A file used to copy the customer area at `0x6000`–`0x6FFF` from the DP AB BIN. Select Also export A code only in Desktop or use `--include-a-flashcode` on the command line. The A file now fills that area with `0xFF` by default, or the byte you choose with `--fill`. This can also change the A file's optional checksum footer. The rest of its data, the main AB FlashCode and the separate TP file are unaffected by this correction.
- Affected: Normal AB Merge for every available IC, in Desktop and the command line. Both now default to an output folder named after the FlashCode, containing the FlashCode, TP file and copies of the selected inputs. On supported builds, `--include-a-flashcode` adds an A FlashCode to the folder or beside the loose files.
- Support status: Available ICs and Dummy DP availability are unchanged.
- Compatibility: An explicit Dummy build defaults to a single file. The CLI creates the folder in the current directory unless you specify `--bundle-parent`. An existing output folder receives a numbered sibling. Use `--loose-files` for separate files. A normal build requires this option when you specify `--output`.
- With `--loose-files --include-a-flashcode`, the CLI writes the A FlashCode last. If that write fails, the CLI now prints `Status: Build partially delivered` and exits with code `1`. The main FlashCode and TP file remain on disk.
- Verification: Tests cover the A file's customer area and separate checksums for the two FlashCodes. They also cover naming, output destinations and complete TP outputs compared with explicit Dummy builds. These comparisons do not provide an independent TP-firmware reference output.
- Limitations: The TP file does not replace the normal DP image. The run report still needs to be saved separately.

#### 7. Automatic filenames use the computer's local date

- Before → After: Automatic BIN and bundle names used the UTC date, which could show the previous day just after midnight locally. They now use the local date of the computer running the build. The filename date therefore matches the day you see on that computer.
- Affected: Automatic output names, bundle folder names and the report's recorded date source.
- Support status: Available ICs are unchanged.
- Compatibility: Firmware bytes are unchanged. Automation that expects a UTC date in an automatic name must account for the local date instead.
- Verification: Existing naming tests cover the local run date.
- Limitations: The date follows the computer's clock and time-zone settings.

#### 8. The command line offers more build choices and removes General Replace

- Before → After: Use `workflows list` to find CLI workflows, then add `--workflow` with one of the listed IDs to see that workflow's ICs, AB topologies and CtrlRAM slot IDs. General Replace preview and build commands now return an unknown-command error.
- Use `workflows list --workflow ab-merge --ab-topology <token>` to list matching ICs. Omit `--ic-num` when using this filter.
- AB Merge can now warn when a file name or BIN header suggests a different available IC. Check the input and `--profile` before using the output. The warning does not change your selection.
- A successful build could leave an old report beside new firmware and still exit with code `0`. If an I/O or access error prevents replacing an existing `--report` file, the CLI now exits with code `1`. The firmware and old report remain on disk. A failed first report write still returns `0` after a successful build. In both cases, check stderr for `cli.report.failed` and the exit code even if stdout says `Status: Succeeded`.
- Affected: `ab-merge` preview and build accept `--dp-mode dummy --acknowledge-non-tp-ff` in place of `--dp-ab`. Supply both TP files. Dummy DP starts with `0xFF` outside the TP areas by default.
- Support status: The selected IC and Base BIN determine which CtrlRAM banks you can edit. These command-line choices do not certify additional ICs.
- Compatibility: Use `ctrlram-replace` with `--bank a`, `--bank b` or `--bank both` for an AB Base. Omitting the option keeps the default selection. A-only output is unavailable for NT51950 and NT51951; Desktop explains why, and the command line refuses that choice.
- Verification: Tests cover workflow discovery, Dummy acknowledgement, bank selection, version arguments and removed commands.
- Limitations: Only `ctrlram-replace build` can change versions. Supply `--firmware-version` and `--firmware-sub-version` together for a Standard Base. For a selected AB bank, prefix both option names with `a-` or `b-`, as in `--a-firmware-version` and `--a-firmware-sub-version`. Use two hexadecimal digits per value. Omitted pairs preserve the existing versions.

#### 9. Reports, notifications and dialogs are clearer

- Fixed: Starting Desktop with input files it cannot load no longer clears the saved report history.
- Before → After: Clearing history had no confirmation, and some dialogs let Tab leave the open dialog. Clear all now asks for confirmation, and more dialogs keep keyboard focus inside. Report and Saved Rule errors name the affected file when known and suggest what to try next.
- Message Center now uses compact lists for Run reports and System activity. A dot and label show each report's result. Blocking diagnostics have moved from Warnings to Errors. The activity filters show keyboard focus. Debug, Export and Refresh are in the title row. With reduced motion on, text shows when a refresh is in progress.
- A failed DP/CtrlRAM Replace Preview or Build could show a repeated `-replace` suffix in its error report. The report and history now identify the run as DP/CtrlRAM Replace.
- When you save a report in the same Desktop session, NFC refuses to overwrite that run's inputs, Saved Rule or output files. The CLI also checks `--report` against all files it delivered, including the separate TP and A files.
- If Desktop starts with a CtrlRAM slot the Base BIN does not offer, it now shows the error without clearing history or displacing an older report. For an unavailable IC or IC Number, the notice lists the rejected value and available choices.
- NFC used to fall back silently when it could not read preferences or report history. The notice now shows the file name, a Retry button and details above the message. NFC uses default preferences if needed. If history cannot be loaded, open the original report files.
- Messages in Settings and Message Center now explain what went wrong and what to do next. They follow the same format as other NFC messages.
- Build completion appears at the top centre, with Open folder beside the workflow. Report notifications appear above the report window. Notices that need an answer still wait behind open windows.
- Report headers now use the same local time format as history. In Traditional Chinese, Build is labeled 建置 and reports are called 報告. The Appearance switches no longer show English On or Off labels.
- Affected: Report history, Message Center, Build notifications, diagnostics export, Desktop startup and modal dialogs.
- Support status: Available ICs are unchanged.
- Compatibility: Clearing history removes saved history entries, not the generated BINs. Reports now record support and verification status. Older reports still open. Missing details appear as unavailable.
- Verification: Existing tests cover history confirmation, report messages, notifications, keyboard navigation and diagnostics-export failure guidance.
- Limitations: After restarting Desktop, history retains the main output path for overwrite protection. Choose a separate report file to protect the other files from the run.

#### 10. Support Matrix, input details and Hex Editor are easier to use

- Before → After: The matrix exposed several technical status labels and its tooltips could flicker over the pointed cell. It now presents Available or Experimental and positions tooltips clear of the cell. Input details use a single detail entry and show at most three information items per row, and the inspection-failure card can be collapsed. You can review availability and firmware facts with less visual interruption.
- The IC prompt tells you whether the file name or BIN header suggested a different IC. Its buttons name both choices.
- Hex Editor now puts the file name, size and Browse button beside the page title. Point to the name for the full path or select it to show the file in its folder.
- Opening another BIN could replace edits made while it was loading. Hex Editor now keeps your edits and undo history. Save or discard the changes before opening the other BIN again. If a restart through the Launcher fails, closing the reopened window also asks before discarding unsaved Hex edits. Cancel keeps the window open.
- After moving with the arrow keys, applying a change now writes to the highlighted byte. For fills and overwrites, Hex Editor updates the affected differences without rescanning the whole BIN.
- Hex Editor errors now show the file name or entered value, relevant address or byte-count limits and a recovery step. Point to a file error for the full path. An insert blocked by the BIN size limit shows the remaining space.
- Hexadecimal numbers such as `0x17` now show a plain letter x everywhere, not a multiplication sign.
- Affected: Support Matrix, input details, inspection messages and Hex Editor.
- Support status: Simpler labels do not certify previously unverified outputs. Experimental outputs still require checking before use.
- Compatibility: The Support Matrix now includes Customized Merge. Viewing the matrix does not change firmware bytes.
- Verification: Tests cover matrix labels, tooltip placement, input details, the collapsible failure card, editing during a file read and closing after a failed restart.
- Limitations: On a very small screen, a tooltip can still be clipped by the screen edge.

#### 11. Customized Merge can run scripts managed in Settings

- Before → After: Settings now lets you import Python and PowerShell scripts, configure interpreters, reorder global scripts, remove them and set timeouts. Customized Merge can run the configured global scripts after mapping the inputs. Build Settings lets you run or skip each script for that build.
- Saving interpreter paths while the script list was loading could leave you on the interpreter page. NFC now waits for loading to finish, refreshes the list and returns to it. Errors identify the script, interpreter or path to check when known.
- Skipped scripts need neither consent nor an interpreter. The reports for `customized-merge build` and `run` now list skipped scripts even when you skip every configured global script.
- Affected: Settings > Scripts, Customized Merge Build in Desktop, and command-line Customized Merge and Saved Rule builds.
- Support status: Adding or running a script does not certify its output or add IC support.
- Compatibility: Execution needs consent for the exact script contents on each build. On the command line, use `--allow-global-scripts` for consent and `--skip-global-script <name>=<sha256>` to skip an individual global script. A changed output length needs separate confirmation in Desktop or `--allow-script-length-change` on the command line.
- Verification: Tests cover library settings, interpreter errors and recovery, per-build consent, skipping scripts, execution order and confirmation of changed output lengths.
- Limitations: NFC does not bundle script interpreters. Preview, Standard Merge, AB Merge and DP/CtrlRAM Replace do not run global scripts. A 3.0 Saved Rule can remember which configured scripts to skip (item 19). It cannot supply scripts or authorize execution.

#### 12. General Merge is now Customized Merge

- Before → After: Choose Customized Merge on the Desktop home page or Customized in the Merge mode selector. The CLI now accepts `customized-merge preview` and `customized-merge build`. The old `general-merge` command returns an unknown-command error.
- Affected: The default filename changes from `nt51950-general-merge.bin` to `nt51950-customized-merge.bin` for NT51950. Other ICs follow the same pattern.
- Desktop numbers the mappings and renumbers them after a row is removed. It hides range fields until you select a file. It pads addresses with leading zeros when you leave a field. You can swap in a file of the same length or clear the last source. Size and fill errors appear beneath their fields.
- On the command line, a malformed `--mapping` now identifies the row to correct. If Customized Merge fails, the CLI prints the issues even when it also writes a JSON report.
- Support status: A Saved Rule cannot add support for an IC or operation. General Replace rules are rejected.
- Compatibility: Replace `--rule` and `--slot` with `--size` and one or more `--mapping source-start+target-start+length=path` arguments. Unmapped bytes now default to `0xFF`. Use `--fill` or the Desktop Build Settings to choose another value; an explicit `0x00` is preserved. Update automated comparisons for the new workflow and composition identifiers and the AB format source hash.
- Verification: Tests cover manual builds, the default filename and opening older reports from history.
- Limitations: `saved-rule validate` and `saved-rule mappings` only inspect 3.0 rules. `saved-rule mappings` prints the `--mapping` arguments so you can fill in each file path. Use `run` to build. All three commands refuse any 2.0 rule, including those from 1.2.1, with `saved-rule.v2.unsupported`. Rebuild the rule in Customized Merge and save it again.

#### 13. The package updates its bundled tools and uses embedded IC definitions

- Before → After: AB Merge and DP/CtrlRAM Replace used Combiner 1.13.0. The package now bundles Windows x64 Combiner 1.14.0 and the Nvt.Core license. NFC reads embedded IC definitions instead of editable definition files beside the application. Unused flash-map reference documents are no longer included.
- The package and new run reports now use updated capability fingerprints for all 95 combinations of IC, workflow and layout. Older reports keep their original values. Update any automated comparisons of these fingerprints or the checksum of `canonical-capability-policy-v1.json`.
- Affected: The Windows x64 package, AB Merge, DP/CtrlRAM Replace and scripts that compare run reports.
- Support status: The fingerprint update leaves availability, publication and verification decisions unchanged. A new fingerprint alone does not indicate different firmware bytes.
- Compatibility: Changing the bundled Combiner preserved the firmware bytes in the comparisons. The 1.2.0 and 1.2.1 updaters reject the additional license file, so install the complete 1.3.0 package. The new updater accepts both license locations and either `MIT` or `LicenseRef-Proprietary` in a package manifest. This package still declares `MIT`.
- The release manifest now lists both NT51925 DP/CtrlRAM Replace processors and the NT51950 and NT51951 AB Merge processors. The earlier entries are unchanged.
- Verification: Package checks cover the declared contents and licenses. Firmware comparisons cover the bundled Combiner replacement.
- Limitations: Files from an earlier installation do not substitute for the complete new package.

#### 14. Setup and the Launcher explain how to continue after a failure

- Before → After: Setup could show Verified while still checking the update source and leave Install disabled after a failed check. It now shows Verified only when the installation is ready. If the source is unavailable or has changed, select Check again.
- If the location is in use, Setup explains how to choose another folder or resume the earlier installation. Long paths wrap, and you can scroll to the instructions in a small window. Closing Setup during installation or recovery waits for the current step to finish and tells you it is waiting.
- The Launcher could close without explanation. It now shows a message and a Close button when another copy is running, the installation cannot be checked, the package is unusable or the app cannot start. Recovery identifies the folder and the next action. Point to a folder name for its full path or to a failed first launch for technical details.
- If removal of an incomplete installation was interrupted, the next start could require manual cleanup. Recovery now checks the matching version folder for the saved installation record and can usually offer removal again. An interruption while clearing the last temporary folder may still require manual cleanup. 1.2.0 and 1.2.1 have the same defect.
- A managed start could leave the installation in an inconsistent state, and collecting an external tool's output could stall a build. NFC now handles those failures and identifies the failing installation step.
- Affected: Managed application startup, installation diagnostics and builds using external tools.
- Support status: Available ICs are unchanged.
- Compatibility: A managed installation from 1.2.0 or 1.2.1 cannot move to 1.3.0 in place. Use the portable package as described under Upgrade and rollback.
- Verification: Tests cover source rechecks, occupied locations, closing during installation, Launcher messages, recovery and external-tool failures.
- Limitations: These tests do not run an installation or a recovery on a clean machine.

#### 15. Saved reports can be captured as PNG files

- Before → After: Desktop had no command-line capture of a saved report. It now accepts a saved report for PNG capture and returns an exit code indicating the result. You can automate report screenshots without repeating the firmware build.
- Affected: Start Desktop with `--load-report <json-path> --open-report --capture <png-path>`. It closes after capture.
- Support status: Capturing a report does not verify its firmware output or add IC support.
- Compatibility: Capture leaves the firmware unchanged. Use an existing destination folder. Add `--overwrite-capture` to replace an existing PNG.
- Verification: Existing capture tests cover saved-report loading, PNG output and failure exit codes.
- Limitations: This is saved-report capture, not general-purpose automation of every Desktop screen.

#### 16. Standard Merge pastes TP over DP on NT51950 and NT51951

- Before → After: In 1.2.1 the DP BIN determined the output length. Now the output is as long as the longer DP or TP BIN, and bytes that no input fills are `0xFF`. NFC copies the whole DP BIN, then pastes TP bytes over it within the TP area. Standard Merge now uses `0xFF` for blank bytes on every IC.
- Affected: NT51950 and NT51951 Standard Merge in Desktop and the command line. NT51951 also accepts an optional LDC BIN and copies only its declared LDC areas, including `0xFF` bytes. Other DP bytes are preserved.
- Support status: Outputs built with an LDC BIN remain unverified. For NT51951, 256 KiB is no longer a standard DP size.
- Compatibility: Existing reference outputs keep the same bytes. Without an LDC BIN, the LDC change does not alter output. On NT51951, you can still build without LDC using a 256 KiB DP BIN and a valid TP BIN. NFC warns about the nonstandard DP size. With LDC, the TP BIN must declare 1 or 2 ICs and the LDC BIN must cover the required areas. The output must also be long enough to hold all selected LDC areas. AB Merge and Replace keep their existing blank-byte behavior.
- Verification: Tests compare existing reference outputs and cover longer inputs, TP boundaries, LDC areas for each IC count and invalid inputs.
- Limitations: Other DP sizes, longer TP BINs and runs with an LDC BIN lack equivalent reference outputs. Check those outputs before use.

#### 17. NT51951 AB Merge accepts an optional LDC BIN

- Before → After: NT51951 AB Merge refused an LDC BIN. Its normal AB Merge now accepts one and copies the declared primary and additional LDC areas from that file.
- Affected: NT51951 AB Merge, normal and Dummy DP, in Desktop and with `--ldc <path>` on `ab-merge preview` or `ab-merge build`.
- Support status: AB Merge with an LDC BIN remains unverified.
- Compatibility: Without an LDC BIN, AB output bytes are unchanged. The LDC BIN must cover all required areas, and TP A and TP B must declare the same IC count, or the run is refused. AB images in the Desay format do not accept an LDC BIN.
- Verification: Tests compare NFC's output without an LDC BIN plus the declared LDC copies. No independent reference output exists for AB Merge with an LDC BIN.
- Limitations: Check the output before production use.

#### 18. NT51951 shows the LDC version and adds it to the output name

- Before → After: The LDC BIN card showed no version. NT51951 Standard Merge and AB Merge now show `LDC version` as two hexadecimal digits. The default output name adds `L` and that version after the TP version, for example `T2700L80`.
- Affected: NT51951 Standard Merge and AB Merge with an LDC BIN. Desktop shows the version; output names change in Desktop and on the command line.
- Support status: Available ICs and operations are unchanged by this display change.
- Compatibility: Reading and displaying the version does not change output bytes. Without an LDC BIN, the card and output name are unchanged.
- Verification: Tests read the version for 1 IC and 2 ICs, show it in both languages and themes, and check names with and without an LDC BIN.
- Limitations: The version location for 1 IC matches a real sample. The location for 2 ICs is not yet confirmed with a real sample.

#### 19. Desktop and the command line can reuse a 3.0 Saved Rule

- Before → After: 1.2.1 used 2.0 Saved Rules. Desktop now opens, saves and saves copies of 3.0 rules in Customized Merge. The command line builds with `run rule.json --slot tp=TP.bin --slot dp=DP.bin --output out.bin`. A rule stores the IC, output size and fill, and mappings from named inputs.
- You no longer have to skip the same global scripts on every build. In Build settings, uncheck the scripts, confirm the build and save the rule. Cancel leaves the previous choices intact. When you reopen the rule, scripts with the same name and contents start unchecked.
- If a skipped script has the same name but different contents, Desktop asks you to choose again. Check the box to run the changed script or clear it to skip it. The CLI stops even with `--allow-global-scripts`. Review the script in Desktop, confirm your choice and save the rule again.
- `run` combines saved skips with any `--skip-global-script` arguments. A saved skip for a script that is not configured on this computer is ignored and stays in the rule. A skip supplied on the command line must match a configured script and applies only to that run.
- Affected: Desktop Customized Merge, `run`, `saved-rule validate` and `saved-rule mappings`.
- Support status: A Saved Rule cannot add support for an IC or operation.
- Compatibility: Rules store no file paths. Select the matching IC before opening a rule in Desktop, then select its input files. Existing 3.0 rules still open. NFC writes the optional `skippedGlobalScripts` field only when there are skips. Earlier builds that do not recognize this field refuse the rule. NFC does not convert 2.0 rules.
- Verification: Tests cover opening and saving, input assignment, invalid rules, cancelling Build settings, changed and missing scripts and reports with every script skipped. They also compare the complete BIN from `run` with `customized-merge build`.
- Limitations: `run` has the same output choices as `customized-merge build` and no preview. Desktop and `run` refuse rules that list their own scripts. Consent is still required for each build that runs scripts.

#### 20. NT51928BT is available for experimental Standard Merge

- Before → After: 1.2.1 could not build NT51928BT images. Standard Merge now accepts NT51928BT DP and TP inputs, copies the DP BIN and pastes the declared TP area over it.
- Affected: NT51928BT Standard Merge in Desktop and the command line, IC selection and Support Matrix.
- Support status: Experimental; this is not production certification.
- Compatibility: Select NT51928BT explicitly. Its output is marked unverified.
- Verification: Tests cover input checks, DP copying and TP placement with constructed inputs.
- Limitations: No real firmware sample or independent reference output is available. Firmware-owner review is still pending. This does not add AB Merge or DP/CtrlRAM Replace for NT51928BT.

#### 21. Builds can recognize, append or refresh INX footers

- Before → After: Standard Merge and AB Merge used the full input length, including any INX footer. Desktop and the CLI now recognize a footer when the file length, format and method match the IC's rules. They check its value and use only the data before it to select the layout and build the output. A mismatched value blocks the build, even with `--inx-footer off`.
- Desktop input cards show the footer method, date, time and value. A method other than `checksum32` (`0x0`) shows its code with a warning.
- Where the footer option is available, Desktop checks DP first, then TP if DP has no footer. In AB Merge it checks DP AB, then TP A, then TP B. If the first footer found uses `checksum32`, Append footer starts on. Switch it off to omit the footer. Selecting vendor None keeps the automatic choice.
- On the command line, Standard Merge and AB Merge leave the output without a footer unless you specify `--inx-footer <method>`. The CLI warns when the chosen method has not been verified against a sample.
- Customized Merge keeps the entire source file available to mappings. Once the ranges are valid and all required files are selected, the source row shows recognized footer fields. A mismatched value shows no fields. Neither case turns on Append footer automatically.
- In 1.2.1, CtrlRAM Replace could leave an old INX footer after changing the data. DP/CtrlRAM Replace now checks the Base footer and refreshes it with the detected method by default. A mismatched value blocks the build even if you turn the footer off. You can choose another available method or switch off Append footer to save just the data. Cancel restores the opening choices.
- Affected: Desktop Build settings and command-line Merge and DP/CtrlRAM Replace. Use `--inx-footer <method|off>` to choose a method or disable the footer.
- Support status: Only NT51929 Standard Merge with `checksum32` has an independent reference comparison. Other offered combinations remain unverified.
- Compatibility: A new footer adds 16 bytes and marks the file name with `_INX`. Refreshing a Base footer can keep the same length. Even an automatic refresh changes `--output out.bin` to `out_INX.bin`. Build settings shows the final names and sizes, including the separate A FlashCode. The report no longer counts an automatic `_INX` mark as a manual rename.
- Verification: Tests cover input checks, DP and TP priority, Desktop defaults, CLI output, Customized Merge copies, Base footer replacement, naming and a complete NT51929 reference comparison.
- Limitations: The main AB FlashCode and optional A FlashCode each get their own checksum when enabled. The separate TP file gets no footer. A footer does not certify the rest of the image. Check unverified combinations before production use.

#### 22. Standard Merge and AB Merge can override the blank fill byte

- Before → After: Standard Merge and AB Merge used their default blank fill without a command-line override. Their preview and build commands now accept `--fill <0x00..0xFF>`, as Customized Merge already does. For example, `--fill 0x00` fills otherwise blank output bytes with zero. Omitting it uses `0xFF`.
- Affected: Command-line Standard Merge and AB Merge, including Dummy DP and the separate TP file saved by a normal AB build. The TP file uses the selected fill outside its TP areas. For Dummy DP, the CLI warns about a custom fill and shows the actual byte in the acknowledgement message.
- Support status: A fill override does not add IC support or certify the output.
- Compatibility: The override applies to this run's blank output bytes and to the customer area of the optional A code only file on NT51919, NT51929 and NT51932 (item 6). It does not change how empty bytes in an input are detected. AB Dummy names still use `Dummy`. Reports record the selected fill. Replace continues to start from the Base BIN.
- Verification: The change includes complete-output tests for Standard Merge and Dummy AB Merge with default, zero and other fill values, plus invalid-value checks.
- Limitations: This adds no Desktop fill control for Standard Merge or AB Merge. Check outputs made with a non-default fill before use.

#### 23. Portable copies keep their own update settings

- Before → After: Portable copies and the Launcher shared version settings. Each portable application folder now has its own settings for updates. Changing the source in a portable copy leaves the managed installation's source alone.
- Desktop and the Launcher use updated colors. Settings has more compact rows, and empty text boxes have clearer hint text. Point to a heading or use Tab to read its explanation. You can also point to a rejected Toolchain detection result or tab to it for diagnostic codes.
- Event Buffer Format now shows the settings and the TP B start address for each IC and flash capacity together on a card. In a narrow window the addresses move below the fields. Restore defaults and Reload are in the page header.
- Closing Desktop or restarting to switch versions now asks before discarding unsaved Event Buffer Format or Toolchain changes. If you discard a draft during a version change, start the switch again.
- When an automatic check finds an update, Settings > Version opens with the results already found. Installation still needs confirmation. The prompt scrolls into view and closes if the version disappears from the catalog. Changing languages no longer reopens a dismissed prompt.
- Version shows progress during installation, deletion and switching. A failed switch no longer brings back an older version list. Only the active version is labeled Current. NFC identifies settings from another installation, explains when the Launcher needs an installed version and warns before you delete its rollback version.
- Affected: Desktop Settings, portable copies, the Launcher and `version-self-test`. When the command checks automatic sources, it now reports how many passed and warns about unverified sources even if another source works.
- Support status: Available ICs are unchanged.
- Compatibility: Desktop preferences and report history keep their existing locations. If you chose an update source manually in an earlier portable build, select it again in Settings > Version. Managed installations keep their existing version settings.
- Verification: Tests cover separate portable folders, reopening a folder, starting Setup after configuring a portable copy, unsaved changes, update prompts and rollback warnings.
- Limitations: Moving a portable copy to a different folder can require selecting the update source again.

#### 24. Standard Merge fills unused areas with `0xFF`

- Before → After: In 1.2.1, Standard Merge filled the areas that no input writes with `0x00` on NT51917, NT51919, NT51923, NT51926, NT51927, NT51928, NT51929 and NT51932. It now fills them with `0xFF`.
- Affected: Standard Merge in Desktop and the command line on those ICs. The areas are `0x35000`–`0x3BFFF` (NT51917, NT51927 and NT51928), `0x6000`–`0x6FFF` (NT51919, NT51929 and NT51932) and `0x3C000`–`0x3DFFF` (NT51923 and NT51926). A 512 KiB NT51928 output also changes at `0x62000`–`0x7FFFF`.
- Support status: Available ICs are unchanged.
- Compatibility: Output bytes and whole-file checksums differ from 1.2.1 in these areas. On the command line, `--fill 0x00` gives the earlier bytes. Update automated byte comparisons. CtrlRAM Replace keeps these areas as they are in the Base BIN.
- Verification: The comparison with 1.2.1 shows differences only in these areas. NT51928 is not part of that comparison; its reference output changed only in these areas. The reference outputs were updated for the new fill byte. They were derived from the earlier references, not captured again from an external tool. Comparison records: `RP-1.3.0-04`, `RP-1.3.0-05`, `RP-1.3.0-06`, `RP-1.3.0-07`, `RP-1.3.0-08`, `RP-1.3.0-09`, `RP-1.3.0-10`, `RP-1.3.0-11`, `RP-1.3.0-12`, `RP-1.3.0-13`, `RP-1.3.0-14`, `RP-1.3.0-15`, `RP-1.3.0-16`, `RP-1.3.0-17`, `RP-1.3.0-18`, `RP-1.3.0-19`.
- Limitations: Desktop has no fill control for Standard Merge.

### Security

Source BINs remain read-only during composition. Neither importing a script nor saving a skip choice authorizes execution. Each build requires consent for the selected script contents. Scripts run with your account permissions and are not isolated from other files or the network. Run only scripts you trust. The read-only Hex view cannot change an input file.

### Known issues

- NT51925 and NT51928BT remain experimental. NT51925 Common FW 2.0.0 DP/CtrlRAM Replace can differ from its reference output in four CRC words. NT51928BT has no independent reference output and still needs firmware-owner review.
- Available means you can select the operation. Some operations lack an independent reference output. The 1.2.1 comparison also omits ten CtrlRAM Replace cases with AB images and one AB Cascade case across NT51919, NT51929, NT51932, NT51950 and NT51951 (comparison record `RP-1.3.0-01`). The three Standard Merge routes of NT51928BT have no 1.2.1 comparison because 1.2.1 cannot build that IC (comparison record `RP-1.3.0-03`).
- NT51951 builds with an LDC BIN and most optional checksum-footer combinations remain unverified. The LDC version location for 2 ICs still needs confirmation with a real sample.
- NT51950 AB CtrlRAM Replace output can differ from the official postbuild output in 32 bytes, the CRC fields of the A and B banks. Compare with the official postbuild output before flashing. Use the official postbuild flow when you need identical bytes.
- On NT51950 and NT51951, NFC can copy unrecognized trailing data unchanged into the output. A vendor footer in another format can make the DP BIN (Standard Merge) or Base BIN (DP/CtrlRAM Replace) larger than the standard size. NFC can still build with these files. The nonstandard DP size warning (`DP_NONSTANDARD_SIZE_WARNING`) cannot distinguish this case from a supported Display OSD customization. If you see this warning and your BIN is not a customized OSD application, do not flash the output. Remove the extra data or select the correct BIN, and build again. Standard Merge uses only the payload of a DP or TP BIN with a valid INX footer. DP/CtrlRAM Replace recalculates a valid Base footer unless you turn it off (item 21). Both workflows reject a recognized INX footer that does not match the payload, even with `--inx-footer off`.
- NT51925 Common FW 1.x multi-chip CtrlRAM Replace labels two input cards "Normal CtrlRAM". Tell them apart by the target address in each card description. After the build, the report labels the second chip's item "Normal CtrlRAM (Slave)".
- AB Merge can overwrite an earlier TP file without warning when you save separate files (`--loose-files` on the command line). The TP file name contains only the IC, the TP versions and the date. A second build with the same IC and TP versions on the same day uses the same name. Use the default folder output so NFC numbers the new folder, or rename or move the TP file before the next build.

### Upgrade and rollback

When upgrading from 1.2.0 or 1.2.1, use the complete 1.3.0 portable package in a separate folder. The old updater rejects the new license file path. A managed 1.2.x installation cannot move to 1.3.0 in place: the new Launcher opens the recovery window, which offers no action. Close it and use the portable package. Nothing in the old installation changes, so you can keep using it.

Keep the previous application folder, settings, rules and outputs. In a new portable folder, select any manually configured update source again in Settings > Version. Keep earlier copies of rules for builds that cannot read saved script skips.

Update batch jobs that use General Replace, General Merge or Saved Rules. Check comparisons of Standard Merge output (item 24), A code only files, INX footers, report fingerprints and AB source hashes. Check how scripts handle AB output paths, local dates, `_INX` names and exit code `1` for locked outputs, partial delivery or failure to replace an existing report.

To roll back, close 1.3.0 and use the preserved complete earlier installation and its saved settings and rules. Keep newly generated outputs separately. Rolling back the application leaves firmware on the hardware unchanged.

### Downloads and integrity

The Windows x64 portable package is named `NvtFwCombiner-v1.3.0-win-x64.zip` and includes its runtime. Use the complete package and its accompanying SHA-256 checksum list, software component list and build provenance to check the download. A managed installation also needs the matching Launcher package.

## [1.3.0-g.5] - Unreleased

### Changed

- Move NFC 1.3.0 development to the `1.3.0-g.5` display identity. The managed identity stays `1.3.0`.

## [1.3.0-g.4] - Unreleased

### Changed

- Move NFC 1.3.0 development to the `1.3.0-g.4` display identity. The managed identity stays `1.3.0`. The `1.3.0-g.2` and `1.3.0-g.3` identities were never tagged.

### Removed

- The unused saved-rule save lifecycle, storage, file service and step editor are removed. `saved-rule validate` and `saved-rule mappings` remain available and also accept 3.0 rules.

## [1.3.0-g.1] - Unreleased

### Changed

- Move NFC 1.3.0 development to the `1.3.0-g.1` display identity. The managed identity stays `1.3.0`.

## [1.3.0-g.0] - Unreleased

### Added

- Start NFC 1.3.0 development with the `1.3.0-g.0` display identity and `1.3.0` managed identity.
- AB Merge builds now save the existing Dummy DP intermediate automatically on routes that permit Dummy DP. Explicit Dummy builds still produce one image. The normal filename override applies to the normal image; the intermediate uses the locked, IC-rule-declared TPFW name described above. Conflicting destinations fail before publication, and the Report records both output hashes.

### Changed

- Input file cards now show at most three information items per row. Narrower cards wrap them to two items per row, then one.
- The IC suggestion prompt now says whether the file name or the BIN header named the other IC, and its buttons name both ICs. A Merge input that waits for the TP BIN now names the TP fact it needs: the Common FW Version (NT51925) or the IC Count (the DP Version on cascade-capable ICs). Firmware bytes are unchanged.
- Customized Merge rules saved with older versions cannot be used for a build: command-line `run` refuses them before execution. Rules are not converted automatically. After upgrading, create and save the rules again.
- Reports now use new composition identity values from the updated built-in data. AB Merge reports that include format information also use a new source hash. Update expected values in automation that compares these report fields.
- AB Merge and CtrlRAM Replace now use the bundled Windows x64 Combiner 1.14.0 instead of 1.13.0. The compared firmware output bytes are preserved.
- The release size limit for `NvtFwCombiner.exe` is temporarily 100,000,000 bytes instead of 80,000,000. The limit can only decrease, and it returns to 80,000,000 bytes after the planned code-size reduction.
- The date in automatic output names and bundle folder names is now the local date of the computer that runs the build. Before, it was the UTC date, so an output made between midnight and 08:00 in Taiwan showed the previous day. Firmware bytes are unchanged. Reports name the date source as the local run date.

### Removed

- The command line no longer offers General Replace preview or build. Existing General Replace commands are treated as unknown commands; update batch jobs that use them.

### Fixed

- AB Merge lists pre-compilation blocking reasons once in Merge Issues, with affected input chips and no Hex navigation. Affected input cards retain their firmware facts and show only the Error marker.
- The "Input size does not match" issue now shows the actual size in bytes and in hex, for example `Actual: 225,281 bytes (0x37001)` for a CtrlRAM Replace Base BIN that is one byte too long. When the input is too short, the same line also shows the required size and the missing bytes. Firmware bytes and Build blocking are unchanged.
- On a CtrlRAM Replace route that accepts only fixed Base lengths, the "Input size does not match" line also lists those lengths, for example `Actual: 262,145 bytes (0x40001) · Allowed: 262,144 bytes (0x40000)` for NT51929 single. NT51950 and NT51951 also accept longer Base files, so their line shows only the actual size.
- CtrlRAM Replace no longer marks CtrlRAM inputs selected before the Base BIN as "Inspection unavailable" or shows "Memory layout unavailable" for them. The output layout now shows "Waiting for Base BIN", and the inputs are checked when the Base BIN is selected. Firmware bytes are unchanged.
- Run hosted UiSmoke as the existing verified three-part partition and rebalance Bootstrap within the same 17 test jobs, preserving exact discovery, coverage and retry evidence under the existing time limits.
- Keep the embedded IC receipt digest in the existing provenance asset, while preserving the required profile and schema bundle digests. Packaging and standalone smoke still compare the persisted digest with the built executable. The added Nvt.Core license file is rejected by installed 1.2.x verifiers, so in-app update to 1.3.0 is unsupported; legacy-verifier package validation no longer gates 1.3.0. Install from the complete new package instead.
- Standard Merge, AB Merge and CtrlRAM Replace now block Build, in the application and in the CLI, before creating output when a selected file no longer matches its accepted length and SHA-256 or cannot be read. Select the file again to use its new content. Customized Merge does not block: it shows a warning when a selected file has changed or cannot be read, and Build still uses the content you accepted earlier. Preview is unchanged.

## [1.2.2]

### Summary

1.2.2 adds NT51925 Standard Merge and CtrlRAM Replace as unverified candidates. You can select NT51925, preview it and build with it, but NT51925 is not a supported IC: no NFC output for it has an owner-approved reference result, and every NT51925 output file name ends with `_UNVERIFIED`. The ten supported ICs are unchanged: firmware output bytes, write ranges, CRC behavior and header behavior stay as in 1.2.1.

- **NT51925 is an unverified candidate, not a supported IC:** Standard Merge and CtrlRAM Replace for NT51925 can run. Their output names carry `_UNVERIFIED` (see Product change 1).
- **Routes without an independent reference result are labeled Unverified:** the Support Matrix, the Merge and Replace panels and the run report say so (see Product change 2).
- **The TP flash map is chosen by Common FW version:** one shared rule now picks the TP flash map and the postbuild profile. NT51925 Standard Merge picks its image map by the same rule. Each of the ten supported ICs still has one map and uses it as before (see Product changes 3 and 4).
- **Installed updaters accept a second license value:** this release still declares `MIT` (see Product change 5).
- **Support Matrix tooltips no longer flicker** (see Product change 6).
- **The package no longer contains the flash-map reference files** (see Product change 7).

Internal and process changes:

- Release comparison tooling (scripts, contracts and their tests) that compares a release candidate with the previous release and with an older reference build is now part of the 1.2.2 source. It is repository tooling. It reads release files, writes nothing to firmware and adds no product code. It adds one development-only Python package (`jsonschema` 4.25.1) for repository tests.
- The release comparison does not compare 11 routes with 1.2.1, because no reference input exists for them. They are 10 CtrlRAM Replace routes that use an AB Merge image and one AB Merge Cascade route, of NT51919, NT51929, NT51932, NT51950 and NT51951. The owner accepted this gap for 1.2.2 only (declaration entry `RP-1.2.2-01`).
- The release comparison does not compare the nine NT51925 routes either. Neither 1.2.1 nor the older reference build can run NT51925, so no earlier output exists to compare with. The owner accepted this gap for 1.2.2 only (declaration entry `RP-1.2.2-02`). This acceptance is not a support approval.
- Two agent instruction files were added: one for taking a new IC from private owner data to a blocked candidate, one for changing the pinned legacy Combiner. They are instructions only.
- The packaging script now treats NT51925 as a candidate without owner-approved reference files, and it refuses to publish reference files for it.
- The automated checks also run on pushes to every minor-line trunk and release branch, so pushes to the 1.2.2 branch are checked.
- The design record for NT51925 is accepted for unverified candidate authoring. Support and release promotion stay gated.
- Repository checks keep the confidential reference files from returning to the source tree. The files stay in the private repository, and a public manifest identifies each one by size and SHA-256. Git history and earlier release packages are not changed.

### Product changes

#### 1. NT51925 Standard Merge and CtrlRAM Replace run as unverified candidates

- Before → After: In 1.2.1 NT51925 was not in the Support Matrix and NFC could not write an NT51925 image. Now NT51925 has nine routes (one route is one IC, workflow and input-size combination): one Standard Merge route and eight CtrlRAM Replace routes. The CtrlRAM Replace routes cover Common FW 1.x and 2.0.0 and later, Single and Cascade, and a 192 KiB TP work image or a 256 KiB full flash image. The layouts follow the owner's TP overview and postbuild flow. Two or three chips use the one Cascade layout. NT51925 is offered in the IC lists of Merge and Replace, and you can start authoring, preview and build for all nine routes. Every NT51925 route shows Candidate and Unverified (contract only). Standard Merge names its output like `NT51925_FlashCode_D1234T5678_20261014_UNVERIFIED.bin`. CtrlRAM Replace names its output `nt51925-ctrlram-replace_UNVERIFIED.bin`. A custom file name cannot remove the `_UNVERIFIED` marker. The matrix grows from 85 to 94 routes and from 10 to 11 ICs, and all 94 routes can be authored.
- Affected: Settings, Support Matrix; the IC lists of Merge and Replace; Standard Merge and CtrlRAM Replace for NT51925 only; the `standard-merge` command of the command-line tool. AB Merge, General Merge, General Replace and DP Replace are not declared for NT51925. NT51920, NT51930 and NT51931 stay retired. NT51925 was retired in earlier releases and is now listed again as a candidate.
- Support status: unchanged/support-neutral. NT51925 is a candidate and is not promoted. Candidate means the declarations exist and can run, but no NFC output has been compared with an independent reference output and the owner has not approved support. Contract only means that no owner-approved reference output exists for the route. Each NT51925 profile keeps its three promotion blockers (map, reference result and human review).
- Compatibility: The profiles, families and bundles of NT51923 and NT51926 are identical to 1.2.1. The shared postbuild list and flash-map list only gained NT51925 entries. The Settings overview now counts 11 ICs for the catalog, Standard Merge and CtrlRAM Replace. Saved Rules made with 1.2.1 for NT51923 and NT51926 General Merge and NT51926 General Replace are still accepted. The `standard-merge` command now reads the input that selects the map: the TP file for NT51925 and the DP file for every other IC, as before.
- Verification: Automated tests check that all nine routes are Candidate and Unverified (contract only) and can be authored, that every NT51925 output name ends with `_UNVERIFIED` and cannot be overridden, that the IC lists include NT51925, and that the matrix shows 94 routes and 11 ICs. A command-line test previews NT51925 Standard Merge with a Common FW 1.x and a 2.0.0 TP file and checks the selected map. Other tests run literal 1.2.1 Saved Rule bindings. A comparison with 1.2.1 shows no change in any NT51923 or NT51926 definition file. On 2026-10-10 the host compared the 1.x Cascade and 2.0.0 Cascade layouts with private real firmware images. It checked the end flag position and where each declared region holds data. This is a layout check, not a byte-exact output comparison.
- Limitations: No NT51925 output has an owner-approved reference result, so the outputs are unverified. The release comparison does not compare these nine routes, because no earlier release can run NT51925 (declaration entry `RP-1.2.2-02`). The two Single layouts have only the owner's postbuild flow and no real image. Still unknown: where `.data` lies in the 1.x Single layout, whether a two-chip 2.0.0 Cascade uses all declared DIFF bytes, and what the 2.0.0 ranges `[0x2E660, 0x2E980)` and `[0x2EA80, 0x2F000)` are used for. NFC declares no Project ID region for NT51925. Standard Merge copies the TP prefix `[0x0, 0x30000)` whole, including the content from 0x2EA80. In the 2.0.0 Single layout, `[0x27A00, 0x2A200)` stays unmapped and write-forbidden, because 2.0.0 Single has no DIFF CtrlRAM. The Common FW 1.x Cascade CtrlRAM_S ranges and the vector table have no replacement source in the postbuild flow, so they stay unchanged. A FW 2.0.0 CtrlRAM Replace output differs from the official postbuild output in four CRC words: `[0x1C, 0x20)`, `[0xFC, 0x100)`, `[0x2E99C, 0x2E9A0)` and `[0x2EA7C, 0x2EA80)`. The cause is known: the official postbuild runs the Combiner twice from zeroed CRC fields, and NFC starts from an already postbuilt TP firmware. This is a known difference, not a pass. Promotion still needs independent reference outputs for each Common FW line and topology, an exact write-range audit and the owner's approval.

#### 2. Routes without an independent reference result are labeled Unverified

- Before → After: Before, a route whose evidence was contract-only or missing showed "Defined only", "Needs review", "Contract only", "Missing", "Evidence open" or "Open". Now these routes show "Unverified" (「未驗證」). The Support Matrix status cell shows "Unverified" or "Some unverified". The evidence column shows "Unverified (contract only)" or "Unverified (missing evidence)". The Merge and Replace panels show "Unverified" and one sentence under the output: "This output has no independent Golden result." The run report records the route id, capability fingerprint, publication and evidence of the run, and the output name token `verification=unverified` when the name carries the marker.
- Affected: Settings, Support Matrix; the Merge and Replace panels; the run report. This includes supported routes whose evidence is contract-only today, for example NT51928 Standard Merge. Verified routes keep their text.
- Support status: unchanged/support-neutral. The label follows the declared evidence value. It changes no route's support or evidence.
- Compatibility: Run reports from earlier releases still load. Their capability fields show "Not recorded". The report schema version is unchanged. The `_UNVERIFIED` output name marker applies only to executable candidates with a remaining reference-result blocker, so no supported route changes its output name.
- Verification: Tests check the label for each evidence value, the output sentence in both languages, the report fields and the loading of old reports.
- Limitations: The label does not say why a route has no reference result. See the Support Matrix evidence column and the release notes of the IC.

#### 3. The TP flash map is selected by Common FW version through one selector

- Before → After: Before, the catalog held one TP flash map per IC and found it by IC alone. Now each map entry carries the first Common FW version it applies to (default 1.0.0). The selector takes the entry with the highest version that is not above the input version. This is the interval rule that the postbuild profile already used. CtrlRAM Replace, General Replace and the Memory Layout display all ask the same selector, so they cannot disagree on the map. NT51925 has two entries, Common FW 1.x and 2.0.0 and later, and the chip count picks the layout inside an entry (1 chip: Single; 2 or 3 chips: Cascade). A version below 1.0.0 is refused. An IC with several entries and an unreadable version is refused. The selector never guesses. The NT51925 base firmware now reports its Common FW version because both candidate families declare the end flag. NT51925 Standard Merge uses the same interval rule for its two image maps: the TP Common FW version below 2.0.0 selects the 1.x map, and 2.0.0 or later selects the 2.0.0 map. Both maps have the same regions and operations. When you change the TP file to another Common FW line, NFC selects the map again.
- Affected: CtrlRAM Replace, General Replace, Memory Layout display, NT51925 Standard Merge. The ten supported ICs each have one entry. Only NT51925 has two.
- Support status: unchanged/support-neutral. The NT51925 layouts are candidate data and promote nothing.
- Compatibility: For each of the ten supported ICs, the selector returns the same postbuild profile and the same map as 1.2.1 for Common FW versions 1.0.0 and later. Standard Merge of the ten supported ICs keeps its fixed image maps.
- Verification: Tests cover the loading rules (a repeated version, a null or non-string version, and a lowest entry above 1.0.0 are rejected), the selection, the exact region list of each of the four NT51925 layouts, and the unchanged result for the other ICs. The full test projects of the affected parts passed at the final map change and at the earlier selector change.
- Limitations: A version from a later major line, for example 3.x, uses the newest entry. A warning for this is planned. When the selector refuses a map, the Memory Layout shows an empty layout and does not show the reason yet. NT51925 Standard Merge refuses a TP file whose Common FW version cannot be read.

#### 4. General Replace stops when the TP map is refused

- Before → After: Before, General Replace asked for the TP map by IC alone and went on when none applied. Now it asks the shared selector. If the selector refuses the map and the IC has map entries, General Replace stops with the selector's reason before it reuses any earlier compiled setup. Without a map NFC cannot see whether a mapping touches TP.
- Affected: General Replace for an IC with several map entries. None of the ten supported ICs is affected, because each has one map and keeps it. NT51925 has no General Replace route.
- Support status: unchanged/support-neutral.
- Compatibility: General Replace for the supported ICs behaves as in 1.2.1. The 1.2.1 NT51926 General Replace Saved Rule is still accepted.
- Verification: Tests check the selector refusal and the rule that decides when to stop. No test runs the planner's early return itself, because no shipped IC mixes a map with a missing map.
- Limitations: When only the Base changes, General Replace keeps its compiled setup and does not check it again against the DP regions of a different map. No IC has two maps with different DP regions today.

#### 5. Installed updaters accept `MIT` and `LicenseRef-Proprietary` in a release manifest

- Before → After: Before, the license field of a release manifest had to be `MIT`, and every installed updater and launcher start check refused any other value. Now the field may be `MIT` or `LicenseRef-Proprietary`. The match is exact and case-sensitive. No other value is accepted. This release declares `MIT`, and the packager still writes `MIT`. The LICENSE file and the SBOM are unchanged.
- Affected: Update verification, the launcher start check and the release manifest schema. No screen and no IC or workflow.
- Support status: unchanged/support-neutral.
- Compatibility: The start program that Setup installs first (the Root Bootstrap) accepts both values when it comes from 1.2.2 or later. When it comes from an earlier release, it accepts only `MIT`. An update never replaces it, so such an installation needs a reinstall to start a release that declares the other value. See Upgrade and rollback.
- Verification: Tests cover both accepted values, rejected values and the installed-verifier path. The update and release manifest tests passed.
- Limitations: This change does not alter the license of 1.2.2 or of any earlier release.

#### 6. Support Matrix tooltips no longer flicker

- Before → After: Before, a tall tooltip could open over the cell you pointed at. The window then lost the pointer, closed the tooltip, and opened it again at once, so it flickered. Now the tooltip opens below, above, to the right or to the left of the cell, in that order, on the first side where it fits. It never covers the cell.
- Affected: Settings, Support Matrix cells, all ICs and workflows.
- Support status: unchanged/support-neutral. This is a display change only.
- Compatibility: No data, setting or saved file changes.
- Verification: Tests check the chosen side for every cell position and tooltip size, check that a tooltip never lands on its cell, and check that each matrix cell uses the new placement.
- Limitations: If the tooltip fits on no side, for example on a very small screen, it stays on the side with more room and the screen edge cuts it. It still does not cover the cell.

#### 7. The package no longer contains the flash-map reference files

- Before → After: Before, the portable package carried a flash-map reference tree and a spec workbook. Now the package does not contain them. The release smoke check fails if they return.
- Affected: The portable package contents. No screen, IC or workflow.
- Support status: unchanged/support-neutral.
- Compatibility: NFC does not read these files at run time, so no feature changes. Earlier release packages are not changed and still contain them.
- Verification: The packaging and smoke tests check that the files are absent. Repository checks keep them out of the source tree. When the private repository is not available, the checks compare only the public size and SHA-256 of each file.
- Limitations: The files remain in git history until a separate history rewrite.

### Security

No new executable, update endpoint, network surface or permission is added. The license check accepts one more exact value and keeps every other manifest check. NT51925 routes run through the same planner, staging copies and write-range checks as the supported routes. No write path of a supported IC changes. The package no longer carries the confidential flash-map reference files. The added Python package is for repository tests only and is not part of the portable package. Release admission still requires the owner's approval and the protected `release` environment approval.

### Known issues

- NT51925 outputs are unverified. No NT51925 output has an owner-approved reference result (see Product change 1).
- A FW 2.0.0 NT51925 CtrlRAM Replace output differs from the official postbuild output in four CRC words. The cause is known (see Product change 1).
- When the TP map of an IC is refused, the Memory Layout shows an empty layout without the reason (see Product change 3).
- A Common FW version from a later major line, for example 3.x, uses the newest map without a warning.
- General Replace does not re-check a kept compiled setup against the DP regions of a different map when only the Base changes (see Product change 4).
- Two automated tests of the update manager each failed once and passed when run again. One reported that a second start failed. The other could not delete its test folder because a lock file was still open. No product failure is known.
- The known issues listed for 1.2.1 remain (see 1.2.1).

### Upgrade and rollback

Extract the portable package into a separate directory and preserve existing settings and outputs. Keep the prior stable package for rollback.

- From 1.2.1: install 1.2.2 directly. This release does not test an update over an installed 1.2.1; the release checks the new package itself.
- What changes for you when you update from 1.2.1: you can run NT51925 as an unverified candidate, routes without an independent reference result show Unverified, and the license field and tooltip behave as described above. Settings and saved sessions are unaffected. Saved Rules made with 1.2.1 for NT51923 and NT51926 General Merge and NT51926 General Replace are still accepted.
- From 1.2.0: the CtrlRAM Replace Build Settings Cancel fix of 1.2.1 also applies.
- From an earlier version: the Upgrade and rollback text of every entry in between applies.
- If you first installed NFC with the Launcher published for 1.2.1, install again from the 1.2.2 package. The Setup of that 1.2.1 Launcher installs a start program that accepts only `MIT`, and an update does not replace it. This matters only for a later release that declares a license other than `MIT`. 1.2.2 itself declares `MIT`.

### Downloads and integrity

The Windows x64 portable package is `NvtFwCombiner-v1.2.2-win-x64.zip`. It is self-contained and carries the pre-built profile catalog. The coupled distribution Launcher is published as its separate five-asset set (EXE, manifest, SPDX, in-toto provenance and checksum). Publication requires exact-source protected CI, fresh execution of every applicable owner-certified reference output case against this candidate, package and smoke checks and the owner's approvals; use the published checksums, SBOM and provenance to verify downloads.

## [1.2.1]

### Summary

1.2.1 is the inventory and direction version of the 1.2.x line (owner decision 175): it evaluated the remaining 1.2.x work with independent cross-reviews and recorded the owner's decisions; those reports and decisions plan later versions and change no product behavior. It carries one product fix:

- **CtrlRAM Replace keeps the version you confirm:** a Cancel while Build Settings is still preparing no longer reopens the confirmation, and the next Build writes exactly the firmware version the confirmation shows (owner decision 242; see Product change 1).

Users of 1.2.0 who never press Cancel during that short preparation see no change. Firmware output bytes, write ranges, order, CRC/Header behavior and naming are otherwise unchanged; 1.3.0 remains the user release of the 1.2.x line (owner decision 224).

Internal and process changes:

- Approval scope (R41; owner decisions 233, 244, 246, 247 and 248; ADR 0080 amended): only R3 pull requests (firmware semantics, release, signing and permissions, the governance rules, CI verdict owners and the agents' runtime permission files) need the owner's approval on the `*.*.x` trunks; other pull requests merge after an independent exact-head review record and green required CI. CODEOWNERS now lists exactly the R3 paths. The trunk ruleset requires zero general approvals and no last-push approval, and still requires code-owner review with stale approvals dismissed; `main` and release branches keep one required approval, so a release still needs the owner. A trial on `1.2.x` confirmed both sides: an R0 pull request merged without the owner's approval (#510), an R3 pull request stayed blocked until the owner approved it (#511).
- The `governance / authority` check also runs when a review is submitted, edited or dismissed (decision 225 W1). A failing run from an earlier push still counts until the pull-request event runs again, so the commander still edits the description once after posting a record (decision 248); the fix is planned for 1.2.11.
- The .NET CI report prints each failed or flaky test's first-attempt message and first stack lines in the job log and step summary (decision 243), bounded and escaped; no gate, retry or flaky rule changed.
- `ci` runs on pushes to `main` and `1.2.x` only (decision 215; the retired `1.1.x` no longer triggers it).
- The G0 `gh` wrapper used by the agents' GitHub App (eighth version) passes `gh` output as raw bytes, so Traditional Chinese text survives and cannot hide the token from redaction, and refuses `gh alias` and `gh extension`; the token helper checks its owner, repository and token forms more strictly.
- The public Python Combiner source is pinned as the `third-party/nvt_combiner` submodule for a later behavior comparison (decision 187); it is not connected to a processor and is not in the release package, and the current Combiner remains in use.
- Test fixes: the support-matrix Loading query test runs on a dedicated thread; the General Merge mapping test runs on a UI-thread context (a harness race, not a desktop defect); a stable-launcher handoff flake is recorded as an open bug.
- The `ReplacePresentationViewModel` code-size hotspot baseline rose from 2,211 to 2,263 nonblank lines with owner approval (the Product change 1 fix).

### Product changes

#### 1. CtrlRAM Replace: a Cancel during Build Settings preparation no longer brings back the cancelled version

- Before → After: In CtrlRAM Replace (Standard and AB), pressing Confirm in Build Settings starts a short preparation (a readiness wait, then output naming). A Cancel during the readiness wait used to close the dialog and then reopen it by itself, and a Build from the reopened dialog wrote the cancelled firmware version (the Standard Backup version, or the AB B-bank version) even when you then chose Keep or typed another version, without a warning; a Cancel during the naming wait did not reopen the dialog but left the cancelled version in the current draft. Now a Cancel at any point of the preparation invalidates that Confirm at once: the dialog stays closed, nothing is written, and the cancelled version leaves nothing behind, so a new Build Settings, an AB bank switch or the next Build starts from the version you had before (R12-02 F02; owner decisions 241 and 242).
- Affected: CtrlRAM Replace Build Settings for Standard and AB references, including bundle delivery.
- Support status: unchanged/support-neutral.
- Compatibility: The version write plan, its ranges, mappings, CRC/Header processing, order, output length and naming rules are unchanged; only which version reaches the existing plan after a Cancel changes. A Confirm without a Cancel behaves as before. `ReplacePresentationViewModel.Execution.cs` and `ReplacePresentationViewModel.CtrlRamFirmwareVersion.cs` now need the firmware owner's approval for later changes (owner decision 245).
- Verification: 15 regression tests (8 compare the written version bytes with the confirmation's choice, 2 check that a Cancel writes nothing, 1 checks the restore after a Cancel during naming, 4 cover a new Build Settings and an AB bank switch right after a Cancel) passed in each of three runs; the first 11 fail on the unfixed code and the 4 interleaving tests fail on the first fix; the related UI scope passed 812/812. The independent firmware review rejected the first fix (two interleavings) and accepted the final head (#507).
- Limitations: The tests hold the preparation open with gates; the real length of the preparation window was not measured. On AB the A-bank check compares the FWConfig metadata, not the whole A bank.

### Security

No new external executable, update endpoint, network surface or permission is introduced; the product fix changes no write path. The approval-scope change keeps code-owner review for every R3 path and stale-approval dismissal; the agents' runtime permission files became R3. The G0 wrapper's raw-byte redaction removes a case in which a code page could hide the token. Release admission still requires the owner's approval and the protected `release` environment approval.

### Known issues

- A Settings dialog closed by an IC-mismatch prompt while a Toolchain save runs leaves the saved configuration unloaded and the screen showing unsaved changes; with Event Buffer edits pending, the hidden draft or its confirmation survives until Escape. A fix is planned for 1.2.7.
- The highlight of a selected small Memory Layout slice is hard to see and can overlap its neighbours; a redesign is planned for 1.2.9.
- A superseded General Merge preparation can still replace a newer accepted session at the Application API when two calls share a session; no current caller does so (the desktop serializes preparations, each CLI run uses its own session). It must be fixed before the Customized Merge entry reopens in 1.2.4.
- The stable-launcher handoff test failed once on CI (most likely a transient sharing violation on a freshly copied file; not proven); its record stays open.
- The known issues listed for 1.2.0 remain (see 1.2.0).

### Upgrade and rollback

Extract the portable package into a separate directory and preserve existing settings and outputs. Keep the prior stable package for rollback.

- From 1.2.0: only the CtrlRAM Build Settings Cancel behavior above changes; settings, saved sessions and saved rules are unaffected.
- From an earlier version: the Upgrade and rollback text of 1.2.0 and every entry before it applies.

### Downloads and integrity

The Windows x64 portable package is `NvtFwCombiner-v1.2.1-win-x64.zip`. It is self-contained and carries the pre-built profile catalog. The coupled distribution Launcher is published as its separate five-asset set (EXE, manifest, SPDX, in-toto provenance and checksum). Publication requires exact-source protected CI, fresh execution of every applicable owner-certified Golden output case against this candidate, package and smoke checks and the owner's approvals; use the published checksums, SBOM and provenance to verify downloads.

## [1.2.0]

### Summary

1.2.0 is the user release of the 1.1.x line: users receive 1.2.0 once all 1.1.x development is complete (owner decisions 103, 184 and 189). Its product code is exactly that of v1.1.15 (tag `v1.1.15`); 1.2.0 adds only its version identity, release records and one test-only fix to the scheduling of a Golden test (no shipped code). Firmware output bytes, write ranges, order, CRC/Header behavior and output naming are unchanged from 1.1.15. This entry is a cumulative summary for users who last ran an earlier release. Product change 5 names all 73 product changes of 1.1.0 through 1.1.15 by version and links each version's release notes, which carry each change's full Before → After, compatibility and verification; `CHANGELOG.md` holds the same entries.

Three changes stand out (owner decision 202):

- **NT51929 DP sub-version:** the DP CMI of the Perfect family is read completely, registers `0x16`-`0x18` of CMD1 Page 0, so the DP Version shows the DP sub-version as `Dxx-yy` (arrived in 1.1.2; see Product change 1).
- **NT51950 2-IC public version:** the public NT51950 2-IC AB Code image starts its TP B code at `0x8A000` (arrived in 1.1.6, consolidated in 1.1.10; see Product change 2).
- **NT51950 OSD merge:** an NT51950 AB Code whose DP carries Display OSD merges, keeping every DP byte outside the declared TP and postbuild writes and warning about a possible OSD customization (arrived in 1.1.10, owner-certified Golden case since 1.1.11; see Product change 3).

Main user-visible themes of 1.1.0 through 1.1.15, with the entry to read:

- **Baseline:** 1.1.0 republished the frozen 1.0.8 application as a direct Windows x64 package (see 1.1.0).
- **AB Code:** opt-in Dummy DP (1.1.4), configurable Event Buffer Format recognition (1.1.6), shared NT51950/NT51951 layouts and nonstandard DP sizes (1.1.10).
- **CtrlRAM Replace:** AB Code Flash Bases on Candidate routes (1.1.10, 1.1.11), NT51950/NT51951 Bases that carry Display OSD at any length (1.1.11, 1.1.12), AB Bases decided by NVT markers at the declared end flag (1.1.12, 1.1.13).
- **Firmware information:** shared, prioritized facts with Event Buffer (1.1.7, 1.1.10, 1.1.11), TP SVN (1.1.13), a DP Jira Index of 0 shown as invalid (1.1.14).
- **Memory Layout:** compact overview and interaction (1.1.4, 1.1.6, 1.1.10, 1.1.11); a passive, keyboard-accessible legend that card connectors cross from each slice's true range (1.1.15, replacing the 1.1.14 connectors that stayed clear of the legend).
- **Build, reports and delivery:** report history and navigation (1.1.4), Build settings and source summary (1.1.7), name and Bundle recovery (1.1.9), per-BIN naming (1.1.10), self-validating Build, protected outputs and retryable saves (1.1.12, 1.1.13).
- **Start-up and lifetime:** faster start-up loading (1.1.5, 1.1.12, 1.1.13); bounded close, version switch and start (1.1.13, 1.1.15).
- **Removed or hidden:** the DP Replace experience is removed (1.1.10); Customized Merge/Replace entry points are hidden (1.1.11).
- **Package:** the bundled VC++ Runtime with explicit Runtime selection (1.1.8, 1.1.9) and paths short enough for Explorer's default extraction (1.1.14).
- **Not user-visible:** CI, verification and release automation (1.1.1 to 1.1.3, 1.1.5, 1.1.8, 1.1.13 to 1.1.15).

### Product changes

#### 1. NT51929 DP sub-version: the complete DP CMI is read and shown as `Dxx-yy`

- Before → After:
  - Before 1.1.2, Standard naming for the Perfect family (NT51919, NT51929 and NT51932) could take its DP version from compact-header DPCMI bytes and show `D0200`. Since 1.1.2 it reads only the three CMI bytes at CMD1 Page 0, registers `0x16`-`0x18` (flash `[0x401A,0x401D)`), which gives the intended `D2004` naming.
  - The three bytes carry the DP major (register `0x17`), the DP sub-version (the high nibble of register `0x18`) and the Jira index (register `0x16` and the low nibble of register `0x18`). The DP Version is shown as `Dxx-yy`: DP major, then DP sub-version, in hexadecimal.
  - AB inputs keep their A and B CMI reads at `[0x401A,0x401D)` and `[0x4401A,0x4401D)`.
  - Later refinements in the same line: a Jira Index of 0 is shown as `Invalid (AUTO_PRJ-0)` (1.1.14); the DP CMI sub-field is listed with its exact range inside its DP section of the Memory Layout (1.1.15).
- Affected: Standard Merge naming and the DP Version and Jira facts of NT51919, NT51929 and NT51932. AB Code inputs already read the A and B CMI and did not change in 1.1.2. General workflows have no DPCMI reader.
- Support status: unchanged/support-neutral; no IC, route or mode is promoted.
- Compatibility: Firmware bytes, ranges, CRC/Header behavior and the NT51929 Golden output SHA-256 are unchanged. Only the DP version and Jira facts and the DP token in output names read from the CMI instead of the compact header. The compact `[0x66,0x69)` observations remain historical only.
- Verification: 1.1.2 recorded the DPCMI evidence for the existing path with exact targeted coverage and added the public NT51929 certified input observations (input-only; a non-zero DP sub-version case with DP major `09` and sub-version `01`). Every owner-certified Golden output case, including the NT51929 case, is executed against the release candidate.
- Limitations: The public NT51929 observations are inputs only, not an expected output, and certify no route. The owner checked the complete `0x16`-`0x18` read on real images as a condition of the 1.2.0 release approval (decisions 15, 199 and 206).

#### 2. NT51950 2-IC public version: the TP B code starts at `0x8A000`

- Before → After:
  - Before 1.1.6 every NT51950 AB image used the single-IC TP B position `0x4A000`, while NT51951 already used `0x8A000`. Since 1.1.6 the public (Common) NT51950 2-IC AB Code layout starts TP B at `0x8A000`; the coupled profile offsets and processor declarations follow the selected layout, and the 2-IC applicability is explicit rather than inferred from file size or bank count.
  - 1.1.10 consolidated the Common geometry: NT51950 cascade and NT51951 use a 1 MiB output with `0x80000` banks and TP B at `[0x8A000,0xB7000)`; NT51950 single keeps 512 KiB with TP B at `[0x4A000,0x77000)`. The separate NT51950 exact-two-IC override was removed.
  - 1.1.15 corrected the B-bank CMI of the NT51950 cascade 1024k and NT51951 1024k maps to `flash [0x84016,0x84019)`, one page off before.
- Affected: AB Code for NT51950 (2-IC, cascade) and NT51951, including its Dummy DP path, Memory Layout, run reports and the `dp-b` output-name token of the two 1024k maps.
- Support status: unchanged/support-neutral; the NT51950 cascade configuration is Candidate/contract-only (1.1.6, 1.1.10), the earlier generic Cascade `Supported` identity was retired in 1.1.10, and 1.2.0 promotes nothing.
- Compatibility: Output bytes of the certified 512k Golden cases are unchanged. Compared with a release before 1.1.6, the same NT51950 2-IC inputs build a different AB image: TP B is written at `0x8A000` instead of `0x4A000`, in the 1.1.10 geometry above. Since 1.1.15 the `dp-b` output-name token of the two 1024k maps reads `0x84017`/`0x84018` instead of `0x85017`/`0x85018`; a file name changes only when the two locations hold different values. An explicit AB `--profile` ID now rejects a different detected profile, so use an IC selector for automatic selection (1.1.6). Saved sessions and rules tied to earlier NT51950/NT51951 identities can become stale (see Upgrade and rollback).
- Verification: 1.1.6 recorded configuration, primary-field admission, profile, runtime, report and write-boundary regressions; an earlier development run passed all 25 certified output cases, and every owner-certified Golden case is executed against the release candidate. For 1.1.15 a before/after compiled-plan audit of all six NT51950/NT51951 AB maps showed identical write ranges and processor permissions.
- Limitations: The maps other than 512k have no direct Golden case and rely on compiled-plan equivalence. The owner checked the public 2-IC TP B start `0x8A000` and the 1024k B-bank CMI on real images as a condition of the 1.2.0 release approval (decisions 15, 195, 199 and 206); the check covers these routes and is not extended to other topologies.

#### 3. NT51950 OSD merge: an AB Code with Display OSD merges

- Before → After:
  - NT51950/NT51951 Standard Merge and AB Normal used to reject a DP whose size differs from the standard capacity, which a Display OSD application can cause (for example a 1 MiB DP on the 512 KiB NT51950 single-IC map). Since 1.1.10 the TP location still comes from the declared map, the output length follows the DP, every DP byte is kept except the declared TP and postbuild writes, and the input card, Output Settings and Report show a possible OSD customization warning.
  - 1.1.11 admitted the owner-certified NT51950 single-IC OSD AB case (1 MiB DP, one TP shared by A and B, 1 MiB output) as a Direct Golden case. 1.1.14 made the warning state the actual and expected BIN sizes and appear once in the output confirmation.
  - CtrlRAM Replace also accepts NT51950/NT51951 Bases that carry Display OSD: a 1 MiB single-IC OSD AB Base (1.1.11), any Base length beyond the IC's largest CtrlRAM map (1.1.12), and an NVT marker inside the OSD no longer overrides the declared NVT end flag (1.1.13).
- Affected: NT51950/NT51951 Standard Merge; NT51950 Single and Cascade and NT51951 Single AB Code Normal; NT51950/NT51951 CtrlRAM Replace Bases. The disabled Desay layouts are not reopened.
- Support status: unchanged/support-neutral; the Golden case does not promote a route.
- Compatibility: Standard-size DP, no-DP and Dummy DP, bank staging, CRC/Header and naming paths keep their behavior. A nonstandard DP output has the length of its input, with no padding or truncation, and a missing required range still blocks Build. 1.1.14 changed the warning text only; its detection, threshold and Build blocking are unchanged.
- Verification: The single-IC OSD AB Golden case reproduces identical complete output bytes and asserts the warning and immutable inputs; it is executed against every release candidate, and again for 1.1.15 (item 2 of that entry). The CtrlRAM cases are those recorded in 1.1.11 to 1.1.13.
- Limitations: Only the single-IC OSD case has an owner-certified expected output; other nonstandard-size AB outputs have no independent expected-output Golden case. The owner checked on a real image that an NT51950 AB Code with Display OSD merges, as a condition of the 1.2.0 release approval (decisions 15, 199 and 206).

#### 4. The DP Replace experience is removed (1.1.10)

- Before → After: The dedicated DP Replace UI, CLI, service, profile and package execution were removed. The old CLI preview and build now report `cli.retired-experience` with exit code 64 before any input is read, anything runs or an output or report is created. Shared DP metadata and the surviving General Replace remain, and historical reports and history still load.
- Affected: DP Replace users and automation scripts.
- Support status: removed; 14 DP policy routes were retired.
- Compatibility: The old command is not redirected to General Replace, and no automatically equivalent command exists; a script that called `dp-replace` needs adjusting. Existing files are kept.
- Verification: Regressions cover the public CLI without side effects, a compiler that produces no retired artifact, package materialization and deployment, and the shared behavior and historical data that remain.
- Limitations: None known beyond the missing automatic replacement command.

#### 5. Every product change of 1.1.0 through 1.1.15, by version

- Before → After: Each version below names all of its product changes (their number in parentheses); the linked release notes give each change's Before → After, and product changes 1 to 4 above cover the highlights and the removal in more detail. 1.2.0 adds no change of its own.
  - [1.1.0](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.0) (1): Manual-only Windows distribution.
  - [1.1.1](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.1) (1): Verification and protected release admission.
  - [1.1.2](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.2) (5): Repository document convergence; bounded verification workflow; AB selector context correction; public NT51929 certified input evidence; Perfect-family DPCMI CMD Page authority (highlight 1).
  - [1.1.3](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.3) (6): Isolated CI and exact-source release verification; reliable public-download smoke; mechanical preflight and repeatable test fixtures; reliable CI test fixtures; Windows-focused test scope; proportionate documentation and agent workflows.
  - [1.1.4](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.4) (5): Input cards and validation feedback; Memory Layout; AB Dummy DP; reports, delivery and navigation; release test references.
  - [1.1.5](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.5) (3): Bounded parallel local verification; start-up resource and catalog loading; complete-data workflow refresh with less reconstruction.
  - [1.1.6](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.6) (3): Event Buffer Format configuration and AB layout selection (highlight 2: NT51950 2-IC TP B at `0x8A000`); Memory Layout and firmware input-card interaction; CtrlRAM readiness after external-tool publication.
  - [1.1.7](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.7) (2): Firmware information and Details preference; Build settings output and source summary.
  - [1.1.8](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.8) (5): Report Save failure handling; preserve pre-existing Combiner staging; complete portable Combiner dependencies; more focused development checks; consistent agent and release guidance.
  - [1.1.9](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.9) (2): Recover invalid output and Bundle names; select a verified VC++ Runtime.
  - [1.1.10](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.10) (13): AB Code: selector, Dummy DP, shared banks and TP validation (highlight 2 consolidated); settings: Event Buffer Format editing, reload and missing-file defaults; input cards and information: versions, Details, titles and scroll bars; Memory Layout: overview, interaction areas and merged BIN content; Build settings and delivery: per-BIN renaming, Bundle and file-name recovery; Report, History and message navigation; external tools and the portable package: Runtime selection and staging protection; start-up performance, refresh and run-state isolation; desktop start: Standard, AB Code and CtrlRAM inputs preloaded from the command line; firmware metadata: DPCMI naming and decoupled shared definitions; retired: DP Replace (product change 4); verification, release and development maintenance; nonstandard DP: the complete input is kept, with a possible OSD customization warning (highlight 3).
  - [1.1.11](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.11) (6): Delayed file selections cannot overwrite newer work; Hex Editor keeps accepted bytes and filename together; shared firmware information and visible Event Buffer; correct AB memory overview and CtrlRAM labels; hide Customized workflows until their later release; preserve the full OSD Base during AB CtrlRAM replacement.
  - [1.1.12](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.12) (4): Faster startup loading; a committed output survives an interrupted delivery or report; NT51950/NT51951 CtrlRAM Replace accepts a Base with Display OSD; AB Bases are decided by two NVT markers.
  - [1.1.13](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.13) (8): CLI reports preserve committed outputs and existing reports; save failures are visible and can be retried; Display OSD markers no longer override the declared NVT end flag; navigation, Replace selection and external tool failures are clearer; Build checks every run itself, and long legacy tool paths fail early; TP SVN is shown for TP inputs; faster start-up with a pre-built profile catalog; closing and version switching are bounded and recoverable.
  - [1.1.14](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.14) (6): A redirected local-state folder is named as the reason a save failed; the non-standard DP size warning is specific and shown once; a DP Jira Index of 0 is shown as invalid; controlled errors for invalid arguments, unknown modes and oversized JSON; Memory Layout, TP SVN and start-up focus corrections; the portable package extracts without Windows long paths.
  - [1.1.15](https://github.com/Dennis40816/nvt_fw_combiner/releases/tag/v1.1.15) (3): The Memory Layout legend is passive, keyboard-accessible and easier to read; NT51950/NT51951 AB images declare their DP regions, and the 1024k B-bank CMI location is corrected; a managed Desktop or Launcher start is bounded by one whole-start deadline.
  - Besides these product changes, 1.1.11 admitted the NT51950 single-IC OSD AB Code Merge case as an owner-certified Golden case (highlight 3); the AB CtrlRAM Replace of an OSD Base stays Candidate (see Known issues).
- Affected: The workflows named in those entries; a user upgrading from an earlier release receives them together.
- Support status: 1.2.0 promotes nothing. Each 1.1.x entry states its own support status. Besides the removal in item 4, Customized Merge/Replace entry points have been hidden since 1.1.11 (availability reduced; the underlying capabilities are neither promoted nor removed), and routes named Candidate or contract-only there keep that status.
- Compatibility: The product source is that of v1.1.15. Notes for saved sessions, rules and scripts are in Upgrade and rollback.
- Verification: 1.2.0 changes no product code, so its verification is the release gates on its exact candidate: exact-source CI, every applicable owner-certified Golden output case executed against the candidate, package and smoke checks and the owner's approval. Each 1.1.x entry states the verification of its own changes.
- Limitations: See Known issues.

### Security

No new external executable, update endpoint, network surface or permission is introduced, and 1.2.0 adds no product code. Release admission still requires the owner's approval on the exact release head, and the protected `release` environment approval still gates publication (see 1.1.14). CI evidence contains no firmware payloads and no memory dumps (see 1.1.15).

### Known issues

- On single IC, the NT51950/NT51951 image maps still declare the cascade-only DIFF CtrlRAM region; 1.1.15 only hides it from the Memory Layout. Splitting the region set per topology is a profile change planned for 1.2.x.
- The Memory Layout highlight is a background color only; NFC has no High Contrast palette yet (planned for 1.2.10).
- The corrected 1024k B-bank CMI location has no direct Golden case; the owner's real-image check is its only evidence beyond the compiled-plan audit.
- A selected input file that is renamed, moved, modified or deleted on disk afterwards is not noticed until the selection is inspected again (another file selected in the workflow, an IC, Number or mode change); until then its card still shows Verified with the old path, and Build uses the content read when the file was selected. Select the file again after changing it. A toast and automatic unselect are planned for 1.2.x.
- With only the DP_AB input selected, the AB Code Memory Layout lists adjacent DP ranges as separate numbered rows, can attribute the TP A range to the DP file and shows the internal region `ab-combiner-work` as a content row; the layout is correct once the TP inputs are selected. A fix is planned for 1.2.x.
- AB CtrlRAM Replace routes and the NT51950 cascade AB configuration stay Candidate/contract-only (see 1.1.10 to 1.1.12); independent expected outputs and firmware-owner review are still required for uncovered cases.
- NT51950 AB CtrlRAM Replace can still differ from an owner-built reference in the 32 Header and Header-copy CRC bytes described in 1.1.13; the handling decision is in 1.2.x.
- The first-window time measured for 1.1.14 (about 40 ms later than v1.1.12, accepted by the owner in decision 179) was not re-measured for 1.1.15, and 1.2.0 carries the same product code.
- No formal predecessor comparison was run for this release: the owner waived ADR 0078 and the v0.9.16 milestone comparison for 1.2.0 (decisions 176 and 201) because the comparator lands in 1.2.2 (decisions 167 and 175). All owner-certified Golden cases are executed at the release candidate instead.
- If you change `TMP` or `TEMP` to shorten the legacy tool path (see 1.1.13), restart NFC and the Launcher so they read the new value.

### Upgrade and rollback

Extract the portable package into a separate directory and preserve existing settings and outputs. Keep the prior stable package for rollback.

- From 1.1.15: nothing new beyond 1.1.15; 1.2.0 has the same product source.
- From an earlier 1.1.x or from 1.0.x: the Upgrade and rollback text of every entry in between applies. In particular, saved sessions and saved General Merge and General Replace rules tied to earlier NT51950/NT51951 identities (the end-flag change in 1.1.13 and the DP declaration in 1.1.15) or to the 19 families and 24 bundles whose identities changed with the TP SVN display (1.1.13, notably NT51926 General Replace) can stop resolving and must be selected or saved again; no automatic saved-data migration is claimed. A script that called the DP Replace CLI must be adjusted (1.1.10), a script that read the Preview approval token line must stop relying on it (1.1.13), and a script that names an explicit AB `--profile` ID must match the detected profile (1.1.6). Notes that used the old `reference/` folder paths must use `reference/golden/manifest.json` (1.1.14). Versions before 1.1.6 do not implement the Event Buffer Format rules. Extract 1.1.0 and later into a new folder instead of overlaying an existing installation (1.1.0).

### Downloads and integrity

The Windows x64 portable package is `NvtFwCombiner-v1.2.0-win-x64.zip`. It is self-contained and carries the pre-built profile catalog. The coupled distribution Launcher is published as its separate five-asset set (EXE, manifest, SPDX, in-toto provenance and checksum). Its product source is that of `v1.1.15`; only the version identity differs. Publication requires exact-source protected CI, fresh execution of every applicable owner-certified Golden output case against this candidate, package and smoke checks and the owner's approvals; use the published checksums, SBOM and provenance to verify downloads.

## [1.1.15]

### Summary

Relative to 1.1.14, this release has three themes:

- **A usable Memory Layout:** the legend is passive and no longer intercepts the pointer or opens cards on its own; hovering or focusing any rail region, marker or CtrlRAM lane lights its legend row, which also stays lit while its card is open; every rail slice, tiny ones included, takes keyboard focus and gets a visible marker or a collision list; declared DP sub-fields fold into their DP section; repeated legend titles are numbered; every bar shows its outer start and end address; and single IC no longer shows a focus lane for a range it cannot bind.
- **Corrected NT51950/NT51951 AB firmware facts:** every flash range that TP does not overwrite is now declared DP, so each `cmi-dp-version` field sits inside a DP region instead of an `unknown` range, and the NT51950 cascade 1024k and NT51951 1024k maps read the B-bank CMI from its correct location.
- **A start that cannot hang unbounded:** the ready deadline of a managed Desktop start or a version-switch Launcher start now covers the whole start, with a bounded cleanup wait before falling back.

Firmware output bytes, write ranges, order and CRC/Header behavior are unchanged; the DP declaration and the CMI correction change firmware facts, their display and, for the two 1024k maps, the source address of one output-name token. The 1.1.14 notes called 1.1.14 the last 1.1.x feature version; owner decision 189 amended that: 1.1.15 carries this Memory Layout work and the decision 191 test-stability track, and 1.2.0 may be released from 1.1.15.

Internal and process changes:

- CI (decisions 191 and 193; ADR 0079 amended): a shard retries only its failed tests once, by fully qualified name (at most 20, when the remaining time budget allows), and keeps both attempts' TRX and logs. A test that passes only on the retry is marked flaky and needs a named open bug record, or the check fails; a test that fails twice still fails the shard. Hangs, discovery failures and `NvtFwCombiner.GoldenRegression.Tests` are never retried. A hung test is bounded by VSTest's five-minute inactivity timer; no memory dump is collected. Release promotion rejects a candidate whose source CI shows a flaky test in any attempt; only a new run that passes on its first attempt clears it.
- The navigation focus-ring render test re-renders up to 19 more frames while the ring's pixel count is still at or below its threshold, without changing any threshold; its intermittent failure stays tracked as an open bug.
- Two code-size hotspot baselines were raised with owner approval (`MergePresentationViewModel` 2,162 and `ReplacePresentationViewModel` 2,211 nonblank lines).

### Product changes

#### 1. The Memory Layout legend is passive, keyboard-accessible and easier to read

- Before → After:
  - The legend intercepted the pointer through a transparent card corridor and could open a card on hover; after a passive close, moving within the same slice never reopened its card. The legend now has no interaction of its own, and the same slice reopens its card (decision 189).
  - A legend row lights (background only) while its rail region, tiny marker or open card is hovered or focused (decision 196). A CtrlRAM lane label ("Master", "Common", ...) has no row of its own and lights the row of the section that contains it (decision 197).
  - Every rail slice, tiny ones included, takes keyboard focus and Escape unwinds one level. A slice narrower than 24 DIP gets a visible marker of at least 24x24 DIP or, when crowded, a scrollable collision list.
  - Declared DP sub-fields such as `cmi-dp-version` fold into their DP section instead of forming a neutral "Context" slice.
  - Connectors cross the legend. A card or collision-list connector starts at the slice's true range on the bar, not at its 24 DIP marker; a CtrlRAM lane's local view starts below its own label.
  - A title that repeats in the legend gets "#1", "#2" in address order, for example the two DP AB rows of an AB image and the two DP sections of a single-IC NT51950/NT51951 CtrlRAM overview; unmapped, reserved, base-kept and CtrlRAM rows are never numbered.
  - Every Memory Layout bar shows its outer start and end address above the rail (before, only the CtrlRAM flash overview did); Merge keeps its range box.
  - On single IC, the NT51950/NT51951 cascade-only DIFF CtrlRAM range no longer shows a focus lane or a position dot; "Slave DIFF CtrlRAM" is used only for 2 IC cascade.
- Affected: the Memory Layout overview, legend, markers, cards and local views in Standard, AB and Customized Merge and in Replace, including CtrlRAM Replace on every IC family and topology.
- Support status: unchanged/support-neutral; presentation and interaction only.
- Compatibility: Firmware facts, bytes, ranges, CRC/Header behavior and output naming are unchanged by this item. The single-IC fix hides the cascade-only region from the display; the region set stays shared with 2 IC cascade until a profile change in 1.2.x.
- Verification: Regressions for each change, most first shown failing: the Golden-loaded NT51929 and NT51950 AB images (every rail slice and marker lights exactly its own row), the NT51950 single CtrlRAM image (lane highlight, no DIFF lane, outer addresses), true-range and lane connector geometry, ordinals and the publication order of interaction states. UiSmoke: 1,936 of 1,937 on the branch before merging `1.1.x`, the one failure being the open navigation focus flake; the Memory, CtrlRAM, legend, Merge and Replace selection passed in full. An independent review accepted with changes; three of its four minor findings were fixed and the fourth (additional test coverage) is recorded. The owner accepted decision 197 and the first fixes on the running application with Golden examples loaded; the later items are covered by the regressions above.
- Limitations: Card opening was re-measured headless (handler P50 23-72 ms, P95 45-207 ms across the tested widths and modes); native first-readable time is not measured and no performance improvement is claimed. The highlight is a background color only; High Contrast is not supported yet (planned for 1.2.10).

#### 2. NT51950/NT51951 AB images declare their DP regions; the 1024k B-bank CMI location is corrected

- Before → After: On NT51950/NT51951 AB images, the flash ranges that TP does not overwrite (the A/B customer-information pages and, on the three Desay maps, the container tail; the Desay maps are not enabled today, decision 195) were declared `unknown`/unmapped, and each `cmi-dp-version` field stood alone. Every such range is DP (decision 192): all six AB maps now declare them as DP image regions with the CMI as a DP sub-field. Separately, the NT51950 cascade 1024k and NT51951 1024k maps read the B-bank CMI from `flash [0x85016,0x85019)`, one page off; it is now `flash [0x84016,0x84019)` (decision 195). The 512k and Desay maps' CMI positions are unchanged.
- Affected: NT51950/NT51951 AB details and reports (DPB Version and DPB Jira Index on the two 1024k maps), the `dp-b` output-name token on those two maps, and the Memory Layout of the ranges TP does not overwrite, such as the A/B customer-information pages (now DP instead of an unknown range).
- Support status: unchanged/support-neutral; a declared firmware fact and its display are corrected, no route is promoted.
- Compatibility: The AB merge still writes TP only; write constraints are unchanged and no Golden expected-output hash changes. On the two 1024k maps the owner accepted that the `dp-b` output-name token now reads `0x84017`/`0x84018` instead of `0x85017`/`0x85018`; the name format is unchanged, and a file name changes only when the two locations hold different values. The NT51950/NT51951 family and bundle identities and seven AB Merge/AB CtrlRAM route fingerprints change with this declaration.
- Verification: The three owner-certified direct Golden cases (BOE, Hiway and OSD, all on the 512k map) reproduce identical complete output bytes; a before/after compiled-plan audit of all six maps with normal and dummy DP (12 cases) shows identical initializer, operation, write-range and processor-permission projections; GoldenRegression 15/15 and ProfileContract 484/484. An independent review accepted with no open P0/P1.
- Limitations: The five maps other than 512k have no direct Golden case and rely on compiled-plan equivalence. A real-image check of the corrected 1024k B-bank CMI (version, Jira index and output name) is an owner verification item for 1.2.0.

#### 3. A managed Desktop or Launcher start is bounded by one whole-start deadline

- Before → After: The ready deadline of a managed Desktop start or a version-switch Launcher start began only after lifetime-lease acquisition and contained process creation, so the steps before it were unbounded. The deadline now runs from the start's entry through lease acquisition, validation and process creation to readiness (decision 194). On expiry the process is never created late, and the coordinator waits at most two 5-second intervals for cleanup confirmation before it falls back; an unconfirmed cleanup blocks the fallback.
- Affected: the managed Desktop start and the version-switch Launcher handoff.
- Support status: unchanged/support-neutral.
- Compatibility: No new outcome: the existing `ReadyTimeout` and `TerminationUnconfirmed` outcomes and `ProcessLaunchGate` are reused; no Launcher budget value changes.
- Verification: Infrastructure 1,578/1,578, Bootstrap 2,142/2,142 and a controlled timeout group 7/7 on each of 30 loaded repeats; an independent review found no open P0/P1/P2.
- Limitations: Four narrow residual timing windows remain recorded; each fails closed and none starts a late process.

### Security

No new external executable, update endpoint, network surface or permission is introduced. CI evidence still contains no firmware payloads and no memory dumps. The NT51950/NT51951 DP declaration and CMI correction were firmware-owner-authorized profile changes with a write-range audit and unchanged Golden hashes; no new write path exists.

### Known issues

- On single IC, the NT51950/NT51951 image maps still declare the cascade-only DIFF CtrlRAM region; 1.1.15 only hides it from the Memory Layout. Splitting the region set per topology is a profile change planned for 1.2.x.
- The Memory Layout highlight is a background color only; NFC has no High Contrast palette yet (planned for 1.2.10).
- The corrected 1024k B-bank CMI location has no direct Golden case; a real-image check is an owner verification item for 1.2.0.
- The first-window time measured for 1.1.14 (about 40 ms later than v1.1.12) was not re-measured for this release.
- No formal predecessor comparison against v1.1.14 was run; all owner-certified Golden cases are executed at the release candidate instead.
- NT51950 AB CtrlRAM Replace can still differ from an owner-built reference in the 32 Header and Header-copy CRC bytes described in 1.1.13; the handling decision is in 1.2.x.
- If you change `TMP` or `TEMP` to shorten the legacy tool path (see 1.1.13), restart NFC and the Launcher so they read the new value.

### Upgrade and rollback

Extract the portable package into a separate directory and preserve existing settings and outputs. Keep the prior stable package for rollback. The NT51950/NT51951 family and bundle identities and seven AB route fingerprints change (Product change 2), so a saved session or saved rule tied to the earlier NT51950/NT51951 identity can become stale and must be selected or saved again. No other saved session or rule identity changes.

### Downloads and integrity

The Windows x64 portable package is `NvtFwCombiner-v1.1.15-win-x64.zip`. It is self-contained and carries the pre-built profile catalog. The coupled distribution Launcher is published as its separate five-asset set (EXE, manifest, SPDX, in-toto provenance and checksum).

## [1.1.14]

### Summary

Relative to 1.1.13, this release has five themes:

- **Clearer messages:** save failures caused by a redirected local-state folder name their cause; the non-standard DP size warning states the actual and expected sizes and appears once; a DP Jira Index of 0 is shown as invalid.
- **Controlled diagnostics:** invalid Desktop arguments, unknown workflow modes and oversized worker JSON integers fail in a controlled, reported way.
- **Visual corrections:** Memory Layout connectors no longer cross the legend, the TP SVN note has consistent spacing and fonts, and start-up no longer places the focus ring on Home.
- **Extraction without long paths:** the portable package extracts into an ordinary folder, such as the default Explorer extraction into Downloads, on Windows without long paths.
- **Release without manual dispatch:** a stable release now starts automatically after its release pull request merges; the owner's approval of the protected `release` step is the one manual action.

Existing firmware support levels, firmware output bytes, ranges, order, CRC/Header behavior and output naming are unchanged. 1.1.14 is the last 1.1.x feature version; the next user release is 1.2.0.

Internal and process changes:

- Release workflow R-3:
  - The release starts through `workflow_run` when `ci` succeeds on a release pull request's merge commit into `main`.
  - The commit, the pull request and `published_at` (the pull request's merge time) are derived rather than typed.
  - Admission requires the owner's approval on the exact head; an App or agent approval never counts, and the owner self-approval exception is retired.
  - Manual `workflow_dispatch` remains as a fallback.
  - The dry-run manifest argument bug that stopped the 1.1.13 dry run is fixed.
- `CODEOWNERS` now lists the paths with a higher risk floor, and the authority check requires an independent exact-head review record for every pull request, including low-risk (R0/R1) ones (decisions 165 and 172). After 1.1.14 is released, the owner changes the `1.1.x` and feature-branch rulesets so that low-risk pull requests merge with that record and green checks, while `CODEOWNERS` paths keep requiring the owner's review. `main` and release branches keep their approval rules.
- The stable launcher start now returns a typed result (started, process creation failed, exited immediately with its exit code, handoff failed) for diagnostics, without delaying a successful start.
- Developer tooling:
  - the verifier checks for PyYAML before it starts;
  - verifier paths are shorter for machines without Windows long paths;
  - the predecessor validator reports a missing comparison side instead of failing;
  - several timing-sensitive tests now use controlled clocks.

### Product changes

#### 1. A redirected local-state folder is named as the reason a save failed

- Before → After: When NFC was started from another packaged (MSIX) app, Windows redirected NFC's local-state folder. Saving report history or preferences then failed with "an unexpected error", and Retry could never succeed. The notice now states that the local-state folder was redirected, asks you to start NFC directly, shows the diagnostic in the notice, and hides the Retry that cannot succeed. Other save failures keep Retry.
- Affected: desktop report history and shell preferences.
- Support status: unchanged/support-neutral.
- Compatibility: The protection that refuses redirected writes is unchanged; file formats and locations are unchanged. A normal start (Explorer, shortcut, Launcher or a normal terminal) is not affected.
- Verification: Mapping, Retry and inline-diagnostic regressions. A probe reproduced the redirect failure (NTSTATUS `0xC000050B`) from an MSIX process tree and confirmed that a normal start succeeds.
- Limitations: Report history and preferences are not saved while NFC runs inside another app's package container; start NFC directly to save them.

#### 2. The non-standard DP size warning is specific and shown once

- Before → After: The DP_AB BIN card said only "DP size differs from standard capacity". The output confirmation repeated the full warning under its input sources and again under Build warnings, and its lower rows used a different style. The card, its popup, Build warnings and the reports now state the actual and expected BIN sizes and that the file may be a customized OSD application. The confirmation shows the full text once, in Build warnings; its source row keeps a small warning icon, and the lower rows use the same grid and type sizes as the rows above.
- Affected: AB Code DP_AB input cards, the output confirmation and reports showing `DP_NONSTANDARD_SIZE_WARNING`.
- Support status: unchanged/support-neutral.
- Compatibility: Detection, threshold and Build blocking are unchanged; the issue code stays `DP_NONSTANDARD_SIZE_WARNING`. Reports written before 1.1.14 that lack the sizes show a specific sentence without numbers.
- Verification: Single-display, shared-text, number-format and report-history regressions in both languages, plus the approved confirmation layouts.
- Limitations: The input-issue popup text remains English in the Traditional Chinese interface, as before.

#### 3. A DP Jira Index of 0 is shown as invalid

- Before → After: A DP Jira Index of 0 was hidden on CMI cards and shown as `AUTO_PRJ-0` on A/B bank facts. It is now shown as `Invalid (AUTO_PRJ-0)` everywhere in the firmware facts.
- Affected: firmware fact cards for DP inputs (CMI, A/B banks and inspection).
- Support status: unchanged/support-neutral; presentation only.
- Compatibility: Firmware facts, output bytes and output naming are unchanged.
- Verification: Zero and non-zero cases for CMI, both banks and the inspection session; output naming is unchanged.
- Limitations: None known.

#### 4. Controlled errors for invalid arguments, unknown modes and oversized JSON

- Before → After:
  - Desktop: a missing value for a managed launch argument could crash the child process. It now fails before the host starts. Other argument problems, such as an unknown page, still open NFC and are shown in the start-up report.
  - An unknown workflow inspection mode could borrow another mode's lifecycle; it is now rejected.
  - A CRC worker request with a very long JSON integer returned a traceback; it now returns `CRC_PROTOCOL_INVALID_JSON`.
- Affected: Desktop start-up arguments, workflow inspection, the CRC worker protocol.
- Support status: unchanged/support-neutral.
- Compatibility: Valid arguments, modes and requests behave as before; CRC computation is unchanged.
- Verification: Red-to-green regressions for each case; the full UiSmoke suite on the fixing branch.
- Limitations: The capacity-text finding F16 was not reproduced on the current screens; its probes are recorded.

#### 5. Memory Layout, TP SVN and start-up focus corrections

- Before → After:
  - The dashed connector from an IC tab to its detail card crossed the legend. Connectors now stay inside the chart block, and nested and upward cards keep their connectors.
  - The TP SVN info icon sat close to its value and its tooltip mixed fonts; the icon now has the standard spacing and the tooltip uses one font.
  - On start-up the Home tab showed a focus ring and looked selected; start-up focus now rests on the window content, and one Tab press shows the ring on the navigation tab.
- Affected: Memory Layout overview, TP SVN fact cards, start-up focus.
- Support status: unchanged/support-neutral; presentation only.
- Compatibility: Addresses, data, colors and keyboard navigation are unchanged.
- Verification: Geometry regressions for the connectors, spacing and font tests for TP SVN, and focus and Tab tests, with before/after screenshots.
- Limitations: None known.

#### 6. The portable package extracts without Windows long paths

- Before → After: The package carried golden reference evidence under paths of up to 207 characters. On Windows without long paths, extracting the ZIP with Explorer's default into Downloads failed for about 36 of those files. The evidence now sits in short case folders under `reference/golden/` with its original file names, and the packaged manifest maps each file to its canonical case. Every path inside the package is at most 140 characters, so an extracted package folder of up to 118 characters works, which covers Explorer's default extraction into Downloads.
- Affected: the `reference/` folder of the portable package.
- Support status: unchanged/support-neutral.
- Compatibility: The application does not read these files. Fixture bytes and hashes are unchanged. The evidence moved from its deep repository-shaped folders under `reference/` to `reference/golden/c001`-`c040`; notes or tools that used the old paths must use the mapping in `reference/golden/manifest.json`. Case folder numbers can change between versions.
- Verification: Package policy and smoke regressions, including a guard test that fails above 140 characters, and a full local package and smoke run. The longest path inside the package is now 127 characters; with a 20-character user name, Explorer's default extraction into Downloads gives at most 227.
- Limitations: An extracted package folder longer than 118 characters still needs Windows long paths.

### Performance

1.1.13 shipped the pre-built profile catalog without its acceptance measurement (ADR 0077 B4). It was run on the 1.1.14 candidate in one idle session: v1.1.12 (A, the last version without the catalog), the 1.1.14 candidate (B) and the same candidate with its catalog file removed (C, the full profile check). There were two passes of five scored launches each, the second in reverse order, and three GC heap runs per variant.

| Measure | v1.1.12 (A) | 1.1.14 (B) | 1.1.14 without the catalog (C) |
| --- | --- | --- | --- |
| Median first window | 716 ms | 757 ms | 744 ms |
| Median start-up loading done | 2,197 ms | 1,304 ms | 2,199 ms |
| Catalog stage, range | 1,344-1,409 ms | 435-456 ms | 1,336-1,491 ms |
| Peak private memory, max | 318.7 MiB | 294.8 MiB | 325.9 MiB |
| Peak working set, max | 317.4 MiB | 303.1 MiB | 322.3 MiB |
| GC heap after warm-up, max | 36.2 MB | 29.4 MB | 40.8 MB |

- Met:
  - the catalog equivalence and damaged-file tests pass;
  - in both passes every B catalog stage is shorter than every C stage;
  - every B launch finished start-up loading within the 2,000 ms target (at most 1,327 ms);
  - peak memory stays below the v1.1.12 maxima and the GC heap below 50 MB;
  - the EXE (77,301,734 bytes) and the catalog (1,090,894 bytes) are within their limits; the release workflow checks the ZIP limit.
- Not met: the first-window regression guard, which allows at most 20 ms above v1.1.12. The median first window is 41 ms later than v1.1.12. The same binary without the catalog is 28 ms later, so most of the difference does not come from the catalog. A separate idle measurement found 1.1.14 no slower than 1.1.13 (749 ms against 755 ms).
- The owner accepted this measurement for 1.1.14 with the first-window guard missed (decision 179); the cause is investigated in 1.2.x.

Timings depend on the machine. v1.1.12 was built from its release tag with the release package settings rather than taken from the published download.

### Security

No new external executable, update endpoint or permission is introduced.

- Release admission requires the owner's approval on the exact release head; App and agent approvals never count; the owner self-approval exception is removed.
- The automatic release start runs only for a release pull request merged into `main` with successful CI; the protected `release` environment approval still gates publication.
- `CODEOWNERS` names the owner for firmware, profile, contract, release, workflow and governance paths. GitHub enforces it on `1.1.x` and feature branches after the owner applies the ruleset change following this release.
- The local-state writer keeps refusing redirected (reparse) paths.

### Known issues

- The first window opens about 40 ms later than in v1.1.12 on the measuring machine (median 757 ms against 716 ms), above ADR 0077's 20 ms regression guard, while start-up loading finishes about 0.9 s earlier. The owner accepted this for 1.1.14; the cause is investigated in 1.2.x.
- No formal predecessor comparison against v1.1.13 or the v0.9.16 1.x mode was run for this release. The comparator moved to 1.2.x (decisions 167 and 176). All owner-certified Golden cases are executed at the release candidate instead.
- This is the first release that starts automatically. The throwaway-repository staging of the new start path was waived for this release (decision 174); manual dispatch remains the fallback.
- NT51950 AB CtrlRAM Replace can still differ from an owner-built reference in the 32 Header and Header-copy CRC bytes described in 1.1.13; the handling decision is in 1.2.x.
- If you change `TMP` or `TEMP` to shorten the legacy tool path (see 1.1.13), restart NFC and the Launcher so they read the new value.

### Upgrade and rollback

Extract the portable package into a separate directory and preserve existing settings and outputs. Keep the prior stable package for rollback. No saved session or rule identity changes in this release.

### Downloads and integrity

The Windows x64 portable package is `NvtFwCombiner-v1.1.14-win-x64.zip`. It is self-contained and carries the pre-built profile catalog. The coupled distribution Launcher is published as its separate five-asset set (EXE, manifest, SPDX, in-toto provenance and checksum).

## [1.1.13]

### Summary

Relative to 1.1.12, this release has four themes:

- **Faster start-up:** a pre-built profile catalog.
- **Clearer firmware facts:** the TP SVN is shown, including A/B labels on AB inputs.
- **Bounded window lifetime:** closing and version switching are limited in time and can recover.
- **Safer runs:** every Build validates itself, committed outputs and reports are protected, save failures can be retried, and firmware markers are recognized only at the declared NVT end flag.

Existing firmware support levels are unchanged. Internally, the release workflow was rebuilt, with a version floor, an eligibility gate before promotion and a non-promotable dry run. Governance moved to an authority check. The local verifier runs faster.

Internal and process changes:

- G1-A/G1-B added an authority check and completed the governance cutover for development records and agent guidance.
- Local `verify.py --all` partitions UiSmoke and overlaps bounded lanes after the exclusive build. Measured local verification fell from about 24 to about 14 minutes for the recorded run shape; this is developer verification time, not application startup time. A headless UI stall now fails fast, and the memory coverage display rebuilds once per load.
- CI also runs on pushes to the `1.1.x` trunk. The repository validator rejects user-profile paths in tracked text. The local .NET verifier lets Infrastructure tests share the parallel lane pool.
- Predecessor-comparison contracts and validation were added, but the comparison executor and certification are not yet delivered. Test local-state isolation and process cleanup were strengthened.

### Product changes

#### 1. CLI reports preserve committed outputs and existing reports

- Before → After: If `--report` failed after a Build, the CLI could omit the committed output receipt; a report path could also target a committed artifact, and a failed write could damage an existing report. The CLI now prints the committed output name, size and SHA-256 first, refuses report paths that name committed files, and writes reports through a staging file followed by a single rename. A later report failure is reported as a partial success without hiding the committed output.
- Affected: CLI Build routes with `--report`; report destinations and bundled or additional committed outputs.
- Support status: unchanged/support-neutral.
- Compatibility: Successful report content and firmware output bytes, names and ranges are unchanged. For a committed Build, a later report failure retains exit code 0 with a `cli.report.failed` issue; scripts should check the reported issue when they require the report.
- Verification: CLI receipt, artifact guard and atomic-write regressions cover committed and uncommitted runs, write failures, cancellation and preservation of an earlier destination. Final candidate verification remains required.
- Limitations: A report write that fails after the output commits still leaves the requested report unavailable; the receipt identifies the committed output.

#### 2. Save failures are visible and can be retried

- Before → After: Failures saving report history or shell preferences could be silent. The desktop now keeps a status-bar notice for each unsaved state and offers Retry; the notice clears when that state is saved successfully. After a committed Build whose report is unavailable, the latest-output shortcut remains available without showing a Build completed dialog. A generated report that fails before publication leaves the prior loaded report and history intact.
- Affected: desktop report history, shell preferences, generated reports and the latest-output shortcut.
- Support status: unchanged/support-neutral.
- Compatibility: Saved file formats, firmware output bytes, names and ranges are unchanged. A failed save leaves the prior committed local state in place.
- Verification: UI save-notice and report-publication regressions exercise failures, retry, superseded saves and post-commit report failure. Final candidate verification remains required.
- Limitations: The user must retry or trigger a later save after the underlying I/O or access problem is resolved.

#### 3. Display OSD markers no longer override the declared NVT end flag

- Before → After: A complete NVT marker elsewhere in Display OSD could make an NT51950 or NT51951 CtrlRAM Standard Base look like an invalid AB Base or block its Build. For layouts that declare an NVT end flag, firmware inspection and composition now use that exact marker position; unrelated markers do not count.
- Affected: NT51950/NT51951 Standard and CtrlRAM Replace input inspection, AB Base classification, and the related metadata and Build paths.
- Support status: unchanged/support-neutral; no route promotion is claimed.
- Compatibility: Inputs missing the marker at the declared end flag are rejected even if a marker exists elsewhere. The layout, trust and capability fingerprints changed, so persisted state tied to old fingerprints becomes stale; saved General Merge rules tied to the previous NT51950/NT51951 family identity may stop resolving. Users may need to reload inputs and recreate affected rules. Output bytes, write ranges, CRC/Header behavior and naming are unchanged for accepted Golden cases.
- Verification: End-flag and off-position marker regressions, declaration checks and the 11 applicable certified NT51950/NT51951 Golden output cases were recorded for the merged change. Fresh execution against the final release candidate remains required.
- Limitations: A marker at the declared B-bank end flag remains B-bank evidence even when it lies in Display OSD content; the resulting invalid bank is rejected. Other families retain their listed compatibility-reader migration state.

#### 4. Navigation, Replace selection and external tool failures are clearer

- Before → After: Keyboard focus could resemble a second selected navigation tab, Replace selection rows could be missing on first entry, and an operating-system process-start error could escape as an unhandled exception. A file picker or save that finished after the user had moved on could also update the Hex Editor, Message Center, report save or output confirmation it no longer belonged to. Selected tabs now have a distinct underline and focus ring, Replace selection renders its rows on first entry, a failed external tool start returns a typed failure issue, and late picker and file I/O results are discarded when their screen has changed. The runtime trust probe also handles that start failure.
- Affected: desktop Home/Merge/Replace navigation, Replace selection, Hex Editor load and save, Message Center, report save, output confirmation, and Build/Preview paths using external tools.
- Support status: unchanged/support-neutral.
- Compatibility: Firmware output bytes, ranges and naming are unchanged; scripts or diagnostics that inspect errors may see `external-tool.process.start-failed` instead of an uncaught start exception.
- Verification: Navigation and first-entry UI regressions, process-runner and processor failure tests, and trust-probe start-failure tests accompany the merged changes. Final candidate verification remains required.
- Limitations: A failed external tool start still prevents the affected operation from producing an output.

#### 5. Build checks every run itself; long legacy tool paths fail early

- Before → After:
  - A Build could require an approval token from an earlier Preview, and the CLI printed a Preview approval token line after Preview.
  - Every Build now re-reads its inputs and runs input validation, the engine, final-output validation and the output-difference check before it commits. No earlier Preview is required, and the CLI no longer prints that line.
  - A legacy Combiner call whose argument path exceeds the legacy path limit now fails with `external-tool.argument-path.too-long` before any tool is deployed or started.
- Affected: CLI Preview/Build output; Build readiness in the desktop and CLI; routes that use the legacy Combiner post-build step.
- Support status: unchanged/support-neutral.
- Compatibility: Firmware output bytes, ranges, order, CRC/Header behavior and naming are unchanged. Scripts that read the Preview approval token line must stop relying on it. A Build after a UTC date change may use the new date in an automatic output name, and its report records the effective name.
- Verification: A regression test shows a Build without a token now revalidates and commits. The existing rejection tests for changed content and failed final validation remain. A long-path test fails before deployment. Final candidate verification remains required.
- Limitations: The limit applies to the paths the legacy tool receives, which NFC stages under the system temporary folder (`nvt-fw-combiner\external-tools` under the Windows temporary folder, which Windows takes from `TMP` before `TEMP`). Moving the inputs or outputs does not help; if this error appears, point both `TMP` and `TEMP` to a shorter folder.

#### 6. TP SVN is shown for TP inputs

- Before → After: The TP firmware's 4-byte SVN (at TP start + `0x24`) was not shown, and three TP Header models described a misdeclared auto-build version field. Standard Merge, AB Merge and CtrlRAM Replace reference-base cards now show the SVN read-only, with its first-byte flags and its BCD revision. AB inputs are labelled `TP SVN (A)` and `TP SVN (B)` by bank. The unfilled FWConfig `u8AutoBuildSvnVer1-4` is modelled separately, and the misdeclared Header field is removed from the NT51923/NT51926/NT51927 TP Header models.
- Affected: TP input cards in Standard Merge, AB Merge and CtrlRAM Replace; reports that list TP Header fields.
- Support status: unchanged/support-neutral; the SVN is display-only.
- Compatibility: Firmware output bytes, ranges, order, CRC/Header behavior and naming are unchanged. The identities of 19 families and 24 bundles change, so saved sessions and some saved General Merge and General Replace rules (notably NT51926 General Replace) from earlier versions stop resolving; reload the inputs and recreate those rules. In CtrlRAM reports, a Header-copy difference is now reported with the Header section as its subject instead of a field label.
- Verification: Four A/B label cases in both languages, the TP SVN presentation tests and the Golden cases on the release candidate.
- Limitations: The SVN is read-only; it is not validated against other firmware facts.

#### 7. Faster start-up with a pre-built profile catalog

- Before → After: Every start validated every built-in profile document before the profile catalog was ready. The built-in catalog is now generated and checked when the application is built. At start-up the application accepts it only when it matches the exact reviewed profile inputs; otherwise it falls back to the full check. In a pre-release measurement against v1.1.12 on the same machine (not idle), all start-up loading finished in 1.7-2.0 s for every launch instead of 3.0-3.2 s, and peak memory was lower.
- Affected: application start-up; the release package gains the pre-built catalog file.
- Support status: unchanged/support-neutral; the same profiles are admitted with the same results.
- Compatibility: No user action. A damaged or mismatched catalog file is rejected and the application uses the full check.
- Verification: Equivalence and damaged-file tests, package regeneration with byte comparison, and a smoke test that requires the pre-built path. A pre-release measurement against v1.1.12 (5 launches each, one pass, same session, machine not idle) found that every launch finished loading within 2,000 ms (1,718-1,984 ms). Peak private bytes of at most 308.6 MB and peak working set of at most 306.2 MB stay below the v1.1.12 maxima (351.6 MB and 324.3 MB). The GC heap after warm-up was 27.7 MB (limit 50 MB) and the EXE is 76,514,116 bytes (limit 80,000,000).
- Limitations: Timings depend on the machine; the figures above are not a guarantee. In the same measurement the median time to the first window was 1,097 ms against 1,025 ms for v1.1.12, above ADR 0077's 20 ms regression guard. This is not the ADR 0077 acceptance measurement, which needs an idle session, a JSON-path variant and two passes. That acceptance was not run for 1.1.13; the owner released without it and it runs in 1.1.14.

#### 8. Closing and version switching are bounded and recoverable

- Before → After: Closing the window while a Build, save or version switch was running could wait without a limit, or leave a switch half done. Closing now drains running work within a bounded time, seals the window, and hands off to the launcher only while the handoff is still valid. If the launcher cannot start, the window stays open with the pending switch kept, and Settings offers Retry; no dialog appears. A second Close then exits without restarting the launcher. Late picker results for Report Load and the update-source folder are discarded.
- Affected: closing the window, version switching from Settings, Report Load and Save, and the Settings update-source picker.
- Support status: unchanged/support-neutral.
- Compatibility: Firmware outputs are unchanged. There is no forced-close button; a close waits for the bounded drain.
- Verification: Window lifetime UI tests (drain, seal, handoff deadline, revocation, recovery and the Settings Retry strip) and launcher handoff tests, including cancellation during verification.
- Limitations: On a slow first start the launcher may report that installation health could not be checked completely; this is known from 1.1.12 and is not changed in 1.1.13.

### Security

No new external executable, update endpoint or permission is introduced.

- The pre-built profile catalog is a new trust input. The application accepts it only when it matches the reviewed profile inputs compiled into the build; a damaged, mismatched or stale catalog is rejected, and the full profile check runs instead.
- The package smoke check runs the application with a hidden `--profile-catalog-probe-v1` switch to prove that the shipped catalog is admitted. The switch loads the built-in profile catalog, prints one JSON result line and changes no files.
- CLI reports now refuse destinations that would overwrite committed artifacts.
- The release workflow checks the version floor at the candidate and before tagging. Dry-run artifacts cannot be promoted.

The release candidate still requires the repository's trust, package and Golden gates.

### Known issues

- Correction to the 1.1.12 notes: the v1.1.12 release product source was `30b17e699`; the non-certifying v0.9.16 comparison cited there ran against `badc545b0`, not the released product source. Its 37-route observations must not be presented as a comparison of the released 1.1.12 source. A formal released-source comparison remains pending.
- NT51950 AB CtrlRAM Replace can still differ from an owner-built reference in 32 bytes: the Header and Header-copy CRC words of both banks. The cause is now known. The reference postbuild starts from a fresh build whose Header CRC fields are zero, while NFC replays the postbuild on an already post-built TP. In both outputs the main CRCs and each copy's own Header CRC check out, and the copy keeps the values of an earlier postbuild pass, as the reference does. The owner judges that the difference does not affect firmware operation, and whether to change the handling is decided in 1.2.x.
- This is the first release on the rebuilt stable release workflow. Its throwaway staging repository and pre-merge branch rehearsal were waived for this release only (owner decision 156). A `dry_run` of the new workflow on `main` must pass before publication.
- No formal predecessor comparison against v1.1.12 or the v0.9.16 1.x mode was run for this release (owner decision 162). All owner-certified Golden cases are executed at the release candidate instead, and the first formal comparison runs with 1.1.14.
- On a machine without Windows long paths, two catalog build tests cannot run inside the local verifier's session directory; CI runs them. A few local tests are timing-sensitive under heavy load. These are developer-tooling limits only.

### Upgrade and rollback

Extract the portable package into a separate directory and preserve existing settings and outputs. Keep the prior stable package for rollback. The merged NVT end-flag change can invalidate saved sessions and some General Merge rules tied to earlier capability or family fingerprints; reload inputs and recreate affected rules if they no longer resolve. C-7 (TP SVN display) also changes family and bundle identities, so the same guidance applies to sessions and to General Merge and General Replace rules (notably NT51926 General Replace) saved by 1.1.12 or earlier. No automatic saved-data migration is claimed.

### Downloads and integrity

The Windows x64 portable package is `NvtFwCombiner-v1.1.13-win-x64.zip`. It is self-contained and now carries the pre-built profile catalog. The coupled distribution Launcher is published as its separate five-asset set (EXE, manifest, SPDX, in-toto provenance and SHA-256). Publication requires exact-source protected CI, fresh execution of every applicable owner-certified Golden output case, packaging and smoke checks, plus the required owner approvals. Use the published checksums, SBOM and provenance to verify downloads. This draft does not certify or announce publication.

## [1.1.12]

### Summary

This section describes the 1.1.12 release contents; publication status is tracked
by GitHub Releases. The release shortens startup loading, keeps a committed
output's receipt when its delivery or report is interrupted, accepts NT51950 and
NT51951 CtrlRAM Replace Bases that carry Display OSD, and decides AB Bases by two
NVT markers. Existing firmware support levels are unchanged.

### Product changes

#### 1. Faster startup loading

- Before → After: Startup validated identical profile schemas repeatedly, parsed each profile document twice, repeated identical compilations, and loaded every built-in profile bundle on one thread. Identical validation and compilation results are now reused, each document is parsed once, and independent bundles load in parallel in fixed dependency layers before the unchanged serial publication.
- Measured on the package shape with the final 1.1.12 product source (`dc773e967`) and the 1.1.11 package in the same quiet session, one warm-up and five scored launches each: all startup loading finished at a median 3.70 s (3.55-3.85 s) after launch with 1.1.11 and 2.20 s (2.16-2.22 s) with 1.1.12. During development the median memory allocated during startup fell from about 783 MB to about 364 MB.
- Affected: application startup and its loading screen; capability publication for every workflow.
- Support status: unchanged/support-neutral.
- Compatibility: for the built-in profiles, the published routes, fingerprints, plans, progress and errors are identical, pinned by a complete catalog snapshot digest; firmware outputs are unchanged for the Golden regression cases. No profile, contract, range, Header or CRC behavior changes.
- Verification: the pinned snapshot digest in fresh processes, dependency-layer and race-freedom checks, schema concurrency stress tests, catalog progress, cancellation and failure tests, Golden regression, and package-shape measurements on development builds. Exact-source verification of the frozen candidate (protected CI, fresh Golden execution and packaging) is required before publication.
- Limitations: the owner targets 500 ms to the first window and 2,000 ms to complete loading. The first window still appears 0.72-0.73 s after launch, as with 1.1.11 (0.72-0.75 s), because the compressed single-file package decompresses before the application starts (the package shape is unchanged). Loading completes 2.16-2.22 s after launch, not below 2,000 ms. Peak private memory is 331.9-334.8 MB against 326.2-330.0 MB for 1.1.11 (about 4 MB higher at the median), within the owner's 6 MB allowance. Peak working set is 331.3-335.6 MB against 331.7-335.3 MB for 1.1.11, and managed heap after warm-up stays at most 34.9 MB.

#### 2. A committed output survives an interrupted delivery or report

- Before → After: Cancelling the additional loose delivery after the primary output was written, or a failure while preparing the report, could drop the committed output's path, size and SHA-256 from the result. The result now keeps the committed primary output and reports the delivery or report as failed; in the desktop application the receipt appears in the selected language when the run is cancelled, or report preparation fails with a report-data, I/O or access error, after the output is written; the Build completed dialog is not shown for that result, and the progress ends as report unavailable.
- Affected: Build with an additional loose delivery (desktop and CLI); report-preparation failures after the output is written in the desktop application.
- Support status: unchanged/support-neutral.
- Compatibility: output bytes, names and ranges are unchanged and processors are not rerun. Cancellation before the primary output is written behaves as before.
- Verification: service and UI regressions for cancellation during delivery and during report preparation, and for report-materialization failures after the output is written, in both languages.
- Limitations: in the CLI, a failure to write a requested report after the output is written still stops before the committed receipt is printed. In the desktop application, a result whose report is unavailable does not offer the latest-output shortcut; its path, size and SHA-256 stay in the run result. These, retryable persistence failures (F08) and the remaining picker and report residuals (F20, F21) are scheduled for 1.1.13.

#### 3. NT51950/NT51951 CtrlRAM Replace accepts a Base with Display OSD

- Before → After: CtrlRAM Replace required the Base length to equal a fixed map (NT51950 256 KiB, NT51951 512 KiB), so a flash carrying Display OSD, such as the owner's 0x80000 NT51950 2-IC flash, was rejected. A Base longer than the IC's largest CtrlRAM map is now accepted at any length when the IC's Standard Merge profile declares the Display OSD envelope: that map is the layout template and every byte beyond it is kept unchanged. A Base whose length is not a standard flash size (256 KiB, 512 KiB, 1 MiB) is recognized by its standard prefix and accepted with a nonstandard-size warning that input inspection shows before Build.
- Affected: NT51950 and NT51951 CtrlRAM Replace (single and 2-IC cascade), its memory layout and its run report; firmware information shows such a flash as Flash Code.
- Support status: unchanged/support-neutral.
- Compatibility: a Base whose length equals a map behaves as before. Write ranges, Header/CRC authority and output naming are unchanged, and AB bank Replace keeps its own exact bank lengths. No profile, schema, contract or expected byte changes.
- Verification: the owner's 0x80000 AUTO_PRJ-599 case on the NT51950 2-IC route reproduces the owner expected output, and with the registered Combiner differs from it only in the four approved CRC words; with the registered Combiner, NT51950 and NT51951 single and 2-IC Bases at 512 KiB and 1 MiB produce the exact-length Standard output inside the template and keep the tail; a nonstandard 0x60000 NT51950 2-IC Base keeps every byte and warns before and after Build; with the active Standard Merge capability a nonstandard flash still classifies as Flash Code; a Base without a standard prefix stays rejected; a processor write into the tail fails closed.
- Limitations: the Display OSD content beyond the layout template is kept byte-for-byte but is not inspected or validated. A nonstandard Base shorter than the full-flash map is rejected with the accepted exact lengths. A complete NVT marker (`00 4E 56 54`) inside the Display OSD content makes the FWConfig Backup ambiguous: such a Base is rejected (a 512 KiB NT51950 Base as an invalid AB Base), or its Build fails without writing an output; no output is produced from it. Excluding such markers is scheduled for 1.1.13.

#### 4. AB Bases are decided by two NVT markers

- Before → After: when only one AB layout compiled at a Base's length, one plausible bank made it AB, so a 512 KiB NT51950 or 1 MiB NT51951 Standard Base with Display OSD was treated as AB. A Base is now AB only when it has the trusted AB structure or exactly one complete NVT marker (`00 4E 56 54`) in each canonical bank; markers outside the canonical banks do not count.
- Affected: CtrlRAM Replace Base classification for ICs with AB layouts.
- Support status: unchanged/support-neutral.
- Compatibility: every AB Golden input remains AB; bank issues are still reported, and equally evidenced layouts still report `input.bank-reference.ambiguous`. This supersedes the 1.1.11 single-candidate recognition for NT51929 and NT51951.
- Verification: 27 characterization cases (one marker, one per bank, duplicate and tail markers, damaged-Backup structure, ambiguity), AB Golden regression and the full Bootstrap suite.
- Limitations: a Base with two markers in the same bank, or with markers only outside the canonical banks, is not AB evidence; without the trusted AB structure it is classified as Standard or rejected as unrecognized. The Display OSD half of a 512 KiB NT51950 Standard Base lies inside the second AB bank, so a complete NVT marker there makes the Base an invalid AB Base, which is rejected (see Product change 3).

### Security

No new external executable, update endpoint or permission is introduced.
Parallel bundle loading uses a fixed worker bound; built-in bundles keep their
hash-pinned trust checks, and no library-global schema registry is modified.

### Known issues

- Startup targets: see the limitations of Product change 1.
- A non-certifying local comparison with v0.9.16, rerun with a candidate built
  from the 1.1.12 product source (`badc545b0`), covered the 37 routes with
  canonical inputs: 34 identical, 2 different by the owner-approved Diff NF
  preservation, and 1 (NT51950 2-IC cascade CtrlRAM full flash) rejected by
  v0.9.16 and accepted by 1.1.12 through Product change 3. For the other 36 of
  these 37 routes, the 1.1.12 outputs equal those of the same comparison run
  with the 1.1.11 source (`1c37bd718`). The comparison did not run the 27
  routes that lack canonical input; the formal comparator for 1.x candidates
  is scheduled for 1.1.13.
- The 32-byte Header-backup/CRC difference carried from 1.1.11 is scheduled for
  1.1.13; that comparison is still not certified as byte-identical.
- AB CtrlRAM routes retain their existing Candidate status.
- A complete NVT marker inside Display OSD content blocks the NT51950/NT51951
  CtrlRAM Base (Product changes 3 and 4); the Base is rejected or its Build
  fails without an output. The CLI still omits the committed receipt when a
  requested report cannot be written (Product change 2). Both are scheduled
  for 1.1.13.

### Upgrade and rollback

No saved-data migration is introduced. Extract the portable
package into a separate directory and preserve existing settings and outputs.
Keep the prior stable package for rollback; avoid replacing a running copy.

### Downloads and integrity

The Windows x64 portable package is named `NvtFwCombiner-v1.1.12-win-x64.zip`
and is self-contained; no separate .NET or Python installation is required.
Publication requires successful protected CI, fresh Golden execution, packaging
and smoke checks. The release asset set includes SHA-256 checksums, SPDX SBOM,
provenance, a candidate manifest and the coupled distribution/Bootstrap assets.
Use GitHub Releases to check availability and verify downloads against their
checksums and provenance. GitHub supplies the source ZIP and TAR.GZ downloads.

## [1.1.11]

### Summary

This section describes the 1.1.11 release contents; publication status is tracked
by GitHub Releases. The release fixes delayed file
selection and Hex Editor loading, unifies firmware information, and corrects AB
CtrlRAM memory presentation. Customized Merge/Replace entry points are hidden
pending their later release. Existing firmware support levels are unchanged.

### Product changes

#### 1. Delayed file selections cannot overwrite newer work

- Before → After: A picker returning after a page, mode, IC, slot or dialog changed could apply its old selection. Current selection generations now reject those stale results, including Same TP transitions and cancelled/reopened output confirmation.
- Affected: Firmware slots, General mapping, Hex Editor, output folders and update-source settings.
- Support status: unchanged/support-neutral.
- Compatibility: Existing selections and newer edits are preserved; output naming and firmware execution are unchanged.
- Verification: Controlled delayed-completion, cancel/reopen, context-change and successful-picker regressions cover the affected owners.
- Limitations: No new operating-system picker or firmware type is introduced.

#### 2. Hex Editor keeps accepted bytes and filename together

- Before → After: An older asynchronous read or late cancellation could leave bytes, filename and error state inconsistent. The accepted load now commits bytes and path together, while obsolete completions are ignored.
- Affected: Hex Editor file loading and native picker interaction.
- Support status: unchanged/support-neutral.
- Compatibility: A failed newer read retains the last successfully accepted document.
- Verification: Out-of-order reads, cancellation, failure and page-context regressions exercise the adapter and actual view model.
- Limitations: Customized large-file redesign is scheduled separately.

#### 3. Shared firmware information and visible Event Buffer

- Before → After: Slot information varied by page and some TP inputs omitted Event Buffer. Shared slot-role projection now presents the appropriate DP, TP A/B or Base facts; Event Buffer uses compact `Name (0xXX)` text in the primary information area, including NT51926 and NT51929 AB TP inputs.
- Affected: Standard TP, AB TP A/B and CtrlRAM Standard/AB Base cards. DP_AB displays DP information; AB Base prioritizes TP information and places DP details below.
- Support status: unchanged/support-neutral; read-only Event Buffer display does not grant AB format admission.
- Compatibility: Bank ranges remain in Details; FWConfig ranges are omitted. IC Count and DP details retain expandable disclosure. Common uses its short display name.
- Verification: Shared metadata projection, missing/ambiguous/stale observations, nonduplicate AB facts, languages/themes and loaded-firmware UI cases.
- Limitations: Unreadable metadata is not fabricated; format-selection policy remains separate from display information.

#### 4. Correct AB memory overview and CtrlRAM labels

- Before → After: NT51950 AB Base could omit DP context and show a symmetric-bank toggle; CtrlRAM underlines could lose text on initial layout. The overview reuses the canonical Standard companion, displays DP/TP coverage, and switches banks only when the AB profile explicitly declares complete symmetry. Initial underline text receives its actual arranged width.
- Affected: CtrlRAM Replace memory layout; NT51919/51929/51932 retain A/B views, while NT51950/51951 show the complete output.
- Support status: unchanged/support-neutral; no additional page profile or firmware route.
- Compatibility: Viewing a bank never changes the selected replacement banks. Non-symmetric layouts clear a previous bank viewport. Address ranges, writes, headers and CRC behavior remain unchanged.
- Verification: Profile/schema validation, composite declaration propagation, complete-range projection, preserved-bank coverage and real-window cross-IC transitions.
- Limitations: Independent AB CtrlRAM output certification remains open; display correction is not certification.

#### 5. Hide Customized workflows until their later release

- Before → After: Customized Merge/Replace appeared in Home and ordinary mode selectors. Those entry points are now hidden consistently.
- Affected: Home, Merge and Replace navigation.
- Support status: UI availability reduced; underlying canonical capabilities are not promoted or removed.
- Compatibility: Existing drafts, history and underlying command compatibility remain intact.
- Verification: Actual Home templates, mode selectors and catalog-refresh regressions confirm hidden entries with retained canonical choices.
- Limitations: This is an entry-point change, not the later Customized large-file implementation.

#### 6. Preserve the full OSD Base during AB CtrlRAM replacement

- Before → After: A 1 MiB NT51950 single-IC OSD AB Base could be rejected because its file length exceeded the canonical 512 KiB AB map. Replacement now uses the existing captured source envelope, preserving the complete Base and OSD tail while retaining the declared A/B bank boundaries.
- Affected: CtrlRAM Replace with the existing NT51950 partial-family AB layout; memory overview and Report show the actual output extent.
- Support status: unchanged/Candidate; accepting the larger Base does not certify a new firmware route.
- Compatibility: Replace preserves Base SVN and the unselected bank. Existing Header/CRC processing is unchanged; no new profile or alternate execution path is introduced.
- Verification: A-only, B-only and Both runtime cases check exact replacement ranges, unchanged tail and unselected bank, actual output size, and rejection of missing or insufficient source extent. Damaged AB metadata or relocation retains an AB diagnostic rather than falling back to Standard; non-AB inputs and wrong Number selections have separate controls. The supplied complete 1 MiB Both output has also been compared.
- Limitations: That comparison has a remaining 32-byte Header-backup/CRC difference. The owner deferred its sequence and firmware-impact investigation to 1.1.12; the original expected output remains unchanged and this case is not certified as byte-identical.

### Security

No new external executable, update endpoint or permission is introduced.
Stale asynchronous results are rejected at their existing acceptance owners.

### Known issues

- AB CtrlRAM routes retain their existing Candidate status. Independent expected
  outputs and firmware-owner review are still required for uncovered cases;
  successful execution or screenshots do not establish byte parity.
- The supplied AB CtrlRAM Both comparison retains a 32-byte Header-backup/CRC
  difference. Its sequence and firmware impact are scheduled for 1.1.12; this
  comparison is not certified as byte-identical.
- Startup optimization is allocated to 1.1.12. Customized large-file work,
  differential/self-updating Launcher and broader profile reuse remain later work.

### Upgrade and rollback

No saved-data migration is introduced. Extract the portable
package into a separate directory and preserve existing settings and outputs.
Keep the prior stable package for rollback; avoid replacing a running copy.

### Downloads and integrity

The Windows x64 portable package is named `NvtFwCombiner-v1.1.11-win-x64.zip`
and is self-contained; no separate .NET or Python installation is required.
Publication requires successful protected CI, fresh Golden execution, packaging
and smoke checks. The release asset set includes SHA-256 checksums, SPDX SBOM,
provenance, a candidate manifest and the coupled distribution/Bootstrap assets.
Use GitHub Releases to check availability and verify downloads against their
checksums and provenance. GitHub supplies the source ZIP and TAR.GZ downloads.

## [1.1.10]

### Summary

**1.1.10 累積變更 — 從 1.1.1 起，發布版本於 2026-09-23 確認。**

範圍包含 **1.1.1 本身，以及 1.1.2～1.1.9 已發布版本**，再加上截至
目前 AB CtrlRAM 候選路由的本地開發變更。以下依功能整併，並標明來源版本：

- **已發布**：功能已在標示的 1.1.x 版本交付，列在此處方便總覽，不視為 1.1.10 首次新增。
- **本地完成**：1.1.9 之後完成實作及相關窄測試，尚待最終整合／發布驗證。
- **待完成**：放在 Known issues，沒有列為可用功能。

Owner 2026-09-23 明確將本次正式發布目標改為 **1.1.10**，取代先前的 `1.2.0` 標籤規劃。
主要累積成果涵蓋 AB Code 配置、設定、資訊與記憶體顯示、輸出交付、Runtime、
狀態隔離及驗證流程；DP Replace 專屬功能汰除已本地完成。CtrlRAM AB Replace 的
NT51919／29／32 Single／Cascade 及 NT51950／51 四條 Common 路由已本地接線為
Candidate／ContractOnly；各路由的 firmware-owner／獨立 Golden／整合證據仍待完成。

### Product changes

#### 1. AB Code：Selector、Dummy DP、共用 bank 與 TP 驗證

- 來源版本：**已發布 1.1.2、1.1.4、1.1.6**；bank 整理與 TP count 驗證為 **本地完成**。
- Before → After: 修正冷啟動 AB Code 時 IC 選單混入其他 context、Mode 空白的問題；新增預設關閉且需確認的 Dummy DP，允許依既有 map 使用 TP-only 輸入，非 TP 區域填入 `0xFF`；指定 AB workflows 可由 primary FWConfig Event Buffer Format 自動選取宣告的 Common／Desay 配置。
- Affected: AB selector；NT51919／NT51929／NT51932／NT51950／NT51951 的既有 AB Dummy DP 路徑；NT51950／NT51951 的 Common／Desay 配置。
- Support status: 新 NT51950 Cascade 配置為 Available／Candidate／ContractOnly，舊 generic Cascade Supported identity 退役；Dummy DP、格式辨識及共用配置不等於新增 Golden 認證。
- Compatibility: Dummy DP 預設 Off。Common／Desay 共用各 case 配置：NT51950 Single 的標準 DP／output 為 512 KiB、TPB `0x4A000`；NT51950 Cascade／NT51951 的標準大小為 1 MiB、TPB `0x8A000`。本地新增的非標準 DP 同長輸出與必要範圍檢查見第 13 項。Desay 特化保留為 inactive 宣告，舊 explicit profile IDs 停用；移除的 exact-2 僅限 NT51950，NT51927 exact-2／3 保留。
- Verification: 各版本已有 selector、Dummy DP map contract、format selection 及相關回歸證據；輸入參考資料與完整 expected-output Golden 分別記錄。
- Input validation: 所有 TP firmware slots 讀到 count 0 或讀不到時都阻擋，訊息分別說明原因；AB 還要求 TPA／TPB 的正 count 一致。非 AB workflows 不比較 A/B peers。
- Limitations: 不提供任意 vendor layout 或 CRC 編輯；這些是既有 AB Merge 與 TP admission 能力。CtrlRAM AB Replace 的 Perfect-family 六條及 Partial-family 四條路由均只屬本地 Candidate／ContractOnly，尚未認證為 Supported。

#### 2. 設定：Event Buffer Format 編輯、重載與缺檔預設

- 來源版本：**已發布 1.1.6**；缺檔預設及共用錯誤恢復為 **本地完成**。
- Before → After: Settings > Config 可編輯既有格式的 recognition bytes 與顯示別名，使用 Save and apply、Reload、Discard 管理草稿。後續修正為自訂檔不存在時直接使用內建預設，無須先 Save，也不自動建立設定檔。
- Affected: Event Buffer Format 設定頁及依賴設定的 AB 輸入檢查；包含 reload、focus／Escape、移除按鈕的可及性資訊。
- Support status: unchanged/support-neutral；顯示別名不改 firmware 行為，不允許新增未宣告的 layout 或支援範圍。
- Compatibility: Reload 不覆寫未儲存草稿，重新套用可重查保留的輸入。缺檔時編輯／Discard 採目前生效的內建預設，保留先前儲存來源的追溯資訊；格式錯誤或無法讀取的自訂檔仍阻擋。
- Verification: 已覆蓋設定編輯／reload、首次使用、刪除自訂內容、首次實際 Build，以及修正設定後恢復既有 BIN 檢查。
- Limitations: 設定錯誤改為共用且可採取動作的提示，避免各 BIN 重複報錯；恢復後仍須通過真正的輸入驗證，不會靜默使用錯誤設定的 fallback。

#### 3. 輸入卡片與資訊：版本、Details、標題及捲軸

- 來源版本：**已發布 1.1.4、1.1.6、1.1.7**；標題分行、版本標籤與捲軸統一為 **本地完成**。
- Before → After: 選檔後保留 CtrlRAM Max Size／Target Addr 指引，整理長 metadata 與檔案操作；資訊優先呈現 TP version、PID、Common FW version 與有效的 Event Buffer Version。依最新 Excel 的 29 個 ID 顯示名稱，底線轉空格，例如 `0xA3 - Auto STLA v1`；TP slot info 與 Output Settings 共用。AB 保留各自 TPA／TPB 資訊，沒有有效版本時仍可顯示獨立有效的 PID／Common FW 資訊。
- Affected: Standard、AB、CtrlRAM input cards、Appearance Details 偏好，以及共用 selector／popup／捲軸。
- Support status: unchanged/support-neutral；資訊呈現沒有擴大 IC 或 firmware format 支援。
- Compatibility: Details 預設 Off 並由既有偏好儲存；重新套用設定會撤掉過期的 format 資訊。本地調整讓 title／badge 自成一列、說明與 info 在下方，明確使用 `TPA Version`／`TPB Version`；空 slot 收合閒置列，固定捲軸空間減少 selector 位移。
- NT51927／28 Standard TP slot 及 CtrlRAM Standard Base 已本地接上 profile 明選的 Event Buffer 欄位；TP-only Base 的多 map 候選只有在 canonical 欄位來源與值全數一致時才顯示。更換檔案或 catalog publication 會撤銷舊值；此唯讀資訊不改 Build 或輸出 bytes。
- Verification: 已有寬／窄版面、語言／主題、資訊順序、未知版本、空白 slot、template 捲軸偏好及桌面預覽檢查。
- Limitations: Headless renders 不等於完整原生高 DPI、高對比或 screen-reader 驗收；本地相關 UI 調整仍待最終候選整合驗證。

#### 4. Memory Layout：概要、互動區域與 BIN 內容合併

- 來源版本：**已發布 1.1.4、1.1.6**；同 BIN 合併及下方 Legend 為 **本地完成**。
- Before → After: CtrlRAM overview 強調宣告的 TP／DP context，互動時展開連續 Master／Slave target lanes 與區域資訊；改善 hover 切換、滾輪及 popup 關閉問題。本地進一步將相鄰且屬於同一個已接受 BIN 來源的內容合併顯示。
- Affected: Standard、AB／Dummy DP、CtrlRAM Memory Layout 與共用 controls。
- Support status: unchanged/support-neutral；這些變更調整顯示，不改 firmware 寫入範圍。
- Compatibility: 非相鄰區域不因來源相同而合併，不同 BIN 也不因標題相同而合併。Legend 移至 rail 下方，維持小方形色標、每項獨立一行並對齊名稱與地址；精確 patch／回填仍保留在 Report。
- Verification: 已覆蓋宣告 map context、Normal／MP 區域分別檢視、popup teardown、指標與滾輪、相鄰合併／來源分離、NT51950 AB 五段呈現及像素取整。
- Limitations: 不從 section locator 或標題推定 BIN 身分；CtrlRAM section overview／局部 focus 維持既有語義。顯示合併不能用來推定新的 bank、CRC 或寫入權限。

#### 5. Build 設定與交付：每個 BIN 獨立改名、Bundle 及檔名恢復

- 來源版本：**已發布 1.1.4、1.1.7、1.1.9**；主 BIN 與可選 A FlashCode 獨立改名為 **本地完成**。
- Before → After: 全 IC 共用的輸出確認分列 IC／topology、Mode、Flash map 及主要 Flash 輸出大小；預設實體 map 顯示 Common，General logical output 顯示不適用。展開來源時分開顯示 role、檔名、實際／預期大小；TP A／TP B 的 Event Buffer Format 各占一行顯示 hex 與可讀名稱，設定 alias 不再混入 Mode 或 Flash map。過長 BIN 名稱或 Bundle 資料夾名稱會在編輯時顯示錯誤，無效提交回復最後接受的有效值。
- Affected: 共用 Build settings、一般輸出／Bundle delivery、既有 Additional A FlashCode、General mapping 與 Dummy DP 說明。
- Support status: unchanged/support-neutral；沒有新增 workflow 或命名規則來源。
- Compatibility: 保留 canonical 自動檔名；主 BIN、可選 A FlashCode、Bundle 資料夾各自保存編輯名稱；loose／Bundle、Report receipt 與落盤名稱一致。額外輸出大小不灌入主要 Flash 大小。General sources 與 Replace Base 納入摘要及 Bundle，同檔多個 bindings 只複製一次；保留 collision suffix 與交付順序。
- Verification: 已覆蓋來源與輸出大小、中文布局、接受狀態 freshness、無效 AB 設定於確認前阻擋、無效名稱恢復，以及實際 Bundle children 的名稱／路徑邊界和競態重查。
- Limitations: Windows 檔名元件上限仍為 255 字元，應用程式輸出路徑預算仍為 259；未開放任意 native long-path 輸出。

#### 6. Report、History 與訊息導覽

- 來源版本：**已發布 1.1.4、1.1.8**；Message Center 文字入口及歷史 DP reader 回歸為 **本地完成**。
- Before → After: 將目前／歷史 Report 入口整理為一致的清單與較清楚的導覽。Report Save 捕獲選定內容後才開 picker，避免重複點擊；picker、write 或 disposal 失敗會顯示可重試訊息，全部資源成功關閉後才回報成功。
- Affected: Report list／detail／Save、History、System activity、Support Matrix 與右上角 Message Center 入口。
- Support status: unchanged/support-neutral；未藉此啟用 Launcher 或自動更新權限。
- Compatibility: 取消 picker 保留目前 Report，沒有不可逆的歷史資料遷移；右上角圖示增加可翻譯文字。DP Replace 退役後，舊 Report 的 experience、input、mutation 與 history 仍能讀取。
- Verification: 已執行 Report 儲存成功／失敗／取消、固定 report snapshot、目前與歷史資料，以及 production policy 下舊 DP JSON 讀取的回歸。
- Limitations: Save 尚非 atomic file replacement，失敗的目的檔可能不完整；Report physical-section grouping 與剩餘原生可及性工作未因此完成。

#### 7. 外部工具與 Portable 套件：Runtime 選擇及 staging 保護

- 來源版本：已發布於 **1.1.6、1.1.8、1.1.9**。
- Before → After: 外部工具發布後重新計算 CtrlRAM readiness，修正輸入先載入而 Build 狀態未更新；Portable 補入既定 x64 `vcruntime140.dll`，處理乾淨 Windows 上 Combiner 缺 Runtime 的啟動失敗。Settings > Config > Toolchain 可偵測／瀏覽已安裝且通過驗證的 VC++ Runtime，再由使用者明確儲存選擇。
- Affected: 使用既有外部 Combiner 的 AB／CtrlRAM 等流程、Message Center 環境刷新及 Windows portable packaging。
- Support status: unchanged/support-neutral；沒有新增 IC、profile 或 mode 支援。
- Compatibility: Bundled Runtime 仍為預設，不安裝系統級 Runtime、不自動下載或選取。已選 Runtime 遺失／變更／驗證失效時會阻擋相關 Build，直到明確重選。兩個 Combiner adapters 以原子方式取得 staging 目錄所有權，只清理自己成功取得的目錄，保留原先存在的資料。
- Verification: 已有 Runtime probe、交易式儲存／reload、過期世代、processor adapters、實際 Combiner smoke，以及 staging ownership／cleanup 回歸；各次發布的 final-candidate／clean-machine 證據另行記錄。
- Limitations: 真正缺少工具仍阻擋 Build；Windows 無法確認信任或憑證撤銷狀態時可拒絕使用者 Runtime。既有 staging 修正不宣稱防禦任意敵意路徑替換。

#### 8. 啟動效能、刷新與執行狀態隔離

- 來源版本：**已發布 1.1.5**；run owner／input capture／General Base clear 修正為 **本地完成**。
- Before → After: 單次 catalog load 重用完整 CtrlRAM definitions，reload 使用新的 resolver；Message Center styles 隨既有延後載入視窗載入。未訪問的 workflow 首次進入才初始化，相符 CtrlRAM groups 保留 container／展開狀態並接收完整新 slots。本地執行再綁定排程前捕獲的輸入、IC 與原頁面／mode／操作實例。
- Affected: Home startup、catalog reload、Merge／Replace navigation、CtrlRAM groups，以及現有 Preview／Build／取消／結果狀態。
- Support status: unchanged/support-neutral；未新增永久 catalog cache 或其他 firmware 判讀方式。
- Compatibility: 一般 draft 編輯保留已完成操作的捕獲結果；明確 Clear 撤銷相關結果。General 清除 Base 同步通知既有 Application session，保留 mapping 身分／路徑／範圍，撤銷舊 publication；重複 clear 維持冪等，不刪來源檔。
- Verification: 已驗證 reload 不保留失敗／過期 definitions、取消與 rollback、完整資料刷新、切頁隔離、捕獲輸入及 General clear；本地最後受影響九個完整 classes 538/538。
- Limitations: 不宣稱已達 700 ms startup 目標；延後工作不代表開啟所有頁面的總時間下降。CtrlRAM AB bank／版本草稿與 family 路由已本地接線為 Candidate；本節狀態隔離驗證不代表 firmware-owner／Golden gate 已完成。

#### 9. 桌面啟動：CMD 預載 Standard／AB Code／CtrlRAM 輸入

- 來源版本：**本地完成，尚未發布**。
- Before → After: 桌面命令列可指定 AB Merge 的 IC、Number、DP、TP A 與 TP B；本地再補 Standard Merge 的 DP／TP。`scripts/open-golden-example.cmd <case-id>` 從 canonical provenance 取得檔案並核對 SHA，開啟最新 Desktop 供檢視，減少逐一 Browse。
- Affected: Desktop Standard／AB Merge 預載；既有 CtrlRAM Replace 命令列入口及 NT51929 AB CtrlRAM 候選檢視保留。
- Support status: unchanged/support-neutral；新增的是載入入口，不是 firmware 支援認證。
- Compatibility: 沿用 canonical catalog、Home context、Browse 檢查與取消。TP A／TP B 獨立選取；NT51950 Single 的標準 DP 大小為 512 KiB，非標準大小仍須通過實際必要範圍檢查；參數見 [Desktop input startup](docs/ui/information-architecture.md#desktop-input-startup)。
- Verification: 原 AB 啟動回歸 56/56；本地新增 Standard／NT51929 hidden-Number 啟動測試與實檔 UI matrix，最後相關 53/53。CMD 已實際重建並開啟 NT51926 Standard，14 個代表案例各有 Details 關閉／展開的 MainWindow render。
- Limitations: 只開啟並載入，不自動 Preview／Build，也不代替使用者確認；無效參數、設定、輸入或取消仍停止後續自動載入。NT51950 AB Base 在目前工作候選可進入 Common Single AB CtrlRAM route，但截圖與載入不等於 Golden 或 Supported 認證。

#### 10. Firmware metadata：DPCMI 命名與共用定義解耦

- 來源版本：**已發布 1.1.2**；中立 AB format／DPCMI／Perfect family／full-image views 為 **本地完成**。
- Before → After: 修正 Standard NT51919／NT51929／NT51932 的 DPCMI 命名來源，以 CMD1 Page 0 `[0x401A,0x401D)` 取得預期的 `D2004`，避免讀取 compact header 而顯示 `D0200`。後續將 AB format/map selection、DPCMI provider、Perfect disclosure 與完整映像 metadata 移入共用 owner，解除對 DP Replace runtime 的依賴。
- Affected: 指定 Perfect-family Standard 命名、共用 catalog／inspection，以及存續 Standard／AB／CtrlRAM consumers。
- Support status: unchanged/support-neutral；不因共用 family、map 或 metadata 就推定新增 IC／format／Golden 認證。
- Compatibility: 1.1.2 的命名修正保留 NT51929 Golden output SHA／bytes，AB 的既有 A/B CMD Page 讀取不變，General 不新增 DPCMI reader。本地遷移保留明確身分、單次讀取、immutable inputs 與單一 planner/executor。
- Verification: 已有 DPCMI 來源／命名、full-image metadata、catalog atomic publication、family disclosure 及相依 consumers 回歸；保留歷史 input-only observation 與真正 output Golden 的證據區別。
- Limitations: 共用 AB 解析是 CtrlRAM AB Replace 的前置；Perfect／Partial family 路由仍是本地 Candidate／ContractOnly，獨立 expected outputs 及 firmware-owner 審核尚未完成。

#### 11. 功能汰除：DP Replace

- 來源版本：**本地完成，尚未發布**；提交 `7fee7af0`。
- Before → After: 移除 DP Replace 專屬 UI／CLI／service／profile／package 執行能力；舊 CLI preview/build 明確回報 `cli.retired-experience`，exit code `64`。
- Affected: DP Replace 使用者與自動化腳本；共用 DP metadata 與存續 General Replace 並未隨專屬入口移除。
- Support status: removed；退役 14 個 DP policy routes，當時剩餘 24 bundles、54 registrations、79 routes；後續本次 bank 整理後為 24 bundles、52 registrations、75 routes，63 Supported；新增 Cascade candidate 見第一項。
- Compatibility: 舊命令不自動改走 General Replace；拒絕前不讀輸入、不執行、不建立 output/report，既有檔案保留。歷史 Report／History、DPCMI、DP／LDC／TP 共用事實與 Perfect family 資訊保留。
- Verification: 已驗證 public CLI 零副作用、compiler 不產生退役 artifact、實際 package materialization／deployment，以及共享行為與歷史資料回歸。
- Limitations: 原 `dp-replace` 腳本需調整，沒有自動等價的替代命令；本地完成尚不等於最終 1.1.10 發布認證。

#### 12. 驗證、發佈與開發維護

- 來源版本：**已發布 1.1.1、1.1.2、1.1.3、1.1.4、1.1.5、1.1.8**；後續失敗診斷、DP 測試遷移與 pytest 收集邊界修正為 **本地完成**。
- Before → After: 統一固定測試區、component manifests 與 aggregate verdict；CI shards 使用隔離 Windows runners，發布要求實際候選來源的 CI admission 與必要 fresh Golden。改善公開下載 smoke、可重現 fixtures、慢測試資訊與機械式同步；本地 verifier 可在既有預算內平行處理獨立工作，補回先前未被 unittest 執行的 pytest cases。針對並行失敗，repository-script pytest 的明確選檔不再向上掃描共享暫存祖先；測試失敗斷言保留原始 child log bytes 及原非零退出。
- Affected: 開發者檢查、Windows CI／release、套件 reference evidence、文件與 agent 工作流程；不是新增終端使用者 firmware 功能。
- Support status: unchanged/support-neutral；不以工具效率、fixture hash 或 input-only observation 代替支援認證。
- Compatibility: 保留原 verifier／required checks／coverage 與實際 discovery/execution 對照；移除原本在 Windows 略過的六個 Unix-only 整合測試，保留 Windows／shared coverage，Windows 要求零 skipped .NET cases。1.1.2 增加公開 NT51929 input-only evidence；1.1.4 canonical references 由 35 擴至 40 cases，區分 25 direct outputs、3 input-only、12 fact-scoped aliases，沒有改寫既有 expected bytes。一般文字修訂及窄改動採相稱檢查，normative／release gates 保留。
- Verification: 各版本的 CI、fixture、package／download、文件與 workflow 回歸見下方原始版本紀錄；本地新增越界 `conftest.py` 紅綠回歸及真子程序非 UTF-8／exit 2 負例，完整 orchestration 模組 219/219 通過。DP 測試遷移仍維持取消、read ceiling、immutable inputs 與歷史資料 assertions。後續固定程式碼來源的非結構完整 verifier 已通過八個 .NET 專案、覆蓋率與 repository-script／Python 檢查；25 個既有 Direct Golden 另以固定來源完整執行通過。
- Limitations: 不宣稱完整驗證已達十分鐘、startup 已達 700 ms 或 token 用量已有量測下降；未把 1.1.0 的 manual-only 特例延長，也未啟用 Catalog／Registry 自動部署。R3 結構封存、最終 `--all`、exact-source CI 與發布仍須完成。

#### 13. 非標準 DP：保留完整輸入並提示疑似 OSD 客製化

- 來源版本：**1.1.10 本地完成，待整合及 firmware-owner 證據**；Standard Merge B2 已提交 `0fa943023`，AB Normal C 已提交 `620e2d6b0`。
- Before → After: NT51950／NT51951 的 Standard Merge 與 AB Normal 過去拒絕非標準 DP 大小；現在以既有 map 決定 TP 位置，輸出長度跟隨 DP，除已宣告 TP／postbuild 寫入外保留 DP 全部 bytes，並在輸入、Output Settings 與 Report 顯示疑似 OSD 客製化 warning。
- Affected: NT51950／NT51951 Standard Merge；NT51950 Single／Cascade 與 NT51951 Single AB Code Normal。停用的 Desay 專屬配置未重新開放。
- Support status: unchanged/support-neutral；沒有提高路由的 support 或 Golden evidence 等級。
- Compatibility: 現有標準大小、無 DP／Dummy、bank staging、CRC／header 與命名路徑保留既有行為；非標準 DP 的輸出與輸入同長，不會 padding 或截短，缺少實際必要讀寫範圍仍阻擋 Build。
- Verification: 本地完整 ProfileContract 473、Domain 467、Application 1607、Bootstrap 1696、Infrastructure 1264、Architecture 268、GoldenRegression 14 均通過；更新兩個舊 UI 斷言後，完整 UiSmoke 1593/1593 與 Python package policy 84/84 通過。這些分次執行，不是凍結候選來源的單次 full verifier；獨立 scoped review 為 PASS-WITH-HUMAN-GATE。
- Limitations: 非標準 AB 輸出尚待 firmware-owner 與獨立 expected-output Golden 證據；整合 records、exact-source CI、封裝及正式發布尚未完成。

### Security

- **已發布 1.1.1／1.1.3**：加強 exact-source admission 與 protected publication 證據；必要 Golden 不能以 cached result、matching hash 或另一個 sibling case 代替。
- **已發布 1.1.8／1.1.9**：staging 僅清理成功取得所有權的目錄；使用者 Runtime 經隔離 probe、x64 相依／export、精確檔案身分及 Microsoft WinTrust 驗證，檢查失敗時阻擋，沒有靜默 fallback。
- **本地完成**：DP retirement 由既有 compiler 終局檢查執行，舊 trusted DP profile 不能取得 executable artifact 或公開 compiled Plan。

### Known issues

- **2026-09-25 單次發布例外**：owner 明確核准保留本版內容並推進 1.1.10 發布；AB CtrlRAM 的獨立完整輸出 Golden、Header／CRC、精確寫入範圍確認及尚未完成的人工作業移至 **1.1.11**。這些項目仍未完成，沒有標記為 PASS；Candidate／ContractOnly 不升為 Supported。此決定僅適用 1.1.10，不是後續版本的常態豁免。
- **CtrlRAM AB Replace 尚未完成全範圍認證**：NT51919／29／32 Single／Cascade 及 NT51950／51 四條 Common 路由已本地接線為 Candidate／ContractOnly。NT51929 Single 的 A-only／B-only／Both 實檔輸出已有 exact-case 獨立 CRC/header oracle 的完整 bytes 比對；其他路由有局部真工具及 bank-local control 證據。各路由仍缺 firmware-owner 核准的獨立完整輸出 Golden 與精確寫入範圍審核，不能由既有 Standard／AB Merge 證據推廣為 Supported。
- 固定程式碼來源 `afc203f9c` 的 `--skip-structure` 已通過八個 .NET 專案、repository-script／Python 檢查與覆蓋率（行 91.61%、分支 80.52%）；`b9b5ddf5d` 的 `--release-golden` 已完整執行並通過 25 個既有 Direct 輸出案例。其後僅交付文件變更，這兩次結果仍各自綁定實際執行的來源。3 個 input-only 和 12 個 fact-scoped alias 並非 Golden 輸出案例，亦不補足 AB CtrlRAM 的獨立 Golden。
- 先前並行 verifier 的 pytest 收集越界、子程序失敗訊息與 .NET 本機時限問題已有有界修正，上述固定來源非結構完整執行已通過。48 筆技術整合紀錄及 17 筆 release-owner 單次例外已於 `62a2416b7` 封存；這記錄發布決定，不宣稱補齊獨立 firmware 證據。GitHub CI、封裝與發布流程的實際結果另行記錄，不將未執行或失敗的檢查改為 PASS。
- Native high-DPI／assistive-technology、clean-machine 與最終 portable-package 驗收仍須依候選範圍完成；已發布版本的歷史證據不自動認證目前 source。
- Roadmap 已確認此次正式版本為 1.1.10，`VERSION` 已同步；tag／package 身分仍需在候選整合與發布流程核對。Customized／Launcher 新開發維持 1.2.1，未列為本次成果。

### Upgrade and rollback

本整理**含 1.1.1 的變更**，因此累積比較從 1.1.0 之後開始；不是只整理 1.1.9 之後。
1.1.1～1.1.9 的既有發布與升級紀錄保留在下方，沒有重新標成 1.1.10 才推出。

目前 1.1.10 開發候選的主要相容性變動是 DP Replace 執行入口移除；相關腳本需先確認替代操作，
歷史 DP Report／History 讀取仍保留。Runtime selection 是使用者偏好，預設仍為 Bundled；
新候選的完整升級／回退及乾淨 Windows 驗證，需在最終版本完成後補齊。

### Downloads and integrity

1.1.1～1.1.9 的下載與 integrity 說明保留在各自版本紀錄。目前尚無本次 1.1.10 正式下載；
發布時再填入 Windows x64 portable ZIP、source archives、SBOM、provenance 與 SHA-256。

### 來源與驗證索引

- 已發布部分：本文件下方 **1.1.1～1.1.9** 的原始 Product changes、相容性與驗證限制。
- 本地設定、介面、Memory Layout 與 CMD：[1.1.10 checkpoint](docs/ui/v1.1.x-custom-options-layout-handoff.md#1110-conversation-checkpoint--2026-09-20)。
- 共用架構、DP 汰除與未完成 AB 需求：[交付清單](docs/ui/v1.1.10-delivery.md)。
- 已完成的開發文件補充：[使用者資料位置與生命週期盤點](docs/architecture/local-user-data-inventory.md)，供後續解除安裝規劃；尚無新增解除安裝／自動清除功能。
- 最新 DP envelope 單元的完整專案測試與分次執行限制見第 13 項；此前 bank 單元的 Bootstrap 501、UiSmoke 83、Infrastructure 50、Architecture 35、ProfileContract 449 均通過，兩個原 Single Golden 與 pinned-processor 輸出回歸保留。各單元來源不同，不合併宣稱一次 exact-source full verifier PASS。

## [1.1.9] - 2026-09-20

### Summary

This maintenance release makes long output names fail visibly and recoverably,
and adds explicit VC++ Runtime selection for the existing external Combiner.
Firmware layouts, processor commands, supported IC/mode declarations and output
bytes remain unchanged.

### Product changes

#### Recover invalid output and Bundle names

- Before → After: an overlong BIN name or Bundle folder could appear accepted
  and then produce no output or a late generic failure. Name edits now show a
  visible validation message, invalid commits recover to the last accepted
  value, and Build validates the actual allocated Bundle children before write.
- Affected: output confirmation and Bundle delivery for every workflow.
- Support status: unchanged/support-neutral.
- Compatibility: existing valid names, automatic collision suffixes, output
  contents and delivery ordering are unchanged. Commit still rechecks races.
- Verification: focused UI, naming, destination-allocation and Bundle-writer
  regressions cover invalid edit recovery, picker-returned names, suffix growth,
  cross-role collisions and accepted boundary cases.
- Limitations: Windows component and application total-path limits remain
  explicit. This release does not enable arbitrary native long-path output.

#### Select a verified VC++ Runtime

- Before → After: dependent Builds always used the bundled runtime. Settings >
  Config > Toolchain now lets a user detect or browse to a compatible installed
  runtime, review its evidence, and explicitly save that selection.
- Affected: existing workflows that invoke the packaged external Combiner;
  workflows without that dependency are unchanged.
- Support status: unchanged/support-neutral; no IC, family, mode or profile is
  promoted.
- Compatibility: Bundled runtime remains the default. A saved user selection is
  transactional and generation-bound; if it disappears, changes, or no longer
  verifies, dependent Build is blocked until the user explicitly selects a
  valid runtime or switches back to Bundled.
- Verification: configuration tests cover transactional save/reload and stale
  generations; process-adapter tests cover malformed, timeout, cancellation and
  nonzero terminal mapping; both processor adapters and actual Combiner success
  smoke cover bundled and selected-runtime deployment. Affected UI tests pass
  for normal, invalid, close-confirmation and Build-admission states. Release
  admission separately requires actual-child timeout/cancel/forced-exit evidence,
  selected-module identity tracing, clean-Windows Save-to-Build, a fresh full
  verifier, applicable Golden execution and protected publication checks.
- Limitations: the app does not download or install runtimes and never selects a
  detected candidate automatically. Strict certificate revocation checks may
  reject a user runtime when Windows cannot establish its trust result.

### Security

User-selected native runtimes are admitted only through an isolated correlated
probe, x64 PE dependency/export checks, exact file identity and Microsoft
WinTrust chain verification with revocation checking. The selected DLL and the
already pinned Combiner executable are copied into a private per-invocation
directory; the process PATH and firmware working directory are not modified.
Unknown or unverifiable evidence fails closed without silent fallback.

### Known issues

- Windows filename components remain limited to 255 characters and the current
  application output-path budget remains 259 characters.
- Toolchain detection is read-only. Users must choose and save a candidate; the
  application does not repair, update or install VC++ components.
- CtrlRAM Replace with AB Code Flash inputs remains planned for 1.1.10 and is
  not enabled by this release.

### Upgrade and rollback

Upgrade directly from 1.1.8 with the portable package. No firmware profile,
report schema or installation migration is required. Toolchain selection is a
user-scoped preference; rolling back to 1.1.8 leaves firmware and outputs
compatible and the older application simply does not expose that preference.

### Downloads and integrity

The stable release provides the Windows x64 portable ZIP, source archives,
SBOM, provenance and SHA-256 hashes through the GitHub Release. Verify those
published hashes before distribution. The portable package includes the
repository-approved bundled VC++ Runtime used by the default configuration.

## [1.1.8] - 2026-09-16

### Summary

This maintenance release improves repository checks and development guidance,
and includes the missing app-local Combiner runtime for clean Windows machines.
Application screens, firmware layouts, output naming, integrity processing and
IC/mode support are unchanged.

### Product changes

#### Report Save failure handling

- Before → After: picker, write or disposal failures could escape the UI save
  operation, and success could appear before the file was completely closed.
  Failures now preserve the loaded Report and show a localized retry message;
  success appears only after all save resources close successfully.
- Affected: Report Save across all workflows; no IC or mode-specific behavior.
- Support status: unchanged/support-neutral.
- Compatibility: the save captures the selected Report before opening the picker and ignores
  overlapping save clicks. Cancelling the picker leaves the Report unchanged.
- Verification: 21 targeted Report UI regressions passed, including injected
  picker/open/write/flush/disposal failures and successful retry.
- Limitations: atomic file replacement is not included; a failed destination
  may be incomplete. No Report wire-schema or output naming changes.

#### Preserve pre-existing Combiner staging

- Before → After: rejecting an already-existing run directory could still
  recursively remove it during cleanup. Both Combiner adapters now acquire
  directory ownership atomically and only clean a successfully acquired run.
- Affected: shared external Combiner staging, including AB and CtrlRAM routes.
- Support status: unchanged/support-neutral.
- Compatibility: commands, firmware bytes/ranges/CRC and output naming are unchanged.
- Verification: both adapter sentinel tests reproduced the deletion before
  the fix. Focused tests cover contention, existing files, repeated disposal
  and cleanup on success, failure and cancellation. Actual-candidate Golden
  and clean-Windows package acceptance remain separate release gates.
- Limitations: Unix native acquisition is not locally verified; this does not
  provide protection against arbitrary hostile replacement of acquired paths.

#### Complete portable Combiner dependencies

- Before → After: a clean Windows machine could open the application but fail
  Build with `0xC0000135` because Combiner's Microsoft runtime was absent. The
  portable package includes the pinned official x64 `vcruntime140.dll` beside
  the unchanged Combiner executable.
- Affected: Windows portable packaging and release verification.
- Support status: unchanged/support-neutral; no new IC or mode is enabled.
- Compatibility: no system-wide runtime installation, settings migration,
  firmware range, command, algorithm or output naming change is introduced.
- Verification: targeted dependency tests cover missing/substituted runtime
  rejection and actual certified CRC command execution. Fresh candidate Golden
  and clean Windows GUI Build/Report verification remain required before release.
- Limitations: the dependency smoke is not a substitute for every firmware
  transform's Golden contract. Microsoft's redistribution terms apply.

#### More focused development checks

- Before → After: source line-count changes are advisory rather than automatic
  blockers. Invalid runtime-source allocation remains an error. Governance-record
  inspection batches Git index reads while preserving per-path validation and
  using a fresh snapshot for each invocation.
- Affected: repository contributors and local/CI repository validation, not the
  firmware Build workflow.
- Support status: unchanged/support-neutral.
- Compatibility: existing verifier entry points remain valid; no persistent
  validation cache or new tool dependency is introduced. Package-size limits,
  firmware safety checks and required Golden execution are unchanged.
- Verification: the source-size/ownership unit passed 38 targeted tests; the
  index-transport unit passed all 140 governance tests, including malformed
  transport, conflict, intent-to-add and snapshot-freshness cases. Reviewed local
  units passed structure checks. These are unit-specific results, not a fresh
  full-suite or final-candidate release certification.
- Limitations: no application startup, page-switching or firmware execution
  speedup is claimed.

#### Consistent agent and release guidance

- Before → After: skills and agent roles reuse canonical task/risk instructions
  instead of repeating divergent rules. Diagnosis uses bounded evidence-led
  probes; local edits use affected tests without requiring a full suite for
  every small commit. Release guidance now follows candidate verification before
  protected tag/publication; the separate manual preview is not an additional
  stable-release prerequisite.
- Affected: repository instructions, configured agent roles and release runbooks.
- Support status: unchanged/support-neutral.
- Compatibility: permissions, role runtime settings and executable release
  policy are unchanged. Instruction changes apply when configuration is next
  loaded; already-running agents are not reconfigured retroactively.
- Verification: skill inventory, selected governance regressions, role-setting
  comparison, link checks and independent fixed-head reviews passed. Seven
  representative instruction scenarios were reviewed as a read-only simulation,
  not executed product tests. Exact-source CI, fresh candidate Golden/package
  checks and required human release review remain publication gates.
- Limitations: this is a bounded workflow improvement, not a completed general
  process redesign or a measured reduction in agent token usage.

### Security

The closed package allowlist adds one exact Microsoft runtime DLL with independent
hash verification. Release permissions, immutable-asset rules and external-processor
write boundaries remain unchanged. Existing safety and evidence gates remain.

### Known issues

No new firmware support is added. CtrlRAM Replace for AB Code Flash inputs in the
NT51932 Perfect family and NT51950 Partial family remains deferred; existing
candidate/contract-only routes keep their prior support status.

### Upgrade and rollback

Upgrade from 1.1.7 using the existing verified package or managed-update flow.
No preference or firmware-data migration is introduced.
Retain the previous complete portable package for rollback.

### Downloads and integrity

Windows x64 portable package: `NvtFwCombiner-v1.1.8-win-x64.zip`.
The standard release flow provides the separate distribution Launcher and
GitHub source archives; verify
published assets using their checksums, SPDX SBOM and provenance. The portable
app includes its runtime.

## [1.1.7] - 2026-09-16

### Summary

Firmware information is easier to scan, and Build settings separates the Flash
output from source checks and optional delivery artifacts. Existing firmware
layouts, output naming, integrity processing and support status are unchanged.

### Product changes

#### Firmware information and Details preference

- Before → After: input facts now prioritize TP version, PID and Common FW
  version, followed by the admitted Event Buffer Version when available.
  AB inputs retain their individual TPA/TPB versions without a duplicate generic
  TP Version. Cards have more vertical breathing room and bounded narrow layouts.
  Unknown AB versions retain independently valid PID and Common FW information.
- Affected: existing firmware input cards, AB Code information and Appearance.
- Support status: unchanged/support-neutral.
- Compatibility: the new Details default is Off; the existing preference store
  persists the choice. Config reapplication clears obsolete format information
  while awaiting accepted current facts. Missing observations remain absent.
- Verification: targeted information, preference, Config-race and layout tests;
  an earlier reviewed source passed 6,628 .NET tests and the full local verifier.
  Subsequent UI corrections passed targeted regressions; final-candidate full
  verification, exact-source CI and package evidence remain publication gates.
- Limitations: this does not add new firmware format or IC support.

#### Build settings output and source summary

- Before → After: the confirmation shows IC/topology, mode/effective format
  and primary Flash output size. Expanded sources separate role, filename and
  actual size from expected-size and per-input Event Buffer checks.
  Input-role counts remain distinct from bundled file counts, IC selectors use
  readable labels, and Chinese font metrics no longer hide the destination panel.
  Unknown-version warnings reuse the localized input-card explanation.
  General workflows include accepted mapped sources and the Replace Base in
  confirmation and bundles; repeated file bindings still copy only one file.
- Affected: shared Build settings, loose or bundled delivery, optional additional
  A FlashCode output and existing Dummy DP disclosure.
- Support status: unchanged/support-neutral.
- Compatibility: canonical automatic filenames are preserved. Additional output
  has its own name/size; bundle and extra files do not inflate the primary Flash
  output size. Accepted input/configuration freshness is rechecked before Build.
  Invalidated AB configuration before confirmation reports Build blocked without
  opening an output or escaping the UI event as an unhandled exception.
- Verification: delivery-state geometry and CJK-metrics tests, source warnings,
  rename and async session/configuration tests; all 25 required direct Golden
  output cases passed on an earlier reviewed source. Firmware semantics remain
  unchanged, but this is not final-candidate evidence. The release workflow executes those
  cases again against its actual release source before packaging.
- Limitations: no new CtrlRAM Replace support for AB Code Flash inputs is included.

### Security

No permissions, package trust or external-processor write boundaries change.

### Known issues

CtrlRAM Replace support for AB Code Flash inputs in the NT51932 Perfect family
and NT51950 Partial family is scheduled separately and is not added here.
Existing candidate/contract-only routes retain their prior support status.

### Upgrade and rollback

Upgrade from1.1.6 using the existing verified package or managed-update flow.
Uses the existing preference format and output naming contracts. Retain the
previous portable package for rollback; no firmware data migration is introduced.

### Downloads and integrity

Windows x64 portable package: `NvtFwCombiner-v1.1.7-win-x64.zip`.
The separate distribution Launcher and GitHub source archives remain available
through the standard release flow. Use the release checksums, SPDX SBOM and
provenance to verify exact asset identity; the portable app includes its runtime.

## [1.1.6] - 2026-09-15

### Summary

v1.1.6 adds configurable Event Buffer Format recognition for the scoped
NT51950/NT51951 AB Code workflows and corrects their declared layout variants.
It also improves Memory Layout hover interaction, firmware input cards and
runtime-tool readiness refresh. New format routes retain their declared
candidate status; this release does not grant new Golden certification.

### Product changes

#### Event Buffer Format configuration and AB layout selection

- Before → After: scoped AB workflows now read the profile-bound primary
  FWConfig Event Buffer Format field and select the declared Common or Desay
  variant automatically. The approved primary field is at `0x2220C`.
  Desay TP B starts at `0x4A000`; the scoped Common NT51950 partial-family
  two-IC TP B start is `0x8A000`. Coupled profile offsets and processor
  declarations travel with the selected variant.
- Affected: NT51950/NT51951 partial-family AB Code, its existing Dummy DP
  path, Settings > Config > Event Buffer Format and captured run reports.
- Support status: unchanged/support-neutral; new format routes remain
  candidate/contract-only rather than independently Golden-certified routes.
- Compatibility: users can add/remove recognition bytes and edit display
  aliases for supported format IDs. Aliases do not change firmware behavior.
  Config drafts require Save and apply; ordinary Settings retain immediate
  application. Invalid configuration blocks affected AB execution without
  silently selecting a fallback. Reports retain the effective run format.
- Before → After: Config now exposes Reload for external file changes without
  overwriting an unsaved draft. Removal controls identify their byte to screen
  readers; discard confirmation contains keyboard focus and Escape returns to
  editing. Reload re-evaluates retained inputs without rereading their BIN paths.
- CLI compatibility: an explicit AB `--profile` ID now rejects a different
  detected profile instead of silently executing it. Use an IC selector for
  automatic selection. Configuration changes after readiness now return a
  readable command failure (exit 1), without creating an output or a report for
  an operation that did not start.
- Verification: targeted configuration, primary-field admission, profile,
  runtime, report and write-boundary regressions are recorded. An earlier
  development-source release-Golden run passed all 25 certified output cases;
  final-source CI and fresh candidate Golden execution remain release gates.
- Limitations: arbitrary vendor layouts, CRC edits and support promotion are
  not exposed by Config. Desay expects a 1 MiB DP AB input; excess length
  produces a non-blocking advisory, while missing required source bytes
  remain blocking. Existing TP overlay length is retained, with the source
  spreadsheet discrepancy documented rather than guessed.

#### Memory Layout and firmware input-card interaction

- Before → After: the flash overview uses a compact legend and raised address
  labels, with Master/Slave hover lanes and transient region cards. Adjacent
  unselected Normal and MP CtrlRAM areas remain independently inspectable.
  Popup teardown guards, pointer transit and wheel handling address unexpected
  hover switching, repeated scrolling and the reported popup-close crash.
- Affected: shared Memory Layout controls, CtrlRAM Replace, Merge input cards,
  Config typography and Message Center navigation.
- Support status: unchanged/support-neutral; presentation does not alter
  firmware ranges, source selection or execution.
- Compatibility: input details stay collapsed until requested, with the
  disclosure placed below firmware facts and expanded facts aligned in wide
  and compact layouts. Existing filenames and selected inputs are preserved.
  Shared group headers remain bold; Message Center navigation uses weight 600.
- Verification: targeted rendered-control, hover hierarchy, popup lifecycle,
  distinct-region, slot alignment and Config interaction tests passed during
  development. These are scoped observations, not fresh full-candidate or
  clean-machine accessibility evidence.
- Limitations: the broader Information priority/order and output-confirmation
  redesign remain assigned to v1.1.7. Native high-DPI and assistive-technology
  acceptance are not established by headless control renders.

#### CtrlRAM readiness after external-tool publication

- Before → After: inputs loaded before external tools became available could
  leave Replace reporting that the environment was not published. Startup and
  explicit environment refresh now requery the existing CtrlRAM readiness
  owner and publish the resulting Build state.
- Affected: CtrlRAM Replace startup loading, Message Center refresh and Build
  status, including the NT51927 three-IC workflow.
- Support status: unchanged; required external-tool safety checks remain active.
- Compatibility: a genuinely missing tool still blocks Build. No tool is
  inferred from a filename and no safety check is bypassed. General mode
  availability continues to follow the selected IC's declared capabilities.
- Verification: four startup/manual-refresh positive/negative cases and two
  notification/supersession regressions passed on the final local correction.
  Positive cases executed the actual Build path and checked output length and
  the complete output digest against the resulting report.
- Limitations: this runtime regression is not a new independent Golden output
  contract. The required tool must be present in the admitted package.

### Security

No new signing, network, update or release permission is introduced. Config
allows only validated recognition data for supported format IDs, not executable
paths or arbitrary firmware writes. Existing package allowlists, immutable
input handling, processor write bounds and publication checks remain enforced.

### Known issues

Final-source verification, exact-head firmware/release review and candidate
package acceptance are required before publication. Candidate format routes
must not be described as certified from synthetic tests alone. Deferred native
accessibility and Information redesign work remains explicit above.

### Upgrade and rollback

The supported predecessor is v1.1.5. Extract the portable package into a new
directory instead of overlaying an old installation. Back up user configuration
and run reports before rollback; v1.1.5 does not implement the new Event Buffer
Format rules and must not be used as an equivalent Desay-layout executor.
No live Catalog/Registry deployment is implied by this release.

### Downloads and integrity

Use `NvtFwCombiner-v1.1.6-win-x64.zip` on Windows x64. The package is
self-contained and includes the approved runtime tools and reference evidence.
Verify downloaded assets using the published checksums, SPDX SBOM and
provenance. GitHub source ZIP and tar archives are source downloads, not the
Windows application. Exact final sizes and hashes belong to the published
asset inventory; earlier development measurements are not final-asset claims.

## [1.1.5] - 2026-09-13

### Summary

v1.1.5 focuses on local verification
efficiency and reducing unnecessary startup and workflow-refresh work.
Firmware operations, IC support, certified output expectations and the
Windows x64 portable distribution contract remain unchanged.

### Product changes

#### Bounded parallel local verification

- Before → After: coarse sequential work and repeated preparation prolonged
  local verification. The existing verifier now overlaps independent work after
  shared restore, schedules script modules within their original shard budgets,
  and prepares independent coverage snapshots with bounded concurrency.
  Default outer concurrency remains three; `--jobs 4` is an opt-in trial,
  not a global four-process cap. UI coverage remains exclusive-first.
- Affected: developers running `python scripts/verify.py --all` on Windows;
  CI retains its separate Windows matrix and stable required checks.
- Support status: unchanged; no firmware route or evidence requirement is removed.
- Compatibility: existing timeout, cancellation, custody, cleanup and coverage
  gates remain enforced. Script collection now uses the shared pytest runner
  so pytest-style cases formerly omitted by unittest are actually executed.
- Verification: the recorded four-worker development run passed in 730.59 s
  (12 min 10.6 s), with 6,153 .NET cases and 1,054 script cases passed;
  one optional external package-lab case remained explicitly skipped. This is
  an earlier recorded source state, not a fresh final-candidate result.
- Limitations: approximately ten minutes is not achieved or guaranteed.
  Extra concurrency caused contention in that trial; default stays at three.
  This timing excludes release packaging and is not total release duration.

#### Startup resource and catalog loading

- Before → After: CtrlRAM definitions were repeatedly constructed within one
  catalog load. The existing loader now reuses complete definitions for that
  load only, and a new reload creates a fresh resolver. Message Center styles
  load with their existing deferred modal instead of the first Home surface.
- Affected: Home startup, catalog loading/reloading and Message Center.
- Support status: unchanged; profile selection, capability disclosure and
  supported IC/mode declarations retain their existing authority.
- Compatibility: no persistent catalog cache, new dependency, rendering backend,
  executable format or firmware interpretation is introduced. Failed or stale
  loads cannot become retained definitions for a subsequent catalog load.
- Verification: focused catalog-load and compiled-style regressions passed.
  A local package including the navigation fixes measured Home window median
  719.517 ms over five scored launches after one warm-up; catalog readiness
  followed the first window by a median 3329.459 ms on that development host.
- Limitations: the 700 ms window target remains unmet. Window appearance is
  not fully ready content, an OS-cold result or a clean-machine guarantee.
  These development-package observations are not final-asset measurements.

#### Complete-data workflow refresh with less reconstruction

- Before → After: CtrlRAM refresh replaced every group container, and first
  workflow entry initialized the unused page too. Matching CtrlRAM groups now
  retain their containers and expansion state while receiving complete fresh
  slot objects; unvisited workflow projections initialize on first entry.
- Affected: Merge/Replace navigation, CtrlRAM groups, Home workflow confirmation
  and catalog reload, including NT51927 three-chip CtrlRAM and NT51950 AB Code.
- Support status: unchanged; there is no new IC, layout variant or Golden claim.
- Compatibility: no field-copy cache is added. Current slots, validation,
  inspection invalidation and readiness remain with their existing owners.
  Pending refresh survives unchanged selector values; cancellation, rollback
  and page-specific context remain intact. No selected file is deleted from disk.
- Verification: two overlapping focused selections passed 213 and 58 cases,
  including ten first-activation cases and real compiled control bindings.
  Group regressions cover current-slot publication, removed subscriptions,
  expansion state, ordering and language notifications.
- Limitations: deferral moves work to the page's first use; it does not prove
  that opening both pages takes less total time. Remaining first-entry chooser
  and broader visual changes are outside this release.

### Security

No new credential, signing, network, update or release permission is introduced.
Verification optimizations preserve fail-closed history, source ownership,
process lifetime and independent Golden requirements. Package allowlists,
provenance and immutable publication checks remain unchanged.

### Known issues

Release admission requires final-source verification and all applicable
certified Golden output comparisons. Native clean-machine,
DPI/high-contrast and screen-reader acceptance is not established by headless
or development-host results. The latest measured development portable ZIP was
above 100 decimal MB, though below the existing 128 MiB ceiling; its main EXE
was below 80 MB. Final download sizes belong to the published asset inventory.
Neither approximately ten-minute verification nor 700 ms Home startup is claimed
as achieved. Customized flashmap execution approaches will be discussed after
release; this version does not implement vendor-specific maps or rule authoring.

### Upgrade and rollback

Extract the Windows portable ZIP into a separate directory and retain the
previous v1.1.4 directory for rollback. No irreversible user-data migration,
new saved-rule format or automatic Launcher activation is introduced. Existing
managed-distribution admission remains unchanged; local candidate packages are
not published update sources. Firmware expectations and reference classifications
remain those of the preceding release.

### Downloads and integrity

The Windows x64 package is `NvtFwCombiner-v1.1.5-win-x64.zip`.
At publication, verify the versioned checksum inventory, SPDX SBOM and provenance
against the exact downloaded package and source. The separate distribution
Launcher retains its existing five-asset evidence set; GitHub source archives
are separate downloads. Development builds still labelled 1.1.4 are not
v1.1.5 release assets and must not be substituted for the final candidate.

## [1.1.4] - 2026-09-10

### Summary

Release candidate, not yet published. This version improves input feedback,
Report navigation and Memory Layout readability, and adds the opt-in AB Dummy
DP workflow. Existing IC support status is unchanged; the new reference inputs
are not additional output certifications. Windows x64 portable distribution
remains the supported delivery format.

### Product changes

#### Input cards and validation feedback

- Before → After: selected files could hide CtrlRAM size/target guidance and
  long metadata could crowd neighboring fields; shared input cards now retain
  Max Size/Target Addr and align file actions, metadata and optional disclosures.
  Applies to Standard, AB and CtrlRAM inputs, including shared/cascade targets.
- Error/Warning badges and blocked Build use the shared nearby information
  card with adaptive placement, explicit sizes and repeated-byte values.
  Report Summary gives a readable description while Issues retains exact facts.
- Perfect-family filename hints are suppressed only for the declared complete
  family; partial-family and unrelated-IC hints remain. These presentation
  changes do not weaken validation or authorize different output bytes.
- Affected: Standard Merge, AB and CtrlRAM input cards and validation feedback.
- Support status: unchanged; no new IC or workflow is enabled by these UI changes.
- Compatibility: existing inputs and validation rules remain; size and target
  guidance stay visible after selection without changing file contents.
- Verification: existing focused shared-card and diagnostic-popup tests cover
  selected-file guidance, typed target data and adaptive placement; final
  candidate verification remains required.
- Limitations: native DPI, high-contrast and screen-reader acceptance is incomplete.

#### Memory Layout

- Before → After: dense CtrlRAM sections obscured the main layout; the overview
  now emphasizes declared TP/DP context and opens separate contiguous
  Master/Slave target lanes on interaction. Nonadjacent regions are not merged
  merely because they share a source file.
- Leaf cards display range, size and source nearby; they fit the viewport,
  close on exit/Escape, retain readable unscaled text during lift and connect
  to their selected segment. Supporting details initially show at most three
  rows; expanded rows retain address ordering. Decorative primary-rail seams
  are removed without changing addresses or true Unmapped regions.
- Shared connector drawing is separated from interaction lifecycle. Firmware
  classification/range ownership remains upstream; no UI-derived byte rules.
- Affected: Standard, AB/Dummy and CtrlRAM Memory Layout and shared controls.
- Support status: unchanged; context references do not promote IC support or
  independent Golden certification.
- Compatibility: display context reuses declared maps; existing firmware byte
  operations, Report metadata authority and output layout remain unchanged.
- Verification: bounded maintenance evidence includes a 72-case popup/control
  run and a separate 33-case shared-consumer run, not one full release or all-IC
  certification. The actual final candidate still requires its complete gates.
- Limitations: native accessibility/DPI coverage remains incomplete; small
  physical ranges use interaction tiers rather than independent overview cuts.

#### AB Dummy DP

- Before → After: AB required a DP input; the optional, default-off checkbox
  permits the owner-approved TP-only construction for NT51919/NT51929/NT51932/
  NT51950/NT51951. Enabling requires confirmation, excludes DP input and fills
  non-TP output areas with `0xFF` under the existing profile map.
- Existing AB mode remains unchanged when disabled. Inputs must be reselected
  when needed after changing options; no saved file is deleted from disk.
- Verification: six independent complete-output map cases passed under the
  accepted Dummy contract. These are not newly certified Dummy Golden cases
  or promotion of an IC's support status; normal certified Golden execution
  remains required on the final release candidate.
- Affected: AB workflows for NT51919/NT51929/NT51932/NT51950/NT51951.
- Support status: unchanged; Dummy DP is opt-in and is not a new certified Golden claim.
- Compatibility: default-off retains normal AB behavior; enabling deliberately
  replaces non-TP output areas with dummy bytes and requires confirmation.
- Limitations: input-only references do not supply independent Dummy expected
  outputs; only the accepted map-based contract is claimed for those tests.

#### Reports, delivery and navigation

- Before → After: separate current/history report entry points and crowded
  settings become one report list and clearer filename/folder controls.
- Run reports now opens one newest-first history table with run date, IC,
  type, result and issue count. Load Report remains available at this level
  even when history is empty. Detail views have a consistent return path;
  deletion uses an explicit confirmation and retains keyboard focus.
- Report Changes uses clearer range cards and recorded reasons such as CRC
  processing; raw runs and original diagnostic evidence are retained. Raw
  report copying stays in its own content area. Incomplete imported outcomes
  no longer appear as a fabricated successful run.
- Output filename and bundle-folder editing are separate in Build settings;
  the effective output/report/receipt identity stays consistent. Source files
  use the existing disclosure style. Cancel/retry and invalid-name checks remain.
- Leaving or changing relevant pages with selected files uses consistent
  confirmation. Support Matrix scrolling/layout and the existing Settings
  Version view are refined without enabling a new Launcher/update authority.
- System activity uses stable selected/focus states, nonempty Warning/Error
  filtering and optional Debug disclosure, separate from immutable reports.
- Affected: Run reports, Report detail, Build settings, System activity,
  Support Matrix and existing Settings Version view.
- Support status: unchanged; no Launcher/update authority is enabled.
- Compatibility: existing report evidence is retained; no irreversible saved-data
  migration is introduced, and destructive actions still require confirmation.
- Verification: existing focused control tests exercise selection, keyboard
  focus, nonempty activity filters and compact text bounds; they do not establish
  complete native or persistent-history replay coverage.
- Limitations: Report physical-section grouping and remaining native
  accessibility acceptance are deferred.

#### Release test references

- Before → After: reference selection expands from 35 to 40 canonical cases:
  25 Direct output Goldens, three input-only cases and twelve fact-scoped
  aliases, with 174 unique artifacts including 164 BIN files.
- The two NT51927 CtrlRAM cascade input sets and their three dependent aliases
  are included for manual testing of the packaged application. They have no
  independent expected outputs and do not establish output parity. Their BINs
  and case provenance already exist in GitHub source; no duplicate evidence
  tree or nested archive is introduced.
- All 11 strict-output and 14 approved-bounded-difference Golden contracts,
  source closure, hashes and inert provenance-file restrictions remain intact.
- Affected: Windows portable package reference inputs and their source provenance.
- Support status: unchanged; three input-only cases remain reference-only.
- Compatibility: package references expand without changing original inputs,
  expected outputs or declared difference bounds.
- Verification: 103 focused canonical/synchronization cases and seven package
  policy cases passed. Those policy dry runs are not a completed application
  package smoke or fresh execution of every certified output case.
- Limitations: final candidate Golden execution and real package validation
  remain required before publication.

### Security

No additional credential, signing or update permission is introduced. Reference
files remain closed by the approved allowlist, hashes and provenance. Governance
finalization preserves original change records and their review obligations;
it does not waive certified output comparisons or protected release checks.

### Known issues

First-entry IC-context behavior, Report physical-section grouping, custom-option
redesign and remaining native DPI/high-contrast/screen-reader acceptance move
to 1.1.7. Startup/local-verifier performance stays in 1.1.5; family/state cleanup
and DP Replace retirement stay in 1.1.6. Desay/NT51928BT intake does not become
new runtime support in this release. No end-to-end release-time reduction or
complete native accessibility pass is claimed.

### Upgrade and rollback

- Use a separate extracted `NvtFwCombiner-v1.1.4-win-x64.zip` directory and
  retain the previous portable directory for rollback. No irreversible user
  data migration or automatic Launcher activation is introduced.
- Use the published SHA-256 inventory, SBOM and provenance to verify the actual
  package/source identity when available. Candidate assets and successful
  publication must not be inferred from this changelog.
- Focused local evidence does not replace final source CI, fresh execution of
  every applicable certified Golden output, package smoke, visible startup or
  required owner evidence. These final release gates are still pending.

### Downloads and integrity

The intended Windows x64 download is `NvtFwCombiner-v1.1.4-win-x64.zip`.
At publication, verify the versioned checksum inventory, SPDX SBOM and provenance
against the downloaded asset and exact release source. GitHub source archives
are separate from the Windows portable package. This candidate entry does not
claim that any final assets or download links have already been published.

## [1.1.3] - 2026-09-05

### Summary

v1.1.3 consolidates CI and release-efficiency improvements previously
allocated across v1.1.x. Firmware output bytes, supported IC/mode behavior,
desktop UI and the approved package layout are unchanged. The protected release
workflow retains source verification, package and public-download gates.

### Product changes

#### Isolated CI and exact-source release verification

- Before → After: repository-script shards ran serially on one runner and
  release repeated source verification while admission bound CI to the PR head;
  the three existing shards now run on isolated Windows runners. Release
  admission additionally requires the actual source's
  latest successful push-to-main CI attempt, then freshly executes every
  applicable certified Golden output case. Shared test methods now expose
  each canonical case identity; direct Golden, TP-only and alias checks remain
  separately identifiable, so a passing sibling cannot stand in for a missing case.
- Affected: CI and release verification only; no IC/mode/persona behavior changes.
- Support status: unchanged/support-neutral.
- Compatibility: the existing verifier, required check names, complete project
  inventory, coverage and discovery/TRX checks remain. Local full verification
  retains its serial execution to avoid shared-directory and lock-file mutation.
- Verification: targeted workflow/admission/orchestration regressions passed.
  The complete orchestration module passed 197 tests with four existing platform
  skips; missing, duplicate, failed and skipped Golden-case negatives are covered.
  A fresh per-case run passed all 25 canonical output cases, the complete 1,172
  Bootstrap and 25 GoldenRegression tests, with zero skips. All 71 promotion-policy
  tests passed, including public-evidence metadata exclusion.
  Every publication requires fresh Golden execution and exact-source CI.
- Limitations: no complete GitHub elapsed-time reduction is claimed. Golden,
  package, approval and public-download gates cannot be replaced by cached
  results or matching hashes alone.

#### Reliable public-download smoke

- Before → After: an inapplicable historical parity dependency could suppress
  post-publication smoke; smoke now runs after successful candidate and
  promotion jobs when the workflow has not been cancelled.
- Affected: post-publication package verification, not application behavior.
- Support status: unchanged/support-neutral.
- Compatibility: the protected workflow remains the publication owner; no new
  write permission, package format or asset replacement behavior is introduced.
- Verification: regression coverage exercises failed, skipped and cancelled
  dependencies. The public download must independently pass exact asset and
  package smoke checks after publication.
- Limitations: local regression results are not evidence that the candidate
  has been published or passed clean-machine visible startup.

#### Mechanical preflight and repeatable test fixtures

- Before → After: approved workflow fingerprints, their projections, the
  CI documentation mirror and document-version headers needed manual
  synchronization; one local tool now plans and checks four fixed providers.
  Writes require explicit provider
  selection, reject CI execution and converge without unrelated changes.
  The timeout fixture uses an injected clock; the temporary Infrastructure
  seed pin is removed after completing its four-seed evidence gate.
  Non-UI test child processes suppress standalone console windows, and
  Infrastructure logs name tests running longer than 30 seconds without
  changing their deadlines or outcomes.
- Affected: contributor automation and test orchestration; no firmware metadata,
  expected-output, runtime clock or product behavior changes.
- Support status: unchanged/support-neutral.
- Compatibility: existing package/catalog generators remain their owners.
  Golden expectations, historical evidence, approvals, SDK versions and coverage
  baselines are excluded from automatic updates.
- Verification: 58 automation/contract tests passed; repeated synchronization
  changed zero files. The later version-header extension passed all 21 common-tool
  tests and changed only the two numeric headers in the actual repository.
  The Golden-allowlist pin extension passed all 23 common-tool tests and changed
  only its two existing package/smoke pins; a second write changed zero files.
  All four Infrastructure seeds reconciled 1,070 identities,
  with 1,068 passed, the two approved platform skips and zero failures per run.
- Limitations: mechanical synchronization does not approve a changed source
  payload. Four seed runs do not prove every possible execution order;
  final verification without the pin is still required.

#### Reliable CI test fixtures

- Before → After: a shell used as a test Bootstrap could mix interactive prompts
  into test-result messages, losing results or blocking completion. It is replaced
  by a small, non-interactive single-file test fixture with exact START/lifetime
  and failure-code checks. Admission-pipe tests now own their writer lifetime and
  bound their reads; package-policy tests use the active owned scratch directory
  instead of requiring an unrelated legacy temp folder on clean CI. The concurrent
  registry test now waits for all callers to share the reads and for the backup
  read to complete before advancing the primary deadline, removing a race between
  test scheduling and the simulated clock without changing product timeouts.
- Affected: CI and local test infrastructure only.
- Support status: unchanged/support-neutral.
- Compatibility: no product process protocol, firmware bytes, package contents or
  Launcher capability changes. The generated fixture uses the test runner's
  existing .NET runtime and is not distributed in the release package.
- Verification: failing regressions were reproduced before correction. The two
  prompt-environment regressions each record exactly one passing test; the complete
  Infrastructure producer reconciled 1,069 passing identities with zero skips and
  matching immutable-source/coverage evidence. All 82 package-policy tests passed.
  A controlled backup-completion interleaving reproduced the registry failure;
  the corrected test, all 13 registry cases and all 1,392 Application tests passed
  with zero skips, retaining the backup-selection and single-physical-read checks.
- Limitations: these local checks do not replace frozen-source verification,
  protected CI, fresh certified Golden execution or release-owner approval.

#### Windows-focused test scope

- Before → After: six Unix-runtime-only integration tests were maintained but
  skipped on Windows; those two FIFO/socket and four process-cleanup cases and
  their unused fixture are removed. The Windows verifier now admits zero skipped
  .NET cases, while retaining exact discovered/executed identity reconciliation.
- Affected: repository verification only; all CI/release runners already use
  Windows. Windows and shared tests, including mocked platform-boundary checks,
  remain.
- Support status: unchanged/support-neutral; no Linux or macOS release is added.
- Compatibility: firmware bytes, production Unix compatibility, package contents
  and release authority are unchanged. Removed integration coverage is recoverable
  from Git history if future non-Windows support is approved.
- Verification: per owner instruction, this deletion receives static diff,
  reference and syntax inspection without a separate test rerun. Earlier run
  counts in this entry remain historical evidence, not results after deletion.
  Final Windows CI and complete certified Golden execution remain mandatory.
- Limitations: removing cases already skipped on Windows is a maintenance
  reduction, not a material Windows elapsed-time improvement. Unix FIFO/socket
  and real process-group cleanup no longer have current integration coverage.

#### Proportionate documentation and agent workflows

- Before → After: ordinary prose inherited issue, full-structure and handoff
  ceremony; non-normative documents outside mechanically governed paths now
  use content and affected-link review, adding checks only for affected
  structure or parsed inputs. The oversized roadmap paragraph snapshot becomes
  compact routing/version checks, with one current version allocation.
  A version bump no longer requires a duplicate historical tag-index entry.
  Governance fingerprint reads are batched without changing the digest or
  historical mutation checks. Historical parity checks use the existing frozen
  review record, so updating a current workflow fingerprint does not trigger
  another historical source certification.
- Affected: contributor instructions, roadmap and documentation checks only.
- Support status: unchanged/support-neutral.
- Compatibility: normative contracts, AGENTS/governance integration, external
  permissions and historical evidence retain their existing boundaries.
  Model delegation depends on task difficulty/risk and discloses known
  configuration; no model has a permanently assigned role.
- Verification: 13 authority-boundary regressions, affected links and scoped
  review passed. Structure validation passed for the governance-rule change;
  the full Architecture project passed after the initial roadmap-test reduction.
  All 114 governance regressions passed after the Git-read optimization.
  All 46 parity-contract tests passed after correcting the historical binding
  selection; original source-transfer and package-source rejection tests remain.
- Limitations: no new documentation-control framework is introduced. UI work
  and all other existing UI corrections are consolidated in v1.1.4 under the
  latest owner allocation. Performance work follows in v1.1.5; neither these
  items nor v1.2.0 Launcher work are brought into this CI/release candidate.

### Security

Release admission now requires exact-source CI in addition to the existing
PR-head evidence. Public source-CI evidence retains only fields used for admission,
excluding unrelated actor, author-email, runner and step metadata from raw API
responses. Protected branch/environment checks, immutable assets,
package allowlists, independent Golden expectations, full-output comparisons,
SBOM/provenance and external owner approval remain mandatory. The synchronization
tool cannot write in CI or perform publication, staging, commits or approvals.
No firmware execution or processor write-range boundary changes.

### Known issues

The protected workflow requires fresh candidate verification, exact-source CI,
package smoke, release-owner/environment approval and public-download evidence;
local test results are not substitutes for these publication gates.
The owner approved v1.1.3 redistribution of the unchanged 35-case/158-file
public Golden reference payload on 2026-09-05; its version/date guards and the
two mechanically derived package/smoke pins are synchronized. Canonical payload
bytes and historical evidence are unchanged; final release gates still apply.
Complete source-CI and release timing will be
reported from actual GitHub runs; no measured end-to-end percentage is available.
Existing-screen UI corrections are consolidated in v1.1.4; measured startup
and first-open performance follows in v1.1.5. The Dummy DP checkbox and its
firmware behavior also belong to v1.1.4. Agent/document/minimality work is
combined in v1.1.6; General and saved/custom rule authoring is deferred to
v1.2.4-v1.2.6. IC family/rule-authoring UI is deferred to v1.3.0; its detailed
screen and editing contracts remain to be defined.
This release adds no Dummy DP or Launcher activation feature.

### Upgrade and rollback

No saved-data, profile or firmware-output migration is introduced. After
publication and integrity verification, keep the verified prior package when
installing v1.1.3; rollback uses that retained package and the existing recovery
contract. This release does not alter the managed-installation protocol.

### Downloads and integrity

After protected publication, the Windows x64 portable download is
`NvtFwCombiner-v1.1.3-win-x64.zip`, accompanied by
`NvtFwCombiner-v1.1.3-win-x64.spdx.json` and
`NvtFwCombiner-v1.1.3-win-x64.provenance.json`. Verify the published checksum
inventory and candidate manifest, exact asset digests and source identity before
installation. Existing separate distribution assets retain their approved
layout. GitHub-generated source ZIP/tar.gz downloads are source archives, not
the portable application. Published-asset smoke and required visible/clean-machine
evidence remain distinct gates.

## [1.1.2] - 2026-09-04

### Summary

This support-neutral release aligns completed repository, verification,
selector, evidence, and DPCMI work with their canonical documentation. It does
not promote support or change firmware output bytes.

### Product changes

#### Repository document convergence

- Before → After: completed D1-D7, C1, and boilerplate cleanup evidence was
  described alongside stale planning language; canonical entrypoints now record
  the completed cleanup as historical evidence without creating a new inventory,
  work-list, or archive framework.
- Affected: repository documentation entrypoints, roadmap, handoff, manifest,
  and release documentation only; product workflows are unchanged.
- Support status: unchanged/support-neutral; no IC, mode, profile, firmware
  range, output byte, output name, or support state is promoted or removed.
- Compatibility: no saved-data, package, profile, or runtime migration is
  introduced; frozen historical identities and deletion evidence are retained.
- Verification: existing final D1-D7 and C1 evidence remains historical; the
  protected release process must prove the canonical full verifier and release
  gates without a waiver.
- Limitations: this does not authorize further cleanup, archival, relocation,
  regeneration, or a second documentation-control framework.

#### Bounded verification workflow

- Before → After: verification work had stale release wording; the
  completed bounded script sharding and deadline work is recorded without
  skipping a gate or adding another verifier.
- Affected: developer verification and CI orchestration documentation only;
  desktop authoring, firmware execution, and package behavior are unchanged.
- Support status: unchanged/support-neutral; no route, IC, profile, processor,
  integrity rule, or support state is promoted.
- Compatibility: the canonical verifier remains the only verifier and existing
  CI/package contracts remain in force.
- Verification: focused evidence is complete; the protected release process
  must prove full verification and CI without a waiver.
- Limitations: this release does not skip any verifier, CI, package, smoke,
  approval, publication, or fresh-download gate.

#### AB selector context correction

- Before → After: a cold start could show unrelated IC choices or an empty
  Mode when opening AB Code; the selector now publishes the active AB context
  and intended IC catalog without changing AB firmware behavior.
- Affected: AB Code entry, Mode display, and IC menu for the existing selector
  route.
- Support status: unchanged/support-neutral; no AB IC, mode, profile, or
  firmware route is promoted.
- Compatibility: no saved-data or output migration is required; existing
  Standard and AB selection behavior remains compatible.
- Verification: focused cold-start and mode-transition regression evidence is
  complete; the protected release process must prove release-wide verification.
- Limitations: AB DP metadata-layout work remains separately allocated; this
  correction does not add Dummy DP behavior.

#### Public NT51929 certified input evidence

- Before → After: the release snapshot did not contain the certified
  input-only observation; it now records the public NT51929 evidence as a
  release-snapshot input without changing executable expectations.
- Affected: release-snapshot evidence documentation for NT51929 only.
- Support status: unchanged/support-neutral; the observation does not promote
  an IC, mode, profile, route, or support claim.
- Compatibility: no profile, route, expected output, Golden parity, or output
  byte contract is added.
- Verification: the admitted evidence is limited to its certified input scope;
  the protected release process must prove full verification and release-owner
  approval.
- Limitations: the observation is not expected-output evidence and cannot be
  used as a Golden-parity or support-certification claim.

#### Perfect-family DPCMI CMD Page authority

- Before → After: Standard naming could use compact-header DPCMI bytes and
  display `D0200`; Standard NT51919/NT51929/NT51932 now reads only CMD1 Page 0
  `[0x401A,0x401D)`, producing the intended `D2004` naming while the existing
  NT51929 Golden output SHA and output bytes remain unchanged.
- Affected: Standard Merge DPCMI-derived DP version/Jira naming for
  NT51919/NT51929/NT51932; AB retains A/B `[0x401A,0x401D)` and
  `[0x4401A,0x4401D)` reads, and General has no DPCMI reader.
- Support status: unchanged/support-neutral; no support promotion, route
  expansion, or General DPCMI capability is introduced.
- Compatibility: compact `[0x66,0x69)` observations remain historical only;
  FWConfig and unrelated metadata remain unchanged.
- Verification: final DPCMI evidence is recorded for the existing path, with
  exact targeted coverage; the protected release process must prove the full
  verifier, CI, package, and release approval.
- Limitations: Dummy DP is post-1.1.2 and unallocated; this change does not
  alter AB behavior, FWConfig, unrelated metadata, or Golden output bytes.

### Security

The protected workflow remains the sole remote release mutator. One canonical
verifier, declared profile authority, and existing range ownership remain in
force; no security or permission boundary changes in this release.

### Known issues

Dummy DP remains unallocated after v1.1.2. Launcher remains secondary; bounded
Launcher development begins in 1.2.0 and activation remains separately gated.
The protected release process requires full verification, protected CI, package
and smoke checks, release approval, publication, and fresh-download integrity
verification without a waiver.

### Upgrade and rollback

No migration is introduced by this support-neutral release. Once the protected
workflow publishes the stable Release, install the verified v1.1.2 package
beside the prior verified package; rollback remains reopening that retained
package under the existing recovery contract.

### Downloads and integrity

The approved Windows x64 package and its accompanying SBOM, provenance,
manifest, and checksums are available only after the protected workflow
publishes the stable v1.1.2 Release. Once published, verify the exact asset
SHA-256 digests and fresh-download package smoke evidence before installation.

## [1.1.1] - 2026-09-02

### Summary

This support-neutral release repairs and simplifies the verification, test,
Windows CI, and stable-release architecture reserved after v1.1.0. It changes
no firmware composition behavior, UI workflow, supported IC/mode, output byte,
or output naming, and it does not enable Version deployment.

### Product changes

#### Verification and protected release admission

- Before → After: repository-root discovery, capability-history scanning,
  timing-sensitive fixtures, and repeated CI orchestration could make a valid
  candidate slow or fail for environmental reasons, while release admission
  reused checks across mutation boundaries; the canonical verifier now keeps
  scratch work in the fixed test area, uses deterministic bounded evidence,
  accepts exact component manifests through one aggregate verdict, and gathers
  fresh repository admission immediately before tag and Release mutations.
- Affected: developer verification, Windows CI producer/finalizer lanes,
  package-source evidence, protected stable-release promotion, and post-publish
  audit only. Desktop authoring, firmware profiles, planners/executors,
  processors, reports, and end-user composition workflows are unchanged.
- Support status: unchanged/support-neutral; no route, IC, mode, profile,
  firmware range, integrity rule, Golden result, or support state is promoted,
  removed, or inferred.
- Compatibility: the ordinary stable Windows x64 package contract resumes after
  the one-release v1.1.0 manual-only exception. Existing Launcher, package,
  manifest, SBOM, provenance, and rollback contracts are reused; publishing
  this Release does not deploy a Catalog/Registry source or enable Version
  deployment.
- Verification: exact-head protected CI covers the canonical structure,
  Python/worker, .NET build, Bootstrap, UI, Domain, Application,
  Infrastructure, Profile Contract, Golden Regression, and Architecture lanes.
  The stable workflow must additionally pass its full verifier, closed package
  smoke, protected-environment approval, immutable tag/Release checks, exact
  ten-asset audit, and independent fresh-download verification.
- Limitations: unrelated diagnostics, selector/Settings UI, Memory Layout,
  Report, Golden-evidence, Installer/Launcher experience, authoring, and
  analyzer work remains deferred to later v1.1.x releases. No Catalog or
  Registry cutover is included.

### Security

The workflow remains the sole remote release mutator. Repository admission is
collected with bounded read-only GitHub requests at candidate, pre-tag, and
pre-Release boundaries; unresolved P0/P1 findings, missing required checks,
unprotected main or tags, ruleset bypass, identity drift, mutable Release state,
or asset/hash mismatch fails closed. No signing key, firmware authority, or
runtime permission boundary changes in this release.

### Known issues

On the current local host, the final broad verifier completed structure,
Python/worker, build, and 5,282 .NET tests with zero failures before the .NET
coverage lane reached its fixed 600-second ceiling; Golden Regression and
Architecture were the two not-yet-started projects. The exact same source head
passed those projects in the protected canonical `core` CI shard. This is
recorded as a local duration residual, not as a fully green local run; the
formal release workflow remains fail closed and must pass before publication.
Post-merge main CI run `33536867503` also observed one intermittent
`WindowsAbandonedProcessReleasesWriterForRestartConvergence` failure when its
helper marker did not appear within ten seconds; the same exact source commit
passed that test in PR CI and on the local host, so its root cause is not
claimed closed.
Version deployment remains disabled. All approved later v1.1.x product work is
unchanged and deferred.

### Upgrade and rollback

Install or extract v1.1.1 beside the retained v1.1.0 folder; do not overlay a
verified installation. No saved-data migration, Catalog/Registry deployment,
firmware-output migration, or automatic activation is introduced. Rollback is
to close v1.1.1 and reopen the retained verified v1.1.0 package or managed
installation according to the existing Launcher recovery contract.

### Downloads and integrity

Use only the stable `v1.1.1` GitHub Release. Its ordinary Windows release set is
the versioned Application ZIP, SPDX SBOM, provenance, candidate manifest, outer
SHA-256 list, and the existing five-file Distribution Launcher evidence set;
GitHub-generated source ZIP/tar archives are separate source downloads. Verify
every published SHA-256 and the ZIP's closed `SHA256SUMS.txt` before use.

## [1.1.0] - 2026-09-01

### Summary

This release republishes the frozen v1.0.8 Application behavior as a direct
Windows x64 manual-download package. It intentionally does not enable the
managed Launcher, Setup, Catalog, Registry, automatic-update, or Version
deployment path and does not change firmware composition bytes.

### Product changes

#### Manual-only Windows distribution

- Before → After: the stable packager assumed every 1.x package was a managed
  update payload with a version-scoped Launcher and packaged reference
  evidence; v1.1.0 now has one explicit `manual-only` mode that produces an
  Application ZIP for users to extract and run directly.
- Affected: only release packaging, manifest admission, package smoke, and
  release documentation. The Desktop Application, profiles, processors,
  firmware workflows, and output naming remain the frozen v1.0.8 behavior.
- Support status: unchanged/support-neutral; no IC, route, profile, range,
  processor, integrity rule, output byte, or output naming is promoted or
  altered.
- Compatibility: schema 1.3 marks this package as `manual-only`; the managed
  Version verifier rejects it fail closed. It is not a Setup, update-Catalog,
  Registry, Launcher, or automatic-update candidate.
- Verification: release policy tests, schema 1.1/1.2 compatibility and 1.3
  admission/rejection probes, PowerShell mode guards, and real Infrastructure
  and Architecture regressions cover the bounded packaging contract. Exact-
  head review, package smoke, and fresh-download startup remain release gates.
- Limitations: this release does not enable managed installation or Version
  deployment, does not publish reference evidence, and uses the explicit
  single-release verifier waiver recorded for v1.1.0.
- Package contents: the ZIP retains the self-contained Windows x64
  Application, built-in runtime profiles, capability policy, CRC worker,
  approved legacy Combiner, legal notices, closed manifest, and checksums. It
  omits Launcher, Bootstrap, Setup, deployment data, and all reference/Golden
  evidence payloads.
- Published assets: exactly
  `NvtFwCombiner-v1.1.0-win-x64.zip`, its SPDX SBOM, and its provenance JSON.

### Security

The canonical packager still binds the exact clean source commit, validates a
closed manifest twice, hashes every shipped file, self-tests the CRC worker,
and emits adjacent SBOM and provenance. The tag is immutable and must bind the
reviewed protected-main SHA/tree and all three published asset digests.

### Known issues

The broad `python scripts/verify.py --all`, the structure-only completion gate,
and managed release workflow are explicitly waived only for this manual-only
release because of the known shadow-output repository-root failure recorded in
release run `33454068996` and the 600-second capability-history timeout. The
waiver does not claim those gates are green; v1.1.1 is reserved for the test,
verification, and release architecture review. Version deployment is not
enabled in v1.1.0. The clean-Windows profile-load, synthetic preview/build,
and report-generation workflow is also waived for this one release; only the
current Windows host's closed-package and visible-startup evidence is claimed.
The candidate uses direct semantic schema 1.3 admission/rejection probes, but
the durable committed mutation matrix remains part of the v1.1.1 verification-
architecture work; marker tests are not claimed as equivalent coverage.

### Upgrade and rollback

Extract the ZIP into a new folder and run `NvtFwCombiner.exe` directly; do not
overlay an existing managed installation or portable folder. The manual
extraction and rollback procedure itself does not mutate Launcher, Catalog,
Registry, or Version state; inherited Version-page actions remain unchanged
and are outside this release deployment. Rollback is to close the Application
and reopen the previously retained verified folder.

### Downloads and integrity

The GitHub Release uploads exactly three product/evidence assets: the Windows
x64 ZIP, SPDX SBOM, and provenance JSON. GitHub-generated source archives are
not product packages. Verify the published SHA-256 digest of all three uploaded
assets and the ZIP's closed `SHA256SUMS.txt` before use. No Launcher, Setup,
Catalog, Registry, automatic-update, Version-deployment, or reference asset
belongs to the v1.1.0 Release.

## [1.0.8] - 2026-09-01

### Summary

This support-neutral Windows candidate adds explicit Catalog notification
policy and a bounded update-source deployment command, makes release
verification deterministic inside the fixed test area, includes the approved
canonical Golden snapshot, and refines the first-launch visual defaults. It
does not change firmware composition bytes or promote additional firmware
support.

### Product changes

#### Catalog v2 notification policy and update-source deployment

- Before → After: Catalog v1 could notify for every newer entry and update-
  source deployment required several manual steps; Catalog v2 now assigns each
  retained entry exactly `manual-only` or `notify`, while one bounded Windows
  command validates and deploys one exact published package through the
  existing Catalog publisher.
- Affected: managed update checks, explicit Check/Install actions, Catalog v1
  and v2 publication, and the Windows update-source deployment workflow.
- Support status: unchanged/support-neutral; no IC, route, profile, range,
  processor, integrity, naming, or firmware-output support is promoted.
- Compatibility: Catalog v1 remains the backward-compatible path for the real
  installed v1.0.7-to-v1.0.8 canary. Catalog v2 is a separate strict schema;
  `manual-only` suppresses automatic notification but does not disable an
  explicit Check or Install action.
- Verification: strict v1/v2 validation, v2-preferred reading with fail-closed
  invalid-v2 handling, notification filtering, persistence compatibility, and
  mutation-order behavior have focused automated and independent review
  evidence. The deployment wrapper has focused fake-GitHub and filesystem
  custody coverage without writing to a live update source.
- Limitations: the real installed Catalog v1 canary, staged Catalog v2 canary,
  and separately approved live Registry cutover remain release gates.

#### Windows release verification and canonical Golden snapshot

- Before → After: local verification could use incidental temporary locations
  and CI retained non-Windows lanes; verification now uses the declared fixed
  test area, CI is Windows-only, and package admission includes the approved
  canonical snapshot of 25 direct Golden cases plus nine self-contained
  fact-scoped aliases.
- Affected: repository verification, direct narrow tests, Windows CI, release-
  package construction, package policy, and packaged smoke validation.
- Support status: unchanged/support-neutral; the snapshot records existing
  evidence and does not infer support, firmware rules, or expected bytes.
- Compatibility: the fixed-area contract changes only test scratch placement.
  Package validation preserves the existing application and Launcher asset
  identities while admitting only the declared canonical evidence paths.
- Verification: focused verifier-confinement, Windows workflow, canonical-
  Golden validation, package-policy, dry-run package, and smoke-policy checks
  cover the accepted 34-case and exact packaged-path projection.
- Limitations: frozen-head full verification, final package construction,
  visible and clean-machine smoke, hashes, SBOM, provenance, and fresh-download
  verification remain mandatory before publication.

#### Light first-launch default and Launcher progress alignment

- Before → After: a fresh preference state followed the System theme and
  Launcher progress presentation was not consistently aligned; a fresh first
  launch now opens in Light theme and Setup progress text and bar use the
  aligned Launcher layout.
- Affected: Desktop first-launch theme selection and Distribution Launcher
  Setup progress presentation.
- Support status: unchanged/support-neutral; no firmware or managed-version
  execution behavior changes.
- Compatibility: an existing persisted theme choice remains authoritative;
  only a fresh preference state receives Light. Setup progress remains a
  projection of the existing typed installation stages.
- Verification: focused UI smoke tests cover fresh and persisted theme
  behavior plus Launcher layout.
- Limitations: final packaged Desktop and Launcher visible smoke remains a
  release gate; broader selector and Settings Version proportion refinements
  remain assigned to v1.0.9.

### Security

Catalog and package input remains strict, immutable, and fail closed. The
deployment command validates the exact stable GitHub Release and canonical ZIP,
retains downloaded-byte custody through admission, rejects broad source roots,
does not overwrite existing packages, and delegates Catalog mutation to the
existing locked publisher. Verification scratch work remains confined to the
declared fixed test area.

### Known issues

Three dependent aliases still lack an independent expected output and remain
input-only evidence until their v1.1.x evidence work. Measured test-runtime
reduction remains a later v1.0.x item. Selector spacing, CtrlRAM outline and
anchor consistency, wrapped filename/badge spacing, and Settings Version page
proportion refinements remain v1.0.9 work and do not block this candidate.

### Upgrade and rollback

Before live publication, a real installed v1.0.7 client must discover and
install v1.0.8 through Catalog v1; the resulting v1.0.8 installation must then
pass the staged Catalog v2 canary. This candidate entry does not claim either
canary has passed. Under Catalog v2, `manual-only` suppresses the automatic
prompt while explicit Check and Install remain available. Keep the verified
v1.0.7 installation retained so rollback can select that untouched version.

### Downloads and integrity

Candidate identity alone is not publication evidence. Formal publication must
provide the canonical `NvtFwCombiner-v1.0.8-win-x64.zip` application package
and separate `NvtFwCombiner-Launcher-v1.0.8-win-x64.exe`, together with the
closed manifest, SHA-256, SBOM, and provenance sidecars required by release
policy. Use only assets from the exact stable v1.0.8 GitHub Release and verify
the published outer SHA-256 list before deployment.

## [1.0.7] - 2026-08-31

### Summary

This release closes the first managed Distribution Launcher path: verified
first installation, terminal READY, offline launch from the managed root,
truthful byte-based setup progress, bounded recovery, and exact package
identity. It is support-neutral and changes no firmware composition bytes.

### Product changes

#### Managed Distribution Launcher delivery

- Before → After: v1.0.6 retained a tag-only Setup/Recovery source milestone;
  v1.0.7 provides the first formal Launcher path for verified installation,
  terminal READY, and source-offline launch from the managed root.
- Affected: Distribution Launcher Setup, immutable promoted-root custody,
  managed-entry admission, typed recovery diagnostics, measured installation
  progress, and exact packaged release smoke.
- Support status: unchanged/support-neutral; no IC, route, profile, range,
  processor, integrity, naming, or firmware-output support is promoted.
- Compatibility: direct launch of a selected installed application version
  remains available. Registry and Catalog schema v1 and canonical package
  identity remain unchanged.
- Verification: Application 1,367/1,367 and Architecture 251/251 tests pass.
  Formal publication additionally requires the repository final gate and two
  consecutive exact packaged install-to-READY, offline-relaunch, no-residue,
  and cleanup passes.
- Limitations: v1.0.7 does not add a new firmware capability, Catalog schema,
  delta updater, installer migration, or notification policy.

### Security

The Launcher retains exact package, release-manifest, executable, and managed-
root identity checks. Promoted custody is immutable, each Bootstrap lease is
disposed or transferred exactly once, and cancellation cannot release or leak
an unowned handle. Healthy local entry performs no Registry, Catalog, package,
or network access.

### Known issues

Catalog v2 notification policy, delta downloads, and the later unified Setup
installer remain follow-up work. These do not block direct use of v1.0.7 or its
managed Launcher path.

### Upgrade and rollback

The Launcher may install v1.0.7 into the selected managed root and keeps
verified installed versions independently selectable. A user may cancel an
offered update or directly launch a retained installed version; v1.0.6 remains
a tag-only predecessor and is not an end-user rollback package.

### Downloads and integrity

Formal publication contains the canonical `NvtFwCombiner-v1.0.7-win-x64.zip`
application package and the separate
`NvtFwCombiner-Launcher-v1.0.7-win-x64.exe`, together with the closed manifest,
SHA-256, SBOM, and provenance sidecars required by release policy. Verify the
published outer SHA-256 list before use.

## [1.0.6] - Unreleased

### Summary

This candidate integrates the reviewed managed Setup, v1.0.5 read-only recovery
diagnosis, and v1.0.6 explicit confirmed recovery execution/composition into
the first manual-only delivery path. It also adds the Distribution Launcher as
a separate closed five-asset release set. It is not yet tagged or published.

### Product changes

#### Manual Setup/Recovery and separate Launcher delivery candidate

- Before → After: v1.0.4 and v1.0.5 recorded the managed Setup, Launcher, and
  recovery source milestones without user delivery. v1.0.6 aligns those owners
  behind the canonical package entrypoint and prepares the separate five-asset
  Distribution Launcher candidate for explicit manual use.
- Affected: managed Setup/Recovery delivery, the canonical release package
  entrypoint, Distribution Launcher release evidence, and release identity.
- Support status: unchanged/support-neutral; no IC, route, profile, range,
  processor, integrity, naming, evidence rank, or firmware output changes.
- Compatibility: the existing application ZIP and its Catalog admission remain
  unchanged. Launcher assets are additive, separately verified, and excluded
  from the update Catalog. v1.0.5 is the source predecessor.
- Verification: the frozen source ledger is 134,149 production lines and 96,337
  runtime lines, split into Domain/Profiles 20,632, Application 41,047,
  Bootstrap/CLI/Desktop host 4,854, and Infrastructure/Contracts/CRC worker
  29,804. Final package construction and release smoke remain mandatory gates.
- Limitations: this is an unpublished candidate. It does not claim a final
  package, clean-machine smoke, signing, protected publication, or stable tag.
- Recovery remains explicit and confirmed; it does not add arbitrary automatic
  repair, rebind, migration, or deletion behavior.

### Security

The candidate retains the existing exact package identity, bounded Setup/
Recovery authority, closed Launcher asset set, and fail-closed payload
verification. Final release-owner review and package evidence remain required.

### Known issues

Delivery is manual-only. Final package generation, downloaded-asset
verification, Windows clean-machine Setup/Recovery smoke, and publication
approval remain open before release.

### Upgrade and rollback

No upgrade is offered by this unpublished candidate. Do not install it as a
stable release; v1.0.5 remains the immediate tagged source predecessor.

### Downloads and integrity

No GitHub Release or stable asset is published yet. The final gate must preserve
the five existing application publication assets and produce these five
additional Launcher assets, for a closed ten-asset publication set:

- `NvtFwCombiner-Launcher-v1.0.6-win-x64.exe`
- `NvtFwCombiner-Launcher-v1.0.6-win-x64.manifest.json`
- `NvtFwCombiner-Launcher-v1.0.6-win-x64.spdx.json`
- `NvtFwCombiner-Launcher-v1.0.6-win-x64.intoto.jsonl`
- `NvtFwCombiner-Launcher-v1.0.6-win-x64.sha256`

The Launcher set is additive, remains outside the update Catalog, and must pass
exact hash verification plus install-to-READY/source-offline relaunch smoke
before tagging or publication.

## [1.0.5] - Unreleased

### Summary

This tag-only identity records the already reviewed typed, read-only diagnosis
for interrupted managed Setup transactions. That source was already present in
the v1.0.4 tree; v1.0.5 adds no runtime behavior.

### Product changes

#### Fail-closed Setup recovery diagnosis

- Before → After: the v1.0.4 source tree already contained the reviewed
  RECOVERY-105A diagnosis without a dedicated stable sub-version identity.
  v1.0.5 now records that existing source milestone explicitly.
- Affected: repository identity and technical documentation only; the existing
  recovery diagnosis implementation is unchanged.
- Support status: unchanged/support-neutral; firmware behavior is unchanged.
- Compatibility: the existing Setup marker schema and canonical state remain
  unchanged and have one strict parser/codec owner.
- Verification: RECOVERY-105A passed exact-head architecture review plus 193
  Application recovery tests, 51 focused Infrastructure tests, complete
  Infrastructure, and Architecture suites.
- Limitations: this milestone never deletes, repairs, rebinds, migrates,
  downloads, launches, or retries Setup.

### Security

All observations are bounded, no-follow, exact-identity, and fail closed on
contention, replacement, malformed data, or incomplete health.

### Known issues

Action execution and user delivery remain deferred to the integrated 1.0.6
Setup/Recovery gate.

### Upgrade and rollback

No user upgrade is offered for this tag-only source milestone. Stable v1.0.4
remains its predecessor.

### Downloads and integrity

No GitHub Release, package, Catalog/Registry row, or release asset is published
for v1.0.5.

## [1.0.4] - Unreleased

### Summary

This source milestone completes the secure managed first-install backend and a
bounded distribution Launcher candidate without publishing either component to
users before the integrated 1.0.6 delivery gate.

### Product changes

#### Managed Setup and Launcher source candidate

- Before → After: version management had no complete first-install transaction
  owner or bounded distribution entry host. The existing Application and
  Infrastructure owners now provide strict payload admission, recoverable
  installation state, exact-root health inspection, and bounded Launcher entry.
- Affected: managed Setup inspection/install/recovery, embedded Launcher payload
  admission, local health routing, source coverage ownership, and Windows
  real-process regression isolation.
- Support status: unchanged/support-neutral; no route, IC, range, processor,
  integrity, naming, firmware evidence, or output byte is promoted or changed.
- Compatibility: the source tree remains compatible with the existing managed
  version contracts. No package, Catalog row, Registry row, or release asset is
  produced by this tag-only milestone.
- Verification: focused Setup/Launcher suites, complete Application and
  Infrastructure suites, exact coverage ownership, structure validation, and
  two independent scoped reviews cover the committed source candidate.
- Limitations: distribution remains disabled until the integrated 1.0.6 gate.
  Production inherited-handle containment remains an explicit R2 hardening item
  before Launcher delivery.

### Security

Embedded descriptor reads, declared payload sizes, hashes, root identity,
transaction recovery, and entry deadlines fail closed. Package publication,
SBOM, provenance, signing, clean-machine smoke, and inherited-handle containment
remain later delivery gates and are not claimed by this source tag.

### Known issues

The Launcher is not yet distributed. Its inherited process handles must be
contained to the exact child-start boundary before the integrated 1.0.6 release.

### Upgrade and rollback

No user upgrade is offered for this tag-only source milestone. Stable v1.0.3
remains the rollback and user-facing predecessor.

### Downloads and integrity

No GitHub Release, portable ZIP, Catalog entry, Registry entry, or other release
asset is published for v1.0.4.

## [1.0.3] - Unreleased

### Summary

This support-neutral patch makes Merge and Replace page-state publication
owner-scoped so live mode selectors and hidden pages cannot update each other.

### Product changes

#### Owner-scoped page publication

- Before → After: shared Boolean notification paths could accidentally
  republish a live mode selector's choices or notify the hidden workflow page.
  Named publication intents now let WorkflowSession publish shared context
  while Merge and Replace publish only their own accepted page projection.
- Affected: Merge and Replace page activation, mode selection, IC/catalog
  refresh, inspection invalidation, and repeated page transitions.
- Support status: unchanged/support-neutral; no route, IC, range, processor,
  integrity, naming, firmware evidence, or output byte is promoted or changed.
- Compatibility: XAML, saved data, firmware plans, CRC/header processing, output
  naming, and package contracts do not change.
- Verification: live TwoWay selector regressions prove accepted Merge/Replace
  modes keep a stable ItemsSource, hidden pages are not published, and repeated
  page transitions remain stable; the complete UI and architecture suites
  remain release gates.
- Limitations: pages remain retained for fast navigation; this patch does not
  introduce a page framework, event bus, or unload/reload redesign.

### Security

No network, package, updater, permission, signing, or firmware-custody behavior
changes. Existing closed manifest, SHA-256, SBOM, provenance, archive-safety,
and package-smoke gates remain mandatory.

### Known issues

None introduced by this patch.

### Upgrade and rollback

Install the verified 1.0.3 package through the existing 1.0.2 managed Version
flow. Retain a healthy installed 1.0.2 version for the existing rollback path.

### Downloads and integrity

Use only the immutable versioned Windows x64 ZIP and its matching candidate
manifest, asset checksum list, SBOM, and provenance. Publication and the
immutable `v1.0.3` tag remain separate release gates.

## [1.0.2] - 2026-08-28

### Summary

This support-neutral hotfix keeps the first user-selected mode active when
entering either the Merge or Replace page.

### Product changes

#### Stable workflow mode selection

- Before → After: the first Merge or Replace mode choice could revert when the
  live TwoWay selector rebuilt its own ItemsSource during the selection event.
  Direct mode selection now keeps that selector source stable while IC and
  catalog reconciliation retain their existing choices-first publication.
- Affected: Merge and Replace mode selectors for every declared mode and IC.
- Support status: unchanged/support-neutral; no route, IC, range, processor,
  integrity, naming, firmware evidence, or output byte is promoted or changed.
- Compatibility: firmware and saved-data contracts do not change. Because the
  immutable 1.0.0 and 1.0.1 clients cannot admit the 1.0.2 package size, 1.0.2
  is a one-time manual replacement/fresh installation; automatic managed
  upgrade from those two versions is not supported.
- Verification: real Avalonia ComboBox binding coverage exercises first-choice
  Merge and Replace selection plus 100 repeated page transitions; the complete
  UI smoke suite remains required before publication.
- Limitations: broader page-publication hardening remains scheduled for the
  later 1.0.x train; this patch does not unload pages or redesign the UI.

### Security

The complete release ZIP uses a temporary inclusive 134,217,728-byte ceiling
until reviewed package-size reduction is accepted. The separate 80,000,000-byte
application, Launcher, and Bootstrap limits plus closed inventory, hashes,
manifest, SBOM, provenance, archive safety, and stable-handle checks remain
unchanged.

### Known issues

None introduced by this hotfix.

### Upgrade and rollback

Manually replace or freshly install the verified 1.0.2 portable package. Do not
use the 1.0.0/1.0.1 Version page to install 1.0.2. After 1.0.2 is running, later
verified Catalog updates use the normal Version flow. Keep the prior verified
package separately if manual rollback is required; firmware output is unchanged.

### Downloads and integrity

Package signing is not required for `v1.0.2` under the release-owner-approved
unsigned disposition. Publication, hashes, SBOM, provenance, exact package
smoke, legal/redistribution review, and the immutable `v1.0.2` tag remain
separate release gates and are not created by this candidate change.

## [1.0.1] - 2026-08-28

### Summary

This stable version-only probe validates discovery, installation, activation,
restart, rollback, switch-back, damage reporting, and deletion against the
formal `1.0.0` package without adding product behavior.

### Product changes

#### Version-only managed-upgrade probe

- Before → After: the first stable package has no later immutable package with
  which to exercise the complete updater. A direct child changes only
  `VERSION` from `1.0.0` to `1.0.1` and rebuilds every declared version-bearing
  package identity.
- Affected: application and assembly version metadata, package and release
  identity, managed-version discovery, installation, activation, rollback,
  and switching. Firmware composition behavior and UI layout are unchanged.
- Support status: unchanged/support-neutral; no IC, route, range, processor,
  integrity, output naming, or firmware evidence is promoted or removed.
- Compatibility: the package installs side by side with `1.0.0`; the stable
  launcher can switch between the two verified installations without
  overwriting either one.
- Verification: release policy requires an annotated immutable `v1.0.0`, one
  direct parent, exact `VERSION`-only source change, closed package identity,
  and the local plus UNC managed-upgrade smoke sequence.
- Limitations: this release exists only to prove the updater with a real newer
  identity; it contains no feature or firmware-semantic change.

### Security

The same closed package inventory, SHA-256, manifest, SBOM, provenance,
Registry, Catalog, and launcher admission checks used for `1.0.0` apply.

### Known issues

The update source still depends on administrator-published Registry replicas
and a reachable Catalog root. Offline switching remains limited to healthy,
already installed, verified versions.

### Upgrade and rollback

Install `1.0.1` through Settings Version or the managed update flow. The
launcher activates it only after the exact READY handshake; users may switch
back to verified `1.0.0`, and pre-READY failure attempts the recorded healthy
rollback target.

### Downloads and integrity

Use only the immutable versioned Windows x64 ZIP and its matching candidate
manifest, asset checksum list, SBOM, and provenance. A renamed `1.0.0` ZIP is
not `1.0.1` and must fail verification.

## [1.0.0] - 2026-08-28

### Summary

The first stable NVT FW Combiner release delivers deterministic Standard
Merge, AB Merge, and CtrlRAM Replace authoring together with a managed,
relocatable Windows application update system.

### Product changes

#### Deterministic firmware composition

- Before → After: internal 0.10.x candidates required engineering validation.
  The stable package exposes the reviewed Standard Merge, AB Merge, and
  CtrlRAM Replace routes through one typed planner/executor and fail-closed
  profile authority.
- Affected: Merge and Replace workbenches, selectors, Build Settings, memory
  layout, reports, CLI composition, output naming, and supported IC matrix.
- Support status: the published matrix remains the source of truth; hidden DP
  Replace and later General workflow expansion are not promoted by this
  release.
- Compatibility: accepted 0.9.16 parity routes retain their reviewed output
  behavior. NT51951 FW2.0 cascade-2 intentionally differs only in the
  owner-approved Diff NF preservation ranges where 0.9.16 was incorrect; the
  exact candidate hash, 2,816-byte count, five half-open ranges, and all bytes
  outside those ranges are locked by the release gate. Typed validation rejects
  mismatched IC count, subtype, unsafe
  ranges, invalid integrity, and incompatible CtrlRAM inputs before mutation.
- Verification: canonical and parity regressions, exact write-range review,
  CRC worker tests, architecture gates, and declared firmware-owner evidence
  are required for the frozen release commit. CtrlRAM full bases are rebuilt
  from governed DP+TP inputs by each verified CLI and retained as typed
  precursor evidence; current reports also bind the executor-observed map id.
- Limitations: support publication, authoring availability, and release
  certification are separate. The canonical matrix declares all 64
  Standard/AB/CtrlRAM routes `Supported + Available`; that declaration is not
  inferred from a fixture. Twenty-seven routes still lack independent owner-supplied
  v0.9.16 parity fixtures, and the four NT51950/NT51951 TP-only CtrlRAM variants
  remain `Pending Test`. Those evidence debts block final certification without
  silently revoking the declared support state. Future IC and General workflow
  capability is deferred.

#### Managed application versions

- Before → After: users manually replaced portable folders. Settings Version
  now discovers a Catalog through two fixed Registry replicas, verifies closed
  packages, installs versions side by side, switches safely, reports damaged
  installations, and deletes non-active versions by explicit choice.
- Affected: Settings Version, startup update check, stable launcher, update
  source Self-test, portable package, release handoff, and local diagnostics.
- Support status: support-neutral for firmware; this is application lifecycle
  and release infrastructure.
- Compatibility: update roots and installed roots are relocatable; accepted
  Registry revision and package identities are durable and anti-rollback.
- Verification: Registry replica failover, Catalog binding, archive safety,
  install/READY/rollback behavior, formal package smoke, clean Windows x64,
  and local plus UNC upgrade labs are required.
- Limitations: the administrator must keep both Registry replicas synchronized;
  a stale replica remains integrity-safe but cannot provide failover after a
  newer revision has been accepted.

#### Stable desktop experience and evidence

- Before → After: internal screens accumulated inconsistent detail and focus
  behavior. The stable UI uses shared selectors, Build Settings, hover-only
  memory graphics, report history, system information, Settings, bilingual
  resources, and Light/Dark styling with typed Application projections.
- Affected: Home, Merge, Replace, Settings, Version, Support Matrix, reports,
  memory layout, and responsive selector presentation.
- Support status: unchanged/support-neutral; Presentation does not infer
  firmware classification, support, range, or readiness.
- Compatibility: keyboard, focus, screen-reader labels, High Contrast policy,
  and small-window layouts retain the same commands and typed workflow state.
- Verification: UI smoke, XAML contract, routed navigation, Light/Dark visual
  review, small-window checks, and Windows accessibility review apply.
- Limitations: final owner visual acceptance and clean-machine interaction are
  human release gates.

### Security

The package excludes non-allowlisted externally supplied firmware and all
credentials. It intentionally includes only the release-selected,
manifest/hash-bound Standard Merge golden fixtures used by packaged self-tests.
All other update payloads are closed and hashed; external processors remain
confined to host-created staging copies and declared write ranges, and malformed
Registry, Catalog, archive, state, or firmware input fails closed.

### Known issues

Signing and administrator-controlled network publication remain release-owner
operations. Firmware routes lacking mandatory independent evidence remain
gated, and online update availability depends on at least one current Registry
replica and its bound Catalog.

### Upgrade and rollback

Extract the portable ZIP into a new managed root and start through the stable
launcher. Later verified versions install beside `1.0.0`; activation is atomic
after READY, verified installed versions remain available for explicit switch,
and failed pre-READY activation attempts one healthy rollback.

### Downloads and integrity

The formal release provides the versioned Windows x64 ZIP, candidate manifest,
asset checksum list, SPDX SBOM, provenance, and complete release notes. Verify
the published SHA-256 values and provenance source/tag identity before use.

## [0.10.7] - Unreleased

### Summary

This internal final-effect candidate hides ordinary DP Replace authoring while
retaining its reviewed implementation and regression evidence for the later
`1.1.0` retirement-or-reopen decision.

### Product changes

#### DP Replace authoring exposure

- Before → After: DP Replace appeared as an ordinary Replace authoring choice
  for every admitted IC. The shared canonical authoring policy now marks all
  14 exact DP Replace routes unavailable, so the desktop selector and ordinary
  CLI help hide that workflow and direct authoring fails closed with a typed
  not-supported result.
- Affected: canonical authoring policy, Replace selector projection, ordinary
  CLI discovery, and typed DP authoring admission. Standard Merge, AB Merge,
  CtrlRAM Replace, General Merge, and General Replace keep their existing
  presentation and behavior.
- Retained evidence: DP Replace profiles, compiler/executor paths, publication
  classification, evidence state, fingerprints, and Golden regression remain
  intact. A test-only policy seam keeps those retained semantics executable in
  regression tests without reopening the shipped product surface.
- Support status: unchanged/support-neutral. Firmware bytes, address ranges,
  processors, CRC/header behavior, output naming, and Golden fixtures are
  unchanged.
- Compatibility: retained DP profiles and regression hosts continue to execute
  the same semantics; ordinary UI and CLI discovery no longer offer the mode.
- Verification: focused policy, Bootstrap, CLI, UI, and retained DP Golden
  suites plus the canonical full verifier are required before this candidate
  is committed. Final visual confirmation remains an owner gate.
- Limitations: DP Replace remains hidden for `0.10.7` and the initial `1.0.0`;
  retirement or reopening is deferred to owner review at `1.1.0`.

The policy separation adds 69 production nonblank lines, moving
  the exact full-production ratchet from 110,620 to 110,688 and runtime from
  75,333 to 75,383. Application moves to 33,580, Bootstrap/CLI/Desktop to
  3,498, and Infrastructure/Contracts/CRC improves by six lines to 17,673.

#### Build settings visual alignment

- Before → After: Build settings used an always-expanded source block, a large
  TP-version card, and always-editable bundle fields. The shared surface now
  follows the approved A3/T2 compact review and explicit pencil-edit flow.
- Affected: shared Build settings Presentation, source disclosure, output and
  bundle edit admission, CtrlRAM TP-version projection, and Light/Dark styling.
- Support status: unchanged/support-neutral; every existing workflow continues
  through the same shared confirmation and typed Build services.
- Compatibility: existing output naming, source summaries, CtrlRAM typed state,
  destination validation, saved preferences, and Build execution are unchanged.
- Verification: ViewModel admission coverage, production-host focus tests, full
  UI Smoke, and exact 980x720 Light/Dark A3/T2 geometry rendering.
- Limitations: this is a visual/interaction alignment only; it does not add
  workflow support, change output semantics, or close final owner visual review.

This Presentation-only alignment moves full production from 110,688 to 110,876
nonblank lines (+188). Counted runtime and all non-UI slices remain unchanged.

#### Deterministic update-source handoff and catalog identity

- Before → After: a stable release did not produce a self-contained operator
  handoff for updating the configured local or UNC source. The protected-main
  release workflow now creates a separate 30-day seed handoff after package
  smoke and release-note generation, with the aggregate catalog written last
  and the exact package staged under `packages/`.
- Before → After: regenerating an existing SemVer could replace package or
  release metadata under the same identity. Catalog generation now accepts an
  exact repeat but fails closed before rewrite when either package bytes or
  immutable published metadata differs for that SemVer.
- Affected: protected-main release automation, update-catalog generation, and
  the operator handoff used to maintain an update-source folder. Runtime
  discovery, firmware workflows, and the five immutable GitHub Release assets
  are unchanged.
- Support status: unchanged/support-neutral. No IC, workflow, firmware byte,
  range, processor, output-name, or Golden decision changes.
- Compatibility: the catalog remains update-catalog v1 and keeps previously
  published version entries. The handoff is a separate expiring workflow
  artifact, not a sixth Release asset and not an automatic network-folder
  mutation.
- Verification: focused direct and real-CLI regressions cover exact replay,
  same-SemVer byte drift, metadata drift, aggregate preservation, canonical UTC
  metadata, and catalog-last staging. The frozen candidate still requires the
  canonical full verifier, release-owner review, and protected release checks.
- Limitations: the final immutable registry/version-list path, production UNC
  evidence, signing, and managed `1.0.0` package publication remain explicit
  owner and release gates.

#### Stale Version install requests

- Before → After: Settings could retain an Install action from an older
  catalog/source snapshot and enter installation after that package was no
  longer current. The Application owner now returns typed
  `PackageUnavailable` before any repository, staging, or durable-state
  mutation.
- Affected: Settings Version install admission and the shared Version
  Management Application service. Discovery, switching, deletion, launcher
  activation, and firmware composition are unchanged.
- Support status: unchanged/support-neutral; the correction narrows unsafe
  admission without changing package identity or supported application
  versions.
- Compatibility: valid current-catalog installs behave as before. A stale row
  must be refreshed and selected again instead of acting on obsolete state.
- Verification: focused Application regressions assert the typed result and
  zero filesystem/state mutation. Frozen-candidate full verification and
  release review remain required.
- Limitations: the result does not recover or install a package that vanished
  from the current source; the user must refresh discovery and select a current
  catalog entry again.

#### Terminal DP metadata classification

- Before → After: Presentation could re-derive DP applicability from a
  lower-signal inspection fact and show an inapplicable `DP Version Unknown`
  for a terminally classified TP-only artifact. The terminal typed Application
  classification is now the single owner and Presentation only projects it.
- Affected: shared input inspection and metadata projection, including TP-only
  CtrlRAM/TP inputs. File acceptance, selector layout, composition, and output
  bytes are unchanged.
- Support status: unchanged/support-neutral. No profile, region, integrity, or
  Golden authority changes.
- Compatibility: applicable DP/FlashCode inputs retain their DP metadata;
  TP-only artifacts omit it instead of publishing a contradictory unknown.
- Verification: focused classifier, projection, architecture, and UI
  regressions protect the terminal-owner direction. Final frozen-diff review
  remains a candidate gate.
- Limitations: when compiled terminal classification is absent, the legacy
  inspection enum remains a compatibility fallback. A present compiled result
  takes priority; the enum and fallback retire together in the planned `1.1.0`
  cleanup.

#### Build uses the accepted inspection session

- Before → After: pressing Build could re-read and SHA-256 the selected
  paths, creating a second long `Inspecting` phase and coupling confirmation to
  later path contents. Standard Merge, AB Merge, and CtrlRAM Replace now open
  Build Settings from the already accepted immutable session without
  incrementing inspection work.
- Affected: routed Build entry and shared Build-settings admission for Standard
  Merge, AB Merge, and CtrlRAM Replace. A new file selection or session
  revision still performs its normal inspection.
- Support status: unchanged/support-neutral. Execution, output naming,
  declared write ranges, processors, reports, and accepted bytes are unchanged.
- Compatibility: deleting or overwriting a source path after acceptance no
  longer causes Build entry to inspect different bytes; users replace the slot
  explicitly to accept a new revision.
- Verification: real routed-event regressions require a positive pre-click
  inspection baseline, an unchanged work count, and accepted-session behavior
  for deleted or overwritten Standard, AB, and CtrlRAM source paths. The
  canonical full verifier and three frozen-diff reviews remain required.
- Limitations: accepted bytes intentionally remain in force for that selection
  revision; observing later disk contents requires explicit reselection and a
  new inspection.

### Security

Unavailable DP routes fail closed through the same hash-pinned canonical
policy used by product UI and CLI; no presentation-only bypass is introduced.

### Known issues

Final owner-visible Light/Dark and workflow-navigation confirmation remains
open. The final immutable registry/version-list path and production UNC replay
must be supplied and verified before `1.0.0`; the generated seed handoff does
not publish or mutate that network location automatically. This candidate is
not a support promotion or public release.

### Upgrade and rollback

This source candidate upgrades the repository identity from `0.10.6` to
`0.10.7`. Reverting the candidate restores the earlier authoring decision;
installed-version switching remains governed by the existing managed-version
contract.

### Downloads and integrity

No package, tag, checksum list, or public download is published by this change.
Any later package must contain the hash-pinned catalog `1.9.0` policy and pass
the canonical packaging and clean-machine gates.

## [0.10.6] - Unreleased

### Summary

This internal candidate adds a stable launcher, verified side-by-side installed
versions, and a Settings Version page so application updates can be discovered,
reviewed, installed, switched, and recovered without overwriting the running
application. It is the relocatable-folder proving ground for the first
end-user-managed `1.0.0` package; it is not itself a new public distribution.

### Product changes

#### Managed application versions and Settings Version page

- Before → After: the portable application had no typed owner for discovering or
  verifying application updates, no installed-version inventory, and no safe
  way to switch or recover between side-by-side versions. Settings now exposes
  an editable update-source folder, background and
  manual checks, verified update consent, installed/available/active/damaged
  state, release notes, explicit Install/Switch actions, and individually
  confirmed deletion of non-active versions. A stable launcher imports one
  immutable first-run seed, verifies installed payloads, performs an inherited
  ready handshake, commits activation atomically, and attempts at most one
  last-known-good rollback.
- Affected: Settings, desktop startup/handoff, the stable launcher, and managed
  application package/state adapters. Firmware composition workflows, IC
  profiles, support declarations, processor behavior, output bytes, naming,
  reports, and Golden evidence are unchanged.
- Support status: unchanged/support-neutral.
- Compatibility: no published unmanaged `0.10.5` folder is
  converted in place. Existing portable-ZIP packaging remains unchanged.
  The first user-distributed managed root is deferred to `1.0.0`.
- Verification: the isolated `artifacts/version-update-source-lab` proves
  catalog discovery, closed package verification, staged install, source and
  managed-root relocation, successful `0.10.6` activation, offline switch,
  damaged-candidate rollback, and guarded deletion. The canonical full verifier
  passes all structure, Python, CRC, .NET, UI, Golden, and coverage gates on the
  implementation commit.
- Limitations: package signing/key management, production managed ZIP,
  SBOM/provenance migration, and clean-machine end-user distribution remain
  `1.0.0` work.

### Fixes

- Package verification now hashes and length-checks every declared ZIP payload
  before `Verified` can be published; install still re-verifies the staged
  closed payload before atomic promotion.
- Catalog and archive paths share one Windows-safe relative-path grammar that
  rejects reserved device names, traversal, ADS, link/reparse, and escaping
  shapes before filesystem mutation.
- The inherited ready channel now handles malformed handles, oversized and
  malformed messages, timeout/cancellation, and the pipe-EOF/process-exit race
  with stable typed results. Real-process regressions cover successful ready,
  candidate timeout/exit rollback, rollback failure, and post-ready crash.
- Background update prompts no longer replace an already open destructive
  version confirmation, and install/activation remains behind explicit user
  consent.
- Memory Layout graphical segments are hover-only and can no longer retain a
  click/focus selection; persistent selection remains on the information rows.
- Version connection-state and trash icons expose localized, non-color-only
  automation names and tooltips, including the target installed version.

### Performance and package

- Separating focused Version Management Application/Infrastructure projects
  reduced the trimmed stable launcher from 39,384,103 bytes to 11,674,541 bytes
  (70.4%). The broader production-size/removable-module audit remains open.
- The approved capability and owner-requested upgrade-boundary hardening add
  4,340 production nonblank lines while retaining
  the predecessor ratchets plus explicit per-slice allowances. The completion
  accessibility follow-up removes an unused projection; the hardened shared
  path grammar and archive-content verifier bring the full production total to
  exactly 107,237.

### Security

- Update catalogs, packages, installed inventories, ready messages, and state
  files are treated as untrusted and fail closed on unsafe paths, undeclared
  content, hash/length mismatch, malformed input, or reparse boundaries.
- Package signing and production trust-distribution policy remain deferred to
  the first public `1.0.0`; this internal candidate does not claim signed-update
  security.

### Known issues

- The original reviewer could not be scheduled before the 2026-08-21 internal
  identity decision, but that is no longer an open review gap. Independent R2
  correction review of exact HEAD `248ab804` passed on 2026-08-22 with no
  P0/P1/P2/P3 findings after the reported ZIP64 arithmetic and seed-import
  lease defects were corrected. Subsequent `0.10.7` changes still require
  their own frozen-candidate review and do not inherit release approval.
- Public managed packaging, clean Windows x64 smoke, and release/security
  approval apply to the first end-user `1.0.0` distribution, not this internal
  folder proof.

### Upgrade and rollback

- `0.10.6` is an internal relocatable-folder proof and does not migrate or
  overwrite an unmanaged installation. A verified candidate is staged and
  promoted beside existing versions before activation.
- The launcher commits activation only after the candidate reports the exact
  expected version over its one-use ready channel. Pre-ready failure attempts
  at most one verified last-known-good rollback; installed verified versions
  remain available for explicit offline switching.

### Downloads and integrity

- No `v0.10.6` download or tag is published. Local lab packages contain only
  synthetic ReadyProbe payloads and are excluded from Git.
- The existing portable-package manifest, hashes, SBOM, provenance, and smoke
  pipeline remain unchanged and continue to run through repository verification.

## [0.10.5] - Unreleased

### Summary

This support-neutral release implements one observable, cancellable,
bounded, and user-controllable preload lifecycle while retaining typed catalog,
report, diagnostics, inspection, and external-runtime semantic owners. The
implementation is complete and PL-00 release-candidate validation is in
progress. Ancestor-package observations remain supporting performance evidence,
but the frozen reviewed tree must refresh its package, measurement, provenance,
and two exact-head CI attempts. Screen-reader review and release approval also
remain open.

### Product changes

#### Settings, Support Matrix, and pending-input readability

- Purpose: make Settings, support status, and incomplete workflow inputs faster
  to understand without changing firmware or support semantics.
- Before → After: Settings uses a compact section rail; Support Matrix cells name
  their verification state; pending layouts identify the exact required DP, TP,
  Base, or CtrlRAM input; responsive input cards keep facts visible; Browse
  remains a fixed rounded button; all buttons use project-owned visuals; and
  Memory Info aligns source, address, and length while distinguishing DP, TP,
  protected customer information, and unmapped ranges.
- Affected: Settings navigation and preferences, the read-only Support Matrix,
  pending Merge/Replace layout presentation, Browse actions, and top navigation.
- Support status: unchanged/support-neutral; no route, IC, profile, family,
  processor, or Golden observation changes.
- Localization and accessibility: English and Traditional Chinese slot, plan,
  pending, conflict, and memory labels update together; selected navigation
  remains distinct; mouse clicks leave no focus frame; and keyboard-only focus
  remains visible.
- Compatibility: profiles, schemas, firmware bytes/hashes/names, Golden evidence,
  report wire/history, CLI behavior, and execution paths are unchanged.
- Code size: the initial same-file cleanup lowered 98,135 to 98,133. The
  owner-approved complete readability surface removes 673 and adds 2,103
  physical nonblank production lines, net +1,430, setting exact ratchets to full
  99,563 and runtime 68,109. Domain plus Profiles becomes 20,634 and Application
  becomes 29,668; the other runtime slices remain unchanged.
- Verification: Desktop Release build, UI smoke, Architecture, structure/full
  verifier, scoped Polytail, and interactive dark/light layout review apply.
- Limitations: this is a presentation/readability change; it adds no updater,
  version-selection, workflow, report, or firmware capability.

#### Message Center, report, and System Information readability

- Purpose: make the existing Message Center and report-modal evidence faster to
  scan without changing what the application computes or stores.
- Before → After: the mixed three-column System Information layout becomes
  four aligned two-column fact cards; Current Report and Report History become
  two equal cards with their related actions kept together; the report modal's
  long audit sentence becomes six explicit counters above the existing evidence
  tabs.
- Affected: Message Center → Run Reports and System Information, plus the report
  modal Summary and Audit details presentation.
- Support status: unchanged/support-neutral; no route, IC, profile, family,
  processor, or Golden observation changes.
- Accessibility: selector targets span the available width, each fact and audit
  counter keeps its localized label/value relationship, and existing keyboard
  actions, focus, live diagnostics, reduced-motion behavior, and automation text
  are preserved.
- Compatibility: report data/history, diagnostics, firmware bytes and names,
  profiles, schemas, processor protocols, Golden evidence, and persistence are
  unchanged.
- Verification: XAML contract coverage, full UI smoke, Architecture ratchet,
  canonical verifier, and interactive light/dark inspection.
- Limitations: this is a visual hierarchy change only; it adds no new Report or
  System Information data and changes no existing action.

#### Unified bounded preload lifecycle

- Before → After: startup and related preparation formerly used separate
  cancellation, generation, progress, cache, and failure paths; scheduling and
  operator control now converge into one Presentation lifecycle while each
  feature keeps its existing typed semantic owner.
- Affected: catalog startup, report/history input, diagnostics, deferred views,
  external-environment discovery, and selection-triggered inspection across all
  six workflows.
- Support status: unchanged/support-neutral; no route, IC, profile, family,
  processor, or Golden observation is promoted into support truth.
- Compatibility: firmware bytes/hashes/names, report wire and history schema,
  profiles/schemas, CLI behavior, Saved Rules, settings, and processor protocols
  remain compatible.
- Verification: PL-01 through PL-07 passed their behavioral, architecture,
  accessibility automation, code-size, verifier, and Golden 17/17 gates.
  Supporting ancestor packages met the performance target, but PL-00 must repeat
  package, performance, provenance, and two same-SHA CI gates on the frozen tree.
- Limitations: stable publication remains under PL-00 until those repeat gates,
  screen-reader review, and release-owner approval complete; no aggregate cross-
  stage percentage or Build/Preview run-progress replacement is introduced.

#### Bounded local report and history input

- Purpose: make startup history, `--load-report`, manual report selection, and
  existing local preference persistence share one bounded, cancellable platform
  file adapter while keeping report/history JSON semantics in Presentation.
- Affected: desktop startup report/history restore, manual report selection,
  shell preferences, and their Application/Infrastructure file boundary.
- Before → After: unbounded `ReadAllText`/`ReadToEndAsync`, scheduling-only
  history cancellation, and a 216-line Presentation filesystem owner are
  replaced by one typed Application port and Infrastructure adapter with stable
  read handles and atomic promotion.
- Bounds: standalone reports accept exactly 10 MiB; history retains the existing
  16 MiB soft payload and 64 MiB encoded-envelope rules, including metadata
  fallback, oldest-first eviction, and previous-file preservation.
- Code size: full production falls from 97,306 to 97,303 nonblank lines. ADR
  0021 records the one-time runtime ownership rebaseline caused by moving code
  from excluded Presentation into counted Application/Infrastructure.
- Support status: unchanged/support-neutral; no IC, profile, workflow, or
  processor support fact changes.
- Compatibility: report wire/schema, history v1, settings, firmware bytes,
  Golden outputs, profiles, CLI options, and support truth are unchanged.
- Verification: exact file-boundary, history-envelope, startup/manual parity,
  architecture, full verifier, and Golden 17/17 evidence passed.
- Limitations: this boundary remains local-file-only; it adds no remote report
  source, report schema, or second Presentation filesystem owner.

#### Shell preload session and required catalog stage

- Purpose: replace catalog-specific startup flags and callbacks with one reusable
  Presentation shell lifecycle before optional startup work is migrated.
- Affected: desktop startup, required catalog loading, foreground progress,
  Retry, Cancel startup, close-time drain, focus restoration, and accessibility.
- Before → After: `CanonicalCatalogStartupCoordinator` plus MainWindow-specific
  attempt/in-progress fields become one immutable observable stage collection
  with session/stage/attempt identity and current-plus-one-prior terminal history.
- Progress: the UI keeps continuous activity motion and now shows exact catalog
  route progress plus `stage index / admitted count`; live announcements remain
  bounded to phase or percentage-decile changes.
- Failure policy: typed cold or retained-last-known-good failure remains blocking
  and offers Retry or Cancel; retry preserves the session plan, uses a fresh
  attempt number, and stale callbacks cannot update the active surface.
- Support status: unchanged/support-neutral; Application remains the sole catalog
  validation, publication, token, cache, and last-known-good owner.
- Compatibility: firmware bytes, Golden outputs, catalog routes, profiles,
  schemas, report wire/history, CLI behavior, and processor protocols are unchanged.
- Verification: catalog Application/Bootstrap parity, shell-session grammar,
  startup UI, focus, localization, accessibility, architecture, full verifier,
  coverage, and Golden 17/17 gates apply.
- Code size: full production descends from 97,302 to 97,297 nonblank lines;
  runtime production remains 67,371.
- Limitations: required catalog failure remains blocking; optional report,
  diagnostics, external-environment, and deferred-view failures remain isolated
  in their admitted lifecycle stages.

#### Optional shell preload lifecycle

- Purpose: move report-history restore, an explicit startup report, System
  information refresh, and deferred view materialization into the existing shell
  preload session so optional work remains visible and controllable after catalog
  publication.
- Affected: desktop launch-page application, startup report precedence, Message
  Center refresh, five deferred views, Retry/Skip/Cancel actions, startup trace,
  localization, accessibility, and Presentation implementation visibility.
- Before → After: one serial `ContinueStartupAsync` block with shared failure and
  cancellation state becomes a closed stage plan. History precedes the explicit
  report; diagnostics run beside that chain; views remain serial on the dispatcher
  and wait while Preview/Build owns the UI.
- Failure policy: optional failures retain one typed diagnostic and current plus
  one prior attempt, do not disable the shell or suppress independent work, and
  may retry only their failed stage or be skipped. Cancel stops and drains only
  remaining preload work.
- Progress and accessibility: the compact background disclosure shows the stage
  position and stage-local percent when truthful, otherwise indeterminate; the
  expanded immutable list exposes every admitted stage, bounded live status,
  localized actions, and reduced-motion-compatible progress.
- Architecture convergence: repository-internal ViewModel and UI projection types
  no longer form an accidental public CLR surface. Boilerplate XML summaries that
  only repeated those internal member names are removed; ownership, identity,
  firmware, range, bound, cancellation, concurrency, and other non-obvious
  invariants remain documented.
- Support status: unchanged/support-neutral; no route, IC, workflow, processor,
  profile, family, or Golden observation changes.
- Compatibility: firmware bytes/hashes/names, report wire/history schema, CLI
  behavior, settings, profiles/schemas, Saved Rules, and processor protocols are
  unchanged.
- Verification: shell-session ordering, retry/skip/cancel, operator priority,
  localization, accessibility, architecture, full verifier, coverage, and Golden
  17/17 gates apply.
- Code size: preserving the complete lifecycle and non-obvious contract
  documentation changes full production from 97,297 to 97,426 nonblank lines.
  Truthful report-byte progress adds a one-time 33 counted runtime lines, so
  runtime becomes 67,404. The named +129 full-production/+33 runtime exception
  is non-transferable and creates no later growth allowance.
- Limitations: external discovery and selection-triggered inspection remain owned
  by PL-05 and PL-07; no Report UI redesign or aggregate cross-stage percentage is
  introduced here.

### PL-05 external environment lifecycle

- Purpose: replace synchronous Bootstrap external-tool discovery with one
  bounded, cancellable Infrastructure lifecycle shared by shell preload,
  Message Center refresh, CLI dispatch, readiness, and execution leases.
- Discovery is deterministic and fail-closed at depth 16, 4,096 visited entries,
  256 manifests, 1 MiB per manifest, and 16 MiB cumulative manifest bytes;
  reparse/escape, unstable handles, invalid manifests, and hash drift publish no
  candidate. Preload never creates staging or launches a process.
- Request and publication generations are separate. Newer refresh cancels and
  drains older work; failure/cancellation retains the last known good candidate,
  while cold generation zero exposes typed blocked readiness rather than a fake
  usable environment. Startup progress is stage-local and Message Center shows
  current state, manifest count, and publication generation.
- Compatibility: external processor protocol, firmware bytes/ranges/names,
  profiles/schemas, report wire, CLI help/version precedence, and Golden data are
  unchanged.
- Verification: Application 529, Infrastructure 437 (2 declared skips),
  Bootstrap 927, and UI 481 cases contribute to the exact eight-project 3,396
  inventory; bounded discovery, malformed/oversize/reparse/cancel/LKG/
  supersession/acquisition paths, CLI order, and UI retry/refresh are covered.
- Code size: the exact implementation removes 250 and adds 984 production
  nonblank lines. The named PL-05-only amendment changes full production from
  97,426 to 98,160 and runtime from 67,404 to 68,018; the exact four slices are
  20,619 / 29,585 / 3,074 / 14,740. These become descending ratchets and create
  no budget for later tickets.

#### Coherent selected-file inspection identity

- Purpose: make selection inspection and CtrlRAM Build confirmation consume one
  coherent complete-file identity while deleting stale path/IC cache ownership.
- Affected: selected-file inspection ports/adapters, current slot projections,
  CtrlRAM Build confirmation, catalog-backed artifact classification, and tests.
- Before → After: separate before/after `FileInfo` stamps, Presentation path/base
  caches, and an unbounded IC-only compiled-classification cache are replaced by
  one cancellable complete read with exact length/SHA, request-scoped bytes, and
  current-catalog recomputation.
- Dispatch: only typed Standard Merge, AB Merge, DP Replace, or CtrlRAM roles
  invoke their inspection strategy; filename, bytes, and IC identity cannot
  select a strategy. Differential evidence retains result/diagnostic order and
  one read per distinct path against the characterized all-strategy path.
- Failure/staleness: short, trailing, changing, unreadable, cancelled, and
  same-path/same-length replacement cases cannot publish a stale content stamp;
  CtrlRAM confirms the exact SHA again before Build.
- Support status: unchanged/support-neutral; no IC, workflow, topology,
  processor, profile, family, or evidence fact changes.
- Compatibility: accepted firmware bytes, ranges, metadata semantics, output
  naming, profiles/schemas, report wire, processors, and Golden data are unchanged.
- Verification: Bootstrap 934, Infrastructure 439 (2 declared skips), and UI 482
  contribute to the exact eight-project 3,406 inventory, with Architecture,
  coverage, full verifier, Golden 17/17, and scoped R2/Polytail gates retained.
- Code size: 403 production nonblank lines are removed and 289 added, net -114.
  Full production descends from 98,189 to 98,075; runtime descends from 68,018 to
  68,016 = 20,619 / 29,584 / 3,074 / 14,739.
- Limitations: PL-06 converges identity/cache/strategy ownership only. PL-07 owns
  the reusable observable per-workflow inspection lifecycle and cancellation UI.

#### Unified selected-file inspection lifecycle

- Purpose: make all six Merge/Replace workflow sessions use one observable,
  cancellable, retryable selected-file inspection lifecycle.
- Affected: Standard Merge, AB Merge, General Merge, DP Replace, CtrlRAM Replace,
  General Replace, their selected-file inspection progress, and shared loading UI.
- Before → After: separate firmware generation/loading state, General preparation
  queues, cached projection glue, and workflow-specific task wrappers become one
  request-scoped lifecycle with a never-reused generation and one active task per
  workflow. Application and Infrastructure keep sole ownership of inspection facts.
- Progress and control: exact distinct-file/item work reports through the standard
  typed `IProgress<AuthoringInspectionProgress>` contract. Reselection cancels and
  drains obsolete work; failure exposes localized Retry, active work exposes Cancel,
  and reduced motion retains the exact static percentage without animation.
- Failure/staleness: old-generation callbacks cannot clear pending state, publish
  facts, enable Build, or overwrite a successor. Retry allocates a fresh generation
  only after the prior terminal has drained; malformed progress fails closed.
- Accessibility: the foreground catalog surface and workflow action rail reuse one
  localized loading template with bounded decile announcements and truthful percent.
- Input clarity: the typed `PendingInput` state is presented as the concrete
  prerequisite, such as `Waiting for DP BIN` or `Waiting for Reference FlashCode`;
  multi-input memory placeholders say `Waiting for required inputs` rather than
  exposing an ambiguous implementation-state label.
- Compatibility: firmware bytes, ranges, CRC/header behavior, output naming,
  profiles, schemas, report wire, processors, CLI behavior, and Golden data are
  unchanged.
- Support status: unchanged/support-neutral; no IC, family, topology, workflow,
  processor, profile, or evidence fact is promoted or removed.
- Verification: Bootstrap 934, UI 490, and Architecture 214 pass locally and
  contribute to the exact eight-project 3,414 inventory with 2 declared skips and
  Golden 17/17 retained.
- Code size: 950 physical nonblank production lines are removed and 949 added,
  net -1. Full production descends from 98,075 to 98,074; runtime descends from
  68,016 to 67,997 = 20,619 / 29,571 / 3,074 / 14,733.
- Limitations: startup preload, Build/Preview run progress, CtrlRAM run-bound metadata,
  firmware semantics, and Report/System Information layout remain separate owners.

#### Reproducible startup and preload evidence

- Purpose: make the release comparison show not only launch time but also private
  memory and the exact terminal/work evidence for every preload stage.
- Before → After: the opt-in startup trace reported timing/allocation points only;
  schema v3 additionally records bounded stage identity, terminal state, and
  nullable completed/total work, while the measurement result records working set
  and private bytes at first window, lifecycle completion, and observed peak.
- Affected: the opt-in Desktop startup trace and the repository-owned packaged
  startup measurement runner.
- Support status: unchanged/support-neutral; no route, IC, family, topology,
  workflow, processor, profile, or evidence fact changes.
- Compatibility: the runner still accepts the stable `v0.10.4` schema-v2 trace;
  candidate evidence must explicitly require schema v3. Normal application launch,
  firmware semantics, report wire, settings, CLI behavior, and Golden data do not
  change.
- Privacy and failure behavior: lifecycle evidence excludes titles, diagnostics,
  paths, report content, and firmware facts; duplicate, non-terminal, inconsistent,
  or incomplete successful work records fail the measurement.
- Code size: 295 physical nonblank production lines are removed and 358 added,
  net +63. Full production changes from 98,074 to 98,137 under the named
  2026-08-14 semantic-control owner amendment; runtime still descends from
  67,997 to 67,981 = 20,619 / 29,555 / 3,074 / 14,733. The runtime reduction
  removes redundant private array aliases from immutable Application classes
  without changing their copies, validation, ordering, or read-only properties.
  The non-transferable Presentation increase closes framework-default leakage
  across normal, hover, pressed, keyboard-focus, and disabled semantic-button
  and shell-navigation states, including the startup-completion Home focus, and
  preserves CtrlRAM inspection projection during relocalization. One shared
  semantic disabled-state owner replaces four identical role-local opacity rules.
- Accessibility closure: the optional preload disclosure now gives both its
  Expander peer and keyboard-operable header the same bounded accessible status.
  Reusing the existing Expander template style and removing the peerless host
  lowers the current full-production ratchet from 98,137 to 98,135; runtime and
  all four runtime slices are unchanged.
- Verification: focused trace serialization and Architecture contract tests,
  structure validation, scoped R2/Polytail review, canonical verifier, package
  measurement, exact-head CI, and clean-package accessibility gates apply.
- Limitations: measurements cover the exact local candidate package; official
  stable publication still requires the recorded screen-reader review,
  release-owner approval, immutable tag workflow, and downloaded-asset audit.

#### DP Replace readiness projection stability

- Purpose: prevent a reentrant DP Replace slot notification from invalidating
  the collection currently being projected into readiness state.
- Affected: DP Replace input-slot readiness refresh in the Presentation layer.
- Before → After: readiness updates enumerated the live observable slot
  collection; they now project one stable slot snapshot for each refresh.
- Support status: unchanged/support-neutral; no IC, route, workflow, processor,
  profile, or family availability fact changes.
- Compatibility: readiness rules, slot order, firmware bytes, report wire,
  profiles, schemas, CLI behavior, and Golden outputs are unchanged.
- Verification: a deterministic reentrant-mutation regression, the originally
  failing composition-run scenario, full UI smoke, architecture, verifier,
  Golden 17/17, scoped review, and exact-head CI gates apply.
- Limitations: this fixes the observed DP Replace collection race only; it does
  not serialize the UI, change notification timing, or redesign readiness.

### Security

The implemented lifecycle does not broaden filesystem, executable, firmware, or
network authority. Report input and external discovery remain bounded and
fail-closed; external processors retain reviewed-root, trust, staging-copy, and
write-range enforcement.

### Release evidence and remaining gates

- The first PL-00 package did not reproduce the 700 ms absolute startup target:
  official `v0.10.4` measured 709.271 ms and candidate `6b1c874` measured
  768.097 ms and 803.214 ms. Follow-up tracing isolated the bounded preference
  adapter's synchronous pre-await admission on the startup thread. Exact
  replacement candidate `7e7a31b` schedules that same canonical read before host
  construction and still awaits it before the window; two independent one-warmup
  plus five-run observations measured 631.132 ms and 634.589 ms. Those results
  met the 700 ms target for that ancestor package, but they do not close the gate
  for a later reviewed tree. All five preload stages were unique, terminal, and
  `Succeeded` in both supporting observations.

### Known issues

- The implementation dependency chain is complete. Any revised reviewed head
  must refresh its exact verifier, Golden, CI, package, measurement, SBOM,
  provenance, and hash evidence. Clean-machine accessibility checks and release
  approval remain external gates.

### Upgrade and rollback

When published, upgrade by replacing the complete portable `v0.10.4` folder
with the complete `v0.10.5` folder; do not overlay individual files or merge it
into a synchronized profile tree. Roll back by restoring the untouched complete
`v0.10.4` package. No report, history, settings, profile, schema, or Saved Rule
migration is required. A local PL-00 candidate is evidence, not distribution
authority.

### Downloads and integrity

The stable release will publish the reviewed portable ZIP, SPDX SBOM,
provenance, candidate manifest, outer hashes, and tag-derived source archives.
Verify the checksum list and provenance source identity before distribution.
Local PL-00 candidate artifacts are not stable downloads or immutable tag
authority.

## [0.10.4] - 2026-08-13

### Summary

This support-neutral release makes the Home window visible before canonical
catalog publication, adds truthful foreground catalog progress and recovery,
repairs Dark-theme and reduced-motion presentation, removes more duplicate
runtime paths, and keeps the complete Windows verification path within the
owner-accepted five-minute CI budget. A pre-integration release-identity package
met the reviewed 700 ms target; the exact published package did not reproduce
that absolute result after publication and the residual remains explicit.
Firmware bytes, support status, profiles, schemas, naming, reports, and saved-
data formats remain compatible.

### Product changes

#### Faster Home startup and truthful catalog loading

- Before → After: Desktop startup previously performed more first-frame work
  before exposing the shell and represented catalog preparation as a coarse
  state. Home now becomes visible before canonical publication, shows continuous
  activity plus the actual route-derived percentage from 10% through 80%,
  applies the accepted catalog at 90%, and enables workflow entry at 100%.
- Affected: desktop startup, Home workflow availability, canonical IC/default/
  profile publication, foreground loading, retry, cancellation, accessibility,
  and reduced-motion behavior for every existing route and persona.
- Support status: unchanged and support-neutral. Loading does not infer or
  promote any IC, topology, IC Count, profile, firmware family, or evidence
  class.
- Compatibility: canonical queries, publication tokens, last-known-good
  behavior, retry semantics, CLI behavior, output naming, report wire data, and
  firmware bytes remain unchanged. Workflow commands stay unavailable until
  the accepted catalog is published on the UI thread.
- Verification: the exact compressed self-contained `win-x64` release-identity
  candidate passed closed-package smoke and, after one unscored warm-up,
  completed five scored launches in 639.263–664.913 ms with a 656.444 ms median;
  all five were within the 700 ms acceptance target. The separately recorded
  unscored cold launch was 1516.926 ms. After publication, the exact downloaded
  package passed visible smoke but measured 777.090 ms and 806.930 ms medians.
- Limitations: the exact stable package did not reproduce the 700 ms absolute
  gate. An unchanged prior 656.444 ms control package measured 782.368 ms in the
  same current environment, so the miss is not evidence of a queue-correction
  regression, but the comparison does not waive the gate. Making the margin
  robust and unifying optional preloads under one bounded user-controlled
  lifecycle remain `v0.10.5` scope.

#### Dark-theme, accessibility, and reduced-motion repair

- Before → After: several memory, report-diff, warning, selection, and Hex
  surfaces retained hard-coded light colors or independent font/motion choices.
  Light and Dark now provide complete semantic brush dictionaries, the three
  Hex views share the theme's monospace token, and Undo/Redo feedback retains a
  static visible cue when reduced motion is enabled.
- Affected: Home foreground loading, memory coverage, Raw Hex Editor, BIN
  Inspector, Report Hex Diff, warnings, selection states, typography, keyboard
  blocking/focus, accessible status, and reduced-motion presentation.
- Support status: unchanged and support-neutral; presentation changes do not
  alter firmware support, validation, ranges, mappings, or execution.
- Compatibility: existing saved preferences and Light/Dark selection remain
  valid. Non-color state cues and command behavior are preserved.
- Verification: UI smoke retains 464 passing cases, including theme resources,
  loading/focus, progress, reduced-motion, Hex viewport, report, and workflow
  coverage; the complete repository verifier and exact-head CI both pass.
- Limitations: this release repairs the identified broken and inconsistent
  surfaces; broader visual tuning remains evidence-driven future work rather
  than a firmware or support change.

#### Canonical runtime simplification

- Before → After: desktop report and inspection paths still repeated typed data
  through JSON or local file-identity logic, and several zero-production-caller
  compatibility paths survived the canonical migration. Live reports now stay
  typed in-process, file identity comes from the Application inspection port,
  and the redundant CtrlRAM, Standard Merge, CLI, startup, AB delivery, Hex
  lookup, processor, and default-postbuild shortcuts are removed.
- Affected: all six Merge/Replace workflows, live and durable report review,
  firmware inspection, automatic naming, delivery, processors, desktop, and
  CLI composition wiring.
- Support status: unchanged/support-neutral; no route is promoted or removed
  and no firmware fact is inferred from a filename, version, or hash.
- Compatibility: durable/imported/history report JSON, Saved Rules, settings,
  CLI options and exits, profile/schema versions, processor protocols, output
  names, and packaged firmware behavior remain compatible.
- Verification: GoldenRegression remains 17/17 with complete expected bytes and
  SHA-256 results. Full production is 97,306 nonblank lines and counted runtime
  production is 67,186, a runtime reduction of 247 lines from `v0.10.3`; exact
  slice ratchets are 20,619 / 29,383 / 3,255 / 13,929.
- Limitations: only evidence-backed behavior-compatible reductions were
  accepted. Unique trust, firmware, reporting, and processor responsibilities
  remain with their canonical owners.

#### Stable verification within the five-minute budget

- Before → After: the canonical Windows verifier serialized more Release-build
  and test work and retained scheduler-sensitive start-signal tests. It now
  validates one complete Release build and three closed test shards in parallel,
  batches the 15 package-trust counterfactuals through one bounded MSBuild host,
  and uses deterministic process-handoff synchronization.
- Affected: pull-request and release admission, .NET/Python verification,
  coverage evidence, package-trust counterfactuals, external-process cleanup,
  and CI diagnostics; production execution is unchanged.
- Support status: unchanged/support-neutral; test scheduling and evidence
  transport do not change capability or firmware support.
- Compatibility: the canonical verifier, stable check names, exact test
  inventory, coverage policy, package fixture, and release workflow remain the
  only admission path; no test, golden, or evidence requirement is skipped.
- Verification: two fresh same-source Windows CI attempts completed in about
  4 minutes 15 seconds. The final inventory is 3,349 .NET tests with two
  declared platform skips, GoldenRegression 17/17, Python 378 with four declared
  skips, CRC Worker 30/30, and 85.17% line / 77.90% branch coverage.
- Limitations: CI wall time remains runner-dependent. The accepted requirement
  is two stable runs within five minutes without weakening inventories,
  coverage, golden evidence, cleanup, or failure diagnostics.

### Fixed

- General Merge and General Replace queued authoring preparation now returns to
  the owning UI scheduler before publishing accepted-file and readiness state.
  Rapid mapping edits can no longer retain a stale pre-overlap Preview state;
  canonical overlap admission, output bytes, naming, and report contracts are
  unchanged.

### Security

Firmware inputs remain immutable, all writes stay inside compiled half-open
ranges, and external processors remain confined to host-created staging copies
with before/after range enforcement. The portable package remains a closed
allowlist with pinned tools, hashes, SPDX SBOM, provenance, and no private
firmware, credential, source tree, or unrestricted per-run executable path.

### Known issues

- The exact downloaded stable package passed visible smoke, but two controlled
  five-run observations measured 777.090 ms and 806.930 ms medians after one
  unscored warm-up. The 700 ms absolute gate is therefore an open performance
  residual. The unchanged prior control package also slowed from 656.444 ms to
  782.368 ms in the same environment, so no package-specific regression is
  inferred without stronger evidence.
- Catalog loading is observable and recoverable, but optional report, system,
  inspection, and external-tool preloads do not yet share one bounded,
  user-controllable lifecycle; that convergence remains `v0.10.5` scope.
- Routes that still lack direct firmware-owner or golden certification retain
  their existing evidence state. This release does not promote support based on
  UI availability, synthetic tests, or profile presence.

### Upgrade and rollback

- Upgrade from `v0.10.3` by replacing the complete portable folder with
  `NvtFwCombiner-v0.10.4-win-x64`; do not mix files across versions.
- Saved Rules, reports, settings, firmware inputs, CLI invocations, and approved
  external-tool locations retain their declared compatibility. Keep the old
  portable folder untouched until the new package is verified.
- Roll back by restoring the complete `v0.10.3` portable folder. Never
  overwrite source firmware while upgrading or rolling back.

### Downloads and integrity

- The stable GitHub Release publishes
  `NvtFwCombiner-v0.10.4-win-x64.zip`,
  `NvtFwCombiner-v0.10.4-win-x64.spdx.json`,
  `NvtFwCombiner-v0.10.4-win-x64.provenance.json`,
  `NvtFwCombiner-v0.10.4-candidate.json`, and
  `NvtFwCombiner-v0.10.4-assets.sha256`. Verify the outer hash list, candidate
  manifest, package `SHA256SUMS.txt`, SPDX SBOM, and provenance before use.
- GitHub also provides tag-derived source `.zip` and `.tar.gz` downloads; they
  are source archives, not the Windows portable package.

## [0.10.3] - 2026-08-11

### Summary

This stable release completes the canonical refactoring program. Standard
Merge, AB Merge, General Merge, DP Replace, CtrlRAM Replace, and General
Replace now use one accepted-session authoring, naming, execution, reporting,
delivery, and processor route. The migration-era Workbench graph and renamed
parallel owners are removed; Bootstrap is reduced to four composition-root and
lifetime files. Existing supported behavior and support status are unchanged.

### Product changes

#### One canonical production architecture

- Before → After: UI and CLI previously reached migration-era
  Bootstrap/Workbench projections that could repeat catalog resolution,
  inspection, memory, naming, planning, result conversion, or workflow
  execution after canonical compilation. Application now owns focused
  authoring/use-case contracts and immutable
  accepted sessions; Profiles owns compilation; Infrastructure owns trust and
  platform/tool adapters; Presentation and CLI consume the same typed
  Application operations; Bootstrap owns wiring and lifetime only.
- Affected: all six Merge/Replace workflows in desktop and CLI, including
  readiness, automatic naming, Preview/Build, reports, and optional AB A-bank
  FlashCode delivery.
- Support status: unchanged and support-neutral. No IC, topology, IC Count,
  profile, firmware family, or evidence class is promoted.
- Compatibility: accidental-public Workbench/Bootstrap CLR APIs
  are removed. CLI commands/options/exit behavior, Saved Rule/report JSON,
  settings, profile/schema versions, and external processor protocols remain
  compatible. Replace the complete portable folder when upgrading.
- Verification: both bounded-concurrency and jobs-one complete repository
  verifiers pass; all 17 existing BIN golden regressions retain complete bytes
  and SHA-256 expectations; Architecture, UI smoke, CLI, processor, catalog,
  report, and coverage gates pass.
- Limitations: post-refactor detail simplification is assigned to
  `v0.10.4`; unified preload control, path-based update, and theme review remain
  later milestones.

#### Canonical Core convergence and exact identity

- Before → After: four ownership slices previously retained compatibility
  constructors, projections, duplicate validation/transport state, and
  client-side semantic reruns accumulated during the headless migration. #230
  through #233 and LAR-01 through LAR-12 now retain one reviewed
  capability definition fingerprint, one compiled-composition fingerprint,
  exact publication/session identities, immutable accepted input bytes, and
  one processor-plan/router path. Safe evidence-backed reductions are complete
  and the old fixed LOC targets are retired as planning estimates.
- Affected: catalog reload/LKG, fixed and dynamic route resolution, all authoring
  sessions, General Saved Rules, memory/slot projection, output naming,
  external processors, report production, desktop, and CLI.
- Support status: unchanged/support-neutral; no firmware rule is inferred from
  a filename, version, hash, or golden observation.
- Compatibility: no schema, built-in profile, golden fixture,
  report-wire, CRC protocol, or Legacy Combiner protocol payload changes.
- Verification: exact ratchets and four-slice sum closure pass through the
  canonical verifier, with no production relocation to excluded paths.
- Limitations: remaining code is retained canonical product behavior,
  not an implied commitment to the earlier 25,000-line concept.

- AB output naming and execution now read topology only from the exact accepted
  compiled capability; a client token cannot trigger post-acceptance route
  resolution.
- CtrlRAM region and required-slot discovery now publishes one coherent
  `MemoryLayoutProjector` result; UI and CLI no longer request separate
  Infrastructure projections.
- Desktop directly retains exactly six isolated workflow sessions without
  grouping-only session wrappers, preventing hidden cross-workflow state.
- CRC worker errors honor the existing 512-character protocol-schema bound;
  CRC success bytes, exits, and the `123456789` vector remain unchanged.

- Against predecessor `6ba721729`, full production falls from 97,498 to 96,044
  nonblank lines (**-1,454**) and runtime production from 68,767 to 67,433
  (**-1,334**). Bootstrap + CLI + Desktop host falls from 18,496 to 3,371
  (**-15,125**) while required semantics move to their canonical owners.
- The former 7,800–10,200 estimate is superseded by the exact gross/add/net
  ledger; it incorrectly treated unique trust, route, report, delivery, and
  processor behavior as removable duplication.
- The Windows x64 distribution remains one closed-allowlist self-contained
  portable ZIP with the reviewed profiles, required external tools, reference
  manifest, hashes, SPDX SBOM, provenance, and no separate .NET/Python install.

### Security

Firmware inputs remain immutable, every write stays inside compiled half-open
ranges, and external processors can mutate only host-created staging copies.
The release package remains a closed allowlist with pinned tools, hashes, SBOM,
and provenance; no private golden payload, credential, or unrestricted
per-run executable path is included.

### Known issues

- This refactor does not promote routes that still lack direct golden or
  firmware-owner certification; their existing evidence status remains
  visible and unchanged.
- Detailed code-shape polish, unified preload controls, configured-path update,
  and dark-theme audit are explicitly deferred to later milestones.
- Stable publication still requires the protected release workflow, exact
  source/tag identity, release-owner approval, downloaded-asset verification,
  and visible clean-Windows smoke; no omitted gate is claimed here.

### Upgrade and rollback

- Upgrade from `v0.10.2` by replacing the complete portable folder with
  `NvtFwCombiner-v0.10.3-win-x64`; do not mix files across versions.
- Saved Rules, reports, settings, firmware inputs, CLI invocations, and external
  tool locations retain their declared compatibility. Keep a backup of the old
  portable folder before upgrading.
- Roll back by restoring the untouched `v0.10.2` portable folder. Outputs
  already built by either version remain ordinary firmware artifacts; do not
  overwrite source firmware during upgrade or rollback.

### Downloads and integrity

- The stable GitHub Release publishes
  `NvtFwCombiner-v0.10.3-win-x64.zip`,
  `NvtFwCombiner-v0.10.3-win-x64.spdx.json`,
  `NvtFwCombiner-v0.10.3-win-x64.provenance.json`,
  `NvtFwCombiner-v0.10.3-candidate.json`, and
  `NvtFwCombiner-v0.10.3-assets.sha256`. Verify the outer hash list, candidate
  manifest, package `SHA256SUMS.txt`, SPDX SBOM, and provenance before use.
- GitHub also provides tag-derived source `.zip` and `.tar.gz` downloads; they
  are source archives, not the Windows portable package.

## [0.10.2] - 2026-08-04

### Summary

This stable release carries the completed headless canonical foundation into
the desktop workflows. Standard Merge, AB Merge, General Merge, DP Replace,
CtrlRAM Replace, and General Replace now consume the same Application-owned
per-slot readiness/inspection and exact compiled-composition identity used by
headless execution. It also introduces a shallow main-window shell, reuses one
read-only Hex viewport across Raw Hex Editor, Report Diff, and BIN Inspector,
and deletes the superseded General/Saved Rule v1 production owners.

This is a support-neutral checkpoint through #254. Remaining deferred UI,
Workbench/parallel-catalog deletion, Canonical Core Convergence, and the revised
44,000-line integration gate move to `v0.10.3`.

### Product changes

#### Canonical desktop readiness and immutable execution identity

- Before → After: desktop workflows reconstructed prerequisite, selected-file,
  and Build state through Presentation or Workbench projections; all six
  Merge/Replace workflows now render typed Application readiness/inspection and
  retain one accepted `CompiledComposition` across inspection, Preview, Build,
  naming, Memory Layout, and reports.
- Affected: Standard Merge, AB Merge, General Merge, DP Replace, CtrlRAM
  Replace, and General Replace. Selected firmware is bound to normalized paths,
  terminal file stamps, authoring revision, capability/catalog identity, and
  `CompilationFingerprint`; changed or stale input fails closed.
- General Replace now carries the inspected Base `FileStamp` through its exact
  authoring session into the reference binding. Replacing the Base bytes after
  readiness therefore fails before Preview/Build output can be committed.
- Support status: unchanged/support-neutral. The desktop adoption does not
  promote an IC, workflow, topology, profile, golden, or publication state.
- Compatibility: prerequisite slots remain visible but unavailable until their
  required parent selections are valid. Pending input is distinct from verified
  input and warning/fatal inspection states. CtrlRAM firmware-version edits and
  General mappings use typed authoring transitions rather than UI-owned rules.
- Firmware correction: NT51950/NT51951 DP Replace now requires the replacement
  length to exactly equal the selected Base capacity at `0x40000`, `0x80000`,
  or `0x100000`; short, oversize, and cross-capacity pairs fail with no committed
  output. Existing replacement `[0, capacity)`, TP restore
  `[0x0A000,0x37000)`, and customer-info behavior is unchanged.
- Verification: exact-capacity, authoring lifecycle, stale-publication,
  readiness, output naming, report, UI smoke, architecture, firmware-semantic,
  golden, and exact-write-range tests run through the canonical verifier.
- Limitations: the focused Support Matrix and Message Center/System Information
  surfaces remain deferred. Direct hardware golden evidence for the exact-pair
  DP correction is unavailable, so its evidence remains contract-only and does
  not claim support promotion.

#### Shallow shell and shared read-only Hex experience

- Before → After: one large main-window model and separate Raw Hex, Report Diff,
  and BIN-inspection renderers duplicated navigation and byte projection; the
  shell now coordinates focused child view models and all three read-only byte
  experiences use one immutable 16-byte HEX/ASCII viewport.
- Affected: application navigation, Merge/Replace sessions, Reports/History,
  Settings, Raw Hex Editor, Report Diff replay, and BIN Inspector.
- Support status: presentation-only and support-neutral; firmware bytes,
  profiles, processors, output naming, and support truth are unchanged.
- Compatibility: Raw Hex editing/search/history/file authority remains in its
  host. Report replay is accepted only when its range envelope, original and
  comparison hashes, changed slices, and changed-byte count match. Original
  rows remain optional and off by default. BIN inspection accepts only a
  formatter-rooted snapshot bound to exact resolution, revision, and artifact
  hashes.
- Verification: UI Automation, keyboard navigation, immutable snapshot,
  selection, viewport parity, range replay, 10,000-range virtualization,
  Application formatter, and architecture-boundary tests pass.
- Limitations: Report replay remains read-only and cannot reconstruct bytes
  outside its persisted, hash-bound context envelope. Raw Hex editing, search,
  history, save, and filesystem authority remain intentionally host-owned.
- Measured result: `MainWindowViewModel*.cs` fell from 5,111 to 889 nonblank
  lines. The read-only viewport reduced routine selection and hover allocation;
  its recorded rendered-loop timing/allocation trade-offs remain explicit and
  are not presented as general startup improvement.

#### Saved Rule v2-only runtime and General compatibility deletion

- Before → After: a separate Saved Rule v1 parser/projection and boolean
  General Replace action adapters retained parallel ownership; production now
  accepts strict Saved Rule v2 only, uses one shared schema-version gate, and
  exposes explicit General Replace Preview and Build entry points.
- Affected: `saved-rule validate`, `saved-rule mappings`, General Merge
  `--rule`, General Replace `--rule`, desktop General Replace, and CLI General
  Replace.
- Support status: support-neutral. General Merge still initializes a declared
  blank image and General Replace still clones an immutable required reference
  before bounded mappings/processors execute.
- Compatibility: Saved Rule v1 is rejected with the stable
  `saved-rule.schema-version.unsupported` issue and migration guidance; it is
  not silently rewritten. Preserve a copy and migrate its intended mappings to
  an independently reviewed v2 rule. Local/imported rules remain untrusted
  Drafts and cannot gain Preview/Build authority without exact Trusted Catalog
  identity.
- Verification: standalone and workflow loader parity, schema migration,
  explicit Preview/Build routing, readiness-only Build rejection, no-output
  diagnostic Preview, CLI/UI command-boundary, and architecture reintroduction
  guards pass.
- Limitations: this release supplies no automatic v1-to-v2 converter and no
  installed Saved Rule publication catalog. Stage-bearing TP/POSTBUILD rule
  execution remains closed until its processor-range, byte-golden, and
  firmware-owner gates are approved.
- Measured result: runtime production code moved from 76,633 lines at the
  post-#208 checkpoint to 75,638 lines at the reviewed #254 tree, a net deletion
  of 995 lines. This does not claim the deferred 44,000-line integration gate.

#### Deterministic verification and release identity

- Before → After: the release candidate was a sequence of separately reviewed
  desktop and compatibility slices; the stable candidate now binds their exact
  integrated tree, complete product notes, package manifest, and immutable
  promotion inputs as one release identity.
- Affected: repository verification, Windows x64 portable packaging, annotated
  tag creation, GitHub Release notes/assets, SBOM/provenance, checksums, and
  downloaded-package smoke.
- Support status: release-process only and support-neutral; green CI or a
  packaged profile does not promote firmware support or close missing goldens.
- Compatibility: the existing five-asset stable Release contract, self-contained
  portable-folder layout, and `python scripts/verify.py --all` interface remain
  unchanged; package consumers replace the complete folder between versions.
- Verification: canonical full verification at the exact reviewed product tree passed:
  repository Python 348 passed/4 skipped; CRC worker 28 passed; Domain 410;
  Profile Contract 431; Application 511; Infrastructure 380 plus 2 declared
  platform skips; Golden 17; Architecture 144; Bootstrap 962; UI Smoke 423;
  release build 0 warnings/0 errors.
- .NET coverage was 85.53% lines and 77.61% branches. Independent architecture,
  firmware-semantic, and Polytail reviews reported no P0/P1 findings.
- The protected release workflow still binds the final `main` SHA/tree, exact
  reviewed pull request, annotated tag, candidate manifest, artifact digests,
  SBOM/provenance, five-asset allowlist, and downloaded-package smoke.
- Limitations: visible clean-Windows UI launch, private-runner evidence for
  still-missing golden cells, and final organizational license/legal approval
  remain explicit attestations and are not inferred from headless CI.

### Security

- Firmware inputs and references remain immutable. External processors receive
  only host-created staging copies, and writes outside declared half-open ranges
  are rejected before atomic output promotion.
- Exact selected-file identity and compilation fingerprints prevent a stale or
  changed input from inheriting prior inspection or Build authority.
- Saved Rule v1 rejection removes an ambiguous compatibility parser; strict v2
  schema and trust identity remain separate from publication and execution
  authority.
- Release promotion grants write authority only inside the protected release
  environment and publishes a closed, integrity-manifested asset set.

### Known issues

- The owner-approved `0.10.x` program is 39 of 49 tickets complete (79.6%), its
  headless foundation is 29 of 29 (100%), and its weighted total is 72.4% at
  this release boundary.
- Runtime production size is 75,638 nonblank lines. Workbench deletion and the
  four Core Convergence slices remain necessary before the hard 44,000-line
  `v0.10.3` integration gate can close.
- Direct AB goldens remain missing for NT51919, NT51932, NT51950 Cascade, and
  NT51951. NT51928 remains `ContractOnly` without a complete project golden.
  These evidence gaps stay visible and block support certification, not the
  reviewed function-open routes.
- The configured-path update experience, unified preload controls, and the
  post-refactor simplification audit are later milestones and are not included.

### Upgrade and rollback

- Upgrade from `v0.10.1` by replacing the complete portable folder with
  `NvtFwCombiner-v0.10.2-win-x64`; do not mix files across versions.
- Saved Rule v1 is no longer a runtime import format. Preserve the original and
  recreate or migrate the intended mappings as a reviewed v2 rule before use.
- Preserve an earlier package if NT51920, NT51925, NT51930, or NT51931 is still
  required; this release does not re-admit them.
- Roll back by restoring the untouched `v0.10.1` portable folder. Firmware
  outputs remain ordinary BIN files and require no database migration.

### Downloads and integrity

- The stable GitHub Release publishes exactly
  `NvtFwCombiner-v0.10.2-win-x64.zip`,
  `NvtFwCombiner-v0.10.2-win-x64.spdx.json`,
  `NvtFwCombiner-v0.10.2-win-x64.provenance.json`,
  `NvtFwCombiner-v0.10.2-candidate.json`, and
  `NvtFwCombiner-v0.10.2-assets.sha256`. GitHub also provides tag-derived
  source ZIP and TAR.GZ downloads.
- Verify the outer checksum list, candidate source SHA/tree, provenance, and
  package manifest before distribution. The Windows x64 ZIP is self-contained
  and does not require a separately installed .NET or Python runtime.

## [0.10.1] - 2026-08-01

### Summary

This stable release completes the `0.10.x` headless canonical foundation: all
78 admitted headless routes now resolve through reviewed capability definitions
and one exact compiled composition per accepted authoring revision. It also
ships the approved NT51928, NT51929-family, NT51950, and NT51951 firmware
contracts, retires four unsupported IC families, and hardens deterministic
verification and release promotion. The deferred desktop UI, compatibility
deletion, and Core convergence waves are not part of this release.

### Product changes

#### Canonical headless capability and compilation authority

- Before → After: headless Merge and Replace consumers could resolve through
  parallel catalogs, route-specific bridges, or a fingerprint that conflated
  reviewed policy with one compiled plan; all 78 admitted routes now use the
  canonical capability catalog and retain exactly one immutable
  `CompiledComposition` for Preview, Build, Memory Layout, naming, and reports.
- Affected: headless Standard, AB, and General Merge plus DP, CtrlRAM, and
  General Replace for the ten selectable ICs: NT51917, NT51919, NT51923,
  NT51926, NT51927, NT51928, NT51929, NT51932, NT51950, and NT51951.
- Support status: support-neutral canonicalization. `CapabilityFingerprint`
  identifies the reviewed route, allowed map variants, selection groups, and
  compiler semantics; `CompilationFingerprint` additionally identifies the
  selected map/slots, General mappings, initializer, and processor plan.
- Compatibility: the existing UI and CLI continue to call the same shared
  Application planner/executor. Authoring/publication/evidence policy binds the
  capability fingerprint, while Preview/Build/Report bind the compilation
  fingerprint; selecting an already approved variant no longer creates policy
  churn.
- Packaging: the portable ZIP now ships the exact hash-pinned
  `canonical-capability-policy-v1.json`; packaging and smoke reject omission,
  repathing, role drift, or content-hash drift before publication.
- Verification: capability census, dynamic compilation, exact processor
  binding, report/naming identity, architecture, firmware-semantic, and full
  repository tests cover every admitted headless route.
- Limitations: desktop presentation migration and removal of Workbench/legacy
  runtime compatibility owners remain in the next ticket wave. The frozen
  runtime metric is 72,196 nonblank lines, so the 25,000-line target is not a
  claim of this release.

#### Isolated authoring, General workflows, metadata, and Saved Rule v2

- Before → After: authoring state, General mappings, selected-file identity,
  blank-output initialization, occupancy, reusable rules, and plan-only
  diagnostics had separate or incomplete owners; Merge/Replace sessions now
  isolate state, General inputs bind immutable content snapshots, and Saved
  Rule v2 uses strict identity, controlled storage, exact Trusted Parent
  binding, and typed diagnostic readiness.
- Affected: all headless Merge/Replace authoring sessions, General Merge,
  exact Trusted Catalog DP-only General Replace Saved Rules, metadata
  inspection, output naming, Memory Layout projection, CLI Preview/Build, and
  composition reports.
- Support status: support-neutral. General Merge remains blank-image plus
  explicit mappings; General Replace remains immutable-reference plus bounded
  mappings. Diagnostic Preview produces no firmware output when required
  processor authority or runtime readiness is unavailable.
- Compatibility: Saved Rule v1 remains read-only import compatibility and is
  not silently rewritten. Saved Rule v2 semantic edits invalidate stale
  compilation identity. A local or imported `--rule` path is always an
  untrusted Draft and cannot Preview or Build; execution requires the exact
  approved, evidenced, immutable Trusted Catalog `(ruleId, ruleVersion,
  contentHash)` identity. Existing explicit output paths and normal firmware
  BIN inputs remain unchanged.
- Verification: authoring-session, content-snapshot, initializer, occupancy,
  exact-parent, controlled-storage, CLI, report, metadata, and no-output
  diagnostic tests run through the canonical verifier.
- Limitations: the release has no installed Saved Rule publication catalog, so
  CLI local/imported Drafts remain validation/mapping inputs only. Stage-bearing
  TP/POSTBUILD Saved Rule execution remains closed pending its own exact
  processor-range, byte-golden, and firmware-owner gates; native macOS Saved
  Rule persistence is implemented but not runtime-validated.

#### Reviewed firmware routes and exact preservation semantics

- Before → After: NT51928 capacity selection, NT51919/29/32 AB symmetry,
  NT51950/NT51951 AB placement, and active DiffNF preservation depended on
  route-specific or incomplete lowering; they now compile typed map variants,
  source projections, region-instance deltas, and exact processor/write-view
  authority through the shared engine.
- Affected: NT51928 Standard Merge and DP Replace resolve `0x40000` without LDC
  or `0x80000` with LDC; NT51919/NT51929/NT51932 use symmetric AB compilation;
  NT51950 `1 IC`/`Cascade` and selector-free NT51951 use exact DP seed and TP
  placement contracts; NT51950/NT51951 two-IC CtrlRAM Replace copies only the
  active Diff CtrlRAM span while preserving active DiffNF and inactive records.
- Support status: function-open and evidence-explicit, not certified. NT51928
  remains `ContractOnly`. AB certification remains 0 of 6 cells even though
  the reviewed routes are executable and admitted evidence stays attached to
  its declared fact scope.
- Compatibility: firmware inputs remain immutable, Replace clones the required
  reference, Merge initializes the declared blank image, and external tools
  write only host staging copies within exact declared half-open ranges. The
  new canonical contracts intentionally fail closed on topology, capacity,
  source-view, processor, or write-range drift.
- Verification: exact range, topology, source-view, DiffDLM/DiffNF
  preservation, registered Combiner, whole-output, golden, and DP-tail tests
  cover the admitted contracts without inferring support from filenames,
  versions, or hashes.
- Limitations: direct AB goldens remain missing for NT51919, NT51932, NT51950
  Cascade, and NT51951; the NT51950 Cascade DP-tail vector is preservation
  evidence, not direct product parity. A complete NT51928 project golden is
  also unavailable.

#### Retirement of unsupported production capabilities

- Before → After: NT51920, NT51925, NT51930, and NT51931 retained selectable or
  registered compatibility surfaces despite lacking the approved `0.10.x`
  production authority; their selectors, profiles, registrations, package
  entries, and publication rows are now removed.
- Affected: every production Merge and Replace route for NT51920, NT51925,
  NT51930, and NT51931. Historical evidence remains reference-only.
- Support status: retired and unavailable in `v0.10.1`; historical notes are
  not an admission, migration, or support claim.
- Compatibility: operators who still require one of these four ICs must retain
  an untouched earlier portable package. No remaining family alias or nearby
  memory map is used as a replacement.
- Verification: selector, catalog, registration, profile-bundle, package, and
  architecture tests fail if a retired route reappears.
- Limitations: this release provides no automatic project migration or
  substitute route for a retired IC.

#### Verification and stable-release hardening

- Before → After: repository verification was sequential and stable-tag text
  transport or maintenance-source recovery could produce avoidable release
  ambiguity; the canonical verifier now uses bounded lanes and coverage/code
  size ratchets, while protected promotion binds exact source/workflow SHAs,
  normalizes only CRLF transport differences, and keeps historical maintenance
  sources behind a closed allowlist.
- Affected: repository CI, Windows x64 packaging, SBOM/provenance generation,
  annotated stable tags, recovery of `0.9.17`/`0.9.18`, and downloaded-package
  smoke verification.
- Support status: release-process hardening only; it does not promote a
  firmware route or widen executable authority.
- Compatibility: `python scripts/verify.py --all`, the portable-folder layout,
  and the five-asset stable Release contract remain the canonical interfaces.
- Verification: release-policy, package-allowlist, manifest, checksum,
  provenance, review/CI identity, tag/release recovery, and newline regression
  tests run before the protected release environment can create a tag.
- Limitations: visible clean-Windows UI launch, private-runner golden evidence,
  and final organizational license/legal approval remain separate release
  attestations and are not inferred from a green headless package smoke.

### Security

- Firmware inputs and reference images remain immutable; external processors
  receive only host-created staging copies and every mutation is checked
  against exact declared ranges before atomic output promotion.
- Canonical capability publication fails closed on stale definition identity,
  missing typed semantics, undeclared processor write views, or mismatched
  compilation proof.
- The stable workflow keeps candidate jobs read-only, grants `contents: write`
  only inside the protected release environment, publishes a closed five-asset
  set, and executes downloaded-package smoke without a GitHub write token.

### Known issues

- Headless canonical foundation is complete, but the full `0.10.x` restructuring
  program is 55.0% complete. Deferred UI, compatibility deletion, legacy
  runtime deletion, and Core convergence remain after this tag.
- Runtime production size is 72,196 nonblank lines. Reaching 25,000 requires
  deleting or simplifying 47,196 lines through the approved deletion and Core
  convergence sequence; `v0.10.1` does not claim that target.
- Direct AB golden coverage is 2 of 6 cells and support certification is 0 of
  6. NT51919, NT51932, NT51950 Cascade, and NT51951 direct product evidence
  remains missing; NT51928 remains `ContractOnly` without a complete project
  golden.
- Stage-bearing TP/POSTBUILD Saved Rule execution, native macOS persistence
  validation, and the deferred desktop UI wave remain unavailable or
  unvalidated as described above.

### Upgrade and rollback

- Upgrade from `v0.10.0` or `v0.9.18` by replacing the complete portable folder
  with `NvtFwCombiner-v0.10.1-win-x64`; do not mix files across versions.
- Preserve an earlier package if NT51920, NT51925, NT51930, or NT51931 is still
  required. Saved Rule v1 documents remain read-only imports; make a separate
  copy before saving a rule as strict v2.
- Roll back by restoring the untouched prior portable folder. Firmware outputs
  remain ordinary BIN files and require no database migration.

### Downloads and integrity

- The stable GitHub Release publishes exactly
  `NvtFwCombiner-v0.10.1-win-x64.zip`,
  `NvtFwCombiner-v0.10.1-win-x64.spdx.json`,
  `NvtFwCombiner-v0.10.1-win-x64.provenance.json`,
  `NvtFwCombiner-v0.10.1-candidate.json`, and
  `NvtFwCombiner-v0.10.1-assets.sha256`. GitHub also provides tag-derived
  source ZIP and TAR.GZ downloads.
- Verify the outer checksum list, candidate source SHA/tree, provenance, and
  package manifest before distribution. The Windows x64 ZIP is self-contained
  and does not require a separately installed .NET or Python runtime.

## [0.10.0] - 2026-07-25

### Summary

This planning release establishes the reviewed IC-first maintainability program
for the next `0.10.x` implementation slices. It ships no production refactor
and does not change firmware bytes, supported routes, processor authority, or
AB certification status.

### Product changes

#### Maintainability program and execution plan

- Before → After: maintainability decisions, IC/topology vocabulary, artifact
  metadata planning, authoring-session isolation, Memory Layout/Hex seams, and
  migration gates were dispersed across workshop discussion and documents; they
  now have one approved specification, canonical terminology, lifecycle rules,
  and a repository-anchored ticket dependency plan.
- Affected: future `0.10.x` implementation work only. Existing Merge, Replace,
  Hex Editor, reports, UI behavior, CLI behavior, profiles, and firmware bytes
  are unchanged by this release.
- Support status: support-neutral. The release does not promote an IC, workflow,
  topology, golden alias, or firmware evidence route.
- Compatibility: no input, output, saved-data, profile, protocol, or package
  migration is required.
- Verification: the canonical full verifier passed locally; the formal release
  workflow still supplies exact-main CI, package, provenance, asset, and
  downloaded-package evidence.
- Limitations: this release records the approved implementation program only;
  no ticketed production refactor or new firmware capability is included.

#### FlashMap evidence and ADR lifecycle

- Before → After: the owner-updated `IC_FlashMap_20260725.xlsx` reference and
  ADR lifecycle decisions had no single release provenance/terminology record;
  they are now hash-pinned and lifecycle-classified.
- Affected: evidence intake and architecture governance only; existing
  firmware inputs, profiles, executable routes, and user data are unchanged.
- Support status: support-neutral. No IC, topology, golden alias, or evidence
  route is promoted by the reference intake.
- Compatibility: no input, output, saved-data, profile, protocol, or package
  migration is required.
- Verification: the workbook size and SHA-256 are recorded in the reference
  manifest; the canonical repository verifier checks the documentation links.
- Limitations: this records evidence provenance and decision lifecycle only;
  later tickets must still turn approved plans into executable capabilities.

### Security

Firmware inputs remain immutable, release assets are integrity-manifested, and
this release introduces no new processor, network, or file-write authority.

### Known issues

- #170 through #197 remain dependency-gated implementation tickets. Publishing
  this plan does not start or complete any of them.
- The clean-Windows visible UI smoke and release-workflow annotated-tag newline
  hardening remain explicit later `0.10.x` work. This release does not claim
  either as complete.
- The final `0.10.x` 50% production-code reduction target becomes executable
  only after #171 integrates the ADR 0021 measurement into the canonical
  verifier; #197 applies it at program integration.

### Upgrade and rollback

- Upgrade by replacing the complete previous portable folder with
  `NvtFwCombiner-v0.10.0-win-x64`; do not copy individual files into an older
  package folder.
- No firmware data or saved settings migration is required. Roll back by
  restoring the untouched `v0.9.16` portable folder.

### Downloads and integrity

- The stable GitHub Release publishes `NvtFwCombiner-v0.10.0-win-x64.zip`, its
  SPDX SBOM, provenance, candidate manifest, and outer SHA-256 list. GitHub
  also provides tag-derived source ZIP and TAR.GZ downloads.
- Verify the outer checksum list and provenance source identity before
  distribution. The Windows x64 package is self-contained and does not require
  a separately installed .NET or Python runtime.

## [0.9.16] - 2026-07-24

### Summary

This hot-fix aligns CtrlRAM Replace postbuild authority with the IC header
workbook, fixes three operator-visible Merge/Replace state projections, and adds
direct NT51929 single Normal CtrlRAM regression evidence. Existing Standard
Merge, Customized Merge/Replace, DP Replace, AB byte execution, output naming,
and support-certification state remain unchanged.

### Product changes

#### Exact CRC/header authority for CtrlRAM Replace

- Before → After: a legacy Combiner postbuild could update real CRC words that were not represented by the selected profile, causing an otherwise valid CtrlRAM Replace to fail the host-side write-range check; profiles now authorize only their classified Header CRC, Header Copy CRC, CtrlRAM/MP CRC, and topology-applicable DiffDLM/DLM CRC words.
- Affected: Replace → CtrlRAM for NT51919, NT51920, NT51923, NT51926, NT51929, NT51930, NT51931, NT51932, NT51950, and NT51951. NT51929-family cascade is explicitly bounded to 2–8 IC. NT51932 uses the Type A/B header model. NT51950/NT51951 DIFF CRC fields are identified as DLM1 through DLM19.
- Support status: Corrective and support-neutral. The change does not add an IC/mode route, promote a candidate profile, infer one family's map for another family, or certify an AB route.
- Compatibility: Single-IC profiles continue to reject cascade-only DiffDLM/DLM CRC writes. Header copy remains the declared copy target; CRC words are separate exact postbuild write ranges. External processing remains confined to host-created staging copies and inputs remain immutable.
- Verification: Profile closure, catalog/trust-anchor, exact-range, topology, real-tool smoke, and owner-evidence tests run through the canonical verifier. An owner-supplied NT51929 single Andes cross-replacement differs from its owner output at exactly 16 bytes: four bytes in each declared Header/Header Copy CRC word and zero bytes in the cascade-only DLM CRC range.
- Limitations: The new NT51929 evidence covers that single-IC Normal CtrlRAM cross-replacement only. It does not provide cascade evidence or authorize redistribution of the private fixture.

#### AB Memory coverage clarity for NT51950/NT51951

- Before → After: the AB Memory coverage panel could show staging, CRC, and work-buffer rows that looked like broad writable output ranges; it now shows only `DP AB`, `TPA`, and `TPB`.
- Affected: Merge → AB Code for NT51950 `1 IC`/`Cascade` and selector-free NT51951. `DP AB` reflects the selected DP container length; TPA and TPB retain their fixed profile-declared spans.
- Support status: Presentation-only and support-neutral. AB execution ranges, postbuild authority, topology selection, and certification state are unchanged.
- Compatibility: Existing inputs, output sizes, reports, automatic names, and CLI behavior are unchanged. CRC rows are intentionally absent from this operator summary.
- Verification: Bootstrap coverage-role and UI smoke tests lock the exact three-row projection and selected-input sizing.
- Limitations: Direct AB certification debt for NT51950 Cascade and NT51951 remains open.

#### Replace context and TP-firmware inspection fixes

- Before → After: returning from AB Code to Replace could show the AB page's IC/IC-number selection on the first Replace device dialog, and CtrlRAM Replace could continue into DP version/CMI inspection after identifying a TP firmware input; Replace now restores its own device context immediately, and TP firmware bypasses DP-only metadata inspection.
- Affected: Merge → AB Code navigation back to Replace, plus Replace → CtrlRAM firmware inspection for profile-classified TP inputs.
- Support status: Support-neutral UI/application correction; composition bytes and profile admission do not change.
- Compatibility: Merge and Replace retain independent IC/number selections. Full FlashCode inputs still receive their declared DP and TP inspection, while TP firmware continues to expose TP facts and build through the same composition service.
- Verification: UI device-context, navigation, number-mismatch, firmware-inspection, and Bootstrap inspection regressions run in the canonical verifier.
- Limitations: The broader shared Support Matrix and error/report experience remain planned for `0.10.0`.

### Security

- This release does not change a CRC algorithm, command order, executable binding, arbitrary-command policy, or source/final-output immutability boundary.
- Postbuild write authority is narrower than the legacy header span and is expressed as exact half-open ranges; bytes between classified CRC words remain unauthorized.
- The NT51929 private golden is repository test evidence only, is excluded from the release reference selector, and is not packaged for redistribution.

### Known issues

- AB function availability remains a certification-neutral `0.9.15` state. Missing per-route direct AB evidence and firmware-owner promotion review still block support-certification claims.
- The protected workflow's deterministic package smoke uses `-SkipUiLaunch`. Visible clean-Windows UI smoke and annotated-tag CRLF/LF comparison hardening remain tracked for `0.10.0`; this release does not claim those deferred checks passed.

### Upgrade and rollback

- Upgrade by replacing the complete previous portable folder with `NvtFwCombiner-v0.9.16-win-x64`; do not copy only the EXE or merge package contents into an older or OneDrive-synchronized profile tree.
- Saved preferences and report history require no migration. Roll back by restoring the untouched `v0.9.15` portable folder; firmware outputs remain ordinary BIN files.

### Downloads and integrity

- The stable GitHub Release publishes `NvtFwCombiner-v0.9.16-win-x64.zip`, its SPDX SBOM, provenance, candidate manifest, and outer SHA-256 list. GitHub also provides tag-derived source ZIP and TAR.GZ downloads.
- Verify the outer checksum list and provenance source identity before distribution. The Windows x64 package is self-contained and does not require a separately installed .NET or Python runtime.

## [0.9.15] - 2026-07-24

### Summary

This release opens the profile-declared AB Code workflow for NT51950 and NT51951,
makes the resulting FlashCode identity auditable from accepted DP/TP metadata, and
adds an optional A-only FlashCode delivery for the NT51929 family. It also improves
CtrlRAM Replace handling of TP firmware bases for NT51950/NT51951 and adds
release-review evidence automation. Standard Merge, Customized Merge, DP Replace,
and existing CtrlRAM workflows retain their established execution contracts.

### Product changes

#### AB Code function opening and output identity

- Before → After: AB Code exposed only the fixed NT51919/NT51929/NT51932 route; it now also exposes profile-owned NT51950 `1 IC`/`Cascade` choices and selector-free NT51951 in Merge UI and CLI. Every route declares its A/B CMI readers in its compiled map, so output naming and input inspection have no IC-specific GenFlash catalog fallback. The selected canonical IC, compiled map, and—only for NT51950—the explicit topology token select execution; TP version, PID, Common FW, project ID, filename, and hash never select a route.
- Affected: Merge → AB Code. NT51950 `1 IC` outputs 512 KiB; NT51950 `Cascade` and NT51951 output 1 MiB. Every TPA/TPB input must cover `[0x00000,0x37000)` and contributes only `[0x0A000,0x37000)`.
- Support status: Function open but not certified. NT51950 `1 IC` has evidence pending formal closure; direct AB vectors for NT51950 `Cascade` and NT51951 remain unavailable. Evidence from one IC or normal Merge/Replace/CtrlRAM does not promote another AB route.
- Compatibility: Existing explicit output paths continue to win and remain the report identity. Automatic names use `NT519xx_FlashCode_A_DmmmmTvvvv_B_DmmmmTvvvv_yyyyMMdd.bin` with a UTC date. Output/input aliases fail closed; a different pre-existing output is atomically replaced.
- Verification: Profile, runtime, UI, CLI, source-immutability, output-override, stale-tail, topology-mismatch, and output-preservation coverage runs through the canonical repository verifier.
- Limitations: NT51950/NT51951 AB availability is support-neutral until direct evidence and firmware-owner review close the route-specific promotion gates.

#### Optional NT51929 A-only FlashCode delivery

- Before → After: an NT51929 AB build produced only the combined A/B container; the operator can now choose before Build whether to also write the profile-declared A bank as a separate FlashCode, with a separate save choice for each output.
- Affected: Merge → AB Code for the NT51919/NT51929/NT51932 family. NT51950 and NT51951 intentionally do not expose this A-only delivery.
- Support status: Available within the existing AB pilot scope; it does not certify additional ICs or change AB evidence status.
- Compatibility: Declining the optional delivery preserves the prior one-output flow. Automatic and explicit output names remain distinct, and every reported artifact uses its effective saved name.
- Verification: UI and Bootstrap tests cover the two-save-dialog order, automatic-name re-resolution, output/input alias rejection before execution, A-bank range declaration, primary-output preservation, and partial-delivery reporting.
- Limitations: The optional A-only artifact is a profile-declared NT51929-family delivery only; it is not inferred for other AB layouts.

#### CtrlRAM Replace TP firmware-base recognition

- Before → After: CtrlRAM Replace could present an NT51950/NT51951 TP firmware base as a FlashCode-shaped input; it now recognizes the declared TP-only form and names a successful output as `NT519xx_TPFW_Tvvvv_yyyyMMdd.bin`, including an operator-selected TP version update.
- Affected: Replace → CtrlRAM for NT51950 and NT51951. TP-only input is the declared `[0x00000,0x37000)` prefix; full FlashCode bases retain their complete image and their FlashCode naming.
- Support status: Support-neutral routing and naming improvement. It does not promote AB Code or reuse one IC's evidence for another.
- Compatibility: Existing full FlashCode CtrlRAM Replace continues to preserve the tail outside the TP prefix. Other ICs classify TP firmware from their profile-declared DP regions rather than from a shared size shortcut.
- Verification: Candidate profile, map-closure, output-naming, full-flash tail-preservation, TP version propagation, and canonical repository verification tests cover the behavior.
- Limitations: The postbuild tool runs only over the declared TP prefix; its write authority and all firmware support claims remain profile-declared and review-gated.

#### Delivery-to-review automation

- Before → After: reviewers had to reconstruct baseline, changed-file, and residual-gate evidence manually; the read-only `collect_review_handoff.py` collector now fails closed for dirty or ambiguous lineage and records the exact annotated baseline, peeled SHA, branch/tree, committed diff, supplied CI state, verification state, impact, unchanged boundaries, and required human gates.
- Affected: Version-branch review handoff only.
- Support status: Release-process improvement; firmware support and byte behavior are unchanged.
- Compatibility: The collector is evidence-only and cannot build, merge, tag, push, publish, or promote support.
- Verification: Review-handoff contract coverage and canonical verification validate clean-lineage and release-evidence behavior.
- Limitations: Direct AB evidence closure is planned certification work and remains separate from this automation.

### Security

- AB inputs remain immutable. TPA is copied unchanged; TPB is processed only through the declared host-owned staging path, and the complete DP tail is preserved.
- Automatic output names and optional A-only delivery are checked against selected inputs before composition. Explicit output paths remain allowed only when they do not alias protected inputs.
- This release does not broaden arbitrary command execution, change checksum algorithms, or allow an external processor outside its declared read/write ranges.

### Known issues

- No function-open AB route is certified. NT51929 requires firmware-owner promotion review; NT51919 and NT51932 still require their own direct-product golden closure beyond the approved NT51929 fact scope; NT51950 `1 IC` has a supplied vector awaiting formal intake/certification; NT51950 `Cascade` and NT51951 still require direct vectors. Firmware-owner promotion remains outstanding for every route. Availability is not a certification claim.
- All-IC/all-mode workflow documentation, shared presentation convergence, Settings Support Matrix, error-experience unification, IC family/rule authoring, customized-plan import, and report-layout redesign remain scheduled for later owner-selected releases.

### Upgrade and rollback

- Upgrade by replacing the complete previous portable folder with `NvtFwCombiner-v0.9.15-win-x64`; do not copy only the EXE or merge package contents into a OneDrive-synchronized profile tree.
- Saved preferences and report history require no migration. Roll back by restoring the untouched `v0.9.14` portable folder; firmware outputs remain ordinary BIN files.

### Downloads and integrity

- The stable GitHub Release publishes `NvtFwCombiner-v0.9.15-win-x64.zip`, its SPDX SBOM, provenance, candidate manifest, and outer SHA-256 list. GitHub also provides tag-derived source ZIP and TAR.GZ downloads.
- Verify the outer checksum list and provenance source identity before distribution. The Windows x64 package is self-contained and does not require a separately installed .NET or Python runtime.

## [0.9.14] - 2026-07-22

### Summary

This release makes the NT51919/NT51929/NT51932 AB Code pilot available through
the shared composition workbench, reports file-size health as soon as inputs are
loaded, fixes the requested targeted UI interactions, and replaces manual stable
tagging with a protected CI-owned release promotion. It does not admit
NT51950/NT51951 AB Code or perform the broader cross-workflow UI redesign planned
for `v0.9.15`.

### Product changes

#### AB Code pilot and typed input health

- Before → After: AB Code was hidden and rejected; the three approved 51929-family ICs now expose DP_AB, TPA, and TPB authoring, Preview, Build, report evidence, and independent DP1/DP2/TPA/TPB facts through the shared V2 composition path.
- Affected: Merge → AB Code for NT51919, NT51929, and NT51932. DP_AB requires/uses 512 KiB; TPA and TPB each require/use 256 KiB.
- Support status: Available as an owner-scoped pilot; exact six-operation/no-processor confirmation and firmware-owner support promotion remain human gates. NT51950 and NT51951 remain closed.
- Compatibility: Standard Merge, Customized Merge, Replace, saved reports, CLI tokens, and existing profile schemas are unchanged. Inputs shorter than the required span block; longer inputs warn and ignore the declared trailing range without mutating the source.
- Verification: Boundary tests cover one byte short, exact, oversized, large ignored tails, mixed/unknown TP versions, immutability, shared runtime execution, and the three-IC visibility fence.
- Limitations: The AB page intentionally reuses the released Merge layout. Full header/status/coverage unification and additional AB families are deferred.

#### Load-time diagnostics, IC details, and targeted UI correctness

- Before → After: input problems appeared too late or as noisy page badges, loaded slots could lose their accepted green state, empty Replace targets could look changed, dense base hatching could overpower changed ranges, coverage could leave unused width, filename tips could lose the full path or obstruct clicks, byte hover required touching glyphs, the action rail could overlap modals, and refreshing IC-dependent Merge choices could mistake a binding update for navigation away from Replace; loaded slots now show a green accepted state overridden only by pending/warning/error health, IC facts live in a compact icon-first pass-through hover/focus card that closes immediately after selection, sparse hatching plus a fixed legend distinguishes every kept range from solid changed ranges, bars fill the available width, filename hover shows the stable absolute path away from its clickable target, full byte cells hover, modal state removes background actions from hit testing, and Merge mode changes no longer leave Replace unless the user invokes navigation.
- Affected: Merge/Replace slot cards, IC selector, Output layout, Hex Editor byte cells, filename reveal, and the bottom-right `View file`/Build actions.
- Support status: Support-neutral presentation and typed Bootstrap projection; no IC range, processor, operation order, or support stage changes.
- Compatibility: Existing file selection, Explorer reveal-and-focus, Build/report commands, keyboard focus, English/Traditional Chinese resources, coverage proportions, and typed Changed decisions remain intact. Replace hatching now consistently means Kept, including unselected colored regions.
- Verification: UI smoke tests cover AB readiness, hidden AB cache clearing, semantic slot severity, Changed/Kept pattern transitions and legend bindings, exact 300-unit normalization, pointer pass-through, focus-tooltip selection lifecycle, mode-binding navigation isolation, pending-route accessibility, modal hit testing, and expanded action-rail spacing contracts. IC evidence now names verified/open workflows instead of presenting workflow counts as golden-case counts.
- Limitations: A global Button interaction/state rollout, shared Hex/Changes viewport, and Report issue-triage redesign remain scheduled for `v0.9.15`.

#### Canonical toolchain and CI-owned stable promotion

- Before → After: callers could use the wrong PowerShell/.NET entry and stable publication still depended on a manually created tag; the canonical Windows entry re-enters under PowerShell 7, bootstraps the pinned SDK, avoids duplicate package workflows, and the protected release workflow creates the immutable tag and complete Release only after exact-main/review/check/environment validation.
- Affected: repository bootstrap/test/package entry points, pull-request CI, `main` package preview, and stable GitHub Release promotion.
- Support status: Release infrastructure only; firmware support and byte behavior are unchanged.
- Compatibility: `python scripts/verify.py --all` remains the sole full verifier. The portable self-contained Windows x64 ZIP, SHA-256, SBOM, provenance, and GitHub source archives remain the distribution contract.
- Verification: Release-policy tests cover exact SHA/tree/review binding, protected-main context, unused/recoverable tag and Release states, closed asset manifests, digest validation, release-note rendering, and downloaded-package smoke.
- Limitations: The protected `release` environment, branch protection, clean-machine UI smoke, legal review, and human release/security approval must exist outside the repository before publication.

### Security

- AB inputs remain immutable; only the declared DP_AB/TPA/TPB prefixes enter the compiled operations, ignored tails remain report evidence, and short inputs produce no output.
- This release changes no CRC/header algorithm, external-processor authority, arbitrary command policy, or OneDrive/reparse-point fail-closed boundary.
- Stable promotion receives write permission only after the read-only candidate job and protected environment approval. It binds the reviewed PR tree, final `main` commit, annotated tag, release notes, asset names, sizes, hashes, SBOM, and provenance.

### Known issues

- NT51950/NT51951 AB Code is not available. Cross-workflow header/status/coverage unification, global white secondary-button feedback, shared Hex/Changes rendering, and one-glance Report issue summaries are deferred to `v0.9.15`.
- Firmware-owner confirmation of the exact pilot route and clean Windows x64 validation without development runtimes remain release gates; this changelog does not claim those external checks have passed.

### Upgrade and rollback

- Upgrade by replacing the complete previous portable folder with `NvtFwCombiner-v0.9.14-win-x64`; do not copy only the EXE or merge package contents into a OneDrive-synchronized profile tree.
- Saved preferences and report history require no migration. Rollback restores the untouched `v0.9.13` portable folder; outputs created by either version remain ordinary BIN files.

### Downloads and integrity

- The stable GitHub Release publishes `NvtFwCombiner-v0.9.14-win-x64.zip`, SPDX SBOM, provenance, candidate manifest, and outer SHA-256 list. GitHub also provides tag-derived source ZIP and TAR.GZ downloads.
- Verify the outer checksum list and provenance source identity before distribution. The package is self-contained for Windows x64 and does not require a separate .NET or Python installation.

## [0.9.13] - 2026-07-22

### Changed

- Firmware filenames are concise again instead of always showing an ambiguous partial or noisy absolute path. Clicking a selected source filename, generated-output filename, or recent-output action now opens Windows Explorer with that exact existing BIN selected; inaccessible or missing files report a visible failure without invoking a shell command string.
- The bottom-right action rail now overlays only its own compact footprint instead of reserving a full-width bottom band, so Build remains reachable without covering or shortening the lower workflow content. The report Inputs workspace owns its vertical scrolling, including when an expanded summary makes the page taller than the modal.
- User-facing workflow labels are now `Standard Merge`, `Customized Merge`, and `Customized Replace`. Existing `Normal` and `General` contract tokens, CLI behavior, saved data, profiles, and automation remain unchanged.
- NT51951 DP slot descriptions now state `(Initial Code + LDC)` for both Merge and DP Replace. This is guidance for the existing packaged payload shape and does not add a new input, range, or support claim.
- Base-firmware memory coverage keeps its gray fill and adds black diagonal hatching, preserving the existing byte meaning while making retained base regions visibly distinct from the panel background.

### Fixed

- Restored the bottom-right action icons and kept primary blue-button text white during hover so Build, dialog, and report actions remain readable. The TP-version confirmation now presents the keep/edit choice and base value with clearer visual hierarchy.
- CtrlRAM Replace output naming now uses the edited TP firmware version selected for the output backup; previously the bytes changed while the generated filename could retain the base version.
- A profile bundle rejected because its package path crosses a Windows reparse point now explains that OneDrive Files On-Demand can trigger the safety boundary and instructs users to re-extract the complete portable folder to a local non-synchronized directory such as `C:\Tools`. The fail-closed path validation is intentionally retained.
- Home workflow cards now use the same Standard/Customized terminology as their selectors, and the action-rail architecture contract matches the non-reserving overlay row.

### Security

- This release changes no firmware range, operation order, padding/truncation rule, CRC/header algorithm, processor authority, profile admission, report schema, or support stage. Source artifacts remain immutable, Explorer reveal accepts only an existing fully qualified file, and reparse-point profile roots remain rejected.
- AB Code candidates remain hidden and rejected at the Application run boundary. NT51919/NT51929/NT51932/NT51950/NT51951 evidence is not promoted by this UI stabilization release.

### Notes

- Upgrade by replacing the complete previous portable folder with `NvtFwCombiner-v0.9.13-win-x64`; do not copy only the EXE into an older or OneDrive-synchronized profile tree. Rollback restores the untouched `v0.9.12` folder and requires no saved-data or report migration.
- AB Code production re-admission plus aligned Merge/Replace Mode placement and compact evidence-status icons are scheduled for `v0.9.14`. The shared Raw Hex Editor/Change Report viewport, redesigned Changes workspace, and full global Button pressed rollout remain scheduled for `v0.9.15`; the latter still requires routed pointer/keyboard, disabled-state, reduced-motion, and effective high-contrast evidence.
- The release package is a self-contained Windows x64 ZIP with SHA-256, SBOM, and provenance sidecars. Verify those files before distribution. Clean-machine validation, accessibility assistive-technology review, legal review, and firmware-owner support promotion remain organizational gates and are not claimed by the local candidate.

## [0.9.12] - 2026-07-22

### Added

- Profile-driven CtrlRAM production routing for all 31 runtime profile/build-plan pairs across the 13 selectable ICs. Requested IC selects family, effective Common FW interval selects only among genuinely different postbuild profiles, and a typed Number selector chooses single, generic cascade, exact-count, or bounded count-range plans.
- Support-neutral CtrlRAM routes for NT51919/NT51929 cascade, NT51931/NT51932 single, NT51928 non-NB single/2-chip/3-chip, and NT51950/NT51951 cascade. NT51928 keeps DP and LDC as separate required DP Replace inputs; NT51950/NT51951 package LDC inside the DP payload.
- A bilingual IC Number mismatch confirmation that can switch to the detected plan without rereading or discarding compatible selections. Cancel keeps the current UI context and the authoritative Build path still blocks a contradictory exact plan.
- A bilingual navigation confirmation before leaving Merge or Replace with selected files. Cancel retains the page; confirm clears only that workflow's file/mapping selections while keeping device context, mapping addresses, and Settings.
- Typed failure summaries that automatically open on Build failure or missing output and show the primary reason, failed step, affected output, and next action.

### Changed

- Golden identities are regression evidence rather than production admission. PID, filename, exact fixture version, whole-file SHA-256, and a fixture's observed generic-cascade count remain visible in reports but do not choose a family or route.
- Common FW profiles now use half-open effective intervals from `1.0.0`. NT51926 uses the 1.4.1-sourced plan for `[1.0.0,2.0.0)` and the 2.0.0-sourced plan for `[2.0.0,infinity)`; every other single-profile IC accepts missing or later informational Common FW without inventing another boundary.
- NT51930 exposes exactly `1 IC` and `2–13 IC`; count 14 and above remains unavailable because no owner command plan exists. NT51927 and NT51928 non-NB expose only their owner-provided single/2-chip/3-chip plans.
- Selected CtrlRAM BIN cards use the completed/green state. Base firmware and Common/topology sections retain consistent width and reusable spatial padding.
- The bottom-right actions use a vertical action rail. Circular icons expand labels to the left on hover or keyboard focus without tooltip interception, Build remains the bottom primary action, and reduced motion retains an immediate static state cue.
- Pre-1.0 source-size governance retains the 75,000-line production ceiling and exact duplicate-JSON gate while replacing two brittle exact-equality partial ratchets with reviewed 4,500-line ceilings for `WorkbenchCompositionService` and `MainWindowViewModel`.

### Fixed

- CtrlRAM routing no longer returns size-zero/no-output merely because production input metadata does not match a hash-pinned golden tuple.
- CtrlRAM FWConfig reads and optional TP firmware-version edits use the canonical source/copy model rather than treating legacy copy/backup destinations as the user-edit source.
- Perfect-family filename hints can retain the selected IC without granting cross-family authority; partial-family and incompatible IC hints still require explicit confirmation.
- Build failures now publish a visible reason instead of silently leaving the user without an output file.

### Security

- Input/reference artifacts remain immutable; Legacy Combiner still operates only on host-created staging copies, and final output is independently rejected outside declared half-open write ranges.
- The route expansion changes no CRC/header algorithm, command order, processor authority, output naming, report schema, runtime dependency, AB behavior, or public support stage. All new profile routes remain support-neutral pending their normal direct-output and firmware-owner promotion gates.
- NT51928 NB remains excluded. NT51950/NT51951 AB remains a separate workflow and is not inferred from matching normal CtrlRAM/DP layouts.

### Notes

- Owner decision on 2026-07-22 supersedes the earlier visibility schedule: the repository remains Public through the stable `v1.0.0` release and becomes Private afterward. Public history, tracked owner-approved golden payloads, caches, and existing forks cannot be retracted by the later transition. This closure adds no new BIN/archive/secret payload; the exact existing public inventory and packaging boundary are recorded separately.
- Focused production tests cover actual Workbench output for the added routes, including DiffDLM presence/absence, 256/512 KiB container preservation, NT51928 DP/LDC tail preservation, report identity, and immutable sources. Clean-commit canonical verification and independent R3 code review pass. A real NT51926 Windows CLI Build matches its manifest expected output exactly, and the Number-mismatch run publishes no output; see [`v0.9.12-ctrlram-build-evidence.md`](docs/references/v0.9.12-ctrlram-build-evidence.md).
- The existing unsupported owner-handoff `.7z` inventory entry is not modified or silently accepted. It still blocks verification in the primary worktree, while the same reviewed commit passes `verify.py --all` in a clean detached worktree. Protected CI, clean-machine package smoke, per-plan firmware-owner promotion decisions, and final release packaging remain open gates.
- The shared Hex viewport, redesigned read-only Changes workspace, global Button pressed acknowledgement, and AB Code architecture re-admission are deferred to `v0.9.13`. All existing AB candidates remain hidden, support-neutral, and rejected by the Application run boundary in this release.
- No saved-data or report-schema migration is required. Upgrade by replacing the previous portable application folder; rollback uses the untouched `v0.9.11` package and does not require profile conversion.
- Stable downloads will include `NvtFwCombiner-v0.9.12-win-x64.zip` plus GitHub-generated source `.zip`/`.tar.gz`. Verify the published SHA-256, SBOM, and provenance before distribution; final values are generated only from the tagged `main` commit.

## [0.9.11] - 2026-07-21

### Added

- Profile-driven DP Replace authoring for every declared selectable IC, including the distinct NT51928 non-NB LDC FlashCode input. Authoring availability does not promote an IC/workflow to production support without its existing golden and firmware-owner gates.
- Opt-in startup traces with per-stage cumulative managed-allocation traffic, first-frame synchronous UI intervals, bounded background page-materialization intervals, and process working-set observations.
- Post-first-frame warm-up for immutable catalogs and the common Device Context, Replace, Merge, Settings, and Hex Editor visual trees without navigation, user-file reads, processor execution, profile mutation, or Build authority.

### Changed

- Reconstructed the release candidate from the exact final `v0.9.10` predecessor and retained its output-publication, immutable-input, CtrlRAM postbuild, report-delivery, firmware-identity, Build-completion, package-authority, stale-search, and final Changes behavior.
- IC Number remains a choice selector after Home navigation and warm-up. CtrlRAM inputs and Memory layout use profile-projected Common/Cascade or Common/Master/Slave topology groups rather than assigning DiffDLM to a generic single-IC group.
- Replace spacing is owned by the reusable `SpaciousPanel` default; nested input/group sections retain deliberate padding. The Build action stays in a fixed bottom-right rail with restrained hover/pressed/focus states, no tooltip interception, reduced-motion behavior, and no Memory layout occlusion.
- The Windows package remains self-contained and untrimmed while using compressed composite ReadyToRun. The measured candidate main EXE is 69,990,762 bytes and the complete ZIP is 75,358,293 bytes, both below the owner-approved 80,000,000-byte ceilings.

### Security

- No firmware range, operation order, CRC/header algorithm, processor authority, support stage, report schema, or runtime dependency is changed by the startup, package, and spatial UI work.
- The shared Raw Hex Editor/Change Report Hex viewport and redesigned range-only Changes workspace remain deferred to `0.9.13`.

### Notes

- On the recorded Windows machine, one warm-up plus five packaged Home launches measured a 908.146 ms process-to-window median. The one-second goal passes; the aspirational 0.8-second target does not and is not a universal claim.
- By owner decision on 2026-07-21, `0.9.11` is support-neutral: no IC/workflow support stage is promoted. Existing per-IC golden and firmware-owner gaps remain future support-promotion gates rather than blanket blockers for this release.
- Clean Windows x64 execution without separately installed .NET/Python, representative firmware UAT, accessibility/visual review, protected CI, final reviewed-main packaging, signing, and immutable release publication remain release gates.

## [0.9.10] - 2026-07-20

### Added

- Application-owned typed composition progress with stable phases, step counts, workflow context, accessible announcements, and a persisted reduced-motion mode that keeps status visible while removing non-essential animation.
- A typed post-commit delivery boundary that announces a usable atomic Build output before complete Change Report, Hex Diff, and history projection finish in the background; Preview and uncommitted failures expose no artifact.
- A bounded read-only Hex Diff for complete in-session reports: 16-byte output/ASCII rows, optional original rows, typed reason and expected/review-required verdict, before/after hashes, half-open output ranges, address jump, and a review-first range navigator. Persisted reports without verified before/output bytes degrade explicitly instead of inventing a comparison.
- Deterministic B/C performance surfaces for Automatic Build, Legacy Combiner sessions/launches/full reads, failed-input zero commit, fragmented reports, report history, startup restoration, immutable firmware inspection, and Raw Hex Editor search reuse.

### Changed

- One Build now performs one authoritative composition and report publication. DP changes from two runs/four artifact reads to one run/two reads; CtrlRAM changes from two processor sessions and `2C` launches to one session and the same exact `C` sequential launches.
- Legacy Combiner commands remain exact, sequential, hidden-window, hash-pinned, and staging-confined, while complete staged-firmware reads change from `2C+1` to one final read. Final independent diffing still rejects changes outside the union of declared write ranges; only the evidenced `MERGE_MODE` short-output path may read a selective predecessor tail.
- Report generation, JSON/history sizing, bounded history retention, large-report projection, startup report restoration, preference persistence, firmware inspection, output-name projection, Raw Hex Editor change tracking, and Search/Next reuse avoid repeated full scans/copies or dispatcher I/O while preserving their existing contracts.
- Successful Build keeps the UI responsive after atomic output commit and retains run ownership until the complete report is ready, preventing overlapping composition and report-history publication.
- Change review now opens in the focused Hex Diff workspace instead of presenting a long byte-change list as the primary view; JSON export, operation/postbuild/issues/raw evidence, and history reopen behavior remain available.

### Security

- External processor executable identity, command order/argv, per-command failure gates, private staging, immutable source artifacts, final write-range enforcement, atomic output promotion, and report evidence remain fail closed. No arbitrary executable path or script authority was added.
- The release changes no IC support promise, profile range, CRC/header algorithm, processor command, or product golden. NT51931 Replace remains Not available, and 13-command evidence remains count/order-only rather than an independent full-output golden claim.

### Notes

- Stable Node B is protected-main `v0.9.9` commit `32c37e25`; optimized production Node C is `6f3698dd`. The exact NT51926 two-command output and 10,000-difference report/JSON hashes remain identical across the comparison.
- PR #150's runtime integration baseline is `e968a310`; subsequent reviewed UAT, safety, release-manifest, progress, and release-review fixes remain part of the current `0.9.10` branch without redefining the Node B/C measured samples.
- The small physical two-command fresh-testhost case was slightly slower on Node C, so v0.9.10 claims deterministic execution/read/allocation reduction, not a Legacy Combiner wall-clock improvement for that case.
- The exact review-fix tree contains 60,050 nonblank production C#/AXAML lines under the owner-approved temporary maximum of 60,100; the 50-line increase above the earlier ceiling retains same-path firmware identity, coverage fallback, and final save-dialog revalidation. Code size is a maintainability gate, not the release performance KPI.
- The repository remains Public through `0.9.11` by owner decision on 2026-07-20 and is scheduled to become Private after that milestone completes.

## [0.9.9] - 2026-07-19

### Added

- Canonical, manifest-pinned direct and fact-scoped golden evidence for the reviewed Standard Merge, DP Replace, and CtrlRAM Replace cases, including the final 2026-07-18 owner intake and exact provenance, size, and SHA-256 identities.
- Exact V2 CtrlRAM routes for the admitted owner cases, with ordered postbuild commands, declared processor read/write ranges, immutable inputs, output hashes, and replacement-versus-header/CRC difference classification locked by regression tests.
- Closed canonical golden inventory validation under `IC/workflow/variant-or-version/topology/case/{inputs,expected,provenance}`, with diagnostics separated from expected outputs and link/junction escapes rejected.

### Changed

- Retired the production V1 composition compiler and its remaining runtime authority after exact V2 route and fail-closed coverage; the constrained Legacy Combiner executable and runner remain the deliberate exception.
- CtrlRAM replacement inputs now follow the physical Postbuild model and copy at most the declared section maximum while accepting shorter immutable sources; oversized sources still fail closed, and section expected/maximum byte facts are projected to the workbench.
- DP Replace requires the same-IC canonical Standard Merge map and a complete compatible Reference FlashCode. AB FlashCode remains a separate evidence-gated profile concern and is not inferred from Standard Merge offsets.
- Kept NT51931 Replace unavailable while preserving its reproducible evidence-only Combiner investigation; non-exact or release-excluded shapes remain fail closed rather than being promoted from family similarity.
- Consolidated the owner-approved canonical golden and external-tool inventories without changing runtime routes, profile facts, firmware bytes, expected outputs, or support status.
- Moved the generated CRC Worker 0.1.0 payload from the release root to the closed `external-tools/crc-worker/0.1.0/` package path while preserving Protocol 1.0, its manifest hash, and the packaged `123456789` self-test.

### Security

- External processors remain hash-pinned, package-allowlisted, staged, and independently diff-constrained. DiffNFMerge is repository evidence only: it is not runtime-registered, executed, or included in the release ZIP.
- Production C#/AXAML remains below the owner-approved 54,000-nonblank-line ceiling without removing required safety, evidence, range, CRC/header, or fail-closed checks.

### Notes

- Exact golden verification and runtime availability remain distinct from product-support promotion; R3 firmware-owner review continues to gate promotion.
- The earlier `v0.9.9` tag incorrectly pointed to an internal milestone tree that still reported version `0.9.8`. The owner explicitly approved replacing that tag only after this metadata-aligned tree passes review and required CI and is merged to `main`; `v0.9.9.5` remains an internal predecessor tag and is not stable package authority.

## [0.9.8] - 2026-07-16

### Added

- Exact canonical ratchets for hand-written production C#/AXAML, byte-identical profile/schema JSON, oversized partial-type aggregates, and the Windows release ZIP.
- Deterministic package smoke enforcement for the owner-approved 58,076,715-byte maximum, including manifest, hash, SBOM, provenance, external-tool allowlist, worker self-test, and desktop startup checks.

### Changed

- Reduced production C#/AXAML from the 60,237-line `v0.9.7` baseline to the owner-accepted 56,742-line final ratchet without changing firmware behavior or support state.
- Reduced exact duplicate profile/schema JSON from 10,781 to 1,156 lines, `WorkbenchCompositionService` from 6,033 to 4,483 lines, and `MainWindowViewModel` from 3,035 to 2,847 lines.
- Consolidated canonical schema ownership, built-in bundle registration, external Combiner tool resolution, byte-range/string helpers, CLI/UI run lifecycles, local JSON persistence, and immutable report projections.
- Retired only verified test-only, unbound, pass-through, synthetic, or exactly replaced compatibility surfaces; required validation, tests, evidence manifests, and external processing boundaries remain intact.

### Security

- Legacy Combiner 1.13.0 and its constrained staged runner remain the explicit legacy exception; no executable path, command, read/write range, CRC/header behavior, or runtime support state is promoted by this release.
- AB and CtrlRAM candidates retain their direct or fact-scoped evidence gates, and C# does not write AB header CRC bytes.

### Notes

- The reviewed local Windows candidate ZIP remains below the owner-approved 1% growth ceiling; exact bytes and SHA-256 belong to the immutable package evidence for its source commit.
- CtrlRAM golden byte parity/output sign-off, protected remote CI, signing/legal approval, and an independent clean-machine package run remain explicit release/support gates.

## [0.9.7] - 2026-07-15

### Added

- Evidence-gated AB Merge candidates for NT51919, NT51929, NT51932, NT51950, and NT51951, including direct or fact-scoped applicability records, Python-reference parity, and exact legacy Combiner 1.13.0 command coverage where established.
- Manifest-driven candidate IC intake, logical-output General Merge compilation, runtime reference-replace compilation, and compiled final-output validation reports.
- A non-routed NT51926 Common FW 1.4.1 CtrlRAM V2 candidate with canonical NVT FWConfig Backup resolution and closed external-processor write authority.
- Closed release-package evidence sidecars, external-tool allowlist verification, and deterministic package smoke checks.

### Changed

- Retired exactly replaced Standard Merge, DP Replace, and General Merge legacy definitions after their V2 parity gates, while preserving unsupported and owner-review blockers.
- Retired the duplicate DP Perspective C# fact catalog; NT51950/NT51951 capacities, TP/customer-information ranges, operations, and surfaced IC membership now project from the trusted V2 bundle and compiled plan.
- Consolidated audited Avalonia slot, firmware-fact, icon, and coverage-state colors into one semantic token owner without moving firmware decisions into Presentation code.
- Final-output validation failures now block output publication and report precise stable issue codes and validation outcomes.

### Security

- AB and CtrlRAM candidate profiles remain outside Application runtime admission until their per-IC product golden and firmware-owner gates close.
- External Combiner processing remains confined to host-created staging artifacts with declared read/write ranges; no user firmware source is mutated in place.

### Notes

- This cumulative integration advances repository and package metadata directly from `0.9.2` to `0.9.7`; no retroactive `0.9.3` through `0.9.6` release tags are created.
- NT51919 still requires owner approval of its fact-scoped alias, NT51932 and NT51951 still require direct or approved alias/product evidence, and the selected CtrlRAM branches still require real expected outputs and firmware-owner review before runtime promotion.
- Stable package publication, signing, and support claims remain separate release gates.

## [0.9.2] - 2026-07-13

### Added

- Content-addressed source-schema inventory and deterministic materialization for every built-in V2 profile bundle.
- A closed allowlist for built-in bundle materialization, plus the 0.9.x completion roadmap and retirement gates for later workflow convergence.

### Changed

- Standard Merge runtime loading uses only the materialized V2 bundle registrations; duplicate per-bundle schema snapshots and the legacy runtime fallback were removed.
- The trusted bundle loader boundary, normal Merge/Replace byte behavior, promotion state, and AB Code behavior remain unchanged.

### Notes

- This is a local-verification milestone tag for profile-bundle consolidation, not a GitHub package release or product-support promotion.

## [0.9.1] - 2026-07-13

### Added

- Trusted source profile-bundle loading, canonical firmware-family/map resolution, and V2 profile compilation into the single `CompiledComposition` runtime boundary.
- V2 runtime routing for the existing golden-backed Standard Merge paths and NT51950/NT51951 DP Replace capacity variants, while retaining legacy comparison evidence.

### Changed

- Composition execution now owns mutable work-buffer initialization and accepts one compiled artifact rather than independently supplied profile and plan data.
- Standard Merge and DP Replace display projections derive executable facts from compiled V2 plans; NT51950/NT51951 DP Replace preserves customer information with the DP container.
- Runtime FWConfig metadata is read exclusively from the unambiguous NVT Backup at terminal `T - 0xFFF`; primary flash-map addresses remain inspection and evidence facts only.

### Notes

- This migration preserves product-support gates and does not claim new IC support, CtrlRAM parity, AB Code behavior, or packaged-install trust closure.

## [0.9.0] - 2026-07-11

### Added

- Standalone raw-BIN Hex Editor under Util Tools. It keeps one in-memory work copy, supports direct byte editing, overwrite/fill, insert/delete, ASCII search, original-row comparison, undo/redo, and Save As-only export without applying IC, profile, CRC, or postbuild rules.
- IC metadata facade and catalog-backed FlashCode version decoding for the DP main/sub bytes and TP FW/sub-version output tokens.
- NVT-copy FWConfig validation for all current Standard Merge golden outputs, plus catalog-backed CMI DP/Jira display metadata. The NT51950 CMI branch reads the validated TP ChipNumber and fails closed when it is unavailable.

### Changed

- Hex Editor rendering now uses one bounded custom viewport, immediate document extent, symmetric Hex/ASCII hover and selection, structural shift-block navigation, and blank-area context hit testing without creating one control per byte.
- ASCII search runs on a bounded memory snapshot, keeps complete result counts without retaining an unbounded highlight list, and supports cancellation without blocking the desktop UI.
- Unsaved state now reflects the actual in-memory bytes and source-address identity, including no-op edits, restored values, and insert/delete reversals.
- Canonical verification now terminates its repository SDK compiler servers after every .NET verification run, including a failed run, so idle MSBuild/Roslyn processes do not persist.
- External processor cancellation, timeout, desktop-window close, and CLI Ctrl+C now terminate the host-started process tree before returning control.

## [0.8.0] - 2026-07-09

### Added

- Home now exposes General Merge as a first-class workflow shortcut alongside Normal Merge and the reserved AB Code entry.
- Report review now groups inputs, changes, operation flow, postbuild evidence, issues, and raw JSON into clearer human-review sections.
- Output-difference review now groups accepted and review-required byte changes with readable section labels, range summaries, and byte previews.

### Changed

- Home workflow rows now provide stronger hover and pressed feedback so full-row navigation is visually discoverable.
- Report history rows reserve space for per-report delete actions so the right border and scrollbar no longer collide with the delete button.
- Primary report status avoids exposing SHA-256 details by default while keeping the full evidence in report details.

## [0.7.5] - 2026-07-08

### Added

- The Avalonia shell now uses English and Traditional Chinese text resources for the primary Home, Settings, Merge, Replace, and Report surfaces.
- Settings language selection now switches the visible UI immediately and is restored through the existing preference store.

### Changed

- Settings preference, catalog, tool, diagnostics, and report-history rows now describe the real current state instead of showing placeholder or pending wording.
- Report and workflow action labels are routed through the shared text-resource model so bilingual polish does not fork the XAML or ViewModel flow.

## [0.7.4] - 2026-07-08

### Added

- DP BIN slots now show gen_flash-derived DP version badges where evidence exists, with a warning badge when a selected IC still lacks a DP version rule.
- Report review now uses a wider evidence modal with Inputs, Changes, Operations, Postbuild, Issues, and Raw sections, including table-style operation range evidence.

### Changed

- Merge and Replace workbench pages now use a Build-first interaction model; Build validates current inputs automatically and disabled states surface the blocking reason in-page.
- Home workflow cards no longer show IC/Number selection hints that are only relevant inside Merge or Replace.
- The reference folder formerly named combiner info is now exposed as TDDI Flash Header for clearer owner-facing terminology.

## [0.7.3] - 2026-07-06

### Added

- Operation reports now carry structured provenance so each operation can be traced to a built-in profile, runtime General mapping, or saved rule.
- Saved composition rules can be validated from CLI with strict field checks that reject hidden command/script fields.
- General Merge CLI can consume reviewed saved-rule mapping rows through `--rule <rule.json>` and explicit `--slot <slot-id=path>` bindings, compiling them back through the shared General Merge planner.

### Changed

- Report review operation cards now show operation source alongside status, overlap, ranges, processor/tool details, and reasons.
- Saved-rule support remains data-first: General Replace saved-rule execution, UI Saved Rules, and promotion into normal workflows still require separate review.

## [0.7.2] - 2026-07-06

### Added

- General Merge v1 execution from CLI and UI, using explicit source-start, target-start, and length mappings over a caller-declared blank output image.
- General Merge workbench reports now include structured operation, input, output size/hash, and committed output evidence.
- General Merge memory coverage preview now shows reserved output bytes and explicit Source BIN writes before Preview/Build.

### Changed

- Merge mode selection now separates Standard Merge, General Merge, and reserved AB Code state in the desktop workbench.
- General Merge profile versioning follows the repository `VERSION`/assembly informational version instead of duplicating a literal version in code.

## [0.7.1] - 2026-07-06

### Added

- Replace reports now include final output-vs-reference difference rows, with accepted classifications for declared replacement ranges and IC/IC-number-specific postbuild CRC/header ranges.
- Report review UI now surfaces the accepted output-difference table alongside operations, external Combiner commands, and mutation evidence.
- Golden self-replacement tests now verify Replace report differences: DP self-replacement must produce no output-difference rows, while CtrlRAM postbuild self-replacement may produce only accepted CRC/header rows.

## [0.7.0] - 2026-07-06

### Added

- IC FlashMap workbook, postbuild BAT, mmap, and combiner-info reference documentation for CtrlRAM postbuild investigation.
- Release package reference payload plan for approved human-review evidence and manifest-declared Standard Merge golden fixtures.
- Real-tool CtrlRAM postbuild smoke coverage for accepted 16-byte self-replacement cases.
- General Replace execution path for explicit mappings, including TP-touch postbuild refresh and structured report evidence.
- Local report history persistence for Preview/Build reports, including reopenable report metadata and warning severity display.

### Changed

- Clarified current CtrlRAM postbuild gaps: empty `map.txt` staging is implemented for no-overlay smoke cases, while overlay map content, NT51926 copy-header initialization, NT51930 hidden DiffDLM mutation, and NT51931 Combiner 1.13.0 crash remain evidence gates.
- Updated owner handoff notes so already recorded NT51930 and NT51950/NT51951 Standard Merge golden fixtures are no longer listed as required uploads.
- Clarified that `refcode/` remains exactly two Python snapshots; FlashMap evidence lives under `docs/references/` and approved runtime binaries live under `external-tools/`.
- Split shared workbench run context from workflow-specific Merge/Replace planning, including General Replace, CtrlRAM Replace, and DP Replace adapters.
- Centralized product version metadata on the repository `VERSION` file for MSBuild assembly/package metadata and shell display.
- NT51950/NT51951 DP Replace now derives the displayed and executable DP range from the selected base image instead of a fixed maximum length.
- NT51926 and NT51930 CtrlRAM postbuild selection is category-aware from FWConfig Common FW version, with TP Overview notes aligned to the selected category.

## [0.5.0] - 2026-07-02

### Added

- Bootstrap workbench facade for desktop Settings, memory-map, IC catalog, and Standard Merge run contracts.
- First-sample `v1.0.0` readiness gates for support matrix and package release evidence.
- Executable Standard Merge profiles for the full v1 IC merge list, including NT51930 flash-map ranges and NT51950/NT51951 DP Perspective variable-length DP input padding plus TP overlay.
- Replace selection overview chip and modal so collapsed CtrlRAM groups still show how many replacement targets are selected and what Preview requires.

### Changed

- Presentation and Golden Regression test dependencies now route through Bootstrap instead of directly referencing Application/Profile/Infrastructure firmware catalogs.
- Supported IC matrix now separates executable profiles, flash-map catalog coverage, CtrlRAM postbuild command coverage, and production Replace profile gaps.
- Desktop app, CLI, and package metadata are aligned to stable version `0.5.0`.

## [0.5.0-dev.0] - 2026-07-01

### Added

- Catalog-backed Settings surface for profiles, tool bindings, diagnostics, preferences, and readiness.
- Shell breadcrumb/history navigation that can return to an earlier page level.

### Changed

- Updated app, assembly, CLI, and desktop shell version display to `0.5.0-dev.0`.
- Scoped Device Context to Merge and Replace workflow pages instead of showing it globally.

## [0.1.0-dev.0] - 2026-06-25

### Added

- Final `Dennis40816/nvt_fw_combiner` private repository identity and MIT baseline.
- Root canonical `SPEC.md`, .NET SDK 10.0.301 pin, Avalonia 12.0.4 solution scaffold, bootstrap/install scripts and active CI/release workflows.
- Immutable official `dotnet/install-scripts` source pin for repository-local .NET installation.
- Orthogonal composition kind, initializer, experience, audience, layout and region-access model.
- Display, TP HW, TP FW and General Replace experiences; General Merge with extensible BIN/mapping support.
- Development tag policy with initial node `v0.1.0-dev.0`.
- Tester Codex agent, golden-regression and UI-experience skills, plus nested layer instructions.
- Initial Domain range value objects and architecture tests without claiming firmware parity.

### Changed

- Replaced closed workflow-family execution semantics with experience/access authoring policy.
- Moved the canonical implementation spec to repository root and converted the old path to a compatibility pointer.

## [0.0.3] - 2026-06-25

### Added

- Separate versioned Composition Request and Composition Report contracts with JSON Schemas.
- Explicit MIT license-scope rules for proprietary/reference material.
- Input-slot/address-space instancing, profile support status, processor purpose, and stronger operation metadata in the profile schema.

### Changed

- Separated firmware integrity outcome (`none`, `verify-existing`, `recalculate-and-write`) from external worker authority (`calculate`, `transform`).
- Expanded report evidence for blank/reference initialization, custom mappings, processor claims, host-verified byte diffs, and atomic output commitment.
- Refined the `nvt_fw_combiner` recommendation and repository-creation gate.

## [0.0.2] - 2026-06-25

### Added

- Recommended private repository name `nvt_fw_combiner` and root MIT License.
- Canonical composition variable model and JSON Schema.
- One-engine ADR: Merge uses blank initialization; Replace uses a reference-image clone.
- Replace workflows for AE/CtrlRAM, DP plus whole TP, and Arbitrary Segment mappings.
- Custom Merge layout editor requirements with drag and exact table/manual input.
- Per-profile-stage integrity dispositions and an explicit IC integrity evidence matrix.
- Reserved Protocol 2 staged Python CRC/header transform with independent host diff validation.
- Repository `polytail` Agent Skill to block low-quality AI-generated code.

### Changed

- External Python authority now permits mutation only of a host-owned staging copy, never original/final firmware.
- Codex handoff, milestones, release package, repository gate, AGENTS, and acceptance criteria now follow the unified composition architecture.

## [0.0.1] - 2026-06-25

### Added

- Initial implementation specification and repository seed.
- Clean Architecture and pure external Python CRC calculation proposal.
- CRC worker Protocol 1.0 prototype and tests.
- Layered AGENTS, Codex configuration, initial repository skills, CI/release templates, and two Python reference snapshots.
