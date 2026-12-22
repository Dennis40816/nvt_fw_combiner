# BUG-20261130-nt51925-ic-profile-drift: NT51925 IC facts predate the merged S0 contract

Status: fixed for the two CtrlRAM Replace layouts; the General Replace layout is open (see Open)
Severity: P1
Found: 2026-11-30, primary Codex session (model identifier unavailable), on feature/1.3.0/ic-925 at 8d64bd4b9.
Where: profiles/ic-files/ic/nt51925.yaml and its selected facts, rule and legacy invocation.
Observed: The structure checker rejects missing S0 Normal CtrlRAM and S0 header CRC may-write ranges after the two independent PRs merge. The CtrlRAM mapping whitelist also omits the newly allowed S0 Normal region.
Expected: The two FW1.4.1 cascade CtrlRAM Replace layouts project the merged family/profile and catalog, per ADR 0084's 2026-11-28 amendment.
Evidence: Initial python -B scripts/check_ic_files.py failed with Processor may-write ranges differ from built-in profile. The corrected local checker reaches RESULT: PASS; five new mapping mutation cases cover omission, duplication, protected access and geometry/access drift.
Owner: primary Codex session, feature/1.3.0/ic-925; host reviews.
Resolution: Reused the canonical built-in authority to update scoped IC projections and formatter-generated lock hashes. Extended the existing stage checker with NT51925 CtrlRAM mapping comparison. Both requested pytest modules pass: 213 tests in 457.26 seconds. No built-in profile, expected firmware bytes or support claim changed. The S0 firmware header parent is hidden. The built-in profile lists it without an access rule, and ADR 0084 forbids the bytes outside the two CRC fields, so the IC file uses the stricter value.
Open: The FW1.4.1 cascade 256 KiB General Replace layout keeps the facts from before #715: one undivided gap [0x100,0x200) and a read-only S0 Normal CtrlRAM. ADR 0084's 2026-11-28 amendment and the family modeIds name only CtrlRAM Replace, and ADR 0084 excludes General Replace, so this change does not extend General Replace. That layout shares the legacy invocation whose may-write ranges grew. No built-in route uses it and the runtime does not read IC files, so no byte changes. The checker reports its binding as not compared with a built-in profile. It must be decided before the loader switch.
