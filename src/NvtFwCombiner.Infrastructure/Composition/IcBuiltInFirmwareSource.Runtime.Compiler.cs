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
        BuiltInFirmwareSourceResult<IcCompilationIdentity> projectedIdentity = ReadRuntimeIdentity(identity, declaration);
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
        IcRuleSelection selected = result.Require();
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
        IcRuleCatalog catalog = _source.Catalog.Require();
        IcPublishedRoute? row = _source.FindDynamicPublication(identity);
        if (row is null || !_source.Policy.Routes.Any(route => route.Identity == identity))
        {
            return _source.Missing<bool>($"Routes[{identity.RouteId}].CanonicalPublication").Require();
        }
        if (row.Profiles.Any(static profile => profile.SourceEnvelopeScope is null))
        {
            return _source.Missing<bool>($"Routes[{identity.RouteId}].CompilationContract.SourceEnvelopeScope").Require();
        }
        if (identity.WorkflowId is ExperienceIds.GeneralMerge or ExperienceIds.GeneralReplace or ExperienceIds.CtrlRamReplace ||
            row.Publication.Selections.Length != 1 || row.Profiles.Any(static profile => profile.SourceEnvelopeScope == "profile"))
        {
            return true;
        }
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        IcFileResult<IcRuleSelection> selected = IcRuleSelector.Select(catalog, identity.IcId,
            declaration.BindingId, declaration.Facts);
        return selected is IcFileResult<IcRuleSelection>.Success success
            ? success.Value.Contract is { Groups.IsEmpty: false }
            : _source.Missing<bool>($"Routes[{identity.RouteId}].ExactSelection").Require();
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
        IcFileResult<IcRuleSelection> result = IcRuleSelector.Select(_source.Catalog.Require(),
            identity.IcId, declaration.BindingId, declaration.Facts);
        if (result is IcFileResult<IcRuleSelection>.Failure failure)
        {
            return new BuiltInFirmwareSourceResult<IcRuleSelection>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.SelectionRejected, failure.Error.Subject ?? "IcSelection", failure.Error));
        }
        IcRuleSelection selected = ((IcFileResult<IcRuleSelection>.Success)result).Value;
        bool exact = selected.Ic.SourcePath == declaration.SourcePath && selected.Layout.Id == declaration.LayoutId &&
            selected.Plan.Id == declaration.PlanId && route.Require().Selections.Any(selection =>
                selection.Identity.BindingId == selected.Binding.Id && selection.Identity.LayoutId == selected.Layout.Id &&
                selection.Identity.PlanId == selected.Plan.Id && selection.Identity.NamingId == selected.Naming.Id &&
                selection.SelectionFacts.Count == selected.Facts.Count && selection.SelectionFacts.All(pair =>
                    selected.Facts.TryGetValue(pair.Key, out IcFactValue? value) && pair.Value == value));
        return exact
            ? new BuiltInFirmwareSourceResult<IcRuleSelection>.Available(selected)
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
            ImmutableArray<(string MapId, IcLayout Layout)> layouts = source._source.ReadDynamicLayouts(icId, workflowId);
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
            ImmutableArray<(string MapId, IcLayout Layout)> layouts = source._source.ReadDynamicLayouts(icId, workflowId);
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

        public IReadOnlyList<long> GetSourceEnvelopeExpectedLengths(string icId, string workflowId)
        {
            if (!TryGetSourceEnvelopeMapVariant(icId, workflowId, sourceLength: null,
                    out string? template, out IReadOnlyList<CompositionIssue> issues) || issues.Count != 0)
            {
                return [];
            }
            IReadOnlyList<long>[] declared = [.. source._source.ReadDynamicLayouts(icId, workflowId)
                .Where(item => item.MapId == template)
                .Select(static item => item.Layout.SourceEnvelope?.Binding.ExpectedOuterLengths)
                .OfType<IReadOnlyList<long>>()];
            // Each selection of the route repeats the template layout; differing declarations stay unresolved.
            return declared is [IReadOnlyList<long> first, ..] && declared.All(lengths => lengths.SequenceEqual(first))
                ? first : [];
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
