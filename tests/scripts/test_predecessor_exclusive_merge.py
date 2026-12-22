"""ExclusiveMerge write authority is its merged slot destinations, never its outer bounds.

Payload-free written 1.x shapes: slots [0, 0x1000) and [0x3000, 0x4000) leave a gap that the
operation's descriptive outer bounds [0, 0x4000) cover but the operation never writes.
"""

from __future__ import annotations

import copy
import unittest

from scripts import predecessor_validation as validation
from scripts import v0916_parity_certification as parity
from tests.scripts.predecessor_test_support import (
    _written_mutation, _written_operation, _written_report, _written_span,
)
from tests.scripts.test_predecessor_owner_answers import TEMPORARY, TOOL, evidence


SLOTS = (("dp-input", 0, 0x1000), ("tp-input", 0x3000, 0x4000))
CAPACITIES = {"dp-input": 0x4000, "tp-input": 0x4000, "output-image": 0x4000}
RANGE_OPTIONS = {"declared_overlap": True, "declared_work_ranges": {}, "audited_processor_writes": True}


def exclusive_merge(sequence=100, slots=SLOTS, *, target="output-image"):
    """The written row: the outer bounds are [min, max) of the slot destinations."""
    starts = [start for _, start, _ in slots]
    ends = [end for _, _, end in slots]
    row = _written_operation("overlay-selected-inputs", sequence, "ExclusiveMerge", "Reject", None,
                             (target, min(starts), max(ends)))
    row.update(
        ExclusiveMergeSlots=[{"SlotId": space, "SourceSpaceId": space, "SourceWindow": _written_span(start, end),
                              "DestinationRange": _written_span(start, end)} for space, start, end in slots],
        ExclusiveMergeWriteRanges=[_written_span(start, end) for _, start, end in sorted(slots, key=lambda s: s[1])])
    return row


def gap_copy(sequence, start=0x1000, end=0x3000):
    return _written_operation(f"copy-{start:x}", sequence, "CopyRange", "Reject",
                              ("dp-input", start, end), ("output-image", start, end))


def merge_report(operations, changed):
    return _written_report(
        "standard-merge", "Merge", [("dp-input", 0x4000, "a" * 64), ("tp-input", 0x4000, "b" * 64)],
        operations, [_written_mutation(row, count) for row, count in zip(operations, changed)], [],
        committed=False, output_size=0x4000, output_sha256="c" * 64)


def verdict(raw, *, exit_code=0):
    return validation.side_execution_verdict([evidence(raw, exit_code=exit_code)], capacities=CAPACITIES,
                                              complete=False)


class ExclusiveMergeOverlapTests(unittest.TestCase):
    def test_a_neighbouring_write_in_the_gap_is_not_an_overlap(self):
        for label, operations in (("before", [gap_copy(50), exclusive_merge(100)]),
                                  ("after", [exclusive_merge(100), gap_copy(200)])):
            with self.subTest(neighbour=label):
                raw = merge_report(operations, [0x2000, 0x2000])
                projection = evidence(raw).projection
                parity.validate_semantic_report_ranges(projection, CAPACITIES, **RANGE_OPTIONS)
                self.assertEqual(("ready", []), (verdict(raw).status, verdict(raw).failures))

    def test_a_neighbouring_write_into_a_slot_is_still_an_overlap(self):
        for start, end in ((0x0800, 0x1800), (0x1000, 0x3001), (0, 0x4000)):
            for label, operations in (("before", [gap_copy(50, start, end), exclusive_merge(100)]),
                                      ("after", [exclusive_merge(100), gap_copy(200, start, end)])):
                with self.subTest(neighbour=label, start=start, end=end):
                    projection = evidence(merge_report(operations, [0, 0])).projection
                    with self.assertRaises(parity.ParityError) as raised:
                        parity.validate_semantic_report_ranges(projection, CAPACITIES, **RANGE_OPTIONS)
                    self.assertEqual("PARITY_REPORT_RANGE_INVALID", raised.exception.code)

    def test_replace_existing_is_refused_even_when_an_earlier_target_covers_every_slot(self):
        covering = gap_copy(50, 0, 0x4000)
        merge = exclusive_merge(100)
        merge["OverlapPolicy"] = "ReplaceExisting"
        raw = merge_report([covering, merge], [0x4000, 0x2000])
        projection = evidence(raw).projection
        parity.validate_report_projection_against_compiled_authority(projection, projection)
        with self.assertRaises(parity.ParityError) as raised:
            parity.validate_semantic_report_ranges(projection, CAPACITIES, **RANGE_OPTIONS)
        self.assertEqual("PARITY_REPORT_RANGE_INVALID", raised.exception.code)
        self.assertEqual("invalid", verdict(raw).status)

    def test_write_ranges_must_lie_inside_the_outer_bounds_without_overlap(self):
        projection = evidence(merge_report([exclusive_merge()], [0x2000])).projection
        for writes in ([], [(0, 0x1000), (0x0800, 0x4000)], [(0, 0x1000), (0x3000, 0x4001)]):
            with self.subTest(writes=writes):
                changed = copy.deepcopy(projection)
                changed["compiledOperations"][0]["exclusiveMergeWriteRanges"] = [
                    {"addressSpace": "output-image", "start": start, "endExclusive": end} for start, end in writes]
                with self.assertRaises(parity.ParityError) as raised:
                    parity.validate_semantic_report_ranges(changed, {**CAPACITIES, "output-image": 0x5000},
                                                           **RANGE_OPTIONS)
                self.assertEqual("PARITY_REPORT_RANGE_INVALID", raised.exception.code)

    def test_slot_reads_are_held_to_their_source_capacity(self):
        raw = merge_report([exclusive_merge()], [0x2000])
        projection = evidence(raw).projection
        parity.validate_semantic_report_ranges(projection, CAPACITIES, **RANGE_OPTIONS)
        with self.assertRaises(parity.ParityError) as raised:
            parity.validate_semantic_report_ranges(projection, {**CAPACITIES, "tp-input": 0x3fff}, **RANGE_OPTIONS)
        self.assertEqual("PARITY_REPORT_RANGE_INVALID", raised.exception.code)


