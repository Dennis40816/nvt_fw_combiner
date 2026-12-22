# Copyright (c) 2026. All rights reserved.
"""The frozen independent oracle is reproducible from its recorded Git base."""

import subprocess
import sys

import pytest

from scripts import freeze_v2_ic_expectations as freeze


def test_generator_reproduces_frozen_v2_expectations(tmp_path):
    available = subprocess.run(
        ["git", "cat-file", "-e", f"{freeze.BASE}^{{commit}}"], cwd=freeze.ROOT,
        capture_output=True, check=False,
    )
    if available.returncode:
        pytest.skip(f"Frozen V2 source commit {freeze.BASE} is unavailable (shallow clone)")
    output = tmp_path / "frozen.json"
    subprocess.run(
        [sys.executable, "-B", str(freeze.ROOT / "scripts/freeze_v2_ic_expectations.py"),
         "--output", str(output)], cwd=freeze.ROOT, check=True,
    )
    assert output.read_bytes() == freeze.OUTPUT.read_bytes()
