using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Profiles.V2.V2BankReferenceAdmission;
using static NvtFwCombiner.Profiles.V2.V2BankReferenceStages;

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2CompositionPlanCompiler
{
    /// <summary>Prepares the trusted Perfect-family bank route without granting product execution eligibility.</summary>
    internal static V2RuntimeReferenceBankReplacePlan PrepareAbRuntimeReferenceReplace(
        CompiledComposition abLayout,
        FirmwareArtifactPayload reference,
        BankReferenceReplaceDefinition definition,
        int topologyCount,
        TrustedProfileBundleCatalog localCatalog,
        IReadOnlyList<V2RuntimeReferenceBankReplaceRequest> requests)
    {
        ArgumentNullException.ThrowIfNull(abLayout);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(localCatalog);
        ArgumentNullException.ThrowIfNull(requests);
        if (definition.FinalizationKind == BankReferenceFinalizationKind.RunAbHeaderProcessor)
        {
            return PreparePartialAbRuntimeReferenceReplace(abLayout, reference, definition,
                topologyCount, localCatalog, requests);
        }
        RequireBankShape(requests.Count is >= 1 and <= 2, "One or two selected banks are required.");
        (FirmwareImageMap map, FirmwareRegionInstance a, FirmwareRegionInstance b, long capacity, long delta,
            CompositionOperation[] relocation) = ValidateAbReferenceLayout(abLayout, reference, definition);
        var banks = new List<V2RuntimeReferenceBankReplaceBinding>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        V2ExplicitMappingInputBinding[]? sharedSources = null;
        foreach (V2RuntimeReferenceBankReplaceRequest request in requests.OrderBy(static request => request.BankInstanceId, StringComparer.Ordinal))
        {
            RequireBankShape(request.BankInstanceId is "a-bank" or "b-bank" && seen.Add(request.BankInstanceId),
                "Selected banks must be unique canonical A/B instances.");
            V2ExplicitMappingInputBinding[] references = [.. request.Replace.Bindings.Where(static binding => binding.SlotId == CompositionAddressSpaceIds.ReferenceBase)];
            RequireBankShape(references.Length == 1 && references[0].BindingId == reference.ArtifactId &&
                references[0].ExactLengthBytes == capacity, "Bank-local Reference binding must identify the captured AB Reference and local capacity.");
            V2ExplicitMappingInputBinding[] sources = [.. request.Replace.Bindings.Where(static binding => binding.SlotId != CompositionAddressSpaceIds.ReferenceBase)
                .OrderBy(static binding => binding.BindingId, StringComparer.Ordinal)];
            RequireBankShape(sharedSources is null || sources.Select(static item => (item.BindingId, item.SlotId, item.ExactLengthBytes))
                .SequenceEqual(sharedSources.Select(static item => (item.BindingId, item.SlotId, item.ExactLengthBytes))),
                "Selected banks must share the same source bindings.");
            sharedSources = sources;
            long start = request.BankInstanceId == a.InstanceId ? a.BaseOffset : b.BaseOffset;
            FirmwareArtifactPayload localReference = CaptureBankReference(reference,
                new ByteRange(start, capacity), capacity, reference.ArtifactId);
            CompiledComposition local = CompileBankLocalReference(definition, topologyCount,
                localCatalog, localReference, request);
            if (banks.Count == 0)
            {
                ValidateBankNativeInputs(map, local.V2Details.Provenance.ResolvedMap.ImageMap,
                    reference, relocation.Single(static operation => operation.OperationId == "relocate-tpb-diff").TargetRange,
                    capacity, delta, topologyCount);
            }

            ValidateV2LocalBankPlan(local.Plan, capacity);
            foreach (CompiledValidationRequirement validation in local.V2Details.Provenance.ValidationRequirements)
            {
                RequireBankShape(validation is CompiledUniformInputRangeValidation or CompiledFirmwareConfigBackupVersionValidation or
                    CompiledFirmwareConfigBackupPlacementAuthorityValidation or CompiledFirmwareConfigBackupExpectedAddressValidation,
                    "Unsupported bank-local validation obligation.");
            }

            banks.Add(new V2RuntimeReferenceBankReplaceBinding(request.BankInstanceId, $"ab-replace/{request.BankInstanceId}/work",
                new ByteRange(start, capacity), new FirmwareArtifactPayload($"ab-replace/{request.BankInstanceId}/reference", localReference.Bytes), local));
        }

        return new V2RuntimeReferenceBankReplacePlan(abLayout, reference, definition,
            AssembleBankReferencePlan(reference, [.. banks.Select(ToPlanBank)], capacity, delta, relocation), banks);
    }

    /// <summary>Read-only structural verification shared by detection and execution; no replacement plan is created.</summary>
    internal static void ValidateAbReference(CompiledComposition abLayout, FirmwareArtifactPayload reference,
        BankReferenceReplaceDefinition definition, FirmwareImageMap localMap)
    {
        if (definition.FinalizationKind == BankReferenceFinalizationKind.RunAbHeaderProcessor)
        {
            _ = ValidatePartialAbReferenceLayout(abLayout, reference, definition, localMap);
            return;
        }
        (FirmwareImageMap map, _, _, long capacity, long delta, CompositionOperation[] relocation) =
            ValidateAbReferenceLayout(abLayout, reference, definition);
        ValidateBankNativeInputs(map, localMap, reference,
            relocation.Single(static operation => operation.OperationId == "relocate-tpb-diff").TargetRange,
            capacity, delta, ReadAbNativeCount(abLayout, reference));
    }

    private static V2RuntimeReferenceBankReplacePlan PreparePartialAbRuntimeReferenceReplace(
        CompiledComposition abLayout, FirmwareArtifactPayload reference, BankReferenceReplaceDefinition definition,
        int topologyCount, TrustedProfileBundleCatalog localCatalog,
        IReadOnlyList<V2RuntimeReferenceBankReplaceRequest> requests)
    {
        RequireBankShape(requests.Count is >= 1 and <= 2, "One or two selected banks are required.");
        TrustedCompositionProfileCatalogEntry localProfile = localCatalog.SelectProfile(
            definition.Local.ProfileId, definition.Local.ProfileVersion, out _) ??
            throw new ArgumentException("Partial AB local profile is no longer trusted.");
        IReadOnlyList<FirmwareImageMap> localMaps = localCatalog.GetMapVariants(
            definition.Local.ProfileId, definition.Local.ProfileVersion, definition.Local.MemberId,
            localProfile.Profile.Header.ExperienceId, out _, out IReadOnlyList<CompositionIssue> mapIssues);
        RequireBankShape(mapIssues.Count == 0, string.Join("; ", mapIssues.Select(static issue => issue.Message)));
        FirmwareImageMap localMap = localMaps.Single(map => map.MapId == definition.Local.MapId);
        (FirmwareImageMap map, FirmwareRegion a, FirmwareRegion b, long delta,
            CompositionOperation diff, CompositionOperation finalizer, ByteRange[] headerAddressFields,
            ByteRange processorView) =
            ValidatePartialAbReferenceLayout(abLayout, reference, definition, localMap);
        int nativeCount = ReadPartialAbNativeCount(abLayout, reference, definition.Local,
            localProfile.Family.Family);
        RequireBankShape(nativeCount == topologyCount,
            $"AB native IC count Read {nativeCount}; selected topology is {topologyCount}.");

        var banks = new List<V2RuntimeReferenceBankReplaceBinding>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        V2ExplicitMappingInputBinding[]? sharedSources = null;
        foreach (V2RuntimeReferenceBankReplaceRequest request in requests.OrderBy(static item => item.BankInstanceId, StringComparer.Ordinal))
        {
            RequireBankShape(request.BankInstanceId is "a-bank" or "b-bank" && seen.Add(request.BankInstanceId),
                "Selected banks must be unique canonical A/B instances.");
            V2ExplicitMappingInputBinding[] references = [.. request.Replace.Bindings.Where(static binding =>
                binding.SlotId == CompositionAddressSpaceIds.ReferenceBase)];
            RequireBankShape(references.Length == 1 && references[0].BindingId == reference.ArtifactId &&
                references[0].ExactLengthBytes == definition.Local.CapacityBytes,
                "Bank-local Reference binding must identify the captured AB Reference and its local prefix.");
            V2ExplicitMappingInputBinding[] sources = [.. request.Replace.Bindings.Where(static binding =>
                binding.SlotId != CompositionAddressSpaceIds.ReferenceBase).OrderBy(static binding => binding.BindingId,
                StringComparer.Ordinal)];
            RequireBankShape(sharedSources is null || sources.Select(static item =>
                    (item.BindingId, item.SlotId, item.ExactLengthBytes)).SequenceEqual(sharedSources.Select(static item =>
                    (item.BindingId, item.SlotId, item.ExactLengthBytes))),
                "Selected banks must share the same source bindings.");
            sharedSources = sources;
            long bankStart = request.BankInstanceId == "a-bank" ? a.Range.Start : b.Range.Start;
            long localStart = checked(bankStart + definition.LocalBankRange.Start);
            FirmwareArtifactPayload localReference = CaptureBankReference(reference,
                new ByteRange(localStart, definition.LocalBankRange.Length), definition.LocalBankRange.Length, reference.ArtifactId);
            CompiledComposition local = CompileBankLocalReference(definition, topologyCount,
                localCatalog, localReference, request);
            ValidateV2LocalBankPlan(local.Plan, definition.Local.CapacityBytes,
                "Partial bank-local compilation must retain the existing single Replace/postbuild contract.");
            RequireBankShape(local.Plan.OrderedOperations.Single(static operation =>
                    operation.Kind == CompositionOperationKind.RunExternalProcessor).TargetRange == processorView,
                "Partial bank-local processor staging view changed from its trusted map.");
            foreach (CompiledValidationRequirement validation in local.V2Details.Provenance.ValidationRequirements)
            {
                RequireBankShape(validation is CompiledUniformInputRangeValidation or
                    CompiledFirmwareConfigBackupVersionValidation or
                    CompiledFirmwareConfigBackupPlacementAuthorityValidation or
                    CompiledFirmwareConfigBackupExpectedAddressValidation,
                    "Unsupported bank-local validation obligation.");
            }
            banks.Add(new V2RuntimeReferenceBankReplaceBinding(request.BankInstanceId,
                $"ab-replace/{request.BankInstanceId}/work",
                new ByteRange(localStart, definition.LocalBankRange.Length),
                new FirmwareArtifactPayload($"ab-replace/{request.BankInstanceId}/reference", localReference.Bytes), local));
        }

        return new V2RuntimeReferenceBankReplacePlan(abLayout, reference, definition,
            AssemblePartialBankReferencePlan(reference, [.. banks.Select(ToPlanBank)],
                definition.Local.CapacityBytes, delta, diff, finalizer, headerAddressFields), banks);
    }

    private static CompiledComposition CompileBankLocalReference(BankReferenceReplaceDefinition definition,
        int topologyCount, TrustedProfileBundleCatalog localCatalog, FirmwareArtifactPayload localReference,
        V2RuntimeReferenceBankReplaceRequest request)
    {
        TrustedCompositionProfileCatalogEntry localProfile = localCatalog.SelectProfile(
            definition.Local.ProfileId, definition.Local.ProfileVersion, out _) ??
            throw new ArgumentException("AB local profile is no longer trusted.");
        V2CompositionPlanCompileResult compiled = localCatalog.CompileRuntimeReferenceReplace(
            definition.Local.ProfileId, definition.Local.ProfileVersion, definition.Local.MemberId,
            localProfile.Profile.Header.ExperienceId,
            new TopologySelection(topologyCount, topologyCount == 1 ? "single" : "cascade_2to8",
                TopologySelectionSource.Requested, "number-selector"),
            [localReference], request.Replace);
        RequireBankShape(compiled.IsCompiled, string.Join("; ", compiled.Issues.Select(static issue => issue.Message)));
        return compiled.CompiledComposition!;
    }

    /// <summary>Reads the native count from both complete canonical bank views before choosing a local shape.</summary>
    internal static int ReadAbNativeCount(CompiledComposition abLayout, FirmwareArtifactPayload reference)
    {
        ArgumentNullException.ThrowIfNull(abLayout);
        ArgumentNullException.ThrowIfNull(reference);
        FirmwareImageMap map = abLayout.V2Details.Provenance.ResolvedMap.ImageMap;
        FirmwareRegionInstance[] banks = [.. map.RegionSets.SelectMany(static set => set.RegionInstances)
            .Where(static instance => instance.InstanceId is "a-bank" or "b-bank")];
        RequireBankShape(banks.Length == 2 && reference.LengthBytes == map.CapacityBytes,
            "AB native count requires two complete canonical bank views.");
        long tpStart = map.Regions.Single(static region => region.RegionId == "tpa-code").Range.Start;
        byte a = reference.Bytes[checked((int)(tpStart + 0x2B))];
        byte b = reference.Bytes[checked((int)(banks.Single(static bank => bank.InstanceId == "b-bank").BaseOffset + tpStart + 0x2B))];
        RequireBankShape(a is >= 1 and <= 8 && a == b,
            $"AB native IC count mismatch: A Read {a}, B Read {b}; expected equal counts in 1..8.");
        return a;
    }

    /// <summary>Resolve both Partial-family counts using the existing local profile's typed NVT Backup locator.</summary>
    internal static int ReadPartialAbNativeCount(CompiledComposition abLayout, FirmwareArtifactPayload reference,
        BankReferenceDefinitionSource local, FirmwareFamilyResolutionDefinition localFamily)
    {
        ArgumentNullException.ThrowIfNull(abLayout);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(local);
        ArgumentNullException.ThrowIfNull(localFamily);
        FirmwareImageMap map = abLayout.V2Details.Provenance.ResolvedMap.ImageMap;
        FirmwareRegion a = map.Regions.Single(static region => region.RegionId == "a-bank");
        FirmwareRegion b = map.Regions.Single(static region => region.RegionId == "b-bank");
        RequireBankShape(PartialAbSourceLengthMatches(abLayout, reference, map) &&
            a.Range.Length == b.Range.Length && a.Range.Start == 0 &&
            b.Range.Start == a.Range.Length && b.Range.EndExclusive == map.CapacityBytes &&
            local.CapacityBytes <= a.Range.Length, "Partial AB Reference has no exact complete bank/local geometry.");
        int countA = TrustedProfileBundleCatalog.ReadPartialBankNativeCount(localFamily, local,
            reference.Bytes.Slice(checked((int)a.Range.Start), checked((int)local.CapacityBytes)));
        int countB = TrustedProfileBundleCatalog.ReadPartialBankNativeCount(localFamily, local,
            reference.Bytes.Slice(checked((int)b.Range.Start), checked((int)local.CapacityBytes)));
        RequireBankShape(countA == countB,
            $"AB native IC count mismatch: A Read {countA}, B Read {countB}.");
        return countA;
    }

    private static (FirmwareImageMap Map, FirmwareRegion A, FirmwareRegion B, long Delta,
        CompositionOperation Diff, CompositionOperation Finalizer, ByteRange[] HeaderAddressFields,
        ByteRange ProcessorView) ValidatePartialAbReferenceLayout(
        CompiledComposition abLayout, FirmwareArtifactPayload reference,
        BankReferenceReplaceDefinition definition, FirmwareImageMap localMap)
    {
        V2CompiledCompositionDetails details = abLayout.V2Details;
        RequireExactAbLayout(details, definition.Layout);
        FirmwareImageMap map = details.Provenance.ResolvedMap.ImageMap;
        FirmwareRegion a = map.Regions.Single(static region => region.RegionId == "a-bank");
        FirmwareRegion b = map.Regions.Single(static region => region.RegionId == "b-bank");
        long delta = b.Range.Start;
        RequireBankShape(PartialAbSourceLengthMatches(abLayout, reference, map) && a.Range.Start == 0 &&
            a.Range.Length == definition.BankCapacityBytes && b.Range.Start == a.Range.Length &&
            b.Range.Length == a.Range.Length && b.Range.EndExclusive == map.CapacityBytes &&
            definition.LocalBankRange.Start == 0 &&
            definition.LocalBankRange.Length == localMap.CapacityBytes &&
            localMap.MapId == definition.Local.MapId,
            "Partial AB bank geometry or local Reference slice changed from its trusted definition.");
        CompositionOperation diff = abLayout.Plan.OrderedOperations.Single(static operation =>
            operation.Kind == CompositionOperationKind.TransformScalar);
        ScalarTransform transform = diff.ScalarTransform!;
        RequireBankShape(diff.TargetRange == new ByteRange(0xA120, sizeof(uint)) &&
            diff.SourceRange == diff.TargetRange && diff.SourceSpaceId == diff.TargetSpaceId &&
            transform.Width == ScalarTransformWidth.FourBytes &&
            transform.ByteOrder == ScalarTransformByteOrder.LittleEndian && transform.Addend == delta &&
            transform.AddendSource.SourceRegionInstanceId == "a-tp-placement" &&
            transform.AddendSource.TargetRegionInstanceId == "b-tp-placement",
            "Partial AB DIFF relocation differs from the trusted AB profile.");
        CompositionOperation finalizer = abLayout.Plan.OrderedOperations.Single(static operation =>
            operation.Kind == CompositionOperationKind.RunExternalProcessor);
        ExternalProcessorInvocation invocation = finalizer.ExternalProcessorInvocation!;
        ValidatePartialBankFinalizer(finalizer, delta, map.CapacityBytes);
        ByteRange[] headerAddressFields = [.. invocation.AllowedWriteRanges.Take(2)
            .Select(range => new ByteRange(checked(range.Start - delta), range.Length))];
        RequireBankShape(localMap.Regions.Any(static region => region.RegionId == "fw-config-source" &&
                region.Range == new ByteRange(PartialFirmwareConfigStart, PartialFirmwareConfigLength)) &&
            localMap.Regions.Any(static region => region.RegionId == "fw-config-backup" &&
                region.Range == new ByteRange(0x36000, PartialFirmwareConfigLength)),
            "Partial AB local FWConfig source/Backup authority changed.");
        ByteRange processorView = localMap.Regions.Single(static region => region.RegionId == "flash-image").Range;
        RequireBankShape(processorView.Start == 0 && processorView.EndExclusive <= definition.LocalBankRange.Length,
            "Partial AB processor staging view exceeds its local Reference slice.");
        ValidatePartialBankReference(reference, delta, headerAddressFields, diff.TargetRange, processorView);
        return (map, a, b, delta, diff, finalizer, headerAddressFields, processorView);
    }

    private static bool PartialAbSourceLengthMatches(CompiledComposition layout,
        FirmwareArtifactPayload reference, FirmwareImageMap map)
    {
        SourceEnvelopeExtent? envelope =
            (layout.V2Details.Provenance.Context as ResolvedMapV2CompilationContext)?.SourceEnvelope;
        return envelope is null
            ? reference.LengthBytes == map.CapacityBytes
            : envelope.SourceSlotId == "dp-ab-input" &&
                envelope.LayoutTemplateMapId == map.MapId &&
                envelope.LayoutTemplateCapacity == map.CapacityBytes &&
                envelope.ActualOutputLength == reference.LengthBytes &&
                layout.Plan.OutputInitialization.Capacity == reference.LengthBytes;
    }

    private static void RequireExactAbLayout(V2CompiledCompositionDetails details,
        BankReferenceDefinitionSource source)
    {
        RequireBankShape(details.ProfileId == source.ProfileId && details.ProfileVersion == source.ProfileVersion &&
            details.Provenance.Context is ResolvedMapV2CompilationContext &&
            details.Provenance.Context.MemberId == source.MemberId &&
            details.Provenance.Bundle.ContentHash == source.Bundle.ContentHash &&
            details.Provenance.ProfileEntry.ContentHash == source.Entry.ContentHash &&
            details.Provenance.Context.FamilyContentHash == source.FamilyHash &&
            details.Provenance.ResolvedMap.ImageMap.MapId == source.MapId &&
            details.ExperienceId == ExperienceIds.AbMerge,
            "Only the selected exact trusted AB layout is admitted by this preparation.");
    }

    private static (FirmwareImageMap Map, FirmwareRegionInstance A, FirmwareRegionInstance B, long Capacity,
        long Delta, CompositionOperation[] Relocation) ValidateAbReferenceLayout(
        CompiledComposition abLayout, FirmwareArtifactPayload reference, BankReferenceReplaceDefinition definition)
    {
        V2CompiledCompositionDetails details = abLayout.V2Details;
        BankReferenceDefinitionSource source = definition.Layout;
        RequireExactAbLayout(details, source);
        FirmwareImageMap map = details.Provenance.ResolvedMap.ImageMap;
        RequireBankShape(reference.LengthBytes == map.CapacityBytes,
            "Reference length and selected banks must match the canonical AB layout.");
        FirmwareRegionInstance[] instances = [.. map.RegionSets.SelectMany(static set => set.RegionInstances)];
        FirmwareRegionInstance a = instances.Single(static instance => instance.InstanceId == "a-bank");
        FirmwareRegionInstance b = instances.Single(static instance => instance.InstanceId == "b-bank");
        long delta = checked(b.BaseOffset - a.BaseOffset);
        long capacity = a.Template.Capacity;
        RequireBankShape(a.BaseOffset == 0 && delta == capacity && b.Template.Capacity == capacity &&
            checked(b.BaseOffset + capacity) == reference.LengthBytes, "AB bank geometry is not a contiguous equal-sized pair.");
        CompositionOperation[] relocation = [.. abLayout.Plan.OrderedOperations.Where(static operation =>
            operation.Kind == CompositionOperationKind.TransformScalar)];
        RequireBankShape(relocation.Length == 3 && !abLayout.Plan.OrderedOperations.Any(static operation =>
            operation.Kind == CompositionOperationKind.RunExternalProcessor), "AB relocation requires a different finalization contract.");
        foreach (CompositionOperation operation in relocation)
        {
            ScalarTransform transform = operation.ScalarTransform!;
            RequireBankShape(transform.Width == ScalarTransformWidth.FourBytes &&
                transform.ByteOrder == ScalarTransformByteOrder.LittleEndian && transform.Addend == delta &&
                transform.AddendSource.SourceRegionInstanceId == a.InstanceId &&
                transform.AddendSource.TargetRegionInstanceId == b.InstanceId &&
                operation.SourceSpaceId == operation.TargetSpaceId && operation.SourceRange == operation.TargetRange &&
                operation.TargetRange.EndExclusive <= capacity, "Unexpected canonical AB scalar relocation.");
        }

        // All address checks precede local compilation and every external operation, including A-only.
        ValidateBankAddresses(map, reference, relocation, capacity, delta);
        return (map, a, b, capacity, delta, relocation);
    }

    private static void ValidateBankAddresses(FirmwareImageMap map, FirmwareArtifactPayload reference,
        IReadOnlyList<CompositionOperation> relocation, long capacity, long delta)
    {
        FirmwareMetadataStructure header = map.MetadataSetBindings.SelectMany(static binding => binding.Value.Structures)
            .Single(static structure => structure.ArtifactBindingId == "tp-a-input" &&
                structure.Definition.TypedDefinition is FirmwareTpFlashHeaderDefinition);
        RequireBankShape(header.Locator is FirmwareAbsoluteRangeLocator, "AB Header requires its canonical absolute locator.");
        long headerStart = ((FirmwareAbsoluteRangeLocator)header.Locator).Range.Range.Start;
        var typed = (FirmwareTpFlashHeaderDefinition)header.Definition.TypedDefinition!;
        foreach (CompositionOperation operation in relocation)
        {
            FirmwareMetadataField addressField = header.Fields.Single(field => headerStart + field.Range.Start == operation.TargetRange.Start);
            FirmwareTpFlashHeaderFieldSemantics semantic = typed.FieldSemantics.Single(field => field.FieldId == addressField.FieldId);
            RequireBankShape(semantic.Role == TpFlashHeaderFieldRole.TpBinStartAddress,
                "Relocation must target a canonical TP BIN address field.");
            FirmwareTpFlashHeaderFieldSemantics sizeSemantic = typed.FieldSemantics.Single(field =>
                field.Subject == semantic.Subject && field.Role == TpFlashHeaderFieldRole.Size);
            FirmwareMetadataField size = header.Fields.Single(field => field.FieldId == sizeSemantic.FieldId);
            ValidateBankAddress(reference, addressField.FieldId, semantic.Subject, operation.TargetRange,
                new ByteRange(checked(headerStart + size.Range.Start), size.WidthBytes), capacity, delta);
        }
    }

    private static void ValidateBankNativeInputs(FirmwareImageMap abMap, FirmwareImageMap localMap,
        FirmwareArtifactPayload reference, ByteRange diffAddressField, long capacity, long delta, int topologyCount)
    {
        V2BankReferenceAdmission.ValidateBankNativeInputs(abMap.Regions.Single(static region => region.RegionId == "tpa-code").Range.Start,
            localMap.Regions.ToDictionary(static region => region.RegionId, static region => region.Range, StringComparer.Ordinal),
            reference, diffAddressField, capacity, delta, topologyCount);
    }

    /// <summary>Keeps V2 callers on the shared admission with their original refusal messages.</summary>
    private static void ValidateV2LocalBankPlan(CompositionPlan plan, long capacity,
        string message = "Bank-local compilation must retain the existing single Replace/postbuild contract.")
    {
        V2BankReferenceAdmission.ValidateV2LocalBankPlan(plan, capacity, message);
    }

    private static BankReferencePlanBinding ToPlanBank(V2RuntimeReferenceBankReplaceBinding bank)
    {
        return new BankReferencePlanBinding(bank.BankInstanceId, bank.WorkspaceId,
            bank.OutputRange, bank.Reference, bank.LocalComposition.Plan);
    }
}
