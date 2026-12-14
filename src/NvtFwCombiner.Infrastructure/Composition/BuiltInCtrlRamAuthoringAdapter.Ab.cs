using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class V2BuiltInFirmwareSource
{
    public AbReferenceValidation ValidateAbReference(CompiledComposition layout, ReadOnlyMemory<byte> reference)
    {
        bool hasTrustedShape = false;
        if (layout.V2Details.Provenance.IcIdentity is not null)
        {
            return new(false, [new(CanonicalCapabilityCompilationContract.SourceMismatchIssueCode,
                "AB detection requires a bank association from the same firmware source.")]);
        }
        try
        {
            FirmwareArtifactPayload payload = new(CompositionAddressSpaceIds.ReferenceBase, reference.Span);
            string memberId = layout.V2Details.Provenance.Context.MemberId;
            BankReplaceRouteBinding? countSource = CanonicalDynamicRouteInventory.FindBankReplaceBinding(memberId, "1-ic");
            if (countSource?.Definition.FinalizationKind == BankReferenceFinalizationKind.RunAbHeaderProcessor)
            {
                hasTrustedShape = HasTrustedPartialAbStructure(layout, payload);
            }
            int count = countSource?.Definition.FinalizationKind == BankReferenceFinalizationKind.RunAbHeaderProcessor
                ? V2CompositionPlanCompiler.ReadPartialAbNativeCount(layout, payload,
                    countSource.Definition.Local, BuiltInV2BundleRegistry.All[countSource.Local.Route.BundleId]
                        .GetFirmwareFamily(countSource.Definition.Local.ProfileId,
                            countSource.Definition.Local.ProfileVersion))
                : V2CompositionPlanCompiler.ReadAbNativeCount(layout, payload);
            BankReplaceRouteBinding definitionRoute = CanonicalDynamicRouteInventory.FindBankReplaceBinding(
                memberId, count == 1 ? "1-ic" : countSource?.Definition.FinalizationKind ==
                    BankReferenceFinalizationKind.RunAbHeaderProcessor ? "2-ic" : "2-8-ic") ??
                throw new ArgumentException("AB Reference has no trusted bank shape for its native IC count.");
            BankReferenceReplaceDefinition definition = definitionRoute.Definition;
            BankReferenceDefinitionSource source = definition.Layout;
            V2CompiledCompositionDetails details = layout.V2Details;
            if (details.ProfileId != source.ProfileId || details.ProfileVersion != source.ProfileVersion ||
                details.Provenance.Bundle.ContentHash != source.Bundle.ContentHash ||
                details.Provenance.ProfileEntry.ContentHash != source.Entry.ContentHash ||
                details.Provenance.Context.FamilyContentHash != source.FamilyHash ||
                details.Provenance.ResolvedMap.ImageMap.MapId != source.MapId)
            {
                return new(hasTrustedShape,
                    [new(CompositionIssueCodes.BankReferenceInvalid, "AB detection requires the exact trusted layout definition.")]);
            }
            BankReferenceDefinitionSource local = definition.Local;
            IReadOnlyList<FirmwareImageMap> maps = BuiltInV2BundleRegistry.All[definitionRoute.Local.Route.BundleId]
                .GetMapVariants(local.ProfileId, local.ProfileVersion, local.MemberId, ExperienceIds.CtrlRamReplace,
                    out IReadOnlyList<CompositionIssue> issues);
            if (issues.Count != 0)
            {
                return new(hasTrustedShape, issues);
            }
            FirmwareImageMap map = maps.Single(candidate => candidate.MapId == local.MapId);
            V2CompositionPlanCompiler.ValidateAbReference(layout, payload, definition, map);
            return new(true, []);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidDataException or InvalidOperationException or OverflowException)
        {
            return new(hasTrustedShape,
                [new(CompositionIssueCodes.BankReferenceInvalid, exception.Message, CompositionSlotIds.ReplaceBase)]);
        }
    }

    private static bool HasTrustedPartialAbStructure(CompiledComposition layout, FirmwareArtifactPayload reference)
    {
        string memberId = layout.V2Details.Provenance.Context.MemberId;
        string mapId = layout.V2Details.Provenance.ResolvedMap.ImageMap.MapId;
        foreach (string variant in (string[])["1-ic", "2-ic", "2-8-ic"])
        {
            BankReplaceRouteBinding? binding = CanonicalDynamicRouteInventory.FindBankReplaceBinding(memberId, variant);
            if (binding?.Definition.FinalizationKind != BankReferenceFinalizationKind.RunAbHeaderProcessor ||
                binding.Definition.Layout.MapId != mapId)
            {
                continue;
            }
            try
            {
                BankReferenceDefinitionSource local = binding.Definition.Local;
                IReadOnlyList<FirmwareImageMap> maps = BuiltInV2BundleRegistry.All[binding.Local.Route.BundleId]
                    .GetMapVariants(local.ProfileId, local.ProfileVersion, local.MemberId,
                        ExperienceIds.CtrlRamReplace, out IReadOnlyList<CompositionIssue> issues);
                if (issues.Count != 0) { continue; }
                FirmwareImageMap map = maps.Single(candidate => candidate.MapId == local.MapId);
                V2CompositionPlanCompiler.ValidateAbReference(layout, reference, binding.Definition, map);
                return true;
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidDataException or InvalidOperationException or OverflowException)
            {
                // Another declared local route may share this AB map; only a complete trusted check proves shape.
            }
        }
        return false;
    }

    public BuiltInFirmwareSourceResult<CapabilityRouteIdentity> ResolveAbReferenceRoute(string icId, string number)
    {
        BankReplaceRouteBinding? single = string.IsNullOrWhiteSpace(icId) ? null :
            CanonicalDynamicRouteInventory.FindBankReplaceBinding(IcIdentifier.Normalize(icId), "1-ic");
        string? variant = number switch
        {
            IcNumberSelectionTokens.SingleChip => "1-ic",
            IcNumberSelectionTokens.Cascade
                when single?.Definition.FinalizationKind == BankReferenceFinalizationKind.RunAbHeaderProcessor => "2-ic",
            IcNumberSelectionTokens.CascadeTwoToEight
                when single?.Definition.FinalizationKind != BankReferenceFinalizationKind.RunAbHeaderProcessor => "2-8-ic",
            _ => null,
        };
        BankReplaceRouteBinding? binding = variant is null || string.IsNullOrWhiteSpace(icId)
            ? null
            : CanonicalDynamicRouteInventory.FindBankReplaceBinding(IcIdentifier.Normalize(icId), variant);
        return binding is not null
            ? new BuiltInFirmwareSourceResult<CapabilityRouteIdentity>.Available(binding.Identity)
            : new BuiltInFirmwareSourceResult<CapabilityRouteIdentity>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.SelectionRejected, "CtrlRam.Ab.ExactRoute"));
    }

    public BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> ReadAbCtrlRamRoute(
        CapabilityRouteIdentity identity, FirmwareArtifactPayload reference)
    {
        try
        {
            return ResolveAb(identity, reference);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidDataException or InvalidOperationException or OverflowException)
        {
            return new BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.CompilationRejected, "CtrlRam.Ab.Reference")
            {
                CompilationIssues = [new CompositionIssue(CompositionIssueCodes.BankReferenceInvalid, exception.Message, CompositionSlotIds.ReplaceBase)],
            });
        }
    }

    private static BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> ResolveAb(
        CapabilityRouteIdentity identity, FirmwareArtifactPayload reference)
    {
        BankReplaceRouteBinding definitionRoute = CanonicalDynamicRouteInventory.FindBankReplaceBinding(
            identity.RouteId) ??
            throw new ArgumentException("AB Replace route lost its trusted parent binding.");
        BankReferenceReplaceDefinition definition = definitionRoute.Definition;
        BankReferenceDefinitionSource source = definition.Layout;
        BuiltInV2Bundle layoutBundle = BuiltInV2BundleRegistry.All.Values.Single(bundle =>
            bundle.ContentHash == definition.Layout.Bundle.ContentHash);
        BuiltInV2Bundle localBundle = BuiltInV2BundleRegistry.All[definitionRoute.Local.Route.BundleId];
        FirmwareImageMap layoutMap = definitionRoute.Layout.GetMapVariants(out _, out _).Single();
        TopologySelection? layoutTopology = layoutMap.Applicability.TopologyRequirement.Kind switch
        {
            TopologyRequirementKind.SingleChip => IcNumberSelectionTokens.NumberSelectorTopology(1),
            TopologyRequirementKind.Cascade => IcNumberSelectionTokens.NumberSelectorTopology(2),
            TopologyRequirementKind.None => null,
            TopologyRequirementKind.ExactCount => null,
            _ => null,
        };
        V2CompositionPlanCompileResult layoutResult = layoutBundle.Compile(source.ProfileId, source.ProfileVersion,
            source.MemberId, ExperienceIds.AbMerge, reference.LengthBytes, layoutTopology,
            [new FirmwareArtifactPayload("dp-ab-input", reference.Bytes)], selectedInputSlotIds: ["dp-ab-input"]);
        if (!layoutResult.IsCompiled)
        {
            return new BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.CompilationRejected, "CtrlRam.Ab.Layout")
            {
                CompilationIssues = [.. layoutResult.Issues],
            });
        }
        CompiledComposition layout = layoutResult.CompiledComposition!;
        int nativeCount = definition.FinalizationKind == BankReferenceFinalizationKind.RunAbHeaderProcessor
            ? V2CompositionPlanCompiler.ReadPartialAbNativeCount(layout, reference, definition.Local,
                localBundle.GetFirmwareFamily(definition.Local.ProfileId, definition.Local.ProfileVersion))
            : V2CompositionPlanCompiler.ReadAbNativeCount(layout, reference);
        return new BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Available(new(layout,
            definition.LocalBankRange, nativeCount, requests =>
                new BuiltInFirmwareSourceResult<CompiledComposition>.Available(localBundle.CompileBankReplace(
                    layout, reference, definition, nativeCount, requests))));
    }
}
