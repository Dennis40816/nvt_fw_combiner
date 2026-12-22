"""Preserve the original ordered mock arrays and the export storage format."""

import hashlib
import json
import tempfile
import unittest
from pathlib import Path

from scripts.design_parity import read_mock, write_mock


MOCK = (Path(__file__).resolve().parents[2] / "tests/NvtFwCombiner.UiSmoke.Tests"
        / "DesignParity/output-layout-v11/mock")
# Digests of the ten original arrays, serialized without whitespace or ASCII escaping.
ORIGINAL_DIGESTS = {
    "bank-dark": "ecddc2941319c0348d67348b530f8f5986ee577eda4879cb445ab32f430b9e2d",
    "bank-light": "b3a0c77ae9066afba30bab7f2b683f0b34dc6e95d5bd4e0d839682609d162b05",
    "collapsed-dark": "2e8dc44a2d19a08977b99f5eec9ea63df90dcee4d038eb442428e2de521784d9",
    "collapsed-light": "2e8dc44a2d19a08977b99f5eec9ea63df90dcee4d038eb442428e2de521784d9",
    "expanded-dark": "0d5f89e4434146f9006068f7096db324715afdc298cc195e984e8a2290a2e4f7",
    "expanded-light": "f5af2fa19334f88dd7ee276d3fe85317dd26358b24c9e251a1f1ebfb00c4e391",
    "initial-code-dark": "f6a36d933ea0e6012f7ee1b38140974d47c76189a1bc620d9f2316e2cc08e974",
    "initial-code-light": "4726f008df0aa74efa401ae10bf979303e48bde7453b6b410d0cba190d9c0ffa",
    "leaf-dark": "c975fcf641162774485e71d6c4876eb4f343af8fc16e032f185b10e85a6f293d",
    "leaf-light": "37a165a3a27efcc4dd72f0f3dc3407e18a86bf1d9f7e7c390046d9aadac23365",
}


class DesignParityMockTests(unittest.TestCase):
    def test_rebuilt_arrays_preserve_original_values_and_order(self):
        for name, expected in ORIGINAL_DIGESTS.items():
            with self.subTest(name=name):
                state, theme = name.rsplit("-", 1)
                elements = read_mock(MOCK, state, theme)
                serialized = json.dumps(elements, ensure_ascii=False, separators=(",", ":"))
                self.assertEqual(expected, hashlib.sha256(serialized.encode("utf-8")).hexdigest())

    def test_export_storage_round_trip_is_stable(self):
        spec = json.loads((MOCK.parent / "spec.json").read_text(encoding="utf-8"))
        states = {
            state["name"]: {
                theme: read_mock(MOCK, state["name"], theme) for theme in spec["themes"]
            }
            for state in spec["states"]
        }
        with tempfile.TemporaryDirectory(prefix="design-parity-storage-") as temp:
            out = Path(temp)
            write_mock(out, states)
            self.assertEqual(["dark.json", "shared.json"], sorted(p.name for p in out.iterdir()))
            for name in ("shared.json", "dark.json"):
                with self.subTest(name=name):
                    self.assertEqual(
                        (MOCK / name).read_text(encoding="utf-8"),
                        (out / name).read_text(encoding="utf-8"),
                    )


if __name__ == "__main__":
    unittest.main()
