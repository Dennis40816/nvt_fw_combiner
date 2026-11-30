// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.IcOverrides;
using NvtFwCombiner.Profiles.IcReload;
using static NvtFwCombiner.ProfileContract.Tests.IcOverrides.IcOverrideTestData;

namespace NvtFwCombiner.ProfileContract.Tests.IcOverrides;

/// <summary>Verifies partial source recomputation, atomic publication and last-good retention.</summary>
public sealed partial class IcPartialReloadTests
{
    /// <summary>A malformed source preserves the complete previous published state.</summary>
    [Fact]
    public void BadFileKeepsTheLastGoodSnapshot()
    {
        IcTreeSnapshot original = Snapshot();

        IcTreeUpdateResult result = IcTreeReloader.Recompute(original, [new IcUserFileChange("ic/a.yaml", "\tic: broken")]);

        Assert.False(result.Succeeded);
        Assert.Same(original, result.Snapshot);
        Assert.Equal("ic/a.yaml", Assert.Single(result.Issues).Mark.SourcePath);
        Assert.Empty(result.RecomputedIcPaths);
    }

    /// <summary>One IC edit parses and recomputes exactly one IC and keeps other unit identities.</summary>
    [Fact]
    public void OneIcFileEditRecomputesOnlyThatIc()
    {
        IcTreeSnapshot original = Snapshot();
        string changed = Ic("A", true).Replace("size: \"0x10\"", "size: \"0x20\"", StringComparison.Ordinal);

        IcTreeUpdateResult result = IcTreeReloader.Recompute(original, [new IcUserFileChange("ic/a.yaml", changed)]);
        IcTreeSnapshot updated = Success(result);

        Assert.Equal<string>(["ic/a.yaml"], result.RecomputedIcPaths);
        Assert.Equal<string>(["ic/a.yaml"], result.ParsedSourcePaths);
        Assert.Equal(0x20L, updated.Units["A"].Facts.Layouts["main"].Size.Length);
        Assert.Same(original.Units["B"], updated.Units["B"]);
        Assert.Same(original.Units["C"], updated.Units["C"]);
    }

    /// <summary>A definition edit recomputes its transitive part users and no other IC.</summary>
    [Fact]
    public void SharedDefinitionEditRecomputesExactlyItsUsers()
    {
        IcTreeSnapshot original = Snapshot();
        string changed = Definition.Replace("u8", "u16le", StringComparison.Ordinal);

        IcTreeUpdateResult result = IcTreeReloader.Recompute(original, [new IcUserFileChange("definitions/word.yaml", changed)]);
        IcTreeSnapshot updated = Success(result);

        Assert.Equal<string>(["ic/a.yaml", "ic/b.yaml"], result.RecomputedIcPaths);
        Assert.Equal<string>(["definitions/word.yaml"], result.ParsedSourcePaths);
        Assert.NotSame(original.Units["A"], updated.Units["A"]);
        Assert.NotSame(original.Units["B"], updated.Units["B"]);
        Assert.Same(original.Units["C"], updated.Units["C"]);
        Assert.True(updated.Units["A"].IsUserModified);
        Assert.Equal(new IcValueOrigin(IcValueOriginKind.UserFile, "definitions/word.yaml"),
            updated.Units["A"].ValueOrigins["definitions/word.yaml#/decoder"]);
        Assert.Equal("u16le", IcDocument.Text(Assert.Single(updated.Units["A"].Facts.Layouts["main"].Fields).Resolved.Declaration, "decoder"));
    }

