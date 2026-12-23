"""Shared setup for the repository-script tests."""

from __future__ import annotations

import os

# Several script tests create throwaway repositories and run git in them. Git exports
# GIT_DIR, GIT_INDEX_FILE and similar variables to hooks, and a test started from such a
# process would read and commit in the caller's repository instead. pytest imports this
# file before the test modules, so their import-time git calls are covered too.
for _name in [name for name in os.environ if name.upper().startswith("GIT_")]:
    del os.environ[_name]
