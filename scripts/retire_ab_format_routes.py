# Copyright (c) 2026 Dennis Liu. All rights reserved.
"""Retire AB format registrations while retaining their firmware declarations.

Run once on the pre-retirement tree. Every edit declares its expected match
count, and the script computes all new file contents before it writes any
file. A second run refuses with RetirementError and writes nothing.
The existing IC formatter owns lock hashes; existing canonical JSON owns bundle hashes.
"""

from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re

from ic_files import Node, YamlDocument, format_tree, replace_all, walk
from ic_files_profile_checks import CANDIDATE_PROFILE_IDS
from v0916_parity_certification import canonical_json_bytes

ROOT = Path(__file__).resolve().parents[1]
IC = ROOT / "profiles/ic-files"
BUNDLE = ROOT / "profiles/built-in/nt51950-ab-merge"
TESTS = "tests/NvtFwCombiner.Bootstrap.Tests"

RETIRED_FORMAT = "desay"
FAMILY_VARIANT_LINES = (
    '      { "memberId": "NT51950", "formatId": "desay", "mapId": "nt51950-ab-merge-512k" },\n',
    '      { "memberId": "NT51950", "formatId": "desay", "mapId": "nt51950-ab-merge-1024k" },\n',
    '      { "memberId": "NT51951", "formatId": "desay", "mapId": "nt51951-ab-merge-1024k" }\n',
)
FAMILY_LAST_VARIANT = (
    '"nt51951-ab-merge-1024k" },\n    ]',
    '"nt51951-ab-merge-1024k" }\n    ]',
)
RETIRED_BINDINGS = (
    "nt51950-ab-merge@nt51950-ab-merge-512k@format=desay",
    "nt51950-ab-merge-cascade@nt51950-ab-merge-1024k@format=desay",
    "nt51951-ab-merge@nt51951-ab-merge-1024k@format=desay",
    "nt51950-ab-merge-desay@nt51950-ab-desay-single-1024k",
    "nt51950-ab-merge-desay@nt51950-ab-desay-cascade-1024k",
    "nt51951-ab-merge-desay@nt51951-ab-desay-1024k",
)
# Declared removal counts. A different count means the inputs are not the
# pre-retirement tree, so the script refuses instead of guessing.
EXPECTED = {
    "profiles rebound to the family hash": 5,
    "manifest entries removed": 2,
    "route selections removed": 3,
    "rule bindings removed": 6,
    "format variants removed": 3,
    "retained definitions": 3,
    "metadata envelopes rebound": 1,
    "inventory routes removed": 3,
    "inventory selections removed": 6,
    "inventory combinations removed": 6,
    "source identities removed": 6,
    "expected route ids removed": 3,
}
BUNDLE_HASH_PINS = (
    "AbMergeFormatVariantProfileTests.cs",
    "Nt51950AbDpRegionTests.cs",
    "AbMergeGoldenRegressionTests.cs",
    "AbMergeAuthoringDefinitionTests.cs",
    "AbDummyDpCompilationTests.cs",
    "CanonicalSourceProjectionBuiltInBundleTests.cs",
    "Nt51950AbMergeCandidateProfileTests.cs",
    "Nt51951AbMergeCandidateProfileTests.cs",
    "IcFiles/IcCatalogCompatibilityTests.FrozenSources.cs",
)
RETIRED_LINE_COUNTS = {
    "IcFiles/RouteSelectionInventory.txt": 6,
    "IcFiles/UnroutedInventory.md": 3,
    "IcFiles/IcContractProjection.Pins.cs": 3,
    "IcFiles/IcContractProjection.NamingPins.cs": 3,
    "IcFiles/IcNamingConsumerDateTests.cs": 3,
}
COUNT_LINES = {
    "IcFiles/IcCatalogCompatibilityTests.cs": (
        ("        Assert.Equal(116, projection.Routes.Sum(", "        Assert.Equal(113, projection.Routes.Sum("),
    ),
    "IcFiles/IcContractProjection.Routes.cs": (
        ("            Assert.Equal(116, observations.Count);", "            Assert.Equal(113, observations.Count);"),
    ),
    "IcFiles/IcNamingConsumerTests.cs": (
        ("        Assert.Equal(116, fixture.Cases.Count);", "        Assert.Equal(113, fixture.Cases.Count);"),
    ),
    "IcFiles/IcRouteDeclarationTests.cs": (
        ("        Assert.Equal(116, fixture.Catalog.PublishedRoutes.Sum(",
         "        Assert.Equal(113, fixture.Catalog.PublishedRoutes.Sum("),
    ),
    "IcFiles/IcRuleRouteComparisonTests.SourceBoundaries.cs": (
        ("        Assert.Equal(6, rows.Count);", "        Assert.Equal(3, rows.Count);"),
    ),
    "IcFiles/IcRuleRouteInventoryTests.cs": (
        ('        Assert.Equal(132, document.RootElement.GetProperty("routes").GetArrayLength());',
         '        Assert.Equal(129, document.RootElement.GetProperty("routes").GetArrayLength());'),
        ('        Assert.Equal(172, document.RootElement.GetProperty("combinations").GetArrayLength());',
         '        Assert.Equal(166, document.RootElement.GetProperty("combinations").GetArrayLength());'),
        ('        Assert.Equal(189, document.RootElement.GetProperty("routes").EnumerateArray()',
         '        Assert.Equal(183, document.RootElement.GetProperty("routes").EnumerateArray()'),
        ("        Assert.Equal(99, IcRuleRouteComparisonFixture.LoadFrozenRoutes().Sum(",
         "        Assert.Equal(96, IcRuleRouteComparisonFixture.LoadFrozenRoutes().Sum("),
        ("        Assert.Equal(206, actual.Length);", "        Assert.Equal(200, actual.Length);"),
        ("        Assert.Equal(116, IcRuleRouteComparisonFixture.LoadRoutes().Sum(",
         "        Assert.Equal(113, IcRuleRouteComparisonFixture.LoadRoutes().Sum("),
        ("        Assert.Equal(38, actual.Length);", "        Assert.Equal(35, actual.Length);"),
    ),
}


