// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.MemoryLayout;

/// <summary>Projects write declarations through ordered copy placements without executing or compiling firmware.</summary>
internal static class MemoryLayoutOutputWriteProjection
{
    internal static MemoryLayoutFactSet<MemoryLayoutOutputWrite> Create(
        CompiledComposition? composition, string addressSpaceId,
        IReadOnlyDictionary<string, string> slotsBySpace, IReadOnlyList<MemoryLayoutBankLocator> banks)
    {
        if (composition is null)
        {
            return MemoryLayoutFactSet<MemoryLayoutOutputWrite>.Unavailable(
                MemoryLayoutFactUnavailableReason.CompiledPlanNotResolved);
        }

        CompositionPlan plan = composition.Plan;
        ByteRange output = new(0, plan.OutputInitialization.Capacity);
        List<MemoryLayoutOutputWrite> writes = [];
        for (int index = 0; index < plan.OrderedOperations.Count; index++)
        {
            CompositionOperation operation = plan.OrderedOperations[index];
            InputSlice[]? sources = InputSources(plan, operation, index, slotsBySpace);
            if (sources is null)
            {
                return MemoryLayoutFactSet<MemoryLayoutOutputWrite>.Unavailable(
                    MemoryLayoutFactUnavailableReason.OutputLocationNotResolved);
            }
            if (IsTransport(composition, operation, sources))
            {
                continue;
            }
            int rangeCount = sources.Length == 0 ? operation.DeclaredWriteRanges.Count : sources.Length;
            for (int position = 0; position < rangeCount; position++)
            {
                InputSlice? source = sources.Length == 0 ? null : sources[position];
                ByteRange range = source?.TargetRange ?? operation.DeclaredWriteRanges[position];
                Resolution resolution = FindPlacements(plan, operation.TargetSpaceId, range, index + 1);
                Placement[] placements = resolution.Placements;
                if (range.Subtract([.. placements.Select(static placement => placement.OriginalRange), .. resolution.Consumed]).Count != 0 ||
                    placements.Any(placement => !output.Contains(placement.OutputRange)))
                {
                    return MemoryLayoutFactSet<MemoryLayoutOutputWrite>.Unavailable(
                        MemoryLayoutFactUnavailableReason.OutputLocationNotResolved);
                }
                foreach (Placement placement in placements)
                {
                    AddWrites(writes, operation, source, placement, addressSpaceId, banks);
                }
            }
            // A viewer key cannot distinguish aliases of the same exclusive-merge coordinates.
            if (operation.Kind == CompositionOperationKind.ExclusiveMerge &&
                writes.Select(static write => write.Key).Distinct().Count() != writes.Count)
            {
                return MemoryLayoutFactSet<MemoryLayoutOutputWrite>.Unavailable(
                    MemoryLayoutFactUnavailableReason.OutputLocationNotResolved);
            }
        }
        return MemoryLayoutFactSet<MemoryLayoutOutputWrite>.Known(writes.Distinct());
    }

    private static bool IsCopy(CompositionOperation operation)
    {
        return operation.Kind is CompositionOperationKind.CopyRange or CompositionOperationKind.ReplaceRange;
    }

