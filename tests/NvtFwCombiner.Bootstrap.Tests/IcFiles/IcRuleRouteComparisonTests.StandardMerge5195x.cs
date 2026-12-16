// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains Standard Merge source envelopes and canonical naming through both public hosts.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {

        /// <summary>A source envelope still requires its complete original template pin.</summary>
        [Theory]
        [InlineData("NT51950", true)]
        [InlineData("NT51950", false)]
        [InlineData("NT51951", true)]
        [InlineData("NT51951", false)]
        public void StandardMerge5195xEnvelopeRejectsMissingOrWrongTemplatePin(string ic, bool missing)
        {
            ArgumentNullException.ThrowIfNull(ic);
            string layout = ic.ToLowerInvariant() + "-standard-merge-" + (ic == "NT51951" ? "512k" : "256k");
            (IcRuleCatalog catalog, IcRuleSelection selection) = Comparison.EnvelopeSelection(ic, layout);
            CapabilityRouteIdentity identity = new(ic, ExperienceIds.StandardMerge, "selector-free", layout);
            IcPublishedRoute row = Assert.Single(catalog.PublishedRoutes, row => row.RouteId == identity.RouteId);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections,
                static item => !item.Facts.ContainsKey("ldc-input")) with
            {
                V2PlanFingerprint = missing ? string.Empty : new string('0', 64),
            };
            IcPublishedRoute changed = row with { Publication = row.Publication with { Selections = [declaration] } };
            IcRuleCompileRequest request = new(
                [new IcResolvedInput("dp-input", "dp-input", 0x60000), new IcResolvedInput("tp-input", "tp-input", 0x37000)], [], []);

            IcPublishedPlanAdmission admission = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success>(
                IcPublishedPlanBinding.CompileMapBound(changed, declaration, catalog, selection, request)).Value.Admission;

            Assert.Null(admission.Binding);
            Assert.Equal(missing ? IcPublishedPlanRefusalKind.MissingFingerprint : IcPublishedPlanRefusalKind.FingerprintMismatch,
                Assert.IsType<IcPublishedPlanRefusal>(admission.Refusal).Kind);
        }

    }

}
