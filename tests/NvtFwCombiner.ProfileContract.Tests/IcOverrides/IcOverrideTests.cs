// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.IcOverrides;
using NvtFwCombiner.Profiles.IcReload;
using static NvtFwCombiner.ProfileContract.Tests.IcOverrides.IcOverrideTestData;

namespace NvtFwCombiner.ProfileContract.Tests.IcOverrides;

/// <summary>Exercises typed user-folder overrides against the existing tree admission owner.</summary>
public sealed class IcOverrideTests
{
    /// <summary>A scalar edit changes only the named IC and records override provenance.</summary>
    [Fact]
    public void RegionScalarOverrideIsImmutableAndScopedToOneIc()
    {
        IcTreeSnapshot original = Snapshot();

        IcTreeSnapshot updated = Success(IcOverrideApplier.Apply(original, Override(RegionEntry())));

        Assert.Equal("explicit", updated.Units["A"].Facts.Layouts["main"].Regions["code"].Access);
        Assert.Equal("read-only", original.Units["A"].Facts.Layouts["main"].Regions["code"].Access);
        Assert.Same(original.Units["B"], updated.Units["B"]);
        Assert.Same(original.Units["C"], updated.Units["C"]);
        Assert.True(updated.Units["A"].IsUserModified);
        Assert.Equal(new IcValueOrigin(IcValueOriginKind.Override, "overrides/custom.yaml"),
            updated.Units["A"].ValueOrigins["ic/a.yaml#/layouts/main/regions/code/access"]);
    }

    /// <summary>Located-field edits pass back through metadata binding.</summary>
    [Fact]
    public void FieldRequiredOverrideRebindsTheLocatedField()
    {
        const string entry = """{"ic":"A","layout":"main","field":"version","property":"required","value":false,"reason":"optional metadata"}""";

        IcTreeSnapshot updated = Success(IcOverrideApplier.Apply(Snapshot(), Override(entry)));

        Assert.False(Assert.Single(updated.Units["A"].Facts.Layouts["main"].Fields).Required);
        Assert.True(Assert.Single(updated.Units["B"].Facts.Layouts["main"].Fields).Required);
    }

    /// <summary>A shared rule default is projected only into the named IC unit.</summary>
    [Fact]
    public void SettingDefaultOverrideDoesNotMutateSharedRuleOrOtherIc()
    {
        IcTreeSnapshot original = Snapshot();
        const string entry = """{"ic":"A","layout":"main","setting":"enabled","property":"default","value":true,"reason":"local setting"}""";

        IcTreeSnapshot updated = Success(IcOverrideApplier.Apply(original, Override(entry)));

        Assert.Equal(IcFactValue.Boolean(true), Assert.Single(updated.Units["A"].Catalog.Rules["merge"].Plans["merge"].Settings).Default);
        Assert.Equal(IcFactValue.Boolean(false), Assert.Single(updated.Units["B"].Catalog.Rules["merge"].Plans["merge"].Settings).Default);
        Assert.Same(original.SourceCatalog, updated.SourceCatalog);
    }

    /// <summary>Reports retain the complete stable target, typed before/after values and required reason.</summary>
    [Fact]
    public void ReportListsIdOldValueNewValueAndReason()
    {
        IcTreeSnapshot updated = Success(IcOverrideApplier.Apply(Snapshot(), Override(RegionEntry())));

        IcOverrideReportEntry entry = Assert.Single(updated.Units["A"].Overrides);

        Assert.Equal(new IcOverrideTarget("A", "main", IcOverrideTargetKind.Region, "code", "access"), entry.Target);
        Assert.Equal((YamlScalarKind.String, "read-only", YamlScalarKind.String, "explicit", "local requirement", "overrides/custom.yaml"),
            (entry.OldValue.Kind, entry.OldValue.Text, entry.NewValue.Kind, entry.NewValue.Text, entry.Reason, entry.SourcePath));
    }

