using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.Infrastructure.Composition;

/// <summary>Definition-level inventory for routes compiled from current bounded authoring state.</summary>
internal static partial class CanonicalDynamicRouteInventory
{
    internal static bool IsDynamic(CapabilityRouteIdentity identity)
    {
        return IsDynamic(identity, FindMapBoundRegistration);
    }

    internal static bool IsDynamic(
        CapabilityRouteIdentity identity,
        Func<CapabilityRouteIdentity, BuiltInV2Registration?> findMapBoundRegistration)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(findMapBoundRegistration);
        return (findMapBoundRegistration(identity) is { } registration &&
                (registration.SelectionGroupMapVariantSetId is not null ||
                 registration.SourceEnvelopeBinding is not null)) ||
               identity.WorkflowId is
                   ExperienceIds.GeneralMerge or
                   ExperienceIds.GeneralReplace or
                   ExperienceIds.CtrlRamReplace;
    }

    internal static CanonicalDynamicRoute Resolve(
        CapabilityRouteIdentity identity)
    {
        return CreateResolver()(identity);
    }

    internal static Func<CapabilityRouteIdentity, CanonicalDynamicRoute> CreateResolver()
    {
        return CreateResolver(() => CtrlRamV2RouteRegistry.All.SelectMany(CreateCtrlRamDefinitions));
    }

    internal static Func<CapabilityRouteIdentity, CanonicalDynamicRoute> CreateResolver(
        Func<IEnumerable<CanonicalCtrlRamDefinition>> loadCtrlRamDefinitions)
    {
        return CreateResolver(loadCtrlRamDefinitions, FindMapBoundRegistration);
    }

    internal static Func<CapabilityRouteIdentity, CanonicalDynamicRoute> CreateResolver(
        Func<IEnumerable<CanonicalCtrlRamDefinition>> loadCtrlRamDefinitions,
        Func<CapabilityRouteIdentity, BuiltInV2Registration?> findMapBoundRegistration)
    {
        ArgumentNullException.ThrowIfNull(loadCtrlRamDefinitions);
        ArgumentNullException.ThrowIfNull(findMapBoundRegistration);
        // A resolver is created per catalog load; never retain failed or old definitions across reloads.
        var definitions = new Lazy<CanonicalCtrlRamDefinition[]>(() => [.. loadCtrlRamDefinitions()]);
        var bankBindings = new Lazy<IReadOnlyDictionary<string, BankReplaceRouteBinding>>(
            () => CreateBankReplaceBindings(definitions.Value));
        return identity => identity.WorkflowId == ExperienceIds.CtrlRamReplace &&
            bankBindings.Value.TryGetValue(identity.RouteId, out BankReplaceRouteBinding? bank)
            ? ResolveBankReplace(bank)
            : Resolve(identity, definitions, findMapBoundRegistration);
    }

    private static CanonicalDynamicRoute Resolve(
        CapabilityRouteIdentity identity,
        Lazy<CanonicalCtrlRamDefinition[]> ctrlRamDefinitions,
        Func<CapabilityRouteIdentity, BuiltInV2Registration?> findMapBoundRegistration)
    {
        ArgumentNullException.ThrowIfNull(identity);
        BuiltInV2Registration? registration = findMapBoundRegistration(identity);
        return registration?.SelectionGroupMapVariantSetId is not null
            ? ResolveSelectionGroup(identity, registration)
            : registration?.SourceEnvelopeBinding is not null
            ? ResolveSourceEnvelope(identity, registration)
            : identity.WorkflowId switch
            {
                ExperienceIds.GeneralMerge => ResolveGeneralMerge(identity),
                ExperienceIds.GeneralReplace => ResolveGeneralReplace(identity),
                ExperienceIds.CtrlRamReplace => ResolveCtrlRam(identity, ctrlRamDefinitions.Value),
                _ => throw new InvalidDataException(
                    $"No dynamic capability definition matches route '{identity.RouteId}'."),
            };
    }

    private static CanonicalDynamicRoute ResolveSourceEnvelope(
        CapabilityRouteIdentity identity,
        BuiltInV2Registration registration)
    {
        IReadOnlyList<FirmwareImageMap> maps = registration.GetMapVariants(
            out IcNumberInputMode? inputMode,
            out IReadOnlyList<CompositionIssue> issues);
        if (issues.Count != 0) { throw InvalidDefinition(identity, issues); }
        FirmwareImageMap map = maps.SingleOrDefault(candidate =>
                StringComparer.Ordinal.Equals(candidate.MapId, identity.MapVariant)) ??
            throw new InvalidDataException(
                $"Source-envelope route '{identity.RouteId}' has no exact trusted map.");
        string? countVariant = HeadlessRouteSelection.TryFormatIcCountVariant(
            map.Applicability.TopologyRequirement, inputMode);
        if (!StringComparer.Ordinal.Equals(countVariant, identity.IcCountVariant))
        {
            throw new InvalidDataException(
                $"Source-envelope route '{identity.RouteId}' has an invalid IC Count axis.");
        }

        _ = registration.GetMapBoundDeclaration(map.MapId);
        return Create(
            identity,
            registration.ProfileId,
            registration.ProfileVersion,
            registration.BundleContentHash,
            [map.MapId],
            CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId,
            registration.InputSelectionGroupMemberSlotIds);
    }

    /// <summary>
    /// Resolves the largest route map as the layout template of a longer CtrlRAM reference,
    /// only when the IC's published Standard Merge profile declares a source envelope.
    /// <paramref name="envelope"/> is that declared envelope even when this length does not use it.
    /// </summary>
    internal static bool TryResolveCtrlRamEnvelopeTemplate(
        CtrlRamV2Route route,
        IReadOnlyList<FirmwareImageMap> maps,
        long referenceLength,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out FirmwareImageMap? template,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out SourceEnvelopeProfileBinding? envelope)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(maps);
        template = null;
        envelope = null;
        if (!BuiltInV2RegistrationRegistry.StandardMergeByIc.TryGetValue(
                route.Key.IcId,
                out BuiltInV2Registration? standard) ||
            standard.SourceEnvelopeBinding is not { } binding)
        {
            return false;
        }

        envelope = binding;
        FirmwareImageMap[] candidates = BuiltInCtrlRamRoute.SelectReferenceTemplates(maps, referenceLength,
            static map => map.CapacityBytes, static _ => true);
        if (candidates is not [FirmwareImageMap candidate] || referenceLength <= candidate.CapacityBytes)
        {
            return false;
        }

        template = candidate;
        return true;
    }

    internal static BuiltInFirmwareSourceResult<CapabilityRouteIdentity> ResolveCtrlRamIdentity(
        CtrlRamV2Route route,
        LegacyCombinerPostbuildCommandPlan plan,
        long referenceLength)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(plan);
        IReadOnlyList<FirmwareImageMap> maps =
            BuiltInV2BundleRegistry.All[route.BundleId].GetMapVariants(
                route.ProfileId,
                route.ProfileVersion,
                route.Key.IcId,
                ExperienceIds.CtrlRamReplace,
                out IReadOnlyList<CompositionIssue> issues);
        if (issues.Count != 0)
        {
            return new BuiltInFirmwareSourceResult<CapabilityRouteIdentity>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.CompilationRejected, "CtrlRam.Definition")
            {
                CompilationIssues = [new CompositionIssue(CapabilityCatalogIssueCodes.SourceInvalid,
                    InvalidDefinition(new CapabilityRouteIdentity(route.Key.IcId, ExperienceIds.CtrlRamReplace,
                        "unresolved", "unresolved"), issues).Message, ExperienceIds.CtrlRamReplace)],
            });
        }
        bool allowsEnvelope = TryResolveCtrlRamEnvelopeTemplate(route, maps, referenceLength, out _,
            out SourceEnvelopeProfileBinding? declaredEnvelope);
        FirmwareImageMap[] candidates = BuiltInCtrlRamRoute.SelectReferenceTemplates(maps, referenceLength,
            static map => map.CapacityBytes, _ => allowsEnvelope);
        return candidates is [FirmwareImageMap map]
            ? new BuiltInFirmwareSourceResult<CapabilityRouteIdentity>.Available(new(
                route.Key.IcId,
                ExperienceIds.CtrlRamReplace,
                FormatCtrlRamCountVariant(
                    plan.Selector,
                    plan.Branch == LegacyCombinerPostbuildBranch.Cascade
                        ? plan.Profile.DiffDlmPolicy
                        : null),
                map.MapId))
            : new BuiltInFirmwareSourceResult<CapabilityRouteIdentity>.Refused(
                BuiltInCtrlRamRoute.CreateReferenceLengthRefusal(plan, referenceLength,
                    maps.Select(static template => template.CapacityBytes),
                    BuiltInCtrlRamRoute.AcceptsLongerReference(maps, static template => template.CapacityBytes,
                        _ => declaredEnvelope is not null)));
    }

    private static CanonicalDynamicRoute ResolveSelectionGroup(
        CapabilityRouteIdentity identity,
        BuiltInV2Registration registration)
    {
        IReadOnlyList<FirmwareImageMap> maps = registration.GetMapVariants(
            out IcNumberInputMode? inputMode,
            out IReadOnlyList<CompositionIssue> issues);
        if (issues.Count != 0) { throw InvalidDefinition(identity, issues); }
        FirmwareImageMap[] selectedMaps = [.. maps.Where(map => StringComparer.Ordinal.Equals(
            HeadlessRouteSelection.TryFormatIcCountVariant(map.Applicability.TopologyRequirement, inputMode),
            identity.IcCountVariant))];
        string[] allowedMapIds = [.. selectedMaps.Select(static map => map.MapId)];
        string[] countVariants =
        [
            .. selectedMaps.Select(map => HeadlessRouteSelection.TryFormatIcCountVariant(
                    map.Applicability.TopologyRequirement,
                    inputMode) ??
                throw new InvalidDataException(
                    $"Selection-group route '{identity.RouteId}' has an unresolved IC Count axis."))
                .Distinct(StringComparer.Ordinal),
        ];
        _ = countVariants.Length == 1 &&
            StringComparer.Ordinal.Equals(
                identity.MapVariant,
                registration.SelectionGroupMapVariantSetId) &&
            StringComparer.Ordinal.Equals(
                identity.IcCountVariant,
                countVariants[0])
            ? true
            : throw new InvalidDataException(
                $"Selection-group route '{identity.RouteId}' does not match its reviewed map-set axes.");

        CapabilityTopologyChoice? topologyChoice = null;
        if (identity.WorkflowId == ExperienceIds.AbMerge)
        {
            TopologyRequirement[] requirements = [.. selectedMaps
                .Select(static map => map.Applicability.TopologyRequirement).Distinct()];
            if (requirements.Length != 1)
            {
                throw new InvalidDataException("AB map subset has inconsistent topology requirements.");
            }
            TopologySelection? selection = HeadlessRouteSelection.CreateTopologySelection(
                requirements[0], selectedMaps[0].MapId);
            topologyChoice = selection is null ? null : AbMergeTopologyChoiceProjection.FromSelection(selection);
        }

        return Create(
            identity,
            registration.ProfileId,
            registration.ProfileVersion,
            registration.BundleContentHash,
            allowedMapIds,
            CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId,
            registration.InputSelectionGroupMemberSlotIds,
            abMergeTopologyChoice: topologyChoice);
    }

    private static BuiltInV2Registration? FindMapBoundRegistration(
        CapabilityRouteIdentity identity)
    {
        if (identity.WorkflowId == ExperienceIds.AbMerge)
        {
            return BuiltInV2RegistrationRegistry.FindAbMergeRegistration(
                identity.IcId, identity.MapVariant);
        }

        IReadOnlyDictionary<string, BuiltInV2Registration>? registrations =
            identity.WorkflowId switch
            {
                ExperienceIds.StandardMerge => BuiltInV2RegistrationRegistry.StandardMergeByIc,
                _ => null,
            };
        return registrations?.GetValueOrDefault(identity.IcId);
    }

    private static CanonicalDynamicRoute ResolveGeneralMerge(
        CapabilityRouteIdentity identity)
    {
        GeneralMergeV2CandidateRegistration registration =
            BuiltInV2RegistrationRegistry.GeneralMergeByIc.GetValueOrDefault(
                identity.IcId) ??
            throw new InvalidDataException(
                $"No General Merge definition matches route '{identity.RouteId}'.");
        _ = StringComparer.Ordinal.Equals(
                identity.IcCountVariant,
                "not-applicable") &&
            StringComparer.Ordinal.Equals(identity.MapVariant, "generic")
            ? true
            : throw new InvalidDataException(
                $"General Merge route '{identity.RouteId}' has invalid logical-output axes.");

        return Create(
            identity,
            registration.ProfileId,
            registration.ProfileVersion,
            registration.Bundle.ContentHash,
            ["generic"],
            CapabilityDefinitionFingerprint.LogicalOutputCompilerSemanticId,
            [$"family:{registration.FamilyId}"]);
    }

    private static CanonicalDynamicRoute ResolveGeneralReplace(
        CapabilityRouteIdentity identity)
    {
        if (!BuiltInV2RegistrationRegistry.GeneralReplaceByIc.TryGetValue(
                identity.IcId,
                out GeneralReplaceV2Registration? registration))
        {
            throw new InvalidDataException(
                $"No General Replace definition matches route '{identity.RouteId}'.");
        }

        IReadOnlyList<FirmwareImageMap> maps =
            registration.GetMapVariants(
                out IcNumberInputMode? inputMode,
                out IReadOnlyList<CompositionIssue> issues);
        FirmwareImageMap map = issues.Count == 0
            ? maps.SingleOrDefault(candidate => StringComparer.Ordinal.Equals(
                    candidate.MapId,
                    identity.MapVariant)) ??
                throw new InvalidDataException(
                    $"No General Replace map matches route '{identity.RouteId}'.")
            : throw InvalidDefinition(identity, issues);
        string? countVariant = HeadlessRouteSelection.TryFormatIcCountVariant(
            map.Applicability.TopologyRequirement,
            inputMode);
        _ = StringComparer.Ordinal.Equals(countVariant, identity.IcCountVariant)
            ? true
            : throw new InvalidDataException(
                $"General Replace route '{identity.RouteId}' has invalid IC Count axes.");
        CapabilityNumberChoice numberChoice = ProjectGeneralReplaceNumberChoice(
            map.Applicability.TopologyRequirement,
            inputMode);

        return Create(
            identity,
            registration.ProfileId,
            registration.ProfileVersion,
            registration.BundleContentHash,
            [map.MapId],
            CapabilityDefinitionFingerprint.RuntimeReferenceReplaceCompilerSemanticId,
            [],
            numberChoice);
    }

    private static CanonicalDynamicRoute ResolveCtrlRam(
        CapabilityRouteIdentity identity,
        IEnumerable<CanonicalCtrlRamDefinition> definitions)
    {
        CanonicalCtrlRamDefinition[] matches =
        [
            .. definitions
                .Where(candidate =>
                    StringComparer.Ordinal.Equals(
                        candidate.Identity.RouteId,
                        identity.RouteId)),
        ];
        CanonicalCtrlRamDefinition match = matches.Length == 1
            ? matches[0]
            : throw new InvalidDataException(
                $"CtrlRAM route '{identity.RouteId}' matched {matches.Length} reviewed definitions.");
        BuiltInV2Bundle bundle = BuiltInV2BundleRegistry.All[match.Route.BundleId];
        var semanticBindings = new List<string>
        {
            $"postbuild-processor:{match.Route.Key.PostbuildProcessorId}",
            $"postbuild-selector:{match.Selector.Token}",
            $"postbuild-plan:{match.PlanFingerprint}",
        };
        if (match.Route.ReportMetadataMapId is { } reportMetadataMapId)
        {
            MetadataPlanSourceIdentity sourceIdentity =
                match.Route.ReportMetadataPlan.SourceIdentity ??
                throw new InvalidDataException(
                    $"CtrlRAM route '{identity.RouteId}' has no report metadata source identity.");
            semanticBindings.Add(
                $"report-metadata-profile:{sourceIdentity.ProfileId}@{sourceIdentity.ProfileVersion}");
            semanticBindings.Add(
                $"report-metadata-bundle:{sourceIdentity.TrustedDefinitionSha256}");
            semanticBindings.AddRange(match.Route.ReportMetadataPlan.ReportProjections.Select(
                static projection => $"report-metadata-slot:{projection.SpaceId}<-{projection.SlotId}"));
            semanticBindings.Add($"report-metadata-map:{reportMetadataMapId}");
        }
        if (match.Route.MemoryLayoutContext is { } context)
        {
            if (context.Map.AddressSpaceId != match.Map.AddressSpaceId)
            {
                throw new InvalidDataException("CtrlRAM memory context has a different physical address space.");
            }
            semanticBindings.AddRange(context.SemanticBindingIds);
        }

        return Create(
            identity,
            match.Route.ProfileId,
            match.Route.ProfileVersion,
            bundle.ContentHash,
            [match.Map.MapId],
            CapabilityDefinitionFingerprint.RuntimeReferenceReplaceCompilerSemanticId,
            semanticBindings,
            memoryLayoutContext: match.Route.MemoryLayoutContext);
    }

    internal static IEnumerable<CanonicalCtrlRamDefinition>
        CreateCtrlRamDefinitions(CtrlRamV2Route route)
    {
        LegacyCombinerPostbuildProfile postbuild =
            BuiltInPostbuildProfileCatalog.GetProfiles(route.Key.IcId)
                .Single(profile => StringComparer.Ordinal.Equals(
                    profile.ProcessorId,
                    route.Key.PostbuildProcessorId));
        LegacyCombinerPostbuildPlanSelector selector =
            postbuild.PlanSelectors.Single(candidate =>
                candidate.Branch == route.Key.Branch);
        LegacyCombinerPostbuildCommandPlan plan =
            postbuild.ResolvePlan(selector);
        IReadOnlyList<FirmwareImageMap> maps =
            BuiltInV2BundleRegistry.All[route.BundleId].GetMapVariants(
                route.ProfileId,
                route.ProfileVersion,
                route.Key.IcId,
                ExperienceIds.CtrlRamReplace,
                out IReadOnlyList<CompositionIssue> issues);
        if (issues.Count != 0)
        {
            throw InvalidDefinition(
                new CapabilityRouteIdentity(
                    route.Key.IcId,
                    ExperienceIds.CtrlRamReplace,
                    FormatCtrlRamCountVariant(selector, postbuild.DiffDlmPolicy),
                    "unresolved"),
                issues);
        }

        string countVariant = FormatCtrlRamCountVariant(
            selector,
            postbuild.DiffDlmPolicy);
        foreach (FirmwareImageMap map in maps)
        {
            yield return new CanonicalCtrlRamDefinition(
                new CapabilityRouteIdentity(
                    route.Key.IcId,
                    ExperienceIds.CtrlRamReplace,
                    countVariant,
                    map.MapId),
                route,
                selector,
                map,
                LegacyCombinerPostbuildPlanCompiler.CalculateIntegrityFingerprint(
                    plan,
                    map.CapacityBytes));
        }
    }

    private static string FormatCtrlRamCountVariant(
        LegacyCombinerPostbuildPlanSelector selector,
        LegacyCombinerDiffDlmPolicy? diffDlmPolicy)
    {
        int minimum = selector.MinimumCount;
        int maximum = selector.MaximumCount;
        if (selector.Branch == LegacyCombinerPostbuildBranch.Cascade &&
            diffDlmPolicy is not null)
        {
            minimum = Math.Max(minimum, diffDlmPolicy.MinimumIcCount);
            maximum = Math.Min(maximum, diffDlmPolicy.MaximumIcCount);
        }

        return minimum == maximum
            ? FormattableString.Invariant($"{minimum}-ic")
            : maximum == int.MaxValue
                ? FormattableString.Invariant($"{minimum}-plus-ic")
                : FormattableString.Invariant($"{minimum}-{maximum}-ic");
    }

    private static CanonicalDynamicRoute Create(
        CapabilityRouteIdentity identity,
        string profileId,
        string profileVersion,
        string trustedDefinitionSha256,
        IReadOnlyList<string> allowedMapIds,
        string compilerSemanticId,
        IReadOnlyList<string> semanticBindingIds,
        CapabilityNumberChoice? numberChoice = null,
        CapabilityTopologyChoice? abMergeTopologyChoice = null,
        MemoryLayoutContextMap? memoryLayoutContext = null)
    {
        string fingerprint = CapabilityDefinitionFingerprint.Compute(
            identity,
            profileId,
            profileVersion,
            trustedDefinitionSha256,
            allowedMapIds,
            compilerSemanticId,
            semanticBindingIds);
        return new CanonicalDynamicRoute(
            fingerprint,
            new CanonicalCapabilityCompilationContract(
                profileId,
                profileVersion,
                trustedDefinitionSha256,
                allowedMapIds,
                compilerSemanticId,
                semanticBindingIds,
                allowsLogicalOutput: StringComparer.Ordinal.Equals(
                    compilerSemanticId,
                    CapabilityDefinitionFingerprint.LogicalOutputCompilerSemanticId)),
            numberChoice,
            abMergeTopologyChoice,
            memoryLayoutContext);
    }

    internal static CapabilityNumberChoice ProjectGeneralReplaceNumberChoice(
        TopologyRequirement requirement,
        IcNumberInputMode? inputMode)
    {
        ArgumentNullException.ThrowIfNull(requirement);
        return requirement.Kind switch
        {
            TopologyRequirementKind.SingleChip =>
                new CapabilityNumberChoice(IcNumberSelectionTokens.SingleChip, "1 IC"),
            TopologyRequirementKind.ExactCount => new CapabilityNumberChoice(
                requirement.ExactChipCount!.Value.ToString(
                    System.Globalization.CultureInfo.InvariantCulture),
                FormattableString.Invariant($"{requirement.ExactChipCount.Value} IC")),
            TopologyRequirementKind.Cascade
                when requirement.MaximumChipCount is { } maximum =>
                new CapabilityNumberChoice(
                    FormattableString.Invariant(
                        $"cascade_{requirement.MinimumChipCount}to{maximum}"),
                    FormattableString.Invariant(
                        $"{requirement.MinimumChipCount}–{maximum} IC")),
            TopologyRequirementKind.Cascade =>
                new CapabilityNumberChoice(IcNumberSelectionTokens.Cascade, "Cascade"),
            TopologyRequirementKind.None when inputMode == IcNumberInputMode.SingleSelector =>
                new CapabilityNumberChoice(IcNumberSelectionTokens.SingleChip, "1 IC"),
            TopologyRequirementKind.None when inputMode == IcNumberInputMode.CascadeSelector =>
                new CapabilityNumberChoice(IcNumberSelectionTokens.Cascade, "Cascade"),
            _ => throw new InvalidDataException(
                "General Replace requires one typed, fixed IC-number choice."),
        };
    }

    private static InvalidDataException InvalidDefinition(
        CapabilityRouteIdentity identity,
        IReadOnlyList<CompositionIssue> issues)
    {
        return new InvalidDataException(
            $"Dynamic definition '{identity.RouteId}' was rejected: " +
            string.Join(", ", issues.Select(static issue => issue.Code)));
    }
}

internal sealed record CanonicalCtrlRamDefinition(
    CapabilityRouteIdentity Identity,
    CtrlRamV2Route Route,
    LegacyCombinerPostbuildPlanSelector Selector,
    FirmwareImageMap Map,
    string PlanFingerprint);
