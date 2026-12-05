// Copyright (c) 2026. All rights reserved.

using System.Text.RegularExpressions;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Prevents reintroducing persisted script approval through a second admission path.</summary>
public sealed partial class UserScriptBoundaryTests
{
    /// <summary>No production script approval store, writer or reader may survive the single-run decision.</summary>
    [Fact]
    public void PersistedScriptApprovalHasNoProductionOwner()
    {
        (string Path, string Source)[] sources = ReadProductionSources(RepositoryPaths.FindRepositoryRoot());

        Assert.Empty(sources.Where(source => PersistedApprovalSymbol().IsMatch(source.Source)).Select(source => source.Path));
    }

    /// <summary>Negative controls detect the removed ports, store, methods and serialized grant list.</summary>
    [Theory]
    [InlineData("IUserScriptApprovalStore")]
    [InlineData("IUserScriptApprovalRepository")]
    [InlineData("UserScriptApprovalStore")]
    [InlineData("ReadApprovalAsync(hash, token)")]
    [InlineData("SetApprovalAsync(hash, true, token)")]
    [InlineData("IsApprovedAsync(hash, token)")]
    [InlineData("ApproveAsync(hash, token)")]
    [InlineData("approvedSha256")]
    public void PersistedApprovalGuardDetectsRemovedConcept(string source)
    {
        Assert.Matches(PersistedApprovalSymbol(), source);
    }

    /// <summary>Run-local consent and the legacy filename used for revision-loss detection remain permitted.</summary>
    [Theory]
    [InlineData("request.AllowedScriptHashes.Contains(hash)")]
    [InlineData("script-approvals.json")]
    [InlineData("UserScriptOutcome.RequireApproval(identity)")]
    public void PersistedApprovalGuardPermitsRunConsent(string source)
    {
        Assert.DoesNotMatch(PersistedApprovalSymbol(), source);
    }

    [GeneratedRegex(@"\b(?:I?UserScriptApproval\w*|ReadApprovalAsync|SetApprovalAsync|IsApprovedAsync|ApproveAsync|approvedSha256)\b")]
    private static partial Regex PersistedApprovalSymbol();
}
