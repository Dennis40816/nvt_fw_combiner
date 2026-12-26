// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Renders the mandatory Dummy intermediate in memory before any destination is prepared.</summary>
internal static class AbDummyIntermediatePreparation
{
    internal static async ValueTask<(IReadOnlyList<PreparedOutput> Outputs, DateTimeOffset? NamingInstant, CompositionRefusal? Refusal)> PrepareAsync(
        AcceptedSessionExecutionInputs admitted,
        ResolvedCapability capability,
        CompiledOutputNamingRequirement naming,
        TopologySelection? topology,
        DateTimeOffset? preparedNamingInstant,
        ISystemClock clock,
        CancellationToken cancellationToken)
    {
        DateTimeOffset namingInstant = preparedNamingInstant ?? clock.UtcNow;
        // Dummy uses the accepted TP captures. InspectionFor rechecks them under its own compilation.
        IReadOnlyList<string> required = capability.CompiledComposition.Plan.RequiredInputAddressSpaceIds;
        CompositionRunRequest request = new(
            CompositionRunIdentity.Create("ab-dummy-intermediate", false, namingInstant, Guid.NewGuid()),
            capability.CompiledComposition,
            admitted.Session.AcceptedInputs.Where(binding => required.Contains(binding.AddressSpaceId)),
            capability.CompiledComposition.V2Details.OutputNamingRequirement.FileNameTemplate,
            abMergeTopologySelection: topology,
            resolvedCapability: capability)
        {
            NamingInstant = namingInstant,
        };
        CompositionRunService service = new(clock, admitted.Processor);
        // The service refuses only at commit, so this in-memory preview always completes with a report.
        var result = (CompositionRunResult)await service.PreviewOrBuildAsync(request, build: false, cancellationToken).ConfigureAwait(false);
        return !result.Succeeded
            ? ([], null, new CompositionRefusal([
                new CompositionIssue(CompositionRunIssueCodes.AbIntermediateExecutionFailed,
                    "The mandatory Dummy intermediate failed validation or execution; no output was published."),
                .. result.Report.Issues.Where(static issue => issue.Severity == CompositionIssueSeverity.Error),
            ]))
            : ([PreparedOutput.TpFirmware(
                CompiledOutputNameResolver.ResolveAbTpFirmwareFileName(naming, result.Report.OutputNaming!),
                result.OutputBytes)], namingInstant, null);
    }
}
