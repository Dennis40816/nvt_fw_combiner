"""Validate the repository's canonical golden evidence inventory."""

from __future__ import annotations

import hashlib
import json
import os
import re
from pathlib import Path, PurePosixPath
from typing import Any

try:
    from scripts.testdata_paths import resolve_testdata_root
except ModuleNotFoundError as error:
    if error.name != "scripts":
        raise
    from testdata_paths import resolve_testdata_root


CANONICAL_ROOT = PurePosixPath("testdata/golden/canonical")
DIAGNOSTICS_ROOT = "testdata/diagnostics/golden-evidence"
DIAGNOSTIC_CTRLRAM_ARTIFACT_ROOT = PurePosixPath(
    "testdata/golden/ctrlram-replace/fixtures/20260717"
)
DIAGNOSTIC_CTRLRAM_INVENTORY = PurePosixPath(
    "testdata/golden/ctrlram-replace/manifest.20260717.json"
)
DIAGNOSTIC_OWNER_HANDOFF_ROOT = PurePosixPath("testdata/golden/owner-handoff")
CANONICAL_RELEASE_ALLOWLIST = PurePosixPath(
    "testdata/golden/release-canonical-v1.json"
)
CANONICAL_RELEASE_SELECTION_SUMMARY = {
    "caseCount": 40,
    "directGoldenCount": 25,
    "directInputEvidenceCount": 3,
    "factScopedAliasCount": 12,
    "artifactDeclarationCount": 177,
    "uniqueArtifactPathCount": 174,
}
CERTIFIED_NT51929_DPCMI_CASE_ID = "nt51929-certified-metadata-inputs-20260904"
# Cases certified before `storage: "private-reference"` existed keep their unchanged manifests. For exactly these
# provenance artifacts the public confidential-reference inventory holds the private disposition by size and SHA-256.
# Every other artifact must declare `storage: "private-reference"` itself, so a new case cannot pass without its file.
CERTIFIED_IMPLICIT_PRIVATE_ARTIFACTS: dict[str, frozenset[str]] = {
    "nt51951-fw200-cascade2-auto-prj-599-20260731": frozenset({"postbuild-script-reference"}),
}
CERTIFIED_NT51929_DPCMI_RANGE = (0x401A, 0x401D)
CERTIFIED_NT51929_DPCMI_BYTES = bytes.fromhex("5F0912")
CAPABILITY_POLICY = PurePosixPath("docs/contracts/canonical-capability-policy-v1.json")
ROOT_FILES = {PurePosixPath("README.md"), PurePosixPath("manifest.json")}
LEGACY_GOLDEN_ROOTS = {
    PurePosixPath("testdata/golden/ab-merge"),
    PurePosixPath("testdata/golden/standard-merge-gen-flash"),
}
RETIRED_ACTIVE_CTRLRAM_PATHS = {
    PurePosixPath("testdata/golden/ctrlram-replace/manifest.json"),
    PurePosixPath("testdata/golden/ctrlram-replace/manifest.template.json"),
    PurePosixPath("testdata/golden/ctrlram-replace/fixtures/20260705"),
    PurePosixPath("testdata/golden/ctrlram-replace/fixtures/derived"),
}
ALLOWED_WORKFLOWS = {
    "ab-merge",
    "ctrlram-replace",
    "dp-replace",
    "standard-merge",
}
ROLE_DIRECTORIES = {
    "expected": "expected",
    "input": "inputs",
    "provenance": "provenance",
}
IC_PATTERN = re.compile(r"NT519[0-9]{2}(?:[A-Z]{2})?\Z")
SLUG_PATTERN = re.compile(r"[a-z0-9][a-z0-9.-]*\Z")
TOPOLOGY_PATTERN = re.compile(r"(?:single|cascade-[1-9][0-9]*|topology-unscoped)\Z")
SHA256_PATTERN = re.compile(r"[0-9a-f]{64}\Z")
HEX_OFFSET_PATTERN = re.compile(r"0x[0-9A-Fa-f]+\Z")
TEST_DISPOSITION_KINDS = {
    "direct-full-output",
    "allowed-byte-difference",
    "artifact-integrity-route-blocked",
    "input-only-evidence",
    "fact-scoped-alias",
}
ROUTE_EVIDENCE_KINDS = {
    "approved-alias",
    "contract-only",
    "direct-golden",
    "synthetic-oracle",
}
ROUTE_EVIDENCE_COMMON_KEYS = {
    "capabilityFingerprint",
    "evidenceId",
    "kind",
    "routeId",
}
ALLOWED_DIFFERENCE_RUNNER_TOKEN = (
    "CanonicalGoldenTestData.AssertAllowedByteDifferences("
)


def _is_link_or_junction(path: Path) -> bool:
    is_junction = getattr(path, "is_junction", None)
    return path.is_symlink() or (is_junction is not None and is_junction())


def _read_confined_file(
    path: Path, confined_root: Path, label: str, errors: list[str]
) -> bytes | None:
    try:
        relative_path = path.relative_to(confined_root)
        resolved_root = confined_root.resolve(strict=True)
    except (OSError, ValueError) as error:
        errors.append(f"cannot resolve {label} root {confined_root}: {error}")
        return None
    current = confined_root
    if _is_link_or_junction(current):
        errors.append(f"{label} root cannot be a symlink: {confined_root}")
        return None
    for part in relative_path.parts:
        current /= part
        if _is_link_or_junction(current):
            errors.append(f"{label} path cannot contain a symlink: {current}")
            return None
    try:
        resolved_path = path.resolve(strict=True)
    except OSError as error:
        errors.append(f"cannot resolve {label} {path}: {error}")
        return None
    if resolved_root not in resolved_path.parents or not resolved_path.is_file():
        errors.append(f"{label} escaped its confined root or is not a file: {path}")
        return None
    try:
        return resolved_path.read_bytes()
    except OSError as error:
        errors.append(f"cannot read {label} {path}: {error}")
        return None


def _load_object(
    path: Path, confined_root: Path, label: str, errors: list[str]
) -> dict[str, Any] | None:
    payload = _read_confined_file(path, confined_root, label, errors)
    if payload is None:
        return None
    try:
        value = json.loads(payload.decode("utf-8"))
    except (UnicodeDecodeError, json.JSONDecodeError) as error:
        errors.append(f"invalid JSON in {label} {path}: {error}")
        return None
    if not isinstance(value, dict):
        errors.append(f"{label} must be a JSON object: {path}")
        return None
    return value


def _relative_path(
    value: object, label: str, errors: list[str]
) -> PurePosixPath | None:
    if not isinstance(value, str) or not value:
        errors.append(f"{label} must be a non-empty relative path")
        return None
    path = PurePosixPath(value)
    if (
        path.is_absolute()
        or ".." in path.parts
        or "\\" in value
        or (path.parts and ":" in path.parts[0])
        or str(path) != value
    ):
        errors.append(f"{label} is not a normalized confined path: {value}")
        return None
    return path


def _required_string(
    document: dict[str, Any], key: str, label: str, errors: list[str]
) -> str | None:
    value = document.get(key)
    if not isinstance(value, str) or not value:
        errors.append(f"{label} must contain non-empty string {key}")
        return None
    return value


def _validate_test_evidence_refs(
    repository_root: Path,
    value: object,
    label: str,
    errors: list[str],
) -> None:
    if (
        not isinstance(value, list)
        or not value
        or not all(isinstance(item, str) and item for item in value)
    ):
        errors.append(f"{label} must be a non-empty string array")
        return
    if len(set(value)) != len(value):
        errors.append(f"{label} cannot contain duplicate references")
    for index, reference in enumerate(value):
        path_text, separator, symbol = reference.partition("#")
        reference_label = f"{label}[{index}]"
        path = _relative_path(path_text, reference_label, errors)
        if separator != "#" or not symbol:
            errors.append(f"{reference_label} must use tests/path#test-symbol")
            continue
        if path is None:
            continue
        if (
            not path.parts
            or path.parts[0] != "tests"
            or path.suffix not in {".cs", ".py"}
        ):
            errors.append(
                f"{reference_label} must identify a C# or Python test below tests/"
            )
            continue
        payload = _read_confined_file(
            repository_root / Path(path),
            repository_root,
            "canonical disposition evidence",
            errors,
        )
        if payload is None:
            continue
        try:
            source = payload.decode("utf-8")
        except UnicodeDecodeError as error:
            errors.append(f"cannot decode {reference_label}: {error}")
            continue
        if symbol not in source:
            errors.append(
                f"{reference_label} test symbol is not present in {path}: {symbol}"
            )


def _validate_single_test_reference(
    repository_root: Path,
    value: object,
    label: str,
    errors: list[str],
) -> None:
    _validate_test_evidence_refs(repository_root, [value], label, errors)


