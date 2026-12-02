from __future__ import annotations

import importlib.util
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("core_copy_scan", ROOT / "scripts" / "core_copy_scan.py")
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = MODULE
SPEC.loader.exec_module(MODULE)


def source(name: str, extra: str = "") -> str:
    body = "".join(f"        total += values[{i}] * weights[{i}] + offset;\n" for i in range(8))
    return (
        f"using System;\nnamespace Demo;\n\nclass {name}\n{{\n"
        f"    int {name}Sum(int[] values, int[] weights, int offset)\n    {{\n        var total = 0;\n{body}{extra}"
        "        return total;\n    }\n}\n"
    )


class NfcLinesInCoreCopiesTests(unittest.TestCase):
    def test_lines_shared_with_core_are_counted(self) -> None:
        total, per_file = MODULE.nfc_lines_in_core_copies(
            [("src/Copy.cs", source("Same"))], [("src/Original.cs", source("Same"))]
        )
        self.assertGreater(total, 8)
        self.assertEqual(list(per_file), ["src/Copy.cs"])

    def test_copies_inside_nfc_only_are_not_counted(self) -> None:
        total, _ = MODULE.nfc_lines_in_core_copies(
            [("src/A.cs", source("Same")), ("src/B.cs", source("Same"))], [("src/Other.cs", "class Other { }\n")]
        )
        self.assertEqual(total, 0)

    def test_unrelated_code_is_not_counted(self) -> None:
        total, _ = MODULE.nfc_lines_in_core_copies(
            [("src/A.cs", source("Same"))], [("src/Other.cs", "class Other { int One() => 1; }\n")]
        )
        self.assertEqual(total, 0)

    def test_blank_lines_do_not_count(self) -> None:
        spaced = source("Same").replace("        var total = 0;\n", "        var total = 0;\n\n\n")
        total, _ = MODULE.nfc_lines_in_core_copies([("src/Copy.cs", spaced)], [("src/Original.cs", source("Same"))])
        plain, _ = MODULE.nfc_lines_in_core_copies([("src/Copy.cs", source("Same"))], [("src/Original.cs", source("Same"))])
        self.assertEqual(total, plain)


if __name__ == "__main__":
    unittest.main()
