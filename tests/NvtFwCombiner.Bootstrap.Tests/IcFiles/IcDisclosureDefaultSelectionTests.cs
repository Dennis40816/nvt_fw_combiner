// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Published summary representatives preserve every complete pre-existing compiled summary.</summary>
public sealed class IcDisclosureDefaultSelectionTests(IcBuiltInFirmwareMetadataFixture fixture)
    : IClassFixture<IcBuiltInFirmwareMetadataFixture>
{
    /// <summary>Gets all compiled disclosure references without inferring a representative from list order.</summary>
    public static TheoryData<string, string, string, string> CompiledSummaryReferences()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        TheoryData<string, string, string, string> rows = [];
        foreach (IcDisclosureDeclaration declaration in catalog.Ics.Values.SelectMany(static ic => ic.Disclosure))
        {
            foreach (IcDisclosureSummaryReference summary in declaration.Summaries ?? [])
            {
                if (!summary.DeclarationOnly)
                {
                    rows.Add(declaration.IcId, summary.WorkflowId, summary.ProfileId, summary.SelectionId);
                }
            }
        }
        Assert.NotEmpty(rows);
        return rows;
    }

    /// <summary>Default selection retains complete V2 summary values for every existing compiled binding.</summary>
    [Theory]
    [MemberData(nameof(CompiledSummaryReferences))]
    public void EveryCompiledBindingRetainsCompleteSummary(string icId, string workflow, string profileId, string bindingId)
    {
        IcPublishedRoute row = fixture.Catalog.PublishedRoutes.First(route =>
            route.Publication.Axes.IcId == icId && route.Publication.Axes.WorkflowId == workflow &&
            route.Publication.Selections.Any(selection => selection.BindingId == bindingId));
        IcBuiltInFirmwareSource source = fixture.Ic;
        CanonicalCapabilityPolicyRoute policy = source.Policy.Routes.First(route => route.Identity.RouteId == row.RouteId);
        IcBuiltInFirmwareRouteCompilation compiler = new(source);
        CanonicalCompiledRoute compiled = compiler.IsRuntimeDynamic(policy.Identity)
            ? compiler.CompileMapBoundPublication(policy.Identity, null, [], null, null, null, declarationOnly: true).Require()
            : source.ReadCompiledRoute(policy.Identity).Require();
        CanonicalCapabilityDefinition[] definitions = compiler.IsRuntimeDynamic(policy.Identity)
            ? []
            : [new(policy.Identity, policy.CapabilityFingerprint, compiled.Composition,
                policy.Authoring, policy.Publication, policy.Evidence, compiled.MetadataPlan)];
        CanonicalDynamicCapabilityDefinition[] dynamicDefinitions = compiler.IsRuntimeDynamic(policy.Identity)
            ? [source.ReadDynamicRoute(policy.Identity).Require().VerifyDefinitionPin(policy).Definition]
            : [];
        IcDisclosureSummaryReference reference = new(workflow, profileId, row.RouteId, bindingId, DeclarationOnly: false);
        CapabilityProfileSummary expected = Assert.Single(fixture.V2.CreateCapabilityDisclosure([], []).Require()
            .GetProfileSummaries(workflow), summary => summary.IcId == icId && summary.ProfileId == profileId);

        CapabilityProfileSummary actual = source.ReadDeclaredSummary(icId, reference, definitions, dynamicDefinitions).Require();

        Assert.Equivalent(expected, actual, strict: true);
    }
}
