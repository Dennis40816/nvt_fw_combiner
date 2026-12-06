// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Infrastructure.RuleRun;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises v1 loading, source binding, user checks and publication together.</summary>
public sealed partial class RuleRunSavedRuleTests
{
    /// <summary>User steps can overlap restricted regions and retain warnings without inheriting TP length blocks.</summary>
    [Fact]
    public async Task SavedRuleUsesUserChecksAndRawInputs()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        IcRuleCatalog catalog = Catalog();
        IcLayout layout = catalog.Ics["ic/synthetic.yaml"].Layouts["flash"];
        IcRegion region = layout.Regions.Values.First(static item => item.Origin == "map" &&
            item.Space == CompositionAddressSpaceIds.OutputImage && (item.Access is "hidden" or "read-only"));
        _ = workspace.Write("input.bin", [0xA5]);
        string path = workspace.Write("user.yaml", Encoding.UTF8.GetBytes(Document(region.Id)));
        _ = Directory.CreateDirectory(workspace.PathFor("output"));
        IcRuleRunAdapter adapter = Adapter(catalog, workspace);
        RuleRunRequest request = new(new RuleReference.SavedFile(path), [],
            [], new RuleOutputTarget.Directory(workspace.PathFor("output")), "user.bin");
        using RuleRunService service = new(Stages(adapter, workspace), new ManualTimeProvider());

