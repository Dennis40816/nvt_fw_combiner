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

from scripts import ic_targets


REPOSITORY = Path(__file__).resolve().parents[2]
SCRIPT = REPOSITORY / "scripts/check_ic_files.py"
IC_FILES = REPOSITORY / "profiles/ic-files"
# No IC file is authored by hand: the build writes them from the target files (N-70).
BUILT_IC_FILES = sorted(name for name in ic_targets.built_documents(IC_FILES) if name.startswith("ic/"))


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
    return copy.deepcopy(_baseline_tree)


@pytest.fixture(scope="module")
def _baseline_documents(checker_module):
    # Parse once for schema tests and copy before changing the documents.
    return checker_module.load_documents(IC_FILES)


@pytest.fixture
def documents(_baseline_documents):
    return copy.deepcopy(_baseline_documents)


@pytest.fixture
def registration_tree(tree):
    """Use the ICs under test; command tests admit the full tree."""
    files = {"ic/nt51926.yaml", "ic/nt51950.yaml"}
    tree.documents = {
        file: document for file, document in tree.documents.items()
        if not file.startswith("ic/") or file in files
    }
    return tree


def test_standard_merge_requires_an_explicit_integrity_treatment(checker, tree) -> None:
    layout = tree.layout("ic/nt51951.yaml", "nt51951-standard-merge-512k")
    layout["integrity"] = [x for x in layout["integrity"] if x["id"] != "header-crc"]
    with pytest.raises(ValueError, match="Standard Merge requires an integrity treatment"):
        tree.validate_links()


def test_integrity_write_must_fit_its_declared_workspace(checker, tree) -> None:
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
def test_ic_alias_table_refuses_ambiguous_or_dangling_ids(checker, tree, fault, message) -> None:
    documents = tree.documents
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
def test_contract_schema_refuses_old_key_spelling_and_decimal_length(checker, documents, fallback) -> None:
    schema = checker.read(IC_FILES / "schema/rule.schema.json")
    document = documents["rules/customized-merge.yaml"]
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


@pytest.mark.parametrize("fallback", [False, True])
def test_rule_schema_requires_an_id_on_a_source_check(checker, documents, fallback) -> None:
    schema = checker.read(IC_FILES / "schema/rule.schema.json")
    document = documents["rules/standard-merge.yaml"]
    step = next(plan for plan in document["plans"] if plan["pre"])["pre"][0]
    assert step.pop("id")
    if fallback:
        with pytest.raises(ValueError, match="structural schema check failed"):
            checker.fallback_schema_check(document, schema)
    else:
        from jsonschema import Draft202012Validator
        assert list(Draft202012Validator(schema).iter_errors(document))


def test_general_merge_rejects_runs_absent_from_linked_profile(checker, tree) -> None:
    layout = tree.layout("ic/nt51950.yaml", "logical-output")
    layout["integrity"].append({"id": "unexpected", "run": next(iter(tree.invocations))})
    with pytest.raises(ValueError, match="Integrity run absent from built-in processor stages"):
        checker.general_merge_checks(tree)


def test_standard_merge_refuses_none_even_with_an_unknown_record(checker, tree) -> None:
    layout = tree.layout("ic/nt51951.yaml", "nt51951-standard-merge-512k")
    layout["integrity"].append({"id": "unsupported-integrity", "kind": "none"})
    with pytest.raises(ValueError, match="Standard Merge none lacks built-in evidence"):
        tree.validate_links()


@pytest.mark.parametrize("fault", ["extra", "missing", "invocation", "kind"])
def test_all_same_id_bindings_require_the_exact_builtin_stage_set(checker, tree, fault) -> None:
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


@pytest.mark.parametrize(("fault", "message"), [
    ("missing", "CtrlRAM mapping targets differ from built-in access rules"),
    ("duplicate", "CtrlRAM mapping targets differ from built-in access rules"),
    ("protected", "CtrlRAM mapping requires explicit physical TP CtrlRAM"),
    ("range", "CtrlRAM mapping targets differ from built-in access rules"),
    ("access", "CtrlRAM mapping requires explicit physical TP CtrlRAM"),
    ("no-mappings", "CtrlRAM Replace requires a user mapping"),
    ("no-targets", "CtrlRAM mapping requires allowed regions"),
])
def test_nt51925_cascade_mapping_matches_builtin_access(checker, tree, fault, message) -> None:
    rule = tree.rules["ctrlram-replace.nt51925"]
    (plan,) = [p for p in rule["plans"] if p["id"].endswith("-fw141-cascade-tp-work-192k")]
    targets = plan["user-mappings"][0]["allowed-regions"]
    layout = tree.layout("ic/nt51925.yaml", "nt51925-ctrlram-fw141-cascade-tp-work-192k")
    normal = next(r for r in layout["regions"] if r["id"] == "normal-slave-ctrlram")
    if fault == "missing":
        targets.remove("normal-slave-ctrlram")
    elif fault == "duplicate":
        targets.append("normal-slave-ctrlram")
    elif fault == "protected":
        targets.append("mp-slave-ctrlram")
    elif fault == "range":
        normal["end"] = "0x29781"
    elif fault == "no-mappings":
        plan["user-mappings"] = []
    elif fault == "no-targets":
        del plan["user-mappings"][0]["allowed-regions"]
    else:
        normal["access"] = "read-only"
    with pytest.raises(ValueError, match="^" + message + ": "):
        checker.processor_stage_checks(tree)


