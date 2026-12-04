// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Refuses unknown integrity before issuing a runtime binding.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>A CtrlRAM selection retains the metadata owner's complete unknown-integrity diagnostic.</summary>
        [Fact]
        public void RuntimeCtrlRamEntryRefusesUnknownIntegrity()
        {
            CapabilityRouteIdentity identity = Comparison.PinnedReferenceIdentity();
            IcBuiltInFirmwareSource source = Comparison.RuntimePinnedSource(identity,
                Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
            (IcPublishedRoute route, IcRuleSelection _, IcRuleCompileRequest request) = Comparison.PinnedReferenceRequest(source, identity);
            IcRuleCatalog catalog = source.Catalog.Require();
            IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0];
            IcFacts ic = catalog.Ics[declaration.SourcePath];
            IcLayout unknown = ic.Layouts[declaration.LayoutId] with
            {
                Integrity = [.. ic.Layouts[declaration.LayoutId].Integrity,
                    new IcIntegrity("unproved-runtime", null, "unknown", "No integrity evidence.", [], [])],
            };
            catalog = catalog with
            {
                Ics = catalog.Ics.SetItem(ic.SourcePath,
                ic with { Layouts = ic.Layouts.SetItem(unknown.Id, unknown) })
            };
            IcTreeSourceIdentity tree = source.Capture.Capture!.Identity;
            IcFileError expected = Assert.Single(IcMetadataProjector.Project(unknown).Errors,
                static error => error.Subject == "integrity.unproved-runtime");
            IcFileError actual = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(
                IcPublishedPlanBinding.Admit(route, declaration, catalog, tree,
                    source.ReadRuntimeAuthority(identity).Require(), request)).Error;
            Assert.Equal(expected, actual);
        }
    }
}
