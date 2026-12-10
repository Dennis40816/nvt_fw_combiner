// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal sealed record IcCatalogProductInput(
    string SlotId, string Role, CompiledInputArtifactClass ArtifactClass, bool Required,
    CompiledInputSlotCardinality Cardinality, ImmutableArray<string> Extensions,
    IcCatalogProductInputLength Length, CompiledInputNormalization Normalization,
    string? NotApplicableReason);

internal sealed record IcCatalogProductInputLength(
    InputLengthRequirementDefinition Definition, string Kind, ImmutableArray<long> ExpectedOuterLengths,
    string? UnexpectedOuterLengthIssueCode, long? RequiredEndExclusive, string? ShortInputIssueCode, long? MaximumBytes);

internal sealed record IcCatalogProductProfile(
    string ProfileId, string ProfileVersion, CompiledProfilePromotion Promotion,
    ImmutableArray<IcCatalogProductInput> Inputs, CompiledOutputNamingRequirement Naming,
    IcNumberInputMode? IcNumberInputMode, ImmutableArray<string> EvidenceRefs);

internal sealed record IcCatalogReportIdentity(
    ProfileBundleIdentity Bundle, ProfileBundleEntryIdentity Entry,
    string ProfileId, string ProfileVersion, string FamilyId, string FamilyVersion,
    string FamilyContentHash);

internal sealed record IcCatalogProductRoute(
    CapabilityRouteIdentity Identity, CanonicalSupportMatrixRow Support,
    CanonicalCapabilityCompilationContract CompilationContract,
    CapabilityNumberChoice? NumberChoice, CapabilityTopologyChoice? AbTopologyChoice,
    MemoryLayoutContextMap? MemoryLayoutContext,
    ImmutableArray<IcCatalogProductProfile> Profiles,
    ImmutableArray<IcCatalogReportIdentity> ReportIdentities,
    ImmutableArray<MetadataPlanDefinition> ReportMetadata,
    BankReferenceReplaceDefinition? BankDefinition);

internal sealed record IcCatalogProductFamily(
    string FamilyId, string Version, string ContentHash,
    ImmutableArray<FirmwareImageMap> Maps,
    ImmutableArray<FirmwareFamilyRelationship> Relationships,
    ImmutableArray<FirmwareMapFactBinding<FirmwareCapabilityFact>> CapabilityBindings,
    FirmwareAbFormatPolicy? AbFormatPolicy);

internal sealed record IcCatalogProductIc(
    string IcId, ImmutableArray<string> Workflows, CapabilityFamilySummary Family,
    ImmutableArray<CapabilityProfileSummary> ProfileSummaries,
    ImmutableArray<CapabilityNumberChoice> NumberChoices,
    ImmutableArray<CapabilityNumberChoice> CtrlRamNumberChoices,
    ImmutableArray<CapabilityNumberChoice> GeneralReplaceNumberChoices,
    ImmutableArray<CapabilityTopologyChoice> AbTopologyChoices,
    IcCatalogGeneralInitialValue GeneralInitialValue, bool IsDpPerspectiveIc);

internal sealed record IcCatalogGeneralInitialValue(GeneralMergeOutputInitializer? Initializer, string? Rejection);

internal sealed record IcCatalogProductDefaults(
    string? PreferredIc, string? FallbackIc, AbCtrlRamDraftState BankOptions,
    byte GeneralFillByte);

internal sealed record IcCatalogProductBaseline(
    string CatalogId, string CatalogVersion, string SourceSha256,
    ImmutableArray<IcCatalogProductRoute> Routes, ImmutableArray<IcCatalogProductIc> Ics,
    ImmutableArray<IcCatalogProductFamily> Families, IcCatalogProductDefaults Defaults);

