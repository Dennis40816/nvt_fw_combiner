# ADR 0090: Separate NT51951 LDC slot

- Status: Accepted
- Date: 2026-11-30
- Owner decision amendments: 2026-12-06, 2026-12-09, 2026-12-10, 2026-12-11, 2026-12-15
- Amends: ADR 0031, Build-plan authority, decision 9, for NT51951 only
- Amends: ADR 0089 Standard Merge adoption (partially superseded 2026-12-15)

## Context

ADR 0031 describes NT51951 LDC as packaged inside DP. The owner selected a
separate optional LDC input for 1.3.0. No standalone production LDC fixture has
been supplied. Existing DP/TP Golden cases do not certify a selected LDC.
Acceptance of this ADR grants no certification.

The 2026-12-10 decision replaces the earlier whole-file LDC exclusive step
with same-address primary-window pastes for 512k and 1024k. The owner requested the 950 paste
mechanism at 18:07 and confirmed at 20:07 that the map's LDC segments are pasted
onto DP. The 20:14 correction reserves the 8M backup windows for AB Merge.

## Accepted Standard Merge rules

Except for the 256k plan described below, make an absolute copy of the whole DP onto the blank `0xFF` output first with `overlap: reject`,
then overwrite TP flash `[0xA000, 0x37000)` with `copy` and `replace-existing`.
Copy selected LDC ranges last with `replace-existing`. Later input bytes win,
including `0xFF`, equal values and differing non-FF values; overlaps produce
neither a conflict failure nor a conflict warning. The page `[0x37000, 0x38000)`
stays DP on the 512k/1024k routes. Their primary LDC windows are disjoint from TP.
LDC bytes outside the selected windows do not participate.
The 2026-12-15 17:2x owner decision sets output to the same length as the DP.
The DP must be the longest input: its effective length must be at least the
TP effective length; a flash-code tail such as an INX footer is not counted.
Until input-side detection exists, `IcRuleInputGeometry` computes effective
length from raw input length in one place. A longer TP fails compilation with
both lengths and the DP-longest requirement in the message. The check compares
TP with DP only. The initializer retains `length.inputs: longest` because
DP is the longest DP/TP input after admission. The selected whole-file 256k LDC
may still extend output and is excluded from that check. The bounded
512k/1024k LDC input does not extend output.

| TP IC count | Standard LDC input and output flash windows | Layouts |
| --- | --- | --- |
| 1 | `[0x41000, 0x42000)`, `[0x43000, 0x5E000)` | 512k, 1024k |
| 2 | `[0x41000, 0x5E000)` | 512k, 1024k |

The 1IC page `[0x42000, 0x43000)` stays DP. The unnamed dark-green map cells
inherit the name above them: 1IC PRAM+DRAM is `[0x44000, 0x57000)`.
The window lists have one declaration in `parts/nt51951.facts.yaml`, included
by both layouts. The verbatim flash-map export is
[`nt51951-ldc-map.csv`](../../testdata/ic-files/nt51951-ldc-map.csv). Its inclusive
`end` column is converted to half-open ranges by the map regression test.

At 18:58 the owner said: 「Ic 數量從 tp 讀取就好了吧」. The canonical TP
`firmware-config-general-parameters` locator and decoder read `observed-ic-count`
(`u8Chip_Num`, TP flash `0x36017`). Application admits 1 or 2 and supplies
`tp-ic-count` to the existing profile conditions. Reading this declared field
is not inference from filename, PID, version, hash or Golden identity.
Standard Merge remains selector-free; `ic-count` is not used for these windows.
The selected-LDC publication pins a declared 1IC template; the binding owner
checks that template before compiling the observed count's plan from the same
profile. This template fact is not a fallback for unreadable runtime metadata.

LDC is optional, zero or one immutable input. With no LDC selected, the plan,
operation list and output bytes remain unchanged for 256k, 512k and 1024k.
For 512k and 1024k with LDC selected, a missing/unreadable count or a count other than 1 or 2 is a
typed refusal. LDC must cover at least `0x5E000` bytes. Longer real containers,
including full 4M/8M images, are accepted without a container-size warning and
do not extend the output. Standard Merge has no LDC plausibility pre-check.

The 256k (2M) route keeps the 1.2.1 LDC rule exactly, including 256k with
LDC: the map has no 2M column and its primary windows cannot fit that layout.
The plan `standard-merge-for-nt51951-256k-with-ldc` is the trunk 1.2.1 plan
under a 256k-only id, using one exclusive step for the whole DP, the TP slice and the whole selected LDC. LDC must cover at least `0x5D000` bytes, keeps its uniform-content warning,
can extend the output and needs no TP IC count. It remains exclusive until the owner decides how to paste 256k LDC: replacing the whole capture would erase DP bytes with `0xFF` outside the LDC windows. Every NT51951 Standard
capacity therefore still offers the same DP, TP and LDC input slots.
For 1024k, bytes at and beyond `0x5E000` remain DP except where TP writes;
Standard Merge does not paste the 8M backup windows.

