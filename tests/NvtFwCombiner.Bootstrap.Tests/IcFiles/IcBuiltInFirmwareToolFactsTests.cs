// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises the real IC selector with the declared tool bindings.</summary>
public sealed class IcBuiltInFirmwareToolFactsTests(IcBuiltInFirmwareToolsFixture fixture)
    : IClassFixture<IcBuiltInFirmwareToolsFixture>
{

    /// <summary>The older interval includes its lower edge and excludes the newer edge; no branch is guessed.</summary>
    [Theory]
    [InlineData("0.9.9", false)]
    [InlineData("1.0.0", true)]
    [InlineData("1.9.9", true)]
    [InlineData("2.0.0", false)]
    [InlineData("2.0.1", false)]
    public void VersionIntervalEdgesUseDeclaredWhen(string version, bool accepted)
    {
        (string IcId, string BindingId, ImmutableDictionary<string, IcFactValue> Facts) original = SingleRequest();
        (string IcId, string BindingId, ImmutableDictionary<string, IcFactValue> Facts) request = original with
        {
            Facts = original.Facts.SetItem("fields.common-fw-version", IcFactValue.String(version)),
        };
        IcFileResult<IcRuleSelection> result = Select(request);

        Assert.Equal(accepted, result is IcFileResult<IcRuleSelection>.Success);
        if (!accepted)
        {
            AssertSelectionRefused(result);
        }
    }

    /// <summary>The newer binding starts exactly at 2.0.0 and does not claim the older interval.</summary>
    [Theory]
    [InlineData("1.9.9", false)]
    [InlineData("2.0.0", true)]
    [InlineData("2.0.1", true)]
    [InlineData("255.255.255", true)]
    public void NewerVersionIntervalUsesItsOwnDeclaredBinding(string version, bool accepted)
    {
        (string IcId, string BindingId, ImmutableDictionary<string, IcFactValue> Facts) original = SingleRequest();
        IcFileResult<IcRuleSelection> result = Select(original with
        {
            BindingId = "nt51925-ctrlram-replace-fw200-runtime-single@nt51925-ctrlram-fw200-single-tp-work-192k",
            Facts = original.Facts.SetItem("fields.common-fw-version", IcFactValue.String(version)),
        });

        Assert.Equal(accepted, result is IcFileResult<IcRuleSelection>.Success);
        if (!accepted)
        {
            AssertSelectionRefused(result);
        }
    }

    /// <summary>A count belonging to another branch cannot reuse the explicitly selected single-chip binding.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    public void ContradictoryBranchCountIsRefused(long count)
    {
        (string IcId, string BindingId, ImmutableDictionary<string, IcFactValue> Facts) original = SingleRequest();
        IcFileResult<IcRuleSelection> result = Select(original with
        {
            Facts = original.Facts.SetItem("ic-count", IcFactValue.Integer(count)),
        });

        AssertSelectionRefused(result);
    }

    /// <summary>Unreadable Common FW metadata remains missing instead of selecting an arbitrary interval.</summary>
    [Fact]
    public void MissingVersionFactIsRefused()
    {
        (string IcId, string BindingId, ImmutableDictionary<string, IcFactValue> Facts) original = SingleRequest();

        AssertSelectionRefused(Select(original with
        {
            Facts = original.Facts.Remove("fields.common-fw-version"),
        }));
    }

    /// <summary>A missing binding is a typed selector failure, never a V2 lookup.</summary>
    [Fact]
    public void UnknownBindingIsRefused()
    {
        AssertSelectionRefused(Select(SingleRequest() with { BindingId = "unknown" }));
    }

    private static (string IcId, string BindingId, ImmutableDictionary<string, IcFactValue> Facts) SingleRequest()
    {
        return ("NT51925",
            "nt51925-ctrlram-replace-fw141-runtime-single@nt51925-ctrlram-fw141-single-tp-work-192k",
            ImmutableDictionary<string, IcFactValue>.Empty
                .Add("reference-base", IcFactValue.String("present"))
                .Add("ctrlram-source", IcFactValue.String("present"))
                .Add("reference-base.length", IcFactValue.Integer(196608))
                .Add("ic-count", IcFactValue.Integer(1))
                .Add("fields.common-fw-version", IcFactValue.String("1.0.0")));
    }

    private IcFileResult<IcRuleSelection> Select(
        (string IcId, string BindingId, ImmutableDictionary<string, IcFactValue> Facts) request)
    {
        return IcRuleSelector.Select(fixture.Catalog, request.IcId, request.BindingId, request.Facts);
    }

    private static void AssertSelectionRefused(IcFileResult<IcRuleSelection> result)
    {
        _ = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(result);
    }

}
