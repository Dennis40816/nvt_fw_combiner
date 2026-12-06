// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.RuleRun;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

public sealed partial class RuleRunSavedRuleTests
{
    /// <summary>Saved settings and request overrides resolve the complete initializer before compilation.</summary>
    [Theory]
    [InlineData(null, null, 0)]
    [InlineData(165, null, 165)]
    [InlineData(255, null, 255)]
    [InlineData(165, 90, 90)]
    public async Task SavedFillResolvesInitializer(int? savedFill, int? requestedFill, byte expectedFill)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        _ = workspace.Write("input.bin", [0xA5]);
        string path = workspace.Write("user.yaml", Encoding.UTF8.GetBytes(FillDocument(savedFill)));
        ImmutableDictionary<string, RuleValue> options = requestedFill is { } fill
            ? ImmutableDictionary<string, RuleValue>.Empty.Add("requested-fill-byte", new RuleValue.Number(fill)) : [];
        IcRuleCatalog catalog = FillCatalog();
        IcRuleRunAdapter adapter = Adapter(catalog, workspace);
        RuleRunRequest request = new(new RuleReference.SavedFile(path), [], options);
        RuleRunSourceResult<RuleRunDeclaration> resolved = await adapter.ResolveAsync(request, TestContext.Current.CancellationToken);
        Assert.Null(resolved.Code);
        RuleRunDeclaration declaration = Assert.IsType<RuleRunDeclaration>(resolved.Value);
        RuleRunSourceResult<ImmutableDictionary<string, RuleRunSnapshot>> bound = await adapter.BindAsync(
            request, declaration, TestContext.Current.CancellationToken);
        Assert.Null(bound.Code);
        ImmutableDictionary<string, RuleRunSnapshot> inputs = Assert.IsType<ImmutableDictionary<string, RuleRunSnapshot>>(bound.Value);

        RuleRunSourceResult<RuleRunPreparation> prepared = await adapter.PrepareAsync(
            request, declaration, inputs, TestContext.Current.CancellationToken);

        Assert.Null(prepared.Code);
        IcRunHandle handle = Assert.IsType<IcRunHandle>(Assert.IsType<RuleRunPreparation>(prepared.Value).Handle);
        Assert.Equal(IcFactValue.Integer(expectedFill), handle.Selection.Facts["setting.requested-fill-byte"]);
        Assert.Equal(catalog.Rules["synthetic-base"].Plans["merge"].Initial with { Fill = expectedFill }, handle.Selection.Plan.Initial);
    }

    /// <summary>Invalid request fill values return a typed refusal and publish no output.</summary>
    [Theory]
    [InlineData(-1, false)]
    [InlineData(256, false)]
    [InlineData(0, true)]
    public async Task IllegalFillCannotPublishOutput(int fill, bool wrongKind)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        _ = workspace.Write("input.bin", [0xA5]);
        string path = workspace.Write("user.yaml", Encoding.UTF8.GetBytes(FillDocument(165)));
        _ = Directory.CreateDirectory(workspace.PathFor("output"));
        RuleValue value = wrongKind ? new RuleValue.Text("0xA5") : new RuleValue.Number(fill);
        using RuleRunService service = new(Stages(Adapter(FillCatalog(), workspace), workspace), new ManualTimeProvider());

        RuleRunResult.Blocked result = Assert.IsType<RuleRunResult.Blocked>(await service.RunAsync(new RuleRunRequest(
            new RuleReference.SavedFile(path), [], ImmutableDictionary<string, RuleValue>.Empty.Add("requested-fill-byte", value),
            new RuleOutputTarget.Directory(workspace.PathFor("output")), "user.bin"), TestContext.Current.CancellationToken));

        Assert.Equal("rule.declaration.InvalidField", result.Code);
        Assert.Equal("setting.requested-fill-byte", result.Subject);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.PathFor("output")));
    }

    private static IcRuleCatalog FillCatalog()
    {
        IcRuleCatalog catalog = Catalog();
        IcRule rule = catalog.Rules["synthetic-base"];
        IcRulePlan plan = rule.Plans["merge"] with
        {
            Kind = ExperienceIds.GeneralMerge,
            Settings = [new IcSetting("requested-fill-byte", "fill-byte", IcFactValue.Integer(0), [], null, null)],
        };
        return catalog with { Rules = catalog.Rules.SetItem(rule.Id, rule with { Plans = rule.Plans.SetItem(plan.Id, plan) }) };
    }

    private static string FillDocument(int? fill)
    {
        return fill is { } value
            ? Document("flash").Replace("settings: []", "settings:\n  -\n    id: \"requested-fill-byte\"\n    value: " +
                value.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            : Document("flash");
    }
}
