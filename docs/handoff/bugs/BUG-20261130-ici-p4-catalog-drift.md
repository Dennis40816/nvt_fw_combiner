# BUG-20261130-ici-p4-catalog-drift: catalog gate misses per-invocation and non-NF drift

Status: fixed
Severity: P1
Found: 2026-11-30, primary Codex session, correcting the second independent IC review at `feature/1.3.0/ici-p4@e913ff16556032fbdc01f4e5043c6bacf45ab293`.
Where: `scripts/check_ic_files.py`, catalog command and processor-stage comparisons.
Observed: Only the command-ID union, NF geometry and block order are checked. A missing command in one invocation, a different IC's command, wrong mode/CRC, non-NF geometry, hidden NF offsets/lengths, AB B-offset, stage ranges and placed-write bounds can escape the gate.
Expected: Each invocation matches its complete ordered owner catalog contract; every block endpoint, stage read/write range and policy placement is checked against independent built-in/C# declarations.
Evidence: Initial selected regression: 8 failed, 74 deselected; all eight mutations were incorrectly accepted. Parametrized coverage now includes every block category and read/write removal/range mutations across all 52 legacy invocations. Both checker modes pass in 3.91 s / 3.15 s. Cascade inventory is pinned to 58 command IDs, 96 instances, 44 NF blocks and 43 layouts.
Owner: primary Codex session, `feature/1.3.0/ici-p4`; host reviews.
Resolution: Local p4 patch extends the existing checker using the postbuild catalog, version-bound built-in maps and profile views. AB arguments are pinned in one small provenance reference and compared with C# source by pytest. Cascade writes use the active-record payload rule; Backup placement is compared separately. Final full-suite counts are recorded in `report-nfc-ici-p4.md`. No host build, firmware execution or byte parity is claimed.

Final local evidence: both complete pytest modules pass, 185 tests in 297.71 s; formatter/check and both checker modes pass on this local patch. Host integration remains pending.
