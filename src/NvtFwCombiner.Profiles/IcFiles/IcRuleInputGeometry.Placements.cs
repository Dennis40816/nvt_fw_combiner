// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleInputGeometry
{
    internal static long FurthestWrittenEnd(IcRuleSelection selection, ImmutableArray<IcResolvedInput> inputs)
    {
        long end = 0;
        foreach (IcStep step in selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post)
            .Where(step => IcRuleSelector.Matches(step.When, selection.Facts, step.Mark) &&
                step.To?.Space == CompositionAddressSpaceIds.OutputImage))
        {
            if (step.Kind == IcStepKind.Overlay)
            {
                for (int index = 0; index < step.OverlaySources.Length; index++)
                {
                    IcEndpoint source = step.OverlaySources[index];
                    if (selection.Layout.Inputs.TryGetValue(source.Space, out IcInput? declaration) &&
                        !declaration.Required && !selection.Facts.ContainsKey(source.Space))
                    {
                        continue;
                    }
                    IcEndpoint? placement = step.OverlayPlacements.IsEmpty ? null : step.OverlayPlacements[index];
                    long placedEnd = placement is not null ? IcRuleRanges.Resolve(selection.Layout, placement).Range.EndExclusive
                        : source is IcEndpoint.WholeInput ? CapturedLength(source.Space)
                        : IcRuleRanges.Resolve(selection.Layout, source).Range.EndExclusive;
                    end = Math.Max(end, placedEnd);
                }
            }
            else
            {
                long placedEnd = step.From is IcEndpoint.Region from && from.Space == selection.Plan.Initial.Input &&
                    from.RegionId == selection.Plan.Initial.Root
                    ? checked(IcRuleRanges.Resolve(selection.Layout, step.To!).Range.Start + CapturedLength(from.Space))
                    : IcRuleRanges.Resolve(selection.Layout, step.To!).Range.EndExclusive;
                end = Math.Max(end, placedEnd);
            }
        }
        return end > 0 ? end : throw new IcBindingException(new IcFileError(
            IcFileErrorCode.InvalidField, selection.Plan.Mark, "length.placements"));

        long CapturedLength(string slot)
        {
            return inputs.FirstOrDefault(input => input.SlotId == slot)?.Length
                ?? throw new IcBindingException(new IcFileError(IcFileErrorCode.MissingFact, selection.Plan.Mark, slot));
        }
    }
}
