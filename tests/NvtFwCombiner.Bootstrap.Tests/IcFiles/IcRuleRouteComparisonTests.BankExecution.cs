// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Security.Cryptography;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Executes only processor-free neutral plans and compares their complete synthetic outputs.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>A change confined to the final output byte is visible in the complete-output comparison.</summary>
        [Fact]
        public void NeutralExecutionDetectsChangedLastOutputByte()
        {
            CompositionPlan existing = NeutralExecutionPlan(0x11);
            CompositionPlan candidate = NeutralExecutionPlan(0x12);

            PlanDifference difference = Assert.Single(CompareNeutralExecution(existing, candidate));

            Assert.Equal("execution.complete-output.sha256", difference.Path);
            Assert.NotEqual(difference.Expected, difference.Actual);
        }

        /// <summary>A declared external processor is excluded from neutral byte execution.</summary>
        [Fact]
        public void NeutralExecutionDoesNotInvokeExternalProcessors()
        {
            CompositionPlan plan = new(ImageInitialization.Blank("output", 16, 0),
                [new AddressSpace("output", 16, AddressSpaceMutability.Mutable)],
                [CompositionOperation.RunExternalProcessor("not-executed", 0, "output", new ByteRange(0, 1),
                    new ExternalProcessorInvocation("not-installed", "not-installed", [new ByteRange(0, 1)], [new ByteRange(0, 1)]),
                    OverlapPolicy.Reject, "Declaration-only comparison.")]);

            Assert.Empty(CompareNeutralExecution(plan, plan));
        }
    }

    private static CompositionPlan NeutralExecutionPlan(byte fill)
    {
        return new CompositionPlan(ImageInitialization.Blank("output", 16, 0),
            [new AddressSpace("output", 16, AddressSpaceMutability.Mutable)],
            [CompositionOperation.FillRange("last-byte", 0, "output", new ByteRange(15, 1), fill,
                OverlapPolicy.Reject, "Complete-output comparison fixture.")]);
    }

    private static ImmutableArray<PlanDifference> CompareNeutralExecution(CompositionPlan existing, CompositionPlan candidate)
    {
        if (existing.OrderedOperations.Concat(candidate.OrderedOperations)
            .Any(static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor))
        {
            return [];
        }

        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal);
        foreach (AddressSpace space in existing.AddressSpaces.Where(static space => space.Mutability == AddressSpaceMutability.Immutable))
        {
            AddressSpace? other = candidate.AddressSpaces.FirstOrDefault(item => item.AddressSpaceId == space.AddressSpaceId);
            if (other is null || other.Mutability != space.Mutability || other.Length != space.Length)
            {
                return [new PlanDifference("execution.input-contract", space.AddressSpaceId, other?.AddressSpaceId)];
            }

            byte[] bytes = new byte[checked((int)space.Length)];
            for (int offset = 0; offset < bytes.Length; offset++)
            {
                // Each scalar carrier stays below signed-32 maximum, leaving room for the declared AB relocation.
                bytes[offset] = checked((byte)(offset % 127));
            }

            inputs.Add(space.AddressSpaceId, bytes);
        }

        return CompareNeutralExecution(existing, candidate, new CompositionExecutionInput(inputs));
    }

    private static ImmutableArray<PlanDifference> CompareNeutralExecution(CompositionPlan existing, CompositionPlan candidate,
        CompositionExecutionInput input)
    {
        CompositionExecutionResult before = CompositionEngine.Execute(existing, input);
        CompositionExecutionResult after = CompositionEngine.Execute(candidate, input);
        List<PlanDifference> differences = [];
        if (before.Status != CompositionExecutionStatus.Succeeded || after.Status != CompositionExecutionStatus.Succeeded)
        {
            differences.Add(new PlanDifference("execution.status", before.Status.ToString(), after.Status.ToString()));
            differences.Add(new PlanDifference("execution.issues",
                string.Join("; ", before.Issues.Select(static issue => issue.Code + ": " + issue.Message)),
                string.Join("; ", after.Issues.Select(static issue => issue.Code + ": " + issue.Message))));
        }
        else if (!before.OutputBytes.Span.SequenceEqual(after.OutputBytes.Span))
        {
            differences.Add(new PlanDifference("execution.complete-output.sha256",
                Convert.ToHexString(SHA256.HashData(before.OutputBytes.Span)),
                Convert.ToHexString(SHA256.HashData(after.OutputBytes.Span))));
        }

        return [.. differences];
    }
}
