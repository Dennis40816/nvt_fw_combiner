# Copyright (c) 2026. All rights reserved.
"""Negative controls for every migrated disclosure declaration."""

import copy
from pathlib import Path

import pytest

from scripts import check_ic_files as checker
from scripts import ic_files_disclosure as disclosure

ROOT = Path(__file__).resolve().parents[2]
BASE = ROOT / "profiles/ic-files"


@pytest.fixture(scope="module")
def documents():
    return {p.relative_to(BASE).as_posix(): checker.load_yaml(p)
            for folder in ("ic", "catalog") for p in sorted((BASE / folder).glob("*.yaml"))}


def test_complete_disclosure_declarations_match_migration_owners(documents):
    disclosure.validate(documents, ROOT)


@pytest.mark.parametrize("field,reason", [
    ("number-choice-profiles", "NumberChoiceDeclarations"),
    ("dp-perspective", "DpPerspectiveDeclaration"),
    ("profile-summaries", "ProfileSummaryDeclarations"),
])
def test_each_missing_disclosure_fact_is_rejected(documents, field, reason):
    changed = copy.deepcopy(documents)
    del changed["ic/nt51923.yaml"]["disclosure"][0][field]
    with pytest.raises(AssertionError, match=reason):
        disclosure.validate(changed, ROOT)


@pytest.mark.parametrize("field,value,reason", [
    ("number-choice-profiles", ["missing"], "NumberChoiceDeclarations"),
    ("dp-perspective", True, "DpPerspectiveDeclaration"),
    ("profile-summaries", [], "ProfileSummaryDeclarations"),
])
def test_each_wrong_disclosure_fact_is_rejected(documents, field, value, reason):
    changed = copy.deepcopy(documents)
    changed["ic/nt51923.yaml"]["disclosure"][0][field] = value
    with pytest.raises(AssertionError, match=reason):
        disclosure.validate(changed, ROOT)


@pytest.mark.parametrize("field", ["route-id", "selection-id", "profile-id", "workflow", "summary-kind"])
def test_each_wrong_summary_reference_is_rejected(documents, field):
    changed = copy.deepcopy(documents)
    changed["ic/nt51923.yaml"]["disclosure"][0]["profile-summaries"][0][field] = "missing"
    with pytest.raises(AssertionError, match="ProfileSummaryDeclarations"):
        disclosure.validate(changed, ROOT)


def test_missing_postbuild_envelope_is_rejected(documents):
    changed = copy.deepcopy(documents)
    del changed["ic/nt51950.yaml"]["disclosure-postbuild"]
    with pytest.raises(AssertionError, match="PostbuildEnvelope"):
        disclosure.validate(changed, ROOT)


@pytest.mark.parametrize("field", ["source-content-hash", "document-json"])
def test_wrong_postbuild_envelope_is_rejected(documents, field):
    changed = copy.deepcopy(documents)
    changed["ic/nt51950.yaml"]["disclosure-postbuild"][field] = "wrong"
    with pytest.raises(AssertionError, match="PostbuildEnvelope"):
        disclosure.validate(changed, ROOT)
