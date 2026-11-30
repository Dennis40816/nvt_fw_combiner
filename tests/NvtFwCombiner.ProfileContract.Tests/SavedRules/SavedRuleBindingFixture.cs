using System.Collections.Immutable;
using NvtFwCombiner.ProfileContract.Tests.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;
using static NvtFwCombiner.ProfileContract.Tests.SavedRules.SavedRuleReaderTests;

namespace NvtFwCombiner.ProfileContract.Tests.SavedRules;

/// <summary>Loads a fictional IC through the real source-tree loader once per binding test class.</summary>
public sealed class SavedRuleBindingFixture
{
    /// <summary>Creates immutable declarations using the existing canonical IC schemas.</summary>
    public SavedRuleBindingFixture()
    {
        Sources = [.. IcFileTreeLoaderTests.Snapshot().Where(static source => source.Path.StartsWith("schema/", StringComparison.Ordinal)),
            new IcFileSource("ic/demo.yaml", IcText), new IcFileSource("rules/merge-demo.yaml", RuleText)];
        Catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(Sources));
        History = Success(SavedRuleIdHistory.Create([], [], SavedRuleScope.UserRule));
    }

    internal ImmutableArray<IcFileSource> Sources { get; }

    internal IcRuleCatalog Catalog { get; }

    internal SavedRuleIdHistory History { get; }

    private const string IcText = """
        schema-version: 1
        ic: ["DEMO-IC"]
        sizes: ["0x20"]
        layouts:
          -
            id: "flash"
            size: "0x20"
            regions:
              -
                id: "flash"
                space: "output-image"
                start: "0x0"
                end: "0x20"
                access: "explicit"
            inputs:
              -
                id: "source"
                kind: "source"
                required: true
                min-length: "0x1"
                max-length: "0x20"
                too-short: "reject"
                too-long: "reject"
                count:
                  min: 1
                  max: 1
            banks: []
            integrity: []
            fields: []
            checks: []
        rules:
          -
            id: "merge-flash"
            ic-refs: ["DEMO-IC"]
            rule: "merge-demo"
            variants:
              -
                id: "layout"
                cases:
                  -
                    when:
                      fact: "setting.enable-patch"
                      kind: "equals"
                      equals: true
                    use: "flash"
            plan-bindings:
              -
                layout: "flash"
                plan: "merge"
                naming-ref: "output"
        """;

    private const string RuleText = """
        schema-version: 1
        rule: "merge-demo"
        ic-refs: ["DEMO-IC"]
        naming:
          -
            id: "output"
            template: "example.bin"
            locked: false
            tokens: []
        plans:
          -
            id: "merge"
            kind: "standard-merge"
            uses-inputs: ["source"]
            initial:
              kind: "blank"
              fill: "0x0"
              length: "0x20"
            settings:
              -
                id: "enable-patch"
                type: "boolean"
                default: true
            option-defaults: []
            user-mappings: []
            pre: []
            steps: []
            post: []
        """;
}
