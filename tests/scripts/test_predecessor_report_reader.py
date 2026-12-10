"""Payload-free CLI report fixtures; format conversion and shared safety seams."""

from __future__ import annotations

import copy
import unittest
from typing import Any
from unittest.mock import patch

from scripts import predecessor_report_reader as reader
from scripts import v0916_parity_certification as parity


def raw_report() -> dict[str, Any]:
    span = {"Start": 0, "Length": 8, "EndExclusive": 8}
    return {
        "RunId": "synthetic", "ProfileId": "test", "ProfileVersion": "1.0.0",
        "IcId": "test", "ModeId": "standard-merge", "ExperienceId": "standard-merge",
        "CompositionKind": "Merge", "StartedAtUtc": "2026-09-26T00:00:00Z",
        "CompletedAtUtc": "2026-09-26T00:00:01Z",
        "Inputs": [{"AddressSpaceId": "source", "ArtifactId": "input", "Size": 8,
                    "Sha256": "a" * 64, "OriginalFileName": None}],
        "Operations": [{
            "OperationId": "copy", "Sequence": 0, "Kind": "CopyRange", "Status": "Succeeded",
            "SourceSpaceId": "source", "SourceRange": dict(span), "TargetSpaceId": "output-image",
            "TargetRange": dict(span), "OverlapPolicy": "Reject", "ProcessorId": None,
            "ToolBindingId": None, "ProcessorAllowedReadRanges": [], "ProcessorAllowedWriteRanges": [],
            "ExecutedCommands": [], "Reason": "synthetic", "Provenance": {
                "Kind": "built-in-profile", "SourceId": None, "SourceVersion": None},
        }],
        "Mutations": [{
            "OperationId": "copy", "Kind": "CopyRange", "TargetSpaceId": "output-image",
            "TargetRange": dict(span), "ChangedByteCount": 8, "BeforeSha256": "0" * 64,
            "AfterSha256": "b" * 64, "Reason": "synthetic",
        }],
        "Issues": [], "Output": {"FileName": "synthetic.bin", "Size": 8, "Sha256": "b" * 64,
                                   "Committed": True},
        "OutputDifferences": [], "CompilationFingerprint": "c" * 64,
        "Validations": [], "OutputNaming": None,
    }


def exclusive_merge_report() -> dict[str, Any]:
    """Written operation shape from OperationRunSummary and CompositionIssue."""
    raw = raw_report()
    span = {"Start": 0, "Length": 8, "EndExclusive": 8}
    arguments = {"targetSpaceId": "output-image", "totalRangeCount": "1",
                 "reportedRangeCount": "1", "ranges": "[0x0, 0x8): dp-input, tp-input"}
    raw["Operations"][0].update(
        Kind="ExclusiveMerge", SourceSpaceId=None, SourceRange=None,
        ExclusiveMergeSlots=[
            {"SlotId": slot, "SourceSpaceId": source, "SourceWindow": dict(span),
             "DestinationRange": dict(span)}
            for slot, source in (("dp-input", "source"), ("tp-input", "touch"))],
        ExclusiveMergeWriteRanges=[dict(span)],
        Issues=[{"Code": "execution.exclusive-merge.equal-values", "Severity": "warning",
                 "Message": "synthetic", "OperationId": "copy", "MessageArguments": dict(arguments),
                 "ExclusiveMergeOverlap": {"TargetSpaceId": "output-image",
                     "Ranges": [{"Range": dict(span), "SlotIds": ["dp-input", "tp-input"]}],
                     "TotalRangeCount": 1, "MessageArguments": dict(arguments), "IsTruncated": False}}],
    )
    raw["Mutations"][0]["Kind"] = "ExclusiveMerge"
    return raw


