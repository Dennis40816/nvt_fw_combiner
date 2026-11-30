// Copyright (c) 2026. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>One admitted fictional catalog shared by the real editor adapter tests.</summary>
public sealed class SavedRuleStepFixture
{
    /// <summary>Loads the canonical schemas and a neutral IC through the existing tree loader.</summary>
    public SavedRuleStepFixture()
    {
        string root = RepositoryPaths.FromRepositoryRoot("profiles", "ic-files");
        IcFileSource[] schemas = [.. Directory.EnumerateFiles(Path.Combine(root, "schema"), "*.json")
            .Where(static path => !Path.GetFileName(path).Equals("override.schema.json", StringComparison.Ordinal))
            .Select(path => Source(root, path))];
        Catalog = Assert.IsType<IcFileResult<IcRuleCatalog>.Success>(IcFileTreeLoader.Load(
            [.. schemas, new IcFileSource("ic/demo.yaml", IcText),
                new IcFileSource("rules/merge-demo.yaml", Rule("merge-demo", "general-merge", "blank")),
                new IcFileSource("rules/replace-demo.yaml", Rule("replace-demo", "general-replace", "clone"))])).Value;
        History = Assert.IsType<SavedRuleIdHistory>(SavedRuleIdHistory.Create([], [], SavedRuleScope.UserRule).Value);
    }

    internal IcRuleCatalog Catalog { get; }
    internal SavedRuleIdHistory History { get; }

    internal ISavedRuleFileService Create(ISavedRuleFileStorage storage)
    {
        return new SavedRuleDocumentLifecycleUseCase(storage, new SavedRuleStepCodec(Catalog, History, []));
    }

    internal ISavedRuleFileService Create(TempWorkspace workspace)
    {
        return Create(new SavedRuleDocumentStorage([workspace.Root], []));
    }

    internal ISavedRuleFileService Create(TempWorkspace workspace, IcLayout layout)
    {
        IcFacts ic = Catalog.Ics["ic/demo.yaml"];
        IcRuleCatalog catalog = Catalog with
        {
            Ics = Catalog.Ics.SetItem(ic.SourcePath, ic with { Layouts = ic.Layouts.SetItem(layout.Id, layout) }),
        };
        return new SavedRuleDocumentLifecycleUseCase(new SavedRuleDocumentStorage([workspace.Root], []),
            new SavedRuleStepCodec(catalog, History, []));
    }

    internal static string Document(int count = 2, string baseRule = "merge-demo")
    {
        return "schema-version: 1\nrule: \"user-demo\"\nic: \"DEMO-IC\"\nlayout: \"flash\"\nbase: \"" +
            baseRule + "\"\ninputs: []\npre: []\n" + (count == 0 ? "steps: []\n" : "steps:\n" +
                string.Concat(Enumerable.Range(0, count).Select(Step))) + "post: []\n";
    }

    internal static SavedRuleFileSession Success(SavedRuleFileResult result)
    {
        Assert.Equal(SavedRuleFileStatus.Success, result.Status);
        return Assert.IsType<SavedRuleFileSession>(result.Session);
    }

    private static IcFileSource Source(string root, string path)
    {
        using StreamReader reader = File.OpenText(path);
        return new IcFileSource(Path.GetRelativePath(root, path).Replace('\\', '/'), reader.ReadToEnd());
    }

    private static string Step(int index)
    {
        return "  -\n    kind: \"fill\"\n    id: \"step-" + index.ToString(CultureInfo.InvariantCulture) +
            "\"\n    to:\n      space: \"output-image\"\n      region: \"flash\"\n      offset: \"0x" +
            (index * 16).ToString("x", CultureInfo.InvariantCulture) +
            "\"\n      length: \"0x10\"\n    fill: \"0xff\"\n    overlap: \"reject\"\n";
    }

    private static string Rule(string id, string kind, string initial)
    {
        return "schema-version: 1\nrule: \"" + id + "\"\nic-refs: [\"DEMO-IC\"]\nnaming:\n  -\n" +
            "    id: \"output\"\n    template: \"example.bin\"\n    locked: false\n    tokens: []\nplans:\n  -\n" +
            "    id: \"main\"\n    kind: \"" + kind + "\"\n    uses-inputs: [\"source\"]\n    initial:\n" +
            "      kind: \"" + initial + "\"\n" + (initial == "blank"
                ? "      fill: \"0x0\"\n      length: \"0x4000\"\n"
                : "      input: \"source\"\n") +
            "    settings:\n      -\n        id: \"enable-patch\"\n        type: \"boolean\"\n        default: true\n" +
            "    option-defaults: []\n    user-mappings: []\n    pre: []\n    steps: []\n    post: []\n";
    }

    private const string IcText = """
        schema-version: 1
        ic: ["DEMO-IC"]
        sizes: ["0x4000"]
        layouts:
          -
            id: "flash"
            size: "0x4000"
            regions:
              -
                id: "flash"
                space: "output-image"
                start: "0x0"
                end: "0x4000"
                access: "explicit"
            inputs:
              -
                id: "source"
                kind: "source"
                required: true
                min-length: "0x1"
                max-length: "0x4000"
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
                      kind: "present"
                    use: "flash"
            plan-bindings:
              -
                layout: "flash"
                plan: "main"
                naming-ref: "output"
          -
            id: "replace-flash"
            ic-refs: ["DEMO-IC"]
            rule: "replace-demo"
            variants:
              -
                id: "layout"
                cases:
                  -
                    when:
                      fact: "setting.enable-patch"
                      kind: "present"
                    use: "flash"
            plan-bindings:
              -
                layout: "flash"
                plan: "main"
                naming-ref: "output"
        """;
}
