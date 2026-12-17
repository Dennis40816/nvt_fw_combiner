using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.MemoryLayout;

public static partial class MemoryLayoutProjector
{
    // Attribution is a read-only projection of accepted inputs and the compiled plan.
    // It never replaces the segment's exact writer, operations, or logical group.
    private sealed class ContentSourceProjection
    {
        private readonly CompositionPlan _plan;
        private readonly bool _abMerge;
        private readonly IReadOnlyList<FirmwareRegion> _canonicalRegions;
        private readonly Dictionary<string, MemoryLayoutContentSource> _inputs = new(StringComparer.Ordinal);

        public ContentSourceProjection(
            CompiledComposition composition,
            Dictionary<string, string> slotsBySpace,
            Dictionary<string, AuthoringSlotState> statesById, bool declarationsOnly = false)
        {
            _plan = composition.Plan;
            _abMerge = composition.V2Details.ExperienceId == ExperienceIds.AbMerge &&
                composition.V2Details.Provenance.Context is IPhysicalCompilationContext;
            _canonicalRegions = composition.V2Details.Provenance.Context is IPhysicalCompilationContext map
                ? map.Geometry.Regions
                : [];
            StringComparer pathComparer = OperatingSystem.IsWindows()
                ? StringComparer.OrdinalIgnoreCase
                : StringComparer.Ordinal;
            var identities = new Dictionary<string, Dictionary<FileStamp, string>>(pathComparer);
            foreach ((string spaceId, string slotId) in slotsBySpace.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
            {
                if (declarationsOnly)
                {
                    _inputs.Add(spaceId, new MemoryLayoutContentSource(spaceId, slotId, slotId));
                    continue;
                }
                AuthoringSlotState state = statesById[slotId];
                if (!IsAdmitted(state) || state.SelectedPath is null || state.FileStamp is not { } stamp)
                {
                    continue;
                }

                string path = Path.GetFullPath(state.SelectedPath);
                if (!identities.TryGetValue(path, out Dictionary<FileStamp, string>? stamps))
                {
                    stamps = [];
                    identities.Add(path, stamps);
                }

                if (!stamps.TryGetValue(stamp, out string? identity))
                {
                    identity = FormattableString.Invariant($"artifact-{_inputs.Count}");
                    stamps.Add(stamp, identity);
                }

                _inputs.Add(spaceId, new MemoryLayoutContentSource(spaceId, slotId, identity));
            }
            if (composition.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: { } banks } &&
                _inputs.TryGetValue(banks.Reference.ArtifactId, out MemoryLayoutContentSource? reference))
            {
                foreach (CompiledReferenceBank bank in banks.Banks)
                {
                    _inputs.Add(bank.Reference.ArtifactId, declarationsOnly
                        ? new MemoryLayoutContentSource(bank.Reference.ArtifactId, reference.SourceSlotId, reference.ArtifactIdentity) : reference);
                }
            }
        }

        public IReadOnlyDictionary<string, MemoryLayoutContentSource> Inputs => _inputs;

        public MemoryLayoutContentSource? Initial(ByteRange range)
        {
            return Resolve(_plan.OutputSpaceId, range, 0, allowRoundTrip: false)?.Source;
        }

        public MemoryLayoutContentSource? After(ByteRange range)
        {
            return Resolve(_plan.OutputSpaceId, range, _plan.OrderedOperations.Count,
                allowRoundTrip: _abMerge && _canonicalRegions.Any(region =>
                    region.Kind == FirmwareRegionKind.Code && region.Range.Contains(range)))?.Source;
        }

        public System.Collections.ObjectModel.ReadOnlyCollection<ByteRange> FindOutputLocations(
            string sourceSpaceId, ByteRange sourceRange, IReadOnlyList<MemoryLayoutSegment> segments,
            int operationCount, bool sourcePosition = false)
        {
            List<ByteRange> locations = [];
            if (sourcePosition)
            {
                locations.AddRange(_plan.OrderedOperations.Where(operation => operation.TargetSpaceId == _plan.OutputSpaceId)
                    .SelectMany(static operation => operation.ExclusiveMergeSlots)
                    .Where(slot => slot.SourceSpaceId == sourceSpaceId && slot.SourceWindow.Contains(sourceRange))
                    .Select(slot => new ByteRange(checked(slot.DestinationRange.Start + sourceRange.Start - slot.SourceWindow.Start), sourceRange.Length)));
            }
            foreach (MemoryLayoutSegment segment in segments)
            {
                ResolvedContentSlice? slice = Resolve(_plan.OutputSpaceId, segment.Range, operationCount,
                    allowRoundTrip: _abMerge && segment.CanonicalRegion?.Kind == FirmwareRegionKind.Code);
                if (slice is null || slice.Source.SourceSpaceId != sourceSpaceId || !slice.Range.Contains(sourceRange))
                {
                    continue;
                }

                var outputRange = new ByteRange(
                    checked(segment.Range.Start + sourceRange.Start - slice.Range.Start), sourceRange.Length);
                ResolvedContentSlice? exact = Resolve(_plan.OutputSpaceId, outputRange, operationCount,
                    allowRoundTrip: false, traceKind: sourcePosition ? ContentTraceKind.Provenance : ContentTraceKind.ExactLocation);
                if (exact is not null && exact.Source.SourceSpaceId == sourceSpaceId && exact.Range == sourceRange)
                {
                    locations.Add(outputRange);
                }
            }
            return Array.AsReadOnly(locations.Distinct().OrderBy(static range => range.Start).ToArray());
        }