class ReportReaderTests(unittest.TestCase):
    def test_exclusive_merge_extensions_are_projected_with_named_ranges(self) -> None:
        raw = exclusive_merge_report()
        before = copy.deepcopy(raw)
        operation = parity.normalize_raw_operation(raw["Operations"][0], written_commands=True)
        result = reader.read_cli_report(raw, report_version="1x")
        self.assertEqual(operation, result.projection["compiledOperations"][0])
        self.assertEqual([], result.unknown_members)
        self.assertEqual([
            {"slotId": slot, "sourceSpaceId": source,
             "sourceWindow": {"addressSpace": source, "start": 0, "endExclusive": 8},
             "destinationRange": {"addressSpace": "output-image", "start": 0, "endExclusive": 8}}
            for slot, source in (("dp-input", "source"), ("tp-input", "touch"))],
            operation["exclusiveMergeSlots"])
        target = {"addressSpace": "output-image", "start": 0, "endExclusive": 8}
        self.assertEqual([target], operation["exclusiveMergeWriteRanges"])
        issue = operation["issues"][0]
        self.assertEqual("execution.exclusive-merge.equal-values", issue["code"])
        self.assertEqual("warning", issue["severity"])
        self.assertEqual([{"range": target, "slotIds": ["dp-input", "tp-input"]}],
                         issue["exclusiveMergeOverlap"]["ranges"])
        self.assertEqual(1, issue["exclusiveMergeOverlap"]["totalRangeCount"])
        self.assertFalse(issue["exclusiveMergeOverlap"]["isTruncated"])
        self.assertEqual(raw["Operations"][0]["Issues"][0]["MessageArguments"], issue["messageArguments"])
        self.assertNotIn("message", issue)
        self.assertNotIn("operationId", issue)
        self.assertEqual(before, raw)
        for member in ("ExclusiveMergeSlots", "Issues"):
            changed = copy.deepcopy(raw)
            changed["Operations"][0][member].reverse()
            if member == "ExclusiveMergeSlots":
                changed["Operations"][0][member][0]["SlotId"] = "different-slot"
            else:
                changed["Operations"][0][member][0]["Code"] = "different.code"
            with self.subTest(member=member):
                other = reader.read_cli_report(changed, report_version="1x").projection
                self.assertNotEqual(parity.canonical_json_sha256(result.projection["compiledOperations"]),
                                    parity.canonical_json_sha256(other["compiledOperations"]))
        # Write ranges are bound to the slots: one changed alone is refused, never projected.
        changed = copy.deepcopy(raw)
        changed["Operations"][0]["ExclusiveMergeWriteRanges"][0].update(Length=7, EndExclusive=7)
        with self.assertRaises(reader.ReportReaderError):
            reader.read_cli_report(changed, report_version="1x")

    def test_exclusive_merge_issues_may_be_absent_or_empty(self) -> None:
        for issues in (None, []):
            raw = exclusive_merge_report()
            if issues is None:
                del raw["Operations"][0]["Issues"]
            else:
                raw["Operations"][0]["Issues"] = issues
            with self.subTest(issues=issues):
                operation = reader.read_cli_report(raw, report_version="1x").projection["compiledOperations"][0]
                self.assertEqual(issues is not None, "issues" in operation)

    def test_exclusive_merge_issue_without_overlap_preserves_ordered_arguments(self) -> None:
        raw = exclusive_merge_report()
        raw["Operations"][0]["Issues"] = [
            {"Code": "synthetic.info", "Severity": "info", "Message": "synthetic",
             "OperationId": None, "Arguments": ["first", "second"]},
            {"Code": "synthetic.error", "Severity": "error", "Message": "synthetic", "OperationId": "copy"},
        ]
        operation = reader.read_cli_report(raw, report_version="1x").projection["compiledOperations"][0]
        self.assertEqual([
            {"code": "synthetic.info", "severity": "info", "arguments": ["first", "second"]},
            {"code": "synthetic.error", "severity": "error"}], operation["issues"])

    def test_old_operation_rows_keep_the_same_projection(self) -> None:
        raw = raw_report()
        expected = {
            "operationId": "copy", "sequence": 0, "kind": "CopyRange", "status": "succeeded",
            "sourceSpaceId": "source", "sourceRange": {"addressSpace": "source", "start": 0, "endExclusive": 8},
            "targetSpaceId": "output-image",
            "targetRange": {"addressSpace": "output-image", "start": 0, "endExclusive": 8},
            "overlapPolicy": "Reject", "processor": None, "executedCommands": [], "reason": "synthetic",
            "provenance": {"kind": "built-in-profile", "sourceId": None, "sourceVersion": None},
        }
        for written in (False, True):
            with self.subTest(written=written):
                self.assertEqual(expected, parity.normalize_raw_operation(raw["Operations"][0], written_commands=written))
        # An ExclusiveMerge row without slots declares no write authority; its TargetRange is only outer bounds.
        raw["Operations"][0]["Kind"] = "ExclusiveMerge"
        for written in (False, True):
            with self.subTest(kind="ExclusiveMerge", written=written):
                with self.assertRaises(parity.ParityError) as raised:
                    parity.normalize_raw_operation(raw["Operations"][0], written_commands=written)
                self.assertEqual("PARITY_PROVENANCE_INVALID", raised.exception.code)

    def test_terminal_path_refuses_exclusive_merge_rows(self) -> None:
        """The ADR 0057 terminal normalizer keeps its member set; only the 1.x reader admits ExclusiveMerge."""
        row = exclusive_merge_report()["Operations"][0]
        self.assertEqual("ExclusiveMerge", parity.normalize_raw_operation(row, written_commands=True)["kind"])
        for members in (("ExclusiveMergeSlots", "ExclusiveMergeWriteRanges", "Issues"),
                        ("ExclusiveMergeSlots", "ExclusiveMergeWriteRanges")):
            raw = copy.deepcopy(row)
            for member in {"ExclusiveMergeSlots", "ExclusiveMergeWriteRanges", "Issues"} - set(members):
                raw.pop(member)
            with self.subTest(members=members):
                with self.assertRaises(parity.ParityError) as raised:
                    parity.normalize_raw_operation(raw)
                self.assertEqual("PARITY_PROVENANCE_INVALID", raised.exception.code)

    def test_exclusive_merge_write_ranges_are_the_merged_slot_destinations(self) -> None:
        def row(destinations, writes, target):
            raw = exclusive_merge_report()["Operations"][0]
            raw["ExclusiveMergeSlots"] = [
                {"SlotId": f"slot-{index}", "SourceSpaceId": "source", "SourceWindow": span(start, end),
                 "DestinationRange": span(start, end)} for index, (start, end) in enumerate(destinations)]
            raw["ExclusiveMergeWriteRanges"] = [span(*item) for item in writes]
            raw["TargetRange"] = span(*target)
            return raw

        def span(start, end):
            return {"Start": start, "Length": end - start, "EndExclusive": end}

        accepted = [
            ([(0, 4), (8, 12)], [(0, 4), (8, 12)], (0, 12)),
            ([(8, 12), (0, 4)], [(0, 4), (8, 12)], (0, 12)),
            ([(0, 4), (4, 8)], [(0, 8)], (0, 8)),
            ([(0, 6), (2, 8), (10, 12)], [(0, 8), (10, 12)], (0, 12)),
        ]
        for destinations, writes, target in accepted:
            with self.subTest(accepted=destinations):
                operation = parity.normalize_raw_operation(row(destinations, writes, target), written_commands=True)
                self.assertEqual([{"addressSpace": "output-image", "start": start, "endExclusive": end}
                                  for start, end in writes], operation["exclusiveMergeWriteRanges"])
        refused = [
            ([(0, 4), (8, 12)], [(8, 12), (0, 4)], (0, 12)),
            ([(0, 4), (8, 12)], [(0, 12)], (0, 12)),
            ([(0, 4), (8, 12)], [(0, 4)], (0, 12)),
            ([(0, 4), (8, 12)], [(0, 4), (8, 12), (14, 16)], (0, 16)),
            ([(0, 4), (4, 8)], [(0, 4), (4, 8)], (0, 8)),
            ([(0, 4), (8, 12)], [(0, 4), (8, 12)], (0, 16)),
            ([(0, 4), (8, 12)], [(0, 4), (8, 12)], (2, 12)),
            ([], [], (0, 12)),
        ]
        for destinations, writes, target in refused:
            with self.subTest(refused=(destinations, writes, target)):
                with self.assertRaises(parity.ParityError) as raised:
                    parity.normalize_raw_operation(row(destinations, writes, target), written_commands=True)
                self.assertEqual("PARITY_PROVENANCE_INVALID", raised.exception.code)

    def test_exclusive_merge_slots_have_unique_ids_equal_lengths_and_no_row_source(self) -> None:
        changes = [
            lambda op: op["ExclusiveMergeSlots"][1].update(SlotId=op["ExclusiveMergeSlots"][0]["SlotId"]),
            lambda op: op["ExclusiveMergeSlots"][0].update(SourceWindow={"Start": 0, "Length": 4, "EndExclusive": 4}),
            lambda op: op["ExclusiveMergeSlots"][0].update(SourceWindow={"Start": 0, "Length": 9, "EndExclusive": 9}),
            lambda op: op.update(SourceSpaceId="source"),
            lambda op: op.update(SourceSpaceId="source", SourceRange={"Start": 0, "Length": 8, "EndExclusive": 8}),
        ]
        for change in changes:
            raw = exclusive_merge_report()
            change(raw["Operations"][0])
            with self.subTest(change=change):
                with self.assertRaises(parity.ParityError) as raised:
                    parity.normalize_raw_operation(raw["Operations"][0], written_commands=True)
                self.assertEqual("PARITY_PROVENANCE_INVALID", raised.exception.code)
                with self.assertRaises(reader.ReportReaderError):
                    reader.read_cli_report(raw, report_version="1x")
        # A source window may start anywhere in its own space; only its length is bound to the destination.
        raw = exclusive_merge_report()
        raw["Operations"][0]["ExclusiveMergeSlots"][0]["SourceWindow"] = {"Start": 4, "Length": 8, "EndExclusive": 12}
        reader.read_cli_report(raw, report_version="1x")

    def test_exclusive_merge_extensions_on_other_kinds_are_refused(self) -> None:
        extension = exclusive_merge_report()["Operations"][0]
        for kind in ("CopyRange", "ReplaceRange", "FillRange", "PatchScalar", "TransformScalar", "RunExternalProcessor"):
            for members in (("ExclusiveMergeSlots",), ("ExclusiveMergeWriteRanges",), ("Issues",),
                            ("ExclusiveMergeSlots", "ExclusiveMergeWriteRanges", "Issues")):
                raw = raw_report()
                raw["Operations"][0]["Kind"] = kind
                raw["Operations"][0].update({member: extension[member] for member in members})
                with self.subTest(kind=kind, members=members):
                    with self.assertRaises(parity.ParityError) as raised:
                        parity.normalize_raw_operation(raw["Operations"][0], written_commands=True)
                    self.assertEqual("PARITY_PROVENANCE_INVALID", raised.exception.code)
                    with self.assertRaises(reader.ReportReaderError):
                        reader.read_cli_report(raw, report_version="1x")

    def test_malformed_exclusive_merge_extensions_fail_closed(self) -> None:
        changes = [
            lambda op: op.pop("ExclusiveMergeSlots"),
            lambda op: op.pop("ExclusiveMergeWriteRanges"),
            lambda op: op.pop("Reason"),
            lambda op: op.update(ExclusiveMergeSlots=None),
            lambda op: op.update(ExclusiveMergeSlots={}),
            lambda op: op["ExclusiveMergeSlots"].append(None),
            lambda op: op["ExclusiveMergeSlots"][0].update(FutureWrite=1),
            lambda op: op["ExclusiveMergeSlots"][0].pop("SourceSpaceId"),
            lambda op: op["ExclusiveMergeSlots"][0].update(SourceSpaceId=8),
            lambda op: op["ExclusiveMergeSlots"][0].update(SourceWindow=None),
            lambda op: op["ExclusiveMergeSlots"][0]["SourceWindow"].update(Length=7),
            lambda op: op["ExclusiveMergeSlots"][0]["SourceWindow"].update(Start=True),
            lambda op: op["ExclusiveMergeSlots"][0]["DestinationRange"].update(FutureWrite=1),
            lambda op: op.update(ExclusiveMergeWriteRanges=None),
            lambda op: op.update(ExclusiveMergeWriteRanges=[None]),
            lambda op: op["ExclusiveMergeWriteRanges"][0].update(Start=-1, Length=9),
            lambda op: op["ExclusiveMergeWriteRanges"][0].update(Length="8"),
            lambda op: op["ExclusiveMergeWriteRanges"][0].update(Length=8.0),
            lambda op: op["ExclusiveMergeWriteRanges"][0].update(Start=0.0),
            lambda op: op["ExclusiveMergeWriteRanges"][0].update(Length=True, EndExclusive=1),
            lambda op: op["ExclusiveMergeWriteRanges"][0].update(Length=0, EndExclusive=0),
            lambda op: op["ExclusiveMergeWriteRanges"][0].update(Length=2**63, EndExclusive=2**63),
            lambda op: op["ExclusiveMergeWriteRanges"][0].update(Length=9),
            lambda op: op.update(Issues=None),
            lambda op: op.update(Issues={}),
            lambda op: op["Issues"].append(None),
            lambda op: op["Issues"][0].update(FutureWrite=1),
            lambda op: op["Issues"][0].update(Severity="fatal"),
            lambda op: op["Issues"][0].update(Arguments="not-an-array"),
            lambda op: op["Issues"][0].update(MessageArguments=None),
            lambda op: op["Issues"][0].update(ExclusiveMergeOverlap=None),
            lambda op: op["Issues"][0]["ExclusiveMergeOverlap"].update(FutureWrite=1),
            lambda op: op["Issues"][0]["ExclusiveMergeOverlap"]["Ranges"][0].update(FutureWrite=1),
            lambda op: op["Issues"][0]["ExclusiveMergeOverlap"]["Ranges"][0]["Range"].update(Length=7),
        ]
        for change in changes:
            raw = exclusive_merge_report()
            change(raw["Operations"][0])
            with self.subTest(change=change):
                with self.assertRaises(parity.ParityError) as raised:
                    parity.normalize_raw_operation(raw["Operations"][0], written_commands=True)
                self.assertEqual("PARITY_PROVENANCE_INVALID", raised.exception.code)
                with self.assertRaises(reader.ReportReaderError):
                    reader.read_cli_report(raw, report_version="1x")

    def test_v0916_has_no_invented_map_and_reuses_both_public_normalizers(self) -> None:
        raw = raw_report()
        before = copy.deepcopy(raw)
        with patch.object(reader, "normalize_raw_operation", wraps=parity.normalize_raw_operation) as operation:
            with patch.object(reader, "normalize_raw_mutation", wraps=parity.normalize_raw_mutation) as mutation:
                result = reader.read_cli_report(raw, report_version="v0916")
        self.assertEqual("cli-v0916-v1", result.reader_version)
        self.assertIsNone(result.context["mapId"])
        self.assertEqual(parity.normalize_raw_operation(raw["Operations"][0]), result.projection["compiledOperations"][0])
        self.assertEqual(parity.normalize_raw_mutation(raw["Mutations"][0]), result.projection["compiledMutations"][0])
        operation.assert_called_once()
        mutation.assert_called_once()
        self.assertEqual(before, raw)

    def test_1x_extensions_are_recorded_by_name_without_becoming_authority(self) -> None:
        raw = raw_report()
        raw.update(MapId="declared-map", AbMergeFormat={"authority": "fake"}, SourceEnvelope="fake")
        raw["Inputs"][0]["FutureInput"] = "private-value"
        raw["Output"]["FutureOutput"] = "private-value"
        raw["Issues"] = [{"Code": "input.address-space.truncated", "Severity": "Warning",
                          "Message": "synthetic", "OperationId": "copy", "Future/Member~": "private-value"}]
        result = reader.read_cli_report(raw, report_version="1x")
        self.assertEqual("cli-1x-v1", result.reader_version)
        self.assertEqual("declared-map", result.context["mapId"])
        self.assertEqual(["/AbMergeFormat", "/Inputs/0/FutureInput", "/Issues/0/Future~1Member~0",
                          "/Output/FutureOutput", "/SourceEnvelope"], result.unknown_members)
        self.assertNotIn("private-value", repr(result))
        self.assertNotIn("fake", repr(result))

    def test_unknown_members_in_operation_and_mutation_rows_are_refused(self) -> None:
        """Rows that carry write authority keep the ADR 0057 exact-member rule; nothing is dropped."""

        def processor_command(raw: dict[str, Any]) -> None:
            raw["Operations"][0].update(
                ProcessorId="processor", ToolBindingId="tool",
                ProcessorAllowedReadRanges=[{"Start": 0, "Length": 8, "EndExclusive": 8}],
                ProcessorAllowedWriteRanges=[{"Start": 0, "Length": 8, "EndExclusive": 8}],
                ExecutedCommands=[{"ExecutablePath": "C:/package/external-tools/tool.exe",
                                   "WorkingDirectory": "C:/staging", "Arguments": ["run"]}],
            )

        self.assertEqual([], reader.read_cli_report(raw_report(), report_version="1x").unknown_members)
        with_command = raw_report()
        processor_command(with_command)
        self.assertEqual([], reader.read_cli_report(with_command, report_version="1x").unknown_members)

        def operation(raw: dict[str, Any]) -> None:
            raw["Operations"][0]["AdditionalTargetRanges"] = [{"Start": 4096, "Length": 16, "EndExclusive": 4112}]

        def operation_range(raw: dict[str, Any]) -> None:
            raw["Operations"][0]["TargetRange"]["FutureCapacity"] = 9999

        def provenance(raw: dict[str, Any]) -> None:
            raw["Operations"][0]["Provenance"]["FutureSource"] = "x"

        def command(raw: dict[str, Any]) -> None:
            processor_command(raw)
            raw["Operations"][0]["ExecutedCommands"][0]["FutureArgument"] = "x"

        def processor_range(raw: dict[str, Any]) -> None:
            processor_command(raw)
            raw["Operations"][0]["ProcessorAllowedWriteRanges"][0]["FutureCapacity"] = 9999

        def mutation(raw: dict[str, Any]) -> None:
            raw["Mutations"][0]["FutureWrite"] = {"end": 9999}

        def mutation_range(raw: dict[str, Any]) -> None:
            raw["Mutations"][0]["TargetRange"]["FutureCapacity"] = 9999

        for change in (operation, operation_range, provenance, command, processor_range, mutation, mutation_range):
            with self.subTest(change=change.__name__):
                raw = raw_report()
                change(raw)
                with self.assertRaises(reader.ReportReaderError) as raised:
                    reader.read_cli_report(raw, report_version="1x")
                self.assertEqual("PREDECESSOR_REPORT_INVALID", raised.exception.code)

    def test_issue_codes_and_severities_are_preserved_without_classification(self) -> None:
        raw = raw_report()
        raw["Issues"] = [
            {"Code": "DP_SIZE_WARNING", "Severity": "warning"},
            {"Code": "profile.v2.compile.map-selection-invalid", "Severity": "error"},
            {"Code": "external-tool.process.start-failed", "Severity": "error"},
            {"Code": "future.code", "Severity": "info"},
        ]
        result = reader.read_cli_report(raw, report_version="v0916")
        self.assertEqual([{"code": issue["Code"], "severity": issue["Severity"], "source": "report"}
                          for issue in raw["Issues"]], result.issues)
        self.assertNotIn("status", result.projection)

    def test_rejected_preview_needs_no_output_or_compiled_operations(self) -> None:
        raw = raw_report()
        raw.update(Output=None, Operations=[], Mutations=[], CompilationFingerprint=None)
        raw["Issues"] = [{"Code": "profile.v2.compile.map-selection-invalid", "Severity": "error"}]
        result = reader.read_cli_report(raw, report_version="v0916")
        self.assertIsNone(result.context["output"])
        self.assertEqual([], result.projection["compiledOperations"])

    def test_stderr_only_codes_never_create_a_report(self) -> None:
        for raw in (None, "AB_FORMAT_CONFIGURATION_INVALID", {"stderr": "capability.readiness.runtime-dependency-blocked"}):
            with self.subTest(raw=raw), self.assertRaises(reader.ReportReaderError) as found:
                reader.read_cli_report(raw, report_version="1x")
            self.assertEqual("PREDECESSOR_REPORT_INVALID", found.exception.code)

    def test_malformed_format_or_unknown_version_fails_closed(self) -> None:
        mutations = [
            lambda raw: raw.pop("Operations"),
            lambda raw: raw["Operations"][0].pop("TargetRange"),
            lambda raw: raw["Mutations"][0].update(TargetRange={"Start": 0, "Length": 7, "EndExclusive": 8}),
            lambda raw: raw.update(Issues=[{"Code": "test", "Severity": "fatal"}]),
            lambda raw: raw.update(Issues=[{"Severity": "error"}]),
            lambda raw: raw.update(Operations="not-an-array"),
        ]
        for mutate in mutations:
            raw = raw_report()
            mutate(raw)
            with self.subTest(mutate=mutate), self.assertRaises(reader.ReportReaderError):
                reader.read_cli_report(raw, report_version="v0916")
        with self.assertRaises(reader.ReportReaderError):
            reader.read_cli_report(raw_report(), report_version="future")

    def test_reader_leaves_sequence_compiled_authority_and_range_checks_with_their_owner(self) -> None:
        raw = raw_report()
        authority = reader.read_cli_report(raw, report_version="v0916").projection
        projection = reader.read_cli_report(raw, report_version="v0916").projection
        parity.validate_report_sequence(authority_operations=authority["compiledOperations"],
                                       observed_operations=projection["compiledOperations"],
                                       observed_mutations=projection["compiledMutations"])
        parity.validate_report_projection_against_compiled_authority(projection, authority)
        parity.validate_semantic_report_ranges(projection, {"source": 8, "output-image": 8})
        raw["Operations"][0]["TargetRange"].update(Length=16, EndExclusive=16)
        widened = reader.read_cli_report(raw, report_version="v0916").projection
        with self.assertRaises(parity.ParityError):
            parity.validate_report_projection_against_compiled_authority(widened, authority)
        with self.assertRaises(parity.ParityError):
            parity.validate_semantic_report_ranges(widened, {"source": 8, "output-image": 8})
        raw = raw_report()
        raw["Operations"][0]["Sequence"] = 1
        reordered = reader.read_cli_report(raw, report_version="v0916").projection
        with self.assertRaises(parity.ParityError):
            parity.validate_report_sequence(authority_operations=authority["compiledOperations"],
                                           observed_operations=reordered["compiledOperations"],
                                           observed_mutations=reordered["compiledMutations"])


if __name__ == "__main__":
    unittest.main()
