using NvtFwCombiner.Domain.Composition;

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
                    request.Inputs.Any(binding => binding.SlotId == input.Id) ||
                    IcRuleSelector.Matches(seed.When, selection.Facts, seed.Mark))
                {
                    continue;
                }

                IcAddressedRange source = IcRuleRanges.Resolve(selection.Layout, from);
                IcAddressedRange target = IcRuleRanges.Resolve(selection.Layout, to);
                // Operation slices may name a complete canonical map region, but
                // slices alone never grant region identity or write authority.
                IcRegion? wholeRegion = ResolveWholeSeedRegion(from, to, source.Range, target.Range);
                if (wholeRegion is null || !CanReadOmittedSeed(input, source.Range, seed.Mark))
                {
                    continue;
                }

                yield return new OmittedCoveringSeed(CompositionOperationKind.CopyRange, seed.Overlap!.Value,
                    IsEarlier: true,
                    OmittableSingletonInput: !input.Required && input.MinimumCount == 0 && input.MaximumCount == 1,
                    InactiveBecauseInputAbsent: true, SameWholeRegion: true,
                    target.Space, source.Range, target.Range,
                    AuthorizedWrite: target.Space == CompositionAddressSpaceIds.OutputImage &&
                        (wholeRegion.Access is "explicit" or "whole") &&
                        Spaces.TryGetValue(target.Space, out AddressSpace? space) &&
                        space.Mutability == AddressSpaceMutability.Mutable && space.Contains(target.Range));
            }
        }

        private IcRegion? ResolveWholeSeedRegion(
            IcEndpoint.Region from, IcEndpoint.Region to, ByteRange source, ByteRange target)
        {
            IcRegion sourceView = selection.Layout.Regions[from.RegionId];
            IcRegion targetView = selection.Layout.Regions[to.RegionId];
            IcRegion[] regions = [.. selection.Layout.Regions.Values.Where(region =>
                region.Origin == "map" && region.Range == source && region.Range == target &&
                (sourceView.Origin == "map" ? sourceView.Id == region.Id :
                    sourceView.Origin == "operation" && sourceView.Space == from.Space) &&
                (targetView.Origin == "map" ? targetView.Id == region.Id :
                    targetView.Origin == "operation" && targetView.Space == to.Space))];
            return regions is [IcRegion wholeRegion] ? wholeRegion : null;
        }

        private static bool CanReadOmittedSeed(IcInput input, ByteRange range, SourceMark mark)
        {
            try
            {
                AddressSpace space = IcRuleInputGeometry.CreateRuleInputAddressSpace(input, input.Id,
                    range.EndExclusive, mark);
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