def _validate_repository_file_reference(
    repository_root: Path,
    value: object,
    label: str,
    errors: list[str],
) -> None:
    if not isinstance(value, str) or not value:
        errors.append(f"{label} must be a non-empty repository file reference")
        return
    path_text, separator, locator = value.partition("#")
    if separator and not locator:
        errors.append(f"{label} cannot contain an empty locator")
    path = _relative_path(path_text, label, errors)
    if path is None:
        return
    _read_confined_file(
        repository_root / Path(path),
        repository_root,
        label,
        errors,
    )


def _validate_synthetic_hash_binding(
    repository_root: Path,
    test_reference: object,
    expected_sha256: object,
    label: str,
    errors: list[str],
) -> None:
    """Bind a declared synthetic hash to its executable test source.

    Structure validation deliberately does not execute .NET. Requiring the exact
    lowercase hash literal in the already-resolved test source still makes a
    manifest-only hash edit fail closed and leaves execution to the normal test
    gate.
    """
    if (
        not isinstance(test_reference, str)
        or not isinstance(expected_sha256, str)
        or SHA256_PATTERN.fullmatch(expected_sha256) is None
    ):
        return
    path_text, separator, symbol = test_reference.partition("#")
    path = _relative_path(path_text, f"{label}.testReference", errors)
    if separator != "#" or not symbol or path is None:
        return
    payload = _read_confined_file(
        repository_root / Path(path),
        repository_root,
        f"{label} synthetic test source",
        errors,
    )
    if payload is None:
        return
    try:
        source = payload.decode("utf-8")
    except UnicodeDecodeError as error:
        errors.append(f"cannot decode {label}.testReference: {error}")
        return
    if expected_sha256 not in source:
        errors.append(
            f"{label}.expectedSha256 must appear as an exact literal in its "
            f"referenced test source: {path}#{symbol}"
        )


def _load_policy_route_evidence(
    repository_root: Path,
    errors: list[str],
) -> dict[str, tuple[str, str, str]]:
    policy = _load_object(
        repository_root / Path(CAPABILITY_POLICY),
        repository_root,
        "canonical capability policy",
        errors,
    )
    if policy is None:
        return {}
    routes = policy.get("routes")
    if not isinstance(routes, list) or not routes:
        errors.append(
            "canonical capability policy must contain a non-empty routes array"
        )
        return {}

    result: dict[str, tuple[str, str, str]] = {}
    route_identities: set[tuple[str, str]] = set()
    for index, route in enumerate(routes):
        label = f"canonical capability policy routes[{index}]"
        if not isinstance(route, dict):
            errors.append(f"{label} must be an object")
            continue
        route_id = _required_string(route, "routeId", label, errors)
        fingerprint = _required_string(route, "capabilityFingerprint", label, errors)
        evidence = route.get("evidence")
        if not isinstance(evidence, dict):
            errors.append(f"{label}.evidence must be an object")
            continue
        evidence_id = _required_string(
            evidence, "decisionId", f"{label}.evidence", errors
        )
        evidence_route_id = _required_string(
            evidence, "routeId", f"{label}.evidence", errors
        )
        evidence_fingerprint = _required_string(
            evidence, "capabilityFingerprint", f"{label}.evidence", errors
        )
        kind = _required_string(evidence, "value", f"{label}.evidence", errors)
        if fingerprint is not None and SHA256_PATTERN.fullmatch(fingerprint) is None:
            errors.append(f"{label}.capabilityFingerprint must be a lowercase SHA-256")
        if kind is not None and kind not in ROUTE_EVIDENCE_KINDS:
            errors.append(f"{label}.evidence has unsupported value: {kind}")
        if route_id is not None and evidence_route_id != route_id:
            errors.append(f"{label}.evidence.routeId must match its routeId")
        if fingerprint is not None and evidence_fingerprint != fingerprint:
            errors.append(
                f"{label}.evidence.capabilityFingerprint must match its route fingerprint"
            )
        if route_id is not None and fingerprint is not None:
            identity = (route_id, fingerprint)
            if identity in route_identities:
                errors.append(
                    "duplicate canonical capability policy route identity: "
                    f"{route_id} / {fingerprint}"
                )
            route_identities.add(identity)
        if None in (evidence_id, route_id, fingerprint, kind):
            continue
        if evidence_id in result:
            errors.append(
                f"duplicate canonical capability policy evidence decisionId: {evidence_id}"
            )
            continue
        result[evidence_id] = (route_id, fingerprint, kind)
    return result


def _validate_expected_view(
    canonical_root: Path,
    case: dict[str, Any],
    case_directory: PurePosixPath,
    value: object,
    label: str,
    errors: list[str],
) -> None:
    if not isinstance(value, dict):
        errors.append(f"{label} must be an object")
        return
    expected_keys = {"artifactId", "start", "length", "sha256"}
    if set(value) != expected_keys:
        errors.append(f"{label} keys must be exactly {sorted(expected_keys)}")

    artifact_id = _required_string(value, "artifactId", label, errors)
    start = value.get("start")
    length = value.get("length")
    if type(start) is not int or start < 0:
        errors.append(f"{label}.start must be a non-negative integer")
    if type(length) is not int or length <= 0:
        errors.append(f"{label}.length must be a positive integer")
    expected_sha = value.get("sha256")
    if (
        not isinstance(expected_sha, str)
        or SHA256_PATTERN.fullmatch(expected_sha) is None
    ):
        errors.append(f"{label}.sha256 must be a lowercase SHA-256")

    artifacts = case.get("artifacts")
    if artifact_id is None or not isinstance(artifacts, list):
        return
    matches = [
        artifact
        for artifact in artifacts
        if isinstance(artifact, dict) and artifact.get("artifactId") == artifact_id
    ]
    if len(matches) != 1:
        errors.append(
            f"{label}.artifactId must identify exactly one artifact in case "
            f"{case.get('caseId')}: {artifact_id}"
        )
        return
    artifact = matches[0]
    if artifact.get("role") != "expected":
        errors.append(f"{label}.artifactId must identify an expected artifact")
    relative_path = _relative_path(
        artifact.get("path"), f"{label}.artifact.path", errors
    )
    if relative_path is None:
        return
    expected_parent = case_directory / "expected"
    if (
        len(relative_path.parts) <= len(expected_parent.parts)
        or relative_path.parts[: len(expected_parent.parts)] != expected_parent.parts
    ):
        errors.append(
            f"{label}.artifact path must stay below {expected_parent}: {relative_path}"
        )
        return
    payload = _read_confined_file(
        canonical_root / Path(relative_path),
        canonical_root,
        f"{label} canonical payload",
        errors,
    )
    if payload is None or type(start) is not int or type(length) is not int:
        return
    if start < 0 or length <= 0 or start > len(payload) - length:
        errors.append(
            f"{label} [{start}, {start + length}) exceeds artifact size {len(payload)}"
        )
        return
    actual_sha = hashlib.sha256(payload[start : start + length]).hexdigest()
    if isinstance(expected_sha, str) and expected_sha != actual_sha:
        errors.append(
            f"{label} SHA-256 mismatch: expected {expected_sha}, actual {actual_sha}"
        )