class RetirementError(ValueError):
    """The inputs differ from the declared pre-retirement tree; nothing was written."""


def expect(name: str, actual: int, expected: int) -> None:
    if actual != expected:
        raise RetirementError(f"{name}: expected {expected}, found {actual}")


class Plan:
    """New file contents held in memory until every declared check has passed."""

    def __init__(self) -> None:
        self._original: dict[Path, bytes] = {}
        self._updated: dict[Path, bytes] = {}

    def data(self, path: Path) -> bytes:
        if path not in self._original:
            self._original[path] = path.read_bytes()
        return self._updated.get(path, self._original[path])

    def text(self, path: Path) -> str:
        return self.data(path).decode("utf-8")

    def set(self, path: Path, value: str | bytes) -> None:
        self.data(path)
        self._updated[path] = value.encode("utf-8") if isinstance(value, str) else value

    def replace(self, path: Path, old: str, new: str, count: int = 1) -> None:
        text = self.text(path)
        expect(f"{path.name}: matches of {old[:60]!r}", text.count(old), count)
        self.set(path, text.replace(old, new))

    def delete_lines(self, path: Path, lines: tuple[str, ...]) -> None:
        text = self.text(path)
        for line in lines:
            expect(f"{path.name}: exact line {line.strip()[:60]!r}", text.count(line), 1)
            text = text.replace(line, "")
        self.set(path, text)

    def delete_binding_lines(self, path: Path, expected: int) -> None:
        """Delete the lines that name one retired binding as a whole identity."""
        pattern = re.compile(
            "|".join(rf"(?<![\w@=-]){re.escape(binding)}(?![\w@=-])" for binding in RETIRED_BINDINGS)
        )
        lines = self.text(path).splitlines(keepends=True)
        kept = [line for line in lines if not pattern.search(line)]
        expect(f"{path.name}: retired binding lines", len(lines) - len(kept), expected)
        self.set(path, "".join(kept))

    def changes(self) -> dict[Path, tuple[bytes, bytes]]:
        return {
            path: (self._original[path], updated)
            for path, updated in self._updated.items()
            if updated != self._original[path]
        }


def retired(binding: str) -> bool:
    return binding.split("@", 1)[0] in CANDIDATE_PROFILE_IDS or binding.endswith(
        f"@format={RETIRED_FORMAT}"
    )


def json_text(document) -> str:
    return json.dumps(document, indent=2, ensure_ascii=False) + "\n"


