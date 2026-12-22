// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Renders the mandatory Dummy intermediate in memory before any destination is prepared.</summary>
internal static class AbDummyIntermediatePreparation
{
    internal static async ValueTask<(CompositionOutputBundleCommitArtifact? Artifact, DateTimeOffset? NamingInstant)> PrepareAsync(
        AcceptedSessionExecutionInputs admitted,
        ResolvedCapability capability,
        CompiledOutputNamingRequirement naming,
        TopologySelection? topology,
        DateTimeOffset? preparedNamingInstant,
        ISystemClock clock,
        CancellationToken cancellationToken)
    {
        DateTimeOffset namingInstant = preparedNamingInstant ?? clock.UtcNow;
        (InputArtifactBinding[] bindings, IReadOnlyDictionary<string, byte[]> _) =
            AcceptedSessionExecutionInputs.CreateBindings(capability.CompiledComposition, admitted.Session);
        CompositionRunRequest request = new(
            CompositionRunIdentity.Create("ab-dummy-intermediate", false, namingInstant, Guid.NewGuid()),
            capability.CompiledComposition,
            bindings,
            capability.CompiledComposition.V2Details.OutputNamingRequirement.FileNameTemplate,
            abMergeTopologySelection: topology,
            resolvedCapability: capability)
        {
            NamingInstant = namingInstant,
        };
        CompositionRunService service = new(admitted.Reader, clock, null, admitted.Processor);
        CompositionRunResult result = await service.PreviewOrBuildAsync(request, build: false, cancellationToken).ConfigureAwait(false);
        return !result.Succeeded
            ? throw new CompositionPreRunRefusalException([
                new CompositionIssue(CompositionRunIssueCodes.AbIntermediateExecutionFailed,
                    "The mandatory Dummy intermediate failed validation or execution; no output was published."),
                .. result.Report.Issues.Where(static issue => issue.Severity == CompositionIssueSeverity.Error),
            ])
            : (new CompositionOutputBundleCommitArtifact(
                "intermediate", "ab-dummy-dp",
                CompiledOutputNameResolver.ResolveAbTpFirmwareFileName(naming, result.Report.OutputNaming!),
                result.OutputBytes), namingInstant);
    }
}
