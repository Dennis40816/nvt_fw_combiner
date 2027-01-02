# Copyright (c) 2026. All rights reserved.
"""The compact IC target files and the documents a build takes from them (N-70)."""

import hashlib
import json
import shutil
from pathlib import Path

import pytest

from scripts import apply_ic_plan_fingerprints as apply
from scripts import ic_targets
from scripts.ic_files import GROUP_REFS, YamlDocument


REPOSITORY = Path(__file__).resolve().parents[2]
IC_FILES = REPOSITORY / "profiles/ic-files"
# SHA-256 of each metadata document in IC-file order, taken from the hand-written JSON
# files the generator replaced. The current loader reads exactly these bytes.
METADATA_SHA256 = [
    "f14ec3210cb9c4757a56263d351df53873c01d0347a30d1d6fef34b84ef3405a",  # shared facts
    "55d79f809db587e6f3b32e36b9e012f0cc43282ef86edecdd7b4234997eba3ef",  # Standard Merge
    "e05ffa738ac8807aa589b3cb4d8632490dd980ddedacfdb0e9d549cd3f87f7bf",  # CtrlRAM Replace, NT51929
    "55c0173eb494382913c8e69331535ba7a0c76a4929fd0b2423d9acf20403ab41",  # CtrlRAM Replace, NT51932
    "20841259a65c05f9a8270e859e562b8a86be12960a5f994a7da076dc8e40aecd",  # AB Merge
]


@pytest.fixture(scope="module")
def family():
    return ic_targets.Family.load("nt51929")


def test_metadata_documents_keep_their_bytes(family):
    written = [
        hashlib.sha256(entry["document-json"].encode("utf-8")).hexdigest()
        for entry in family.metadata_families()
    ]
    assert written == METADATA_SHA256


# SHA-256 of two documents a person still writes. The third, the postbuild command table, has its
# SHA-256 in the NT51950 pins already, and the loader checks it. A build embeds each text as it stands,
# so a generator that replaces one of the three files has to give exactly these bytes.
WRITTEN_SHA256 = {
    "nt51950-ab-merge": "460f2e8f198f5375aefdfedbe5f769a9a99444b5c8790c5ba41ba8d3e2073a98",
    "nt51950-nt51951-dp-perspective": "9d45f099a5bd0ee7ff6713b8d7bc24c5c5c243236c7a6b8a393e296473b4ae88",
}


def test_documents_written_by_hand_keep_their_bytes():
    pins = ic_targets.read(ic_targets.ROOT / "pins/nt51950.yaml")["source-content-hash"]
    pinned = WRITTEN_SHA256 | {"nt51950-diffdlm-policies": pins["disclosure-postbuild"]}
    stored = {name: hashlib.sha256((ic_targets.ROOT / f"documents/{name}.json").read_bytes()).hexdigest()
              for name in pinned}
    assert stored == pinned

    embedded = {}  # every copy in the built IC files, not only the first one
    for path, document in ic_targets.built_documents(IC_FILES).items():
        if not path.startswith("ic/"):
            continue
        texts = [(Path(entry["source-path"]).stem, entry["document-json"])
                 for entry in document.get("metadata-families", [])]
        if "disclosure-postbuild" in document:
            texts.append(("nt51950-diffdlm-policies", document["disclosure-postbuild"]["document-json"]))
        for name, text in texts:
            if name in pinned:
                embedded.setdefault(name, set()).add(hashlib.sha256(text.encode("utf-8")).hexdigest())
    assert embedded == {name: {value} for name, value in pinned.items()}