def _validate_route_evidence(
    repository_root: Path,
    canonical_root: Path,
    value: object,
    cases_by_id: dict[str, tuple[dict[str, Any], PurePosixPath]],
    policy_evidence_by_id: dict[str, tuple[str, str, str]],
    errors: list[str],
) -> None:
    if not isinstance(value, list) or not value:
        errors.append("canonical manifest must contain a non-empty routeEvidence array")
        if policy_evidence_by_id:
            errors.append(
                "canonical route evidence is missing capability-policy evidenceIds: "
                + ", ".join(sorted(policy_evidence_by_id))
            )
        return

    evidence_ids: set[str] = set()
    route_identities: dict[tuple[str, str], dict[str, Any]] = {}
    aliases: list[tuple[dict[str, Any], str]] = []
    for index, evidence in enumerate(value):
        label = f"canonical routeEvidence[{index}]"
        if not isinstance(evidence, dict):
            errors.append(f"{label} must be an object")
            continue
        evidence_id = _required_string(evidence, "evidenceId", label, errors)
        kind = _required_string(evidence, "kind", label, errors)
        route_id = _required_string(evidence, "routeId", label, errors)
        fingerprint = _required_string(evidence, "capabilityFingerprint", label, errors)
        if evidence_id is not None:
            if evidence_id in evidence_ids:
                errors.append(f"duplicate canonical route evidenceId: {evidence_id}")
            evidence_ids.add(evidence_id)
            policy_identity = policy_evidence_by_id.get(evidence_id)
            if policy_identity is None:
                errors.append(
                    "canonical route evidence is extra or has an unknown evidenceId: "
                    f"{evidence_id}"
                )
            else:
                expected_route_id, expected_fingerprint, expected_kind = policy_identity
                if route_id != expected_route_id:
                    errors.append(
                        f"canonical route evidence {evidence_id} routeId does not match "
                        f"capability policy: expected {expected_route_id}, actual {route_id}"
                    )
                if fingerprint != expected_fingerprint:
                    errors.append(
                        f"canonical route evidence {evidence_id} capabilityFingerprint "
                        "does not match capability policy: "
                        f"expected {expected_fingerprint}, actual {fingerprint}"
                    )
                if kind != expected_kind:
                    errors.append(
                        f"canonical route evidence {evidence_id} kind does not match "
                        f"capability policy: expected {expected_kind}, actual {kind}"
                    )
        if kind not in ROUTE_EVIDENCE_KINDS:
            errors.append(f"{label} has unsupported kind: {kind}")
            continue
        if fingerprint is not None and SHA256_PATTERN.fullmatch(fingerprint) is None:
            errors.append(f"{label}.capabilityFingerprint must be a lowercase SHA-256")
        if route_id is not None and fingerprint is not None:
            identity = (route_id, fingerprint)
            if identity in route_identities:
                errors.append(
                    "duplicate canonical route evidence identity: "
                    f"{route_id} / {fingerprint}"
                )
            else:
                route_identities[identity] = evidence

        if kind == "direct-golden":
            allowed_keys = ROUTE_EVIDENCE_COMMON_KEYS | {
                "caseId",
                "expectedView",
                "testReference",
            }
            required_keys = allowed_keys - {"expectedView"}
            if not required_keys.issubset(evidence) or not set(evidence).issubset(
                allowed_keys
            ):
                errors.append(
                    f"{label} direct-golden keys must be exactly "
                    f"{sorted(required_keys)} plus optional expectedView"
                )
            _validate_single_test_reference(
                repository_root,
                evidence.get("testReference"),
                f"{label}.testReference",
                errors,
            )
            case_id = _required_string(evidence, "caseId", label, errors)
            case_record = cases_by_id.get(case_id or "")
            if case_record is None:
                errors.append(
                    f"{label}.caseId does not identify a canonical case: {case_id}"
                )
            else:
                case, case_directory = case_record
                if case.get("directGolden") is not True:
                    errors.append(
                        f"{label}.caseId must identify a direct golden case: {case_id}"
                    )
                if "expectedView" in evidence:
                    _validate_expected_view(
                        canonical_root,
                        case,
                        case_directory,
                        evidence.get("expectedView"),
                        f"{label}.expectedView",
                        errors,
                    )
        elif kind == "approved-alias":
            expected_keys = ROUTE_EVIDENCE_COMMON_KEYS | {
                "caseId",
                "factScopeIds",
                "sourceCapabilityFingerprint",
                "sourceRouteId",
                "testReference",
            }
            if set(evidence) != expected_keys:
                errors.append(
                    f"{label} approved-alias keys must be exactly "
                    f"{sorted(expected_keys)}"
                )
            _validate_single_test_reference(
                repository_root,
                evidence.get("testReference"),
                f"{label}.testReference",
                errors,
            )
            source_route_id = _required_string(evidence, "sourceRouteId", label, errors)
            source_fingerprint = _required_string(
                evidence, "sourceCapabilityFingerprint", label, errors
            )
            if (
                source_fingerprint is not None
                and SHA256_PATTERN.fullmatch(source_fingerprint) is None
            ):
                errors.append(
                    f"{label}.sourceCapabilityFingerprint must be a lowercase SHA-256"
                )
            if route_id is not None and route_id == source_route_id:
                errors.append(
                    f"{label} cannot alias another fingerprint of the same routeId"
                )
            fact_scope_ids = evidence.get("factScopeIds")
            if (
                not isinstance(fact_scope_ids, list)
                or not fact_scope_ids
                or not all(isinstance(item, str) and item for item in fact_scope_ids)
            ):
                errors.append(f"{label}.factScopeIds must be a non-empty string array")
            elif len(set(fact_scope_ids)) != len(fact_scope_ids):
                errors.append(f"{label}.factScopeIds cannot contain duplicates")
            case_id = _required_string(evidence, "caseId", label, errors)
            case_record = cases_by_id.get(case_id or "")
            if case_record is None:
                errors.append(
                    f"{label}.caseId does not identify a canonical case: {case_id}"
                )
            else:
                case, _ = case_record
                if (
                    case.get("directGolden") is not False
                    or case.get("directEvidence", False) is not False
                    or not isinstance(case.get("alias"), dict)
                ):
                    errors.append(
                        f"{label}.caseId must identify a canonical alias case: "
                        f"{case_id}"
                    )
            aliases.append((evidence, label))
        elif kind == "synthetic-oracle":
            expected_keys = ROUTE_EVIDENCE_COMMON_KEYS | {
                "expectedSha256",
                "oracleReference",
                "testReference",
            }
            if set(evidence) != expected_keys:
                errors.append(
                    f"{label} synthetic-oracle keys must be exactly "
                    f"{sorted(expected_keys)}"
                )
            _validate_repository_file_reference(
                repository_root,
                evidence.get("oracleReference"),
                f"{label}.oracleReference",
                errors,
            )
            expected_sha = evidence.get("expectedSha256")
            if (
                not isinstance(expected_sha, str)
                or SHA256_PATTERN.fullmatch(expected_sha) is None
            ):
                errors.append(f"{label}.expectedSha256 must be a lowercase SHA-256")
            _validate_single_test_reference(
                repository_root,
                evidence.get("testReference"),
                f"{label}.testReference",
                errors,
            )
            _validate_synthetic_hash_binding(
                repository_root,
                evidence.get("testReference"),
                expected_sha,
                label,
                errors,
            )
        else:
            has_test = "testReference" in evidence
            has_contract = "contractReference" in evidence
            expected_keys = ROUTE_EVIDENCE_COMMON_KEYS | (
                {"testReference"} if has_test else {"contractReference"}
            )
            if has_test == has_contract or set(evidence) != expected_keys:
                errors.append(
                    f"{label} contract-only must contain exactly one of "
                    "testReference or contractReference and no other fields"
                )
            if has_test:
                _validate_single_test_reference(
                    repository_root,
                    evidence.get("testReference"),
                    f"{label}.testReference",
                    errors,
                )
            elif has_contract:
                _validate_repository_file_reference(
                    repository_root,
                    evidence.get("contractReference"),
                    f"{label}.contractReference",
                    errors,
                )

    for evidence, label in aliases:
        source_identity = (
            evidence.get("sourceRouteId"),
            evidence.get("sourceCapabilityFingerprint"),
        )
        source = route_identities.get(source_identity)
        if source is None:
            errors.append(
                f"{label} source route evidence is missing or stale: "
                f"{source_identity[0]} / {source_identity[1]}"
            )
            continue
        if source.get("kind") != "direct-golden":
            errors.append(f"{label} source route evidence must be direct-golden")
            continue
        case_record = cases_by_id.get(str(evidence.get("caseId", "")))
        if case_record is None:
            continue
        alias_case, _ = case_record
        alias = alias_case.get("alias")
        fact_scope = alias.get("factScope") if isinstance(alias, dict) else None
        fact_scope_ids = evidence.get("factScopeIds")
        if isinstance(fact_scope, list) and isinstance(fact_scope_ids, list):
            case_id = str(evidence.get("caseId", ""))
            declared_fact_ids = {
                f"{case_id}:fact-{index}" for index in range(1, len(fact_scope) + 1)
            }
            for fact_scope_id in fact_scope_ids:
                if (
                    isinstance(fact_scope_id, str)
                    and fact_scope_id not in declared_fact_ids
                ):
                    errors.append(
                        f"{label}.factScopeIds contains an unknown or wrong-case "
                        f"fact id: {fact_scope_id}; expected one of "
                        f"{sorted(declared_fact_ids)}"
                    )
        if isinstance(alias, dict) and alias.get("sourceCaseId") != source.get(
            "caseId"
        ):
            errors.append(
                f"{label} canonical alias sourceCaseId must match the source "
                f"route evidence caseId {source.get('caseId')}"
            )

    missing_evidence_ids = sorted(policy_evidence_by_id.keys() - evidence_ids)
    if missing_evidence_ids:
        errors.append(
            "canonical route evidence is missing capability-policy evidenceIds: "
            + ", ".join(missing_evidence_ids)
        )


def _validate_allowed_difference_contract(
    case: dict[str, Any],
    property_name: object,
    expected_size: int | None,
    label: str,
    errors: list[str],
) -> None:
    if not isinstance(property_name, str) or not property_name:
        errors.append(f"{label}.differenceContractProperty must be a non-empty string")
        return
    contract = case.get(property_name)
    if not isinstance(contract, dict):
        errors.append(
            f"{label}.differenceContractProperty must reference a case-local object: "
            f"{property_name}"
        )
        return
    if contract.get("addressSpaceId") != "output-image":
        errors.append(
            f"{label} difference contract must declare addressSpaceId output-image"
        )
    ranges = contract.get("allowedDifferenceRanges")
    if not isinstance(ranges, list) or not ranges:
        errors.append(
            f"{label} difference contract must contain allowedDifferenceRanges"
        )
        return
    previous_end = -1
    for index, item in enumerate(ranges):
        range_label = f"{label} difference ranges[{index}]"
        if not isinstance(item, dict):
            errors.append(f"{range_label} must be an object")
            continue
        start_text = item.get("start")
        end_text = item.get("endExclusive")
        classification = item.get("classification")
        if not isinstance(classification, str) or not classification:
            errors.append(f"{range_label} must contain a classification")
        if (
            not isinstance(start_text, str)
            or HEX_OFFSET_PATTERN.fullmatch(start_text) is None
        ):
            errors.append(f"{range_label}.start must be a hexadecimal string")
            continue
        if (
            not isinstance(end_text, str)
            or HEX_OFFSET_PATTERN.fullmatch(end_text) is None
        ):
            errors.append(f"{range_label}.endExclusive must be a hexadecimal string")
            continue
        start = int(start_text, 16)
        end_exclusive = int(end_text, 16)
        if start >= end_exclusive:
            errors.append(f"{range_label} must be a non-empty half-open range")
        if start < previous_end:
            errors.append(f"{range_label} must be sorted and non-overlapping")
        if expected_size is not None and end_exclusive > expected_size:
            errors.append(f"{range_label} exceeds expected output size {expected_size}")
        previous_end = max(previous_end, end_exclusive)


