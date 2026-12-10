# Copyright (c) 2026 Dennis Liu. All rights reserved.
"""Retired AB declarations remain inspectable without any selectable registration."""

from __future__ import annotations

import importlib
import json
import sys

import pytest

from test_ic_files_integrity import route_baseline as route_baseline
from test_ic_files_integrity import route_checker as route_checker


def test_catalog_and_compatibility_bindings_cannot_select_desay(route_baseline):
    published = [
        selection
        for path, document in route_baseline.documents.items()
        if path.startswith("catalog/")
        for route in document["routes"]
        for selection in route["selections"]
    ]
    assert not any("desay" in selection["binding"] for selection in published)
    assert not any(
        value == "desay"
        for selection in published
        for value in selection["facts"].values()
    )
    for retained in route_baseline.routes["retainedDefinitions"]:
        bindings = route_baseline.documents[retained["file"]]["rules"]
        assert not any(binding["id"] == retained["binding"] for binding in bindings)


def test_field_definitions_keep_recognition_but_have_no_desay_variant(route_baseline):
    field = route_baseline.documents[
        "definitions/field-nt51950-partial-family-ab-event-buffer.yaml"
    ]
    (policy,) = field["format-policy"]
    assert any(item["id"] == "desay" for item in policy["formats"])
    assert not any(item["format"] == "desay" for item in policy["variants"])
    assert {item["member"] for item in policy["variants"]} == {"NT51950", "NT51951"}


def test_source_profiles_remain_on_disk_outside_bundle_registration(route_checker):
    bundle = route_checker.ROOT / "profiles/built-in/nt51950-ab-merge"
    manifest = json.loads((bundle / "profile-bundle.json").read_bytes())
    entries = {entry["path"] for entry in manifest["entries"]}
    for profile in route_checker.profile_checks.CANDIDATE_PROFILE_IDS:
        path = "profiles/" + profile + ".json"
        assert (bundle / path).is_file()
        assert path not in entries


@pytest.mark.parametrize("missing_second", [False, True])
def test_compilation_pins_use_complete_compiler_diagnostics_atomically(
    tmp_path, monkeypatch, route_checker, missing_second
):
    monkeypatch.syspath_prepend(str(route_checker.ROOT / "scripts"))
    generator = importlib.import_module("retire_ab_format_routes")
    monkeypatch.setattr(generator, "ROOT", tmp_path)
    tests = tmp_path / "tests/NvtFwCombiner.Bootstrap.Tests"
    tests.mkdir(parents=True)
    original = '"' + "0" * 64 + '",\n    composition.CompilationFingerprint);\n'
    paths = [
        tests / f"Nt{ic}AbMergeCandidateProfileTests.cs" for ic in ("51950", "51951")
    ]
    for path in paths:
        path.write_text(original, encoding="utf-8", newline="\n")
    rows = [
        f"  Failed Test.Nt{ic}AbMergeCandidateProfileTests.CandidateProfileDeclaresBanks [1 ms]\n"
        f"  Error Message:\n   {pin * 64}\n  Stack Trace:\n"
        for ic, pin in (("51950", "a"), ("51951", "b"))
    ]
    log = tmp_path / "compiler.txt"
    log.write_text("".join(rows[:1] if missing_second else rows), encoding="utf-8")
    if missing_second:
        with pytest.raises(
            ValueError, match="Expected one compiler fingerprint diagnostic"
        ):
            generator.update_compilation_pins(log)
        assert [path.read_text(encoding="utf-8") for path in paths] == [
            original,
            original,
        ]
    else:
        generator.update_compilation_pins(log)
        assert [path.read_text(encoding="utf-8") for path in paths] == [
            original.replace("0" * 64, pin * 64) for pin in ("a", "b")
        ]
        generator.update_compilation_pins(log)
        assert [path.read_text(encoding="utf-8") for path in paths] == [
            original.replace("0" * 64, pin * 64) for pin in ("a", "b")
        ]


def _generator(monkeypatch, route_checker):
    monkeypatch.syspath_prepend(str(route_checker.ROOT / "scripts"))
    return importlib.import_module("retire_ab_format_routes")


