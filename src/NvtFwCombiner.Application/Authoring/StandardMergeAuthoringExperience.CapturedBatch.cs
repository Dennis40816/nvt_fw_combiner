// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Authoring;

internal sealed partial class StandardMergeAuthoringExperience
{
    private sealed partial class StandardMergeAuthoringResolver
    {
        public CompiledAuthoringWorkflowResolution ResolveExact(
            string icId,
            AuthoringRevision authoringRevision,
            ReadOnlyMemory<byte> capturedPrerequisite,
            IReadOnlyCollection<string> selectedSlotIds,
            IReadOnlyCollection<CompiledAuthoringSelectedInput> inputs)
        {
            ArgumentNullException.ThrowIfNull(inputs);
            CompiledAuthoringWorkflowResolution selected = ResolveExact(
                icId, authoringRevision, capturedPrerequisite, selectedSlotIds);
            if (selected.Capability is not { } capability)
            {
                return selected;
            }
            FirmwareArtifactPayload[] captures = [.. inputs.Where(static input => input.Bytes is not null)
                .Select(static input => new FirmwareArtifactPayload(input.SlotId, input.Bytes!.Value.Span))];
            IPhysicalCompilationContext context = (IPhysicalCompilationContext)capability.CompiledComposition.V2Details.Provenance.Context;
            long sourceLength = context.SourceEnvelope?.ActualSourceLength ?? context.Geometry.CapacityBytes;
            bool compiled = owner._compiler.TryCompilePublishedDynamicCapability(
                capability.Identity, sourceLength, captures, selectedSlotIds,
                out _, out ResolvedCapability? resolved, out IReadOnlyList<CompositionIssue> issues);
            return new CompiledAuthoringWorkflowResolution(compiled ? resolved : null, issues);
        }
    }
}
