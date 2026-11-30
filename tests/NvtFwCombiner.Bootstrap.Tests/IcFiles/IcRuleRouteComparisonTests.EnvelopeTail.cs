// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Security.Cryptography;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Executes assembly transport for envelope tails without claiming external-tool parity.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private static ImmutableArray<PlanDifference> CompareBankEnvelopeTail(V2RuntimeReferenceBankReplacePlan product, IcCompiledRulePlan candidate)
    {
        long start = product.Definition.Layout.CapacityBytes;
        if (product.Reference.LengthBytes <= start)
        {
            return [];
        }
        // Only processor-free transport is executed. Processor authority over the
        // template is compared separately; no external processor is simulated.
        CompositionPlan expectedPlan = TransportPlan(product.Plan);
        CompositionPlan actualPlan = TransportPlan(candidate.Plan);
        Dictionary<string, byte[]> sources = product.Banks[0].LocalComposition.V2Details.InputContract.SpaceBindings
            .Where(static binding => binding.SlotId == "ctrlram-source")
            .ToDictionary(static binding => binding.AddressSpaceId, binding => new byte[product.Banks[0].LocalComposition.Plan.AddressSpaces
                .Single(space => space.AddressSpaceId == binding.AddressSpaceId).Length], StringComparer.Ordinal);
        CompositionExecutionInput expectedInputs = product.CreateExecutionInput(sources);
        Dictionary<string, byte[]> actualInputs = new(sources, StringComparer.Ordinal);
        foreach (FirmwareArtifactPayload reference in candidate.CapturedReferences)
        {
            actualInputs.Add(reference.ArtifactId, reference.Bytes.ToArray());
        }
        CompositionExecutionResult expected = CompositionEngine.Execute(expectedPlan, expectedInputs);
        CompositionExecutionResult actual = CompositionEngine.Execute(actualPlan, new CompositionExecutionInput(actualInputs));
        List<PlanDifference> differences = [];
        if (expected.Status != CompositionExecutionStatus.Succeeded || actual.Status != CompositionExecutionStatus.Succeeded)
        {
            differences.Add(new PlanDifference("execution.bank-envelope-transport.status", expected.Status.ToString(), actual.Status.ToString()));
            differences.Add(new PlanDifference("execution.bank-envelope-transport.issues", string.Join(";", expected.Issues), string.Join(";", actual.Issues)));
            return [.. differences];
        }
        string referenceTail = HashTail(product.Reference.Bytes, start);
        string expectedTail = HashTail(expected.OutputBytes.Span, start);
        string actualTail = HashTail(actual.OutputBytes.Span, start);
        differences.AddRange(NeutralPlanComparison.CompareContractValues(
            [new NeutralValue("execution.bank-envelope-tail.product-preservation", referenceTail),
             new NeutralValue("execution.bank-envelope-tail.ic-preservation", referenceTail),
             new NeutralValue("execution.bank-envelope-tail.comparison", expectedTail)],
            [new NeutralValue("execution.bank-envelope-tail.product-preservation", expectedTail),
             new NeutralValue("execution.bank-envelope-tail.ic-preservation", actualTail),
             new NeutralValue("execution.bank-envelope-tail.comparison", actualTail)]));
        return [.. differences];
    }

    private static CompositionPlan TransportPlan(CompositionPlan plan)
    {
        return new CompositionPlan(plan.Initializations, plan.OutputSpaceId, plan.AddressSpaces,
            plan.OrderedOperations.Where(static operation => operation.Kind != CompositionOperationKind.RunExternalProcessor));
    }

    private static string HashTail(ReadOnlySpan<byte> bytes, long start)
    {
        return Convert.ToHexString(SHA256.HashData(bytes[checked((int)start)..]));
    }
}
