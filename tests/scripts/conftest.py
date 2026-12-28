"""Shared setup for the repository-script tests."""

from __future__ import annotations

import copy
import importlib.util
import os
from pathlib import Path

import pytest

# Several script tests create throwaway repositories and run git in them. Git exports
# GIT_DIR, GIT_INDEX_FILE and similar variables to hooks, and a test started from such a
# process would read and commit in the caller's repository instead. pytest imports this
# file before the test modules, so their import-time git calls are covered too.
for _name in [name for name in os.environ if name.upper().startswith("GIT_")]:
    del os.environ[_name]


REPOSITORY = Path(__file__).resolve().parents[2]
SCRIPT = REPOSITORY / "scripts/check_ic_files.py"
IC_FILES = REPOSITORY / "profiles/ic-files"


@pytest.fixture(scope="module")
def checker_module():
    with pytest.MonkeyPatch.context() as patch:
        patch.syspath_prepend(str(SCRIPT.parent))
        spec = importlib.util.spec_from_file_location("check_ic_files", SCRIPT)
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
    return module


@pytest.fixture
def checker(checker_module, monkeypatch):
    monkeypatch.syspath_prepend(str(SCRIPT.parent))
    return checker_module


@pytest.fixture(scope="module")
def _baseline_tree(checker_module):
    # Validate once per module and copy before any test changes the tree.
    return checker_module.Tree(IC_FILES)


@pytest.fixture
def tree(_baseline_tree):
    result = copy.deepcopy(_baseline_tree)
    assert not result.layout_cache
    return result
