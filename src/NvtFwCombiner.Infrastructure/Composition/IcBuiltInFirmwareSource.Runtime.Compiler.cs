// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    internal bool IsRuntimeDynamic(CapabilityRouteIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        return _source.Publication.FindDynamicPublication(identity) is not { } published || _source.Publication.FindPolicy(identity) is null
            ? _source.Missing<bool>($"Routes[{identity.RouteId}].CanonicalPublication").Require()
            : published.Route.Profiles.Any(static profile => profile.SourceEnvelopeScope is null)
            ? _source.Missing<bool>($"Routes[{identity.RouteId}].CompilationContract.SourceEnvelopeScope").Require()
            : IsRuntimeDynamic(published.Route, published.Facts);
    }

    internal static bool IsRuntimeDynamic(IcPublishedRoute row, IcCatalogRouteFacts facts)
    {
        return facts.Axes.WorkflowId is ExperienceIds.GeneralMerge or ExperienceIds.CtrlRamReplace ||
            facts.Selections.Length != 1 || row.Profiles.Any(static profile => profile.SourceEnvelopeScope == "profile") ||
            facts.Selections[0].Selection.Contract is { Groups.IsEmpty: false };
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
            return [.. GetLayouts(icId, workflowId, out issues)
                .Select(static item => item.Layout.Size.Length).OfType<long>().Distinct().Order()];
        }

        private ImmutableArray<(string MapId, IcLayout Layout)> GetLayouts(string icId, string workflowId,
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
            return layouts;
        }

        public bool TryGetSourceEnvelopeMapVariant(string icId, string workflowId, long? sourceLength,
            out string? mapVariant, out IReadOnlyList<CompositionIssue> issues)
        {
            if (sourceLength is { } length)
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
            }
            mapVariant = null;
            ImmutableArray<(string MapId, IcLayout Layout)> layouts = GetLayouts(icId, workflowId, out issues);
            if (issues.Count != 0)
            {
                return false;
            }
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
            out IReadOnlyList<CompositionIssue> issues, TopologySelection? requestedTopology = null, byte? outputFillByte = null)
        {
            BuiltInFirmwareSourceResult<CanonicalCompiledRoute> result = source.CompileMapBoundPublication(identity,
                requestedMapCapacity, capturedArtifacts, selectedInputSlotIds, explicitMapId, requestedTopology, outputFillByte: outputFillByte);
            composition = result is BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Available available ? available.Value.Composition : null;
            metadataPlan = result is BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Available product ? product.Value.MetadataPlan : null;
            issues = result.GetIssues();
        }
    }
}