@pytest.mark.parametrize(("ic", "single"), [
    ("nt51926", "-fw141-tp-work-240k-ic-count1-"),
    ("nt51926", "-fw200-tp-work-240k-ic-count1"),
    ("nt51950", "-fw200-single-tp-work"),
    ("nt51951", "-fw200-single-tp-work"),
])
def test_single_chip_mapping_does_not_admit_diff_ctrlram(checker, tree, ic, single) -> None:
    (plan,) = [p for p in tree.rules["ctrlram-replace." + ic]["plans"] if single in p["id"]]
    targets = plan["user-mappings"][0]["allowed-regions"]
    assert "diff-ctrlram" not in targets
    targets.append("diff-ctrlram")
    with pytest.raises(ValueError, match="^CtrlRAM mapping targets differ from built-in access rules: ic/" + ic):
        checker.processor_stage_checks(tree)


def test_logical_output_has_unknown_header_crc_wherever_declared(checker, tree) -> None:
    reasons = set()
    for file in tree.ics.values():
        if "logical-output" not in checker.index(tree.documents[file]["layouts"]):
            continue
        layout = tree.layout(file, "logical-output")
        item = next(x for x in layout["integrity"] if x["id"] == "header-crc")
        assert item["kind"] == "unknown"
        assert item["write-locations"] == []
        reasons.add(item["reason"])
    assert len(reasons) == 1


@pytest.mark.parametrize("chip", ["nt51919", "nt51929", "nt51932", "nt51950", "nt51951"])
def test_delivered_cascade_nf_blocks_match_the_builtin_catalog(checker, tree, chip) -> None:
    catalog = tree.postbuild_catalog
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


def test_every_cascade_command_matches_catalog_nf_and_block_order(checker, tree) -> None:
    commands, instances, nf_blocks, layouts = checker.cascade_command_checks(tree)
    assert commands == 58
    assert instances == 94
    assert nf_blocks == 43
    assert layouts == 41


@pytest.mark.parametrize("fault", ["missing-command", "other-ic", "mode", "crc"])
def test_each_invocation_requires_its_complete_catalog_commands(checker, tree, fault) -> None:
    run = next(r for r in tree.invocations.values() if r.get("commands", [{}])[0].get("id") == "nt51929-cascade-merge-crc")
    if fault == "missing-command":
        run["commands"].pop()
    elif fault == "other-ic":
        run["commands"][0]["id"] = "nt51919-cascade-merge-crc"
    else:
        run["commands"][0][fault] = "wrong"
    message = "Catalog invocation command list differs" if fault in {"missing-command", "other-ic"} else "Catalog invocation mode/CRC differs"
    with pytest.raises(ValueError, match=message + ":"):
        checker.cascade_command_checks(tree)


@pytest.mark.parametrize("block", ["normal", "vn", "header-copy", "diff-write-0"])
@pytest.mark.parametrize("side", ["from", "to"])
@pytest.mark.parametrize("endpoint", ["start", "end"])
def test_catalog_checks_every_block_endpoint(checker, tree, block, side, endpoint) -> None:
    run = next(r for r in tree.invocations.values() if r.get("commands", [{}])[0].get("id") == "nt51929-cascade-merge-crc")
    item = next(b for b in run["commands"][0]["blocks"] if b["id"] == block)
    layout = tree.layout("ic/nt51929.yaml", "nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51929-ic-count2")
    region = next(r for r in layout["regions"] if r["id"] == item[side]["region"])
    region[endpoint] = hex(int(region[endpoint], 16) + 1)
    with pytest.raises(ValueError, match="Catalog block geometry differs"):
        checker.cascade_command_checks(tree)


@pytest.mark.parametrize("side", ["from", "to"])
@pytest.mark.parametrize("member", ["offset", "length"])
def test_nf_references_cannot_hide_slices(checker, tree, side, member) -> None:
    run = next(r for r in tree.invocations.values() if r.get("commands", [{}])[0].get("id") == "nt51929-cascade-merge-crc")
    next(b for b in run["commands"][0]["blocks"] if b["id"] == "nf")[side][member] = "0x1"
    with pytest.raises(ValueError, match="Catalog block reference must name a complete region"):
        checker.cascade_command_checks(tree)


def test_the_build_writes_ic_files() -> None:
    assert BUILT_IC_FILES  # an empty parameter list skips the test below instead of failing it


@pytest.mark.parametrize("fault", ["missing-size", "extra-size"])
@pytest.mark.parametrize("file", BUILT_IC_FILES)
def test_every_ic_capacity_list_matches_fixed_layouts(checker, tree, file, fault) -> None:
    document = tree.documents[file]
    if fault == "missing-size":
        document["sizes"].pop()
    else:
        document["sizes"].append("0x12345")
    with pytest.raises(ValueError, match="IC sizes differ from fixed layout sizes"):
        checker.declaration_usage_checks(tree)


