"""Exercise the imported structure C validator through its public command."""

from __future__ import annotations

import importlib.util
import copy
import json
from pathlib import Path
import re
import shutil
import subprocess
import sys

import pytest


REPOSITORY = Path(__file__).resolve().parents[2]
SCRIPT = REPOSITORY / "scripts/check_ic_files.py"
IC_FILES = REPOSITORY / "profiles/ic-files"


@pytest.fixture
def checker(monkeypatch):
    monkeypatch.syspath_prepend(str(SCRIPT.parent))
    spec = importlib.util.spec_from_file_location("check_ic_files", SCRIPT)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def test_standard_merge_requires_an_explicit_integrity_treatment(checker) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout("ic/nt51951.yaml", "nt51951-standard-merge-256k")
    layout["integrity"] = [x for x in layout["integrity"] if x["id"] != "header-crc"]
    with pytest.raises(ValueError, match="Standard Merge requires an integrity treatment"):
        tree.validate_links()


def test_integrity_write_must_fit_its_declared_workspace(checker) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout("ic/nt51950.yaml", "nt51950-ab-merge-512k-ab-merge-banks")
    run = next(x["run"] for x in layout["integrity"] if x["id"] == "nt51950-ab-combiner")
    region = tree.invocations[run]["may-write"][0]["region"]
    next(x for x in layout["regions"] if x["id"] == region)["end"] = "0x80001"
    with pytest.raises(ValueError, match="Integrity write outside address space ab-combiner-work"):
        tree.validate_links()


def test_fallback_refuses_unsupported_keywords_even_in_unused_branches(checker) -> None:
    schema = {"oneOf": [{"const": 1}, {"type": "object", "maxProperties": 2}]}
    with pytest.raises(ValueError, match="Unsupported schema keyword maxProperties"):
        checker.fallback_schema_check(1, schema)


@pytest.mark.parametrize("document", ["abc", {"first": "value"}])
def test_fallback_enforces_contract_string_bounds_and_dependencies(checker, document) -> None:
    schema = {"oneOf": [
        {"type": "string", "maxLength": 2},
        {"type": "object", "dependentRequired": {"first": ["second"]}},
    ]}
    with pytest.raises(ValueError, match="structural schema check failed"):
        checker.fallback_schema_check(document, schema)


@pytest.mark.parametrize("fault, message", [
    ("previous", "duplicate previous-id"),
    ("current", "duplicate current-id"),
    ("dangling", "alias target is not a declared identity"),
    ("collision", "alias collides with a declared identity of the same kind"),
])
def test_ic_alias_table_refuses_ambiguous_or_dangling_ids(checker, fault, message) -> None:
    documents = copy.deepcopy(checker.Tree(IC_FILES).documents)
    aliases = documents["ic/nt51926.yaml"]["aliases"]
    alias = aliases[-1]
    if fault == "previous":
        aliases.append({**alias, "current-id": "normal-ctrlram-output"})
    elif fault == "current":
        aliases.append({**alias, "previous-id": "changed-previous"})
    elif fault == "dangling":
        alias["current-id"] = "missing-view"
    else:
        contract = next(c for c in documents["rules/ctrlram-replace.nt51926.yaml"]["contracts"]
                        if any(v["id"] == alias["current-id"] for v in c.get("views", [])))
        contract["views"].append({"id": alias["previous-id"]})
    with pytest.raises(ValueError, match=message):
        checker.validate_identity_aliases(documents)


@pytest.mark.parametrize("fallback", [False, True])
def test_contract_schema_refuses_old_key_spelling_and_decimal_length(checker, fallback) -> None:
    schema = checker.read(IC_FILES / "schema/rule.schema.json")
    document = checker.load_yaml(IC_FILES / "rules/general-merge.yaml")
    slot = document["contracts"][0]["inputs"][0]
    slot["acceptedExtensions"] = slot.pop("accepted-extensions")
    if fallback:
        with pytest.raises(ValueError, match="structural schema check failed"):
            checker.fallback_schema_check(document, schema)
    else:
        from jsonschema import Draft202012Validator
        assert list(Draft202012Validator(schema).iter_errors(document))
    slot["accepted-extensions"] = slot.pop("acceptedExtensions")
    slot["acceptance"]["length-rule"]["minimum-bytes"] = 1
    if fallback:
        with pytest.raises(ValueError, match="structural schema check failed"):
            checker.fallback_schema_check(document, schema)
    else:
        assert list(Draft202012Validator(schema).iter_errors(document))