def _validate_allowed_difference_runner_refs(
    repository_root: Path,
    value: object,
    label: str,
    errors: list[str],
) -> None:
    if not isinstance(value, list):
        return
    for index, reference in enumerate(value):
        if not isinstance(reference, str):
            continue
        path_text, separator, symbol = reference.partition("#")
        if separator != "#" or not symbol:
            continue
        path = PurePosixPath(path_text)
        if path.is_absolute() or ".." in path.parts:
            continue
        payload = _read_confined_file(
            repository_root / Path(path),
            repository_root,
            "canonical allowed-difference runner",
            errors,
        )
        if payload is None:
            continue
        try:
            source = payload.decode("utf-8")
        except UnicodeDecodeError:
            continue
        symbol_start = source.find(symbol)
        if symbol_start < 0:
            continue
        next_test = source.find("\n    /// <summary>", symbol_start + len(symbol))
        symbol_section = source[
            symbol_start : next_test if next_test >= 0 else len(source)
        ]
        if ALLOWED_DIFFERENCE_RUNNER_TOKEN not in symbol_section:
            errors.append(
                f"{label}[{index}] allowed-difference runner must consume the "
                "case-local typed ranges via "
                f"{ALLOWED_DIFFERENCE_RUNNER_TOKEN[:-1]}"
            )


def _validate_test_disposition(
    repository_root: Path,
    case: dict[str, Any],
    direct: bool,
    direct_evidence: bool,
    roles: list[str],
    expected_size: int | None,
    label: str,
    errors: list[str],
) -> None:
    disposition = case.get("testDisposition")
    if not isinstance(disposition, dict):
        errors.append(f"{label} must declare exactly one testDisposition object")
        return
    kind = disposition.get("kind")
    if kind not in TEST_DISPOSITION_KINDS:
        errors.append(f"{label}.testDisposition has unsupported kind: {kind}")
        return
    expected_keys = {"kind", "evidenceRefs"}
    if kind == "allowed-byte-difference":
        expected_keys.add("differenceContractProperty")
    elif kind == "artifact-integrity-route-blocked":
        expected_keys.add("routeBlockingEvidenceRefs")
    if set(disposition) != expected_keys:
        errors.append(
            f"{label}.testDisposition keys must be exactly {sorted(expected_keys)}"
        )
    _validate_test_evidence_refs(
        repository_root,
        disposition.get("evidenceRefs"),
        f"{label}.testDisposition.evidenceRefs",
        errors,
    )

    expected_count = roles.count("expected")
    if kind in {
        "direct-full-output",
        "allowed-byte-difference",
        "artifact-integrity-route-blocked",
    }:
        if not direct or direct_evidence or expected_count != 1:
            errors.append(
                f"{label} {kind} disposition requires directGolden=true and exactly one expected artifact"
            )
    elif kind == "input-only-evidence":
        if (
            direct
            or not direct_evidence
            or case.get("directEvidence") is not True
            or expected_count != 0
        ):
            errors.append(
                f"{label} input-only-evidence disposition requires an explicit directEvidence=true with no expected artifact"
            )
    elif kind == "fact-scoped-alias":
        if direct or direct_evidence or roles:
            errors.append(
                f"{label} fact-scoped-alias disposition requires an artifact-free alias case"
            )

    if kind == "allowed-byte-difference":
        _validate_allowed_difference_contract(
            case,
            disposition.get("differenceContractProperty"),
            expected_size,
            f"{label}.testDisposition",
            errors,
        )
        _validate_allowed_difference_runner_refs(
            repository_root,
            disposition.get("evidenceRefs"),
            f"{label}.testDisposition.evidenceRefs",
            errors,
        )
    elif kind == "artifact-integrity-route-blocked":
        _validate_test_evidence_refs(
            repository_root,
            disposition.get("routeBlockingEvidenceRefs"),
            f"{label}.testDisposition.routeBlockingEvidenceRefs",
            errors,
        )


def _validate_certified_nt51929_dpcmi_input_evidence(
    canonical_root: Path,
    case: dict[str, Any],
    roles: list[str],
    label: str,
    errors: list[str],
) -> None:
    """Validate the one owner-certified storage observation without adding a runtime decoder."""
    if case.get("caseId") != CERTIFIED_NT51929_DPCMI_CASE_ID:
        return

    if case.get("directGolden") is not False or case.get("directEvidence") is not True:
        errors.append(f"{label} must remain directEvidence=true and directGolden=false")
    disposition = case.get("testDisposition")
    if not isinstance(disposition, dict) or disposition.get("kind") != "input-only-evidence":
        errors.append(f"{label} must remain input-only evidence")
    if not roles or any(role != "input" for role in roles):
        errors.append(f"{label} must declare only non-empty input artifacts")
    if "alias" in case:
        errors.append(f"{label} cannot declare an alias")

    observation = case.get("certifiedDpcmiObservation")
    expected_observation = {
        "contractReference": "src/NvtFwCombiner.Application/Metadata/DpcmiMetadataProjector.cs#DpcmiMetadataContract",
        "addressSpaceId": "cmd1-page0",
        "range": {"start": "0x401A", "endExclusive": "0x401D"},
        "bytesHex": "5F0912",
        "dpMajor": 9,
        "dpMinor": 1,
        "jira": 607,
        "legacyCompactEvidence": {
            "range": {"start": "0x66", "endExclusive": "0x69"},
            "authority": "legacy-evidence-only",
        },
    }
    if observation != expected_observation:
        errors.append(f"{label} certified DPCMI observation differs from the approved contract")

    artifacts = case.get("artifacts")
    if not isinstance(artifacts, list) or len(artifacts) != 2:
        errors.append(f"{label} must declare exactly two certified input observations")
        return
    expected_artifacts = {
        "initial-code-observation": "5ccf5802511635dbed73fc8043acb0021ed379568e8479028b640dda5ec2b02a",
        "flashcode-observation": "69fa975a9883db2494d2c2cf5dce05507573c9a753efb6f62589fa3acded68d4",
    }
    for artifact in artifacts:
        if not isinstance(artifact, dict):
            continue
        artifact_id = artifact.get("artifactId")
        if (
            artifact.get("role") != "input"
            or artifact.get("size") != 524288
            or artifact.get("sha256") != expected_artifacts.get(artifact_id)
        ):
            errors.append(f"{label} has an unapproved certified input declaration")
            continue
        artifact_path = _relative_path(artifact.get("path"), label, errors)
        if artifact_path is None:
            continue
        payload = _read_confined_file(
            canonical_root / Path(artifact_path),
            canonical_root,
            "certified NT51929 DPCMI input",
            errors,
        )
        if payload is not None and payload[
            CERTIFIED_NT51929_DPCMI_RANGE[0] : CERTIFIED_NT51929_DPCMI_RANGE[1]
        ] != CERTIFIED_NT51929_DPCMI_BYTES:
            errors.append(
                f"{label} DPCMI CMD1 Page 0 [0x401A,0x401D) bytes must be 5F0912"
            )


def _case_directory(
    case: dict[str, Any], label: str, errors: list[str]
) -> PurePosixPath | None:
    ic = _required_string(case, "ic", label, errors)
    workflow = _required_string(case, "workflow", label, errors)
    variant = _required_string(case, "variantOrVersion", label, errors)
    topology = _required_string(case, "topology", label, errors)
    case_id = _required_string(case, "caseId", label, errors)
    if None in (ic, workflow, variant, topology, case_id):
        return None
    if IC_PATTERN.fullmatch(ic) is None:
        errors.append(f"{label} has invalid IC id: {ic}")
    if workflow not in ALLOWED_WORKFLOWS:
        errors.append(f"{label} has unsupported workflow: {workflow}")
    for field, value in (("variantOrVersion", variant), ("caseId", case_id)):
        if SLUG_PATTERN.fullmatch(value) is None:
            errors.append(f"{label} has invalid {field} slug: {value}")
    if TOPOLOGY_PATTERN.fullmatch(topology) is None:
        errors.append(f"{label} has invalid topology: {topology}")
    return PurePosixPath(ic, workflow, variant, topology, case_id)