@pytest.mark.parametrize("fault", ["input", "same-name-input", "extent", "private-slice", "unselected-fact-set"])
def test_unused_declarations_fail_closed(checker, tree, fault) -> None:
    layout = tree.layout("ic/nt51951.yaml", "nt51951-ctrlram-fw200-single-tp-work")
    if fault == "unselected-fact-set":
        tree.parts["parts/synthetic.facts.yaml"] = {"fact-sets": [{"id": "unused", "regions": []}]}
    else:
        group = {"input": "inputs", "same-name-input": "inputs", "extent": "extents", "private-slice": "regions"}[fault]
        name = "dp-input" if fault == "same-name-input" else "slice-unused" if fault == "private-slice" else "unused"
        layout.setdefault(group, []).append({"id": name})
    label = {"input": "input", "same-name-input": "input", "extent": "extent", "private-slice": "private slice", "unselected-fact-set": "fact set"}[fault]
    with pytest.raises(ValueError, match="Unused " + label + ":"):
        checker.declaration_usage_checks(tree)


@pytest.mark.parametrize("fault", ["b-offset", "missing-write", "changed-write", "read"])
def test_ab_catalog_and_stage_ranges_are_exact(checker, tree, fault) -> None:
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
        field = "may-read" if fault == "read" else "may-write"
        check, message = checker.processor_stage_checks, "Processor " + field + " ranges differ from built-in profile"
    with pytest.raises(ValueError, match=message):
        check(tree)


@pytest.mark.parametrize("fault", ["start", "length"])
def test_placed_write_matches_catalog_policy(checker, tree, fault) -> None:
    layout = tree.layout("ic/nt51929.yaml", "nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51929-ic-count2")
    run = tree.invocations[next(x["run"] for x in layout["integrity"] if x["id"] == "nt51929-fw1x-cascade-combiner")]
    if fault == "length":
        run["placed-write"]["length"] = "0x1"
    else:
        reference = run["placed-write"]["expected-start"][0]["at"]
        next(r for r in layout["regions"] if r["id"] == reference["region"])["start"] = "0x1"
    with pytest.raises(ValueError, match="Placed-write differs from catalog policy"):
        checker.cascade_command_checks(tree)


def test_exact_capacity_input_list_matches_builtin_profile(checker, tree) -> None:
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


def test_general_merge_plan_cannot_bind_a_ctrlram_profile(checker, tree) -> None:
    plan = tree.rules["ctrlram-replace.nt51925"]["plans"][0]
    plan["kind"] = "customized-merge"
    with pytest.raises(ValueError, match="^Plan kind differs from built-in experience: ic/nt51925.yaml:") as error:
        checker.processor_stage_checks(tree)
    assert str(error.value).endswith(":" + plan["id"])


@pytest.mark.parametrize("path", ["same-id", "reused"])
def test_builtin_staged_sources_have_no_ic_file_declaration(checker, registration_tree, monkeypatch, path) -> None:
    tree = registration_tree
    documents = copy.deepcopy(checker.builtin_documents())
    identity = "nt51926-ctrlram-replace-fw141-runtime-cascade"
    profile = next(p for p in documents if isinstance(p, dict) and p.get("profileId") == identity)
    profile["processorStages"][0]["stagedSourceBindings"] = [{"sourceViewId": "a", "targetViewId": "b"}]
    monkeypatch.setattr(checker, "builtin_documents", lambda: documents)
    if path == "reused":
        rules = tree.documents["ic/nt51926.yaml"]["rules"]
        rules[:] = [b for b in rules if b["id"].split("@", 1)[0] != identity]
    context = "ic/nt51926.yaml:nt51926-ctrlram-fw141-tp-work-240k-ic-count2-nt51926-ctrlram-replace-fw141-runtime-cascade:nt51926-fw141-runtime-combiner"
    with pytest.raises(ValueError) as error:
        checker.processor_stage_checks(tree)
    assert str(error.value) == "Built-in staged sources have no IC file declaration: " + context


def test_registered_profile_cannot_bind_a_different_ic(checker, tree) -> None:
    binding = next(b for b in tree.documents["ic/nt51926.yaml"]["rules"] if b["id"].startswith("nt51926-ctrlram-replace-fw141-runtime-cascade@"))
    binding["ic-refs"] = ["NT51923"]
    tree.documents = {"ic/nt51926.yaml": {**tree.documents["ic/nt51926.yaml"], "rules": [binding]}}
    message = "Binding IC differs from built-in profile registration: ic/nt51926.yaml:" + binding["id"] + ":nt51926-ctrlram-replace-fw141-runtime-cascade"
    with pytest.raises(ValueError, match="^" + re.escape(message) + "$"):
        checker.registered_profile_checks(tree)


def test_source_identity_inventory_refuses_unused_names(checker, monkeypatch) -> None:
    names = checker.source_identity_names()
    monkeypatch.setattr(checker, "source_identity_names", lambda: names | {"unused-source-identity"})
    with pytest.raises(ValueError, match="Unused source identity: unused-source-identity"):
        checker.Tree(IC_FILES)


@pytest.mark.parametrize("fault", ["binding", "naming"])
def test_bindings_use_registered_profiles_only(checker, registration_tree, fault) -> None:
    tree = registration_tree
    binding = next(b for b in tree.documents["ic/nt51926.yaml"]["rules"] if b["id"].startswith("nt51926-ctrlram-replace-fw141-runtime-cascade@"))
    if fault == "binding":
        binding["id"] = "nt51926-ctrlram-replace-fw141-cascade@nt51926-ctrlram-fw141-tp-work-240k"
    else:
        binding["plan-bindings"][0]["naming-ref"] = "nt51926-ctrlram-replace-fw141-cascade"
    with pytest.raises(ValueError, match="Binding uses an unregistered built-in profile:"):
        checker.registered_profile_checks(tree)


