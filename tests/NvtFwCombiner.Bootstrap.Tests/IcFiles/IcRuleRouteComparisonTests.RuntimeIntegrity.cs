// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Refuses integrity facts absent from the specialized publication.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runtime-only ids, unequal locations and missing processor stages retain typed integrity refusals.</summary>
    [Theory]
    [InlineData("id")]
    [InlineData("read")]
    [InlineData("write")]
    [InlineData("stage")]
    public void RuntimeCtrlRamEntryRefusesUnprovedIntegrity(string mutation)
    {
        IcPublishedRoute row = CtrlRamCascadePublication(products.Catalog, "NT51919");
        CapabilityRouteIdentity identity = RouteIdentity(row.RouteId);
        IcBuiltInFirmwareSource source = RuntimePinnedSource(identity,
            products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
        IcRuleCatalog catalog = source.Catalog.Require();
        row = CtrlRamCascadePublication(catalog, identity.IcId);
        IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
        ImmutableDictionary<string, IcFactValue> facts = declaration.Facts.SetItem("ic-count", IcFactValue.Integer(3));
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, identity.IcId, declaration.BindingId, facts)).Value;
        IcIntegrity header = Assert.Single(selection.Layout.Integrity, static item => item.Kind == "unknown");
        IcLayout unknown = selection.Layout with
        {
            Integrity = mutation switch
            {
                "id" => [.. selection.Layout.Integrity,
                    new IcIntegrity("unproved-runtime", null, "unknown", "No integrity evidence.", [], [])],
                "read" => selection.Layout.Integrity.Replace(header, header with { ReadLocations = [.. header.ReadLocations, header.WriteLocations[0]] }),
                "write" => selection.Layout.Integrity.Replace(header, header with { WriteLocations = [] }),
                _ => [.. selection.Layout.Integrity.Select(static item => item with { Run = null })],
            },
        };
        IcFacts ic = selection.Ic;
        IcRuleCatalog candidate = catalog with
        {
            Ics = catalog.Ics.SetItem(ic.SourcePath,
            ic with { Layouts = ic.Layouts.SetItem(unknown.Id, unknown) })
        };
        IcFileError expected = Assert.Single(IcMetadataProjector.UnknownIntegrityErrors(unknown),
            error => error.Subject == (mutation == "id" ? "integrity.unproved-runtime" : "integrity." + header.Id));

        IcRuleRouteComparisonResult comparison = CompareCtrlRam(catalog, identity,
            new IcRuleInventoryRoute(row.RouteId, identity.IcId, ExperienceIds.CtrlRamReplace, []), selection,
            assertCompiled: (request, _) => Assert.Equal(expected, Assert.IsType<
                IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(
                IcPublishedPlanBinding.Admit(row, declaration, candidate, source.Capture.Capture!.Identity,
                    source.ReadRuntimeAuthority(identity).Require(), request,
                    facts.Except(declaration.Facts).ToImmutableDictionary())).Error));

        Assert.Equal("PASS", comparison.Status);
    }
}