    /// <summary>A part edit preserves unrelated ICs and updates both direct users.</summary>
    [Fact]
    public void SharedPartEditRecomputesExactlyItsUsers()
    {
        IcTreeSnapshot original = Snapshot();
        string changed = Part.Replace("access: \"read-only\"", "access: \"explicit\"", StringComparison.Ordinal);

        IcTreeUpdateResult result = IcTreeReloader.Recompute(original, [new IcUserFileChange("parts/common.yaml", changed)]);
        IcTreeSnapshot updated = Success(result);

        Assert.Equal<string>(["ic/a.yaml", "ic/b.yaml"], result.RecomputedIcPaths);
        Assert.Equal("explicit", updated.Units["A"].Facts.Layouts["main"].Regions["code"].Access);
        Assert.Equal("explicit", updated.Units["B"].Facts.Layouts["main"].Regions["code"].Access);
        Assert.Same(original.Units["C"], updated.Units["C"]);
    }

    /// <summary>A user shadow remains user-sourced even if it currently equals packed content.</summary>
    [Fact]
    public void IdenticalUserFileCannotClaimBuiltInProvenance()
    {
        IcTreeSnapshot original = Snapshot();

        IcTreeSnapshot updated = Success(IcTreeReloader.Recompute(original,
            [new IcUserFileChange("ic/a.yaml", Ic("A", true))]));

        Assert.True(updated.Units["A"].IsUserModified);
        Assert.False(updated.Units["B"].IsUserModified);
        Assert.Equal(new IcValueOrigin(IcValueOriginKind.UserFile, "ic/a.yaml"),
            updated.Units["A"].ValueOrigins["ic/a.yaml#/layouts/main/size"]);
    }

    /// <summary>Deleting a user shadow restores the packed source through the same loader.</summary>
    [Fact]
    public void RemovingUserShadowRestoresPackedSource()
    {
        string changed = Ic("A", true).Replace("size: \"0x10\"", "size: \"0x20\"", StringComparison.Ordinal);
        IcTreeSnapshot original = Snapshot(new IcFileSource("ic/a.yaml", changed));

        IcTreeSnapshot restored = Success(IcTreeReloader.Recompute(original, [new IcUserFileChange("ic/a.yaml", null)]));

        Assert.Equal(0x10L, restored.Units["A"].Facts.Layouts["main"].Size.Length);
        Assert.False(restored.Units["A"].IsUserModified);
        Assert.Same(original.Units["B"], restored.Units["B"]);
    }

    /// <summary>A failed override edit retains previous effective values and its complete report.</summary>
    [Fact]
    public void InvalidOverrideEditRetainsTheLastGoodOverride()
    {
        IcTreeSnapshot original = Snapshot(Override(RegionEntry()));

        IcTreeUpdateResult result = IcOverrideApplier.Apply(original, Override(RegionEntry(value: "42")));

        Assert.False(result.Succeeded);
        Assert.Same(original, result.Snapshot);
        Assert.Equal("explicit", Assert.IsType<IcTreeSnapshot>(result.Snapshot).Units["A"].Facts.Layouts["main"].Regions["code"].Access);
        _ = Assert.Single(original.Units["A"].Overrides);
    }

    /// <summary>Deleting an override restores only the affected unit's source values.</summary>
    [Fact]
    public void RemovingOverrideRecomputesItsPreviousUsers()
    {
        IcTreeSnapshot original = Snapshot(Override(RegionEntry()));

        IcTreeUpdateResult result = IcTreeReloader.Recompute(original, [new IcUserFileChange("overrides/custom.yaml", null)]);
        IcTreeSnapshot updated = Success(result);

        Assert.Equal<string>(["ic/a.yaml"], result.RecomputedIcPaths);
        Assert.Equal("read-only", updated.Units["A"].Facts.Layouts["main"].Regions["code"].Access);
        Assert.Empty(updated.Units["A"].Overrides);
        Assert.Same(original.Units["B"], updated.Units["B"]);
    }