## Integrity and evidence

The raw header/CRC fact remains `unknown`. A rule-scoped `preserve` declaration
proves immutable provenance through the FF-initialized absolute DP copy and subsequent
replace copies, or the 256k exclusive step. The existing proof owner admits the required DP copy followed by TP
and optional LDC copies, with optional-input presence conditions and the existing
IC-count equality conditions. Copies use `replace-existing`, complete minimum
source coverage and declared output bounds. The 256k exclusive sources follow their
captured lengths within the DP-length output, extended only by selected whole-file LDC. A copy must not overwrite
declared preserved locations. Preservation sources are the union of exclusive and copy
sources; only selected optional inputs appear in effective provenance.
C# and Python enforce the same rule. No CRC correctness, header location,
verification or recalculation is claimed. The optional footer is separate
and disabled by default.

The observed BKL segment header and CRC are recorded in
[NT51951 BKL segment CRC](../references/nt51951-bkl-segment-crc.md). It is
reference evidence only and changes no plan or output byte. On 2026-12-11
the owner decided that each map region keeps the bytes of its owning input:
「為什麼要整頁抄 就是看那是誰的區域 保留那個檔案內容就好」. NFC copies no
`0x42000` page from `0x5D000` and keeps the DP bytes at `0x40100`.

Synthetic expectations are constructed independently from inputs and this
map, then compared over the complete output. No-LDC Golden expected bytes and
hashes remain unchanged. Selected LDC stays **unverified** (未認證); synthetic
comparison does not certify firmware. This firmware-semantic R3 change needs
firmware-owner review, exact write-range and byte evidence, and owner approval
of the changed route pins before integration.

## AB Merge and remaining evidence

At 20:45 the owner accepted the map's AB 1024k columns. AB Merge pastes the
same primary windows, chosen by the TP IC count, plus the backup windows
`[0xC0000, 0xD8000)` and `[0xDF000, 0xE1000)`. These copies run after the TP-A
and TP-B replace steps and replace the former whole-file `copy-ldc`/`copy-ldc-b`
steps. TP-A and TP-B must declare the same readable count. An AB LDC must cover
`0xE1000` bytes; AB Merge has no LDC plausibility check. Without an LDC the AB
plan and output are unchanged. The Desay format still admits no LDC.
On 2026-12-11 the owner approved publishing the optional LDC selection on the
common-format AB 1024k route: "AB is Standard plus the LDC applied once more."
The existing AB staging, processor and TP-only imports remain unchanged. CLI
`ab-merge build --ldc <path>` and the contract-driven Desktop slot use the same
published selection. Desay remains without LDC.

Supply standalone LDC/AB input provenance and independent production output
evidence before certification. Preserve the existing selection-scoped unverified
disclosure and canonical no-LDC Golden evidence. NT51928, NT51950 and CtrlRAM
replacement remain outside this amendment's scope. A schedule waives no gate.

## LDC version display (N-100, 1.3.0)

On 2026-12-11 the owner required the LDC version in 1.3.0, with no additional
test-version marking. It is the one-byte BKL MCU version inside the selected
LDC input, displayed as two uppercase hexadecimal digits under the localized
label `LDC version`. An absent LDC adds no version fact.

For Standard Merge 512k/1024k and AB Merge 1024k, the profile's existing selected
metadata locator uses the TP Backup `observed-ic-count`: 1IC reads
`ldc-input [0x4320A, 0x4320B)`; 2IC reads
`ldc-input [0x4420A, 0x4420B)`. AB uses TP-A's Backup after the existing peer
count admission. The owner sample establishes the 1IC byte as `0x80`; the 2IC
address remains presumed and unverified. The 256k legacy LDC route is outside
this version-location declaration.

The profile-native `ldc-version` structure joins the exact compiled metadata
map through the existing profile projector. The shared metadata inspector
resolves and decodes it once for the captured input batch; the Desktop renders
the typed observation. This adds no byte writer, copy, processor or change to
output bytes, and does not open the separately controlled AB LDC slot.

The separately reviewable default-name patch adds `L{ldc-version}` after the
Standard TP token, or after TP-B for AB's shared LDC input. Names without LDC
remain unchanged. The coordinator may omit that naming patch independently of
the required version display; naming approval does not certify the 2IC address
or the AB LDC workflow.