def test_fingerprint_script_writes_the_pins(tmp_path, monkeypatch):
    documents = apply.catalog_documents(IC_FILES)[0]
    committed = (ic_targets.ROOT / "pins/nt51929.yaml").read_bytes()
    pins = tmp_path / "pins/nt51929.yaml"
    pins.parent.mkdir()
    pins.write_bytes(committed.partition(b"\nplan-fingerprint:\n")[0] + b"\nplan-fingerprint:\n")
    rows = [
        {
            "RouteId": route["route-id"],
            "SelectionIndex": index,
            "File": selection["file"],
            "Binding": selection["binding"],
            "Layout": selection["layout"],
            "Plan": selection["plan"],
            "V2PlanFingerprint": selection["v2-plan-fingerprint"],
            "Status": "PASS",
            "Detail": "",
        }
        for document in documents.values()
        for route in document.root.plain()["routes"]
        for index, selection in enumerate(route["selections"])
    ]
    writes = []
    monkeypatch.setattr(apply, "replace_all", writes.append)
    monkeypatch.setattr(apply, "format_tree", lambda *args, **kwargs: 0)

    log = "\n".join(json.dumps(row) for row in rows)
    assert apply.apply_rows(log, IC_FILES, targets=tmp_path) == 0

    # the current files already hold these fingerprints, so only the pins change
    assert writes == [{pins: (pins.read_bytes(), committed)}]
    assert apply.pin_changes(ic_targets.ROOT, documents) == {}


def target_data():
    return ic_targets.read(ic_targets.ROOT / "nt51929.target.yaml")


@pytest.mark.parametrize(
    "path, value, message",
    [
        (("ab-merge", "steps", 0, 0), "merge", "unknown step"),
        (("ab-merge", "steps", 3, 2), "bank-c.tp", "unknown step"),
        (("standard-merge", "steps", 0, 2), "no-such-row", "unknown step"),
        (("ab-merge", "steps", 2, 3), "+0x20000", "shift by one bank"),
        (("ctrlram-replace", "on-ab-image", "rebase-in-bank-b"), ["tp+0x164"], "differs"),
        (("ab-merge", "also-export-a-code-only"), [0, 0x20000], "bank A"),
        (("postbuild", "diff-slots", "count"), "ic-count", "ic-count - 1"),
    ],
)
def test_target_rejects(path, value, message):
    data = target_data()
    parent = data
    for key in path[:-1]:
        parent = parent[key]
    parent[path[-1]] = value
    with pytest.raises(ValueError, match=message):
        ic_targets.Target(data)


def test_rebased_pointers_need_no_second_statement():
    data = target_data()
    stated = ic_targets.Target(data).rebase_in_bank_b
    del data["ctrlram-replace"]["on-ab-image"]["rebase-in-bank-b"]
    assert ic_targets.Target(data).rebase_in_bank_b == stated


def test_diff_file_may_step_by_its_own_stride():
    family = ic_targets.Family.load("nt51929")
    flash = family.target.stride
    assert family.target.file_stride == flash  # the same unless the target states "file-stride"
    family.target.file_stride = step = 2 * flash
    layout = next(x for x in family.layouts() if x.function == "ctrlram-replace" and x.ic_count == 3)

    [check] = family._source_checks(layout)
    assert check["minimum-length"] == f"0x{2 * step:X}"  # two active slots
    assert [item["start"] for item in check["nonuniform-ranges"]] == ["0x0", f"0x{step:X}"]

    record = next(x for x in family.ic_file()["layouts"] if x["id"] == layout.id)
    second = {r["space"]: r["start"] for r in record["regions"] if "blocks-diff-write-index1-" in r["id"]}
    diff = next(row for row in family.target.tp if row.name == "diff-ctrlram")
    assert second == {"postbuild-diffdlm": f"0x{step:X}", "output-image": f"0x{diff.start + flash:X}"}



def test_family_runs_are_placed_at_the_family_chip_number():
    authored = [{"id": "nt51928-a"}, {"id": "nt51950-a"}]
    placed = ic_targets._with_family_runs(authored, "nt51929", [{"id": "nt51919-a"}], [{"id": "nt51919-b"}])
    assert [run["id"] for run in placed] == ["nt51928-a", "nt51919-a", "nt51950-a", "nt51919-b"]


def test_a_built_run_written_in_the_tool_file_is_refused():
    with pytest.raises(ValueError, match="remove them from tools/legacy-combiner.yaml: nt51929-a"):
        ic_targets._with_family_runs([{"id": "nt51929-a"}], "nt51929", [{"id": "nt51929-a"}], [])


def test_reader_values():
    text = """
a: [0x1F, 007, 256K, ~, true, yes, no, "yes", "x # {y}", DP Region]   # comment
b:
  - [c, [d, e],
     +0x40000]
f: {g: 1, "h": [i]}
j:
  [2,
   3]
"""
    assert ic_targets.parse(text) == {
        "a": [31, "007", "256K", None, True, True, False, "yes", "x # {y}", "DP Region"],
        "b": [["c", ["d", "e"], "+0x40000"]],
        "f": {"g": 1, "h": ["i"]},
        "j": [2, 3],
    }


