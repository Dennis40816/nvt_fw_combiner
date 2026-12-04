// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares every dynamic publication independently of executable-plan comparison.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Each form has complete declared publication facts without changing the static-route census.</summary>
        [Fact]
        public void DynamicPublicationCensusCoversAllFourForms()
        {
            // Counterparts and number-input modes cover the 52 ordinary CtrlRAM forms.
            Assert.Equal(52, Comparison.Products.Catalog.PublishedRoutes.Count(static route =>
                route.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace && route.Profiles.Length == 1));
            // Each AB form additionally declares its composite profile and version.
            Assert.Equal(10, Comparison.Products.Catalog.PublishedRoutes.Count(static route =>
                route.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace && route.Profiles.Length == 2));
            // Logical family and fixed number-input-mode facts close the General publication gates.
            Assert.Equal(10, Comparison.Products.Catalog.PublishedRoutes.Count(static route => route.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge));
            _ = Assert.Single(Comparison.Products.Catalog.PublishedRoutes, static route => route.Publication.Axes.WorkflowId == ExperienceIds.GeneralReplace);
        }
    }

    /// <summary>Enumerates all 87 canonical dynamic routes, including every map-bound form.</summary>
    public static TheoryData<string> CanonicalDynamicPublicationRoutes()
    {
        TheoryData<string> cases = [];
        foreach (CanonicalCapabilityPolicyRoute route in BuiltInCanonicalCapabilityPolicy.Load().Routes
            .Where(static route => CanonicalDynamicRouteInventory.IsDynamic(route.Identity)))
        {
            cases.Add(route.Identity.RouteId);
        }
        return cases;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>V2 contract values remain unchanged while each IC publication uses its own contract fingerprint.</summary>
        [Theory]
        [MemberData(nameof(CanonicalDynamicPublicationRoutes), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void EveryDynamicRouteMatchesCompleteV2Publication(string routeId)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(route => route.Identity.RouteId == routeId).Identity;
            CanonicalDynamicRoute expected = Comparison.Products.LoadDynamicPublication(identity);
            BuiltInFirmwareSourceResult<CanonicalDynamicRoute> result = Comparison.Products.DynamicSource.ReadDynamicRoute(identity);
            Assert.True(result is BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Available,
                routeId + " | Publication.Refusal=" + (result as BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused)?.Refusal.Fact);
            CanonicalDynamicRoute actual = result.Require();
            List<PlanDifference> differences = [];

            CanonicalCapabilityCompilationContract contract = actual.CompilationContract;
            CanonicalCapabilityCompilationContract baseline = expected.CompilationContract;
            string[] expectedBindings = identity.WorkflowId == ExperienceIds.CtrlRamReplace
                ? [.. baseline.SemanticBindingIds, "runtime-source-tree:" + Comparison.Products.DynamicSource.Capture.Capture!.Identity.TreeDigest]
                : [.. baseline.SemanticBindingIds];
            if (baseline.CompilerSemanticId == CapabilityDefinitionFingerprint.RuntimeBankReplaceCompilerSemanticId)
            {
                string[] variants = Comparison.ExpectedBankVariantBindings(identity);
                Assert.Equal(variants, contract.SemanticBindingIds.Where(static binding =>
                    binding.StartsWith("bank-variant:", StringComparison.Ordinal)));
                expectedBindings = [.. expectedBindings, .. variants];
            }
            Comparison.CapturedOutput.WriteLine(routeId + " | V2 bindings=[" + string.Join(", ", baseline.SemanticBindingIds) +
                "] | Expected bindings=[" + string.Join(", ", expectedBindings) +
                "] | IC bindings=[" + string.Join(", ", contract.SemanticBindingIds) + "]");
            Comparison.CapturedOutput.WriteLine("Normalized binding differences: " + string.Join("; ", IcContractStructuralComparer.AllDifferences(
                NormalizePublicationBindings(expectedBindings), NormalizePublicationBindings(contract.SemanticBindingIds), "SemanticBindingIds")));
            string[] v2OnlyBindings = [.. NormalizePublicationBindings(expectedBindings)
                .Except(NormalizePublicationBindings(contract.SemanticBindingIds), StringComparer.Ordinal)];
            string[] icOnlyBindings = [.. NormalizePublicationBindings(contract.SemanticBindingIds)
                .Except(NormalizePublicationBindings(expectedBindings), StringComparer.Ordinal)];
            Comparison.CapturedOutput.WriteLine("V2-only bindings=[" + string.Join(", ", v2OnlyBindings) +
                "] | IC-only bindings=[" + string.Join(", ", icOnlyBindings) + "]");
            List<PlanDifference> bindingDifferences = [];
            AddPublicationField("SemanticBindingIds.V2Only", "", string.Join(", ", v2OnlyBindings), bindingDifferences);
            AddPublicationField("SemanticBindingIds.ICOnly", "", string.Join(", ", icOnlyBindings), bindingDifferences);
            Assert.True(MatchesExpectedDifferences("Publication|" + routeId, [.. bindingDifferences]),
                routeId + " | " + string.Join("; ", bindingDifferences));
            expectedBindings = [.. expectedBindings, .. icOnlyBindings];
            Assert.Equal(CapabilityDefinitionFingerprint.Compute(identity, contract.ProfileId, contract.ProfileVersion,
                contract.TrustedDefinitionSha256, contract.AllowedMapVariantIds, contract.CompilerSemanticId,
                contract.SemanticBindingIds), actual.CapabilityFingerprint);
            // Compare the full definition after exact LDC pins and existing source-identity allowances.
            Assert.Equal(CapabilityDefinitionFingerprint.Compute(identity, baseline.ProfileId, baseline.ProfileVersion,
                contract.TrustedDefinitionSha256, baseline.AllowedMapVariantIds, baseline.CompilerSemanticId,
                NormalizePublicationBindings(expectedBindings)), CapabilityDefinitionFingerprint.Compute(identity,
                contract.ProfileId, contract.ProfileVersion, contract.TrustedDefinitionSha256, contract.AllowedMapVariantIds,
                contract.CompilerSemanticId, NormalizePublicationBindings(contract.SemanticBindingIds)));
            AddPublicationField("CompilationContract.ProfileId", expected.CompilationContract.ProfileId, actual.CompilationContract.ProfileId, differences);
            AddPublicationField("CompilationContract.ProfileVersion", expected.CompilationContract.ProfileVersion, actual.CompilationContract.ProfileVersion, differences);
            AddPublicationField("CompilationContract.TrustedDefinitionSha256", expected.CompilationContract.TrustedDefinitionSha256,
                actual.CompilationContract.TrustedDefinitionSha256, differences);
            AddPublicationField("CompilationContract.AllowedMapVariantIds", expected.CompilationContract.AllowedMapVariantIds,
                actual.CompilationContract.AllowedMapVariantIds, differences);
            AddPublicationField("CompilationContract.CompilerSemanticId", expected.CompilationContract.CompilerSemanticId,
                actual.CompilationContract.CompilerSemanticId, differences);
            AddPublicationField("CompilationContract.AllowsLogicalOutput", expected.CompilationContract.AllowsLogicalOutput,
                actual.CompilationContract.AllowsLogicalOutput, differences);
            string? familyBinding = expected.CompilationContract.SemanticBindingIds
                .FirstOrDefault(static binding => binding.StartsWith("family:", StringComparison.Ordinal));
            AddPublicationField("CompilationContract.DeclaredLogicalFamilyId", familyBinding?[7..],
                actual.CompilationContract.DeclaredLogicalFamilyId, differences);
            AddPublicationField("SemanticBindingIds", NormalizePublicationBindings(expectedBindings),
                NormalizePublicationBindings(actual.CompilationContract.SemanticBindingIds), differences);
            AddPublicationField("NumberChoice", expected.NumberChoice, actual.NumberChoice, differences);
            AddPublicationField("AbMergeTopologyChoice", expected.AbMergeTopologyChoice, actual.AbMergeTopologyChoice, differences);
            ComparePublicationMemory(expected.MemoryLayoutContext, actual.MemoryLayoutContext, differences);

            Assert.True(differences.Count == 0, routeId + " | " + string.Join("; ", differences.Select(static difference =>
                difference.Path + ": expected=" + difference.Expected + ", actual=" + difference.Actual)));
            Assert.True(CapabilityRouteIdentity.IsSha256(actual.CompilationContract.TrustedDefinitionSha256));
            Comparison.AssertPublicationSourceIdentity(identity, actual);
            Comparison.CapturedOutput.WriteLine("Allowed source identities: " + string.Join(", ", DynamicIdentityDifferences));
        }

        /// <summary>Every dynamic IC publication must match its separately reviewed policy pin before catalog admission.</summary>
        [Theory]
        [MemberData(nameof(CanonicalDynamicPublicationRoutes), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void EveryDynamicIcPublicationMatchesItsReviewedPolicyPin(string routeId)
        {
            CanonicalCapabilityPolicyRoute policy = Comparison.Products.Policy.Routes.First(route => route.Identity.RouteId == routeId);
            CanonicalDynamicRoute publication = Comparison.Products.DynamicSource.ReadDynamicRoute(policy.Identity).Require();

            Assert.Equal(policy.CapabilityFingerprint, publication.CapabilityFingerprint);
        }

        /// <summary>Repeated projections retain one source-owned map instance required by metadata admission.</summary>
        [Fact]
        public void DynamicMetadataRetainsOneSourceSnapshot()
        {
            NvtFwCombiner.Domain.Firmware.FirmwareImageMap first = Comparison.Products.DynamicSource.CreateFullImageMetadataPlans().Require()
                .SelectMany(static plan => plan.Entries).First().ImageMap;
            NvtFwCombiner.Domain.Firmware.FirmwareImageMap second = Comparison.Products.DynamicSource.CreateFullImageMetadataPlans().Require()
                .SelectMany(static plan => plan.Entries).First().ImageMap;

            Assert.Same(first, second);
        }
    }

    private void AssertPublicationSourceIdentity(CapabilityRouteIdentity identity, CanonicalDynamicRoute publication)
    {
        if (publication.CompilationContract.CompilerSemanticId == CapabilityDefinitionFingerprint.RuntimeBankReplaceCompilerSemanticId)
        {
            Assert.Contains("bank-definition:" + publication.CompilationContract.TrustedDefinitionSha256,
                publication.CompilationContract.SemanticBindingIds);
        }
        else
        {
            Assert.Equal(products.LoadIcUnitHash(identity.IcId), publication.CompilationContract.TrustedDefinitionSha256);
        }
        if (publication.MemoryLayoutContext is { } memory)
        {
            Assert.Equal(products.LoadIcUnitHash(memory.IcId), memory.TrustedDefinitionSha256);
        }
    }

    private static void AddPublicationField(string path, object? expected, object? actual, List<PlanDifference> differences)
    {
        string field = "Publication." + path;
        if (!DynamicIdentityDifferences.Contains(field, StringComparer.Ordinal) &&
            IcContractStructuralComparer.FirstDifference(expected, actual, field) is { } difference)
        {
            differences.Add(difference);
        }
    }

    private static string[] NormalizePublicationBindings(IReadOnlyList<string> bindings)
    {
        return [.. bindings.Select(binding =>
        {
            int separator = binding.IndexOf(':');
            string kind = separator < 0 ? binding : binding[..separator];
            return DynamicIdentityDifferences.Contains("Publication.SemanticBindingIds." + kind, StringComparer.Ordinal)
                ? kind + ":<source-identity>" : binding;
        }).Order(StringComparer.Ordinal)];
    }

    private static void ComparePublicationMemory(MemoryLayoutContextMap? expected, MemoryLayoutContextMap? actual,
        List<PlanDifference> differences)
    {
        if (expected is null || actual is null)
        {
            AddPublicationField("MemoryLayoutContext", expected, actual, differences);
            return;
        }
        AddPublicationField("MemoryLayoutContext.IcId", expected.IcId, actual.IcId, differences);
        AddPublicationField("MemoryLayoutContext.ProfileId", expected.ProfileId, actual.ProfileId, differences);
        AddPublicationField("MemoryLayoutContext.ProfileVersion", expected.ProfileVersion, actual.ProfileVersion, differences);
        AddPublicationField("MemoryLayoutContext.TrustedDefinitionSha256", expected.TrustedDefinitionSha256, actual.TrustedDefinitionSha256, differences);
        AddPublicationField("MemoryLayoutContext.Map", expected.Map, actual.Map, differences);
        AddPublicationField("MemoryLayoutContext.SemanticBindingIds", NormalizePublicationBindings(expected.SemanticBindingIds),
            NormalizePublicationBindings(actual.SemanticBindingIds), differences);
    }
}