def test_registration_removal_rejects_existing_binding(checker, registration_tree, monkeypatch) -> None:
    tree = registration_tree
    registered = checker.registered_profile_ics()
    monkeypatch.setattr(checker, "registered_profile_ics", lambda: {k: v for k, v in registered.items() if k != "nt51950-ab-merge"})
    message = "Binding uses an unregistered built-in profile:"
    with pytest.raises(ValueError, match=message):
        checker.registered_profile_checks(tree)


@pytest.mark.parametrize("field", ["may-read", "may-write"])
@pytest.mark.parametrize("fault", ["missing", "range"])
def test_every_reused_builtin_stage_rejects_range_drift(checker, tree, field, fault) -> None:
    baseline = tree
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
                with pytest.raises(ValueError, match="Processor " + field + " ranges differ from built-in profile:"):
                    checker.processor_stage_checks(tree)
    assert len(checked) == 50


def test_stage_coverage_counts_match_current_document(checker, tree) -> None:
    stages = {
        (s["processorStageId"], s["kind"], s.get("invocationProfileId"))
        for p in checker.builtin_documents() if isinstance(p, dict) and "profileId" in p
        for s in p["processorStages"]
    }
    uses = set()
    for file, document in tree.documents.items():
        if not file.startswith("ic/"):
            continue
        for raw in document["layouts"]:
            layout = tree.layout(file, raw["id"])
            if not isinstance(layout["size"], str):
                continue
            for item in layout["integrity"]:
                if "run" not in item:
                    continue
                run = tree.invocations[item["run"]]
                if (item["id"], run["kind"], run.get("invocation")) in stages:
                    uses.add((item["run"], item["id"]))
    invocations = len({run for run, _ in uses})
    stage_ids = len({stage for _, stage in uses})
    assert (invocations, stage_ids) == (50, 31)


@pytest.mark.parametrize("block", ["normal", "vn", "nf", "diff-write-0", "header-copy"])
def test_every_block_space_matches_its_region(checker, tree, block) -> None:
    run = next(r for r in tree.invocations.values() if r.get("commands", [{}])[0].get("id") == "nt51929-cascade-merge-crc")
    next(b for b in run["commands"][0]["blocks"] if b["id"] == block)["to"]["space"] = "flash"
    message = "Cascade NF geometry differs from catalog" if block == "nf" else "Block/reference space differs from region"
    with pytest.raises(ValueError, match=message + ":"):
        checker.cascade_command_checks(tree)


@pytest.mark.parametrize("fault", ["missing", "extra", "order", "source", "length", "target"])
def test_cascade_catalog_rejects_nf_drift(checker, tree, fault) -> None:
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
def test_negative_controls_do_not_accept_unrelated_failures(checker, tree, monkeypatch, error) -> None:
    def fail(_):
        raise error

    monkeypatch.setattr(checker.Tree, "validate_links", fail)
    with pytest.raises((KeyError, ValueError), match="unrelated"):
        checker.rejection_cases(tree)


def test_converted_layouts_keep_only_authorized_integrity_records(checker, tree) -> None:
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


@pytest.fixture(scope="module")
def shipped():
    from scripts import check_ic_files

    return check_ic_files.Tree(IC_FILES, force_fallback=True)


@pytest.fixture
def envelopes(shipped):
    return [(e, json.loads(e["document-json"])) for doc in shipped.documents.values()
            for e in doc.get("metadata-families", [])]