def test_general_merge_rejects_runs_absent_from_linked_profile(checker) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout("ic/nt51950.yaml", "logical-output")
    layout["integrity"].append({"id": "unexpected", "run": next(iter(tree.invocations))})
    with pytest.raises(ValueError, match="Integrity run absent from built-in processor stages"):
        checker.general_merge_checks(tree)


def test_standard_merge_refuses_none_even_with_an_unknown_record(checker) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout("ic/nt51951.yaml", "nt51951-standard-merge-256k")
    layout["integrity"].append({"id": "unsupported-integrity", "kind": "none"})
    with pytest.raises(ValueError, match="Standard Merge none lacks built-in evidence"):
        tree.validate_links()


@pytest.mark.parametrize("fault", ["extra", "missing", "invocation", "kind"])
def test_all_same_id_bindings_require_the_exact_builtin_stage_set(checker, fault) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout("ic/nt51950.yaml", "nt51950-ab-merge-512k-ab-merge-banks")
    item = next(x for x in layout["integrity"] if x["id"] == "nt51950-ab-combiner")
    if fault == "extra":
        layout["integrity"].append({"id": "unexpected", "run": item["run"]})
    elif fault == "missing":
        layout["integrity"].remove(item)
    else:
        tree.invocations[item["run"]][fault] = "unsupported"
    with pytest.raises(ValueError, match="Integrity runs differ from built-in processor stages"):
        checker.processor_stage_checks(tree)


def test_logical_output_has_unknown_header_crc_for_every_ic_file(checker) -> None:
    tree = checker.Tree(IC_FILES)
    reasons = set()
    for file in tree.ics.values():
        layout = tree.layout(file, "logical-output")
        item = next(x for x in layout["integrity"] if x["id"] == "header-crc")
        assert item["kind"] == "unknown"
        assert item["write-locations"] == []
        reasons.add(item["reason"])
    assert len(reasons) == 1


@pytest.mark.parametrize("chip", ["nt51919", "nt51929", "nt51932", "nt51950", "nt51951"])
def test_delivered_cascade_nf_blocks_match_the_builtin_catalog(checker, chip) -> None:
    tree = checker.Tree(IC_FILES)
    catalog = json.loads(
        (REPOSITORY / "profiles/built-in/ctrlram-postbuild-v2/catalog.json").read_text(encoding="utf-8")
    )
    profile = next(x for x in catalog["profiles"] if x["icId"].lower() == chip)
    command = next(x for x in profile["cascadeCommands"] if x["commandId"].endswith("-merge-crc"))
    expected = next(x for x in command["blocks"] if x["blockId"] == "nf")
    file = "ic/nt51929.yaml" if chip in {"nt51919", "nt51929", "nt51932"} else "ic/" + chip + ".yaml"
    checked = set()
    for raw in tree.documents[file]["layouts"]:
        layout = tree.layout(file, raw["id"])
        regions = {x["id"]: x for x in layout["regions"]}
        for item in layout["integrity"]:
            if "run" not in item:
                continue
            run = tree.invocations[item["run"]]
            for actual_command in run.get("commands", []):
                if actual_command["id"] != command["commandId"]:
                    continue
                block = next(x for x in actual_command["blocks"] if x["id"] == "nf")
                source = regions[block["from"]["region"]]
                target = regions[block["to"]["region"]]
                assert block["from"]["space"] == expected["stagedArtifactId"]
                assert int(source["start"], 16) == expected["sourceOffset"]
                assert int(source["end"], 16) - int(source["start"], 16) == expected["targetLength"]
                assert block["to"]["space"] == "output-image"
                assert (int(target["start"], 16), int(target["end"], 16)) == (
                    expected["targetStart"], expected["targetStart"] + expected["targetLength"]
                )
                checked.add(item["run"])
    assert len(checked) == (7 if chip in {"nt51919", "nt51929", "nt51932"} else 1)


def test_every_cascade_command_matches_catalog_nf_and_block_order(checker) -> None:
    tree = checker.Tree(IC_FILES)
    commands, instances, nf_blocks, layouts = checker.cascade_command_checks(tree)
    assert commands == 58
    assert instances == 94
    assert nf_blocks == 43
    assert layouts == 41