def _read_private_reference(sha256: str, errors: list[str]) -> bytes | None:
    """Resolve private provenance by digest without exposing its source bytes."""
    configured_root = os.environ.get("NVT_PRIVATE_ASSETS", "").strip()
    if not configured_root:
        return None
    root = Path(configured_root) / "nfc/references"
    inventory = _read_confined_file(root / "SHA256SUMS", root, "private reference inventory", errors)
    if inventory is None:
        return None
    try:
        lines = inventory.decode("utf-8").splitlines()
    except UnicodeDecodeError:
        errors.append("private reference inventory must be UTF-8")
        return None
    for line in lines:
        if line[:66] != sha256 + "  ":
            continue
        relative_path = _relative_path(line[66:], "private reference path", errors)
        if relative_path is None:
            return None
        payload = _read_confined_file(root / Path(relative_path), root, "private reference", errors)
        if payload is not None and hashlib.sha256(payload).hexdigest() != sha256:
            errors.append("private reference SHA-256 mismatch")
        return payload
    errors.append("SHA-256 was not found in the private reference inventory")
    return None


def _validate_artifact(
    canonical_root: Path,
    case_directory: PurePosixPath,
    artifact: object,
    label: str,
    declared_files: set[PurePosixPath],
    artifact_ids: set[str],
    roles: list[str],
    errors: list[str],
    *,
    requires_legacy_paths: bool = True,
    approved_intake_source: bool = False,
    private_reference_identities: frozenset[tuple[str, int]] = frozenset(),
    implicit_private_artifact_ids: frozenset[str] = frozenset(),
) -> None:
    if not isinstance(artifact, dict):
        errors.append(f"{label} must be an object")
        return
    artifact_id = _required_string(artifact, "artifactId", label, errors)
    role = _required_string(artifact, "role", label, errors)
    relative_path = _relative_path(artifact.get("path"), f"{label}.path", errors)
    if artifact_id is not None:
        if artifact_id in artifact_ids:
            errors.append(f"duplicate artifactId in {label}: {artifact_id}")
        artifact_ids.add(artifact_id)
    if role is not None:
        roles.append(role)
        if role not in ROLE_DIRECTORIES:
            errors.append(f"{label} has unsupported role: {role}")
    if relative_path is None:
        return
    if relative_path.suffix.casefold() == ".bin":
        case_ic = case_directory.parts[0]
        ic_digits = case_ic.removeprefix("NT")
        if ic_digits.casefold() not in relative_path.name.casefold():
            errors.append(
                f"{label} canonical BIN filename must identify case IC "
                f"{case_ic}: {relative_path.name}"
            )
    expected_parent = case_directory / ROLE_DIRECTORIES.get(role or "", "invalid")
    if (
        len(relative_path.parts) <= len(expected_parent.parts)
        or relative_path.parts[: len(expected_parent.parts)] != expected_parent.parts
    ):
        errors.append(
            f"{label} path must stay below {expected_parent}: {relative_path}"
        )
    # A single direct case may bind one immutable physical payload to multiple
    # logical argv roles (for example AB TPA and TPB). The case-directory check
    # above still prevents a different case from reaching across case roots.
    private_reference = "storage" in artifact
    if private_reference and (
        artifact["storage"] != "private-reference" or role != "provenance"
    ):
        errors.append(f"{label} private storage is permitted only for provenance artifacts")
        return
    expected_size = artifact.get("size")
    if type(expected_size) is not int or expected_size < 0:
        errors.append(f"{label} size must be a non-negative integer: {expected_size}")
    expected_sha = artifact.get("sha256")
    if (
        not isinstance(expected_sha, str)
        or SHA256_PATTERN.fullmatch(expected_sha) is None
    ):
        errors.append(f"{label} has invalid sha256: {expected_sha}")
    if isinstance(expected_sha, str) and type(expected_size) is int:
        in_inventory = (expected_sha, expected_size) in private_reference_identities
        if "storage" in artifact and not in_inventory:
            # An explicit private artifact still needs a public identity, or a missing file could pass unnoticed.
            errors.append(
                f"{label} private reference has no matching identity in the public confidential-reference manifest"
            )
        if role == "provenance" and artifact_id in implicit_private_artifact_ids:
            private_reference |= in_inventory
    payload = None
    if private_reference:
        if isinstance(expected_sha, str) and SHA256_PATTERN.fullmatch(expected_sha):
            payload = _read_private_reference(expected_sha, errors)
    else:
        declared_files.add(relative_path)
        payload = _read_confined_file(
            canonical_root / Path(relative_path), canonical_root,
            f"canonical artifact {relative_path}", errors,
        )
    if payload is not None:
        if type(expected_size) is int and expected_size != len(payload):
            errors.append(f"canonical artifact size mismatch for {relative_path}")
        if expected_sha != hashlib.sha256(payload).hexdigest():
            errors.append(f"canonical artifact SHA-256 mismatch for {relative_path}")
    legacy_paths = artifact.get("legacyPaths")
    if legacy_paths is None and approved_intake_source:
        source_path = _relative_path(
            artifact.get("sourcePath"), f"{label}.sourcePath", errors
        )
        if source_path is not None and not source_path.parts:
            errors.append(f"{label}.sourcePath must name an archive member")
        return
    if not requires_legacy_paths and legacy_paths is None:
        return
    if not isinstance(legacy_paths, list) or not legacy_paths:
        errors.append(f"{label} must retain at least one legacyPaths entry")
    else:
        normalized: set[str] = set()
        for index, legacy_path in enumerate(legacy_paths):
            path = _relative_path(legacy_path, f"{label}.legacyPaths[{index}]", errors)
            if path is not None:
                if not str(path).startswith("testdata/golden/"):
                    errors.append(f"legacy path is outside testdata/golden: {path}")
                if str(path).startswith(f"{CANONICAL_ROOT}/"):
                    errors.append(
                        f"legacy path cannot point into canonical root: {path}"
                    )
                normalized.add(str(path))
        if len(normalized) != len(legacy_paths):
            errors.append(f"{label} contains duplicate legacyPaths")


def _validate_intake_source(
    root_manifest: dict[str, Any], case: dict[str, Any], label: str,
    errors: list[str],
) -> bool:
    """Bind a post-migration intake to one approved, declared source archive."""
    if "intakeSource" not in case:
        return False
    intake = case["intakeSource"]
    if not isinstance(intake, dict) or set(intake) != {"name", "sha256"}:
        errors.append(f"{label}.intakeSource must contain only name and sha256")
        return False
    name = _required_string(intake, "name", f"{label}.intakeSource", errors)
    sha256 = intake.get("sha256")
    if not isinstance(sha256, str) or SHA256_PATTERN.fullmatch(sha256) is None:
        errors.append(f"{label}.intakeSource has invalid sha256: {sha256}")
        return False
    if name is None:
        return False
    collections = root_manifest.get("sourceCollections")
    matches: list[dict[str, Any]] = []
    if isinstance(collections, list):
        for collection in collections:
            if not isinstance(collection, dict):
                continue
            sources = collection.get("additionalSources")
            if not isinstance(sources, list):
                continue
            matches.extend(
                source for source in sources
                if isinstance(source, dict)
                and source.get("name") == name
                and source.get("sha256") == sha256
            )
    if len(matches) != 1:
        errors.append(
            f"{label}.intakeSource must match exactly one declared additionalSources archive"
        )
        return False
    for field in ("sourceClassification", "approval"):
        if not isinstance(matches[0].get(field), str) or not matches[0][field].strip():
            errors.append(f"{label}.intakeSource archive lacks {field}")
            return False
    return True