@pytest.mark.parametrize("fault, message", [
    ("schema", "schema"),
    ("duplicate", "Duplicate mapId"),
    ("duplicate-format", "Duplicate uniqueId"),
    ("duplicate-field", "Duplicate fieldId"),
    ("instance-overflow", "Bank instance range overflow"),
    ("provider", "definition reference"),
    ("cycle", "definition cycle"),
    ("field", "field range"),
    ("relation", "relation fields"),
    ("width", "projection"),
    ("complement", "complement"),
    ("view", "view target"),
    ("series", "series index"),
    ("template", "template bindings"),
    ("space", "address space"),
    ("endflag", "end flag"),
    ("predicate", "predicate value"),
    ("numeric-predicate", "P835.*P836"),
    ("capability", "capability member"),
    ("direct-capability", "P810.*P812"),
    ("plan", "full-image metadata plan"),
    ("region-owner", "region owner"),
    ("locator", "allowed region"),
    ("prerequisite", "prerequisite field"),
    ("slots", "version slots"),
    ("relationship", "shared fact"),
    ("baseline", "compatible baseline"),
    ("recognition", "schema"),
])
def test_shipped_family_contracts(checker, envelopes, fault, message):
    families = [f for _, f in envelopes]
    structures = [s for f in families for group in f["metadataSets"] for s in group["structures"]]
    config = next(s for s in structures if s["structureId"] == "firmware-config-general-parameters"
                  and "fields" in s)
    ab = next(f for f in families if "abFormatPolicy" in f)
    if fault == "schema":
        config["fields"][0]["encoding"] = "uint"
    elif fault == "duplicate":
        ab["imageMaps"].append(copy.deepcopy(ab["imageMaps"][0]))
    elif fault == "duplicate-format":
        formats = ab["abFormatPolicy"]["formats"]
        formats.append({**formats[0], "displayName": "Second format"})
    elif fault == "duplicate-field":
        config["fields"][1]["fieldId"] = config["fields"][0]["fieldId"]
    elif fault == "instance-overflow":
        group = next(r for f in families for r in f["regionSets"] if r.get("regionInstances"))
        instance = group["regionInstances"][0]
        template = next(t for t in group["regionTemplates"]
                        if t["templateId"] == instance["templateId"])
        instance["baseOffset"] = 2**63 - template["capacityBytes"]
    elif fault == "provider":
        next(s["definitionReference"] for s in structures if "definitionReference" in s)["structureId"] = "absent"
    elif fault == "cycle":
        envelope, family = next((e, f) for e, f in envelopes if e["metadata-provider"]
                                and any("definitionReference" in s for m in f["metadataSets"] for s in m["structures"]))
        item = next(s for m in family["metadataSets"] for s in m["structures"] if "definitionReference" in s)
        item["definitionReference"].update(familyId=family["familyId"], familyVersion=family["familyVersion"],
                                           familyContentHash=envelope["source-content-hash"], structureId=item["structureId"])
    elif fault == "field":
        config["fields"][0]["offset"] = config["length"]
    elif fault == "relation":
        config["relations"][0]["relatedFieldId"] = "missing"
    elif fault == "width":
        next(x for x in config["fields"] if x["fieldId"] == "pid")["widthBytes"] = 1
    elif fault == "complement":
        config["relations"][0]["relatedFieldId"] = "sensor-count-x"
    elif fault == "view":
        view = next(v for f in families for v in f.get("fullImageMetadataViews", []) if v["metadataBindings"])
        view["metadataBindings"][0]["targetReferences"][0]["targetId"] = "missing"
    elif fault == "series":
        series = next(x for s in structures for x in s.get("tpFlashHeader", {}).get("fieldSeries", []))
        series["members"][0]["index"] += 100
    elif fault == "template":
        next(i for f in families for r in f["regionSets"] for i in r.get("regionInstances", []))["resolvedRegionIds"].pop()
    elif fault == "space":
        ab["imageMaps"][0]["addressSpaceId"] = "wrong-space"
    elif fault == "endflag":
        next(m["tpReadArea"] for f in families for m in f["imageMaps"] if "tpReadArea" in m)["length"] -= 1
    elif fault == "plan":
        views = next(f["fullImageMetadataViews"] for f in families if f.get("fullImageMetadataViews"))
        views.append({**views[0], "viewId": "second-view"})
    elif fault in ("predicate", "numeric-predicate"):
        image = next(m for f in families for m in f["imageMaps"] if "commonFirmwareVersionFrom" in m["applicability"])
        image["applicability"]["metadataPredicates"] = [{
            "metadataStructureId": "firmware-config-general-parameters", "fieldId": "tp-firmware-version",
            "operator": "equals", "expectedValues": [256 if fault == "predicate" else 1],
        }]
    elif fault in ("capability", "direct-capability"):
        image = ab["imageMaps"][0]
        scope = dict(image["applicability"])
        member = scope.pop("memberIds")[0]
        ab["capabilities"].append({
            "capabilityFactId": "test-fact", "capabilityId": "test",
            "memberId": "NT51917" if fault == "capability" else member,
            "mapId": image["mapId"], "applicability": scope, "state": "unknown",
            "reason": "Test member", "evidenceRefs": ["test"],
        })
    elif fault == "region-owner":
        next(r for f in families for g in f["regionSets"] for r in g["regions"] if r["kind"] == "ctrlram")["owner"] = "dp"
    elif fault == "locator":
        config["locator"]["allowedResultRegionId"] = "missing"
    elif fault == "prerequisite":
        next(s["locator"] for s in structures if s["locator"]["kind"] == "metadata-field-selected")[
            "prerequisiteFieldId"] = "missing"
    elif fault == "slots":
        next(m["applicability"] for f in families for m in f["imageMaps"]
             if "commonFirmwareVersionFrom" in m["applicability"])["commonFirmwareVersionFrom"] = "2.0.0"
    elif fault == "relationship":
        next(x for f in families for r in f.get("familyRelationships", [])
             for x in r.get("sharedFactReferences", []))["factId"] = "missing"
    elif fault == "baseline":
        variant = ab["abFormatPolicy"]["variants"][0]
        image = next(m for m in ab["imageMaps"] if m["mapId"] == variant["mapId"])
        image["applicability"]["topologyRequirement"] = {"kind": "exact-count", "chipCount": 1}
    elif fault == "recognition":
        ab["abFormatPolicy"]["formats"][0]["defaultRecognitionValues"][0] = 256
    with pytest.raises(ValueError, match=message):
        checker.check_families(envelopes)


@pytest.mark.parametrize("token, message", [
    pytest.param("1" + "0" * 4096, "P835", id="4097-digits"),
    ("1e4096", "P835"),
    ("1e2147483648", "P836"),
])
def test_shipped_contract_integer_bounds(checker, shipped, token, message):
    envelope = next(e for doc in shipped.documents.values() for e in doc.get("metadata-families", []))
    document = re.sub(r'"capacityBytes":\s*\d+', '"capacityBytes":' + token,
                      envelope["document-json"], count=1)
    with pytest.raises(ValueError, match=message):
        checker.read_contract(document)


