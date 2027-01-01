# BUG-20270101-cli-fixed-ic-warning: Fixed CLI workflows omit IC mismatch advisories

Status: fixed
Severity: P2
Found: 2027-01-01, Codex / GPT-6, implementing the owner brief at
fix/1.3.x/cli-ic-mismatch-warning@ad8f94aa65d3c6dbe68b7cc2f1cee38cbac716ec
Where: src/NvtFwCombiner.Cli/CliApplication.StandardMerge.cs and ReplaceCliCommandHandler.CtrlRam.cs
Observed: Standard Merge and CtrlRAM Replace read inputs but do not emit the
IC mismatch advisory already rendered by AB Merge.
Expected: The owner brief requires the same advisory on stderr, keeping the
explicit profile authoritative and leaving bytes, reports and exit codes alone.
Evidence: Static inspection of the three handlers at the base; only AB Merge
calls DetectIcHint and IsIcMismatch. No runtime reproduction was permitted.
Owner: Codex, fix/1.3.x/cli-ic-mismatch-warning
Resolution: The AB Merge advisory loop is shared by all three commands, with
two regression tests on synthetic inputs.
