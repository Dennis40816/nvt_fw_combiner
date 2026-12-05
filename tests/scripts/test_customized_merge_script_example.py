# Copyright (c) 2026. All rights reserved.
"""Real Python keyword access on synthetic originals and an already built image."""

import hashlib
import json
import shutil
import sys
import unittest

import test_user_script_examples as examples
from test_user_script_environment import child_environment


class CustomizedMergeScriptExample(examples.ScriptExampleFixture):
    """Exercise the shipped helper and example without firmware or a second protocol."""

    def setUp(self):
        super().setUp()
        self.original = bytes([0x10, 0x20, 0x30, 0x40])
        self.before = bytes([0xA0, 0xA1, 0x01, 0x02, 0xA4, 0xA5])
        (self.folder / "inputs").mkdir()
        (self.folder / "inputs" / "payload.bin").write_bytes(self.original)
        self.request.update(
            step={"number": 0, "phase": "global", "parameters": {}},
            regions=[],
            fields=[],
            inputs=[
                {
                    "slot": "payload",
                    "path": "inputs/payload.bin",
                    "length": len(self.original),
                    "sha256": hashlib.sha256(self.original).hexdigest(),
                }
            ],
            writable=[{"addressSpace": "work", "start": 2, "end": 4}],
            outputLength=len(self.before),
        )
        (self.folder / "request.json").write_text(
            json.dumps(self.request), encoding="utf-8"
        )
        (self.folder / "work.bin").write_bytes(self.before)
        self.script_folder = self.folder / "script"
        self.script_folder.mkdir()
        shutil.move(self.folder / "nfc_script.py", self.script_folder / "nfc_script.py")

    def run_python(self, script):
        # Reuse the existing real-process runner with the host's minimal environment.
        from unittest.mock import patch

        with patch.dict("os.environ", child_environment(self.folder, True), clear=True):
            return self.run_script([sys.executable, "-B", str(script), "request.json"])

    def test_global_example_reads_original_and_built_bytes_and_preserves_length_and_outside(
        self,
    ):
        script = self.script_folder / "customized-merge.py"
        shutil.copyfile(examples.EXAMPLES / script.name, script)
        result = self.run_python(script)
        self.assertEqual(0, result.returncode, result.stderr)
        actual = (self.folder / "work.bin").read_bytes()
        self.assertEqual(bytes([0xA0, 0xA1, 0x11, 0x22, 0xA4, 0xA5]), actual)
        self.assertEqual(len(self.before), len(actual))
        self.assertEqual(
            [2, 3],
            [
                index
                for index, (old, new) in enumerate(
                    zip(self.before, actual, strict=True)
                )
                if old != new
            ],
        )
        self.assertEqual(
            self.original, (self.folder / "inputs" / "payload.bin").read_bytes()
        )
        self.assertEqual(
            {"warnings": [], "notes": []},
            json.loads((self.folder / "result.json").read_text(encoding="utf-8")),
        )

    def test_unknown_names_fail_clearly_without_saving(self):
        for function, name, error in (
            ("input_bytes", "missing", "Unknown input binding: missing"),
            ("input_bytes", "Payload", "Unknown input binding: Payload"),
            ("input_bytes", "payload-input", "Unknown input binding: payload-input"),
            ("output", "flashcode", "Unknown output keyword: flashcode; expected work"),
            ("output", "Work", "Unknown output keyword: Work; expected work"),
        ):
            with self.subTest(function=function, name=name):
                script = self.script_folder / "unknown.py"
                script.write_text(
                    f"from nfc_script import {function}, save\n{function}({name!r})\nsave()\n",
                    encoding="utf-8",
                )
                result = self.run_python(script)
                self.assertNotEqual(0, result.returncode)
                self.assertIn("KeyError", result.stderr)
                self.assertIn(error, result.stderr)
                self.assertEqual(self.before, (self.folder / "work.bin").read_bytes())
                self.assertFalse((self.folder / "result.json").exists())

    def test_original_input_is_immutable_and_output_view_cannot_resize(self):
        for expression, error in (
            ("input_bytes('payload')[0] = 0", "TypeError"),
            ("output('work')[2:4] = b'longer'", "ValueError"),
        ):
            with self.subTest(expression=expression):
                script = self.script_folder / "invalid-write.py"
                script.write_text(
                    f"from nfc_script import input_bytes, output, save\n{expression}\nsave()\n",
                    encoding="utf-8",
                )
                result = self.run_python(script)
                self.assertNotEqual(0, result.returncode)
                self.assertIn(error, result.stderr)
                self.assertEqual(self.before, (self.folder / "work.bin").read_bytes())
                self.assertEqual(
                    self.original, (self.folder / "inputs" / "payload.bin").read_bytes()
                )
                self.assertFalse((self.folder / "result.json").exists())


if __name__ == "__main__":
    unittest.main()
