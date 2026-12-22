// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

// This is reference binding and slicing only. ByteRange owns arithmetic and
// containment; CompositionPlan owns execution-space bounds and overlap.
internal static class IcRuleRanges
{
    internal static IcAddressedRange Resolve(IcLayout layout, IcEndpoint endpoint)
    {
        return Resolve(layout.Regions, endpoint);
    }

    internal static IcAddressedRange Resolve(IReadOnlyDictionary<string, IcRegion> regions, IcEndpoint endpoint)
    {
        if (endpoint is IcEndpoint.Absolute absolute)
        {
            return new IcAddressedRange(absolute.Space, absolute.Range);
        }

        if (endpoint is IcEndpoint.WholeInput)
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.MissingFact, endpoint.Mark, "whole-input.length"));
        }

        IcEndpoint.Region reference = (IcEndpoint.Region)endpoint;
        if (!regions.TryGetValue(reference.RegionId, out IcRegion? region))
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference, endpoint.Mark, reference.RegionId));
        }

        try
        {
            long start = checked(region.Range.Start + reference.Offset);
            long length = reference.Length ?? checked(region.Range.EndExclusive - start);
            ByteRange range = new(start, length);
            return region.Range.Contains(range)
                ? new IcAddressedRange(endpoint.Space, range)
                : throw new IcBindingException(new IcFileError(IcFileErrorCode.RegionOutsideParent, endpoint.Mark, reference.RegionId));
        }
        catch (OverflowException)
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.RangeOverflow, endpoint.Mark, reference.RegionId));
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.RegionOutsideParent, endpoint.Mark, reference.RegionId));
        }
    }
}
