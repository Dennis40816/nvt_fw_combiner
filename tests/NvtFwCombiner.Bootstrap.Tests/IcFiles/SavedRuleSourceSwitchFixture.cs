// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares real V2 and IC host graphs while keeping diagnostic pins out of product policy.</summary>
public sealed class SavedRuleSourceSwitchFixture : IAsyncLifetime
{
    /// <summary>Creates the old source host, the production host and a two-route IC diagnostic host.</summary>
    public SavedRuleSourceSwitchFixture()
    {
        IBuiltInFirmwareSource source = IcSource = CompositionHostServices.CreateBuiltInFirmwareSource();
        IcBuiltInFirmwareSource ic = Assert.IsType<IcBuiltInFirmwareSource>(source);
        CanonicalCapabilityPolicyRoute[] rows = [.. ic.Policy.Routes.Where(static row =>
            (row.Identity.IcId == "NT51950" && row.Identity.WorkflowId == ExperienceIds.GeneralMerge) ||
            (row.Identity.IcId == "NT51926" && row.Identity.WorkflowId == ExperienceIds.GeneralReplace))];
        V2BuiltInFirmwareSource v2 = new();
        Func<CapabilityRouteIdentity, CanonicalDynamicRoute> resolveV2 = v2.CreateCatalogBindings().Require().CreateDynamicRouteResolver();
        V2Policy = ic.Policy with
        {
            Routes = [.. rows.Select(row => DiagnosticRow(row, resolveV2(row.Identity).CapabilityFingerprint))],
        };
        V2 = Create(v2, () => V2Policy);
        CanonicalCapabilityPolicySnapshot policy = ic.Policy with
        {
            Routes = [.. rows.Select(row => DiagnosticRow(row, ic.ReadDynamicRoute(row.Identity).Require().CapabilityFingerprint))],
        };
        Ic = Create(source, () => policy);
        // This graph uses the production factory and unchanged installed policy, with no diagnostic pins.
        Production = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(
            RepositoryPaths.FromRepositoryRoot("external-tools")), IsolatedLocalState.CreateDirectory("switch-production"));
    }

    internal CompositionHostServices V2 { get; }
    internal CompositionHostServices Ic { get; }
    internal CompositionHostServices Production { get; }
    internal IBuiltInFirmwareSource IcSource { get; }
    internal CanonicalCapabilityPolicySnapshot V2Policy { get; }

    /// <summary>Loads the old host's real processor environment once for its successful preview control.</summary>
    public async ValueTask InitializeAsync()
    {
        Assert.True((await V2.ExternalEnvironmentLoader.LoadToCompletionAsync(null, TestContext.Current.CancellationToken)).Succeeded);
    }

    /// <summary>Process-owned isolated local state is cleaned by the existing test support.</summary>
    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    private static CompositionHostServices Create(IBuiltInFirmwareSource source, Func<CanonicalCapabilityPolicySnapshot> policy)
    {
        return CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(
            RepositoryPaths.FromRepositoryRoot("external-tools")), policy,
            IsolatedLocalState.CreateDirectory("switch-source"), builtInFirmwareSource: source);
    }

    private static CanonicalCapabilityPolicyRoute DiagnosticRow(CanonicalCapabilityPolicyRoute row, string fingerprint)
    {
        return row with
        {
            CapabilityFingerprint = fingerprint,
            Authoring = CanonicalCapabilityCatalogMigrationTests.Rebind(row.Authoring, fingerprint),
            Publication = new PinnedCapabilityDecision<CapabilityPublicationStatus>(row.Publication.DecisionId,
                row.Identity.RouteId, fingerprint, CapabilityPublicationStatus.TestOnly, "source-switch-diagnostic"),
            Evidence = new PinnedCapabilityDecision<CapabilityEvidenceStatus>(row.Evidence.DecisionId,
                row.Identity.RouteId, fingerprint, CapabilityEvidenceStatus.ContractOnly, "source-switch-diagnostic"),
        };
    }
}
