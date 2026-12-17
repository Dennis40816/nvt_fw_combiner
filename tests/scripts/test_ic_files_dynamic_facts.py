"""Reject drift in the P1 physical context declarations against their V2 owners."""

import copy
from pathlib import Path

import pytest

from scripts import check_ic_files as checker
from scripts import ic_files_dynamic_declarations as dynamic
from scripts.ic_files_disclosure import postbuild_catalog

ROOT = Path(__file__).resolve().parents[2]
BASE = ROOT / "profiles/ic-files"


@pytest.fixture(scope="module")
def documents():
    return {path: doc for path, doc in sorted(checker.load_documents(BASE).items())
            if path.startswith(("ic/", "catalog/"))}


def test_numeric_context_and_discriminator_views_match_v2(documents):
    dynamic.validate_documents(documents, ROOT, postbuild_catalog(documents))


@pytest.mark.parametrize("ic", ["nt51917", "nt51923", "nt51925", "nt51926", "nt51927",
                              "nt51928", "nt51929", "nt51950", "nt51951"])
@pytest.mark.parametrize("fault", ["missing", "kind", "minimum", "maximum", "boolean"])
def test_numeric_topology_drift_is_rejected(documents, ic, fault):
    changed = copy.deepcopy(documents)
    document = changed["ic/" + ic + ".yaml"]
    if fault == "missing":
        document.pop("topology", None)
    else:
        document["topology"] = {"kind": "numeric", "min-count": 1}
        document["topology"].update({
            "kind": {"kind": "cascade"}, "minimum": {"min-count": 2},
            "maximum": {"max-count": 99}, "boolean": {"min-count": True},
        }[fault])
    with pytest.raises(ValueError, match="Numeric topology differs"):
        dynamic.validate_documents(changed, ROOT, postbuild_catalog(changed))


@pytest.mark.parametrize("count", [None, "1", True, 0, 99])
def test_absent_untyped_or_out_of_source_count_is_rejected(documents, count):
    changed = copy.deepcopy(documents)
    row = next(row for doc in changed.values() for row in doc.get("routes", [])
               if row["workflow"] == "ctrlram-replace" and row["ic"] == "NT51927")
    facts = row["selections"][0]["facts"]
    if count is None:
        facts.pop("ic-count", None)
    else:
        facts["ic-count"] = count
    with pytest.raises(ValueError, match="ic-count"):
        dynamic.validate_documents(changed, ROOT, postbuild_catalog(changed))


@pytest.mark.parametrize("index", [0, 1])
@pytest.mark.parametrize("field", ["id", "map", "members", "metadata", "access", "evidence-refs",
                                   "source", "source.family", "source.version", "source.content-hash",
                                   "capacity", "association", "missing", "extra"])
def test_each_exact_discriminator_view_and_association_rejects_drift(documents, index, field):
    changed = copy.deepcopy(documents)
    document = changed["ic/nt51925.yaml"]
    view = document["read-views"][index]
    if field == "association":
        next(layout for layout in document["layouts"] if layout["id"] == view["map"])["read-view"] = "wrong"
    elif field == "missing":
        document["read-views"].pop(index)
    elif field == "extra":
        document["read-views"].append(copy.deepcopy(view))
    elif field.startswith("source."):
        view["source"][field.split(".")[1]] = "wrong"
    else:
        view[field] = [] if isinstance(view[field], list) else "wrong"
    with pytest.raises(ValueError, match="Discriminator"):
        dynamic.validate_documents(changed, ROOT, postbuild_catalog(changed))