    /// <summary>Unknown IC, layout, region, field and setting ids fail closed without losing last-good data.</summary>
    [Theory]
    [InlineData("\"ic\":\"A\"", "\"ic\":\"missing\"")]
    [InlineData("\"layout\":\"main\"", "\"layout\":\"missing\"")]
    [InlineData("\"region\":\"code\"", "\"region\":\"missing\"")]
    [InlineData("\"region\":\"code\"", "\"field\":\"missing\"")]
    [InlineData("\"region\":\"code\"", "\"setting\":\"missing\"")]
    public void UnknownIdsKeepTheLastGoodSnapshot(string before, string after)
    {
        ArgumentNullException.ThrowIfNull(after);
        IcTreeSnapshot original = Snapshot();
        string entry = RegionEntry().Replace(before, after, StringComparison.Ordinal)
            .Replace("\"property\":\"access\"", after.Contains("field", StringComparison.Ordinal)
                ? "\"property\":\"required\"" : after.Contains("setting", StringComparison.Ordinal)
                    ? "\"property\":\"default\"" : "\"property\":\"access\"", StringComparison.Ordinal);
        IcFileSource file = Override(entry);
        string icReference = after.Contains("\"ic\"", StringComparison.Ordinal) ? "ic: \"missing\"" : "ic: \"A\"";
        file = file with { Text = file.Text.Replace("ic: \"A\"", icReference, StringComparison.Ordinal) };

        IcTreeUpdateResult result = IcOverrideApplier.Apply(original, file);

        Assert.False(result.Succeeded);
        Assert.Same(original, result.Snapshot);
        Assert.Equal(IcChangeIssueCode.UnknownId, Assert.Single(result.Issues).Code);
    }

    /// <summary>String/integer/boolean kinds are never coerced.</summary>
    [Fact]
    public void WrongTypeIsRefused()
    {
        IcTreeSnapshot original = Snapshot();

        IcTreeUpdateResult result = IcOverrideApplier.Apply(original, Override(RegionEntry(value: "17")));

        Assert.Equal(IcChangeIssueCode.WrongType, Assert.Single(result.Issues).Code);
        Assert.Same(original, result.Snapshot);
    }

