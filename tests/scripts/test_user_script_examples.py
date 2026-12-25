# Copyright (c) 2026. All rights reserved.
"""Run the shipped examples on synthetic bytes; never consume firmware fixtures."""

import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest

EXAMPLES = Path(__file__).resolve().parents[2] / "docs" / "user-scripts"
POWERSHELL = shutil.which("pwsh") or (shutil.which("powershell") if os.name == "nt" else None)


class ScriptExampleFixture(unittest.TestCase):
    """Shared disposable staging for real-process example and helper tests."""

    def setUp(self):
        declared = os.environ.get("NFC_TEST_AREA_ROOT")
        if not declared or not Path(declared).is_absolute():
            self.fail("Load the user-level NFC_TEST_AREA_ROOT before running these tests")
        temp = Path(tempfile.gettempdir()).resolve()
        if not temp.is_relative_to(Path(declared).resolve()):
            self.fail("TEMP, TMP and TMPDIR must name a folder inside NFC_TEST_AREA_ROOT")
        self.folder = Path(self.enterContext(tempfile.TemporaryDirectory(prefix="nfc-script-", dir=temp)))
        self.request = {
            "protocolVersion": 1,
            "ic": "SyntheticIC",
            "rule": {"id": "demo", "fileName": "demo.json"},
            "step": {"number": 0, "phase": "post", "parameters": {}},
            "regions": [
                {"name": "demo", "addressSpace": "work", "start": 0, "end": 2, "access": "write"},
                {"name": "read", "addressSpace": "work", "start": 2, "end": 3, "access": "read-only"},
                {"name": "hidden", "addressSpace": "work", "start": 3, "end": 4, "access": "hidden"},
            ],
            "fields": [{"name": "demo.version", "range": {"addressSpace": "work", "start": 0, "end": 1}, "value": None}],
            "inputs": [],
            "writable": [{"addressSpace": "work", "start": 0, "end": 2}],
            "outputLength": 4,
        }
        (self.folder / "request.json").write_text(json.dumps(self.request), encoding="utf-8")
        (self.folder / "work.bin").write_bytes(bytes(4))
        shutil.copyfile(EXAMPLES / "nfc_script.py", self.folder / "nfc_script.py")

    def run_script(self, command):
        # Watchdog only, never an assertion about performance.
        # PowerShell writes redirected errors in the console code page, not always UTF-8.
        return subprocess.run(command, cwd=self.folder, capture_output=True, text=True,
                              encoding="utf-8", errors="replace", timeout=60, check=False)


class ScriptExamples(ScriptExampleFixture):
    """Behavioral examples and helper access checks in disposable staging folders."""

    def test_python_example(self):
        shutil.copyfile(EXAMPLES / "example.py", self.folder / "example.py")
        result = self.run_script([sys.executable, "-B", "example.py", "request.json"])
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(bytes([0x42, 0, 0, 0]), (self.folder / "work.bin").read_bytes())
        self.assertEqual(
            {"warnings": [{"message": "The demo version could not be read.", "region": "demo"}], "notes": []},
            json.loads((self.folder / "result.json").read_text(encoding="utf-8")),
        )

    @unittest.skipUnless(POWERSHELL or os.environ.get("CI") == "true", "PowerShell is not installed; real-runtime activation gate remains open")
    def test_powershell_example(self):
        self.assertIsNotNone(POWERSHELL, "CI must install PowerShell to execute both examples")
        shutil.copyfile(EXAMPLES / "example.ps1", self.folder / "example.ps1")
        result = self.run_script([POWERSHELL, "-NoLogo", "-NoProfile", "-NonInteractive", "-File", "example.ps1", "request.json"])
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(bytes([0x42, 0, 0, 0]), (self.folder / "work.bin").read_bytes())
        self.assertEqual(
            {"warnings": [], "notes": ["The synthetic demo byte was written."]},
            json.loads((self.folder / "result.json").read_text(encoding="utf-8-sig")),
        )

    def test_helper_enforces_region_access(self):
        source = """from nfc_script import region, field, warn, save
assert field('demo.version') is None
try:
    region('hidden')
except KeyError:
    pass
else:
    raise AssertionError('Hidden region was exposed')
try:
    region('read')[0] = 9
except TypeError:
    pass
else:
    raise AssertionError('Read-only region was writable')
assert len(region('demo')) == 2
region('demo')[1] = 7
warn('checked', region='demo')
save()
"""
        (self.folder / "check.py").write_text(source, encoding="utf-8")
        result = self.run_script([sys.executable, "-B", "check.py", "request.json"])
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(bytes([0, 7, 0, 0]), (self.folder / "work.bin").read_bytes())


if __name__ == "__main__":
    unittest.main()