        RuleRunResult.Completed result = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(request, CancellationToken.None));

        using FileStream output = File.OpenRead(result.Receipt.OutputId);
        output.Position = region.Range.Start;
        Assert.Equal(0x22, output.ReadByte());
        Assert.Equal(32, output.Length);
        Assert.Contains(result.Report.Checks, static issue => issue.Code == "user-rule.write.overlap");
        Assert.Contains(result.Report.Checks, static issue => issue.Code == "user-rule.region.restricted-write");
        Assert.DoesNotContain(result.Report.Checks, static issue => issue.Severity == CompositionIssueSeverity.Error);
        Assert.Equal(1, Assert.Single(result.Report.Inputs).Length);
        Assert.Equal(["user-rule.region.restricted-write", "user-rule.write.overlap", "user-rule.region.restricted-write"],
            result.Report.CheckEvidence.Select(static issue => issue.Cause.Code));
        using JsonDocument json = JsonDocument.Parse(RunCliCommandHandler.Serialize(result));
        Assert.Equal(10, RunCliCommandHandler.ExitCode(result));
        JsonElement overlap = Assert.Single(json.RootElement.GetProperty("evidence").EnumerateArray(),
            static issue => issue.GetProperty("code").GetString() == "user-rule.write.overlap");
        Assert.Equal(2, overlap.GetProperty("locations").GetArrayLength());
        Assert.Equal(CompositionAddressSpaceIds.OutputImage, overlap.GetProperty("locations")[0].GetProperty("addressSpaceId").GetString());
        Assert.Equal(1, overlap.GetProperty("locations")[0].GetProperty("outputRange").GetProperty("endExclusive").GetInt64());
    }

    /// <summary>Separate loose report publication is refused before either output can be committed.</summary>
    [Fact]
    public async Task LooseReportRequestCannotLeaveOutputOnRefusal()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        IcRuleCatalog catalog = Catalog();
        IcLayout layout = catalog.Ics["ic/synthetic.yaml"].Layouts["flash"];
        IcRegion region = layout.Regions.Values.First(static item => item.Origin == "map" && item.Space == CompositionAddressSpaceIds.OutputImage);
        _ = workspace.Write("input.bin", [0xA5]);
        string path = workspace.Write("user.yaml", Encoding.UTF8.GetBytes(Document(region.Id)));
        _ = Directory.CreateDirectory(workspace.PathFor("output"));
        using RuleRunService service = new(Stages(Adapter(catalog, workspace), workspace), new ManualTimeProvider());

        RuleRunResult.Blocked result = Assert.IsType<RuleRunResult.Blocked>(await service.RunAsync(new RuleRunRequest(
            new RuleReference.SavedFile(path), [], [],
            new RuleOutputTarget.Directory(workspace.PathFor("output")), "user.bin", workspace.PathFor("report.json")), CancellationToken.None));

        Assert.Equal("rule.report.atomic-target-required", result.Code);
        Assert.Empty(Directory.EnumerateFiles(workspace.PathFor("output")));
        Assert.False(File.Exists(workspace.PathFor("report.json")));
    }

    internal static IcRuleCatalog Catalog()
    {
        SourceMark mark = new(1, 1);
        IcRegion region = new("flash", CompositionAddressSpaceIds.OutputImage, new ByteRange(0, 32),
            "image", "system", null, "hidden", null, "map", mark);
        IcInput source = new("source", "source", true, [16], 16, 16, "reject", null, "reject", 1, 1, []);
        IcLayout layout = new("flash", new IcExtent(32, null, null),
            ImmutableDictionary<string, IcRegion>.Empty.Add(region.Id, region),
            ImmutableDictionary<string, IcInput>.Empty.Add(source.Id, source), [],
            [], [], [], [], [], null, [], mark);
        IcRulePlan plan = new("merge", ExperienceIds.StandardMerge, [source.Id],
            new IcInitial(IcInitialKind.Blank, 0, null, new IcExtent(32, null, null), null, null),
            [], [], [], [], [], [], mark);
        IcNaming naming = new("output", "example.bin", false, []);
        IcRule rule = new("synthetic-base", ["SYNTHETIC-IC"],
            ImmutableDictionary<string, IcRulePlan>.Empty.Add(plan.Id, plan), ImmutableDictionary<string, IcNaming>.Empty.Add(naming.Id, naming));
        IcRuleBinding binding = new("merge-flash", ["SYNTHETIC-IC"], rule.Id,
            [new IcVariant("layout", [new IcVariantCase(new IcWhen([]), layout.Id)])],
            [new IcPlanBinding(layout.Id, plan.Id, naming.Id)], mark);
        IcFacts ic = new("ic/synthetic.yaml", ["SYNTHETIC-IC"], null,
            ImmutableDictionary<string, IcLayout>.Empty.Add(layout.Id, layout), ImmutableDictionary<string, IcRuleBinding>.Empty.Add(binding.Id, binding))
        {
            Sizes = [32],
        };
        return new IcRuleCatalog(ImmutableDictionary<string, IcFacts>.Empty.Add(ic.SourcePath, ic),
            ImmutableDictionary<string, IcRule>.Empty.Add(rule.Id, rule), []);
    }

    private static RuleRunApplicationStages Stages(IcRuleRunAdapter adapter, TempWorkspace workspace)
    {
        return new RuleRunApplicationStages(adapter, new FileContentSnapshotInspector([workspace.Root]),
            new ProtectedCompositionDestinationProvider(), new ManualTimeProvider(), new SavedRunCheckPolicy());
    }

    private static IcRuleRunAdapter Adapter(IcRuleCatalog catalog, TempWorkspace workspace)
    {
        return new IcRuleRunAdapter(catalog, SavedRuleIdHistory.Create([], [], SavedRuleScope.UserRule).Value!,
            [], new LocalFileStore(), new FileContentSnapshotInspector([workspace.Root]));
    }

    private static string Document(string region)
    {
        return $$"""
            schema-version: 1
            rule: "user-overlap"
            ic: "SYNTHETIC-IC"
            layout: "flash"
            base: "synthetic-base"
            settings: []
            inputs:
              -
                id: "source"
                file: "input.bin"
            pre: []
            steps:
              -
                kind: "fill"
                id: "first"
                to:
                  space: "output-image"
                  region: "{{region}}"
                  offset: "0x0"
                  length: "0x1"
                fill: "0x11"
                overlap: "reject"
              -
                kind: "fill"
                id: "second"
                to:
                  space: "output-image"
                  region: "{{region}}"
                  offset: "0x0"
                  length: "0x1"
                fill: "0x22"
                overlap: "reject"
            post: []
            """;
    }
}