@pytest.mark.parametrize("fault", ["missing-command", "other-ic", "mode", "crc"])
def test_each_invocation_requires_its_complete_catalog_commands(checker, fault) -> None:
    tree = checker.Tree(IC_FILES)
    run = next(r for r in tree.invocations.values() if r.get("commands", [{}])[0].get("id") == "nt51929-cascade-merge-crc")
    if fault == "missing-command":
        run["commands"].pop()
    elif fault == "other-ic":
        run["commands"][0]["id"] = "nt51919-cascade-merge-crc"
    else:
        run["commands"][0][fault] = "wrong"
    with pytest.raises(ValueError, match="Catalog invocation (command list|mode/CRC) differs"):
        checker.cascade_command_checks(tree)


@pytest.mark.parametrize("block", ["normal", "vn", "header-copy", "diff-write-0"])
@pytest.mark.parametrize("side", ["from", "to"])
@pytest.mark.parametrize("endpoint", ["start", "end"])
def test_catalog_checks_every_block_endpoint(checker, block, side, endpoint) -> None:
    tree = checker.Tree(IC_FILES)
    run = next(r for r in tree.invocations.values() if r.get("commands", [{}])[0].get("id") == "nt51929-cascade-merge-crc")
    item = next(b for b in run["commands"][0]["blocks"] if b["id"] == block)
    layout = tree.layout("ic/nt51929.yaml", "nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51929-ic-count2")
    region = next(r for r in layout["regions"] if r["id"] == item[side]["region"])
    region[endpoint] = hex(int(region[endpoint], 16) + 1)
    with pytest.raises(ValueError, match="Catalog block geometry differs"):
        checker.cascade_command_checks(tree)


@pytest.mark.parametrize("side", ["from", "to"])
@pytest.mark.parametrize("member", ["offset", "length"])
def test_nf_references_cannot_hide_slices(checker, side, member) -> None:
    tree = checker.Tree(IC_FILES)
    run = next(r for r in tree.invocations.values() if r.get("commands", [{}])[0].get("id") == "nt51929-cascade-merge-crc")
    next(b for b in run["commands"][0]["blocks"] if b["id"] == "nf")[side][member] = "0x1"
    with pytest.raises(ValueError, match="Catalog block reference must name a complete region"):
        checker.cascade_command_checks(tree)


@pytest.mark.parametrize("fault", ["missing-size", "extra-size"])
@pytest.mark.parametrize("file", sorted(p.name for p in (IC_FILES / "ic").glob("*.yaml")))
def test_every_ic_capacity_list_matches_fixed_layouts(checker, file, fault) -> None:
    tree = checker.Tree(IC_FILES)
    document = tree.documents["ic/" + file]
    if fault == "missing-size":
        document["sizes"].pop()
    else:
        document["sizes"].append("0x12345")
    with pytest.raises(ValueError, match="IC sizes differ from fixed layout sizes"):
        checker.declaration_usage_checks(tree)


@pytest.mark.parametrize("fault", ["input", "same-name-input", "extent", "private-slice", "unselected-fact-set"])
def test_unused_declarations_fail_closed(checker, fault) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout("ic/nt51951.yaml", "nt51951-ctrlram-fw200-single-tp-work")
    if fault == "unselected-fact-set":
        tree.parts["parts/nt51951.facts.yaml"]["fact-sets"].append({"id": "unused", "regions": []})
    else:
        group = {"input": "inputs", "same-name-input": "inputs", "extent": "extents", "private-slice": "regions"}[fault]
        name = "dp-input" if fault == "same-name-input" else "slice-unused" if fault == "private-slice" else "unused"
        layout.setdefault(group, []).append({"id": name})
    with pytest.raises(ValueError, match="Unused (input|extent|private slice|fact set)"):
        checker.declaration_usage_checks(tree)


@pytest.mark.parametrize("fault", ["b-offset", "missing-write", "changed-write", "read"])
def test_ab_catalog_and_stage_ranges_are_exact(checker, fault) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout("ic/nt51950.yaml", "nt51950-ab-merge-512k-ab-merge-banks")
    run = tree.invocations[next(x["run"] for x in layout["integrity"] if x["id"] == "nt51950-ab-combiner")]
    if fault == "b-offset":
        run["commands"][0]["b-offset"] = "0x80000"
        check, message = checker.cascade_command_checks, "AB invocation differs from catalog"
    else:
        if fault == "missing-write":
            run["may-write"].pop()
        else:
            reference = run["may-read" if fault == "read" else "may-write"][0]
            next(r for r in layout["regions"] if r["id"] == reference["region"])["end"] = "0x1"
        check, message = checker.processor_stage_checks, "Processor (may-read|may-write) ranges differ"
    with pytest.raises(ValueError, match=message):
        check(tree)


