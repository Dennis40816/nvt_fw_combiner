// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    // Exact publication evidence retains its plan pin; authoring uses runtime admission.
    // Both consume the same explicit request and compiler.
    internal BuiltInFirmwareSourceResult<CompiledComposition> CompileLogicalOutput(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, V2LogicalOutputCompileRequest request,
        bool specializeLogicalOutput = false)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(request);
        if (identity.WorkflowId != ExperienceIds.GeneralMerge)
        {
            return _source.Missing<CompiledComposition>("Dynamic.LogicalOutput.Workflow");
        }
        ImmutableDictionary<string, IcFactValue> runtime = declaration.Facts.SetItem("setting.requested-output-length",
            IcFactValue.String("0x" + request.OutputInitializer.Capacity.ToString("X", CultureInfo.InvariantCulture)))
            .SetItem("setting.requested-fill-byte", IcFactValue.Integer(request.OutputInitializer.FillByte));
        return CompileDynamicRequest(identity, declaration, new IcRuleCompileRequest(
            [.. request.Bindings.Select(static binding => new IcResolvedInput(binding.BindingId, binding.SlotId, binding.ExactLengthBytes))],
            [.. request.Mappings], []), null, runtime, request.OutputInitializer.FillByte,
            specializeLogicalOutput: specializeLogicalOutput);
    }

    // General Replace's existing authoring adapter supplies lengths and mappings.
    // The default is the selected declaration's physical capacity.
    internal BuiltInFirmwareSourceResult<CompiledComposition> CompileGeneralReplace(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, long? requestedMapCapacity,
        IReadOnlyList<AddressSpace> sources, IReadOnlyList<ExplicitMapping> mappings)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(mappings);
        BuiltInFirmwareSourceResult<IcRuleSelection> selected = SelectDynamicDeclaration(identity, declaration, declaration.Facts, out (IcPublishedRoute Route, IcCatalogSelectionDeclaration Declaration) published);
        if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(refused.Refusal);
        }
        long? capacity = selected.Require().Layout.Size.Length;
        return identity.WorkflowId != ExperienceIds.GeneralReplace || capacity is null
            ? DynamicFailure<CompiledComposition>("profile.v2.runtime-reference-replace.binding-invalid")
            : requestedMapCapacity is not null && requestedMapCapacity != capacity
            ? DynamicFailure<CompiledComposition>(new CompositionIssue("profile.v2.compile.map-selection-invalid",
                "The selected trusted V2 profile must identify a canonical image map for the requested runtime reference-replace capacity and topology."))
            : CompileSelectedRequest(identity, published, selected.Require(), new IcRuleCompileRequest(
                [new IcResolvedInput("reference-image", "reference-base", capacity.Value),
                    .. sources.Select(static source => new IcResolvedInput(source.AddressSpaceId, "source", source.Length))],
                [.. mappings], []));
    }

    internal BuiltInFirmwareSourceResult<CompiledComposition> CompileRuntimeReferenceReplace(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration,
        IReadOnlyList<FirmwareArtifactPayload> capturedReferences, V2RuntimeReferenceReplaceCompileRequest request,
        TopologySelection? topology = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(capturedReferences);
        if (identity.WorkflowId is not (ExperienceIds.GeneralReplace or ExperienceIds.CtrlRamReplace))
        {
            return _source.Missing<CompiledComposition>("Dynamic.ReferenceReplace.Workflow");
        }
        if (identity.WorkflowId == ExperienceIds.GeneralReplace && topology is not null)
        {
            return DynamicFailure<CompiledComposition>(new CompositionIssue("profile.v2.runtime-reference-replace.topology-not-admitted",
                "Only a topology-disambiguating runtime reference-replace profile can use an explicit topology selection."));
        }
        V2ExplicitMappingInputBinding[] references = [.. request.Bindings.Where(static binding => binding is not null &&
            binding.SlotId == CompositionAddressSpaceIds.ReferenceBase)];
        if (references is not [V2ExplicitMappingInputBinding reference] || reference.ExactLengthBytes <= 0)
        {
            return DynamicFailure<CompiledComposition>(new CompositionIssue("profile.v2.runtime-reference-replace.reference-length-invalid",
                "Runtime reference-replace compilation requires exactly one positive-length reference-image binding to select its canonical map."));
        }
        if ((identity.WorkflowId == ExperienceIds.GeneralReplace && capturedReferences.Count != 0) || capturedReferences.Count > 1 ||
            (capturedReferences.Count == 1 && (capturedReferences[0].ArtifactId != reference.BindingId || capturedReferences[0].LengthBytes != reference.ExactLengthBytes)))
        {
            return DynamicFailure<CompiledComposition>(new CompositionIssue("profile.v2.runtime-reference-replace.resolution-artifact-invalid",
                "Only a topology-disambiguating runtime reference-replace profile may supply one immutable map-resolution artifact matching the reference binding identity and length."));
        }
        if (request.SourceEnvelope is { } envelope &&
            !V2RuntimeReferenceAdmission.IsEnvelopeLengthValid(reference.ExactLengthBytes, envelope.LayoutTemplateCapacity))
        {
            return DynamicFailure<CompiledComposition>(TrustedProfileBundleCatalog.CreateRuntimeReferenceEnvelopeMapSelectionIssue());
        }
        if (request.FirmwareVersionEdit is not null && identity.WorkflowId != ExperienceIds.CtrlRamReplace)
        {
            return _source.Missing<CompiledComposition>("Dynamic.ReferenceReplace.FirmwareVersionEditDeclaration");
        }
        ImmutableDictionary<string, IcFactValue> runtimeFacts = identity.WorkflowId == ExperienceIds.CtrlRamReplace && topology is not null
            ? declaration.Facts.SetItem("ic-count", IcFactValue.Integer(topology.ChipCount)) : declaration.Facts;
        BuiltInFirmwareSourceResult<IcRuleSelection> selectionResult = SelectDynamicDeclaration(identity, declaration, runtimeFacts, out (IcPublishedRoute Route, IcCatalogSelectionDeclaration Declaration) published);
        if (selectionResult is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(refused.Refusal);
        }
        IcRuleSelection selection = selectionResult.Require();
        if (request.FirmwareVersionEdit is not null && !selection.Layout.Banks.IsEmpty)
        {
            return _source.Missing<CompiledComposition>("Dynamic.ReferenceReplace.FirmwareVersionEditDeclaration");
        }
        if (selection.Layout.Size.Length is { } templateCapacity && reference.ExactLengthBytes != templateCapacity && request.SourceEnvelope is null)
        {
            return DynamicFailure<CompiledComposition>(new CompositionIssue("profile.v2.compile.map-selection-invalid",
                "The selected trusted V2 profile must identify a canonical image map for the requested runtime reference-replace capacity and topology."));
        }
        BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap> factsResult =
            ReadDynamicPhysicalFacts(identity, selection, capturedReferences, topology, out FirmwareMapResolutionResult? mapResolution);
        if (factsResult is BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused factsRefused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(mapResolution is null
                ? factsRefused.Refusal
                : factsRefused.Refusal with
                {
                    CompilationIssues = [.. TrustedProfileBundleCatalog.PreparationFailureIssues(factsRefused.Refusal.CompilationIssues)],
                });
        }
        IReadOnlyList<CompositionIssue> admissionIssues = IcContractProjector.ValidateRuntimeReferenceRequest(selection, request);
        if (admissionIssues.Count != 0)
        {
            return DynamicFailure<CompiledComposition>(admissionIssues);
        }
        BuiltInFirmwareSourceResult<ImmutableDictionary<string, IcResolvedProcessor>> processors = ResolveCtrlRamProcessors(selection, request);
        return processors is BuiltInFirmwareSourceResult<ImmutableDictionary<string, IcResolvedProcessor>>.Refused processorRefused
            ? new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(processorRefused.Refusal)
            : CompileSelectedRequest(identity, published, selection, new IcRuleCompileRequest(
                [.. request.Bindings.Select(static binding => new IcResolvedInput(binding.BindingId, binding.SlotId, binding.ExactLengthBytes))],
                [.. request.Mappings], processors.Require())
            {
                FirmwareVersionEdit = request.FirmwareVersionEdit,
            }, topology, capturedArtifacts: capturedReferences, physicalFacts: factsResult.Require());
    }

    internal BuiltInFirmwareSourceResult<CompiledComposition> CompileDynamicRequest(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, IcRuleCompileRequest request,
        TopologySelection? topology = null, ImmutableDictionary<string, IcFactValue>? runtimeFacts = null, byte? fillByte = null,
        IReadOnlyList<FirmwareArtifactPayload>? capturedArtifacts = null, bool specializeLogicalOutput = false)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(request);
        BuiltInFirmwareSourceResult<IcRuleSelection> selected = SelectDynamicDeclaration(identity, declaration, runtimeFacts ?? declaration.Facts, out (IcPublishedRoute Route, IcCatalogSelectionDeclaration Declaration) published);
        return selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused
            ? new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(refused.Refusal)
            : CompileSelectedRequest(identity, published, selected.Require(), request, topology, fillByte, capturedArtifacts, specializeLogicalOutput);
    }

    private BuiltInFirmwareSourceResult<CompiledComposition> CompileSelectedRequest(CapabilityRouteIdentity identity,
        (IcPublishedRoute Route, IcCatalogSelectionDeclaration Declaration) published, IcRuleSelection selection,
        IcRuleCompileRequest request, TopologySelection? topology = null, byte? fillByte = null,
        IReadOnlyList<FirmwareArtifactPayload>? capturedArtifacts = null, bool specializeLogicalOutput = false,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap? physicalFacts = null)
    {
        (IcPublishedRoute row, IcCatalogSelectionDeclaration declaration) = published;
        if (selection.Plan.Kind == ExperienceIds.CtrlRamReplace && topology is null)
        {
            return _source.Missing<CompiledComposition>("Dynamic.ReferenceReplace.RequestedTopology");
        }
        if (fillByte is not null && fillByte != selection.Plan.Initial.Fill)
        {
            return _source.Missing<CompiledComposition>("GeneralMerge.Initializer.FillByte");
        }
        IcRuleCatalog catalog = _source.Catalog.Require();
        if (physicalFacts is null && request.FirmwareVersionEdit is not null)
        {
            BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap> factsResult =
                ReadDynamicPhysicalFacts(identity, selection, capturedArtifacts ?? [], topology);
            if (factsResult is BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused factsRefused)
            {
                return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(factsRefused.Refusal);
            }
            physicalFacts = factsResult.Require();
        }
        request = request with { FirmwareVersionMap = physicalFacts };
        BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> result =
            CompilePublishedPlan(identity, row, declaration, selection, request, specializeLogicalOutput);
        if (result is BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Refused planRefused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(planRefused.Refusal);
        }
        IcCompiledRulePlan compiled = result.Require().Plan;
        if (row.Profiles is not [IcPublishedProfile profile])
        {
            return _source.Missing<CompiledComposition>("Dynamic.ExactPublishedProfile");
        }
        if (physicalFacts is null && selection.Plan.Kind is ExperienceIds.CtrlRamReplace or ExperienceIds.GeneralReplace)
        {
            BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap> factsResult =
                ReadDynamicPhysicalFacts(identity, selection, capturedArtifacts ?? [], topology);
            if (factsResult is BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused factsRefused)
            {
                return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(factsRefused.Refusal);
            }
            physicalFacts = factsResult.Require();
        }
        BuiltInFirmwareSourceResult<IcCompilationIdentity> projected = _source.Publication.ProjectDynamicPublicationIdentity(identity, selection);
        return projected is BuiltInFirmwareSourceResult<IcCompilationIdentity>.Refused identityFailure
            ? new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(identityFailure.Refusal)
            : DynamicCompositionResult(IcContractProjector.ProjectDynamicComposition(catalog, selection, compiled,
                projected.Require(), profile, identity.MapVariant, request.Inputs, topology,
                capturedArtifacts is null ? [] : [.. capturedArtifacts.Select(static artifact => artifact.Identity)], physicalFacts));
    }

    internal BuiltInFirmwareSourceResult<IcRuleSelection> SelectDynamicDeclaration(CapabilityRouteIdentity identity,
        IcCatalogSelectionDeclaration declaration, ImmutableDictionary<string, IcFactValue> runtimeFacts,
        out (IcPublishedRoute Route, IcCatalogSelectionDeclaration Declaration) published)
    {
        published = default;
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(declaration);
        return _source.Catalog is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? new BuiltInFirmwareSourceResult<IcRuleSelection>.Refused(refused.Refusal)
            : _source.Publication.SelectDynamicDeclaration(identity, declaration, runtimeFacts, out published);
    }

    internal static BuiltInFirmwareSourceResult<T>.Refused DynamicFailure<T>(IcFileError error)
    {
        // A refusal that reuses a V2 admission keeps its typed issues on the public result.
        return new(new(BuiltInFirmwareSourceRefusalKind.CompilationRejected, error.Subject ?? "Dynamic.Compilation", error)
        {
            CompilationIssues = error.CompilationIssues,
        });
    }

    internal static BuiltInFirmwareSourceResult<T>.Refused DynamicFailure<T>(string code)
    {
        return DynamicFailure<T>(new CompositionIssue(code, "IC compilation refused: " + code));
    }

    private static BuiltInFirmwareSourceResult<T>.Refused DynamicFailure<T>(CompositionIssue issue)
    {
        return DynamicFailure<T>([issue]);
    }

    private static BuiltInFirmwareSourceResult<T>.Refused DynamicFailure<T>(IReadOnlyList<CompositionIssue> issues)
    {
        return DynamicFailure<T>(new IcFileError(IcFileErrorCode.InvalidCompilation, new SourceMark(1, 1), issues[0].Code)
        {
            CompilationIssues = [.. issues],
        });
    }
}