        private ResolvedContentSlice? Resolve(
            string spaceId, ByteRange range, int before, bool allowRoundTrip,
            ContentTraceKind traceKind = ContentTraceKind.Provenance)
        {
            if (_inputs.TryGetValue(spaceId, out MemoryLayoutContentSource? input))
            {
                return new ResolvedContentSlice(input, range);
            }

            int writerIndex = LastWriter(spaceId, range, before);
            if (writerIndex < 0)
            {
                ImageInitialization? initialization = _plan.Initializations.FirstOrDefault(
                    candidate => candidate.TargetSpaceId == spaceId);
                return initialization?.ReferenceSpaceId is { } reference && _inputs.TryGetValue(reference, out input)
                    ? new ResolvedContentSlice(input, range)
                    : null;
            }

            CompositionOperation writer = _plan.OrderedOperations[writerIndex];
            if (writer.Kind == CompositionOperationKind.ExclusiveMerge)
            {
                ExclusiveMergeSlot[] sources = [.. writer.ExclusiveMergeSlots
                    .Where(slot => _inputs.ContainsKey(slot.SourceSpaceId) && slot.DestinationRange.Overlaps(range))];
                // Multiple known contributors retain their declarations; none is a winner.
                return sources.Length == 1 && sources[0].DestinationRange.Contains(range)
                    ? Resolve(sources[0].SourceSpaceId,
                        new ByteRange(checked(sources[0].SourceWindow.Start + range.Start - sources[0].DestinationRange.Start), range.Length),
                        writerIndex, allowRoundTrip: false, traceKind)
                    : null;
            }
            if (writer.Kind is CompositionOperationKind.RunExternalProcessor or
                CompositionOperationKind.PatchScalar or CompositionOperationKind.TransformScalar)
            {
                return traceKind == ContentTraceKind.ExactLocation
                    ? null
                    : Resolve(spaceId, range, writerIndex, allowRoundTrip, traceKind);
            }

            if (!OperationWritesRange(writer, range))
            {
                // A mixed slice has no single proven content owner.
                return null;
            }

            if (writer.Kind is not (CompositionOperationKind.CopyRange or CompositionOperationKind.ReplaceRange) ||
                writer.SourceSpaceId is not { } sourceSpace || writer.SourceRange is not { } sourceRange ||
                sourceSpace == _plan.OutputSpaceId)
            {
                return null;
            }

            var sourceSlice = new ByteRange(checked(sourceRange.Start + range.Start - writer.TargetRange.Start), range.Length);
            ResolvedContentSlice? source = Resolve(sourceSpace, sourceSlice, writerIndex, allowRoundTrip: false,
                traceKind: traceKind);
            return source ?? (allowRoundTrip && spaceId == _plan.OutputSpaceId &&
                writer.Kind == CompositionOperationKind.CopyRange
                    ? RoundTripOwner(writerIndex, range, sourceSlice)
                    : null);
        }

        private ResolvedContentSlice? RoundTripOwner(int importIndex, ByteRange outputSlice, ByteRange workSlice)
        {
            CompositionOperation import = _plan.OrderedOperations[importIndex];
            string workSpace = import.SourceSpaceId!;
            if (!_plan.Initializations.Any(initialization => initialization.TargetSpaceId == workSpace))
            {
                return null;
            }

            int processorIndex = LastWriter(workSpace, workSlice, importIndex);
            if (processorIndex < 0)
            {
                return null;
            }

            CompositionOperation processor = _plan.OrderedOperations[processorIndex];
            if (processor.Kind != CompositionOperationKind.RunExternalProcessor ||
                !OperationWritesRange(processor, workSlice))
            {
                return null;
            }

            int stagingIndex = LastWriter(workSpace, workSlice, processorIndex);
            if (stagingIndex < 0)
            {
                return null;
            }

            CompositionOperation staging = _plan.OrderedOperations[stagingIndex];
            if (staging.Kind != CompositionOperationKind.CopyRange ||
                staging.SourceSpaceId != _plan.OutputSpaceId || staging.SourceRange is not { } stagedOutput ||
                !staging.TargetRange.Contains(workSlice) ||
                checked(stagedOutput.Start + workSlice.Start - staging.TargetRange.Start) != outputSlice.Start)
            {
                return null;
            }

            // The effective staging writer must still describe the current output owner.
            // Any later overlapping output write makes this proof ambiguous.
            for (int index = stagingIndex + 1; index < importIndex; index++)
            {
                CompositionOperation intervening = _plan.OrderedOperations[index];
                if (intervening.TargetSpaceId == _plan.OutputSpaceId &&
                    intervening.DeclaredWriteRanges.Any(outputSlice.Overlaps))
                {
                    return null;
                }
            }

            return Resolve(_plan.OutputSpaceId, outputSlice, stagingIndex, allowRoundTrip: false);
        }

        private int LastWriter(string spaceId, ByteRange range, int before)
        {
            for (int index = before - 1; index >= 0; index--)
            {
                CompositionOperation operation = _plan.OrderedOperations[index];
                if (operation.TargetSpaceId == spaceId && operation.DeclaredWriteRanges.Any(range.Overlaps))
                {
                    return index;
                }
            }

            return -1;
        }

        private sealed record ResolvedContentSlice(MemoryLayoutContentSource Source, ByteRange Range);

        private enum ContentTraceKind
        {
            Provenance,
            ExactLocation,
        }
    }
}
