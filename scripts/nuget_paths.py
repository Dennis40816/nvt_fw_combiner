"""Resolve the global package folder used by this repository's NuGet restore."""

from __future__ import annotations

import os
from pathlib import Path


def resolve_nuget_packages_root(repository_root: Path) -> Path:
    """Honor NuGet's absolute environment override before the pinned default.

    An empty override is unset to NuGet. Keep the lexical path so consumers
    can reject links rather than losing them through eager resolution.
    Restore may not have created the directory yet.
    """
    configured = os.environ.get("NUGET_PACKAGES")
    if not configured:
        return repository_root / ".packages"
    root = Path(configured)
    if not root.is_absolute():
        raise ValueError("NUGET_PACKAGES must name an absolute directory.")
    return Path(os.path.abspath(root))
