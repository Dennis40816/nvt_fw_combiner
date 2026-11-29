// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.IcOverrides;
using NvtFwCombiner.Profiles.IcReload;
using static NvtFwCombiner.ProfileContract.Tests.IcOverrides.IcOverrideTestData;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks loader and selector admission with synthetic declarations.</summary>
public sealed class IcPreReviewLoaderTests
{
    /// <summary>Conflicting defaults across linked plans return a located typed IC error.</summary>
    [Fact]
    public void ConflictingLinkedPlanDefaultsAreRefusedAtLoad()
    {
        IcFileSource[] sources = DefaultSources(true);

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("setting.enabled.default", error.Subject);
        Assert.Equal("rules/merge.yaml", error.SourcePath);
    }

    /// <summary>Identical defaults across linked plans retain a valid load.</summary>
    [Fact]
    public void IdenticalLinkedPlanDefaultsAreAccepted()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(DefaultSources(false)));

        Assert.Equal(2, catalog.Ics["ic/a.yaml"].Bindings["merge"].Plans.Length);
    }

    /// <summary>Counts immediately outside the declared minimum and maximum are typed refusals.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void CountOutsideTopologyIsRefused(int count)
    {
        IcRuleCatalog catalog = TopologyCatalog();

        IcFileError error = IcFileAssertions.Failure(IcRuleSelector.Select(catalog, "A", "merge",
            new Dictionary<string, IcFactValue> { ["ic-count"] = IcFactValue.Integer(count) }), IcFileErrorCode.InvalidField);

        Assert.Equal("ic-count", error.Subject);
    }

    /// <summary>Both declared count boundaries are inclusive.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void CountAtTopologyBoundaryIsAccepted(int count)
    {
        IcRuleCatalog catalog = TopologyCatalog();

        IcRuleSelection selection = IcFileAssertions.Success(IcRuleSelector.Select(catalog, "A", "merge",
            new Dictionary<string, IcFactValue> { ["ic-count"] = IcFactValue.Integer(count) }));

        Assert.Equal(IcFactValue.Integer(count), selection.Facts["ic-count"]);
    }

    /// <summary>Rule IC references constrain the ordinary selection path as well as bank-local selection.</summary>
    [Fact]
    public void RuleWithoutSelectedIcReferenceIsRefused()
    {
        IcRuleCatalog catalog = TopologyCatalog();
        catalog = catalog with { Rules = catalog.Rules.SetItem("merge", catalog.Rules["merge"] with { IcRefs = ["B"] }) };

        IcFileError error = IcFileAssertions.Failure(IcRuleSelector.Select(catalog, "A", "merge",
            new Dictionary<string, IcFactValue> { ["ic-count"] = IcFactValue.Integer(2) }), IcFileErrorCode.DanglingReference);

        Assert.Equal("merge", error.Subject);
        Assert.Equal("A", error.RelatedSubject);
    }

    /// <summary>Whitespace on either side of addend-source is a typed binder failure at the loader boundary.</summary>
    [Theory]
    [InlineData(" ", "b")]
    [InlineData("a", " ")]
    public void BlankRegionInstanceReturnsTypedLoaderError(string source, string target)
    {
        IcFileSource changed = BlankAddendRule(source, target);
        IcFileSource[] sources = [.. Sources().Select(item => item.Path == changed.Path ? changed : item)];

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("addend-source", error.Subject);
        Assert.Equal(changed.Path, error.SourcePath);
    }

    /// <summary>A rejected addend-source edit keeps the entire last-good published snapshot.</summary>
    [Fact]
    public void BlankRegionInstanceReloadKeepsPreviousSnapshot()
    {
        IcTreeSnapshot previous = Snapshot();
        IcFileSource changed = BlankAddendRule(" ", "b");

        IcTreeUpdateResult result = IcTreeReloader.Recompute(previous, [new IcUserFileChange(changed.Path, changed.Text)]);

        Assert.False(result.Succeeded);
        Assert.Same(previous, result.Snapshot);
        Assert.Equal(IcChangeIssueCode.SourceValidation, Assert.Single(result.Issues).Code);
        Assert.Equal(changed.Path, Assert.Single(result.Issues).Mark.SourcePath);
    }

    private static IcRuleCatalog TopologyCatalog()
    {
        IcFileSource[] sources = [.. Sources().Select(static item => item.Path == "ic/a.yaml"
            ? item with { Text = item.Text.Replace("sizes: [\"0x10\"]",
                "sizes: [\"0x10\"]\ntopology:\n  kind: \"numeric\"\n  min-count: 2\n  max-count: 3", StringComparison.Ordinal) }
            : item)];
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(sources));
        IcFacts ic = catalog.Ics["ic/a.yaml"];
        IcRuleBinding binding = ic.Bindings["merge"] with
        {
            Variants = [new IcVariant("default", [new IcVariantCase(new IcWhen([]), "main")])],
        };
        return catalog with { Ics = catalog.Ics.SetItem(ic.SourcePath, ic with { Bindings = ic.Bindings.SetItem(binding.Id, binding) }) };
    }

    private static IcFileSource BlankAddendRule(string source, string target)
    {
        string step = $$"""
            steps:
                  -
                    kind: "transform"
                    from:
                      space: "output-image"
                      region: "code"
                    to:
                      space: "output-image"
                      region: "code"
                    addend: 1
                    encoding: "u32le"
                    overlap: "replace-existing"
                    addend-source:
                      kind: "region-instance-delta"
                      source-region-instance: "{{source}}"
                      target-region-instance: "{{target}}"
            """;
        return new IcFileSource("rules/merge.yaml", Rule.Replace("steps: []", step, StringComparison.Ordinal));
    }

    private static IcFileSource[] DefaultSources(bool conflicting)
    {
        string ic = Block("""
            schema-version: 1
            ic: ["A"]
            sizes: ["0x10"]
            layouts:
              -
                id: "main"
                size: "0x10"
                regions: [{"id":"code","space":"output-image","start":"0x0","end":"0x10"}]
                inputs: []
                banks: []
                fields: []
                checks: []
                integrity: []
              -
                id: "alternate"
                size: "0x10"
                regions: [{"id":"code","space":"output-image","start":"0x0","end":"0x10"}]
                inputs: []
                banks: []
                fields: []
                checks: []
                integrity: []
            rules:
              -
                id: "merge"
                ic-refs: ["A"]
                rule: "merge"
                variants: [{"id":"default","cases":[{"when":[{"fact":"ic-count","kind":"equals","equals":1}],"use":"main"},{"when":[{"fact":"ic-count","kind":"equals","equals":2}],"use":"alternate"}]}]
                plan-bindings: [{"layout":"main","plan":"merge","naming-ref":"output"},{"layout":"alternate","plan":"alternate","naming-ref":"output"}]
            """);
        int plans = Rule.IndexOf("plans:", StringComparison.Ordinal) + "plans:".Length;
        string alternate = Rule[plans..].Replace("id: \"merge\"", "id: \"alternate\"", StringComparison.Ordinal);
        alternate = conflicting ? alternate.Replace("default: false", "default: true", StringComparison.Ordinal) : alternate;
        string rule = Rule.TrimEnd() + alternate;
        return [.. Sources().Select(item => item.Path == "ic/a.yaml" ? item with { Text = ic }
            : item.Path == "rules/merge.yaml" ? item with { Text = rule } : item)];
    }
}
