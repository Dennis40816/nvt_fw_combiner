using System.Collections.ObjectModel;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Bundles;

namespace NvtFwCombiner.Infrastructure.Composition;

/// <summary>Projects production CtrlRAM routes from the reviewed package trust index.</summary>
internal static class CtrlRamV2RouteRegistry
{
    private static readonly ReadOnlyCollection<CtrlRamV2Route> Routes = CreateRoutes();

    private static readonly ReadOnlyDictionary<CtrlRamV2RouteKey, CtrlRamV2Route> ByKey =
        new(Routes.ToDictionary(static route => route.Key));

    internal static IReadOnlyList<CtrlRamV2Route> All => Routes;

    internal static FirmwareNvtEndFlagResolution ResolveBaseNvtEndFlag(string icId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        string ic = IcIdentifier.Normalize(icId);
        return FirmwareNvtEndFlagResolution.Common(All
            .Where(route => StringComparer.Ordinal.Equals(route.Key.IcId, ic))
            .SelectMany(route =>
            {
                BuiltInV2Bundle bundle = BuiltInV2BundleRegistry.All[route.BundleId];
                FirmwareFamilyResolutionDefinition family = bundle.GetFirmwareFamily(route.ProfileId, route.ProfileVersion);
                return bundle.GetMapVariants(route.ProfileId, route.ProfileVersion, ic,
                        ExperienceIds.CtrlRamReplace, out _)
                    .Select(map => family.ResolveNvtEndFlag(map.MapId));
            }));
    }