/// <summary>Captures the complete legacy product values without a textual Golden or a new product caller.</summary>
public sealed class IcCatalogBaselineFixture
{
    /// <summary>Loads the existing canonical owner once for the comparison tests.</summary>
    public IcCatalogBaselineFixture()
    {
        CanonicalCapabilityPolicySnapshot policy = BuiltInCanonicalCapabilityPolicy.Load();
        V2BuiltInFirmwareSource source = new();
        CanonicalCapabilityPolicySnapshot baselinePolicy = IcRuleRouteComparisonTests.RebindV2Policy(CanonicalCapabilityCatalogMigrationTests.LoadV2Policy(), source);
        CanonicalCapabilityCatalog catalog = new(CompositionHostServices.CreateCanonicalCapabilityCatalogSource(
            source, loadPolicy: () => baselinePolicy));
        CapabilityCatalogReloadResult reload = catalog.Reload(TestContext.Current.CancellationToken);
        Assert.True(reload.Succeeded, string.Join("; ", reload.Issues.Select(static issue =>
            $"{issue.Code}: {issue.Message} (Subject: {issue.Subject})")));
        CanonicalCapabilityCatalogSnapshot snapshot = catalog.GetCurrentSnapshot();
        Assert.Equal(CanonicalCapabilityCatalogMigrationTests.V2PublicationSha256,
            CanonicalCatalogSnapshotDigest.Create(snapshot).Sha256);
        CanonicalSupportMatrixSnapshot matrix = Assert.IsType<CanonicalSupportMatrixSnapshot>(
            catalog.Query().Matrix);
        CanonicalCapabilityCompilerAdapter compiler = new(catalog, new BuiltInV2DynamicCompilationAdapter());
        CanonicalCapabilityExperience experience = new(catalog, catalog);
        BuiltInGeneralAuthoringPlanner general = new(new V2BuiltInFirmwareSource(), catalog, compiler, experience);
        TrustedProfileBundleCatalog[] bundles = [.. BuiltInV2BundleRegistry.All.Values
            .Select(static bundle => bundle.GetLoadedEvidence().Catalog)];
        TrustedCompositionProfileCatalogEntry[] profiles = [.. bundles.SelectMany(static bundle => bundle.Profiles)];
        IReadOnlyDictionary<string, BankReplaceRouteBinding> banks = CanonicalDynamicRouteInventory.CreateBankReplaceBindings(
            [.. CtrlRamV2RouteRegistry.All.SelectMany(CanonicalDynamicRouteInventory.CreateCtrlRamDefinitions)]);
        Dictionary<string, CanonicalCapabilityCompilationContract> contracts = snapshot.Capabilities.ToDictionary(
            static route => route.Identity.RouteId, static route => route.CompilationContract, StringComparer.Ordinal);
        foreach (ResolvedCapabilityRoute route in snapshot.DynamicRoutes)
        {
            contracts.Add(route.Identity.RouteId, route.CompilationContract);
        }

        Baseline = new IcCatalogProductBaseline(snapshot.CatalogId, snapshot.CatalogVersion, snapshot.SourceSha256,
            [.. matrix.Rows.Select(row => CaptureRoute(row, contracts[row.Identity.RouteId], profiles, bundles, banks, snapshot))],
            [.. snapshot.SelectorPublication.IcIds.Select(icId => CaptureIc(icId, snapshot, experience, general))],
            [.. bundles.SelectMany(static bundle => bundle.Families).Select(static entry => entry.Family)
                .DistinctBy(static family => (family.FamilyId, family.FamilyVersion, family.FamilyContentHash))
                .OrderBy(static family => family.FamilyId, StringComparer.Ordinal)
                .ThenBy(static family => family.FamilyVersion, StringComparer.Ordinal)
                .Select(static family => new IcCatalogProductFamily(family.FamilyId, family.FamilyVersion,
                    family.FamilyContentHash, [.. family.ImageMaps], [.. family.FamilyRelationships], [.. family.CapabilityBindings], family.AbFormatPolicy))],
            new IcCatalogProductDefaults(snapshot.SelectorPublication.DefaultIcId, CaptureFallback(snapshot),
                new AbCtrlRamDraftState(), GeneralMergeOutputInitializer.DefaultFillByte));
        Catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        Publications = [.. IcRuleRouteComparisonFixture.LoadRoutes().Select(route =>
        {
            CapabilityRouteIdentity identity = policy.Routes.First(row => row.Identity.RouteId == route.RouteId).Identity;
            return new IcCatalogRoutePublication(new IcCatalogRouteAxes(identity.IcId, identity.WorkflowId,
                identity.IcCountVariant, identity.MapVariant),
                [.. route.Selections.Select(static selection => new IcCatalogSelectionDeclaration(
                    selection.File, selection.Binding, selection.Layout, selection.Plan, selection.Facts))]);
        })];
        Policy = policy;
    }

    internal IcCatalogProductBaseline Baseline { get; }
    internal IcRuleCatalog Catalog { get; }
    internal ImmutableArray<IcCatalogRoutePublication> Publications { get; }
    internal CanonicalCapabilityPolicySnapshot Policy { get; }

