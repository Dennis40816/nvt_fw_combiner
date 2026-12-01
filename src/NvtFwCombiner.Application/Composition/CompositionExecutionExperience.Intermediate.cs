// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition;

internal sealed partial class CompositionExecutionExperience
{
    private async ValueTask<(CompositionOutputBundleCommitArtifact? Artifact, DateTimeOffset? NamingInstant)> PrepareIntermediateAsync(
        AcceptedSessionExecutionInputs admitted,
        ResolvedCapability capability,
        TopologySelection? topology,
        DateTimeOffset? preparedNamingInstant,
        CancellationToken cancellationToken)
    {
        DateTimeOffset namingInstant = preparedNamingInstant ?? _clock.UtcNow;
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
        CompositionRunService service = new(admitted.Reader, _clock, null, admitted.Processor);
        CompositionRunResult result = await service.PreviewAsync(request, cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            throw new CompositionPreRunRefusalException([
                new CompositionIssue("ab-merge.intermediate.execution-failed",
                    "The mandatory Dummy intermediate failed validation or execution; no output was published."),
                .. result.Report.Issues.Where(static issue => issue.Severity == CompositionIssueSeverity.Error),
            ]);
        }

        return (new CompositionOutputBundleCommitArtifact(
            "intermediate", "ab-dummy-dp", result.OutputFileName, result.OutputBytes), namingInstant);
    }
}
