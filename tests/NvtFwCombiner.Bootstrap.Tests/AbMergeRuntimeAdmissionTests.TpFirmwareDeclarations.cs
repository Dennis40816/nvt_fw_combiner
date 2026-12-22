// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Bootstrap.Tests.IcFiles;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Characterizes typed refusal scope for invalid TPFW declarations.</summary>
public sealed partial class AbMergeRuntimeAdmissionTests
{
    /// <summary>Invalid TPFW declarations expose the current whole-AB refusal rather than hiding the scope as delivery-only.</summary>
    [Theory]
    [InlineData("missing")]
    [InlineData("duplicate")]
    [InlineData("altered")]
    public void InvalidTpFirmwareDeclarationCurrentlyRefusesAbAuthoring(string mutation)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        IcBuiltInFirmwareSource source = Assert.IsType<IcBuiltInFirmwareSource>(CompositionHostServices.CreateBuiltInFirmwareSource());
        IcRuleCatalog catalog = source.Catalog.Require();
        CapabilityRouteIdentity identity = new("NT51929", "ab-merge", "selector-free", "nt51929-ab-merge-512k");
        IcRuleInventoryRoute route = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(), row => row.RouteId == identity.RouteId);
        IcRuleInventorySelection inventory = route.Selections[0];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, identity.IcId, inventory.Binding, inventory.Facts)).Value;
        IcRule rule = catalog.Rules[selection.Binding.RuleId];
        IcNaming naming = Assert.Single(rule.Naming.Values, static value => value.ArtifactType == "tp-firmware");
        ImmutableDictionary<string, IcNaming> changed = mutation switch
        {
            "missing" => rule.Naming.Remove(naming.Id),
            "duplicate" => rule.Naming.Add("duplicate-tpfw", naming with { Id = "duplicate-tpfw" }),
            "altered" => rule.Naming.SetItem(naming.Id, naming with { Template = "changed-" + naming.Template }),
            _ => throw new ArgumentOutOfRangeException(nameof(mutation)),
        };
        catalog = catalog with { Rules = catalog.Rules.SetItem(rule.Id, rule with { Naming = changed }) };

        IcFileResult<CompiledOutputNamingRequirement>.Failure failure =
            Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Failure>(
                IcContractProjector.ProjectAbTpFirmwareNaming(catalog, selection));
        Assert.Equal(IcFileErrorCode.MissingFact, failure.Error.Code);
        Assert.Equal("Ab.TpFirmwareNaming", failure.Error.Subject);
        _ = Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Success>(
            IcContractProjector.ProjectNaming(selection));
        IcBuiltInFirmwarePublication publication = new(catalog, source.Capture.Capture!,
            new Lazy<CanonicalCapabilityPolicySnapshot>(() => source.Policy), default);
        BuiltInFirmwareSourceResult<CanonicalAbAuthoringDefinition>.Refused refused =
            Assert.IsType<BuiltInFirmwareSourceResult<CanonicalAbAuthoringDefinition>.Refused>(
                publication.ReadAbAuthoringDefinition(identity, source.ReadDynamicRoute(identity).Require()));

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refused.Refusal.Kind);
        Assert.Equal("Dynamic.AbAuthoring.TpFirmwareNaming", refused.Refusal.Fact);
        Assert.Equal(CapabilityCatalogIssueCodes.RouteUnavailable, Assert.Single(refused.GetIssues()).Code);
    }
}