    private static IcCatalogProductRoute CaptureRoute(
        CanonicalSupportMatrixRow row, CanonicalCapabilityCompilationContract contract,
        TrustedCompositionProfileCatalogEntry[] profiles, TrustedProfileBundleCatalog[] bundles,
        IReadOnlyDictionary<string, BankReplaceRouteBinding> banks, CanonicalCapabilityCatalogSnapshot snapshot)
    {
        BankReplaceRouteBinding? bank = banks.GetValueOrDefault(row.Identity.RouteId);
        string[] profileIds = bank is null ? [contract.ProfileId] : [bank.Layout.ProfileId, bank.Local.Route.ProfileId];
        TrustedCompositionProfileCatalogEntry[] sources = [.. profiles.Where(entry => profileIds.Contains(entry.Profile.ProfileId, StringComparer.Ordinal))
            .OrderBy(static entry => entry.Profile.ProfileId, StringComparer.Ordinal)];
        Assert.NotEmpty(sources);
        MetadataPlanDefinition[] reportPlans = [.. snapshot.Capabilities.Where(route => route.Identity == row.Identity)
            .Select(static route => route.MetadataPlan.Definition)];
        if (row.Identity.WorkflowId == ExperienceIds.CtrlRamReplace)
        {
            reportPlans = bank is not null ? [bank.Local.Route.ReportMetadataPlan] : [.. CtrlRamV2RouteRegistry.All
                .Where(route => route.Key.IcId == row.Identity.IcId && route.ProfileId == contract.ProfileId)
                .Select(static route => route.ReportMetadataPlan)];
        }

        ResolvedCapabilityRoute? dynamicRoute = snapshot.DynamicRoutes.FirstOrDefault(route => route.Identity == row.Identity);
        MemoryLayoutContextMap? context = dynamicRoute?.MemoryLayoutContext ?? snapshot.Capabilities
            .FirstOrDefault(route => route.Identity == row.Identity)?.MemoryLayoutContext;
        return new IcCatalogProductRoute(row.Identity, row, contract, dynamicRoute?.NumberChoice, dynamicRoute?.AbMergeTopologyChoice, context,
            [.. sources.Select(static entry => CaptureProfile(entry.Profile))],
            [.. sources.Select(entry => new IcCatalogReportIdentity(
                bundles.First(bundle => bundle.Profiles.Contains(entry)).BundleIdentity, entry.EntryIdentity,
                entry.Profile.ProfileId, entry.Profile.ProfileVersion, entry.Profile.Header.FamilyId,
                entry.Profile.Header.FamilyVersion, entry.Profile.Header.FamilyContentHash))],
            [.. reportPlans], bank?.Definition);
    }

    private static IcCatalogProductProfile CaptureProfile(CompositionProfileDefinition profile)
    {
        return new IcCatalogProductProfile(profile.ProfileId, profile.ProfileVersion, profile.Promotion,
            [.. profile.InputSlots.Select(static slot => new IcCatalogProductInput(slot.SlotId, slot.Role,
                slot.ArtifactClass, slot.Required, slot.Cardinality, [.. slot.AcceptedExtensions], CaptureInputLength(slot.LengthRequirement),
                slot.Normalization, slot.NotApplicableReason))],
            profile.Output, profile.IcNumberInputMode, [.. profile.EvidenceRefs]);
    }

    private static IcCatalogProductInputLength CaptureInputLength(InputLengthRequirementDefinition definition)
    {
        return definition is SourceViewCoverageInputLengthDefinition coverage
            ? new IcCatalogProductInputLength(definition, definition.GetType().Name, [.. coverage.ExpectedOuterLengths],
                coverage.UnexpectedOuterLengthIssueCode, coverage.RequiredEndExclusive, coverage.ShortInputIssueCode, coverage.MaximumBytes)
            : new IcCatalogProductInputLength(definition, definition.GetType().Name, [], null, null, null, null);
    }

    private static IcCatalogProductIc CaptureIc(
        string icId, CanonicalCapabilityCatalogSnapshot snapshot, CanonicalCapabilityExperience experience,
        BuiltInGeneralAuthoringPlanner general)
    {
        CapabilitySelectorPublication selector = snapshot.SelectorPublication;
        return new IcCatalogProductIc(icId, [.. selector.GetAuthorableWorkflowIds(icId)], experience.GetIcFamilySummary(icId),
            [.. experience.GetStandardMergeProfileSummaries().Concat(experience.GetAbMergeProfileSummaries())
                .Where(summary => summary.IcId == icId).OrderBy(static summary => summary.ProfileId, StringComparer.Ordinal)],
            [.. selector.GetNumberSelectionChoices(icId)], [.. selector.GetNumberSelectionChoices(icId, ExperienceIds.CtrlRamReplace)],
            [.. selector.GetNumberSelectionChoices(icId, ExperienceIds.GeneralReplace)], [.. selector.GetAbMergeTopologyChoices(icId)],
            CaptureGeneralInitialValue(icId, general), experience.IsDpPerspectiveIc(icId));
    }

    private static IcCatalogGeneralInitialValue CaptureGeneralInitialValue(string icId, BuiltInGeneralAuthoringPlanner general)
    {
        try
        {
            return new IcCatalogGeneralInitialValue(general.GetGeneralMergeDefaultOutputInitializer(icId), null);
        }
        catch (InvalidOperationException exception)
        {
            // A currently visible refusal is a baseline value, never a fabricated capacity.
            return new IcCatalogGeneralInitialValue(null, exception.Message);
        }
    }

    private static string? CaptureFallback(CanonicalCapabilityCatalogSnapshot snapshot)
    {
        // Exercise the existing selector's fallback, rather than copy its ranking algorithm.
        CapabilitySelectorPublication fallback = CapabilitySelectorPublication.Create(new ResolutionToken("ic-cat-fallback"),
            [.. snapshot.Capabilities.Where(static route => route.Identity.IcId != "NT51950")],
            [.. snapshot.DynamicRoutes.Where(static route => route.Identity.IcId != "NT51950")], snapshot.Disclosure);
        return fallback.DefaultIcId;
    }
}
