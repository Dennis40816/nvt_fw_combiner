using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        private CompositionOperation LowerOmittedSeedFirstWrite(IcStep step, CompositionOperation operation)
        {
            return (selection.Plan.Kind is ExperienceIds.StandardMerge or ExperienceIds.AbMerge) &&
                selection.Plan.Initial.Kind == IcInitialKind.Blank
                ? OmittedCoveringSeed.LowerFirstWrite(operation, Operations, ResolveOmittedCoveringSeeds(step))
                : operation;
        }

        private IEnumerable<OmittedCoveringSeed> ResolveOmittedCoveringSeeds(IcStep overlay)
        {
            foreach (IcStep seed in selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post)
                         .TakeWhile(candidate => !ReferenceEquals(candidate, overlay)))
            {
                if (seed.Kind != IcStepKind.Copy || seed.From is not IcEndpoint.Region { Offset: 0, Length: null } from ||
                    seed.To is not IcEndpoint.Region { Offset: 0, Length: null } to ||
                    !selection.Layout.Inputs.TryGetValue(from.Space, out IcInput? input) ||
                    !selection.Plan.UsesInputs.Contains(input.Id, StringComparer.Ordinal) ||
                    seed.When.Conditions is not [WhenCondition<IcFactValue>.Present present] ||
                    !StringComparer.Ordinal.Equals(present.FactId, input.Id) ||
                    (selection.Plan.Initial.Length is not { FurthestPlacementEnd: true } &&
                        (request.Inputs.Any(binding => binding.SlotId == input.Id) ||
                         IcRuleSelector.Matches(seed.When, selection.Facts, seed.Mark))))
                {
                    continue;
                }

                IcAddressedRange source = IcRuleRanges.Resolve(selection.Layout, from);
                IcAddressedRange target = IcRuleRanges.Resolve(selection.Layout, to);
                IcRegion? wholeRegion = ResolveWholeSeedRegion(from, to, source.Range, target.Range);
                if (wholeRegion is null || !CanReadOmittedSeed(input, source.Range, seed.Mark))
                {
                    continue;
                }

                if (selection.Plan.Initial.Length is { FurthestPlacementEnd: true } &&
                    target.Space == CompositionAddressSpaceIds.OutputImage)
                {
                    // The omitted seed covers the actual output root, which may
                    // now end before the physical map's template boundary.
                    target = target with
                    {
                        Range = new ByteRange(target.Range.Start,
                            Math.Min(target.Range.Length, Spaces[target.Space].Length))
                    };
                    source = source with { Range = target.Range };
                }

                yield return new OmittedCoveringSeed(CompositionOperationKind.CopyRange, seed.Overlap!.Value,
                    IsEarlier: true,
                    OmittableSingletonInput: !input.Required && input.MinimumCount == 0 && input.MaximumCount == 1,
                    InactiveBecauseInputAbsent: !request.Inputs.Any(binding => binding.SlotId == input.Id), SameWholeRegion: true,
                    target.Space, source.Range, target.Range,
                    AuthorizedWrite: target.Space == CompositionAddressSpaceIds.OutputImage &&
                        CanWriteOmittedSeed(wholeRegion) &&
                        Spaces.TryGetValue(target.Space, out AddressSpace? space) &&
                        space.Mutability == AddressSpaceMutability.Mutable && space.Contains(target.Range))
                {
                    PartialCapturedSeed = selection.Plan.Initial.Length is { FurthestPlacementEnd: true } &&
                        request.Inputs.Any(binding => binding.SlotId == input.Id && binding.Length < target.Range.Length),
                };
            }
        }

        private IcRegion? ResolveWholeSeedRegion(
            IcEndpoint.Region from, IcEndpoint.Region to, ByteRange source, ByteRange target)
        {
            IcRegion sourceView = selection.Layout.Regions[from.RegionId];
            IcRegion targetView = selection.Layout.Regions[to.RegionId];
            // Admit operation aliases only in their endpoint spaces when both
            // cover exactly one whole canonical map region; aliases grant no access.
            IcRegion[] regions = [.. selection.Layout.Regions.Values.Where(region =>
                region.Origin == "map" && region.Range == source && region.Range == target &&
                (sourceView.Origin == "map" ? sourceView.Id == region.Id :
                    sourceView.Origin == "operation" && sourceView.Space == from.Space) &&
                (targetView.Origin == "map" ? targetView.Id == region.Id :
                    targetView.Origin == "operation" && targetView.Space == to.Space))];
            return regions is [IcRegion wholeRegion] ? wholeRegion : null;
        }

        private bool CanWriteOmittedSeed(IcRegion wholeRegion)
        {
            Dictionary<string, FirmwareRegion> chain = new(StringComparer.Ordinal);
            for (IcRegion current = wholeRegion; ;)
            {
                if (current.Origin != "map" || current.Space != wholeRegion.Space ||
                    !current.Range.Contains(wholeRegion.Range) || current.Access is not ("explicit" or "whole") ||
                    !chain.TryAdd(current.Id, IcContractProjector.ProjectRegion(current, selection.Plan.Mark)))
                {
                    return false;
                }
                if (current.Parent is not { } parent)
                {
                    return chain.Values.All(region =>
                        CompiledRegionAccessContract.AllowsPhysicalTarget(region, wholeRegion.Range, chain));
                }
                if (!selection.Layout.Regions.TryGetValue(parent, out IcRegion? ancestor))
                {
                    return false;
                }
                current = ancestor;
            }
        }

        private bool CanReadOmittedSeed(IcInput input, ByteRange range, SourceMark mark)
        {
            try
            {
                // An absent envelope source uses the resolved map, as in product
                // lowering; other inputs must prove coverage from their declaration.
                AddressSpace space = selection.Layout.SourceEnvelope is { Binding.AllowsAbsentSource: true } envelope &&
                    envelope.Binding.SourceSlotId == input.Id
                    ? IcRuleInputGeometry.CreateRuleInputAddressSpace(input, input.Id, ResolveExtent(selection.Layout.Size), mark)
                    : IcRuleInputGeometry.CreateDeclaredRuleInputAddressSpace(input, mark);
                return space.Contains(range);
            }
            catch (IcBindingException)
            {
                // An absent input with unprovable source coverage cannot be a seed.
                return false;
            }
        }
    }
}
