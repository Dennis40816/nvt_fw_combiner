using System.Numerics;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2CompositionPlanCompiler
{
    private static void LowerFillOperation(
        CompositionOperationDefinition operation,
        int sequence,
        Dictionary<string, ResolvedView> views,
        LoweredRegionAccess regionAccess,
        List<CompositionOperation> operations,
        List<CompositionIssue> issues)
    {
        ResolvedView target = views[operation.TargetViewId];
        if (!RegionWriteAuthority.TryAuthorizeTargetWrite(operation.OperationId, operation.TargetViewId, target, regionAccess, issues))
        {
            return;
        }

        operations.Add(CompositionOperation.FillRange(
            operation.OperationId,
            sequence,
            target.SpaceId,
            target.Range,
            operation.FillByte,
            OverlapPolicy.Reject,
            operation.Reason));
    }

    private static void LowerPatchOperation(
        CompositionOperationDefinition operation,
        int sequence,
        Dictionary<string, ResolvedView> views,
        LoweredRegionAccess regionAccess,
        List<CompositionOperation> operations,
        List<CompositionIssue> issues)
    {
        ResolvedView target = views[operation.TargetViewId];

        if (operation.PatchBytes.Length != target.Range.Length)
        {
            AddOperationLengthMismatch(operation.OperationId, "patch bytes and target view have different lengths", issues);
            return;
        }

        if (!RegionWriteAuthority.TryAuthorizeTargetWrite(operation.OperationId, operation.TargetViewId, target, regionAccess, issues))
        {
            return;
        }

        operations.Add(CompositionOperation.PatchScalar(
            operation.OperationId,
            sequence,
            target.SpaceId,
            target.Range,
            [.. operation.PatchBytes.Bytes],
            OverlapPolicy.Reject,
            operation.Reason));
    }

    private static void LowerTransformOperation(
        CompositionOperationDefinition operation,
        int sequence,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        Dictionary<string, ResolvedView> views,
        LoweredRegionAccess regionAccess,
        List<CompositionOperation> operations,
        List<CompositionIssue> issues)
    {
        ResolvedView source = views[operation.SourceViewId];
        ResolvedView target = views[operation.TargetViewId];

        if (source.Range.Length != target.Range.Length)
        {
            AddOperationLengthMismatch(operation.OperationId, "scalar source and target views have different lengths", issues);
            return;
        }

        if (!TryCreateScalarTransform(
                operation,
                resolvedMap,
                out ScalarTransform? transform,
                out string? transformError) ||
            transform is null)
        {
            issues.Add(new CompositionIssue(
                InvalidScalarTransform,
                $"Operation '{operation.OperationId}' scalar transform is invalid: {transformError}",
                operation.OperationId));
            return;
        }

        if (source.Range.Length != transform.WidthBytes)
        {
            issues.Add(new CompositionIssue(
                ScalarWidthMismatch,
                $"Operation '{operation.OperationId}' scalar width does not match its source and target views.",
                operation.OperationId));
            return;
        }

        if (!RegionWriteAuthority.TryAuthorizeTargetWrite(operation.OperationId, operation.TargetViewId, target, regionAccess, issues))
        {
            return;
        }

        operations.Add(CompositionOperation.TransformScalar(
            operation.OperationId,
            sequence,
            source.SpaceId,
            source.Range,
            target.SpaceId,
            target.Range,
            transform,
            OverlapPolicy.Reject,
            operation.Reason));
    }

    private static bool TryCreateScalarTransform(
        CompositionOperationDefinition operation,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        out ScalarTransform? transform,
        out string? error)
    {
        if (!TryResolveTransformAddend(
                operation,
                resolvedMap,
                out BigInteger addend,
                out ScalarTransformAddendSource? addendSource,
                out error) ||
            addendSource is null)
        {
            transform = null;
            return false;
        }

        try
        {
            transform = new ScalarTransform(
                operation.TransformWidth,
                operation.TransformByteOrder,
                addend,
                operation.ExpectedBefore,
                ScalarTransformOverflowPolicy.Reject,
                addendSource);
            error = null;
            return true;
        }
        catch (ArgumentException exception)
        {
            transform = null;
            error = exception.Message;
            return false;
        }
    }

    private static bool TryResolveTransformAddend(
        CompositionOperationDefinition operation,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        out BigInteger addend,
        out ScalarTransformAddendSource? addendSource,
        out string? error)
    {
        switch (operation.AddendSource.Kind)
        {
            case ScalarTransformAddendSourceKind.Fixed:
                addend = operation.Addend;
                addendSource = operation.AddendSource;
                error = null;
                return true;
            case ScalarTransformAddendSourceKind.RegionInstanceDelta:
                if (!TryResolveRegionInstance(
                        resolvedMap,
                        operation.AddendSource.SourceRegionInstanceId!,
                        out FirmwareRegionInstance? source,
                        out error) ||
                    source is null)
                {
                    addend = default;
                    addendSource = null;
                    return false;
                }

                if (!TryResolveRegionInstance(
                        resolvedMap,
                        operation.AddendSource.TargetRegionInstanceId!,
                        out FirmwareRegionInstance? target,
                        out error) ||
                    target is null)
                {
                    addend = default;
                    addendSource = null;
                    return false;
                }

                if (!ReferenceEquals(source.Template, target.Template))
                {
                    addend = default;
                    addendSource = null;
                    error = $"region instances '{operation.AddendSource.SourceRegionInstanceId}' and " +
                        $"'{operation.AddendSource.TargetRegionInstanceId}' do not reference the same canonical template";
                    return false;
                }

                addend = new BigInteger(target.BaseOffset) - new BigInteger(source.BaseOffset);
                addendSource = operation.AddendSource;
                error = null;
                return true;
            default:
                throw new InvalidOperationException(
                    "Validated V2 lowering encountered an unknown transform addend source.");
        }
    }
}