    private static bool IsTransport(CompiledComposition composition, CompositionOperation operation, InputSlice[] sources)
    {
        if (!IsCopy(operation))
        {
            return false;
        }
        if (composition.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: { } context } &&
            context.Banks.Any(bank => MemoryLayoutProjector.IsBankSeed(operation, bank)))
        {
            return true;
        }
        // A copy of an input-cloned image carries selected content (for example TPB after relocation).
        // Other mutable-source copies only carry declarations made by earlier content operations.
        // Invariant: an input-clone copy has no source slice only when earlier writes cover its whole
        // source range. Those earlier writes are followed through this copy by FindPlacements, so
        // treating the copy as transport loses no byte.
        return sources.Length == 0 && composition.Plan.AddressSpaces.Any(space =>
            space.AddressSpaceId == operation.SourceSpaceId && space.Mutability == AddressSpaceMutability.Mutable);
    }

    /// <summary>Returns declared input slices, or null when a required input cannot be resolved.</summary>
    private static InputSlice[]? InputSources(CompositionPlan plan, CompositionOperation operation, int before,
        IReadOnlyDictionary<string, string> slotsBySpace)
    {
        if (operation.Kind == CompositionOperationKind.ExclusiveMerge)
        {
            // Report all possible writes in declared order, including coincident destinations.
            return operation.ExclusiveMergeSlots.All(candidate => plan.AddressSpaces.Any(space =>
                space.AddressSpaceId == candidate.SourceSpaceId && space.Mutability == AddressSpaceMutability.Immutable))
                ? [.. operation.ExclusiveMergeSlots.Select(static candidate => new InputSlice(
                    candidate.SlotId, candidate.SourceSpaceId, candidate.SourceWindow, candidate.DestinationRange))]
                : null;
        }
        if (!IsCopy(operation) || operation.SourceSpaceId is not { } sourceSpace ||
            operation.SourceRange is not { } sourceRange || sourceSpace == plan.OutputSpaceId)
        {
            return [];
        }
        if (slotsBySpace.TryGetValue(sourceSpace, out string? slot))
        {
            return [new InputSlice(slot, sourceSpace, sourceRange, operation.TargetRange)];
        }
        ImageInitialization? initialization = plan.Initializations.FirstOrDefault(candidate =>
            candidate.TargetSpaceId == sourceSpace);
        if (initialization?.ReferenceSpaceId is not { } reference)
        {
            // Inline General sources have a declared immutable space but no file-picker slot.
            return plan.AddressSpaces.Any(space => space.AddressSpaceId == sourceSpace && space.Mutability == AddressSpaceMutability.Immutable)
                ? [new InputSlice(null, sourceSpace, sourceRange, operation.TargetRange)] : [];
        }
        if (!slotsBySpace.TryGetValue(reference, out slot))
        {
            // A clone of a space that is not a bound input (for example a clone of a clone) can carry
            // input bytes this projection cannot attribute. Report the set as unresolved.
            return null;
        }
        // Clone initialization preserves offsets. Every earlier write into the clone (copy, fill, patch,
        // transform or processor) is followed from its own step, so its bytes are not attributed to the
        // input here. The rest still carries this input clone.
        ByteRange[] replaced = [.. plan.OrderedOperations.Take(before)
            .Where(candidate => candidate.TargetSpaceId == sourceSpace)
            .SelectMany(static candidate => candidate.DeclaredWriteRanges)];
        return [.. sourceRange.Subtract(replaced).Select(range => new InputSlice(slot, reference, range,
            range.Rebase(sourceRange.Start, operation.TargetRange.Start)))];
    }

    private static Resolution FindPlacements(CompositionPlan plan, string spaceId, ByteRange range, int after)
    {
        if (spaceId == plan.OutputSpaceId)
        {
            return new Resolution([new Placement(range, range)], []);
        }

        List<Placement> placements = [];
        List<ByteRange> consumed = [];
        List<ByteRange> remaining = [range];
        for (int index = after; index < plan.OrderedOperations.Count; index++)
        {
            CompositionOperation copy = plan.OrderedOperations[index];
            if (IsCopy(copy) && copy.SourceSpaceId == spaceId && copy.SourceRange is { } read)
            {
                foreach (ByteRange live in remaining)
                {
                    if (live.Intersect(read) is not { } intersection)
                    {
                        continue;
                    }
                    ByteRange target = intersection.Rebase(read.Start, copy.TargetRange.Start);
                    Resolution next = FindPlacements(plan, copy.TargetSpaceId, target, index + 1);
                    // The later copies answered in this copy's target; map both lists back to its source.
                    placements.AddRange(next.Placements.Select(placement => placement with
                    {
                        OriginalRange = placement.OriginalRange.Rebase(target.Start, intersection.Start),
                    }));
                    consumed.AddRange(next.Consumed.Select(dead => dead.Rebase(target.Start, intersection.Start)));
                }
            }
            if (copy.TargetSpaceId == spaceId && (IsCopy(copy) || copy.Kind == CompositionOperationKind.FillRange))
            {
                // A later content copy/fill can reuse this workspace for another placement. Do not carry
                // an earlier declaration across that reset. Scalar/processor overlays retain its geometry.
                // Overwritten bytes never reach the output, so they are consumed, not unresolved.
                consumed.AddRange(remaining.SelectMany(live => copy.DeclaredWriteRanges
                    .Select(write => live.Intersect(write)).OfType<ByteRange>()));
                remaining = [.. remaining.SelectMany(live => live.Subtract(copy.DeclaredWriteRanges))];
            }
        }
        return new Resolution([.. placements.Distinct().OrderBy(static placement => placement.OutputRange.Start)
            .ThenBy(static placement => placement.OriginalRange.Start)], [.. consumed]);
    }

    private static void AddWrites(List<MemoryLayoutOutputWrite> writes, CompositionOperation operation,
        InputSlice? source, Placement placement, string addressSpaceId, IReadOnlyList<MemoryLayoutBankLocator> banks)
    {
        long[] boundaries = [.. banks.Where(bank => bank.AddressSpaceId == addressSpaceId).Select(static bank => bank.Range.Start)
            .Concat(banks.Where(bank => bank.AddressSpaceId == addressSpaceId).Select(static bank => bank.Range.EndExclusive))
            .Where(placement.OutputRange.Contains)
            .Append(placement.OutputRange.Start).Append(placement.OutputRange.EndExclusive).Distinct().Order()];
        for (int index = 1; index < boundaries.Length; index++)
        {
            ByteRange output = ByteRange.FromStartEndExclusive(boundaries[index - 1], boundaries[index]);
            string? bankId = banks.FirstOrDefault(bank => bank.AddressSpaceId == addressSpaceId && bank.Range.Contains(output))?.BankId;
            // Back from the output to where the step wrote, then from there to the input slice.
            ByteRange? input = source is null ? null : output
                .Rebase(placement.OutputRange.Start, placement.OriginalRange.Start)
                .Rebase(source.TargetRange.Start, source.Range.Start);
            writes.Add(new MemoryLayoutOutputWrite(operation.OperationId,
                new FirmwareAddressedRange(addressSpaceId, output), source?.SlotId, source?.SpaceId, input, bankId));
        }
    }

    // Range is in the input; TargetRange is the same bytes where the step writes them.
    private sealed record InputSlice(string? SlotId, string SpaceId, ByteRange Range, ByteRange TargetRange);
    // OriginalRange is where the step wrote; OutputRange is the same bytes in the output.
    private sealed record Placement(ByteRange OriginalRange, ByteRange OutputRange);
    private sealed record Resolution(Placement[] Placements, ByteRange[] Consumed);
}
