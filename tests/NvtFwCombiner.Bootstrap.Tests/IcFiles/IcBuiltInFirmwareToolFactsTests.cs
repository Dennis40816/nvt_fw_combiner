// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises the real IC selector and range owner through the source's diagnostic projection.</summary>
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
        BuiltInFirmwareToolRequest original = SingleRequest();
        BuiltInFirmwareToolRequest request = original with
        {
            Facts = original.Facts.SetItem("fields.common-fw-version", IcFactValue.String(version)),
        };
        BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts> result = fixture.Ic.ReadToolFacts(request);

        Assert.Equal(accepted, result is BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts>.Available);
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
        BuiltInFirmwareToolRequest original = SingleRequest();
        BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts> result = fixture.Ic.ReadToolFacts(original with
        {
            BindingId = "nt51925-ctrlram-replace-fw200-runtime-single@nt51925-ctrlram-fw200-single-tp-work-192k",
            Facts = original.Facts.SetItem("fields.common-fw-version", IcFactValue.String(version)),
        });

        Assert.Equal(accepted, result is BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts>.Available);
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
        BuiltInFirmwareToolRequest original = SingleRequest();
        BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts> result = fixture.Ic.ReadToolFacts(original with
        {
            Facts = original.Facts.SetItem("ic-count", IcFactValue.Integer(count)),
        });

        AssertSelectionRefused(result);
    }

    /// <summary>Unreadable Common FW metadata remains missing instead of selecting an arbitrary interval.</summary>
    [Fact]
    public void MissingVersionFactIsRefused()
    {
        BuiltInFirmwareToolRequest original = SingleRequest();

        AssertSelectionRefused(fixture.Ic.ReadToolFacts(original with
        {
            Facts = original.Facts.Remove("fields.common-fw-version"),
        }));
    }

    /// <summary>A missing binding is a typed selector failure, never a V2 lookup.</summary>
    [Fact]
    public void UnknownBindingIsRefused()
    {
        AssertSelectionRefused(fixture.Ic.ReadToolFacts(SingleRequest() with { BindingId = "unknown" }));
    }

    private static BuiltInFirmwareToolRequest SingleRequest()
    {
        return new BuiltInFirmwareToolRequest("NT51925",
            "nt51925-ctrlram-replace-fw141-runtime-single@nt51925-ctrlram-fw141-single-tp-work-192k",
            ImmutableDictionary<string, IcFactValue>.Empty
                .Add("reference-base", IcFactValue.String("present"))
                .Add("ctrlram-source", IcFactValue.String("present"))
                .Add("reference-base.length", IcFactValue.Integer(196608))
                .Add("ic-count", IcFactValue.Integer(1))
                .Add("fields.common-fw-version", IcFactValue.String("1.0.0")));
    }

    private static void AssertSelectionRefused(BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts> result)
    {
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts>.Refused>(result).Refusal;
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.SelectionRejected, refusal.Kind);
        Assert.NotNull(refusal.IcError);
        Assert.Null(refusal.CaptureRefusal);
        Assert.Empty(refusal.CompilationIssues);
        _ = Assert.Throws<InvalidDataException>(result.Require);
    }

}