@pytest.mark.parametrize("fault", ["start", "length"])
def test_placed_write_matches_catalog_policy(checker, fault) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout("ic/nt51929.yaml", "nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51929-ic-count2")
    run = tree.invocations[next(x["run"] for x in layout["integrity"] if x["id"] == "nt51929-fw1x-cascade-combiner")]
    if fault == "length":
        run["placed-write"]["length"] = "0x1"
    else:
        reference = run["placed-write"]["expected-start"][0]["at"]
        next(r for r in layout["regions"] if r["id"] == reference["region"])["start"] = "0x1"
    with pytest.raises(ValueError, match="Placed-write differs from catalog policy"):
        checker.cascade_command_checks(tree)


def test_exact_capacity_input_list_matches_builtin_profile(checker) -> None:
    tree = checker.Tree(IC_FILES)
    layout = tree.layout("ic/nt51950.yaml", "nt51950-ctrlram-fw200-single-tp-work")
    next(x for x in layout["inputs"] if x["id"] == "reference-base")["sizes"].append("0x100000")
    with pytest.raises(ValueError, match="Input sizes differ from built-in exact capacity"):
        checker.processor_stage_checks(tree)


def test_ab_reference_is_pinned_to_csharp_catalog_source(checker) -> None:
    reference = checker.read(checker.AB_INVOCATIONS_PATH)
    source = (REPOSITORY / reference["provenance"]).read_text(encoding="utf-8")
    declarations = re.findall(r'ExternalCombinerInvocationProfile\s+\w+\s*\{ get; \}\s*= new\((.*?)\]\);', source, re.S)
    actual = {}
    for declaration in declarations:
        strings = re.findall(r'"([^"\n]+)"', declaration)
        actual[strings[0]] = {"family": strings[1], "mode": strings[2], "crc": strings[3], "artifact-order": ["a-bank", "b-bank"], "b-offset": strings[-1]}
        assert strings[4:7] == ["{staging.artifact.a-bank}", "{staging.artifact.b-bank}", "{staging.outputBin}"]
    assert actual == reference["invocations"]


@pytest.mark.parametrize("fault", ["name", "reversed", "missing", "require-removed", "require-false", "addend", "duplicate", "bank-start"])
def test_relocation_addend_matches_bank_instances(checker, fault) -> None:
    tree = checker.Tree(IC_FILES)
    plan = next(p for p in tree.rules["ab-merge.nt51950"]["plans"] if p["id"] == "ab-merge-for-nt51950-ab-merge-512k-ab-merge-banks")
    step = next(s for phase in ["pre", "steps", "post"] for s in plan[phase] if s["kind"] == "transform")
    source = step["addend-source"]
    layout = next(x for x in tree.documents["ic/nt51950.yaml"]["layouts"] if x["id"] == "nt51950-ab-merge-512k-ab-merge-banks")
    match fault:
        case "name":
            source["target-region-instance"] = "absent-placement"
        case "reversed":
            source["source-region-instance"], source["target-region-instance"] = source["target-region-instance"], source["source-region-instance"]
        case "missing":
            del step["addend-source"]
        case "require-removed":
            del plan["require-addend-source"]
        case "require-false":
            plan["require-addend-source"] = False
        case "addend":
            step["addend"] += 1
        case "duplicate":
            layout["banks"][1]["region-instance"] = layout["banks"][0]["region-instance"]
        case _:
            layout["banks"][1]["start"] = "0x41000"
    with pytest.raises(ValueError, match="(addend|Addend|Duplicate bank region instance)"):
        tree.validate_links()


@pytest.mark.parametrize("fault", ["swapped", "removed", "typo"])
def test_bank_region_instances_match_the_builtin_map(checker, fault) -> None:
    tree = checker.Tree(IC_FILES)
    banks = next(x for x in tree.documents["ic/nt51950.yaml"]["layouts"] if x["id"] == "nt51950-ab-merge-512k-ab-merge-banks")["banks"]
    if fault == "swapped":
        banks[0]["region-instance"], banks[1]["region-instance"] = banks[1]["region-instance"], banks[0]["region-instance"]
    elif fault == "removed":
        del banks[1]["region-instance"]
    else:
        banks[1]["region-instance"] = "absent-placement"
    with pytest.raises(ValueError, match="(Dangling addend region instance|Addend differs|Bank region instance differs)"):
        tree.validate_links()
    if fault != "removed":
        with pytest.raises(ValueError, match="Bank region instance differs from built-in map"):
            checker.processor_stage_checks(tree)