@pytest.mark.parametrize("fault, message", [
    ("counts", "topology"),
    ("membership", "membership"),
    ("view", "Duplicate structure-id"),
    ("size", "physical size"),
    ("space", "physical address space"),
    ("owner", "region owner"),
    ("decoder", "decoder"),
    ("projection", "projection"),
    ("binding", "binding uses"),
    ("search", "search space"),
    ("overflow", "range overflow"),
    ("version", "version range"),
    ("assertion", "assertion length"),
    ("series", "series condition"),
])
def test_shipped_layout_contracts(checker, shipped, fault, message):
    tree = copy.copy(shipped)
    tree.defs = copy.deepcopy(shipped.defs)
    file = "ic/nt51951.yaml"
    doc = copy.deepcopy(tree.documents[file])
    layout = copy.deepcopy(tree.layout(file, "nt51951-standard-merge-512k"))
    definition = tree.defs["firmware-config-general-parameters"]
    if fault == "counts":
        doc["topology"].update({"min-count": 3, "max-count": 2})
    elif fault == "version":
        next(iter(doc["version-info"]["dp"].values()))["at"]["a"] = "0x7FFFFFFFFFFFFFFF"
    elif fault == "membership":
        layout["metadata-membership"] = ["missing"]
    elif fault == "view":
        metadata = doc["read-views"][0]["metadata"]
        metadata.append({**metadata[0], "binding-id": "other"})
    elif fault in ("size", "space", "owner"):
        if fault == "size":
            layout["size"] = {"setting": "requested-output-length"}
        else:
            regions = (checker.index(doc["physical-maps"])[layout["physical-map"]]["regions"]
                       if "physical-map" in layout else layout["regions"])
            next(r for r in regions if r.get("origin", "map") == "map")[fault] = "wrong"
    elif fault == "decoder":
        definition["fields"][0]["decoder"] = "u64le"
    elif fault == "projection":
        next(f for f in definition["fields"] if f["id"] == "pid")["decoder"] = "bytes"
    elif fault == "binding":
        next(b for f in layout["fields"] for b in f.get("bindings", []) if "uses" in b)["uses"] = ["other"]
    elif fault == "search":
        next(f["at"]["search"] for f in layout["fields"] if f["at"] and "search" in f["at"])["space"] = "other"
    elif fault in ("overflow", "assertion"):
        file, item = next((p, l) for p, d in tree.documents.items() if p.startswith("ic/")
                          for l in d["layouts"] if any(x["definition"] == "nt51925-fwconfig-backup-envelope"
                          for x in tree.layout(p, l["id"])["fields"]))
        doc = tree.documents[file]
        layout = copy.deepcopy(tree.layout(file, item["id"]))
        if fault == "assertion":
            tree.defs["nt51925-fwconfig-backup-envelope"]["asserts"][0]["equals"] = "00"
        else:
            at = next(x["at"] for x in layout["fields"] if x["at"] and "search" in x["at"])
            at["offset"] = 2**63 - 1
    else:
        file, item = next((p, l) for p, d in tree.documents.items() if p.startswith("ic/")
                          for l in d["layouts"] if any(x["definition"] == "type-ab-tp-flash-header"
                          for x in tree.layout(p, l["id"])["fields"]))
        doc, layout = tree.documents[file], tree.layout(file, item["id"])
        tree.defs["type-ab-tp-flash-header"]["series"][0]["cases"][0]["when"]["fact"] = "other"
    with pytest.raises(ValueError, match=message):
        checker.check_layouts(tree, doc, [layout])


@pytest.mark.parametrize("fault, message", [
    ("braces", "template"),
    ("contract", "naming contract"),
    ("source", "token source"),
    ("metadata", "token metadata"),
    ("general", "General naming"),
])
def test_shipped_naming_contracts(checker, shipped, fault, message):
    rule = "customized-merge" if fault == "general" else "standard-merge"
    naming = copy.deepcopy(shipped.rules[rule]["naming"][0])
    if fault == "braces":
        naming["template"] += "}"
    elif fault == "contract":
        del naming["invalid-characters"]
    elif fault == "source":
        naming["tokens"][0]["fact"] = "wrong"
    elif fault == "metadata":
        del next(t for t in naming["tokens"] if "metadata-space" in t)["metadata-space"]
    else:
        naming["tokens"][0]["formatter"] = "uppercase"
    with pytest.raises(ValueError, match=message):
        checker.check_naming(naming, rule)


@pytest.mark.parametrize("fault, message", [
    ("gap", "DiffDLM coverage"),
    ("alignment", "backup geometry"),
    ("selector", "branch"),
    ("name", "plain file"),
    ("template", "template block"),
    ("offset", "source offset"),
])
def test_postbuild_data_contracts(checker, shipped, fault, message):
    catalog = copy.deepcopy(shipped.postbuild_catalog)
    policy = catalog["diffDlmPolicies"][0]
    profile = next(p for p in catalog["profiles"] if p.get("diffDlmPolicyId") == policy["policyId"])
    if fault == "gap":
        policy["writableRange"]["length"] -= 1
    elif fault == "alignment":
        policy["firmwareConfigBackupAlignment"] += 1
    elif fault == "selector":
        profile["planSelectors"] = [x for x in profile["planSelectors"] if x["branch"] != "single"]
    elif fault == "name":
        profile["firmwareFileName"] = "output/fw.bin"
    elif fault == "template":
        block = next(b for c in profile["cascadeCommands"] for b in c["blocks"]
                     if b.get("stagedArtifactId") == policy["stagedArtifactId"])
        block["sourceFileName"] = "other.bin"
    else:
        profile["singleCommands"][0]["blocks"][0]["sourceOffset"] = -1
    with pytest.raises(ValueError, match=message):
        checker.check_postbuild(catalog)