class ExclusiveMergeMutationTests(unittest.TestCase):
    def assert_refused(self, projection):
        with self.assertRaises(parity.ParityError) as raised:
            parity.validate_report_projection_against_compiled_authority(projection, projection)
        self.assertEqual("PARITY_PROVENANCE_INVALID", raised.exception.code)
        with self.assertRaises(parity.ParityError) as raised:
            parity.validate_semantic_report_ranges(projection, CAPACITIES, **RANGE_OPTIONS)
        self.assertEqual("PARITY_REPORT_RANGE_INVALID", raised.exception.code)

    def test_mutation_names_the_outer_bounds_and_counts_only_written_bytes(self):
        raw = merge_report([exclusive_merge()], [0x2000])
        projection = evidence(raw).projection
        parity.validate_report_projection_against_compiled_authority(projection, projection)
        parity.validate_semantic_report_ranges(projection, CAPACITIES, **RANGE_OPTIONS)
        self.assertEqual("ready", verdict(raw).status)

    def test_missing_write_ranges_raise_a_named_parity_error_for_a_valid_mutation(self):
        projection = evidence(merge_report([exclusive_merge()], [0x2000])).projection
        operation = projection["compiledOperations"][0]
        operation.pop("exclusiveMergeWriteRanges")
        with self.assertRaises(parity.ParityError) as raised:
            parity.validate_report_projection_against_compiled_authority(projection, projection)
        self.assertEqual("PARITY_PROVENANCE_INVALID", raised.exception.code)
        self.assertIn(operation["operationId"], str(raised.exception))
        self.assertIn("exclusiveMergeWriteRanges", str(raised.exception))

    def test_a_mutation_write_in_the_gap_fails(self):
        for start, end in ((0x1000, 0x3000), (0x1000, 0x1001), (0, 0x1000), (0x3000, 0x4000)):
            with self.subTest(start=start, end=end):
                raw = merge_report([exclusive_merge()], [end - start])
                raw["Mutations"][0]["TargetRange"] = _written_span(start, end)
                self.assert_refused(evidence(raw).projection)
                self.assertEqual("invalid", verdict(raw).status)

    def test_changed_bytes_beyond_the_write_ranges_fail(self):
        raw = merge_report([exclusive_merge()], [0x2001])
        self.assert_refused(evidence(raw).projection)
        self.assertEqual("invalid", verdict(raw).status)


