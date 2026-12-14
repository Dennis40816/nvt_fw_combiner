using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2CompositionPlanCompiler
{
    private static void LowerProcessorOperation(
        CompositionProfileDefinition profile,
        CompositionOperationDefinition operation,
        int sequence,
        IReadOnlyDictionary<string, AddressSpace> spaces,
        Dictionary<string, ResolvedView> views,
        LoweredRegionAccess regionAccess,
        List<CompositionOperation> operations,
        List<CompositionIssue> issues,
        bool useProcessorWriteAuthority)
    {
        CompositionProfileProcessorStage stage = profile.ProcessorStages.Single(candidate =>
            StringComparer.Ordinal.Equals(candidate.ProcessorStageId, operation.ProcessorStageId));
        if (stage is not LegacyCombinerProfileProcessorStage legacy)
        {
            AddUnsupported(
                issues,
                $"processor stage '{operation.ProcessorStageId}' is not an approved legacy-combiner transform",
                operation.OperationId);
            return;
        }

        AddressSpace targetSpace = spaces[legacy.TargetSpaceId];
        ByteRange targetRange = legacy.TargetViewId is null
            ? new ByteRange(0, targetSpace.Length)
            : views[legacy.TargetViewId].Range;
        if (targetRange.Start != 0)
        {
            AddUnsupported(
                issues,
                $"processor stage '{operation.ProcessorStageId}' target view must be a zero-based image prefix",
                operation.OperationId);
            return;
        }
        foreach (string writeViewId in legacy.AllowedWriteViewIds)
        {
            bool authorized = useProcessorWriteAuthority
                ? RegionWriteAuthority.TryAuthorizeProcessorWrite(
                    operation.OperationId,
                    writeViewId,
                    views[writeViewId],
                    regionAccess,
                    issues)
                : RegionWriteAuthority.TryAuthorizeTargetWrite(
                    operation.OperationId,
                    writeViewId,
                    views[writeViewId],
                    regionAccess,
                    issues);
            if (!authorized)
            {
                return;
            }
        }

        List<ExternalProcessorStagedSourceBinding> stagedSources = [];
        foreach (CompositionProfileStagedSourceBinding binding in legacy.StagedSourceBindings)
        {
            ResolvedView source = views[binding.SourceViewId];
            ResolvedView target = views[binding.TargetViewId];
            if (target.IsSourceOnly)
            {
                AddUnsupported(
                    issues,
                    $"processor stage '{operation.ProcessorStageId}' staged target " +
                    $"'{binding.TargetViewId}' cannot use a source-only selector",
                    operation.OperationId);
                return;
            }

            if (spaces[source.SpaceId].Mutability != AddressSpaceMutability.Immutable)
            {
                AddUnsupported(
                    issues,
                    $"processor stage '{operation.ProcessorStageId}' staged source '{binding.SourceViewId}' must be immutable",
                    operation.OperationId);
                return;
            }

            if (source.Range.Length != target.Range.Length)
            {
                AddOperationLengthMismatch(
                    operation.OperationId,
                    $"processor staged source '{binding.SourceViewId}' and target '{binding.TargetViewId}' have different lengths",
                    issues);
                return;
            }

            if (IsTruncatedCtrlRamInputSource(profile, source.SpaceId) &&
                !IsTpCtrlRamTarget(target))
            {
                AddUnsupported(
                    issues,
                    $"processor staged source '{binding.SourceViewId}' with CtrlRAM truncation must target a TP-owned CtrlRAM region",
                    operation.OperationId);
                return;
            }

            stagedSources.Add(new ExternalProcessorStagedSourceBinding(source.SpaceId, source.Range, target.Range));
        }

        ExternalProcessorStagedArtifactBinding[] stagedArtifacts = [.. legacy.StagedArtifactBindings.Select(binding =>
        {
            ResolvedView source = views[binding.SourceViewId];
            return new ExternalProcessorStagedArtifactBinding(binding.ArtifactId, source.SpaceId, source.Range);
        })];
        ByteRange[] allowedReadRanges = [.. legacy.AllowedReadViewIds.Select(viewId => views[viewId].Range)];
        ByteRange[] allowedWriteRanges = [.. legacy.AllowedWriteViewIds.Select(viewId => views[viewId].Range)];
        ExternalProcessorInvocation invocation = new(
            legacy.InvocationProfileId,
            legacy.ToolBindingId,
            allowedReadRanges,
            allowedWriteRanges,
            stagedSources,
            stagedArtifactBindings: stagedArtifacts);
        operations.Add(CompositionOperation.RunExternalProcessor(
            operation.OperationId,
            sequence,
            targetSpace.AddressSpaceId,
            targetRange,
            invocation,
            operation.OverlapPolicy,
            operation.Reason));
    }
}
