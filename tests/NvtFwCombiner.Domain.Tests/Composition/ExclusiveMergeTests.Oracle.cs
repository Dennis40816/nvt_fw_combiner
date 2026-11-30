// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

public sealed partial class ExclusiveMergeTests
{
    /// <summary>Fixed seeds for generated placement and byte-content properties.</summary>
    public static TheoryData<int> OracleSeeds => [.. Enumerable.Range(0, 128)];

    /// <summary>Generated N-slot plans agree with an independent, source-first byte-grid oracle.</summary>
    [Theory]
    [MemberData(nameof(OracleSeeds))]
    public void GeneratedPlansMatchNaiveByteOracle(int seed)
    {
        OracleCase example = GenerateOracleCase(seed);

        CompositionExecutionResult actual = CompositionEngine.Execute(example.Plan, new CompositionExecutionInput(example.Inputs));

        Assert.Equal(example.Status, actual.Status);
        Assert.Equal(example.Output, actual.OutputBytes.ToArray());
        Assert.Equal(example.Conflicts, ReadConflictSignatures(actual));
        Assert.Equal(example.Conflicts.Length == 0 ? 0 : 1, actual.Issues.Count);
    }

    private static OracleCase GenerateOracleCase(int seed)
    {
        Random random = new(seed);
        List<ExclusiveMergeSlot> slots = [];
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal);
        List<(string Slot, byte Value)>[] grid = [.. Enumerable.Range(0, 16)
            .Select(static _ => new List<(string Slot, byte Value)>())];
        int slotCount = random.Next(1, 7);
        for (int index = 0; index < slotCount; index++)
        {
            string id = FormattableString.Invariant($"slot{index}");
            byte[] source = [.. Enumerable.Range(0, 12)
                .Select(_ => random.Next(4) == 0 ? (byte)random.Next(0xFF) : (byte)0xFF)];
            int sourceStart = random.Next(6);
            int length = random.Next(1, 7);
            int destinationStart = random.Next(17 - length);
            ExclusiveMergeSlot slot = Slot(id, sourceStart, length, destinationStart);
            inputs.Add(id, source);
            slots.Add(slot);
            // Independent oracle: place each source window into a grid first.
            // It never asks the operation or executor for destination membership or write ranges.
            for (int offset = 0; offset < length; offset++)
            {
                byte value = source[sourceStart + offset];
                if (value != 0xFF)
                {
                    grid[destinationStart + offset].Add((id, value));
                }
            }
        }
        byte fill = seed % 2 == 0 ? (byte)0 : (byte)0xFF;
        byte[] output = [.. grid.Select(values => values.Count == 1 ? values[0].Value : fill)];
        string[] signatures = [.. grid.Select(static values => values.Count < 2 ? string.Empty
            : string.Join(',', values.Select(static value => value.Slot)))];
        List<string> conflicts = [];
        for (int start = 0; start < signatures.Length;)
        {
            int end = start + 1;
            while (end < signatures.Length && signatures[end] == signatures[start])
            {
                end++;
            }
            if (signatures[start].Length > 0)
            {
                conflicts.Add(FormattableString.Invariant($"{start}:{end - start}:{signatures[start]}"));
            }
            start = end;
        }
        return new OracleCase(CreatePlan(slots, inputs, fill: fill), inputs,
            conflicts.Count == 0 ? CompositionExecutionStatus.Succeeded : CompositionExecutionStatus.Failed,
            conflicts.Count == 0 ? output : [], [.. conflicts]);
    }

    private static string[] ReadConflictSignatures(CompositionExecutionResult result)
    {
        ExclusiveMergeOverlapFailure? failure = result.Issues.Count > 0 ? result.Issues[0].ExclusiveMergeOverlap : null;
        return failure is null ? [] : [.. failure.Ranges.Select(static item =>
            FormattableString.Invariant($"{item.Range.Start}:{item.Range.Length}:{string.Join(',', item.SlotIds)}"))];
    }

    private sealed record OracleCase(
        CompositionPlan Plan,
        Dictionary<string, byte[]> Inputs,
        CompositionExecutionStatus Status,
        byte[] Output,
        string[] Conflicts);
}