class ExclusiveMergeRejectionTests(unittest.TestCase):
    def rejected_report(self):
        raw = merge_report([exclusive_merge()], [])
        raw.update(Output=None, Issues=[{"Code": "execution.exclusive-merge.overlap", "Severity": "Error"}])
        row = raw["Operations"][0]
        row.update(Status="Skipped", Issues=[{
            "Code": "execution.exclusive-merge.overlap", "Severity": "error", "Message": "synthetic",
            "OperationId": row["OperationId"]}])
        return raw

    def test_a_refused_exclusive_merge_is_a_typed_candidate_rejection(self):
        result = verdict(self.rejected_report(), exit_code=1)
        self.assertEqual(("rejected", []), (result.status, result.failures))
        self.assertEqual(validation.RollingOutcome("candidate-rejects", None), validation.rolling_outcome(
            {"status": "output"}, {"status": result.status}, {"output": None, "precursor": None}, []))

    def test_skipped_write_ranges_keep_their_intrinsic_format_checks(self):
        projection = evidence(self.rejected_report(), exit_code=1).projection
        parity.validate_semantic_report_ranges(projection, CAPACITIES, skipped_rejection=True)
        for change in (
            lambda op: op.pop("exclusiveMergeWriteRanges"),
            lambda op: op["exclusiveMergeWriteRanges"][0].update(endExclusive=0),
            lambda op: op["exclusiveMergeWriteRanges"][0].update(addressSpace="other-space"),
            lambda op: op["exclusiveMergeWriteRanges"][0].update(start=True),
        ):
            changed = copy.deepcopy(projection)
            change(changed["compiledOperations"][0])
            with self.subTest(change=change), self.assertRaises(parity.ParityError) as raised:
                parity.validate_semantic_report_ranges(changed, CAPACITIES, skipped_rejection=True)
            self.assertEqual("PARITY_REPORT_RANGE_INVALID", raised.exception.code)

    def test_skipped_slot_windows_keep_their_intrinsic_format_checks(self):
        projection = evidence(self.rejected_report(), exit_code=1).projection
        parity.validate_semantic_report_ranges(projection, CAPACITIES, skipped_rejection=True)
        for fields in ({"endExclusive": 0}, {"addressSpace": "other-space"}, {"start": True}):
            changed = copy.deepcopy(projection)
            changed["compiledOperations"][0]["exclusiveMergeSlots"][0]["sourceWindow"].update(fields)
            with self.subTest(fields=fields), self.assertRaises(parity.ParityError) as raised:
                parity.validate_semantic_report_ranges(changed, CAPACITIES, skipped_rejection=True)
            self.assertEqual("PARITY_REPORT_RANGE_INVALID", raised.exception.code)


class ExclusiveMergeWorkSpaceReadTests(unittest.TestCase):
    """Decision 271: a slot that reads a processor's work space names its read and stays in an allowed write."""

    def report(self, window):
        command = {"ExecutablePath": str(TOOL), "WorkingDirectory": str(TEMPORARY / "work"),
                   "Arguments": ["AB_MODE", str(TEMPORARY / "work" / "output.bin")]}
        start, end = window
        merge = exclusive_merge(800, (("ab-combiner-work", 0x1000, 0x1000 + end - start),))
        merge["ExclusiveMergeSlots"][0]["SourceWindow"] = _written_span(start, end)
        operations = [
            _written_operation("copy-to-combiner-work", 500, "CopyRange", "Reject",
                               ("dp-input", 0, 16), ("ab-combiner-work", 0, 16)),
            _written_operation("run-ab-combiner", 700, "RunExternalProcessor", "ReplaceExisting", None,
                               ("ab-combiner-work", 0, 16), processor={
                                   "id": "nfc.synthetic.ab-combiner-v1", "writes": [(10, 12)], "commands": [command]}),
            merge,
        ]
        return merge_report(operations, [16, 2, end - start])

    def test_a_slot_read_inside_the_processor_write_range_is_accepted(self):
        result = verdict(self.report((10, 12)))
        self.assertEqual(("ready", []), (result.status, result.failures))

    def test_a_slot_read_spanning_adjacent_processor_write_ranges_is_refused(self):
        # Decision 271 requires one containing range, even for adjacent ranges (contract lines 662-668).
        for window in ((10, 11), (11, 12), (10, 12)):
            raw = self.report(window)
            raw["Operations"][1]["ProcessorAllowedWriteRanges"] = [_written_span(10, 11), _written_span(11, 12)]
            with self.subTest(window=window):
                result = verdict(raw)
                expected = ("invalid", [validation.Failure(
                    "PREDECESSOR_REPORT_INVALID", "preview",
                    "later work-space read outside every processor allowed write range")]) if window == (10, 12) else ("ready", [])
                self.assertEqual(expected, (result.status, result.failures))

    def test_a_slot_read_outside_the_processor_write_range_is_refused(self):
        for window in ((8, 12), (10, 13), (0, 2)):
            with self.subTest(window=window):
                result = verdict(self.report(window))
                self.assertEqual(("invalid", [validation.Failure(
                    "PREDECESSOR_REPORT_INVALID", "preview",
                    "later work-space read outside every processor allowed write range")]),
                    (result.status, result.failures))

    def test_an_exclusive_merge_without_slots_has_no_named_read(self):
        item = evidence(self.report((10, 12)))
        projection = copy.deepcopy(item.projection)
        projection["compiledOperations"][-1]["exclusiveMergeSlots"] = []
        failures = validation._processor_write_audit_failures(
            "preview", projection, item.context, projection,
            declared_work_ranges={"ab-combiner-work": [(0, 16)]})
        self.assertEqual([validation.Failure("PREDECESSOR_REPORT_INVALID", "preview",
                                             "later operation has no named read range")], failures)


if __name__ == "__main__":
    unittest.main()
