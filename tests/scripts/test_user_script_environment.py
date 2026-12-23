# Copyright (c) 2026. All rights reserved.
"""Run the shipped examples with the ADR 0086 minimal Windows child environment."""

import json
import os
import shutil
import subprocess
import sys
import unittest
from unittest.mock import patch

import test_user_script_examples as examples

PYTHON = shutil.which("python")
WINDOWS_POWERSHELL = shutil.which("powershell") if os.name == "nt" else None


def child_environment(folder, python):
    """Mirror the declared policy independently; never copy the ambient environment."""
    environment = {"TEMP": str(folder), "TMP": str(folder)}
    system_root = os.environ.get("SystemRoot")
    if system_root is not None:
        environment["SystemRoot"] = system_root
    if python:
        environment.update(PYTHONUTF8="1", PYTHONDONTWRITEBYTECODE="1")
    return environment


class WhitelistedScriptExamples(examples.ScriptExamples):
    """Reuse the complete example/helper assertions with host-equivalent staging."""

    def setUp(self):
        super().setUp()
        self.script_folder = self.folder / "script"
        self.script_folder.mkdir()
        shutil.move(self.folder / "nfc_script.py", self.script_folder / "nfc_script.py")

    def run_script(self, command):
        python = command[0] == sys.executable
        command = list(command)
        if python:
            self.assertIsNotNone(PYTHON, "The whitelist smoke test requires python from PATH")
            command[0] = PYTHON
            # Match the host: the environment itself must disable bytecode writes.
            if command[1] == "-B":
                command.pop(1)
        script_index = next(index for index, value in enumerate(command)
                            if str(value).endswith((".py", ".ps1")))
        source = self.folder / command[script_index]
        staged = self.script_folder / source.name
        shutil.move(source, staged)
        command[script_index] = str(staged)
        environment = child_environment(self.folder, python)
        # This caps a hung child only; no elapsed time is asserted. Windows PowerShell
        # alone takes about 30 seconds to run the example on a hosted runner.
        with patch.dict(os.environ, {"NFC_TEST_SECRET_TOKEN": "synthetic-do-not-inherit"}):
            result = subprocess.run(command, cwd=self.folder, env=environment, capture_output=True,
                                    text=True, encoding="utf-8", errors="replace", timeout=180, check=False,
                                    creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
        self.assertFalse((self.script_folder / "__pycache__").exists())
        return result

    def test_python_child_has_exact_environment(self):
        self.assertIsNotNone(PYTHON, "The whitelist smoke test requires python from PATH")
        environment = child_environment(self.folder, True)
        with patch.dict(os.environ, {"NFC_TEST_SECRET_TOKEN": "synthetic-do-not-inherit"}):
            result = subprocess.run(
                [PYTHON, "-c", "import json, os; print(json.dumps(dict(os.environ)))"],
                cwd=self.folder, env=environment, capture_output=True, text=True,
                encoding="utf-8", timeout=60, check=False,
                creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
        self.assertEqual(0, result.returncode, result.stderr)
        actual = json.loads(result.stdout)
        normalize = str.casefold if os.name == "nt" else str
        self.assertEqual({normalize(key): value for key, value in environment.items()},
                         {normalize(key): value for key, value in actual.items()})
        self.assertEqual(len(actual), len({normalize(key) for key in actual}))

    def test_python_uses_forced_runtime_settings(self):
        self.assertIsNotNone(PYTHON, "The whitelist smoke test requires python from PATH")
        result = subprocess.run(
            [PYTHON, "-c", "import json, sys; print(json.dumps([sys.flags.utf8_mode, sys.dont_write_bytecode]))"],
            cwd=self.folder, env=child_environment(self.folder, True), capture_output=True,
            text=True, encoding="utf-8", timeout=60, check=False,
            creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual([1, True], json.loads(result.stdout))

    def test_isolated_python_cannot_import_staged_helper(self):
        self.assertIsNotNone(PYTHON, "The whitelist smoke test requires python from PATH")
        script = self.script_folder / "isolated.py"
        script.write_text("import nfc_script\n", encoding="utf-8")
        result = subprocess.run(
            [PYTHON, "-I", str(script), "request.json"], cwd=self.folder,
            env=child_environment(self.folder, True), capture_output=True, text=True,
            encoding="utf-8", timeout=60, check=False,
            creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("ModuleNotFoundError", result.stderr)
        self.assertIn("nfc_script", result.stderr)

    @unittest.skipUnless(WINDOWS_POWERSHELL or os.environ.get("CI") == "true",
                         "Windows PowerShell is absent; its whitelist gate remains open")
    def test_windows_powershell_example(self):
        self.assertIsNotNone(WINDOWS_POWERSHELL, "Windows host must provide powershell from PATH")
        shutil.copyfile(examples.EXAMPLES / "example.ps1", self.folder / "example.ps1")
        result = self.run_script([WINDOWS_POWERSHELL, "-NoLogo", "-NoProfile", "-NonInteractive",
                                  "-File", "example.ps1", "request.json"])
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(bytes([0x42, 0, 0, 0]), (self.folder / "work.bin").read_bytes())
        self.assertEqual(
            {"warnings": [], "notes": ["The synthetic demo byte was written."]},
            json.loads((self.folder / "result.json").read_text(encoding="utf-8-sig")))


if __name__ == "__main__":
    unittest.main()