def test_plan_edits_require_declared_counts_and_write_nothing(
    tmp_path, monkeypatch, route_checker
):
    generator = _generator(monkeypatch, route_checker)
    first = tmp_path / "first.txt"
    second = tmp_path / "second.txt"
    first.write_text("alpha beta\n", encoding="utf-8", newline="\n")
    second.write_text("beta beta\n", encoding="utf-8", newline="\n")
    plan = generator.Plan()
    plan.replace(first, "alpha", "gamma")
    with pytest.raises(generator.RetirementError, match="expected 1, found 2"):
        plan.replace(second, "beta", "delta")
    with pytest.raises(generator.RetirementError, match="expected 1, found 0"):
        plan.delete_lines(first, ("missing\n",))
    assert set(plan.changes()) == {first}
    assert first.read_text(encoding="utf-8") == "alpha beta\n"
    assert second.read_text(encoding="utf-8") == "beta beta\n"


def test_binding_lines_match_whole_identities_only(tmp_path, monkeypatch, route_checker):
    generator = _generator(monkeypatch, route_checker)
    binding = generator.RETIRED_BINDINGS[0]
    path = tmp_path / "inventory.txt"
    kept = f"c-1|{binding}-extra|x\n# desay is only mentioned here\n"
    path.write_text(f"c-0|{binding}|x\n" + kept, encoding="utf-8", newline="\n")
    plan = generator.Plan()
    with pytest.raises(generator.RetirementError, match="expected 2, found 1"):
        plan.delete_binding_lines(path, 2)
    plan.delete_binding_lines(path, 1)
    assert plan.changes()[path][1] == kept.encode("utf-8")
    assert path.read_text(encoding="utf-8") == f"c-0|{binding}|x\n" + kept


def test_later_failure_leaves_every_planned_file_unwritten(
    tmp_path, monkeypatch, route_checker
):
    generator = _generator(monkeypatch, route_checker)
    planned = tmp_path / "family.json"
    planned.write_text("before\n", encoding="utf-8", newline="\n")

    def plan_bundle(plan):
        plan.replace(planned, "before", "after")
        return {}, "old", "new"

    def plan_ic_files(*_):
        raise generator.RetirementError("route selections removed: expected 3, found 0")

    writes = []
    monkeypatch.setattr(generator, "plan_bundle", plan_bundle)
    monkeypatch.setattr(generator, "plan_ic_files", plan_ic_files)
    monkeypatch.setattr(generator, "replace_all", writes.append)
    monkeypatch.setattr(sys, "argv", ["retire_ab_format_routes.py"])
    with pytest.raises(generator.RetirementError, match="route selections removed"):
        generator.main()
    assert writes == []
    assert planned.read_text(encoding="utf-8") == "before\n"


def test_formatter_failure_restores_every_written_file(tmp_path, monkeypatch, route_checker):
    generator = _generator(monkeypatch, route_checker)
    planned = tmp_path / "family.json"
    planned.write_text("before\n", encoding="utf-8", newline="\n")
    plan = generator.Plan()
    plan.replace(planned, "before", "after")
    observed = []

    def format_tree(*_, **__):
        observed.append(planned.read_text(encoding="utf-8"))
        raise RuntimeError("formatter failed")

    monkeypatch.setattr(generator, "build_plan", lambda *_: plan)
    monkeypatch.setattr(generator, "format_tree", format_tree)
    monkeypatch.setattr(sys, "argv", ["retire_ab_format_routes.py"])
    with pytest.raises(RuntimeError, match="formatter failed"):
        generator.main()
    assert observed == ["after\n"]
    assert planned.read_text(encoding="utf-8") == "before\n"


def test_rerun_on_retired_tree_refuses_before_any_write(monkeypatch, route_checker):
    generator = _generator(monkeypatch, route_checker)
    family = generator.BUNDLE / "families/nt51950-ab-merge.json"
    before = family.read_bytes()
    writes = []
    monkeypatch.setattr(generator, "replace_all", writes.append)
    monkeypatch.setattr(
        generator, "format_tree", lambda *_, **__: pytest.fail("formatter must not run")
    )
    monkeypatch.setattr(sys, "argv", ["retire_ab_format_routes.py"])
    with pytest.raises(generator.RetirementError, match="exact line"):
        generator.main()
    assert writes == []
    assert family.read_bytes() == before
