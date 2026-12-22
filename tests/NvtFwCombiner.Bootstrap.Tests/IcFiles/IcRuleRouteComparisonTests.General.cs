// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares General requests and explicit grouped or fixed-input route selections.</summary>
public sealed partial class IcRuleRouteComparisonTests
{

    internal static ExplicitMapping GeneralMapping(ExplicitMappingOperationKind kind, ByteRange target)
    {
        return new ExplicitMapping("route-comparison-general", 1, kind, "source-1", new ByteRange(0, 2),
            CompositionAddressSpaceIds.OutputImage, target, OverlapPolicy.Reject, 1, "Synthetic General comparison mapping");
    }

}