@pytest.mark.parametrize(
    "text, line",
    [
        ("a: 1\na: 2\n", 2),
        ("a: [1, 2\n", 1),
        ("a:\nb: 1\n", 1),
        ("a: 1\n  b: 2\n", 2),
        ('a: "x" y\n', 1),
        ("a: {b 1}\n", 1),
    ],
)
def test_reader_rejects(text, line):
    with pytest.raises(ValueError, match=f"<target>:{line}:"):
        ic_targets.parse(text)

def test_the_next_generation_reads_a_changed_sibling_target(tmp_path):
    # NT51926 shows NT51923's family documents, and one generation reads a sibling only once
    targets = tmp_path / "ic-targets"
    shutil.copytree(ic_targets.ROOT, targets)
    pins = targets / "pins/nt51923.yaml"
    document = "nt51923-nt51926-shared-facts/families/nt51923-nt51926.json"
    old = ic_targets.read(pins)["source-content-hash"][document]
    new = "0" * len(old)

    def shown() -> str:
        return repr(ic_targets.built_documents(IC_FILES, targets)["ic/nt51926.yaml"])

    assert old in shown()
    pins.write_text(pins.read_text(encoding="utf-8").replace(old, new), encoding="utf-8")
    after = shown()
    assert new in after and old not in after


def test_layout_records_are_written_once_and_keep_their_order():
    first, second, other = {"id": "a", "end": 1}, {"id": "b", "end": 2}, {"id": "a", "end": 3}
    built = ic_targets._share_layout_records("nt1", {
        "ic/nt1.yaml": {"layouts": [{"id": "x", "regions": [first, second]}, {"id": "y", "regions": [other, second]}]},
        "ic/nt2.yaml": {"layouts": [{"id": "x", "regions": [first, second]}]},
    })

    def include(fact_set: str, *ids: str) -> dict:
        return {"file": "parts/nt1.facts.yaml", "fact-set": fact_set, "region-refs": list(ids)}

    sets = {item["id"]: item["regions"] for item in built["parts/nt1.facts.yaml"]["fact-sets"]}
    assert sets == {"records-1": [first, second], "records-2": [other]}  # one content per id in a set
    assert built["ic/nt1.yaml"]["layouts"] == [
        {"id": "x", "regions": [], "include": [include("records-1", "a", "b")]},
        {"id": "y", "regions": [], "include": [include("records-2", "a"), include("records-1", "b")]},
    ]
    assert built["ic/nt2.yaml"]["layouts"] == built["ic/nt1.yaml"]["layouts"][:1]


def test_a_build_writes_the_records_the_checks_read():
    in_place = ic_targets.built_documents(IC_FILES, shared=False)
    built = ic_targets.built_documents(IC_FILES)
    parts = {path: document for path, document in built.items() if path not in in_place}
    assert parts and all(path.startswith("parts/") for path in parts)
    for path, document in in_place.items():
        if not path.startswith("ic/"):
            assert built[path] == document, path
            continue
        assert {**built[path], "layouts": len(built[path]["layouts"])} == {**document, "layouts": len(document["layouts"])}
        for old, new in zip(document["layouts"], built[path]["layouts"]):
            assert {k: v for k, v in new.items() if k not in GROUP_REFS and k != "include"} == {
                k: v for k, v in old.items() if k not in GROUP_REFS and k != "include"}, (path, old["id"])
            # read the generated parts as the loader does: the records in the layout, then each include
            records = {group: list(new.get(group, [])) for group in GROUP_REFS}
            for include in new.get("include", []):
                if include["file"] not in parts:
                    continue
                (facts,) = (item for item in parts[include["file"]]["fact-sets"] if item["id"] == include["fact-set"])
                for group, refs in GROUP_REFS.items():
                    by_id = {record["id"]: record for record in facts.get(group, [])}
                    records[group] += [by_id[name] for name in include.get(refs, [])]
            assert records == {group: old.get(group, []) for group in GROUP_REFS}, (path, old["id"])
            assert [i for i in new.get("include", []) if i["file"] not in parts] == old.get("include", [])