    internal static bool TryResolve(
        LegacyCombinerPostbuildCommandPlan plan,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CtrlRamV2Route? route)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return TryResolve(plan.Profile, plan.Branch, out route);
    }

    internal static bool TryResolve(
        LegacyCombinerPostbuildProfile profile,
        LegacyCombinerPostbuildBranch branch,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CtrlRamV2Route? route)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return ByKey.TryGetValue(
            new CtrlRamV2RouteKey(profile.IcId, profile.ProcessorId, branch),
            out route);
    }

    private static ReadOnlyCollection<CtrlRamV2Route> CreateRoutes()
    {
        // Routes naming the same Standard registration (by reference) and exact map share that
        // map's compilation while this table is built; each route still projects and validates its
        // own report plan, and the memo is discarded with this initializer.
        var exactMapPlans = new Dictionary<(BuiltInV2Registration Registration, string MapId), MetadataPlanDefinition>();
        MetadataPlanDefinition CreateExactMapMetadataPlan(BuiltInV2Registration standardRegistration, string mapId)
        {
            if (!exactMapPlans.TryGetValue((standardRegistration, mapId), out MetadataPlanDefinition? plan))
            {
                plan = standardRegistration.CreateExactMapMetadataPlan(mapId);
                exactMapPlans.Add((standardRegistration, mapId), plan);
            }

            return plan;
        }

        return Array.AsReadOnly(
        [
            .. BuiltInV2BundleRegistry.TrustIndex.Bundles
                .SelectMany(
                    static bundle => bundle.RuntimeRegistrations,
                    static (bundle, registration) => (Bundle: bundle, Registration: registration))
                .Where(static item => StringComparer.Ordinal.Equals(
                    item.Registration.WorkflowId,
                    ExperienceIds.CtrlRamReplace))
                .Select(item => CreateRoute(item.Bundle, item.Registration, CreateExactMapMetadataPlan))
                .OrderBy(static route => route.Key.IcId, StringComparer.Ordinal)
                .ThenBy(static route => route.Key.PostbuildProcessorId, StringComparer.Ordinal)
                .ThenBy(static route => route.Key.Branch),
        ]);
    }

    private static CtrlRamV2Route CreateRoute(
        ProfileBundlePackageTrustEntry bundle,
        ProfileBundleRuntimeRegistration registration,
        Func<BuiltInV2Registration, string, MetadataPlanDefinition> createExactMapMetadataPlan)
    {
        BuiltInV2Registration? standardRegistration =
            BuiltInV2RegistrationRegistry.StandardMergeByIc.GetValueOrDefault(
                registration.IcId);
        MetadataPlanDefinition reportMetadataPlan = ValidateReportMetadataCounterpart(
            registration, standardRegistration, createExactMapMetadataPlan);
        return new CtrlRamV2Route(
            new CtrlRamV2RouteKey(
                registration.IcId,
                registration.PostbuildProcessorId!,
                ParseBranch(registration.PostbuildBranch!)),
            bundle.BundleDirectory,
            registration.ProfileId,
            registration.ProfileVersion,
            registration.ReportMetadataMapId,
            reportMetadataPlan,
            ValidateMemoryLayoutContext(registration, standardRegistration));
    }

    /// <summary>Admits display-only context from an exact same-IC Standard map, independently of Report purposes.</summary>
    internal static MemoryLayoutContextMap? ValidateMemoryLayoutContext(
        ProfileBundleRuntimeRegistration registration, BuiltInV2Registration? standardRegistration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        if (registration.MemoryLayoutContextMapId is not { } mapId) { return null; }
        if (registration.WorkflowId != ExperienceIds.CtrlRamReplace || standardRegistration is null ||
            standardRegistration.WorkflowId != ExperienceIds.StandardMerge ||
            registration.IcId != standardRegistration.IcId ||
            (registration.ReportMetadataMapId is { } reportMapId && reportMapId != mapId))
        {
            throw new InvalidDataException("CtrlRAM memory context requires a coherent exact same-IC Standard counterpart.");
        }
        IReadOnlyList<FirmwareImageMap> maps = standardRegistration.GetMapVariants(out _, out IReadOnlyList<CompositionIssue> issues);
        FirmwareImageMap map = issues.Count == 0
            ? maps.SingleOrDefault(candidate => candidate.MapId == mapId) ??
                throw new InvalidDataException($"Unknown exact Standard memory context map '{mapId}'.")
            : throw new InvalidDataException("Standard memory context map could not be materialized.");
        return new MemoryLayoutContextMap(registration.IcId, standardRegistration.ProfileId,
            standardRegistration.ProfileVersion, standardRegistration.BundleContentHash, map);
    }

    /// <summary>Fails closed before any CtrlRAM registration becomes a published route.</summary>
    internal static MetadataPlanDefinition ValidateReportMetadataCounterpart(
        ProfileBundleRuntimeRegistration registration,
        BuiltInV2Registration? standardRegistration)
    {
        return ValidateReportMetadataCounterpart(
            registration,
            standardRegistration,
            static (standard, mapId) => standard.CreateExactMapMetadataPlan(mapId));
    }

    private static MetadataPlanDefinition ValidateReportMetadataCounterpart(
        ProfileBundleRuntimeRegistration registration,
        BuiltInV2Registration? standardRegistration,
        Func<BuiltInV2Registration, string, MetadataPlanDefinition> createExactMapMetadataPlan)
    {
        ArgumentNullException.ThrowIfNull(registration);
        if (standardRegistration is null ||
            !StringComparer.Ordinal.Equals(
                registration.IcId,
                standardRegistration.IcId))
        {
            throw new InvalidDataException(
                $"CtrlRAM registration for {registration.IcId} has no exact Standard Merge registration.");
        }

        _ = standardRegistration.HasReportClassificationMetadata ==
            (registration.ReportMetadataMapId is not null)
            ? true
            : throw new InvalidDataException(
                $"CtrlRAM registration for {registration.IcId} has incoherent report metadata map authority.");

        return registration.ReportMetadataMapId is null
            ? MetadataPlanDefinition.Empty
            : CreateReportMetadataPlan(
                standardRegistration,
                registration.ReportMetadataMapId,
                createExactMapMetadataPlan);
    }

    private static MetadataPlanDefinition CreateReportMetadataPlan(
        BuiltInV2Registration standardRegistration,
        string reportMetadataMapId,
        Func<BuiltInV2Registration, string, MetadataPlanDefinition> createExactMapMetadataPlan)
    {
        MetadataPlanDefinition sourcePlan =
            createExactMapMetadataPlan(standardRegistration, reportMetadataMapId);
        MetadataPlanEntry[] entries =
        [
            .. sourcePlan.Entries
                .Where(static entry => entry.Purposes.Contains(
                    MetadataReferencePurpose.ReportClassification))
                .Select(static entry => new MetadataPlanEntry(
                    entry.BindingId,
                    entry.SpaceId,
                    CompositionAddressSpaceIds.ReferenceBase,
                    entry.FamilyDefinition,
                    entry.ResolvedMap,
                    entry.MetadataSetBinding,
                    entry.StructureDefinition,
                    entry.TargetReferences,
                    entry.Purposes,
                    entry.EvidenceRefs)),
        ];
        _ = entries.Length != 0 &&
            entries.All(entry => StringComparer.Ordinal.Equals(
                entry.ResolvedMap.ImageMap.MapId,
                reportMetadataMapId))
            ? true
            : throw new InvalidDataException(
                $"Exact Standard Merge map '{reportMetadataMapId}' has no matching report-classification plan.");

        return new MetadataPlanDefinition(entries, sourcePlan.SourceIdentity);
    }

    private static LegacyCombinerPostbuildBranch ParseBranch(string token)
    {
        return token switch
        {
            "single-chip" => LegacyCombinerPostbuildBranch.SingleChip,
            "two-chip" => LegacyCombinerPostbuildBranch.TwoChip,
            "three-chip" => LegacyCombinerPostbuildBranch.ThreeChip,
            "cascade" => LegacyCombinerPostbuildBranch.Cascade,
            _ => throw new InvalidDataException("Unknown package trust-index postbuild branch."),
        };
    }
}

internal sealed record CtrlRamV2RouteKey(
    string IcId,
    string PostbuildProcessorId,
    LegacyCombinerPostbuildBranch Branch);

internal sealed record CtrlRamV2Route(
    CtrlRamV2RouteKey Key,
    string BundleId,
    string ProfileId,
    string ProfileVersion,
    string? ReportMetadataMapId,
    MetadataPlanDefinition ReportMetadataPlan,
    MemoryLayoutContextMap? MemoryLayoutContext = null);