@pytest.mark.parametrize("fault", ["full-flash", "ctrlram", "empty", "duplicate", "range", "naming"])
def test_general_replace_candidate_matches_builtin_access(checker, fault) -> None:
    tree = checker.Tree(IC_FILES)
    rule = tree.rules["general-replace"]
    mapping = next(p for p in rule["plans"] if p["id"] == "general-replace-nt51926-dp-single-candidate")["user-mappings"][0]
    region = "general-replace-full-flash-dp-code"
    match fault:
        case "full-flash":
            mapping["allowed-regions"] = ["flash-image", region]
        case "ctrlram":
            mapping["allowed-regions"] = [region, "normal-ctrlram"]
        case "empty":
            mapping["allowed-regions"] = []
        case "duplicate":
            mapping["allowed-regions"] = [region, region]
        case "range":
            facts = tree.documents["parts/nt51926.facts.yaml"]
            next(r for s in facts["fact-sets"] for r in s.get("regions", []) if r["id"] == region)["start"] = "0x3D000"
        case _:
            next(n for n in rule["naming"] if n["id"] == "nt51926-general-replace-dp-single-candidate")["template"] = "other.bin"
    with pytest.raises(ValueError, match="General Replace .* differs? from built-in"):
        checker.processor_stage_checks(tree)


def test_builtin_staged_sources_have_no_ic_file_declaration(checker, monkeypatch) -> None:
    documents = copy.deepcopy(checker.builtin_documents())
    profile = next(p for p in documents if isinstance(p, dict) and p.get("profileId") == "nt51926-ctrlram-replace-fw141-runtime-cascade")
    profile["processorStages"][0]["stagedSourceBindings"] = [{"sourceViewId": "a", "targetViewId": "b"}]
    monkeypatch.setattr(checker, "builtin_documents", lambda: documents)
    with pytest.raises(ValueError, match="Built-in staged sources have no IC file declaration"):
        checker.processor_stage_checks(checker.Tree(IC_FILES))


@pytest.mark.parametrize("fault", ["binding", "naming"])
def test_bindings_use_registered_profiles_only(checker, fault) -> None:
    tree = checker.Tree(IC_FILES)
    binding = next(b for b in tree.documents["ic/nt51926.yaml"]["rules"] if b["id"].startswith("nt51926-ctrlram-replace-fw141-runtime-cascade@"))
    if fault == "binding":
        binding["id"] = "nt51926-ctrlram-replace-fw141-cascade@nt51926-ctrlram-fw141-tp-work-240k"
    else:
        binding["plan-bindings"][0]["naming-ref"] = "nt51926-ctrlram-replace-fw141-cascade"
    with pytest.raises(ValueError, match="unregistered built-in profile"):
        checker.registered_profile_checks(tree)


@pytest.mark.parametrize("change", ["registered", "unused", "unregistered-profile"])
def test_candidate_profile_list_stays_exact(checker, monkeypatch, change) -> None:
    tree = checker.Tree(IC_FILES)
    registered = checker.registered_profile_ids()
    if change == "registered":
        monkeypatch.setattr(checker, "registered_profile_ids", lambda: registered | {"nt51950-ab-merge-desay"})
    elif change == "unused":
        rules = tree.documents["ic/nt51951.yaml"]["rules"]
        rules[:] = [b for b in rules if not b["id"].startswith("nt51951-ab-merge-desay@")]
    else:
        monkeypatch.setattr(checker, "registered_profile_ids", lambda: registered - {"nt51950-ab-merge"})
    with pytest.raises(ValueError, match="unregistered built-in profile" if change == "unregistered-profile" else "Candidate profile list is stale"):
        checker.registered_profile_checks(tree)


