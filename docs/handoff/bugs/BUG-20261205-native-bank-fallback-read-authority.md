# BUG-20261205-native-bank-fallback-read-authority: Native partial-bank fallback loses its declared TP read area

Status: fixed
Severity: P2
Found: 2026-12-05, primary Codex (runtime model not exposed), while addressing the fbk1 review at `80b7a15d1`.
Where: `IcRuleCompiler.BankReplace.Reference.cs`, `ReadPartialBankCounts`.
Observed: The declaration was constructed without a map or TP area, so the fallback-specific write refusal was unreachable; a moved marker instead produced a native-count mismatch.
Expected: ADR 0076's proposed read fallback must retain the selected bank's declared read authority and reject Backup-derived writes with `firmware-config.end-flag-fallback-write-unavailable`.
Evidence: fbk1 review P2; `fbk2-pin3-Bootstrap.txt` passes both A-moved and B-moved native cases, including a successful declared native-count control and a valid fallback-read control before the exact refusal.
Owner: fbk2, `feature/1.3.0/ic-cln1`.
Resolution: Local patch at `80b7a15d1` plus the uncommitted fbk2 change passes each bank's existing TP code region in bank-local coordinates to the existing Domain owner. No write range follows the found position. Build passed; host review remains required.
