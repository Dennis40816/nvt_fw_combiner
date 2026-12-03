// Copyright (c) 2026. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Restricts runtime authority construction to the definition pin owner.</summary>
public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    /// <summary>The sole production constructor requires the Application-created verified definition value.</summary>
    [Fact]
    public void RuntimeAuthorityHasOnlyItsVerifiedDefinitionFactory()
    {
        string factory = ReadText("src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Runtime.Authority.cs");
        Assert.Equal(1, AuthorityConstruction().Matches(ReadProductionSources()).Count);
        Assert.True(HasPinnedAuthorityFactory(factory));
        Assert.Equal(1, CountOccurrences(ReadProductionSources(), "new VerifiedDefinition("));
        Assert.Contains("internal VerifiedDefinition(", ReadText(
            "src/NvtFwCombiner.Application/Capabilities/CanonicalDynamicRoute.DefinitionPin.cs"), StringComparison.Ordinal);
        string host = ReadText("src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Compilation.cs") +
            ReadText("src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Banks.cs") +
            ReadText("src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareRouteCompilation.PublishedPlan.cs");
        Assert.Equal(1, CountOccurrences(host, "IcPublishedPlanBinding.Admit(row, declaration, compiled.Plan"));
        Assert.DoesNotContain("IcFileResult<CompiledComposition>.Success", host, StringComparison.Ordinal);
    }

    /// <summary>Raw requests, captures and a second construction violate the same factory predicate.</summary>
    [Theory]
    [InlineData("IcRuleCompileRequest request")]
    [InlineData("IcTreeSourceIdentity capture")]
    [InlineData("CanonicalDynamicCapabilityDefinition definition")]
    public void RuntimeAuthorityRejectsUnverifiedFactoryInputs(string parameter)
    {
        string factory = ReadText("src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Runtime.Authority.cs");
        Assert.False(HasPinnedAuthorityFactory(factory.Replace(
            "CanonicalDynamicRoute.VerifiedDefinition verified", parameter, StringComparison.Ordinal)));
        Assert.False(HasPinnedAuthorityFactory(factory + "\nnew IcRuntimePlanAuthority(kind, tree, route);"));
        Assert.False(HasPinnedAuthorityFactory("new IcRuntimePlanAuthority(kind, tree, route);\n" +
            factory.Replace("new IcRuntimePlanAuthority(", "CreateUnchecked(", StringComparison.Ordinal)));
    }

    private static bool HasPinnedAuthorityFactory(string source)
    {
        int parameter = source.IndexOf("CanonicalDynamicRoute.VerifiedDefinition verified", StringComparison.Ordinal);
        MatchCollection constructions = AuthorityConstruction().Matches(source);
        return parameter >= 0 && constructions.Count == 1 && constructions[0].Index > parameter;
    }

    [GeneratedRegex(@"\bnew\s+IcRuntimePlanAuthority\s*\(|\bIcRuntimePlanAuthority\s+\w+\s*=\s*new\s*\(")]
    private static partial Regex AuthorityConstruction();
}