def validate_synthetic_evidence_separation(
    repository_root: Path, errors: list[str]
) -> None:
    """Keep declared synthetic samples and runners outside all Golden evidence."""
    roots = {repository_root / "testdata", resolve_testdata_root(repository_root)}
    excluded = {".git", ".agents", ".claude", ".codex"}
    for data_root in sorted(roots):
        documents: list[tuple[Path, dict[str, Any]]] = []
        samples: list[tuple[Path, dict[str, Any]]] = []
        synthetic_tests: set[str] = set()
        named_oracles: set[str] = set()
        for directory, children, filenames in os.walk(data_root):
            children[:] = [name for name in children if name not in excluded]
            for filename in sorted(filenames):
                path = Path(directory) / filename
                if path.suffix.lower() == ".md":
                    continue
                relative = path.relative_to(data_root)
                document = (
                    _load_object(path, data_root, "test-data manifest", errors)
                    if path.suffix.lower() == ".json" else {}
                )
                if document is None:
                    continue
                documents.append((relative, document))
                if (
                    any("synthetic" in part.lower() for part in relative.parts)
                    or any(
                        "synthetic" in str(document.get(field, "")).lower()
                        for field in (
                            "classification", "payloadClass", "sourceClassification",
                            "kind", "caseId", "fixtureId",
                        )
                    )
                ):
                    samples.append((relative, document))
                evidence_rows = document.get("routeEvidence")
                for evidence in evidence_rows if isinstance(evidence_rows, list) else []:
                    if (
                        not isinstance(evidence, dict)
                        or evidence.get("kind") != "synthetic-oracle"
                    ):
                        continue
                    reference = evidence.get("testReference", "")
                    oracle = evidence.get("oracleReference", "")
                    if not isinstance(reference, str) or not isinstance(oracle, str):
                        continue  # The closed route-evidence validator reports malformed fields.
                    synthetic_tests.add(reference)
                    test_path, _, symbol = reference.partition("#")
                    named_test = "synthetic" in (PurePosixPath(test_path).name + symbol).lower()
                    if named_test:
                        named_oracles.add(oracle.partition("#")[0])
                    if (
                        not named_test
                        and "synthetic" not in PurePosixPath(oracle.partition("#")[0]).name.lower()
                    ):
                        errors.append(
                            f"{data_root / relative}: oracle needs a synthetic name "
                            f"in its file or test case: {oracle}"
                        )
                    for location in (oracle, test_path):
                        if PurePosixPath(location.partition("#")[0]).parts[:2] == (
                            "testdata", "golden",
                        ):
                            errors.append(
                                f"{data_root / relative}: synthetic sample under Golden: {location}"
                            )

        for relative, document in samples:
            if relative.parts[0] == "golden":
                errors.append(f"synthetic sample under Golden: {data_root / relative}")
            if "synthetic" in relative.name.lower():
                continue
            if f"testdata/{relative.as_posix()}" in named_oracles:
                continue
            cases = document.get("cases", [document])
            if not isinstance(cases, list) or not cases:
                cases = [document]
            for index, case in enumerate(cases):
                name = (
                    case.get("caseId", case.get("fixtureId", ""))
                    if isinstance(case, dict) else ""
                )
                if "synthetic" not in str(name).lower():
                    errors.append(
                        f"{data_root / relative}: cases[{index}] needs a synthetic name "
                        "in its file or caseId"
                    )

        for relative, document in documents:
            if relative.parts[0] != "golden":
                continue
            cases = document.get("cases")
            evidence_rows = document.get("routeEvidence")
            records = [document, *(cases if isinstance(cases, list) else [])]
            # Route classification metadata is not a Golden sample or count.
            if isinstance(evidence_rows, list):
                records.extend(
                    row for row in evidence_rows if isinstance(row, dict)
                    and row.get("kind") != "synthetic-oracle"
                )
            for record in records:
                if not isinstance(record, dict):
                    continue
                if any(
                    "synthetic" in str(record.get(field, "")).lower()
                    for field in ("kind", "caseId", "classification", "sourceClassification")
                ):
                    errors.append(
                        f"{data_root / relative}: synthetic result cannot count as Golden"
                    )
                disposition = record.get("testDisposition", {})
                references = disposition.get("evidenceRefs") if isinstance(disposition, dict) else []
                references = references if isinstance(references, list) else []
                if "testReference" in record:
                    references = [*references, record["testReference"]]
                for reference in references:
                    if isinstance(reference, str) and (
                        reference in synthetic_tests or "synthetic" in reference.lower()
                    ):
                        errors.append(
                            f"{data_root / relative}: synthetic result cannot count as Golden: {reference}"
                        )


def validate_canonical_golden(
    repository_root: Path, errors: list[str], *, pinned_snapshot: bool = False
) -> None:
    """Validate canonical case manifests, payload hashes, aliases, and closed inventory.

    A pinned Git snapshot keeps the rules of its own commit. The synthetic sample
    rule applies only to the repository copy and its configured mirror.
    """
    if not pinned_snapshot:
        validate_synthetic_evidence_separation(repository_root, errors)
    for legacy_root in LEGACY_GOLDEN_ROOTS:
        if (repository_root / Path(legacy_root)).exists():
            errors.append(
                f"canonical migration legacy root must be removed: {legacy_root}"
            )
    for retired_path in RETIRED_ACTIVE_CTRLRAM_PATHS:
        if (repository_root / Path(retired_path)).exists():
            errors.append(
                f"retired active CtrlRAM fixture authority must stay absent: {retired_path}"
            )

    canonical_root = repository_root / Path(CANONICAL_ROOT)
    try:
        resolved_repository_root = repository_root.resolve(strict=True)
        resolved_canonical_root = canonical_root.resolve(strict=True)
    except OSError as error:
        errors.append(f"cannot resolve canonical repository roots: {error}")
        return
    if (
        canonical_root.is_symlink()
        or resolved_repository_root not in resolved_canonical_root.parents
    ):
        errors.append(
            "canonical root must be a physical directory inside the repository"
        )
        return
    root_manifest = _load_object(
        canonical_root / "manifest.json",
        canonical_root,
        "canonical manifest",
        errors,
    )
    if root_manifest is None:
        return
    if root_manifest.get("schemaVersion") != "1.1":
        errors.append("canonical manifest schemaVersion must be 1.1")
    if root_manifest.get("payloadClass") != "owner-approved-golden":
        errors.append("canonical manifest payloadClass must be owner-approved-golden")
    if root_manifest.get("binaryPayloadsIncluded") is not True:
        errors.append("canonical manifest must declare binaryPayloadsIncluded=true")
    if root_manifest.get("diagnosticsRoot") != DIAGNOSTICS_ROOT:
        errors.append(f"canonical manifest diagnosticsRoot must be {DIAGNOSTICS_ROOT}")
    policy_evidence_by_id = _load_policy_route_evidence(repository_root, errors)
    case_entries = root_manifest.get("cases")
    if not isinstance(case_entries, list) or not case_entries:
        errors.append("canonical manifest must contain a non-empty cases array")
        return

    declared_files = set(ROOT_FILES)
    private_reference_identities: frozenset[tuple[str, int]] = frozenset()
    confidential_manifest_path = repository_root / "docs/references/confidential-references.json"
    if confidential_manifest_path.exists():
        confidential_manifest = _load_object(
            confidential_manifest_path, repository_root, "confidential reference manifest", errors
        )
        if confidential_manifest is not None:
            private_reference_identities = frozenset(
                (entry["sha256"], entry["sizeBytes"])
                for entry in confidential_manifest.get("entries", [])
                if isinstance(entry, dict) and isinstance(entry.get("sha256"), str)
                and type(entry.get("sizeBytes")) is int
            )
    direct_source_case_ids: set[str] = set()
    alias_sources: list[tuple[str, str, str]] = []
    direct_source_workflows: dict[str, str] = {}
    case_ids: set[str] = set()
    cases_by_id: dict[str, tuple[dict[str, Any], PurePosixPath]] = {}
    for index, entry in enumerate(case_entries):
        entry_label = f"canonical cases[{index}]"
        if not isinstance(entry, dict):
            errors.append(f"{entry_label} must be an object")
            continue
        case_id = _required_string(entry, "caseId", entry_label, errors)
        manifest_path = _relative_path(
            entry.get("manifestPath"), f"{entry_label}.manifestPath", errors
        )
        if case_id is None or manifest_path is None:
            continue
        if case_id in case_ids:
            errors.append(f"duplicate canonical caseId: {case_id}")
        case_ids.add(case_id)
        if manifest_path in declared_files:
            errors.append(f"canonical file is declared more than once: {manifest_path}")
        declared_files.add(manifest_path)
        case = _load_object(
            canonical_root / Path(manifest_path),
            canonical_root,
            "canonical case manifest",
            errors,
        )
        if case is None:
            continue
        label = f"canonical case {case_id}"
        if case.get("schemaVersion") != "1.0":
            errors.append(f"{label} schemaVersion must be 1.0")
        if case.get("caseId") != case_id:
            errors.append(f"{label} caseId does not match root manifest")
        _required_string(case, "sourceClassification", label, errors)
        _required_string(case, "ownerApproval", label, errors)
        case_directory = _case_directory(case, label, errors)
        if case_directory is None:
            continue
        cases_by_id.setdefault(case_id, (case, case_directory))
        expected_manifest_path = case_directory / "provenance/case.json"
        if manifest_path != expected_manifest_path:
            errors.append(
                f"{label} manifestPath must match its canonical facts: "
                f"expected {expected_manifest_path}, actual {manifest_path}"
            )
        direct = case.get("directGolden")
        if not isinstance(direct, bool):
            errors.append(f"{label} must declare boolean directGolden")
            continue
        direct_evidence = case.get("directEvidence", False)
        if not isinstance(direct_evidence, bool):
            errors.append(f"{label} directEvidence must be a boolean when declared")
            continue
        if direct and direct_evidence:
            errors.append(f"{label} cannot be both a direct golden and direct evidence")
            continue
        roles: list[str] = []
        expected_size: int | None = None
        if direct or direct_evidence:
            direct_source_case_ids.add(case_id)
            workflow = case.get("workflow")
            if isinstance(workflow, str):
                direct_source_workflows[case_id] = workflow
            artifacts = case.get("artifacts")
            approved_intake_source = _validate_intake_source(
                root_manifest, case, label, errors
            )
            if not isinstance(artifacts, list) or not artifacts:
                kind = "direct golden" if direct else "direct evidence"
                errors.append(f"{label} {kind} must contain artifacts")
                continue
            artifact_ids: set[str] = set()
            for artifact_index, artifact in enumerate(artifacts):
                _validate_artifact(
                    canonical_root,
                    case_directory,
                    artifact,
                    f"{label}.artifacts[{artifact_index}]",
                    declared_files,
                    artifact_ids,
                    roles,
                    errors,
                    requires_legacy_paths=(
                        case_id != CERTIFIED_NT51929_DPCMI_CASE_ID
                        and not approved_intake_source
                    ),
                    approved_intake_source=approved_intake_source,
                    private_reference_identities=private_reference_identities,
                    implicit_private_artifact_ids=CERTIFIED_IMPLICIT_PRIVATE_ARTIFACTS.get(case_id, frozenset()),
                )
                if (
                    isinstance(artifact, dict)
                    and artifact.get("role") == "expected"
                    and type(artifact.get("size")) is int
                ):
                    expected_size = artifact["size"]
            if direct and "input" not in roles:
                errors.append(f"{label} direct golden requires input artifacts")
            if direct and roles.count("expected") != 1:
                errors.append(
                    f"{label} direct golden requires exactly one expected artifact"
                )
            if direct_evidence and "input" not in roles:
                errors.append(f"{label} direct evidence requires input artifacts")
            if direct_evidence and "expected" in roles:
                errors.append(
                    f"{label} direct evidence cannot declare an expected artifact"
                )
            if direct_evidence and any(role != "input" for role in roles):
                errors.append(f"{label} direct evidence can declare only input artifacts")
            if "alias" in case:
                errors.append(f"{label} direct case cannot declare alias")
        else:
            if "intakeSource" in case:
                errors.append(f"{label} alias cannot declare intakeSource")
            if case.get("artifacts") not in (None, []):
                errors.append(f"{label} alias case cannot contain physical artifacts")
            alias = case.get("alias")
            if not isinstance(alias, dict):
                errors.append(f"{label} must contain alias facts")
                continue
            source_case_id = _required_string(
                alias, "sourceCaseId", f"{label}.alias", errors
            )
            fact_scope = alias.get("factScope")
            evidence_refs = alias.get("evidenceRefs")
            if (
                not isinstance(fact_scope, list)
                or not fact_scope
                or not all(isinstance(value, str) and value for value in fact_scope)
            ):
                errors.append(
                    f"{label}.alias factScope must be a non-empty string array"
                )
            if (
                not isinstance(evidence_refs, list)
                or not evidence_refs
                or not all(isinstance(value, str) and value for value in evidence_refs)
            ):
                errors.append(
                    f"{label}.alias evidenceRefs must be a non-empty string array"
                )
            if source_case_id is not None:
                workflow = case.get("workflow")
                if isinstance(workflow, str):
                    alias_sources.append((case_id, workflow, source_case_id))

        _validate_test_disposition(
            repository_root,
            case,
            direct,
            direct_evidence,
            roles,
            expected_size,
            label,
            errors,
        )
        _validate_certified_nt51929_dpcmi_input_evidence(
            canonical_root, case, roles, label, errors
        )

    for alias_case_id, alias_workflow, source_case_id in alias_sources:
        if source_case_id not in direct_source_case_ids:
            errors.append(
                f"canonical alias {alias_case_id} must reference a direct canonical evidence case: "
                f"{source_case_id}"
            )
        elif direct_source_workflows.get(source_case_id) != alias_workflow:
            errors.append(
                f"canonical alias {alias_case_id} workflow must match direct source "
                f"{source_case_id}"
            )

    _validate_route_evidence(
        repository_root,
        canonical_root,
        root_manifest.get("routeEvidence"),
        cases_by_id,
        policy_evidence_by_id,
        errors,
    )

    actual_files: set[PurePosixPath] = set()
    for path in canonical_root.rglob("*"):
        if path.is_symlink():
            errors.append(f"canonical root cannot contain symlinks: {path}")
        elif path.is_file():
            actual_files.add(PurePosixPath(path.relative_to(canonical_root).as_posix()))
    if actual_files != declared_files:
        missing = sorted(declared_files - actual_files)
        extra = sorted(actual_files - declared_files)
        if missing:
            errors.append(
                "canonical manifest declares missing files: "
                + ", ".join(str(path) for path in missing)
            )
        if extra:
            errors.append(
                "canonical root contains undeclared files: "
                + ", ".join(str(path) for path in extra)
            )


