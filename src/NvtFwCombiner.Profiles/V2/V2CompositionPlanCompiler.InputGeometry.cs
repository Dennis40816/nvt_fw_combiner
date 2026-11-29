using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2CompositionPlanCompiler
{
    // Structure C is another declaration producer for this input-geometry
    // owner. Domain retains normalization, length checks and runtime warnings.
    internal static AddressSpace CreateRuleInputAddressSpace(
        IcInput declaration, string bindingId, long actualLength, SourceMark mark,
        bool isCloneSource = false)
    {
        InputOversizePolicy oversize = declaration.TooLong switch
        {
            "reject" => InputOversizePolicy.Reject,
            "truncate-warning" => InputOversizePolicy.TruncateWithWarning,
            "coverage-warning" => InputOversizePolicy.ExtractDeclaredRange,
            _ => throw InvalidInput(),
        };
        if (actualLength <= 0 ||
            (declaration.MinimumLength is { } minimum && actualLength < minimum && declaration.Padding is null) ||
            (declaration.MaximumLength is { } maximum && actualLength > maximum && oversize == InputOversizePolicy.Reject))
        {
            throw InvalidInput();
        }

        long length = actualLength;
        if (!declaration.Sizes.IsEmpty && !declaration.Sizes.Contains(actualLength))
        {
            long shortest = declaration.Sizes.Min();
            long longest = declaration.Sizes.Max();
            length = actualLength < shortest ? shortest : actualLength > longest ? longest : throw InvalidInput();
        }
        else if (declaration.Sizes.IsEmpty)
        {
            if (oversize == InputOversizePolicy.ExtractDeclaredRange && declaration.MinimumLength is { } coverage)
            {
                length = coverage;
            }
            else if (declaration.Padding is not null && declaration.MinimumLength is { } padded)
            {
                length = Math.Max(actualLength, padded);
            }
            else if (declaration.MaximumLength is { } limit)
            {
                length = Math.Min(actualLength, limit);
            }
        }

        return (actualLength < length && declaration.Padding is null) ||
            (actualLength > length && oversize == InputOversizePolicy.Reject)
            ? throw InvalidInput()
            : new AddressSpace(bindingId, length, AddressSpaceMutability.Immutable,
                inputPaddingByte: declaration.Padding, inputOversizePolicy: oversize,
                allowedInputLengths: !isCloneSource && !declaration.Sizes.IsEmpty &&
                    declaration.Padding is null && oversize == InputOversizePolicy.Reject ? [length] : null,
                expectedInputLengths: declaration.ContainerSizes.IsEmpty ? null : declaration.ContainerSizes);

        IcBindingException InvalidInput()
        {
            return new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, mark, bindingId));
        }
    }

    private static AddressSpace CreateInputAddressSpace(
        string addressSpaceId,
        long length,
        CompositionInputSlotDefinition slot,
        long resolvedMapCapacity,
        CompositionKind compositionKind,
        bool isCloneSource,
        SourceEnvelopeExtent? sourceEnvelope = null)
    {
        return sourceEnvelope is not null &&
            StringComparer.Ordinal.Equals(slot.SlotId, sourceEnvelope.SourceSlotId)
            ? new AddressSpace(
                addressSpaceId,
                length,
                AddressSpaceMutability.Immutable,
                allowedInputLengths: [length],
                expectedInputLengths: sourceEnvelope.ExpectedOuterLengths,
                unexpectedInputLengthIssueCode: sourceEnvelope.UnexpectedLengthIssueCode)
            : slot.LengthRequirement switch
            {
                SourceViewCoverageInputLengthDefinition sourceView => new AddressSpace(
                    addressSpaceId,
                    length,
                    AddressSpaceMutability.Immutable,
                    inputOversizePolicy: InputOversizePolicy.ExtractDeclaredRange,
                    expectedInputLengths: ResolveSourceViewExpectedOuterLengths(sourceView, resolvedMapCapacity),
                    unexpectedInputLengthIssueCode: sourceView.UnexpectedOuterLengthIssueCode),
                CompiledExactBytesInputLengthRequirement when slot.Normalization is CompiledTruncateCtrlRamInputNormalization => new AddressSpace(
                    addressSpaceId,
                    length,
                    AddressSpaceMutability.Immutable,
                    inputOversizePolicy: InputOversizePolicy.TruncateWithWarning),
                CompiledExactBytesInputLengthRequirement => new AddressSpace(
                    addressSpaceId,
                    length,
                    AddressSpaceMutability.Immutable),
                ResolvedMapCapacityInputLengthDefinition when slot.Normalization is CompiledPadShorterInputNormalization padded => new AddressSpace(
                    addressSpaceId,
                    length,
                    AddressSpaceMutability.Immutable,
                    inputPaddingByte: padded.FillByte),
                ResolvedMapCapacityInputLengthDefinition when isCloneSource ||
                                                       (compositionKind == CompositionKind.Replace &&
                                                        slot.ArtifactClass == CompiledInputArtifactClass.ReferenceImage) => new AddressSpace(
                    addressSpaceId,
                    length,
                    AddressSpaceMutability.Immutable),
                _ => new AddressSpace(
                    addressSpaceId,
                    length,
                    AddressSpaceMutability.Immutable,
                    allowedInputLengths: [length]),
            };
    }

    private static bool IsCurrentInputLengthRequirementSupported(CompositionInputSlotDefinition slot)
    {
        return slot.LengthRequirement is ResolvedMapCapacityInputLengthDefinition or
            SourceViewCoverageInputLengthDefinition ||
            (slot.ArtifactClass == CompiledInputArtifactClass.TpFirmware &&
             slot.LengthRequirement is CompiledExactBytesInputLengthRequirement { Bytes: <= 262144 }) ||
            (slot.ArtifactClass == CompiledInputArtifactClass.CtrlRamReplacement &&
             slot.LengthRequirement is CompiledExactBytesInputLengthRequirement &&
             slot.Normalization is CompiledTruncateCtrlRamInputNormalization);
    }

    private static bool TryResolveInputSpaceLength(
        CompositionProfileDefinition profile,
        FirmwareFamilyResolutionDefinition family,
        InputArtifactProfileSpace input,
        CompositionInputSlotDefinition slot,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        List<CompositionIssue> issues,
        out long length,
        SourceEnvelopeExtent? sourceEnvelope = null)
    {
        if (sourceEnvelope is not null &&
            StringComparer.Ordinal.Equals(input.SlotId, sourceEnvelope.SourceSlotId))
        {
            length = sourceEnvelope.ActualOutputLength;
            return true;
        }

        switch (slot.LengthRequirement)
        {
            case CompiledExactBytesInputLengthRequirement exact:
                length = exact.Bytes;
                return true;
            case ResolvedMapCapacityInputLengthDefinition:
                length = resolvedMap.CapacityBytes;
                return true;
            case SourceViewCoverageInputLengthDefinition { RequiredEndExclusive: { } requiredEndExclusive }:
                length = requiredEndExclusive;
                return true;
            case SourceViewCoverageInputLengthDefinition sourceView:
                return TryResolveSourceViewSpan(
                    profile,
                    family,
                    input,
                    resolvedMap,
                    sourceView.MaximumBytes,
                    issues,
                    out length);
            default:
                throw new InvalidOperationException("Validated V2 lowering encountered an unsupported input length rule.");
        }
    }

    private static bool TryResolveSourceViewSpan(
        CompositionProfileDefinition profile,
        FirmwareFamilyResolutionDefinition family,
        InputArtifactProfileSpace input,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        long? maximumBytes,
        List<CompositionIssue> issues,
        out long length)
    {
        if (!TryResolveInputSourceSpan(
                profile,
                family,
                input,
                resolvedMap,
                maximumBytes is null ? "Section" : "TP",
                maximumBytes is null ? "source-view coverage" : "exact plan",
                issues,
                out length))
        {
            return false;
        }

        if (maximumBytes is { } maximum && length > maximum)
        {
            issues.Add(new CompositionIssue(
                InvalidInputGeometry,
                $"TP input space '{input.SpaceId}' requires source bytes through 0x{length:X}, exceeding the 256 KiB policy limit.",
                input.SpaceId));
            length = 0;
            return false;
        }

        return true;
    }

    private static IReadOnlyList<long>? ResolveSourceViewExpectedOuterLengths(
        SourceViewCoverageInputLengthDefinition rule,
        long resolvedMapCapacity)
    {
        return rule.ExpectedOuterLengths.Count == 0
            ? rule.UnexpectedOuterLengthIssueCode is null ? null : [resolvedMapCapacity]
            : rule.ExpectedOuterLengths;
    }

    private static bool TryResolveInputSourceSpan(
        CompositionProfileDefinition profile,
        FirmwareFamilyResolutionDefinition family,
        InputArtifactProfileSpace input,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        string inputKind,
        string spanDescription,
        List<CompositionIssue> issues,
        out long length)
    {
        long maximumEndExclusive = 0;
        bool hasRead = false;
        foreach (CompositionProfileView view in profile.Views.Where(view =>
                     StringComparer.Ordinal.Equals(view.SpaceId, input.SpaceId)))
        {
            if (!TryResolveSelectorRange(view, resolvedMap, out ByteRange range, out string? error))
            {
                issues.Add(new CompositionIssue(
                    InvalidInputGeometry,
                    $"{inputKind} input space '{input.SpaceId}' cannot resolve view '{view.ViewId}': {error}",
                    view.ViewId));
                length = 0;
                return false;
            }

            maximumEndExclusive = Math.Max(maximumEndExclusive, range.EndExclusive);
            hasRead = true;
        }

        foreach (CompositionProfileMetadataBinding binding in profile.MetadataBindings.Where(binding =>
                     StringComparer.Ordinal.Equals(binding.SpaceId, input.SpaceId)))
        {
            _ = family.TryResolveStructure(
                resolvedMap.ImageMap.MapId,
                binding.StructureId,
                out FirmwareMetadataStructure? structure);
            long metadataEnd = family.GetMaximumMetadataReadEnd(resolvedMap, structure!);
            maximumEndExclusive = Math.Max(maximumEndExclusive, metadataEnd);
            hasRead = true;
        }

        foreach (MutableCompositionProfileSpace cloneTarget in profile.Spaces
                     .OfType<MutableCompositionProfileSpace>()
                     .Where(space => space.Initializer is CloneProfileInitializer clone &&
                         StringComparer.Ordinal.Equals(clone.SourceSlotId, input.SlotId)))
        {
            maximumEndExclusive = Math.Max(
                maximumEndExclusive,
                ResolveMutableSpaceCapacity(cloneTarget, resolvedMap.CapacityBytes));
            hasRead = true;
        }

        if (!hasRead)
        {
            issues.Add(new CompositionIssue(
                InvalidInputGeometry,
                $"{inputKind} input space '{input.SpaceId}' has no source view, metadata read, or clone " +
                $"initialization from which to derive its {spanDescription} span.",
                input.SpaceId));
            length = 0;
            return false;
        }

        length = maximumEndExclusive;
        return true;
    }

    private static bool TryResolveSelectorRange(
        CompositionProfileView view,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        out ByteRange range,
        out string? error)
    {
        range = default;
        error = null;
        try
        {
            switch (view.Selector)
            {
                case MapRegionViewSelector regionSelector:
                    FirmwareRegion? region = resolvedMap.ImageMap.Regions.SingleOrDefault(candidate =>
                        StringComparer.Ordinal.Equals(candidate.RegionId, regionSelector.RegionId));
                    if (region is null)
                    {
                        error = $"View '{view.ViewId}' names unknown map region '{regionSelector.RegionId}'.";
                        return false;
                    }

                    range = region.Range;
                    return true;
                case MapRegionSliceViewSelector sliceSelector:
                    FirmwareRegion? slicedRegion = resolvedMap.ImageMap.Regions.SingleOrDefault(candidate =>
                        StringComparer.Ordinal.Equals(candidate.RegionId, sliceSelector.RegionId));
                    if (slicedRegion is null)
                    {
                        error = $"View '{view.ViewId}' names unknown map region '{sliceSelector.RegionId}'.";
                        return false;
                    }

                    range = new ByteRange(
                        checked(slicedRegion.Range.Start + sliceSelector.RelativeRange.Start),
                        sliceSelector.RelativeRange.Length);
                    if (!slicedRegion.Range.Contains(range))
                    {
                        error = $"View '{view.ViewId}' escapes map region '{sliceSelector.RegionId}'.";
                        return false;
                    }

                    return true;
                case SpaceRangeViewSelector spaceSelector:
                    range = spaceSelector.Range;
                    return true;
                case RegionTemplateRangeViewSelector templateSelector:
                    if (!TryResolveRegionInstance(
                            resolvedMap,
                            templateSelector.RegionInstanceId,
                            out FirmwareRegionInstance? instance,
                            out string? instanceError) ||
                        instance is null)
                    {
                        error = $"View '{view.ViewId}' names {instanceError}.";
                        return false;
                    }

                    FirmwareRegion? relativeRegion = instance.Template.Regions.SingleOrDefault(candidate =>
                        StringComparer.Ordinal.Equals(
                            candidate.RegionId,
                            templateSelector.TemplateRegionId));
                    if (relativeRegion is null)
                    {
                        error = $"View '{view.ViewId}' names unknown template region " +
                            $"'{templateSelector.TemplateRegionId}' in instance " +
                            $"'{templateSelector.RegionInstanceId}'.";
                        return false;
                    }

                    range = relativeRegion.Range;
                    return true;
                default:
                    error = $"View '{view.ViewId}' uses an unsupported selector.";
                    return false;
            }
        }
        catch (OverflowException)
        {
            error = $"View '{view.ViewId}' range overflows its declared bounds.";
            return false;
        }
    }

    private static bool TryResolveRegionInstance(
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        string instanceId,
        out FirmwareRegionInstance? instance,
        out string? error)
    {
        FirmwareRegionInstance[] matches =
        [
            .. resolvedMap.ImageMap.RegionSets
                .SelectMany(static candidateSet => candidateSet.RegionInstances)
                .Where(candidate => StringComparer.Ordinal.Equals(candidate.InstanceId, instanceId)),
        ];
        if (matches.Length == 0)
        {
            instance = null;
            error = $"unknown region instance '{instanceId}'";
            return false;
        }

        if (matches.Length != 1)
        {
            instance = null;
            error = $"ambiguous region instance '{instanceId}'";
            return false;
        }

        instance = matches[0];
        error = null;
        return true;
    }
}
