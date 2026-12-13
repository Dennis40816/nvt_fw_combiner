# NT51951 BKL segment CRC (observed)

Status: observed format, not a vendor specification. NFC does not compute,
verify or rewrite these CRCs. Output bytes are unchanged by this record.

## Segment header

Each BKL segment starts at a 4 KiB-aligned flash offset.

| Offset | Size | Content |
| --- | --- | --- |
| +0 | 1 | Marker `0xAC` |
| +1 | 4 | CRC, big-endian |
| +5 | 1 | Flag. High nibble: reload. Low nibble: CRC bypass. |
| +6 | n | Data covered by the CRC |

A normal segment has flag `0x66`. Segments with flag `0x69` or `0x99` store
CRC `0xFFFFFFFF`.

## CRC parameters

- Polynomial `0x04C11DB7`, initial value `0xFFFFFFFF`.
- Not reflected (MSB first), no final XOR.
- Each data byte `XX` is fed as one 32-bit word `00 00 00 XX`.

This equals CRC-32/MPEG-2 over a stream where every data byte is expanded to
four bytes. Test vectors for this word-fed form:

| Data | CRC |
| --- | --- |
| empty | `0xFFFFFFFF` |
| `00` | `0xC704DD7B` |
| ASCII `123456789` | `0x1556F485` |

Reference implementation:

```python
TABLE = []
for n in range(256):
    c = n << 24
    for _ in range(8):
        c = ((c << 1) ^ 0x04C11DB7) & 0xFFFFFFFF if c & 0x80000000 else (c << 1) & 0xFFFFFFFF
    TABLE.append(c)

def segment_crc(data: bytes) -> bytes:
    c = 0xFFFFFFFF
    for b in data:
        for x in (0, 0, 0, b):
            c = ((c << 8) & 0xFFFFFFFF) ^ TABLE[(c >> 24) ^ x]
    return c.to_bytes(4, "big")
```

## Data lengths

The lengths below were derived from sample images. They are observed values,
not a specification. The length of the DP segment at `0x5000` is not yet known.

| Segment | Length from +6 |
| --- | --- |
| `0x1000` | `0x63` |
| `0x2000` | `0x81` |
| `0x4000` | `0x19` |
| `0x6000` | `0x400` |
| `0x9000` | `0x9` |
| `0x41000` | `0xE46` |
| `0x42000` | `0x69C` |
| `0x43000` | `0x50` |
| `0x44000` | `0x7000` |
| `0x53000` | `0x1F00` |
| `0x57000` | `0x305` |
| `0x58000` | `0xA2` |
| `0x59000` | `0x282` |
| `0x5A000` | `0x982` |
| `0x5B000` | `0x142` |
| `0x5D000` | `0x69C` |

## Value at `0x40100`

Two DP initial-code samples store `B5 D5 67 B9` at `[0x40100, 0x40104)`.
This equals the same CRC over `0xF1` (241) bytes of `0xFF`, stored big-endian.
In both samples `[0x40000, 0x40100)` is all `0xFF`.

Which bytes this value covers is a guess. Any all-`0xFF` area of `0xF1` bytes
gives the same CRC, so the samples cannot show the covered range.

The reference output and the LDC sample hold `0xFF` at `[0x40100, 0x40104)`.
The owner decided that NFC keeps the DP bytes there and does not clear them.

## Evidence

On 2026-12-11 this algorithm matched every flag-`0x66` segment in three
private samples: one DP initial code (15 segments), one LDC file (4 segments)
and one reference output (10 segments). A second DP sample matched the
`0x40100` value. The samples stay outside Git.

## Relation to NFC behavior

- NFC never computes or rewrites a segment CRC. Each map region keeps the
  bytes of the input file that owns it. Without an LDC, the LDC windows keep
  the DP bytes, so the DP segment CRCs stay valid.
- The `0x42000` page of the reference output is a copy of the DP `0x5D000`
  page with byte +6 changed (`0x82` to `0x83`) and the CRC recomputed. NFC
  does not produce that page. The owner decided on 2026-12-11 that NFC keeps
  the owning input's bytes there and copies nothing from `0x5D000`.
- Against that reference output, NFC therefore differs in 1,655 bytes:
  1,651 in the `0x42000` page, where all inputs hold `0xFF`, and 4 at
  `[0x40100, 0x40104)`. These are known, owner-accepted differences.
- The integrity facts in the IC files stay `unknown`/`preserve`. The IC file
  schema has no field for this algorithm.