    /// <summary>A bad member of a batch prevents publication of every otherwise-valid member.</summary>
    [Fact]
    public void ReloadBatchPublishesAtomically()
    {
        IcTreeSnapshot original = Snapshot();
        string changed = Ic("A", true).Replace("size: \"0x10\"", "size: \"0x20\"", StringComparison.Ordinal);

        IcTreeUpdateResult result = IcTreeReloader.Recompute(original,
            [new IcUserFileChange("ic/a.yaml", changed), new IcUserFileChange("parts/common.yaml", "part: []")]);

        Assert.False(result.Succeeded);
        Assert.Same(original, result.Snapshot);
        Assert.Equal(0x10L, original.Units["A"].Facts.Layouts["main"].Size.Length);
    }

    /// <summary>Unknown or escaping paths are rejected by existing source admission.</summary>
    [Theory]
    [InlineData("../ic/a.yaml")]
    [InlineData("ic/./a.yaml")]
    [InlineData("/ic/a.yaml")]
    public void InvalidPathsKeepThePreviousSnapshot(string path)
    {
        IcTreeSnapshot original = Snapshot();

        IcTreeUpdateResult result = IcTreeReloader.Recompute(original, [new IcUserFileChange(path, Ic("A", true))]);

        Assert.False(result.Succeeded);
        Assert.Same(original, result.Snapshot);
    }

    /// <summary>User files cannot widen the schema that admits their own data.</summary>
    [Fact]
    public void UserSchemaReplacementIsRefused()
    {
        IcTreeSnapshot original = Snapshot();

        IcTreeUpdateResult result = IcTreeReloader.Recompute(original, [new IcUserFileChange("schema/ic.schema.json", "true")]);

        Assert.Equal(IcChangeIssueCode.UserSchemaForbidden, Assert.Single(result.Issues).Code);
        Assert.Same(original, result.Snapshot);
    }

    /// <summary>Repeated notifications with identical content do not parse or recompute anything.</summary>
    [Fact]
    public void UnchangedUserFileReturnsTheSameSnapshot()
    {
        IcFileSource file = new("ic/a.yaml", Ic("A", true));
        IcTreeSnapshot original = Snapshot(file);

        IcTreeUpdateResult result = IcTreeReloader.Recompute(original, [new IcUserFileChange(file.Path, file.Text)]);

        Assert.Same(original, result.Snapshot);
        Assert.Empty(result.RecomputedIcPaths);
        Assert.Empty(result.ParsedSourcePaths);
    }

    /// <summary>Removing a dependency edge prevents later definition edits from recomputing former users.</summary>
    [Fact]
    public void ChangedDependencyEdgesReplaceThePreviousGraph()
    {
        IcTreeSnapshot original = Snapshot();
        IcTreeSnapshot detached = Success(IcTreeReloader.Recompute(original,
            [new IcUserFileChange("ic/a.yaml", Ic("A", false))]));

        IcTreeUpdateResult result = IcTreeReloader.Recompute(detached,
            [new IcUserFileChange("definitions/word.yaml", Definition.Replace("u8", "u16le", StringComparison.Ordinal))]);
        IcTreeSnapshot updated = Success(result);

        Assert.Equal<string>(["ic/b.yaml"], result.RecomputedIcPaths);
        Assert.Same(detached.Units["A"], updated.Units["A"]);
        Assert.Same(detached.Units["C"], updated.Units["C"]);
    }

    /// <summary>Unused user parts cannot retain dangling definitions until a later IC happens to use them.</summary>
    [Fact]
    public void UnusedPartWithUnknownDefinitionKeepsTheLastGoodSnapshot()
    {
        IcTreeSnapshot original = Snapshot();
        string part = Part.Replace("part: \"common\"", "part: \"unused\"", StringComparison.Ordinal)
            .Replace("definition: \"word\"", "definition: \"missing\"", StringComparison.Ordinal);

        IcTreeUpdateResult result = IcTreeReloader.Recompute(original, [new IcUserFileChange("parts/unused.yaml", part)]);

        Assert.False(result.Succeeded);
        Assert.Same(original, result.Snapshot);
        Assert.Equal(IcFileErrorCode.DanglingReference, Assert.Single(result.Issues).SourceError?.Code);
    }

}
