# ADR 0103: Propose the output footer from a Merge input

- Status: Accepted
- Date: 2026-12-22
- Decision source: owner decisions for item N-125
- Amends: [ADR 0092](0092-generic-vendor-options-port.md), the rule that a new
  context starts with no vendor and no footer, for a Merge input with a footer;
  [ADR 0096](0096-customization-features.md) rule 3, which preselects a footer
  only for Replace; [ADR 0100](0100-shared-flashcode-footer-finishing.md), which
  kept input reading and the vendor session outside its scope

## Context

Standard and AB Merge split a declared INX footer off each input. The output
therefore lost the footer unless the user enabled it again. Earlier, Merge never
took the output footer from an input.

## Decision

1. In the desktop output dialog of Standard Merge and AB Merge, a footer on an
   input turns the "Append footer" switch on.
2. DP decides. TP decides only when DP has no footer; in AB Merge, TP A comes
   before TP B. An LDC footer never decides. Every input card still shows its
   own footer.
3. Only method 0x0 (checksum32) turns the switch on. If the deciding footer uses
   another method, the switch stays off, TP does not take over, and the input
   card marks the method as not supported.
4. The user can turn the switch off. The choice belongs to one dialog. The next
   dialog starts from the inputs again, so ADR 0096 rule 5 stays in force. Only
   the switch turns off a footer proposed from an input. Selecting vendor None
   leaves the switch on and the output keeps the footer, as in CtrlRAM Replace.
5. The dialog passes its result as the explicit `FooterIntent`. Execution never
   takes a footer from a Merge input. The CLI is unchanged: without
   `--inx-footer` the output has no footer. The execution fallback to
   `ReferenceFooter` stays limited to the CtrlRAM Replace Base.
6. With the switch off, or after the input is removed or replaced by one without
   a footer, the output bytes equal those of a build without a footer.

Customized Merge is outside this decision. CtrlRAM Replace, the footer bytes,
filename marks and verified combinations keep their existing rules.

## Rejected options

- Inheriting the footer in execution: the CLI would gain a footer without its
  option.
- Falling back to TP when the DP method is unsupported: the output would carry a
  footer that the main input does not ask for.
