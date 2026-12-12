// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    internal BuiltInFirmwareSourceResult<IcPhysicalMapCompilationContext> ReadRuntimePhysicalContext(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration,
        TopologySelection? topologySelection = null, SourceEnvelopeExtent? sourceEnvelope = null)
    {
        BuiltInFirmwareSourceResult<IcRuleSelection> selected = ReadRuntimeSelection(identity, declaration);
        if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IcPhysicalMapCompilationContext>.Refused(refused.Refusal);
        }
        BuiltInFirmwareSourceResult<IcCompilationIdentity> projectedIdentity = ProjectRuntimeIdentity(identity, selected.Require());
        return projectedIdentity is BuiltInFirmwareSourceResult<IcCompilationIdentity>.Refused identityRefused
            ? new BuiltInFirmwareSourceResult<IcPhysicalMapCompilationContext>.Refused(identityRefused.Refusal)
            : IcContractProjector.ProjectPhysicalContext(selected.Require(), projectedIdentity.Require(),
            identity.MapVariant, topologySelection, sourceEnvelope) switch
            {
                IcFileResult<IcPhysicalMapCompilationContext>.Success success =>
                    new BuiltInFirmwareSourceResult<IcPhysicalMapCompilationContext>.Available(success.Value),
                IcFileResult<IcPhysicalMapCompilationContext>.Failure failure =>
                    new BuiltInFirmwareSourceResult<IcPhysicalMapCompilationContext>.Refused(new(
                        BuiltInFirmwareSourceRefusalKind.ProjectionRejected,
                        failure.Error.Subject ?? "Context.PhysicalMap", failure.Error)),
                _ => throw new InvalidOperationException("Unknown IC physical context projection."),
            };
    }

    internal BuiltInFirmwareSourceResult<IcCompilationIdentity> ReadRuntimeIdentity(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration)
    {
        BuiltInFirmwareSourceResult<IcRuleSelection> result = ReadRuntimeSelection(identity, declaration);
        if (result is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IcCompilationIdentity>.Refused(refused.Refusal);
        }
        return ProjectRuntimeIdentity(identity, result.Require());
    }

    private BuiltInFirmwareSourceResult<IcCompilationIdentity> ProjectRuntimeIdentity(
        CapabilityRouteIdentity identity, IcRuleSelection selected)
    {
        BuiltInIcTreeCapture capture = _source.Capture.Capture ??
            throw new InvalidOperationException("An admitted catalog must retain its capture.");
        return IcContractProjector.ProjectIdentity(selected, identity.IcId, capture.ReceiptSha256,
            capture.Identity, capture.FileHashes, capture.UnitHashes) switch
        {
            IcFileResult<IcCompilationIdentity>.Success success =>
                new BuiltInFirmwareSourceResult<IcCompilationIdentity>.Available(success.Value),
            IcFileResult<IcCompilationIdentity>.Failure failure =>
                new BuiltInFirmwareSourceResult<IcCompilationIdentity>.Refused(new(
                    BuiltInFirmwareSourceRefusalKind.ProjectionRejected,
                    failure.Error.Subject ?? "Provenance.Ic", failure.Error)),
            _ => throw new InvalidOperationException("Unknown IC identity projection."),
        };
    }

    // Diagnostic compilation consumes the same request and compiler as the IC bytes suite.
    internal BuiltInFirmwareSourceResult<IcCompiledRulePlan> CompileRuntimePlan(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, IcRuleCompileRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        BuiltInFirmwareSourceResult<IcRuleSelection> result = ReadRuntimeSelection(identity, declaration);
        return result is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused
            ? new BuiltInFirmwareSourceResult<IcCompiledRulePlan>.Refused(refused.Refusal)
            : IcRuleCompiler.Compile(_source.Catalog.Require(), result.Require(), request) switch
            {
                IcFileResult<IcCompiledRulePlan>.Success success =>
                    new BuiltInFirmwareSourceResult<IcCompiledRulePlan>.Available(success.Value),
                IcFileResult<IcCompiledRulePlan>.Failure error =>
                    DynamicFailure<IcCompiledRulePlan>(error.Error),
                _ => throw new InvalidOperationException("Unknown IC compile result."),
            };
    }

    internal bool IsRuntimeDynamic(CapabilityRouteIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (_source.Publication.FindDynamicPublication(identity) is not { } published || _source.Publication.FindPolicy(identity) is null)
        {
            return _source.Missing<bool>($"Routes[{identity.RouteId}].CanonicalPublication").Require();
        }
        if (published.Route.Profiles.Any(static profile => profile.SourceEnvelopeScope is null))
        {
            return _source.Missing<bool>($"Routes[{identity.RouteId}].CompilationContract.SourceEnvelopeScope").Require();
        }
        return IsRuntimeDynamic(published.Route, published.Facts);
    }

    internal static bool IsRuntimeDynamic(IcPublishedRoute row, IcCatalogRouteFacts facts)
    {
        return facts.Axes.WorkflowId is ExperienceIds.GeneralMerge or ExperienceIds.GeneralReplace or ExperienceIds.CtrlRamReplace ||
            facts.Selections.Length != 1 || row.Profiles.Any(static profile => profile.SourceEnvelopeScope == "profile") ||
            facts.Selections[0].Selection.Contract is { Groups.IsEmpty: false };
    }

    private BuiltInFirmwareSourceResult<IcRuleSelection> ReadRuntimeSelection(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        BuiltInFirmwareSourceResult<IcCatalogRouteFacts> route = _source.ReadRuntimeSelections(identity);
        if (route is BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IcRuleSelection>.Refused(refused.Refusal);
        }
        return route.Require().Selections.FirstOrDefault(item => IcCatalogProjector.SameSelection(item.Declaration, declaration)) is { } selected
            ? new BuiltInFirmwareSourceResult<IcRuleSelection>.Available(selected.Selection)
            : _source.Missing<IcRuleSelection>($"Routes[{identity.RouteId}].ExactSelection");
    }

    private sealed partial class IcDynamicCompilationAdapter(IcBuiltInFirmwareRouteCompilation source) : ICanonicalDynamicCompilationAdapter
    {
        private IcBuiltInFirmwareRouteCompilation SourceOwner => source;

        public bool TryGetAbAuthoringDefinition(CapabilityRouteIdentity identity,
            out CanonicalAbAuthoringDefinition? definition, out IReadOnlyList<CompositionIssue> issues)
        {
            ArgumentNullException.ThrowIfNull(identity);
            BuiltInFirmwareSourceResult<CanonicalAbAuthoringDefinition> result = source._source.ReadAbAuthoringDefinition(identity);
            issues = result.GetIssues();
            definition = result is BuiltInFirmwareSourceResult<CanonicalAbAuthoringDefinition>.Available available ? available.Value : null;
            return definition is not null;
        }

        public IReadOnlyList<long> GetMapCapacities(string icId, string workflowId,
            out IReadOnlyList<CompositionIssue> issues)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(icId);
            ArgumentException.ThrowIfNullOrWhiteSpace(workflowId);
            if (source._source.Catalog is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
            {
                issues = [new CompositionIssue(CapabilityCatalogIssueCodes.RouteUnavailable, refused.Refusal.Fact)];
                return [];
            }
            ImmutableArray<(string MapId, IcLayout Layout)> layouts = source._source.Publication.ReadDynamicLayouts(icId, workflowId);
            issues = layouts.IsEmpty
                ? [new CompositionIssue(CapabilityCatalogIssueCodes.RouteUnavailable, "Canonical publication is missing.")]
                : [];
            return [.. layouts.Select(static item => item.Layout.Size.Length).OfType<long>().Distinct().Order()];
        }

        public bool TryGetSourceEnvelopeMapVariant(string icId, string workflowId, long? sourceLength,
            out string? mapVariant, out IReadOnlyList<CompositionIssue> issues)
        {
            if (sourceLength is { } length)
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
            }
            mapVariant = null;
            _ = GetMapCapacities(icId, workflowId, out issues);
            if (issues.Count != 0)
            {
                return false;
            }
            ImmutableArray<(string MapId, IcLayout Layout)> layouts = source._source.Publication.ReadDynamicLayouts(icId, workflowId);
            string[] templates = [.. layouts.Select(static item => item.Layout.SourceEnvelope?.Binding.LayoutTemplateMapId)
                .OfType<string>().Distinct(StringComparer.Ordinal)];
            if (templates.Length == 0)
            {
                return false;
            }
            string[] exact = [.. layouts.Where(item => sourceLength is not null && item.Layout.Size.Length == sourceLength)
                .Select(static item => item.MapId).Distinct(StringComparer.Ordinal)];
            if (templates.Length != 1 || exact.Length > 1)
            {
                issues = [new CompositionIssue(CapabilityCatalogIssueCodes.RouteAmbiguous, "Source-envelope declarations do not identify one exact map.")];
                return false;
            }
            string selected = exact is [string exactMap] ? exactMap : templates[0];
            mapVariant = layouts.Any(item => item.MapId == selected) ? selected : null;
            issues = mapVariant is null
                ? [new CompositionIssue(CapabilityCatalogIssueCodes.RouteUnavailable, "The declared source-envelope template is not a route map.")]
                : [];
            return mapVariant is not null;
        }

        public void Compile(CapabilityRouteIdentity identity, long? requestedMapCapacity,
            IReadOnlyCollection<string>? selectedInputSlotIds, out CompiledComposition? composition,
            out MetadataPlanDefinition? metadataPlan, out IReadOnlyList<CompositionIssue> issues,
            TopologySelection? requestedTopology = null)
        {
            Compile(identity, requestedMapCapacity, [], selectedInputSlotIds,
                out composition, out metadataPlan, out issues, requestedTopology);
        }

        public void Compile(CapabilityRouteIdentity identity, long? requestedMapCapacity,
            IReadOnlyList<FirmwareArtifactPayload> capturedArtifacts, IReadOnlyCollection<string>? selectedInputSlotIds,
            out CompiledComposition? composition, out MetadataPlanDefinition? metadataPlan,
            out IReadOnlyList<CompositionIssue> issues, TopologySelection? requestedTopology = null)
        {
            ArgumentNullException.ThrowIfNull(identity);
            ArgumentNullException.ThrowIfNull(capturedArtifacts);
            Compile(identity, requestedMapCapacity, capturedArtifacts, selectedInputSlotIds, explicitMapId: null,
                out composition, out metadataPlan, out issues, requestedTopology);
        }

        public void Compile(CapabilityRouteIdentity identity, long? requestedMapCapacity,
            IReadOnlyList<FirmwareArtifactPayload> capturedArtifacts, IReadOnlyCollection<string>? selectedInputSlotIds,
            string? explicitMapId, out CompiledComposition? composition, out MetadataPlanDefinition? metadataPlan,
            out IReadOnlyList<CompositionIssue> issues, TopologySelection? requestedTopology = null)
        {
            BuiltInFirmwareSourceResult<CanonicalCompiledRoute> result = source.CompileMapBoundPublication(identity,
                requestedMapCapacity, capturedArtifacts, selectedInputSlotIds, explicitMapId, requestedTopology);
            composition = result is BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Available available ? available.Value.Composition : null;
            metadataPlan = result is BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Available product ? product.Value.MetadataPlan : null;
            issues = result.GetIssues();
        }
    }
}
