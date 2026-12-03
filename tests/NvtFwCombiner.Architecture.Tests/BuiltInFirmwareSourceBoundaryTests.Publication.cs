// Copyright (c) 2026. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Protects captured publication projection from runtime authority and duplicate declaration comparison.</summary>
public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    /// <summary>The publication owner cannot retain a source, runtime authority, compiler instance or callback.</summary>
    [Fact]
    public void PublicationProjectionHasNoRuntimeBackReference()
    {
        string directory = Path.Combine(Root.FullName, "src", "NvtFwCombiner.Infrastructure", "Composition");
        string source = string.Join('\n', Directory.EnumerateFiles(directory, "IcBuiltInFirmwarePublication*.cs")
            .Select(path => ReadText(Path.GetRelativePath(Root.FullName, path))));

        Assert.False(ForbiddenPublicationDependency().IsMatch(source));
    }

    /// <summary>The same dependency predicate rejects source, authority, compiler and callback back references.</summary>
    [Theory]
    [InlineData("private readonly IcBuiltInFirmwareSource _source;")]
    [InlineData("private readonly IcRuntimePlanAuthority _authority;")]
    [InlineData("private readonly IcBuiltInFirmwareRouteCompilation _compiler;")]
    [InlineData("private readonly Func<Result> _read;")]
    [InlineData("private readonly Action _publish;")]
    public void PublicationProjectionRejectsRuntimeBackReferences(string source)
    {
        Assert.True(ForbiddenPublicationDependency().IsMatch(source));
    }

    /// <summary>Static binding and dynamic selection share the one complete declaration comparison.</summary>
    [Fact]
    public void DeclarationComparisonCopiesCanOnlyShrink()
    {
        Assert.True(DeclarationComparisonCountIsAllowed(ReadProductionSources()));
    }

    /// <summary>Static publication and dynamic selection share one exact route lookup.</summary>
    [Fact]
    public void ExactPublicationLookupCopiesCanOnlyShrink()
    {
        Assert.True(PublicationLookupCountIsAllowed(ReadProductionSources()));
    }

    /// <summary>A restored inline route lookup exceeds the same one-copy limit.</summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void ExactPublicationLookupRatchetRejectsAnotherCopy(int copies, bool allowed)
    {
        string source = string.Concat(Enumerable.Repeat("route.RouteId == identity.RouteId &&", copies));

        Assert.Equal(allowed, PublicationLookupCountIsAllowed(source));
    }

    /// <summary>A restored inline comparison exceeds the same one-copy limit.</summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void DeclarationComparisonRatchetRejectsAnotherCopy(int copies, bool allowed)
    {
        string source = string.Concat(Enumerable.Repeat("candidate.V2PlanFingerprint == declaration.V2PlanFingerprint", copies));

        Assert.Equal(allowed, DeclarationComparisonCountIsAllowed(source));
    }

    private static bool DeclarationComparisonCountIsAllowed(string source)
    {
        return CountOccurrences(source, "candidate.V2PlanFingerprint == declaration.V2PlanFingerprint") <= 1;
    }

    private static bool PublicationLookupCountIsAllowed(string source)
    {
        return CountOccurrences(source, "route.RouteId == identity.RouteId &&") <= 1;
    }

    [GeneratedRegex(@"\b(?:IcBuiltInFirmwareSource|IcRuntimePlanAuthority|ICanonicalDynamicCompilationAdapter|Func|Action)\b|\bIcBuiltInFirmwareRouteCompilation\s+[A-Za-z_]",
        RegexOptions.CultureInvariant)]
    private static partial Regex ForbiddenPublicationDependency();
}