    /// <summary>Every entry must carry a nonblank reason.</summary>
    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"  \"")]
    public void BlankReasonIsRefused(string reason)
    {
        IcTreeUpdateResult result = IcOverrideApplier.Apply(Snapshot(), Override(RegionEntry(reason: reason)));

        Assert.False(result.Succeeded);
        Assert.Equal(IcChangeIssueCode.MissingReason, Assert.Single(result.Issues).Code);
    }

    /// <summary>A missing reason is a typed error rather than an implicit justification.</summary>
    [Fact]
    public void MissingReasonIsRefused()
    {
        string entry = RegionEntry().Replace(",\"reason\":\"local requirement\"", "", StringComparison.Ordinal);

        IcTreeUpdateResult result = IcOverrideApplier.Apply(Snapshot(), Override(entry));

        Assert.Equal(IcChangeIssueCode.MissingReason, Assert.Single(result.Issues).Code);
    }

    /// <summary>Base drift produces a notice and applies no override bytes or values.</summary>
    [Fact]
    public void ChangedBaseIsNotAppliedUntilExplicitlyRestamped()
    {
        IcTreeSnapshot original = Snapshot();
        string staleHash = new('b', 64);

        IcTreeUpdateResult result = IcOverrideApplier.Apply(original, Override(RegionEntry(), staleHash));
        IcTreeSnapshot updated = Success(result);
        IcChangeIssue notice = Assert.Single(result.Issues);

        Assert.Equal(IcChangeIssueCode.BaseChanged, notice.Code);
        Assert.Equal((staleHash, BaseHash), (notice.ExpectedBase, notice.ActualBase));
        Assert.Same(original.Units["A"].Facts, updated.Units["A"].Facts);
        Assert.Empty(updated.Units["A"].Overrides);
        Assert.False(updated.Units["A"].IsUserModified);
    }

    /// <summary>Unsupported versions require explicit adjacent migrations.</summary>
    [Theory]
    [InlineData("0")]
    [InlineData("2")]
    [InlineData("\"1\"")]
    public void UnsupportedVersionIsRefused(string version)
    {
        IcFileSource file = Override(RegionEntry());
        file = file with { Text = file.Text.Replace("schema-version: 1", "schema-version: " + version, StringComparison.Ordinal) };

        IcTreeUpdateResult result = IcOverrideApplier.Apply(Snapshot(), file);

        Assert.Equal(IcChangeIssueCode.UnsupportedSchemaVersion, Assert.Single(result.Issues).Code);
    }

    /// <summary>Wildcards and whole-object writes do not enter the scalar replacement path.</summary>
    [Theory]
    [InlineData("*")]
    [InlineData("code?")]
    [InlineData("[code]")]
    public void WildcardIdsAreRefused(string id)
    {
        IcTreeUpdateResult result = IcOverrideApplier.Apply(Snapshot(), Override(RegionEntry(id)));

        Assert.False(result.Succeeded);
        Assert.Equal(IcChangeIssueCode.SourceValidation, Assert.Single(result.Issues).Code);
    }

    /// <summary>Replacing a whole region is refused by the schema.</summary>
    [Fact]
    public void WholeRegionReplacementIsRefused()
    {
        IcTreeUpdateResult result = IcOverrideApplier.Apply(Snapshot(), Override(RegionEntry(value: "{\"start\":\"0x0\",\"end\":\"0x8\"}")));

        Assert.False(result.Succeeded);
    }

    /// <summary>Overrides cannot be packed as built-ins or bypass user-folder source admission.</summary>
    [Fact]
    public void BuiltInOverrideIsRefused()
    {
        IcTreeUpdateResult result = IcTreeReloader.Create([.. Sources(), Override(RegionEntry())], [], Bases);

        Assert.False(result.Succeeded);
        Assert.Null(result.Snapshot);
        Assert.Equal(IcChangeIssueCode.OverrideOutsideUserFolder, Assert.Single(result.Issues).Code);
    }

    /// <summary>Two files cannot silently override the same stable property in filename order.</summary>
    [Fact]
    public void DuplicateTargetsAcrossFilesAreRefused()
    {
        IcTreeSnapshot original = Snapshot(Override(RegionEntry()));

        IcTreeUpdateResult result = IcOverrideApplier.Apply(original, Override(RegionEntry(), path: "overrides/duplicate.yaml"));

        Assert.False(result.Succeeded);
        Assert.Same(original, result.Snapshot);
        Assert.Equal(IcChangeIssueCode.DuplicateTarget, Assert.Single(result.Issues).Code);
    }

    /// <summary>A stale base blocks every entry in its file, including entries with current bases.</summary>
    [Fact]
    public void OneChangedBaseBlocksTheWholeOverrideFile()
    {
        IcTreeSnapshot original = Snapshot();
        string entryB = RegionEntry().Replace("\"ic\":\"A\"", "\"ic\":\"B\"", StringComparison.Ordinal);
        IcFileSource file = Override(entryB + "," + RegionEntry());
        string stale = new('b', 64);
        file = file with
        {
            Text = file.Text.Replace("base:\n", "base:\n  -\n    ic: \"B\"\n    sha256: \"" + stale + "\"\n", StringComparison.Ordinal),
        };

        IcTreeUpdateResult result = IcOverrideApplier.Apply(original, file);
        IcTreeSnapshot updated = Success(result);

        Assert.Equal("B", Assert.Single(result.Issues).Subject);
        Assert.Equal("read-only", updated.Units["A"].Facts.Layouts["main"].Regions["code"].Access);
        Assert.Equal("read-only", updated.Units["B"].Facts.Layouts["main"].Regions["code"].Access);
        Assert.Empty(updated.Units["A"].Overrides);
        Assert.Empty(updated.Units["B"].Overrides);
    }

    /// <summary>A multi-id source retains a separate effective catalog for each stable IC id.</summary>
    [Fact]
    public void OverrideDoesNotLeakAcrossIdsInOneSourceFile()
    {
        IcFileSource[] sources = [.. Sources().Select(source => source.Path == "ic/a.yaml"
            ? source with { Text = source.Text.Replace("ic: [\"A\"]", "ic: [\"A\", \"A2\"]", StringComparison.Ordinal) } : source)];
        IcTreeSnapshot original = Success(IcTreeReloader.Create(sources, [], Bases));

        IcTreeSnapshot updated = Success(IcOverrideApplier.Apply(original, Override(RegionEntry())));

        Assert.Equal<string>(["A"], updated.Units["A"].Facts.IcIds);
        Assert.Equal<string>(["A2"], updated.Units["A2"].Facts.IcIds);
        Assert.Equal("explicit", updated.Units["A"].Facts.Layouts["main"].Regions["code"].Access);
        Assert.Equal("read-only", updated.Units["A2"].Facts.Layouts["main"].Regions["code"].Access);
        Assert.False(updated.Units["A2"].IsUserModified);
    }

    /// <summary>Addressed range edits are checked again by the canonical half-open range owner.</summary>
    [Fact]
    public void EmptyRangeOverrideKeepsTheLastGoodSnapshot()
    {
        IcTreeSnapshot original = Snapshot();
        const string entry = """{"ic":"A","layout":"main","region":"code","property":"end","value":"0x0","reason":"invalid boundary"}""";

        IcTreeUpdateResult result = IcOverrideApplier.Apply(original, Override(entry));

        Assert.False(result.Succeeded);
        Assert.Same(original, result.Snapshot);
        Assert.Equal(IcFileErrorCode.EmptyRange, Assert.Single(result.Issues).SourceError?.Code);
    }

}