def validate_canonical_release_allowlist(
    repository_root: Path,
    errors: list[str],
    expected_summary: dict[str, int] | None = None,
) -> None:
    """Validate the exact cross-workflow reference payload authorized for release."""
    canonical_root = repository_root / Path(CANONICAL_ROOT)
    inventory = _load_object(
        canonical_root / "manifest.json",
        canonical_root,
        "canonical manifest",
        errors,
    )
    allowlist_path = repository_root / Path(CANONICAL_RELEASE_ALLOWLIST)
    try:
        allowlist = json.loads(allowlist_path.read_text(encoding="utf-8"))
    except (OSError, UnicodeDecodeError, json.JSONDecodeError) as error:
        errors.append(f"cannot read canonical release allowlist: {error}")
        return
    if not isinstance(allowlist, dict):
        errors.append("canonical release allowlist must be a JSON object")
        return
    if inventory is None:
        return
    expected_keys = {
        "schemaVersion",
        "policyId",
        "authorizedForVersion",
        "releaseStatus",
        "redistributionAuthorization",
        "authorityLimits",
        "canonicalReadmeSha256",
        "selectionSummary",
        "cases",
    }
    if set(allowlist) != expected_keys:
        errors.append("canonical release allowlist fields must match the closed contract")
    if allowlist.get("schemaVersion") != "1.1":
        errors.append("canonical release allowlist schemaVersion must be 1.1")
    if allowlist.get("policyId") != "canonical-reference-v1":
        errors.append("canonical release allowlist policyId must be canonical-reference-v1")
    if allowlist.get("authorizedForVersion") != "1.1.4":
        errors.append("canonical release allowlist must be authorized for version 1.1.4")
    if allowlist.get("releaseStatus") != "human-gated-allowlist":
        errors.append("canonical release allowlist releaseStatus must be human-gated-allowlist")
    authorization = allowlist.get("redistributionAuthorization")
    if not isinstance(authorization, dict) or set(authorization) != {
        "authorizedOn",
        "authorizedBy",
        "scope",
        "supersedesHistoricalCaseRestrictions",
    }:
        errors.append("canonical release allowlist redistribution authorization is incomplete")
    else:
        if authorization.get("authorizedOn") != "2026-09-10":
            errors.append("canonical release redistribution authorization date must be 2026-09-10")
        if authorization.get("authorizedBy") != "repository owner":
            errors.append(
                "canonical release redistribution must be authorized by the repository owner"
            )
        if authorization.get("scope") != "reference-payload-only":
            errors.append("canonical release redistribution scope must be reference-payload-only")
        if authorization.get("supersedesHistoricalCaseRestrictions") is not True:
            errors.append(
                "canonical release redistribution must explicitly supersede "
                "historical case restrictions"
            )
    authority_limits = allowlist.get("authorityLimits")
    if not isinstance(authority_limits, dict) or set(authority_limits) != {
        "runtimeSupportPromotion",
        "fullByteParityClaim",
    }:
        errors.append("canonical release allowlist authority limits are incomplete")
    else:
        if authority_limits.get("runtimeSupportPromotion") is not False:
            errors.append("canonical release authority must not claim runtime support promotion")
        if authority_limits.get("fullByteParityClaim") is not False:
            errors.append("canonical release authority must not claim full-byte parity")
    readme_sha256 = allowlist.get("canonicalReadmeSha256")
    if (
        not isinstance(readme_sha256, str)
        or SHA256_PATTERN.fullmatch(readme_sha256) is None
    ):
        errors.append(
            "canonical release allowlist canonicalReadmeSha256 must be a lowercase SHA-256"
        )
    readme_payload = _read_confined_file(
        canonical_root / "README.md",
        canonical_root,
        "release canonical README",
        errors,
    )
    if (
        readme_payload is not None
        and isinstance(readme_sha256, str)
        and hashlib.sha256(readme_payload).hexdigest() != readme_sha256
    ):
        errors.append(
            "canonical release allowlist canonicalReadmeSha256 differs from canonical README"
        )
    inventory_cases = {
        entry.get("caseId"): entry.get("manifestPath")
        for entry in inventory.get("cases", [])
        if isinstance(entry, dict)
    }
    release_cases = allowlist.get("cases")
    if not isinstance(release_cases, list) or not release_cases:
        errors.append("canonical release allowlist must contain cases")
        return
    seen_case_ids: set[str] = set()
    direct_count = 0
    direct_input_evidence_count = 0
    alias_count = 0
    artifact_declaration_count = 0
    artifact_paths: set[str] = set()
    for index, release_case in enumerate(release_cases):
        label = f"canonical release cases[{index}]"
        if not isinstance(release_case, dict):
            errors.append(f"{label} must be an object")
            continue
        expected_case_keys = {
            "caseId",
            "manifestPath",
            "manifestSha256",
            "workflow",
            "testDispositionKind",
            "directGolden",
            "directEvidence",
            "artifacts",
        }
        if release_case.get("testDispositionKind") == "fact-scoped-alias":
            expected_case_keys.add("alias")
        if set(release_case) != expected_case_keys:
            errors.append(f"{label} fields must match its closed case contract")
        case_id = _required_string(release_case, "caseId", label, errors)
        manifest_path = _relative_path(
            release_case.get("manifestPath"), f"{label}.manifestPath", errors
        )
        if case_id is None or manifest_path is None:
            continue
        if case_id in seen_case_ids:
            errors.append(f"duplicate canonical release caseId: {case_id}")
        seen_case_ids.add(case_id)
        if inventory_cases.get(case_id) != str(manifest_path):
            errors.append(
                f"{label} does not match the canonical case manifest path for {case_id}"
            )
            continue
        manifest_sha256 = release_case.get("manifestSha256")
        if (
            not isinstance(manifest_sha256, str)
            or SHA256_PATTERN.fullmatch(manifest_sha256) is None
        ):
            errors.append(f"{label}.manifestSha256 must be a lowercase SHA-256")
        case_manifest_payload = _read_confined_file(
            canonical_root / Path(manifest_path),
            canonical_root,
            "release-selected canonical case manifest",
            errors,
        )
        if (
            case_manifest_payload is not None
            and isinstance(manifest_sha256, str)
            and hashlib.sha256(case_manifest_payload).hexdigest() != manifest_sha256
        ):
            errors.append(
                f"{label}.manifestSha256 differs from canonical case {case_id}"
            )
        case = _load_object(
            canonical_root / Path(manifest_path),
            canonical_root,
            "release-selected canonical case",
            errors,
        )
        if case is None:
            continue
        if release_case.get("workflow") != case.get("workflow"):
            errors.append(f"{label}.workflow differs from canonical case {case_id}")
        if case.get("workflow") not in {"standard-merge", "ab-merge", "ctrlram-replace"}:
            errors.append(f"{label} selects a workflow outside the approved reference scope")
        release_direct_evidence = release_case.get("directEvidence")
        canonical_direct_evidence = case.get("directEvidence", False)
        if type(release_direct_evidence) is not bool:
            errors.append(f"{label}.directEvidence must be a boolean")
        elif release_direct_evidence != canonical_direct_evidence:
            errors.append(f"{label}.directEvidence differs from the canonical case")
        release_direct = release_case.get("directGolden")
        canonical_direct = case.get("directGolden")
        if type(release_direct) is not bool:
            errors.append(f"{label}.directGolden must be a boolean")
        elif type(canonical_direct) is not bool:
            errors.append(f"{label} canonical directGolden must be a boolean")
        elif release_direct != canonical_direct:
            errors.append(f"{label} directGolden differs from the canonical case")
        canonical_disposition = case.get("testDisposition")
        canonical_disposition_kind = (
            canonical_disposition.get("kind")
            if isinstance(canonical_disposition, dict)
            else None
        )
        if release_case.get("testDispositionKind") != canonical_disposition_kind:
            errors.append(
                f"{label}.testDispositionKind differs from canonical case {case_id}"
            )
        canonical_artifacts = {
            artifact.get("artifactId"): artifact
            for artifact in case.get("artifacts", [])
            if isinstance(artifact, dict)
        }
        release_artifacts = release_case.get("artifacts")
        if not isinstance(release_artifacts, list):
            errors.append(f"{label}.artifacts must be an array")
            continue
        if canonical_direct is True:
            direct_count += 1
            if release_direct_evidence is not False:
                errors.append(f"{label} direct Golden must not be direct input evidence")
        elif canonical_direct_evidence is True:
            direct_input_evidence_count += 1
            if release_direct_evidence is not True:
                errors.append(f"{label} direct input evidence must be explicitly selected")
            if canonical_disposition_kind != "input-only-evidence":
                errors.append(f"{label} direct input evidence must remain input-only")
            if release_case.get("alias") is not None:
                errors.append(f"{label} direct input evidence cannot declare an alias")
        else:
            alias_count += 1
            if release_direct_evidence is not False:
                errors.append(f"{label} alias must not be direct input evidence")
            canonical_alias = case.get("alias")
            if release_case.get("alias") != canonical_alias:
                errors.append(f"{label}.alias differs from canonical case {case_id}")
        release_artifact_ids: set[str] = set()
        for artifact_index, release_artifact in enumerate(release_artifacts):
            artifact_label = f"{label}.artifacts[{artifact_index}]"
            if not isinstance(release_artifact, dict):
                errors.append(f"{artifact_label} must be an object")
                continue
            expected_fields = {"artifactId", "role", "path", "size", "sha256"}
            if "storage" in release_artifact:
                expected_fields.add("storage")
                if release_artifact["storage"] != "private-reference" or release_artifact.get("role") != "provenance":
                    errors.append(f"{artifact_label} private storage is permitted only for provenance artifacts")
            if set(release_artifact) != expected_fields:
                errors.append(f"{artifact_label} fields must match the closed artifact contract")
            artifact_id = _required_string(
                release_artifact, "artifactId", artifact_label, errors
            )
            if artifact_id is None:
                continue
            if artifact_id in release_artifact_ids:
                errors.append(f"{label} contains duplicate artifactId {artifact_id}")
            release_artifact_ids.add(artifact_id)
            canonical_artifact = canonical_artifacts.get(artifact_id)
            if canonical_artifact is None:
                errors.append(
                    f"{artifact_label} is not declared by canonical case {case_id}"
                )
                continue
            for field in ("role", "path", "size", "sha256"):
                if release_artifact.get(field) != canonical_artifact.get(field):
                    errors.append(
                        f"{artifact_label}.{field} differs from canonical case {case_id}"
                    )
            # Keep canonical identity while excluding certified private provenance and empty markers from release.
            release_only_private = (
                (
                    artifact_id in CERTIFIED_IMPLICIT_PRIVATE_ARTIFACTS.get(case_id, frozenset())
                    or (canonical_artifact.get("role") == "provenance" and canonical_artifact.get("size") == 0)
                )
                and "storage" not in canonical_artifact
                and release_artifact.get("storage") == "private-reference"
            )
            if release_artifact.get("storage") != canonical_artifact.get("storage") and not release_only_private:
                errors.append(f"{artifact_label}.storage differs from canonical case {case_id}")
            artifact_declaration_count += 1
            artifact_path = release_artifact.get("path")
            if isinstance(artifact_path, str):
                artifact_paths.add(artifact_path)
        if release_artifact_ids != set(canonical_artifacts):
            errors.append(
                f"{label} artifact IDs must exactly match canonical case {case_id}"
            )

    selected_cases = {
        case.get("caseId"): case
        for case in release_cases
        if isinstance(case, dict) and isinstance(case.get("caseId"), str)
    }
    for release_case in selected_cases.values():
        alias = release_case.get("alias")
        if not isinstance(alias, dict):
            continue
        source_case_id = alias.get("sourceCaseId")
        source = selected_cases.get(source_case_id)
        if (
            not isinstance(source, dict)
            or not (
                (source.get("directGolden") is True and source.get("directEvidence") is False)
                or (
                    source.get("directGolden") is False
                    and source.get("directEvidence") is True
                    and source.get("testDispositionKind") == "input-only-evidence"
                )
            )
            or source.get("workflow") != release_case.get("workflow")
        ):
            errors.append(
                f"canonical release alias {release_case.get('caseId')} must select its "
                f"exact same-workflow direct Golden or input-evidence source {source_case_id}"
            )

    summary = allowlist.get("selectionSummary")
    actual_summary = {
        "caseCount": len(release_cases),
        "directGoldenCount": direct_count,
        "directInputEvidenceCount": direct_input_evidence_count,
        "factScopedAliasCount": alias_count,
        "artifactDeclarationCount": artifact_declaration_count,
        "uniqueArtifactPathCount": len(artifact_paths),
    }
    if not isinstance(summary, dict) or set(summary) != set(actual_summary):
        errors.append("canonical release selectionSummary must match the closed summary contract")
    else:
        for field, actual in actual_summary.items():
            if type(summary.get(field)) is not int or summary.get(field) != actual:
                errors.append(
                    f"canonical release selectionSummary.{field} must equal {actual}"
                )
        required_summary = (
            CANONICAL_RELEASE_SELECTION_SUMMARY
            if expected_summary is None
            else expected_summary
        )
        if summary != required_summary:
            errors.append(
                "canonical release selectionSummary differs from the approved release scope"
            )


def validate_standard_merge_release_allowlist(
    repository_root: Path, errors: list[str]
) -> None:
    """Compatibility entry point for the canonical release allowlist validator."""
    validate_canonical_release_allowlist(repository_root, errors)
