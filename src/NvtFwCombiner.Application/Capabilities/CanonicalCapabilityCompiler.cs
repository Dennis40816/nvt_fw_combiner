using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Capabilities;

/// <summary>
/// Resolves and binds canonical capabilities through the current publication.
/// Profile compilation is delegated to one injected canonical adapter.
/// </summary>
internal sealed partial class CanonicalCapabilityCompilerAdapter :
    IStandardMergeCompilationPort
{
    private const string SelectorFreeIcCountVariant = "selector-free";
    private readonly ICanonicalCapabilityQuery _catalog;
    internal Lazy<ICanonicalDynamicCompilationAdapter> DynamicCompiler { get; }

    internal CanonicalCapabilityCompilerAdapter(
        ICanonicalCapabilityQuery catalog,
        ICanonicalDynamicCompilationAdapter dynamicCompiler)
        : this(catalog, () => dynamicCompiler)
    {
        ArgumentNullException.ThrowIfNull(dynamicCompiler);
    }

    // The factory retains its refusal contract when an early compiler caller forces admission.
    internal CanonicalCapabilityCompilerAdapter(
        ICanonicalCapabilityQuery catalog,
        Func<ICanonicalDynamicCompilationAdapter> createDynamicCompiler)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        DynamicCompiler = new(createDynamicCompiler, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    internal bool TryCompilePublishedStandardMergeCapability(
        string icId,
        long? outputCapacity,
        out CompiledComposition? composition,
        out ResolvedCapability? resolvedCapability,
        out IReadOnlyList<CompositionIssue> issues, byte? outputFillByte = null)
    {
        resolvedCapability = null;
        CapabilityResolutionResult resolution = _catalog.ResolveUniqueRoute(
                icId,
                ExperienceIds.StandardMerge,
                SelectorFreeIcCountVariant,
                outputCapacity);
        if (outputCapacity is null &&
            StringComparer.Ordinal.Equals(
                resolution.Issue?.Code,
                CapabilityCatalogIssueCodes.RouteAmbiguous) &&
            GetCanonicalOutputCapacities(
                icId,
                ExperienceIds.StandardMerge).Length > 1)
        {
            composition = null;
            issues = [];
            return false;
        }

        if (StringComparer.Ordinal.Equals(
                resolution.Issue?.Code,
                CapabilityCatalogIssueCodes.RouteUnavailable))
        {
            long[] capacities = GetCanonicalOutputCapacities(
                icId,
                ExperienceIds.StandardMerge);
            if (outputCapacity is not null && capacities.Length != 0)
            {
                composition = null;
                issues =
                [
                    new CompositionIssue(
                        CompositionPlanningIssueCodes.StandardMergeDpLengthUnsupported,
                        $"Selected DP BIN length 0x{outputCapacity.Value:X} is unsupported; {icId} Standard Merge profile accepts DP input lengths {FormatCapacities(capacities)}."),
                ];
                return true;
            }

            composition = null;
            issues = [];
            return false;
        }

        composition = resolution.Capability?.CompiledComposition;
        resolvedCapability = resolution.Capability;
        if (resolvedCapability is { } published &&
            outputFillByte is not null and not GeneralMergeOutputInitializer.DefaultFillByte)
        {
            DynamicCompiler.Value.Compile(published.Identity, outputCapacity, [], null, null,
                out composition, out MetadataPlanDefinition? metadata, out issues, outputFillByte: outputFillByte);
            resolvedCapability = composition is null ? null : new ResolvedCapability(
                published.Identity, published.CapabilityFingerprint, composition, published.Authoring,
                published.Publication, published.Evidence, metadata!.Resolve(published.ResolutionToken),
                published.ResolutionToken, published.CompilationContract);
            return true;
        }
        issues = resolution.Issue is null
            ? []
            :
            [
                new CompositionIssue(
                    resolution.Issue.Code,
                    resolution.Issue.Message),
            ];
        return true;
    }

    internal bool TryCompilePublishedDynamicCapability(
        string icId,
        string workflowId,
        string icCountVariant,
        long? requestedMapCapacity,
        IReadOnlyCollection<string>? selectedInputSlotIds,
        out CompiledComposition? composition,
        out ResolvedCapability? resolvedCapability,
        out IReadOnlyList<CompositionIssue> issues,
        TopologySelection? requestedTopology = null, byte? outputFillByte = null)
    {
        resolvedCapability = null;
        string normalizedIcId = IcIdentifier.Normalize(icId);
        ResolvedCapabilityRoute[] matches = [.. (_catalog
            .TryGetCurrentSnapshot()?.DynamicRoutes ?? [])
                .Where(route =>
                    StringComparer.Ordinal.Equals(
                        route.Identity.IcId,
                        normalizedIcId) &&
                    StringComparer.Ordinal.Equals(
                        route.Identity.WorkflowId,
                        workflowId) &&
                    StringComparer.Ordinal.Equals(
                        route.Identity.IcCountVariant,
                        icCountVariant))];
        if (matches.Length != 1)
        {
            composition = null;
            issues = [new CompositionIssue(matches.Length == 0
                ? CapabilityCatalogIssueCodes.RouteUnavailable
                : CapabilityCatalogIssueCodes.RouteAmbiguous,
                "Dynamic compilation requires one exact published route.")];
            return false;
        }

        return TryCompilePublishedDynamicCapability(matches[0].Identity,
            requestedMapCapacity, selectedInputSlotIds, out composition,
            out resolvedCapability, out issues, requestedTopology, outputFillByte);
    }

    internal bool TryCompilePublishedDynamicCapability(
        CapabilityRouteIdentity identity,
        long? requestedMapCapacity,
        IReadOnlyCollection<string>? selectedInputSlotIds,
        out CompiledComposition? composition,
        out ResolvedCapability? resolvedCapability,
        out IReadOnlyList<CompositionIssue> issues,
        TopologySelection? requestedTopology = null, byte? outputFillByte = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        resolvedCapability = null;
        CapabilityRouteResolutionResult resolution = _catalog.ResolveDynamicRoute(
                identity.RouteId);
        if (!resolution.Succeeded)
        {
            composition = null;
            issues =
            [
                new CompositionIssue(
                    resolution.Issue!.Code,
                    resolution.Issue.Message),
            ];
            return true;
        }

        CompileAndBindDynamicRoute(
            resolution.Route!,
            requestedMapCapacity,
            selectedInputSlotIds,
            out composition,
            out resolvedCapability,
            out issues,
            requestedTopology, outputFillByte: outputFillByte);
        return true;
    }

    /// <summary>Compiles one published route from an immutable captured source without a length-only fallback.</summary>
    internal bool TryCompilePublishedDynamicCapability(
        CapabilityRouteIdentity identity,
        long requestedMapCapacity,
        IReadOnlyList<FirmwareArtifactPayload> capturedArtifacts,
        IReadOnlyCollection<string>? selectedInputSlotIds,
        out CompiledComposition? composition,
        out ResolvedCapability? resolvedCapability,
        out IReadOnlyList<CompositionIssue> issues,
        TopologySelection? requestedTopology = null, byte? outputFillByte = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(capturedArtifacts);
        CanonicalCapabilityCatalogSnapshot? snapshot = _catalog.TryGetCurrentSnapshot();
        if (snapshot is null || !snapshot.TryGetDynamic(identity.RouteId, out ResolvedCapabilityRoute? route))
        {
            composition = null;
            resolvedCapability = null;
            issues = [new CompositionIssue(
                CapabilityCatalogIssueCodes.RouteUnavailable,
                "Captured compilation requires one exact published dynamic route.")];
            return false;
        }

        CompileAndBindDynamicRoute(route!, requestedMapCapacity, selectedInputSlotIds,
            out composition, out resolvedCapability, out issues, requestedTopology,
            captured: (snapshot, capturedArtifacts), outputFillByte: outputFillByte);
        return true;
    }

    private bool IsCurrentPublishedRoute(
        CanonicalCapabilityCatalogSnapshot snapshot,
        ResolvedCapabilityRoute route)
    {
        CanonicalCapabilityCatalogSnapshot? current = _catalog.TryGetCurrentSnapshot();
        return current?.ResolutionToken == snapshot.ResolutionToken &&
            current.TryGetDynamic(route.Identity.RouteId, out ResolvedCapabilityRoute? published) &&
            ReferenceEquals(published, route);
    }

    private static void StaleCapturedCompilation(
        out CompiledComposition? composition,
        out ResolvedCapability? resolvedCapability,
        out IReadOnlyList<CompositionIssue> issues)
    {
        composition = null;
        resolvedCapability = null;
        issues = [new CompositionIssue(
            AuthoringSessionIssueCodes.StalePublication,
            "The canonical publication changed during captured compilation.")];
    }

    private long[] GetCanonicalOutputCapacities(
        string icId,
        string workflowId)
    {
        string normalizedIcId = IcIdentifier.Normalize(icId);
        IReadOnlyList<ResolvedCapability> capabilities =
            _catalog.TryGetCurrentSnapshot()?.Capabilities ?? [];
        return
        [
            .. capabilities
                .Where(capability =>
                    StringComparer.Ordinal.Equals(
                        capability.Identity.IcId,
                        normalizedIcId) &&
                    StringComparer.Ordinal.Equals(
                        capability.Identity.WorkflowId,
                        workflowId))
                .Select(static capability =>
                    capability.CompiledComposition.Plan.OutputInitialization.Capacity)
                .Distinct()
                .Order(),
        ];
    }

    internal IReadOnlyList<long> GetDynamicMapCapacities(
        string icId,
        string workflowId,
        out IReadOnlyList<CompositionIssue> issues)
    {
        return DynamicCompiler.Value.GetMapCapacities(
            IcIdentifier.Normalize(icId),
            workflowId,
            out issues);
    }

    internal IReadOnlyList<string> GetPublishedDynamicSelectionGroupMemberSlotIds(
        string icId,
        string workflowId,
        string icCountVariant)
    {
        string normalizedIcId = IcIdentifier.Normalize(icId);
        CanonicalCapabilityCatalogSnapshot? snapshot = _catalog.TryGetCurrentSnapshot();
        ResolvedCapabilityRoute[] routes =
            snapshot is null ? [] :
            [
                .. snapshot.DynamicRoutes.Where(candidate =>
                StringComparer.Ordinal.Equals(candidate.Identity.IcId, normalizedIcId) &&
                StringComparer.Ordinal.Equals(candidate.Identity.WorkflowId, workflowId) &&
                StringComparer.Ordinal.Equals(
                    candidate.Identity.IcCountVariant,
                    icCountVariant)),
            ];
        if (routes.Length == 0)
        {
            return [];
        }

        IReadOnlyList<string> memberSlotIds = routes[0].CompilationContract.OfferedSelectionGroupMemberSlotIds;
        return routes.Length == 1
            ? StringComparer.Ordinal.Equals(
                    routes[0].CompilationContract.CompilerSemanticId,
                    CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId)
                ? memberSlotIds
                : []
            : routes.Any(route =>
                !StringComparer.Ordinal.Equals(
                    route.CompilationContract.CompilerSemanticId,
                    CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId) ||
                !route.CompilationContract.OfferedSelectionGroupMemberSlotIds.SequenceEqual(
                    memberSlotIds, StringComparer.Ordinal))
            ? throw new InvalidOperationException(
                $"Published input-slot declarations disagree for '{normalizedIcId}'/" +
                $"'{workflowId}'/'{icCountVariant}' across routes: " +
                string.Join(", ", routes.Select(static route => route.Identity.RouteId)))
            : memberSlotIds;
    }

    /// <summary>
    /// Compiles and binds one read-only classification candidate from an exact
    /// current publication without applying authoring availability.
    /// </summary>
    internal bool TryCompilePublishedClassificationCandidate(
        ResolvedCapabilityRoute publishedRoute,
        IReadOnlyCollection<string> selectedInputSlotIds,
        out ResolvedCapability? capability,
        string? explicitMapId = null,
        long? requestedMapCapacity = null)
    {
        ArgumentNullException.ThrowIfNull(publishedRoute);
        ArgumentNullException.ThrowIfNull(selectedInputSlotIds);
        capability = null;
        CanonicalCapabilityCatalogSnapshot? snapshot = _catalog.TryGetCurrentSnapshot();
        if (snapshot is null ||
            !snapshot.TryGetDynamic(publishedRoute.Identity.RouteId, out ResolvedCapabilityRoute? current) ||
            !ReferenceEquals(current, publishedRoute) ||
            !StringComparer.Ordinal.Equals(
                publishedRoute.CompilationContract.CompilerSemanticId,
                CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId))
        {
            return false;
        }

        try
        {
            if (requestedMapCapacity is { } capacity)
            {
                if (capacity <= 0 ||
                    publishedRoute.CompilationContract.AllowedMapVariantIds.Count != 1 ||
                    !StringComparer.Ordinal.Equals(
                        publishedRoute.CompilationContract.AllowedMapVariantIds[0],
                        publishedRoute.Identity.MapVariant))
                {
                    return false;
                }
            }
            else if (DynamicCompiler.Value.TryGetSourceEnvelopeMapVariant(
                    publishedRoute.Identity.IcId,
                    publishedRoute.Identity.WorkflowId,
                    sourceLength: null,
                    out _,
                    out IReadOnlyList<CompositionIssue> envelopeIssues) ||
                envelopeIssues.Count != 0)
            {
                // Source-envelope routes must arrive with the one selected route set.
                return false;
            }

            CompileAndBindDynamicRoute(
                publishedRoute,
                requestedMapCapacity,
                selectedInputSlotIds,
                out _,
                out ResolvedCapability? bound,
                out IReadOnlyList<CompositionIssue> issues,
                explicitMapId: explicitMapId);
            if (bound is null || issues.Count != 0)
            {
                return false;
            }

            if (requestedMapCapacity is { } exactCapacity &&
                !HasSelectedExactMap(bound.CompiledComposition, publishedRoute, exactCapacity))
            {
                return false;
            }

            if (!IsCurrentPublishedRoute(snapshot, publishedRoute))
            {
                return false;
            }

            capability = bound;
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or
            KeyNotFoundException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void CompileAndBindDynamicRoute(
        ResolvedCapabilityRoute route,
        long? requestedMapCapacity,
        IReadOnlyCollection<string>? selectedInputSlotIds,
        out CompiledComposition? composition,
        out ResolvedCapability? resolvedCapability,
        out IReadOnlyList<CompositionIssue> issues,
        TopologySelection? requestedTopology = null,
        string? explicitMapId = null,
        (CanonicalCapabilityCatalogSnapshot Snapshot, IReadOnlyList<FirmwareArtifactPayload> Artifacts)? captured = null, byte? outputFillByte = null)
    {
        composition = null;
        resolvedCapability = null;
        if (explicitMapId is not null &&
            (DynamicCompiler.Value.GetMapSelectionPrerequisite(route.Identity.IcId, route.Identity.WorkflowId) is null ||
             !route.CompilationContract.AllowedMapVariantIds.Contains(explicitMapId, StringComparer.Ordinal)))
        {
            issues = [new CompositionIssue(CompositionIssueCodes.MapSelectionInvalid,
                "Explicit classification maps require a published map-selection prerequisite and allowed map id.")];
            return;
        }
        CompiledComposition? compiled;
        MetadataPlanDefinition? metadataPlan;
        if (captured is { } input)
        {
            if (!IsCurrentPublishedRoute(input.Snapshot, route))
            {
                StaleCapturedCompilation(out composition, out resolvedCapability, out issues);
                return;
            }
            DynamicCompiler.Value.Compile(route.Identity, requestedMapCapacity, input.Artifacts, selectedInputSlotIds,
                explicitMapId, out compiled, out metadataPlan, out issues, requestedTopology,
                outputFillByte == GeneralMergeOutputInitializer.DefaultFillByte ? null : outputFillByte);
            if (!IsCurrentPublishedRoute(input.Snapshot, route))
            {
                StaleCapturedCompilation(out composition, out resolvedCapability, out issues);
                return;
            }
        }
        else if (explicitMapId is not null ||
            outputFillByte is not null and not GeneralMergeOutputInitializer.DefaultFillByte)
        {
            DynamicCompiler.Value.Compile(route.Identity, requestedMapCapacity, [], selectedInputSlotIds, explicitMapId,
                out compiled, out metadataPlan, out issues, requestedTopology, outputFillByte);
        }
        else
        {
            DynamicCompiler.Value.Compile(
                route.Identity,
                requestedMapCapacity,
                selectedInputSlotIds,
                out compiled,
                out metadataPlan,
                out issues,
                requestedTopology);
        }
        if (compiled is null || issues.Count != 0)
        {
            return;
        }
        if (explicitMapId is not null && !StringComparer.Ordinal.Equals(
                (compiled.V2Details.Provenance.Context as IPhysicalCompilationContext)?.MapId, explicitMapId))
        {
            issues = [new CompositionIssue(CompositionIssueCodes.MapSelectionInvalid,
                "The compiled classification map does not match the requested map id.")];
            return;
        }

        resolvedCapability = route.BindCompilation(
            compiled,
            metadataPlan ?? throw new InvalidOperationException(
                captured is null
                    ? "Canonical dynamic compilation omitted its metadata plan."
                    : "Canonical captured compilation omitted its metadata plan."));
        composition = resolvedCapability.CompiledComposition;
        if (captured is { } publication && !IsCurrentPublishedRoute(publication.Snapshot, route))
        {
            StaleCapturedCompilation(out composition, out resolvedCapability, out issues);
        }
    }

    private static string FormatCapacities(IEnumerable<long> capacities)
    {
        return string.Join(
            " / ",
            capacities.Select(static capacity => $"0x{capacity:X}"));
    }
}
