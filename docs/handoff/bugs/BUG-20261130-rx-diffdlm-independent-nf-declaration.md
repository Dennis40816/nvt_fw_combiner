# BUG-20261130-rx-diffdlm-independent-nf-declaration: Cascade declarations omit the independent NF command block

Status: fixing
Severity: P2
Found: 2026-11-30, Codex primary runtime (model identifier unavailable), nfc-rx-bytes2, feature/1.3.0/rx-bytes at 30f51c5cb151b6466e6d2d113186be26b67be949.
Where: profiles/ic-files/tools/legacy-combiner.yaml:13494, :13769, :9359 (corrected NF blocks).
Observed: NT51932 count-3/count-4 and NT51951 count-2 command declarations are one block short; header-copy appears where the product's independent nf block belongs. The same NT51932 omission affects counts 2 through 8.
Expected: profiles/built-in/ctrlram-postbuild-v2/catalog.json:4979 and :5306 declare the independent staged NF block, separate from DiffDLM's preserved NF tails. DiffDLM record masks do not remove that block.
Evidence: Owner-provided rx-bytes-host-0143.txt; static ordered source/target/length comparison passes for all 8 affected count declarations after correction. This is declaration evidence, not firmware execution.
Owner: nfc-rx-bytes2, feature/1.3.0/rx-bytes
Resolution: Added the independent block and one shared source-view region per family, including dependent CtrlRAM/General layouts. Regenerated the lock; formatter check and check_ic_files.py pass. Product catalog, processor authority, masks, Golden bytes and difference bounds are unchanged. Host C# execution/review remains required.