@pytest.mark.parametrize("field", ["may-read", "may-write"])
@pytest.mark.parametrize("fault", ["missing", "range"])
def test_every_reused_builtin_stage_rejects_range_drift(checker, field, fault) -> None:
    baseline = checker.Tree(IC_FILES)
    stage_ids = {s["processorStageId"] for p in checker.builtin_documents() if isinstance(p, dict) and "profileId" in p for s in p["processorStages"]}
    checked = set()
    for file, document in baseline.documents.items():
        if not file.startswith("ic/"):
            continue
        for raw in document["layouts"]:
            layout = baseline.layout(file, raw["id"])
            for item in layout["integrity"]:
                if item["id"] not in stage_ids or item.get("run") in checked or "run" not in item:
                    continue
                checked.add(item["run"])
                tree = copy.deepcopy(baseline)
                run = tree.invocations[item["run"]]
                if fault == "missing":
                    run[field].pop()
                else:
                    run[field][0]["offset"] = "0x1"
                with pytest.raises(ValueError, match="Processor (may-read|may-write|reused stage) ranges differ"):
                    checker.processor_stage_checks(tree)
    assert len(checked) == 51


@pytest.mark.parametrize("block", ["normal", "vn", "nf", "diff-write-0", "header-copy"])
def test_every_block_space_matches_its_region(checker, block) -> None:
    tree = checker.Tree(IC_FILES)
    run = next(r for r in tree.invocations.values() if r.get("commands", [{}])[0].get("id") == "nt51929-cascade-merge-crc")
    next(b for b in run["commands"][0]["blocks"] if b["id"] == block)["to"]["space"] = "flash"
    with pytest.raises(ValueError, match="(Block/reference space differs|Cascade NF geometry differs)"):
        checker.cascade_command_checks(tree)


@pytest.mark.parametrize("fault", ["missing", "extra", "order", "source", "length", "target"])
def test_cascade_catalog_rejects_nf_drift(checker, fault) -> None:
    tree = checker.Tree(IC_FILES)
    command = next(
        command for run in tree.invocations.values() for command in run.get("commands", [])
        if command["id"] == "nt51929-cascade-merge-crc"
    )
    nf = next(block for block in command["blocks"] if block["id"] == "nf")
    message = "Cascade NF blocks differ from catalog"
    if fault == "missing":
        command["blocks"].remove(nf)
    elif fault == "extra":
        command["blocks"].append({**nf, "id": "extra-nf"})
    elif fault == "order":
        command["blocks"].remove(nf)
        command["blocks"].insert(0, nf)
        message = "Cascade block order differs from catalog"
    else:
        layout = tree.layout("ic/nt51929.yaml", "nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51929-ic-count2")
        region_id = nf["to" if fault == "target" else "from"]["region"]
        region = next(region for region in layout["regions"] if region["id"] == region_id)
        region["end" if fault == "length" else "start"] = "0x1"
        message = "Cascade NF geometry differs from catalog"
    with pytest.raises(ValueError, match=message):
        checker.cascade_command_checks(tree)


@pytest.mark.parametrize("error", [KeyError("unrelated"), ValueError("unrelated")])
def test_negative_controls_do_not_accept_unrelated_failures(checker, monkeypatch, error) -> None:
    tree = checker.Tree(IC_FILES)

    def fail(_):
        raise error

    monkeypatch.setattr(checker.Tree, "validate_links", fail)
    with pytest.raises((KeyError, ValueError), match="unrelated"):
        checker.rejection_cases(tree)


def test_converted_layouts_keep_only_authorized_integrity_records(checker) -> None:
    tree = checker.Tree(IC_FILES)
    for file in ["ic/nt51950.yaml", "ic/nt51926.yaml"]:
        for item in tree.documents[file]["layouts"]:
            layout = tree.layout(file, item["id"])
            records = {x["id"]: x for x in layout["integrity"]}
            if file.endswith("nt51950.yaml"):
                assert "ab-header-crc" not in records
                assert records["header-crc"]["kind"] == "unknown"
                if "-ab-" in item["id"]:
                    assert "nt51950-ab-combiner" in records
            else:
                assert not any(name.startswith("nt51926-ctrlram-replace-") for name in records)


def snapshot(root: Path) -> dict[str, tuple[bytes, int]]:
    return {
        path.relative_to(root).as_posix(): (path.read_bytes(), path.stat().st_mtime_ns)
        for path in root.rglob("*")
        if path.is_file()
    }


def run_checker(root: Path, *arguments: str) -> subprocess.CompletedProcess[str]:
    return subprocess.run(
        [sys.executable, "-B", str(SCRIPT), "--root", str(root), *arguments],
        capture_output=True,
        text=True,
        encoding="utf-8",
        check=False,
    )


