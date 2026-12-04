// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Reflection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks typed property refusals without hiding contract differences or unexpected failures.</summary>
public sealed class IcContractStructuralComparerTests
{
    /// <summary>Both structural comparison entry points retain the refusal code, message and parameter.</summary>
    [Theory]
    [InlineData("same")]
    [InlineData("code")]
    [InlineData("message")]
    [InlineData("parameter")]
    [InlineData("value")]
    public void TypedGetterRefusalsCompareEveryPublicFact(string change)
    {
        ArgumentNullException.ThrowIfNull(change);
        PropertyValue expected = new(new CompilationContextRefusalException("context.missing", "Missing authority.", nameof(change)));
        PropertyValue actual = new(change == "value" ? null : new CompilationContextRefusalException(
            change == "code" ? "context.other" : "context.missing",
            change == "message" ? "Different authority." : "Missing authority.",
            change == "parameter" ? "other" : nameof(change)));

        List<PlanDifference> differences = IcContractStructuralComparer.AllDifferences(expected, actual, "Contract");
        PlanDifference? first = IcContractStructuralComparer.FirstDifference(expected, actual, "Contract");

        Assert.Equal(change == "same", differences.Count == 0);
        Assert.Equal(change == "same", first is null);
    }

    /// <summary>An ordinary argument error is a broken getter, rather than an admitted context refusal.</summary>
    [Fact]
    public void UnexpectedGetterErrorsStillFailTheComparison()
    {
        PropertyValue broken = new(new ArgumentException("Broken getter."));

        _ = Assert.Throws<TargetInvocationException>(() => IcContractStructuralComparer.AllDifferences(broken, broken, "Contract"));
        _ = Assert.Throws<TargetInvocationException>(() => IcContractStructuralComparer.FirstDifference(broken, broken, "Contract"));
    }

    private sealed class PropertyValue(Exception? refusal)
    {
        public int Value => refusal is null ? 1 : throw refusal;
    }
}
