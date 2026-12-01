// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

// Extend the existing neutral semantic projection, including its complete
// processor and validation projections. No firmware policy is reimplemented.
internal static partial class NeutralPlanComparison
{
    internal static IcFrozenSelection Freeze(
        string selectionId, CompositionPlan plan, object? geometry, JsonElement naming,
        JsonElement reportBindings, IReadOnlyList<CompiledValidationRequirement> validations)
    {
        JsonElement operations = IcFrozenOracle.Element(Project(plan).Select(static operation =>
            new { Operation = operation, operation.ContractValues }));
        JsonElement memory = IcFrozenOracle.Element(new
        {
            plan.OutputSpaceId,
            plan.Initializations,
            AddressSpaces = plan.AddressSpaces.OrderBy(static space => space.AddressSpaceId, StringComparer.Ordinal),
            Geometry = IcContractStructuralComparer.FrozenContract(geometry),
        });
        JsonElement commands = IcFrozenOracle.Element(Project(plan)
            .Where(static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor)
            .Select(static operation => new { Operation = operation, operation.ContractValues }));
        ImmutableArray<NeutralValue> validationValues = ProjectValidations(validations, "validations");
        string fingerprint = IcFrozenOracle.Digest(new { operations, memory, naming, reportBindings, validationValues });
        return new IcFrozenSelection(selectionId, fingerprint, IcFrozenOracle.Digest(operations),
            IcFrozenOracle.Digest(memory), naming, reportBindings, IcFrozenOracle.Digest(commands),
            IcFrozenOracle.Digest(validationValues), FreezeMissingInputRefusals(plan));
    }

    private static ImmutableArray<IcFrozenRefusal> FreezeMissingInputRefusals(CompositionPlan plan)
    {
        // These are engine preflight negatives: no processor or firmware operation
        // executes. Keep one case for every required immutable address space.
        AddressSpace[] spaces = [.. plan.AddressSpaces.Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
            .OrderBy(static space => space.AddressSpaceId, StringComparer.Ordinal)];
        IcFrozenOracle.Require(spaces.Length > 0, "The reviewed route has no required input; its negative cases need review.");
        Dictionary<string, byte[]> inputs = spaces.ToDictionary(static space => space.AddressSpaceId,
            static space => new byte[checked((int)space.Length)], StringComparer.Ordinal);
        ImmutableArray<IcFrozenRefusal>.Builder cases = ImmutableArray.CreateBuilder<IcFrozenRefusal>();
        foreach (AddressSpace missing in spaces)
        {
            Dictionary<string, byte[]> remaining = inputs.Where(pair => pair.Key != missing.AddressSpaceId)
                .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
            CompositionExecutionResult result = CompositionEngine.Execute(plan, new CompositionExecutionInput(remaining));
            IcFrozenOracle.Require(result.Status != CompositionExecutionStatus.Succeeded && result.Issues.Count > 0,
                "A missing required input was not refused.");
            cases.Add(new IcFrozenRefusal("missing-input:" + missing.AddressSpaceId,
                [.. result.Issues.Select(static issue => issue.Code).Order(StringComparer.Ordinal)]));
        }
        return cases.ToImmutable();
    }
}
