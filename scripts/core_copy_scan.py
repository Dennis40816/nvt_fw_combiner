"""Count NFC source lines that are token-identical to Nvt.Core source (on demand).

NFC kept copies of Core code after Core extracted it (audit 2026-12-02: 16,520 lines).
This scan makes growth visible. It needs a Core checkout, so CI does not run it:
a weekly schedule would need a new workflow (R3) and a second checkout. Run it by hand
before a PR that adds or moves launcher, version-management or file-custody code, and
whenever a Core extraction PR merges.

  python -I -X utf8 scripts/core_copy_scan.py --core <Core checkout> [--core-ref origin/main] [--nfc-ref HEAD]

Metric: non-empty NFC lines inside runs of at least 50 identical tokens that also appear
under Core src/. Exit 0 when the count is not above the baseline, 1 when above it, 2 when
the comparison cannot run. Lower the baseline in this file when a PR removes copies.
"""
import argparse
import importlib.util
import sys
from pathlib import Path

BASELINE_LINES = 16520
MINIMUM_TOKENS = 50

_SPEC = importlib.util.spec_from_file_location("dup_ratchet", Path(__file__).with_name("dup_ratchet.py"))
assert _SPEC is not None and _SPEC.loader is not None
dup_ratchet = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(dup_ratchet)


def nfc_lines_in_core_copies(nfc_sources, core_sources, minimum=MINIMUM_TOKENS):
    """Return (lines, per_file) for NFC lines covered by a run that Core also holds.

    Both arguments are lists of (path, text). Runs shared only among NFC files do not count.
    """
    tagged = [("NFC/" + path, text) for path, text in nfc_sources] + [("CORE/" + path, text) for path, text in core_sources]
    texts = {path: text for path, text in tagged}
    covered = {}
    for group in dup_ratchet.duplicated_groups(tagged, minimum):
        if not any(o["file"].startswith("CORE/") for o in group["occurrences"]):
            continue
        for o in group["occurrences"]:
            if o["file"].startswith("NFC/"):
                covered.setdefault(o["file"], set()).update(range(o["start_line"], o["end_line"] + 1))
    per_file = {}
    for path, numbers in covered.items():
        lines = texts[path].split("\n")
        per_file[path[4:]] = sum(1 for n in numbers if 1 <= n <= len(lines) and lines[n - 1].strip())
    return sum(per_file.values()), per_file


def main():
    cli = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    cli.add_argument("--core", required=True, help="Core checkout")
    cli.add_argument("--core-ref", default="origin/main")
    cli.add_argument("--nfc", default=str(Path(__file__).resolve().parents[1]), help="NFC checkout")
    cli.add_argument("--nfc-ref", default=None, help="default: the working tree")
    cli.add_argument("--baseline", type=int, default=BASELINE_LINES)
    cli.add_argument("--top", type=int, default=10)
    args = cli.parse_args()
    nfc = dup_ratchet.read_sources(args.nfc, args.nfc_ref)
    core = dup_ratchet.read_sources(args.core, args.core_ref)
    if not nfc or not core:
        print("cannot compare: no C# files under src/ in one of the checkouts", file=sys.stderr)
        return 2
    total, per_file = nfc_lines_in_core_copies(nfc, core)
    print(f"{total} NFC lines match Core ({len(per_file)} files); baseline {args.baseline}")
    for path, count in sorted(per_file.items(), key=lambda item: -item[1])[: args.top]:
        print(f"  {count} {path}")
    if total > args.baseline:
        print(f"ABOVE the baseline by {total - args.baseline}. Adopt the Core type instead of copying it.")
        return 1
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (OSError, ValueError) as error:
        print(f"cannot compare: {error}", file=sys.stderr)
        sys.exit(2)