def plan_compilation_pins(plan: Plan, log: Path) -> None:
    """Use the existing compiler's diagnostic output, never reimplement its hash."""
    output = log.read_text(encoding="utf-8-sig")
    for ic in ("51950", "51951"):
        name = f"Nt{ic}AbMergeCandidateProfileTests"
        rows = re.findall(
            rf"(?m)^  Failed [^\n]*\.{name}\.CandidateProfileDeclares[^\n]*\n"
            r"  Error Message:\s*\n\s*([0-9a-f]{64})\s*\n",
            output,
        )
        if len(rows) != 1:
            raise ValueError(f"Expected one compiler fingerprint diagnostic for {name}")
        path = ROOT / TESTS / f"{name}.cs"
        changed, count = re.subn(
            r'"[0-9a-f]{64}"(?=,\n\s*composition.CompilationFingerprint)',
            f'"{rows[0]}"',
            plan.text(path),
        )
        if count != 1:
            raise ValueError(f"Expected one compilation fingerprint pin in {name}")
        plan.set(path, changed)


def update_compilation_pins(log: Path) -> None:
    plan = Plan()
    plan_compilation_pins(plan, log)
    replace_all(plan.changes())


def plan_bundle(plan: Plan) -> tuple[dict, str, str]:
    family_path = BUNDLE / "families/nt51950-ab-merge.json"
    old_family_hash = hashlib.sha256(plan.data(family_path)).hexdigest()
    # Leave the recognition definitions and closed physical maps intact. Without
    # a variant, a definition grants neither a configurable choice nor a route.
    plan.delete_lines(family_path, FAMILY_VARIANT_LINES)
    plan.replace(family_path, *FAMILY_LAST_VARIANT)
    family_hash = hashlib.sha256(plan.data(family_path)).hexdigest()
    family = json.loads(plan.text(family_path))
    profiles = sorted((BUNDLE / "profiles").glob("*.json"))
    for path in profiles:
        plan.replace(path, old_family_hash, family_hash)
    expect("profiles rebound to the family hash", len(profiles), EXPECTED["profiles rebound to the family hash"])

    manifest_path = BUNDLE / "profile-bundle.json"
    manifest = json.loads(plan.data(manifest_path))
    old_bundle_hash = manifest["contentHash"]
    candidates = {f"profiles/{name}.json" for name in CANDIDATE_PROFILE_IDS}
    entries = [entry for entry in manifest["entries"] if entry["path"] not in candidates]
    expect("manifest entries removed", len(manifest["entries"]) - len(entries), EXPECTED["manifest entries removed"])
    manifest["entries"] = entries
    for entry in entries:
        if entry["kind"] != "schema":
            entry["contentHash"] = hashlib.sha256(plan.data(BUNDLE / entry["path"])).hexdigest()
    ordered = sorted(
        entries,
        key=lambda entry: tuple(
            entry[key] for key in ("entryId", "kind", "path", "schemaId", "contentHash")
        ),
    )
    manifest["contentHash"] = hashlib.sha256(canonical_json_bytes(ordered)).hexdigest()
    plan.set(manifest_path, json_text(manifest))

    trust_path = ROOT / "profiles/built-in/package-trust-index.json"
    old_trust_hash = hashlib.sha256(plan.data(trust_path)).hexdigest()
    plan.replace(trust_path, old_bundle_hash, manifest["contentHash"])
    trust_hash = hashlib.sha256(plan.data(trust_path)).hexdigest()
    plan.replace(ROOT / "scripts/smoke-release.ps1", old_trust_hash, trust_hash)
    for name in BUNDLE_HASH_PINS:
        plan.replace(ROOT / TESTS / name, old_bundle_hash, manifest["contentHash"])
    return family, old_family_hash, family_hash


