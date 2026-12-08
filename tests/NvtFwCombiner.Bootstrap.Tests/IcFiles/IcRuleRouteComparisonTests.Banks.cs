// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the AB declaration path against the existing typed compiler and host invocation catalog.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>Perfect-family AB routes reach both real compilers, even when their contracts differ.</summary>
        [Theory]
        [InlineData("NT51919")]
        [InlineData("NT51929")]
        [InlineData("NT51932")]
        public void PerfectAbRouteReachesBothCompilers(string ic)
        {
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleInventoryRoute route = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(),
                route => route.IcId == ic && route.Workflow.StartsWith("ab-merge", StringComparison.Ordinal));
            IcRuleInventorySelection inventory = Assert.Single(route.Selections, static selection => selection.Facts.ContainsKey("dp-ab-input"));
            IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(catalog, ic, inventory.Binding, inventory.Facts)).Value;
            CapabilityRouteIdentity identity = Assert.Single(BuiltInCanonicalCapabilityPolicy.Load().Routes,
                candidate => candidate.Identity.RouteId == route.RouteId).Identity;

            IcRuleRouteComparisonResult result = Comparison.CompareAbMerge(catalog, identity, rule);

            Assert.True(result.Compared, result.Detail);
            string[] comparedStatuses = ["PASS", "DIFF"];
            Assert.Contains(result.Status, comparedStatuses);
        }

        /// <summary>Matching capacity cannot override a mismatched declared bank locator.</summary>
        [Fact]
        public void AbFixtureRejectsMismatchedBankGeometry()
        {
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleInventoryRoute route = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(),
                static route => route.IcId == "NT51929" && route.Workflow.StartsWith("ab-merge", StringComparison.Ordinal));
            IcRuleInventorySelection inventory = Assert.Single(route.Selections, static selection => selection.Facts.ContainsKey("dp-ab-input"));
            IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(catalog, "NT51929", inventory.Binding, inventory.Facts)).Value;
            rule = rule with { Layout = rule.Layout with { Banks = [new IcBank("a-bank", 0), new IcBank("b-bank", 0x40001)] } };
            CapabilityRouteIdentity identity = Assert.Single(BuiltInCanonicalCapabilityPolicy.Load().Routes,
                candidate => candidate.Identity.RouteId == route.RouteId).Identity;

            _ = Assert.Throws<InvalidDataException>(() => Comparison.CompileSelectedAb(identity, rule));
        }
    }

    private CompiledComposition CompileSelectedAb(CapabilityRouteIdentity identity, IcRuleSelection rule, int? sourceLength = null)
    {
        BuiltInV2Registration registration = BuiltInV2RegistrationRegistry.FindAbMergeRegistration(identity.IcId, identity.MapVariant)
            ?? BuiltInV2RegistrationRegistry.FindUniqueAbMergeRegistration(identity.IcId)
            ?? throw new InvalidDataException("No exact AB registration.");
        IReadOnlyList<FirmwareImageMap> maps = registration.GetMapVariants(out _, out IReadOnlyList<CompositionIssue> mapIssues);
        if (mapIssues.Count != 0)
        {
            throw new InvalidDataException(string.Join("; ", mapIssues.Select(static issue => issue.Message)));
        }

        // Select by independent declared geometry, never by a source filename
        // or a manufactured map-id suffix. Ambiguous geometry remains blocked.
        FirmwareImageMap[] matches = [.. maps.Where(map => map.CapacityBytes == rule.Layout.Size.Length &&
            rule.Layout.Banks.All(bank => map.Regions.Any(region => region.RegionId == bank.Id && region.Range.Start == bank.Start)))];
        FirmwareImageMap selected = matches is [FirmwareImageMap map] ? map
            : throw new InvalidDataException("AB geometry does not identify exactly one trusted map.");
        TopologySelection? topology = HeadlessRouteSelection.CreateTopologySelection(selected.Applicability.TopologyRequirement, selected.MapId);
        HashSet<string> active = IcContractProjector.ProjectActiveInputSlotIds(rule, rule.Contract!);
        bool selectedDp = rule.Facts.ContainsKey("dp-ab-input");
        string[] selectedInputs = [.. rule.Plan.UsesInputs.Where(active.Contains)
            .Where(slot => selectedDp || slot != "dp-ab-input")];
        (CompiledComposition? compiled, IReadOnlyList<CompositionIssue> issues) = CompileRegisteredProduct(
            registration, sourceLength ?? selected.CapacityBytes, topology, selectedInputs,
            sourceLength is { } length ? [new FirmwareArtifactPayload("dp-ab-input", new byte[length])] : [],
            explicitMapId: registration.MapSelectionPrerequisite is null ? null : selected.MapId);
        return compiled is not null && issues.Count == 0 &&
            compiled.V2Details.Provenance.ResolvedMap.ImageMap.MapId == selected.MapId
            ? compiled : throw new InvalidDataException("Existing AB compiler: " + string.Join("; ", issues.Select(static issue => issue.Message)));
    }

    private IcRuleRouteComparisonResult CompareAbMerge(
        IcRuleCatalog catalog, CapabilityRouteIdentity identity, IcRuleSelection rule)
    {
        if (rule.Layout.Id == LdcAbLayout && rule.Facts.ContainsKey("ldc-input"))
        {
            AssertPublicAbLdcAdmission(rule.Facts.ContainsKey("dp-ab-input"));
            return ComparePublishedLdcAbTemplate(rule) with { Status = "BLOCKED", Compared = false, Detail = LdcAbLegacyBlocker };
        }
        CompiledComposition existing = CompileSelectedAb(identity, rule);
        ImmutableDictionary<string, IcResolvedProcessor>.Builder processors =
            ImmutableDictionary.CreateBuilder<string, IcResolvedProcessor>(StringComparer.Ordinal);
        foreach (IcStep step in rule.Plan.Pre.Concat(rule.Plan.Steps).Concat(rule.Plan.Post)
            .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, rule.Facts, step.Mark)))
        {
            IcExternalInvocation declaration = catalog.Invocations[step.Run!] as IcExternalInvocation
                ?? throw new InvalidDataException("AB integrity invocation is not an external processor.");
            processors.Add(step.Run!, IcRuleRouteComparisonFixture.ResolveManifestProcessor(
                declaration, step.Overlap ?? OverlapPolicy.ReplaceExisting));
        }

        IcResolvedInput[] inputs = [.. existing.Plan.AddressSpaces.Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
            .Select(static space => new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))];
        IcFileResult<IcCompiledRulePlan> candidate = IcRuleCompiler.Compile(catalog, rule,
            new IcRuleCompileRequest([.. inputs], [], processors.ToImmutable()));
        if (candidate is IcFileResult<IcCompiledRulePlan>.Failure failure)
        {
            return Block("IC-rule AB compile", failure.Error) with { V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(existing.Plan) };
        }

        IcCompiledRulePlan compiled = ((IcFileResult<IcCompiledRulePlan>.Success)candidate).Value;
        ImmutableArray<PlanDifference> differences = [
            .. NeutralPlanComparison.Compare(existing.Plan, compiled.Plan),
            .. NeutralPlanComparison.CompareValidations(existing.V2Details.Provenance.ValidationRequirements, compiled.Validations),
            .. CompareNeutralExecution(existing.Plan, compiled.Plan),
            .. NeutralPlanComparison.CompareNaming(existing.V2Details.OutputNamingRequirement.FileNameTemplate,
                existing.V2Details.OutputNamingRequirement.AllowOverride, compiled.Naming.Template, !compiled.Naming.Locked)];
        return new IcRuleRouteComparisonResult(differences.IsEmpty ? "PASS" : "DIFF", true,
            differences.IsEmpty ? "AB operation/address-space, naming and host argument contracts equal; complete synthetic output bytes compared when no external processor exists" :
                string.Join("; ", differences.Select(static difference =>
                    $"{difference.Path}: expected={difference.Expected ?? "<null>"}, actual={difference.Actual ?? "<null>"}")))
        {
            V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(existing.Plan),
            Projection = CompareContractProjection(existing, rule, compiled, [.. inputs]),
        };
    }
}
