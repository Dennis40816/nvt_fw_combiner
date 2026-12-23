using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.InputInspection;

/// <summary>
/// Resolves the current published Standard Merge geometries and returns one
/// terminal artifact classification. Missing, stale, or ambiguous authority
/// fails closed.
/// </summary>
public interface IFirmwareArtifactClassificationResolver
{
    /// <summary>Classifies one immutable accepted candidate.</summary>
    CompiledFirmwareArtifactClassification? Resolve(
        string icId,
        ResolvedCapability? exactCapability,
        ReadOnlySpan<byte> candidate);

    /// <summary>Reads one consensus canonical Event Buffer display byte for a captured TP image.</summary>
    byte? ReadCommonEventBufferFormatForTp(
        string icId,
        ResolutionToken capturedPublication,
        ReadOnlyMemory<byte> acceptedTpBytes,
        long expectedStructureStart);

    /// <summary>Checks whether a previously captured observation still belongs to the current publication.</summary>
    bool IsCurrent(ResolutionToken resolutionToken);
}

/// <summary>Application-owned route selection and artifact classification policy.</summary>
internal sealed partial class FirmwareArtifactClassificationResolver(
    ICanonicalCapabilityQuery catalog,
    CanonicalCapabilityCompilerAdapter compiler) : IFirmwareArtifactClassificationResolver
{
    private readonly ICanonicalCapabilityQuery _catalog =
        catalog ?? throw new ArgumentNullException(nameof(catalog));
    private readonly CanonicalCapabilityCompilerAdapter _compiler =
        compiler ?? throw new ArgumentNullException(nameof(compiler));
    private sealed record StandardCandidate(CompiledComposition Composition, ResolvedCapability? Capability);

    /// <summary>One classification with the Standard capabilities that back it.</summary>
    internal sealed record StandardClassificationResult(
        CompiledFirmwareArtifactClassification? Classification,
        ResolvedCapability? ExactCapability,
        IReadOnlyList<ResolvedCapability>? ConsensusCapabilities)
    {
        // Nothing is established: the catalog or the capability is not current, no trusted map set resolves, or the
        // declared maps give neither one answer at this length nor one agreed TP answer.
        internal static StandardClassificationResult None { get; } = new(null, null, null);
    }

    /// <inheritdoc />
    public CompiledFirmwareArtifactClassification? Resolve(
        string icId,
        ResolvedCapability? exactCapability,
        ReadOnlySpan<byte> candidate)
    {
        return ResolveWithExactStandardCapability(icId, exactCapability, candidate).Classification;
    }

    internal StandardClassificationResult ResolveWithExactStandardCapability(
        string icId,
        ResolvedCapability? exactCapability,
        ReadOnlySpan<byte> candidate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        string normalizedIcId = IcIdentifier.Normalize(icId);
        CanonicalCapabilityCatalogSnapshot? snapshot = _catalog.TryGetCurrentSnapshot();
        if (snapshot is null ||
            (exactCapability is not null &&
             !IsCurrentCapability(snapshot, normalizedIcId, exactCapability)))
        {
            return StandardClassificationResult.None;
        }

        if (exactCapability is not null && StringComparer.Ordinal.Equals(
            exactCapability.Identity.WorkflowId,
            ExperienceIds.StandardMerge))
        {
            CompiledFirmwareArtifactClassification classification =
                CompiledFirmwareArtifactClassifier.Classify(
                    exactCapability.CompiledComposition,
                    candidate);
            StandardClassificationResult result = new(classification, exactCapability, null);
            // CLASSIFY-EXACT-FALLTHROUGH-1112-01: an Unknown direct result consults only the envelope prefix rule.
            if (classification.Kind == CompiledFirmwareArtifactKind.Unknown &&
                ResolveCurrentCompositions(snapshot, normalizedIcId) is { Length: > 0 } envelopeCompositions &&
                TryClassifyStandardEnvelopePrefix(
                    snapshot,
                    normalizedIcId,
                    envelopeCompositions,
                    candidate,
                    out CompiledFirmwareArtifactClassification? exactPrefix,
                    out StandardCandidate? exactPrefixCandidate))
            {
                result = new(exactPrefix, exactPrefixCandidate?.Capability, null);
            }

            return IsCurrentSnapshot(snapshot) ? result : StandardClassificationResult.None;
        }

        StandardCandidate[]? compositions = ResolveCurrentCompositions(
            snapshot,
            normalizedIcId);
        if (compositions is null || compositions.Length == 0)
        {
            return StandardClassificationResult.None;
        }

        long capacity = exactCapability?
            .CompiledComposition.Plan.OutputInitialization.Capacity ?? candidate.Length;
        if (TryClassifyExactCapacity(
                compositions,
                capacity,
                candidate,
                out CompiledFirmwareArtifactClassification? exact,
                out StandardCandidate? exactCandidate,
                out IReadOnlyList<ResolvedCapability>? exactConsensus))
        {
            return IsCurrentSnapshot(snapshot)
                ? new(exact, exactCandidate?.Capability, exactConsensus)
                : StandardClassificationResult.None;
        }

        if (TryClassifyStandardEnvelopePrefix(
                snapshot,
                normalizedIcId,
                compositions,
                candidate,
                out CompiledFirmwareArtifactClassification? prefix,
                out StandardCandidate? prefixCandidate))
        {
            return IsCurrentSnapshot(snapshot)
                ? new(prefix, prefixCandidate?.Capability, null)
                : StandardClassificationResult.None;
        }

        var classifications = new CompiledFirmwareArtifactClassification[compositions.Length];
        for (int index = 0; index < compositions.Length; index++)
        {
            classifications[index] = CompiledFirmwareArtifactClassifier.Classify(
                compositions[index].Composition,
                candidate);
        }
        CompiledFirmwareArtifactKind kind = classifications[0].Kind;
        CompiledFirmwareArtifactClassification? consensus =
            kind != CompiledFirmwareArtifactKind.TpFirmware ||
            classifications.Any(classification => classification.Kind != kind)
                ? null
                : CreateConsensus(classifications, kind);
        if (!IsCurrentSnapshot(snapshot))
        {
            return StandardClassificationResult.None;
        }

        IReadOnlyList<ResolvedCapability>? consensusCapabilities = consensus is not null &&
            compositions.All(static composition => composition.Capability is not null)
                ? Array.AsReadOnly(compositions.Select(static composition => composition.Capability!).ToArray())
                : null;
        return new(consensus, null, consensusCapabilities);
    }

    // CTRLRAM-OSD-ENVELOPE-CLASSIFY-1112-01: when the IC declares a Standard source envelope and no published Standard
    // length equals the candidate, the candidate is Standard Flash only when its prefix at the largest shorter published
    // Standard length classifies as Standard Flash; the envelope tail is never inspected.
    private bool TryClassifyStandardEnvelopePrefix(
        CanonicalCapabilityCatalogSnapshot snapshot,
        string icId,
        StandardCandidate[] compositions,
        ReadOnlySpan<byte> candidate,
        out CompiledFirmwareArtifactClassification? classification,
        out StandardCandidate? prefixCandidate)
    {
        classification = null;
        prefixCandidate = null;
        long candidateLength = candidate.Length;
        if (compositions.Any(composition =>
                composition.Composition.Plan.OutputInitialization.Capacity == candidateLength) ||
            !_compiler.TryGetPublishedStandardSourceEnvelopeClassificationRoutes(
                snapshot,
                icId,
                out IReadOnlyList<(ResolvedCapabilityRoute Route, long Capacity)> exactRoutes))
        {
            return false;
        }

        long[] shorter = [.. exactRoutes.Select(static route => route.Capacity).Where(capacity => capacity < candidateLength)];
        if (shorter.Length == 0)
        {
            return false;
        }

        int prefixLength = checked((int)shorter.Max());
        if (!TryClassifyExactCapacity(
                compositions,
                prefixLength,
                candidate[..prefixLength],
                out CompiledFirmwareArtifactClassification? prefix,
                out StandardCandidate? exact,
                out _) ||
            prefix?.Kind != CompiledFirmwareArtifactKind.FlashCode)
        {
            return false;
        }

        // The prefix decides the kind; the capacity signal stays truthful about the complete candidate.
        classification = new CompiledFirmwareArtifactClassification(
            prefix.Kind,
            prefix.Signals.Select(signal => signal.Kind == CompiledFirmwareArtifactSignalKind.DeclaredContainerCapacity
                ? signal with
                {
                    Status = CompiledFirmwareArtifactSignalStatus.NotSatisfied,
                    RequiredEndExclusive = prefixLength,
                    FailedRange = ByteRange.FromStartEndExclusive(prefixLength, candidateLength),
                }
                : signal));
        prefixCandidate = exact;
        return true;
    }

    private StandardCandidate[]? ResolveCurrentCompositions(
        CanonicalCapabilityCatalogSnapshot snapshot,
        string icId)
    {
        try
        {
            return ResolveCurrentCompositionsCore(snapshot, icId);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            // An unavailable trusted bundle cannot establish agreement across all declared maps.
            return null;
        }
    }

    private StandardCandidate[]? ResolveCurrentCompositionsCore(
        CanonicalCapabilityCatalogSnapshot snapshot,
        string icId)
    {
        var compositions = new List<StandardCandidate>();
        foreach (ResolvedCapability capability in snapshot.Capabilities.Where(capability =>
                     StringComparer.Ordinal.Equals(capability.Identity.IcId, icId) &&
                     StringComparer.Ordinal.Equals(
                         capability.Identity.WorkflowId,
                         ExperienceIds.StandardMerge)))
        {
            AddUnique(compositions, new StandardCandidate(capability.CompiledComposition, capability));
        }

        ResolvedCapabilityRoute[] dynamicRoutes =
        [
            .. snapshot.DynamicRoutes.Where(route =>
                StringComparer.Ordinal.Equals(route.Identity.IcId, icId) &&
                StringComparer.Ordinal.Equals(
                    route.Identity.WorkflowId,
                    ExperienceIds.StandardMerge)),
        ];
        if (!_compiler.TryGetPublishedStandardSourceEnvelopeClassificationRoutes(
                snapshot, icId,
                out IReadOnlyList<(ResolvedCapabilityRoute Route, long Capacity)> exactRoutes))
        {
            return null;
        }
        foreach (ResolvedCapabilityRoute route in dynamicRoutes)
        {
            long? selectedCapacity = null;
            if (exactRoutes.Count != 0)
            {
                (ResolvedCapabilityRoute Route, long Capacity)[] matches =
                    [.. exactRoutes.Where(item => ReferenceEquals(item.Route, route))];
                if (matches.Length != 1)
                {
                    return null;
                }
                selectedCapacity = matches[0].Capacity;
            }
            IReadOnlyList<string> memberSlotIds =
                route.CompilationContract.OfferedSelectionGroupMemberSlotIds;
            string[][] selections = memberSlotIds.Count == 0
                ? [[]]
                : [[], [.. memberSlotIds]];
            string?[] explicitMapIds = _compiler.GetStandardMapSelectionPrerequisite(icId) is not null
                ? [.. route.CompilationContract.AllowedMapVariantIds]
                : [null];
            var dynamicCompositions = new List<StandardCandidate>(selections.Length);
            foreach (string? explicitMapId in explicitMapIds)
            {
                foreach (string[] selection in selections)
                {
                    bool compiled = _compiler.TryCompilePublishedClassificationCandidate(
                        route, selection, out ResolvedCapability? exactCapability, explicitMapId, selectedCapacity);
                    if (!compiled ||
                        exactCapability is null ||
                        !IsCurrentCapability(snapshot, icId, exactCapability))
                    {
                        return null;
                    }

                    AddUnique(dynamicCompositions, new StandardCandidate(
                        exactCapability.CompiledComposition, exactCapability));
                }
            }

            string[] compiledMapIds =
            [
                .. dynamicCompositions
                    .Select(static candidate =>
                        candidate.Composition.V2Details.Provenance.PhysicalContext.MapId)
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal),
            ];
            if (!compiledMapIds.SequenceEqual(
                    route.CompilationContract.AllowedMapVariantIds,
                    StringComparer.Ordinal))
            {
                return null;
            }

            foreach (StandardCandidate composition in dynamicCompositions)
            {
                AddUnique(compositions, composition);
            }
        }

        return [.. compositions];
    }

    private bool IsCurrentSnapshot(CanonicalCapabilityCatalogSnapshot snapshot)
    {
        return _catalog.TryGetCurrentSnapshot()?.ResolutionToken == snapshot.ResolutionToken;
    }

    private static bool IsCurrentCapability(
        CanonicalCapabilityCatalogSnapshot snapshot,
        string icId,
        ResolvedCapability capability)
    {
        string routeId = capability.Identity.RouteId;
        return capability.ResolutionToken == snapshot.ResolutionToken &&
            StringComparer.Ordinal.Equals(capability.Identity.IcId, icId) &&
            (snapshot.TryGet(routeId, out ResolvedCapability? current)
                ? ReferenceEquals(current, capability)
                : snapshot.TryGetDynamic(routeId, out ResolvedCapabilityRoute? route) &&
                    route!.CapabilityFingerprint == capability.CapabilityFingerprint);
    }

    private static bool TryClassifyExactCapacity(
        StandardCandidate[] compositions,
        long capacity,
        ReadOnlySpan<byte> candidate,
        out CompiledFirmwareArtifactClassification? classification,
        out StandardCandidate? exactCandidate,
        out IReadOnlyList<ResolvedCapability>? consensusCapabilities)
    {
        StandardCandidate[] exact =
        [
            .. compositions.Where(composition =>
                composition.Composition.Plan.OutputInitialization.Capacity == capacity),
        ];
        exactCandidate = exact.Length == 1 ? exact[0] : null;
        classification = exact.Length == 1
            ? CompiledFirmwareArtifactClassifier.Classify(exact[0].Composition, candidate)
            : null;
        consensusCapabilities = null;
        if (exact.Length > 1)
        {
            var classifications = new CompiledFirmwareArtifactClassification[exact.Length];
            for (int index = 0; index < exact.Length; index++)
            {
                classifications[index] = CompiledFirmwareArtifactClassifier.Classify(exact[index].Composition, candidate);
            }
            CompiledFirmwareArtifactKind kind = classifications[0].Kind;
            classification = classifications.All(item => item.Kind == kind)
                ? CreateConsensus(classifications, kind) : null;
            consensusCapabilities = classification is not null && exact.All(static item => item.Capability is not null)
                ? Array.AsReadOnly(exact.Select(static item => item.Capability!).ToArray()) : null;
        }
        return exact.Length != 0;
    }

    private static CompiledFirmwareArtifactClassification CreateConsensus(
        CompiledFirmwareArtifactClassification[] classifications,
        CompiledFirmwareArtifactKind kind)
    {
        var signals = new List<CompiledFirmwareArtifactSignal>();
        foreach (CompiledFirmwareArtifactSignalKind signalKind in
                 Enum.GetValues<CompiledFirmwareArtifactSignalKind>())
        {
            CompiledFirmwareArtifactSignal first = classifications[0].Signals
                .Single(signal => signal.Kind == signalKind);
            signals.Add(classifications.All(classification => classification.Signals
                    .Single(signal => signal.Kind == signalKind) == first)
                ? first
                : new CompiledFirmwareArtifactSignal(
                    signalKind,
                    CompiledFirmwareArtifactSignalStatus.NotDeclared,
                    AddressSpaceId: null,
                    RequiredEndExclusive: 0,
                    FailedRange: null));
        }

        return new CompiledFirmwareArtifactClassification(kind, signals);
    }

    private static void AddUnique(
        List<StandardCandidate> compositions,
        StandardCandidate candidate)
    {
        int existingIndex = compositions.FindIndex(existing => StringComparer.Ordinal.Equals(
            existing.Composition.CompilationFingerprint,
            candidate.Composition.CompilationFingerprint));
        if (existingIndex < 0)
        {
            compositions.Add(candidate);
            return;
        }

        // Classification may deduplicate equivalent compositions, but their
        // metadata ownership is ambiguous until an exact plan is selected.
        compositions[existingIndex] = compositions[existingIndex] with { Capability = null };
    }
}