def plan_ic_files(plan: Plan, family: dict, old_family_hash: str, family_hash: str) -> list[dict]:
    retained = []
    removed = dict.fromkeys(
        ("route selections removed", "rule bindings removed", "format variants removed", "metadata envelopes rebound"), 0
    )
    for path in [
        IC / "ic/nt51950.yaml",
        IC / "ic/nt51951.yaml",
        *sorted((IC / "catalog").glob("*.yaml")),
        IC / "definitions/field-nt51950-partial-family-ab-event-buffer.yaml",
    ]:
        document = YamlDocument(path, plan.data(path))
        root = document.root.value
        for route in root.get("routes", Node([])).value:
            selections = route.value["selections"]
            kept = [s for s in selections.value if not retired(s.value["binding"].value)]
            removed["route selections removed"] += len(selections.value) - len(kept)
            selections.value = kept
            for _, node in walk(route):
                if (
                    isinstance(node.value, dict)
                    and {"family", "version", "content-hash"} <= node.value.keys()
                    and node.value["family"].value == family["familyId"]
                    and node.value["version"].value == family["familyVersion"]
                ):
                    node.value["content-hash"].value = family_hash
        if "rules" in root:
            for binding in root["rules"].value:
                value = binding.plain()
                if value["id"].split("@", 1)[0] in CANDIDATE_PROFILE_IDS:
                    for link in value["plan-bindings"]:
                        retained.append(
                            {
                                "file": path.relative_to(IC).as_posix(),
                                "binding": value["id"],
                                "layout": link["layout"],
                                "rule": value["rule"],
                                "plan": link["plan"],
                            }
                        )
            kept = [b for b in root["rules"].value if not retired(b.value["id"].value)]
            removed["rule bindings removed"] += len(root["rules"].value) - len(kept)
            root["rules"].value = kept
            for envelope in root.get("metadata-families", Node([])).value:
                if envelope.value.get("source-content-hash", Node(None)).value == old_family_hash:
                    envelope.value["source-content-hash"].value = family_hash
                    envelope.value["document-json"].value = json.dumps(family, separators=(",", ":"))
                    removed["metadata envelopes rebound"] += 1
        for policy in root.get("format-policy", Node([])).value:
            variants = policy.value["variants"]
            kept = [v for v in variants.value if v.value["format"].value != RETIRED_FORMAT]
            removed["format variants removed"] += len(variants.value) - len(kept)
            variants.value = kept
        plan.set(path, document.render())
    for name, actual in removed.items():
        expect(name, actual, EXPECTED[name])
    expect("retained definitions", len(retained), EXPECTED["retained definitions"])
    return retained


def plan_inventories(plan: Plan, retained: list[dict]) -> None:
    path = ROOT / "scripts/ic_files_routes.json"
    inventory = json.loads(plan.data(path))
    inventory["retainedDefinitions"] = retained
    retired_rows = {
        row["id"]
        for row in inventory["routes"]
        if row["selections"] and all(retired(s["binding"]) for s in row["selections"])
    }
    selections = 0
    for row in inventory["routes"]:
        kept = [s for s in row["selections"] if not retired(s["binding"])]
        selections += len(row["selections"]) - len(kept)
        row["selections"] = kept
    routes = [row for row in inventory["routes"] if row["id"] not in retired_rows]
    combinations = [row for row in inventory["combinations"] if not retired(row["binding"])]
    expect("inventory routes removed", len(inventory["routes"]) - len(routes), EXPECTED["inventory routes removed"])
    expect("inventory selections removed", selections, EXPECTED["inventory selections removed"])
    expect(
        "inventory combinations removed",
        len(inventory["combinations"]) - len(combinations),
        EXPECTED["inventory combinations removed"],
    )
    inventory["routes"], inventory["combinations"] = routes, combinations
    plan.set(path, json_text(inventory))

    path = ROOT / "scripts/ic_files_structure_refs.json"
    references = json.loads(plan.data(path))
    identities = [name for name in references["sourceIdentities"] if not retired(name)]
    route_ids = [name for name in references["expectedRouteIds"] if not retired(name.rsplit(":", 1)[-1])]
    expect(
        "source identities removed",
        len(references["sourceIdentities"]) - len(identities),
        EXPECTED["source identities removed"],
    )
    expect(
        "expected route ids removed",
        len(references["expectedRouteIds"]) - len(route_ids),
        EXPECTED["expected route ids removed"],
    )
    references["sourceIdentities"], references["expectedRouteIds"] = identities, route_ids
    plan.set(path, json_text(references))


def plan_test_pins(plan: Plan) -> None:
    tests = ROOT / TESTS
    for name, count in RETIRED_LINE_COUNTS.items():
        plan.delete_binding_lines(tests / name, count)
    for name, lines in COUNT_LINES.items():
        for old, new in lines:
            plan.replace(tests / name, old, new)


def build_plan(compilation_log: Path | None = None) -> Plan:
    plan = Plan()
    family, old_family_hash, family_hash = plan_bundle(plan)
    retained = plan_ic_files(plan, family, old_family_hash, family_hash)
    plan_inventories(plan, retained)
    plan_test_pins(plan)
    if compilation_log is not None:
        plan_compilation_pins(plan, compilation_log)
    return plan


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--compilation-log",
        type=Path,
        help="Detailed candidate-test output containing compiler fingerprints",
    )
    args = parser.parse_args()
    changes = build_plan(args.compilation_log).changes()
    replace_all(changes)
    # With check=False the formatter returns 0 or raises; a raise restores every planned file.
    try:
        return format_tree(IC, ROOT / "scripts/ic_files_refs.json", check=False)
    except BaseException:
        replace_all({path: (new, old) for path, (old, new) in changes.items()})
        raise


if __name__ == "__main__":
    raise SystemExit(main())
