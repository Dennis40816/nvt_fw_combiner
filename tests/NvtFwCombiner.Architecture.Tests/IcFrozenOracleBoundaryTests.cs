// Copyright (c) 2026. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Prevents frozen-oracle consumers from acquiring retired loader and compiler dependencies.</summary>
public sealed class IcFrozenOracleBoundaryTests
{
    private static readonly string[] ForbiddenTypes =
    [
        "NvtFwCombiner.Profiles.V2", "BootstrapTestHost", "StandardMergeTestSupport", "AbMergeTestSupport",
        "BuiltInV2Registration", "BuiltInV2RegistrationRegistry", "BuiltInV2Bundle", "BuiltInV2BundleRegistry",
        "CtrlRamV2RouteRegistry", "V2CompositionPlanCompiler", "TrustedProfileBundleCatalog",
        "TrustedProfileBundleCatalogFactory", "ProfileBundleLoader", "ProfileBundleManifestNormalizer",
        "ProfileBundleSchemaValidator", "PrebuiltProfileCatalogLoader", "GeneralMergeV2CandidateRegistration",
        "GeneralReplaceV2Registration", "V2CompositionPlanCompileResult", "V2LogicalOutputCompileRequest",
        "V2RuntimeReferenceBankReplacePlan", "V2RuntimeReferenceReplaceCompileRequest",
        "CanonicalCompiledRouteInventory", "CanonicalDynamicRouteInventory",
    ];

    // Each consumer file has the same closed list; capture owners are deliberately
    // outside this boundary and must be removed or migrated before deleting V2.
    private static readonly string[] ConsumerFiles =
    [
        "IcRuleRouteComparisonTests.cs",
        "IcRuleOutputBytesTests.cs",
        "IcRuleOutputFixture.cs",
        "IcRuleOutputFixture.Inputs.cs",
        "IcRuleOutputBytesTests.Diagnostics.cs",
        "IcRuleOutputBytesTests.FixtureBindings.cs",
        "CanonicalRouteComparisonTests.cs",
    ];

    /// <summary>Every target test file is free of all types in the retired loader/compiler closure.</summary>
    [Fact]
    public void FrozenConsumersDoNotReferenceRetiredTypes()
    {
        Assert.All(ConsumerFiles, static file =>
        {
            string source = RepositoryBoundaryTestSupport.ReadText("tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/" + file);
            string[] found = FindForbidden(source);
            Assert.True(found.Length == 0, file + ": " + string.Join(", ", found));
        });
    }

    /// <summary>Every forbidden name is rejected by the exact same predicate used for the consumer files.</summary>
    [Fact]
    public void RetiredTypeInjectionIsRejectedForEveryForbiddenName()
    {
        Assert.All(ForbiddenTypes, static type => Assert.Equal<string>([type], FindForbidden("new " + type + "();")));
    }

    private static string[] FindForbidden(string source)
    {
        return [.. ForbiddenTypes.Where(type => Regex.IsMatch(source, @"\b" + Regex.Escape(type) + @"\b", RegexOptions.CultureInvariant))];
    }
}