@pytest.mark.parametrize("fault, message", [
    ("authoring", "authoring"),
    ("bank", "bank publication"),
    ("axes", "route axes"),
    ("blockers", "blockers"),
    ("metadata", "plan structure"),
    ("processor", "one processor"),
    ("capacity", "Standard capacities"),
    ("template", "Standard template"),
    ("binding", "input binding"),
    ("request", "request input binding"),
    ("role", "input role"),
    ("length", "discovery length"),
    ("ab", "A/B topology"),
    ("variant", "A/B variant route"),
    ("naming", "TP firmware naming"),
])
def test_shipped_route_contracts(checker, shipped, envelopes, fault, message):
    tree = copy.copy(shipped)
    tree.rules = copy.deepcopy(shipped.rules)
    tree.layout_cache = shipped.layout_cache.copy()
    rows = [copy.deepcopy(row) for p, doc in tree.documents.items() if p.startswith("catalog/")
            for row in doc["routes"]]
    policy = checker.read(REPOSITORY / "docs/contracts/canonical-capability-policy-v1.json")["routes"]
    standard = next(r for r in rows if r["workflow"] == "standard-merge" and any(
        "source-envelope" in tree.layout(s["file"], s["layout"]) for s in r["selections"]))
    selection = standard["selections"][0]
    ab = next(r for r in rows if r["workflow"] == "ab-merge")
    if fault == "authoring":
        policy[0]["authoring"]["value"] = "unavailable"
    elif fault == "bank":
        row = next(r for r in rows if "composite-profile-id" in r.get("dynamic-publication", {}))
        next(p for p in policy if p["routeId"] == row["route-id"])["publication"]["value"] = "supported"
    elif fault == "axes":
        rows[1].update({k: rows[0][k] for k in ("ic", "workflow", "ic-count-variant", "map-variant")})
    elif fault == "blockers":
        next(p for r in rows for p in r["profiles"] if p["promotion"]["stage"] == "supported")[
            "promotion"]["blockers"].append({"blocker-id": "review"})
    elif fault == "metadata":
        standard["profiles"][0]["metadata-plan"][0]["structure-id"] = "absent"
    elif fault == "processor":
        rule = next(rule for rule in tree.rules.values() if any(
            p["kind"] == "ctrlram-replace" and p["steps"] for p in rule["plans"]))
        for plan in rule["plans"]:
            plan["steps"] = []
    elif fault in ("capacity", "template"):
        key = selection["file"], selection["layout"]
        tree.layout_cache[key] = copy.deepcopy(tree.layout(*key))
        envelope = tree.layout_cache[key]["source-envelope"]
        if fault == "capacity":
            envelope["expected-lengths"].pop()
        else:
            envelope["template-map"] = "absent"
    elif fault in ("binding", "request", "role", "length"):
        for rule in tree.rules.values():
            for contract in rule.get("contracts", []):
                for binding in contract.get("bindings", []):
                    if fault == "request" and binding["input"] == "ctrlram-source":
                        binding["source-input"] = "missing"
                    if fault == "binding":
                        binding["space"] = {"tp-input": "dp-input", "dp-input": "tp-input"}.get(
                            binding["space"], binding["space"])
                for slot in contract.get("inputs", []):
                    if fault == "role" and slot["role"] == "dp-ab":
                        slot["role"] = "source"
                    if slot["slot-id"] == "tp-input" and fault == "length":
                        slot["acceptance"]["length-rule"]["kind"] = "bounded"
    elif fault == "ab":
        ab["ic-count-variant"] = "other"
    elif fault == "variant":
        cascade = next(r for r in rows if r["workflow"] == "ab-merge" and r["ic-count-variant"] == "2-plus-ic")
        cascade["profiles"][0]["metadata-plan"] = []
    else:
        rule = tree.rules[ab["selections"][0]["rule"]]
        rule["naming"] = [n for n in rule["naming"] if n.get("artifact-type") != "tp-firmware"]
    with pytest.raises(ValueError, match=message):
        checker.check_publications(tree, rows, policy, envelopes)


@pytest.mark.parametrize("fault", ["member", "region", "capacity"])
def test_flash_map_contracts(checker, shipped, fault):
    tree = copy.copy(shipped)
    tree.documents = shipped.documents.copy()
    tree.layout_cache = shipped.layout_cache.copy()
    file = "ic/nt51923.yaml"
    tree.documents[file] = copy.deepcopy(shipped.documents[file])
    overview = tree.documents[file]["flash-maps"][0]
    member = overview["members"][0]
    if fault == "member":
        member["ic"] = "unknown"
    elif fault == "region":
        overview["regions"][0]["at"]["region"] = "missing"
    else:
        key = (file, member["layout"])
        tree.layout_cache[key] = {**tree.layout(*key), "size": "0x0"}
    with pytest.raises(ValueError):
        checker.check_flash_maps(tree)


