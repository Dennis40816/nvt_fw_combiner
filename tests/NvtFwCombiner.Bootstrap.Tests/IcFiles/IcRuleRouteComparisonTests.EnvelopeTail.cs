// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Executes assembly transport for envelope tails without claiming external-tool parity.</summary>
public sealed partial class IcRuleRouteComparisonTests
{

    private static CompositionPlan TransportPlan(CompositionPlan plan)
    {
        return new CompositionPlan(plan.Initializations, plan.OutputSpaceId, plan.AddressSpaces,
            plan.OrderedOperations.Where(static operation => operation.Kind != CompositionOperationKind.RunExternalProcessor));
    }

}
