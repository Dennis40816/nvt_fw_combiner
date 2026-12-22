"""Fast repository anti-slop checks used by the NFC review skill and CI."""

from __future__ import annotations

import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SCAN_ROOTS = (ROOT / "src", ROOT / "tools", ROOT / "scripts")
SKIP_PARTS = {
    "refcode",
    ".git",
    ".dotnet",
    "bin",
    "obj",
    "dist",
    "artifacts",
    "__pycache__",
}
SOURCE_SUFFIXES = {".cs", ".py", ".ps1", ".sh"}
PLACEHOLDER_PATTERN = re.compile(
    r"\b(?:TODO|FIXME|HACK|NotImplementedException|NotImplementedError)\b",
    re.IGNORECASE,
)
STALE_TOKENS = {
    "customMappings": "use explicitMappings",
    "custom-merge": "use customized-merge",
    "replace-ae": "use the supported CtrlRAM Replace workflow",
    "replace-arbitrary": "use the supported CtrlRAM Replace workflow",
}


def main() -> int:
    errors: list[str] = []
    # A pull request that changes src C# must fill the owner-search and duplication fields of its description.
    if subprocess.run([sys.executable, str(ROOT / "scripts" / "pr_body_check.py")], cwd=ROOT).returncode != 0:
        errors.append("pull request description check failed: see scripts/pr_body_check.py output above")
    for root in SCAN_ROOTS:
        for path in root.rglob("*"):
            if not path.is_file() or path.suffix.lower() not in SOURCE_SUFFIXES:
                continue
            rel = path.relative_to(ROOT)
            if any(part in SKIP_PARTS for part in rel.parts):
                continue
            text = path.read_text(encoding="utf-8")
            if path.name != "polytail_check.py" and PLACEHOLDER_PATTERN.search(text):
                errors.append(
                    f"placeholder marker in production/tooling source: {rel.as_posix()}"
                )
            if path.name not in {"polytail_check.py", "validate_repository.py"}:
                for token, guidance in STALE_TOKENS.items():
                    if token in text:
                        errors.append(
                            f"stale token {token!r} in {rel.as_posix()}: {guidance}"
                        )
            if "refcode" in text and path.suffix.lower() == ".cs":
                errors.append(f"C# source must not reference refcode: {rel.as_posix()}")

    # Duplicated C# under src/ may only go down. The baseline is scripts/dup_ratchet_baseline.json.
    ratchet = [sys.executable, str(ROOT / "scripts" / "dup_ratchet.py"), "--repo", "nfc", "--root", str(ROOT)]
    if subprocess.run(ratchet, cwd=ROOT).returncode != 0:
        errors.append("duplicate-code ratchet failed: see scripts/dup_ratchet.py output above")

    if errors:
        for error in sorted(set(errors)):
            print(f"POLYTAIL: {error}", file=sys.stderr)
        return 1
    print("Polytail fast checks passed.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