@pytest.mark.parametrize("fault, message", [
    ("gap", "A-bank"), ("count", "FWConfig page"), ("crc", "CRC envelope"),
    ("rebase", "partial header"), ("capacity", "local capacity"),
])
def test_bank_geometry(checker, shipped, fault, message):
    tree = copy.copy(shipped)
    tree.layout_cache = shipped.layout_cache.copy()
    file = "ic/nt51950.yaml" if fault == "rebase" else "ic/nt51929.yaml"
    doc = tree.documents[file]
    layout = copy.deepcopy(next(tree.layout(file, l["id"]) for l in doc["layouts"]
                                if tree.layout(file, l["id"]).get("bank-processing")))
    if fault == "gap":
        next(r for r in layout["regions"] if r["id"] == "dp-a-before-cmi")["start"] = "0x1"
    elif fault == "rebase":
        bank = next(b for b in layout["bank-processing"] if b["address-rebases"])
        bank["address-rebases"][0]["stored-at"]["start"] = "0x0"
    else:
        if fault == "crc":
            layout = next(tree.layout(file, l["id"]) for l in doc["layouts"] if "ic-count2" in l["id"]
                          and tree.layout(file, l["id"]).get("bank-processing"))
        binding = checker.index(doc["rules"])[layout["bank-processing"][0]["rule"]]
        key = file, binding["plan-bindings"][0]["layout"]
        local = copy.deepcopy(tree.layout(*key))
        tree.layout_cache[key] = local
        if fault == "capacity":
            local["size"] = "0x100000"
        elif fault == "count":
            next(r for r in local["regions"] if r["id"] == "fw-config-source")["start"] = local["size"]
        else:
            next(r for r in local["regions"] if r["start"] == "0x7128" and r.get("origin", "map") == "map")[
                "end"] = "0x7129"
    with pytest.raises(ValueError, match=message):
        checker.check_banks(tree, file, layout)


def test_operation_source_view_fits_input(checker, shipped):
    tree = copy.copy(shipped)
    tree.layout_cache = shipped.layout_cache.copy()
    key = "ic/nt51951.yaml", "nt51951-standard-merge-512k"
    layout = copy.deepcopy(tree.layout(*key))
    tree.layout_cache[key] = layout
    # No shipped layout reads an input-space operation region since Q291, so the fixture declares one.
    next(r for r in layout["regions"] if r["id"] == "ldc-2ic-main")["space"] = "ldc-input"
    next(i for i in layout["inputs"] if i["id"] == "ldc-input")["min-length"] = "0x1"
    with pytest.raises(ValueError, match="Source view exceeds input"):
        checker.view_contract_checks(tree)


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
    arguments: tuple[str, ...], documents,
) -> None:
    before = snapshot(IC_FILES)
    result = run_checker(IC_FILES, *arguments)
    assert result.returncode == 0, result.stdout + result.stderr
    assert f"{len(documents)} documents / 6 document types" in result.stdout
    assert "120 rule/layout pairs" in result.stdout
    assert "92 canonical routeId values once; 23 exact expected IDs" in result.stdout
    assert "PASS built-in processor stages: 77 bindings; 95 rule/layout pairs" in result.stdout
    assert "PASS built-in stage coverage: 50 distinct invocations / 31 stage IDs" in result.stdout
    assert "NOT COMPARED (no same-id built-in profile): 21 bindings" in result.stdout
    assert result.stdout.count("  NOT COMPARED:") == 21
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
        # No authored IC file includes a part any more, so the test brings its own.
        path = root / "ic/synthetic.yaml"
        path.parent.mkdir(exist_ok=True)
        include = ['loader-version: 2', 'schema-version: 1', 'layouts:', '  -', '    id: "synthetic"',
                   '    include:', '      -', '        file: "../missing.yaml"',
                   '        fact-sets:', '          - "synthetic"']
        path.write_text("".join(line + chr(10) for line in include), encoding="utf-8")
        reason = "Dangling or escaping include"
    before = snapshot(root)
    result = run_checker(root, *arguments)
    assert result.returncode == 1, result.stdout + result.stderr
    assert reason in result.stderr
    assert snapshot(root) == before


def test_checker_and_formatter_work_in_an_isolated_clone_without_site_packages(
    tmp_path_factory: pytest.TempPathFactory,
) -> None:
    clone = tmp_path_factory.mktemp("ic")
    for name in (
        "check_ic_files.py",
        "ic_files_integrity.py",
        "ic_files_integrity_copies.py",
        "ic_files_route_declarations.py",
        "ic_files_dynamic_declarations.py",
        "ic_files_static_trace.py",
        "ic_files_metadata_envelopes.py",
        "ic_files_disclosure.py",
        "ic_files_profile_checks.py",
        "ic_files_version_info.py",
        "ic_files_vendor_options.py",
        "ic_files.py",
        "ic_override_fmt.py",
        "ic_targets.py",
        "ic_targets_counts.py",
        "ic_targets_variants.py",
        "ic_metadata_documents.py",
        "ic_files_refs.json",
        "ic_files_structure_refs.json",
        "ic_files_routes.json",
        "ic_files_ab_invocations.json",
        "ic_files_v2_frozen.json",
    ):
        destination = clone / "scripts" / name
        destination.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(REPOSITORY / "scripts" / name, destination)
    shutil.copytree(IC_FILES, clone / "profiles/ic-files")
    shutil.copytree(IC_FILES.parent / "ic-targets", clone / "profiles/ic-targets")
    for relative in (
        "docs/contracts/canonical-capability-policy-v1.json",
        *(path.relative_to(REPOSITORY).as_posix()
          for path in (REPOSITORY / "docs/contracts").glob("firmware-family-*.schema.json")),
        "docs/references/g0-output-baseline/recipes.json",
        # The checker reads the V2 bank identity literals from this owner.
        "src/NvtFwCombiner.Domain/Composition/RuntimeReferenceBankReplaceV2CompilationContext.cs",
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