@pytest.mark.parametrize("arguments", [(), ("--force-fallback",)])
def test_repository_ic_files_pass_both_engines_without_writes(
    arguments: tuple[str, ...],
) -> None:
    before = snapshot(IC_FILES)
    result = run_checker(IC_FILES, *arguments)
    assert result.returncode == 0, result.stdout + result.stderr
    assert "60 documents / 5 document types" in result.stdout
    assert "172 rule/layout pairs" in result.stdout
    assert "94 canonical routeId values once; 38 exact expected IDs" in result.stdout
    assert "PASS built-in processor stages: 84 bindings; 102 rule/layout pairs" in result.stdout
    assert "NOT COMPARED (no same-id built-in profile): 48 bindings" in result.stdout
    assert result.stdout.count("  NOT COMPARED:") == 48
    assert "PASS negative controls:" in result.stdout
    engine = (
        "jsonschema Draft 2020-12"
        if not arguments and importlib.util.find_spec("jsonschema") is not None
        else "fallback schema evaluator"
    )
    assert "Engine: " + engine in result.stdout
    assert snapshot(IC_FILES) == before


@pytest.mark.parametrize("arguments", [(), ("--force-fallback",)])
@pytest.mark.parametrize("fault", ["schema", "nested-schema", "reference"])
def test_invalid_imported_file_fails_without_writes(
    tmp_path: Path, arguments: tuple[str, ...], fault: str
) -> None:
    root = Path(shutil.copytree(IC_FILES, tmp_path / "ic-files"))
    if fault == "schema":
        path = root / "definitions/dpcmi.yaml"
        path.write_bytes(path.read_bytes() + b"unexpected: true\n")
        reason = "schema rejected"
    elif fault == "nested-schema":
        path = root / "definitions/nested/invalid.yml"
        path.parent.mkdir()
        path.write_text(
            'schema-version: 1\ndefinition: "extra"\nkind: 7\n', encoding="utf-8"
        )
        reason = "schema rejected"
    else:
        path = root / "ic/nt51917.yaml"
        body = path.read_text(encoding="utf-8")
        assert 'file: "parts/nt51917.facts.yaml"' in body
        path.write_text(
            body.replace('file: "parts/nt51917.facts.yaml"', 'file: "../missing.yaml"'),
            encoding="utf-8",
        )
        reason = "Dangling or escaping include"
    before = snapshot(root)
    result = run_checker(root, *arguments)
    assert result.returncode == 1, result.stdout + result.stderr
    assert reason in result.stderr
    assert snapshot(root) == before


def test_checker_and_formatter_work_in_an_isolated_clone_without_site_packages(
    tmp_path: Path,
) -> None:
    clone = tmp_path / "clone"
    for name in (
        "check_ic_files.py",
        "ic_files.py",
        "ic_files_refs.json",
        "ic_files_structure_refs.json",
        "ic_files_routes.json",
        "ic_files_ab_invocations.json",
    ):
        destination = clone / "scripts" / name
        destination.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(REPOSITORY / "scripts" / name, destination)
    shutil.copytree(IC_FILES, clone / "profiles/ic-files")
    refs = json.loads(
        (clone / "scripts/ic_files_structure_refs.json").read_text(encoding="utf-8")
    )
    for relative in (
        "docs/contracts/canonical-capability-policy-v1.json",
        "docs/references/g0-output-baseline/recipes.json",
        "profiles/built-in/ctrlram-postbuild-v2/catalog.json",
        *refs["generalMergeProfiles"].values(),
        *(path.relative_to(REPOSITORY).as_posix()
          for path in (REPOSITORY / "profiles/built-in").rglob("*.json")),
    ):
        destination = clone / relative
        destination.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(REPOSITORY / relative, destination)
    before = snapshot(clone)
    for command in (
        ["scripts/check_ic_files.py", "--root", "profiles/ic-files"],
        ["scripts/ic_files.py", "fmt", "--root", "profiles/ic-files", "--check"],
    ):
        result = subprocess.run(
            [sys.executable, "-S", "-B", *command],
            cwd=clone,
            capture_output=True,
            text=True,
            encoding="utf-8",
            check=False,
        )
        assert result.returncode == 0, result.stdout + result.stderr
    assert snapshot(clone) == before
