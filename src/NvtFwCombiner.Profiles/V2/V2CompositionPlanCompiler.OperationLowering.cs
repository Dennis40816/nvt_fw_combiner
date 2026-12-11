using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2CompositionPlanCompiler
{
    private static CompositionOperation[] LowerOperations(
        CompositionProfileDefinition profile,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        IReadOnlyDictionary<string, AddressSpace> spaces,
        IReadOnlyDictionary<string, ResolvedView> views,
        LoweredRegionAccess regionAccess,
        List<CompositionIssue> issues,
        bool useProcessorWriteAuthority = false,
        IReadOnlySet<string>? activeOperationIds = null,
        FirmwareFamilyResolutionDefinition? family = null,
        IReadOnlySet<string>? activeSlotIds = null,
        SourceEnvelopeSeed? sourceEnvelopeSeed = null)
    {
        List<CompositionOperation> operations = [];
        string? replaceReferenceSourceSpaceId = profile.CompositionKind == CompositionKind.Replace
            ? ResolveCloneReferenceSourceSpaceId(profile)
            : null;
        string? envelopeOutputSpaceId = sourceEnvelopeSeed is null
            ? null
            : AssertOutputSpace(profile).SpaceId;
        foreach (CompositionOperationDefinition operation in profile.Operations)
        {
            if (!useProcessorWriteAuthority &&
                !IsAdmittedOperation(profile, operation, replaceReferenceSourceSpaceId))
            {
                AddUnsupported(
                    issues,
                    $"operation '{operation.OperationId}' is outside the closed Merge or reference-clone Replace operation subset",
                    operation.OperationId);
                continue;
            }

            if (activeOperationIds is not null && !activeOperationIds.Contains(operation.OperationId))
            {
                continue;
            }

            if (sourceEnvelopeSeed is not null &&
                !StringComparer.Ordinal.Equals(operation.OperationId, sourceEnvelopeSeed.OperationId) &&
                (StringComparer.Ordinal.Equals(operation.SourceViewId, sourceEnvelopeSeed.SourceViewId) ||
                 StringComparer.Ordinal.Equals(operation.TargetViewId, sourceEnvelopeSeed.TargetViewId)))
            {
                issues.Add(new CompositionIssue(
                    SourceEnvelopeSeedInvalid,
                    "Only the admitted full-DP seed may use the source-envelope root views.",
                    operation.OperationId));
                continue;
            }

            if (envelopeOutputSpaceId is not null &&
                !StringComparer.Ordinal.Equals(operation.OperationId, sourceEnvelopeSeed!.OperationId) &&
                operation.Kind != CompositionOperationKind.RunExternalProcessor &&
                operation.TargetViewId is { } targetViewId &&
                views.TryGetValue(targetViewId, out ResolvedView? targetView) &&
                StringComparer.Ordinal.Equals(targetView.SpaceId, envelopeOutputSpaceId) &&
                targetView.GoverningRegionChain.Count == 0)
            {
                issues.Add(new CompositionIssue(
                    "profile.v2.source-envelope.non-tp-output-write",
                    "Only the complete DP seed may write final output outside a canonical TP region.",
                    operation.OperationId));
                continue;
            }

            if (!TryResolveSequence(operation, issues, out int sequence))
            {
                continue;
            }

            switch (operation.Kind)
            {
                case CompositionOperationKind.CopyRange:
                case CompositionOperationKind.ReplaceRange:
                    LowerCopyOrReplaceOperation(
                        profile, operation, sequence, views, regionAccess, operations, issues,
                        sourceEnvelopeSeed);
                    break;
                case CompositionOperationKind.FillRange:
                    LowerFillOperation(operation, sequence, views, regionAccess, operations, issues);
                    break;
                case CompositionOperationKind.PatchScalar:
                    LowerPatchOperation(operation, sequence, views, regionAccess, operations, issues);
                    break;
                case CompositionOperationKind.TransformScalar:
                    LowerTransformOperation(
                        operation,
                        sequence,
                        resolvedMap,
                        views,
                        regionAccess,
                        operations,
                        issues);
                    break;
                case CompositionOperationKind.RunExternalProcessor:
                    LowerProcessorOperation(
                        profile,
                        operation,
                        sequence,
                        spaces,
                        views,
                        regionAccess,
                        operations,
                        issues,
                        useProcessorWriteAuthority);
                    break;
                case CompositionOperationKind.ExclusiveMerge or CompositionOperationKind.AppendVendorFooter:
                default:
                    throw new InvalidOperationException("Validated V2 lowering encountered an unsupported operation shape.");
            }
        }

        if (profile.CompositionKind == CompositionKind.Merge &&
            family is not null && activeSlotIds is not null && activeOperationIds is not null)
        {
            for (int index = 0; index < operations.Count; index++)
            {
                CompositionOperation operation = operations[index];
                operations[index] = OmittedCoveringSeed.LowerFirstWrite(operation, operations,
                    ResolveOmittedCoveringSeeds(profile, family, resolvedMap, views, regionAccess,
                        activeSlotIds, activeOperationIds, operation));
            }
        }

        return [.. operations];
    }

    private static IEnumerable<OmittedCoveringSeed> ResolveOmittedCoveringSeeds(
        CompositionProfileDefinition profile,
        FirmwareFamilyResolutionDefinition family,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        IReadOnlyDictionary<string, ResolvedView> views,
        LoweredRegionAccess regionAccess,
        IReadOnlySet<string> activeSlotIds,
        IReadOnlySet<string> activeOperationIds,
        CompositionOperation operation)
    {
        foreach (CompositionOperationDefinition seed in profile.Operations.Where(candidate =>
                     candidate.Kind == CompositionOperationKind.CopyRange &&
                     candidate.OverlapPolicy == OverlapPolicy.Reject &&
                     candidate.Sequence < operation.Sequence &&
                     !activeOperationIds.Contains(candidate.OperationId)))
        {
            CompositionProfileView source = profile.Views.Single(view => view.ViewId == seed.SourceViewId);
            CompositionProfileView target = profile.Views.Single(view => view.ViewId == seed.TargetViewId);
            if (source.Selector is not MapRegionViewSelector sourceRegion ||
                target.Selector is not MapRegionViewSelector targetRegion ||
                !views.TryGetValue(target.ViewId, out ResolvedView? resolvedTarget))
            {
                continue;
            }

            InputArtifactProfileSpace? input = profile.Spaces.OfType<InputArtifactProfileSpace>()
                .SingleOrDefault(space => space.SpaceId == source.SpaceId);
            if (input is null || activeSlotIds.Contains(input.SlotId)) { continue; }
            CompositionInputSlotDefinition slot = profile.InputSlots.Single(candidate => candidate.SlotId == input.SlotId);
            bool omittableSingleton = !slot.Required && slot.Cardinality == CompiledInputSlotCardinality.ZeroOrOne &&
                profile.InputSelectionGroups.Any(group => group.MemberSlotIds.Contains(input.SlotId, StringComparer.Ordinal));
            if (!omittableSingleton) { continue; }
            List<CompositionIssue> proofIssues = [];
            if (TryResolveInputSpaceLength(profile, family, input, slot, resolvedMap, proofIssues, out long length) &&
                TryResolveViewRange(source, resolvedMap,
                    CreateInputAddressSpace(input.SpaceId, length, slot, resolvedMap.CapacityBytes,
                        profile.CompositionKind, isCloneSource: false),
                    out ByteRange sourceRange, out _))
            {
                yield return new OmittedCoveringSeed(seed.Kind, seed.OverlapPolicy,
                    seed.Sequence < operation.Sequence, omittableSingleton,
                    !activeSlotIds.Contains(input.SlotId) && !activeOperationIds.Contains(seed.OperationId),
                    StringComparer.Ordinal.Equals(sourceRegion.RegionId, targetRegion.RegionId),
                    resolvedTarget.SpaceId, sourceRange, resolvedTarget.Range,
                    TryAuthorizeTargetWrite(seed.OperationId, target.ViewId, resolvedTarget, regionAccess, proofIssues) &&
                        proofIssues.Count == 0);
            }
        }
    }

    private static bool IsAdmittedOperation(
        CompositionProfileDefinition profile,
        CompositionOperationDefinition operation,
        string? replaceReferenceSourceSpaceId)
    {
        return profile.CompositionKind == CompositionKind.Merge
            ? operation.Kind switch
            {
                CompositionOperationKind.CopyRange or
                    CompositionOperationKind.RunExternalProcessor =>
                    operation.OverlapPolicy is OverlapPolicy.Reject or OverlapPolicy.ReplaceExisting,
                CompositionOperationKind.FillRange or CompositionOperationKind.PatchScalar or
                    CompositionOperationKind.TransformScalar =>
                    operation.OverlapPolicy == OverlapPolicy.Reject,
                CompositionOperationKind.ReplaceRange or CompositionOperationKind.ExclusiveMerge or CompositionOperationKind.AppendVendorFooter => false,
                _ => throw new InvalidOperationException("Unknown canonical operation kind."),
            }
            : operation.Kind switch
            {
                CompositionOperationKind.ReplaceRange =>
                    operation.OverlapPolicy == OverlapPolicy.Reject &&
                    IsReplacePayloadInputSource(profile, operation),
                CompositionOperationKind.RunExternalProcessor =>
                    operation.OverlapPolicy == OverlapPolicy.Reject,
                CompositionOperationKind.CopyRange =>
                    operation.OverlapPolicy == OverlapPolicy.ReplaceExisting &&
                    StringComparer.Ordinal.Equals(
                        replaceReferenceSourceSpaceId,
                        profile.Views.Single(view => StringComparer.Ordinal.Equals(
                            view.ViewId,
                            operation.SourceViewId)).SpaceId),
                CompositionOperationKind.FillRange or CompositionOperationKind.PatchScalar or
                    CompositionOperationKind.TransformScalar or CompositionOperationKind.ExclusiveMerge or CompositionOperationKind.AppendVendorFooter => false,
                _ => throw new InvalidOperationException("Unknown canonical operation kind."),
            };
    }

    internal static void ValidateOperationOverlaps(
        IReadOnlyList<CompositionOperation> operations,
        List<CompositionIssue> issues)
    {
        List<CompositionOperation> priorWrites = [];
        foreach (CompositionOperation operation in operations.OrderBy(static operation => operation.Sequence).ThenBy(static operation => operation.OperationId, StringComparer.Ordinal))
        {
            string? error = operation.GetProfileOverlapError(priorWrites);
            if (error is not null)
            {
                issues.Add(new CompositionIssue(
                    OperationOverlap,
                    error,
                    operation.OperationId));
                return;
            }

            priorWrites.Add(operation);
        }
    }

    private static void LowerCopyOrReplaceOperation(
        CompositionProfileDefinition profile,
        CompositionOperationDefinition operation,
        int sequence,
        IReadOnlyDictionary<string, ResolvedView> views,
        LoweredRegionAccess regionAccess,
        List<CompositionOperation> operations,
        List<CompositionIssue> issues,
        SourceEnvelopeSeed? sourceEnvelopeSeed = null)
    {
        ResolvedView source = views[operation.SourceViewId];
        ResolvedView target = views[operation.TargetViewId];

        if (source.Range.Length != target.Range.Length)
        {
            issues.Add(new CompositionIssue(
                CopyLengthMismatch,
                $"Operation '{operation.OperationId}' source and target views have different lengths.",
                operation.OperationId));
            return;
        }

        if (profile.CompositionKind == CompositionKind.Replace &&
            operation.Kind == CompositionOperationKind.ReplaceRange &&
            !TryAuthorizeReplacePayloadTarget(profile, operation, target, issues))
        {
            return;
        }

        if (profile.CompositionKind == CompositionKind.Replace &&
            operation.Kind == CompositionOperationKind.CopyRange &&
            operation.OverlapPolicy == OverlapPolicy.ReplaceExisting &&
            source.Range != target.Range)
        {
            AddUnsupported(
                issues,
                $"reference restore operation '{operation.OperationId}' must use one identical resolved source and target range.",
                operation.OperationId);
            return;
        }

        bool isFullDpSeed = sourceEnvelopeSeed is not null &&
            StringComparer.Ordinal.Equals(operation.OperationId, sourceEnvelopeSeed.OperationId) &&
            StringComparer.Ordinal.Equals(operation.SourceViewId, sourceEnvelopeSeed.SourceViewId) &&
            StringComparer.Ordinal.Equals(operation.TargetViewId, sourceEnvelopeSeed.TargetViewId) &&
            operation.Kind == CompositionOperationKind.CopyRange &&
            source.Range == target.Range && source.Range.Start == 0;
        if (!isFullDpSeed &&
            !TryAuthorizeTargetWrite(operation.OperationId, operation.TargetViewId, target, regionAccess, issues))
        {
            return;
        }

        operations.Add(operation.Kind == CompositionOperationKind.CopyRange
            ? CompositionOperation.CopyRange(
                operation.OperationId,
                sequence,
                source.SpaceId,
                source.Range,
                target.SpaceId,
                target.Range,
                operation.OverlapPolicy,
                operation.Reason)
            : CompositionOperation.ReplaceRange(
                operation.OperationId,
                sequence,
                source.SpaceId,
                source.Range,
                target.SpaceId,
                target.Range,
                operation.OverlapPolicy,
                operation.Reason));
    }

    private static bool IsTruncatedCtrlRamInputSource(
        CompositionProfileDefinition profile,
        string addressSpaceId)
    {
        InputArtifactProfileSpace? input = profile.Spaces.OfType<InputArtifactProfileSpace>().SingleOrDefault(space =>
            StringComparer.Ordinal.Equals(space.SpaceId, addressSpaceId));
        return input is not null &&
            profile.InputSlots.Single(slot => StringComparer.Ordinal.Equals(slot.SlotId, input.SlotId)).Normalization
                is CompiledTruncateCtrlRamInputNormalization;
    }

    private static bool IsTpCtrlRamTarget(ResolvedView target)
    {
        return target.GoverningRegionChain.Count != 0 &&
            target.GoverningRegionChain[^1] is
            {
                Owner: FirmwareRegionOwner.Tp,
                Kind: FirmwareRegionKind.CtrlRam,
            };
    }

    private static bool TryResolveSequence(
        CompositionOperationDefinition operation,
        List<CompositionIssue> issues,
        out int sequence)
    {
        sequence = 0;
        if (operation.Sequence > int.MaxValue)
        {
            AddUnsupported(issues, $"operation '{operation.OperationId}' sequence exceeds Int32", operation.OperationId);
            return false;
        }

        sequence = (int)operation.Sequence;
        return true;
    }

    private static void AddOperationLengthMismatch(string operationId, string detail, List<CompositionIssue> issues)
    {
        issues.Add(new CompositionIssue(
            OperationLengthMismatch,
            $"Operation '{operationId}' {detail}.",
            operationId));
    }
}
