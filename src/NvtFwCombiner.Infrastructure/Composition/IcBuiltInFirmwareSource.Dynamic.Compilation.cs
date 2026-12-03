// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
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
            IcFactValue.String("0x" + request.OutputInitializer.Capacity.ToString("X", CultureInfo.InvariantCulture)));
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
        BuiltInFirmwareSourceResult<IcRuleSelection> selected = SelectDynamicDeclaration(identity, declaration, declaration.Facts);
        if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(refused.Refusal);
        }
        long? capacity = selected.Require().Layout.Size.Length;
        return identity.WorkflowId != ExperienceIds.GeneralReplace || capacity is null
            ? DynamicFailure<CompiledComposition>("profile.v2.runtime-reference-replace.binding-invalid")
            : requestedMapCapacity is not null && requestedMapCapacity != capacity
            ? DynamicFailure<CompiledComposition>("profile.v2.compile.map-selection-invalid")
            : CompileDynamicRequest(identity, declaration, new IcRuleCompileRequest(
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
        IcResolvedInput[] references = [.. request.Bindings.Where(static binding => binding.SlotId is
            "reference-base" or "reference").Select(static binding => new IcResolvedInput(binding.BindingId, "reference-base", binding.ExactLengthBytes))];
        if (references is not [IcResolvedInput reference] || reference.Length <= 0)
        {
            return DynamicFailure<CompiledComposition>("profile.v2.runtime-reference-replace.reference-length-invalid");
        }
        if (identity.WorkflowId == ExperienceIds.GeneralReplace && topology is not null)
        {
            return DynamicFailure<CompiledComposition>("profile.v2.runtime-reference-replace.topology-not-admitted");
        }
        if ((identity.WorkflowId == ExperienceIds.GeneralReplace && capturedReferences.Count != 0) || capturedReferences.Count > 1 ||
            (capturedReferences.Count == 1 && (capturedReferences[0].ArtifactId != reference.BindingId || capturedReferences[0].LengthBytes != reference.Length)))
        {
            return DynamicFailure<CompiledComposition>("profile.v2.runtime-reference-replace.resolution-artifact-invalid");
        }
        if (request.FirmwareVersionEdit is not null && identity.WorkflowId != ExperienceIds.CtrlRamReplace)
        {
            return _source.Missing<CompiledComposition>("Dynamic.ReferenceReplace.FirmwareVersionEditDeclaration");
        }
        ImmutableDictionary<string, IcFactValue> runtimeFacts = identity.WorkflowId == ExperienceIds.CtrlRamReplace && topology is not null
            ? declaration.Facts.SetItem("ic-count", IcFactValue.Integer(topology.ChipCount)) : declaration.Facts;
        BuiltInFirmwareSourceResult<IcRuleSelection> selectionResult = SelectDynamicDeclaration(identity, declaration, runtimeFacts);
        if (selectionResult is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(refused.Refusal);
        }
        IcRuleSelection selection = selectionResult.Require();
        if (request.FirmwareVersionEdit is not null && !selection.Layout.Banks.IsEmpty)
        {
            return _source.Missing<CompiledComposition>("Dynamic.ReferenceReplace.FirmwareVersionEditDeclaration");
        }
        if (identity.WorkflowId == ExperienceIds.CtrlRamReplace && topology is null)
        {
            return _source.Missing<CompiledComposition>("Dynamic.ReferenceReplace.RequestedTopology");
        }
        if (request.SourceEnvelope is { } requestedEnvelope &&
            (selection.Layout.SourceEnvelope is not { Reference: true } declaredEnvelope ||
             requestedEnvelope.LayoutTemplateCapacity != selection.Layout.Size.Length ||
             requestedEnvelope.UnexpectedLengthIssueCode != declaredEnvelope.Binding.UnexpectedLengthIssueCode ||
             !requestedEnvelope.ExpectedOuterLengths.SequenceEqual(declaredEnvelope.Binding.ExpectedOuterLengths)))
        {
            return DynamicFailure<CompiledComposition>("profile.v2.runtime-reference-replace.source-envelope-invalid");
        }
        if (selection.Layout.Size.Length is { } templateCapacity && reference.Length > templateCapacity && request.SourceEnvelope is null)
        {
            return DynamicFailure<CompiledComposition>("profile.v2.runtime-reference-replace.source-envelope-invalid");
        }
        BuiltInFirmwareSourceResult<ImmutableDictionary<string, IcResolvedProcessor>> processors = ResolveCtrlRamProcessors(selection, request);
        return processors is BuiltInFirmwareSourceResult<ImmutableDictionary<string, IcResolvedProcessor>>.Refused processorRefused
            ? new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(processorRefused.Refusal)
            : CompileDynamicRequest(identity, declaration, new IcRuleCompileRequest(
                [reference, .. request.Bindings.Where(binding => binding.BindingId != reference.BindingId)
                    .Select(static binding => new IcResolvedInput(binding.BindingId, binding.SlotId, binding.ExactLengthBytes))],
                [.. request.Mappings], processors.Require())
            {
                FirmwareVersionEdit = request.FirmwareVersionEdit,
            }, topology, runtimeFacts, capturedArtifacts: capturedReferences);
    }

    internal BuiltInFirmwareSourceResult<CompiledComposition> CompileDynamicRequest(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, IcRuleCompileRequest request,
        TopologySelection? topology = null, ImmutableDictionary<string, IcFactValue>? runtimeFacts = null, byte? fillByte = null,
        IReadOnlyList<FirmwareArtifactPayload>? capturedArtifacts = null, bool specializeLogicalOutput = false)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(request);
        BuiltInFirmwareSourceResult<IcRuleSelection> selected = SelectDynamicDeclaration(identity, declaration, runtimeFacts ?? declaration.Facts);
        if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(refused.Refusal);
        }
        IcRuleSelection selection = selected.Require();
        if (selection.Plan.Kind == ExperienceIds.CtrlRamReplace && topology is null)
        {
            return _source.Missing<CompiledComposition>("Dynamic.ReferenceReplace.RequestedTopology");
        }
        if (fillByte is not null && fillByte != selection.Plan.Initial.Fill)
        {
            return _source.Missing<CompiledComposition>("GeneralMerge.Initializer.FillByte");
        }
        IcRuleCatalog catalog = _source.Catalog.Require();
        IcPublishedRoute row = catalog.PublishedRoutes.First(route => route.RouteId == identity.RouteId);
        declaration = row.Publication.Selections.First(candidate => SameDynamicDeclaration(candidate, declaration));
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap? physicalFacts = null;
        if (request.FirmwareVersionEdit is not null)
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
        BuiltInIcTreeCapture capture = _source.Capture.Capture ?? throw new InvalidOperationException("An admitted catalog requires its capture.");
        IcFileResult<IcCompilationIdentity> projected = IcContractProjector.ProjectIdentity(selection, identity.IcId,
            capture.ReceiptSha256, capture.Identity, capture.FileHashes, capture.UnitHashes);
        return projected is IcFileResult<IcCompilationIdentity>.Failure identityFailure
            ? DynamicFailure<CompiledComposition>(identityFailure.Error)
            : DynamicCompositionResult(IcContractProjector.ProjectDynamicComposition(catalog, selection, compiled,
                ((IcFileResult<IcCompilationIdentity>.Success)projected).Value, profile, identity.MapVariant, request.Inputs, topology,
                capturedArtifacts is null ? [] : [.. capturedArtifacts.Select(static artifact => artifact.Identity)], physicalFacts));
    }

    private static bool SameDynamicDeclaration(IcCatalogSelectionDeclaration candidate, IcCatalogSelectionDeclaration declaration)
    {
        return candidate.SourcePath == declaration.SourcePath && candidate.BindingId == declaration.BindingId &&
            candidate.LayoutId == declaration.LayoutId && candidate.PlanId == declaration.PlanId &&
            candidate.V2PlanFingerprint == declaration.V2PlanFingerprint && candidate.Facts.Count == declaration.Facts.Count &&
            candidate.Facts.All(pair => declaration.Facts.TryGetValue(pair.Key, out IcFactValue? value) && value == pair.Value);
    }

    internal BuiltInFirmwareSourceResult<IcRuleSelection> SelectDynamicDeclaration(CapabilityRouteIdentity identity,
        IcCatalogSelectionDeclaration declaration, ImmutableDictionary<string, IcFactValue> runtimeFacts)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(declaration);
        if (_source.Catalog is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IcRuleSelection>.Refused(refused.Refusal);
        }
        if (_source.ValidateDeclaredAssociation() is { } association)
        {
            return new BuiltInFirmwareSourceResult<IcRuleSelection>.Refused(association);
        }
        IcRuleCatalog catalog = _source.Catalog.Require();
        IcPublishedRoute? row = catalog.PublishedRoutes.FirstOrDefault(route => route.RouteId == identity.RouteId &&
            route.Publication.Axes == new IcCatalogRouteAxes(identity.IcId, identity.WorkflowId, identity.IcCountVariant, identity.MapVariant));
        IcCatalogSelectionDeclaration? canonical = row?.Publication.Selections.FirstOrDefault(candidate =>
            candidate.SourcePath == declaration.SourcePath && candidate.BindingId == declaration.BindingId &&
            candidate.LayoutId == declaration.LayoutId && candidate.PlanId == declaration.PlanId &&
            candidate.V2PlanFingerprint == declaration.V2PlanFingerprint && candidate.Facts.Count == declaration.Facts.Count &&
            candidate.Facts.All(pair => declaration.Facts.TryGetValue(pair.Key, out IcFactValue? value) && value == pair.Value));
        return row is null || canonical is null || runtimeFacts.Count != canonical.Facts.Count
            ? StaleDynamicSelection()
            : IcRuleSelector.SelectPublished(catalog, row, canonical,
                runtimeFacts.Except(canonical.Facts).ToImmutableDictionary()) switch
            {
                IcFileResult<IcRuleSelection>.Success success =>
                    new BuiltInFirmwareSourceResult<IcRuleSelection>.Available(success.Value),
                IcFileResult<IcRuleSelection>.Failure { Error.Subject: "profile.v2.selection.stale" } => StaleDynamicSelection(),
                IcFileResult<IcRuleSelection>.Failure
                {
                    Error.Subject:
                    nameof(IcCatalogIssueCode.SelectionIdentityMismatch) or nameof(IcCatalogIssueCode.WorkflowMismatch)
                } =>
                    _source.Missing<IcRuleSelection>("Dynamic.ExactSelectedLayout"),
                IcFileResult<IcRuleSelection>.Failure failure => DynamicFailure<IcRuleSelection>(failure.Error),
                _ => _source.Missing<IcRuleSelection>("Dynamic.ExactSelectedLayout"),
            };
    }

    internal static BuiltInFirmwareSourceResult<T>.Refused DynamicFailure<T>(IcFileError error)
    {
        return new(new(BuiltInFirmwareSourceRefusalKind.CompilationRejected, error.Subject ?? "Dynamic.Compilation", error));
    }

    internal static BuiltInFirmwareSourceResult<T>.Refused DynamicFailure<T>(string code)
    {
        BuiltInFirmwareSourceResult<T>.Refused refused = DynamicFailure<T>(
            new IcFileError(IcFileErrorCode.InvalidCompilation, new SourceMark(1, 1), code));
        return new(refused.Refusal with { CompilationIssues = [new CompositionIssue(code, "IC compilation refused: " + code)] });
    }
}
