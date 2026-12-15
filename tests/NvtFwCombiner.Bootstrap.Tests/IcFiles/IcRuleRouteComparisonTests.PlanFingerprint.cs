// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Admits published overlay fingerprints only after the complete Standard comparison.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private static IcRuleRouteComparisonResult CompareStandardPlanFingerprint(CapabilityRouteIdentity identity,
        CompiledComposition existing, IcCompiledRulePlan compiled, bool bindPublishedTemplate)
    {
        ImmutableArray<PlanDifference> differences =
        [
            .. NeutralPlanComparison.Compare(existing.Plan, compiled.Plan),
            .. NeutralPlanComparison.CompareValidations(existing.V2Details.Provenance.ValidationRequirements, compiled.Validations),
            .. NeutralPlanComparison.CompareNaming(
                existing.V2Details.OutputNamingRequirement.FileNameTemplate,
                existing.V2Details.OutputNamingRequirement.AllowOverride,
                compiled.Naming.Template, !compiled.Naming.Locked),
        ];
        string? published = bindPublishedTemplate
            ? NeutralPlanComparison.PublishedPlanFingerprint(identity.RouteId, existing.Plan, compiled.Plan) : null;
        bool adoptedOverlay = bindPublishedTemplate &&
            NeutralPlanComparison.StandardOverlayCapacity(identity.RouteId) is not null &&
            differences.SequenceEqual(NeutralPlanComparison.StandardOverlayDifferences(existing.Plan.OutputInitialization.Capacity,
                compiled.Plan.OrderedOperations[0].Kind == CompositionOperationKind.ExclusiveMerge));
        return new IcRuleRouteComparisonResult(differences.IsEmpty || adoptedOverlay ? "PASS" : "DIFF", true,
            adoptedOverlay ? "adopted Standard Merge template; validations and naming template/override equal" :
            differences.IsEmpty ? "operation/address-space contracts and naming template/override equal" : string.Join("; ", differences.Select(
                static difference => $"{difference.Path}: expected={difference.Expected ?? "<null>"}, actual={difference.Actual ?? "<null>"}")))
        {
            V2PlanFingerprint = adoptedOverlay ? published : CompiledComposition.FingerprintRulePlan(existing.Plan),
            PublishedPlanFingerprint = published,
        };
    }

    /// <summary>Runs comparison cases through the existing shared helper owner.</summary>
    public sealed partial class Group08
    {
        /// <summary>Only the exact adopted plan difference permits publishing the overlay fingerprint.</summary>
        [Fact]
        public void PublishedOverlayFingerprintAcceptsOnlyApprovedPlanDifferences()
        {
            (CapabilityRouteIdentity identity, CompiledComposition existing, IcCompiledRulePlan compiled) = Comparison.OverlayFingerprintCase();

            IcRuleRouteComparisonResult original = CompareStandardPlanFingerprint(identity, existing, compiled, false);
            IcRuleRouteComparisonResult published = CompareStandardPlanFingerprint(identity, existing, compiled, true);

            Assert.Equal("DIFF", original.Status);
            Assert.Equal("PASS", published.Status);
            Assert.Equal(CompiledComposition.FingerprintRulePlan(existing.Plan), original.V2PlanFingerprint);
            Assert.Equal(CompiledComposition.FingerprintRulePlan(compiled.Plan), published.V2PlanFingerprint);
            Assert.Equal(published.PublishedPlanFingerprint, published.V2PlanFingerprint);
        }

        /// <summary>A validation, template name or override mutation cannot become a PASS publication row.</summary>
        [Theory]
        [InlineData("validation", "validations")]
        [InlineData("template", "naming.template")]
        [InlineData("override", "naming.allowOverride")]
        public void PublishedOverlayFingerprintRetainsUnapprovedDifferences(string mutation, string path)
        {
            ArgumentNullException.ThrowIfNull(mutation);
            ArgumentNullException.ThrowIfNull(path);
            (CapabilityRouteIdentity identity, CompiledComposition existing, IcCompiledRulePlan compiled) = Comparison.OverlayFingerprintCase();
            IcCompiledRulePlan changed = mutation switch
            {
                "validation" => compiled with { Validations = [] },
                "template" => compiled with { Naming = compiled.Naming with { Template = compiled.Naming.Template + ".changed" } },
                "override" => compiled with { Naming = compiled.Naming with { Locked = !compiled.Naming.Locked } },
                _ => throw new ArgumentException("Unknown mutation.", nameof(mutation)),
            };

            IcRuleRouteComparisonResult original = CompareStandardPlanFingerprint(identity, existing, changed, false);
            IcRuleRouteComparisonResult published = CompareStandardPlanFingerprint(identity, existing, changed, true);

            Assert.Equal("DIFF", published.Status);
            Assert.Equal(original.Detail, published.Detail);
            Assert.Contains(path, published.Detail, StringComparison.Ordinal);
            Assert.Equal(original.V2PlanFingerprint, published.V2PlanFingerprint);
            Assert.NotNull(published.PublishedPlanFingerprint);
            Assert.NotEqual(published.PublishedPlanFingerprint, published.V2PlanFingerprint);
        }
    }

    private (CapabilityRouteIdentity Identity, CompiledComposition Existing, IcCompiledRulePlan Compiled) OverlayFingerprintCase()
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection selection) = InventorySelection("NT51950", "nt51950-standard-merge-256k");
        CapabilityRouteIdentity identity = RouteIdentity(route.RouteId);
        IcRuleSelection rule = SelectInventoryRule(products.Catalog, route, selection);
        CompiledComposition existing = CompileSelectedStandard(identity, rule);
        IcRuleCompileRequest request = new([.. existing.Plan.AddressSpaces
            .Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
            .Select(static space => new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))], [], []);
        IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(products.Catalog, rule, request)).Value;
        return (identity, existing, compiled);
    }
}
