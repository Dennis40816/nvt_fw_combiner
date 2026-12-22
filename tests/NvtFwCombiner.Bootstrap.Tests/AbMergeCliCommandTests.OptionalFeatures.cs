using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Tests.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Merge commands for an IC that turns an optional merge feature off.</summary>
public sealed partial class AbMergeCliCommandTests
{
    /// <summary>Merge fill off keeps the default bytes identical and refuses any other byte before writing a file.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.GeneralMerge)]
    public async Task MergeFillOffAcceptsOnlyTheDefaultByte(string workflow)
    {
        using var workspace = TempWorkspace.Create("merge-fill-off");
        CompositionHostServices on = await CreateFormatCliHostAsync(workspace);
        CompositionHostServices off = await CreateFormatCliHostAsync(workspace,
            TurnedOff("NfcMergeFill", "[\"plan\", \"settings\"]", "[\"*\"]"));
        string[] inputs = MergeInputs(workspace, workflow);

        CliRunResult shipped = await BuildAsync(on, workflow, inputs, "shipped.bin");
        CliRunResult defaultByte = await BuildAsync(off, workflow, inputs, "default.bin");
        CliRunResult customByte = await BuildAsync(off, workflow, [.. inputs, "--fill", "0x00"], "custom.bin");

        Assert.True(shipped.ExitCode == 0, shipped.Error);
        Assert.True(defaultByte.ExitCode == 0, defaultByte.Error);
        Assert.Equal(File.ReadAllBytes(workspace.PathFor("shipped.bin")), File.ReadAllBytes(workspace.PathFor("default.bin")));
        // Standard Merge reports every preparation refusal as 70; the other two modes use 1.
        Assert.True(customByte.ExitCode == (workflow == ExperienceIds.StandardMerge ? 70 : 1), customByte.Error);
        Assert.Contains(CompositionPlanningIssueCodes.MergeFillDisabled, customByte.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(workspace.PathFor("custom.bin")));

        async Task<CliRunResult> BuildAsync(CompositionHostServices host, string mode, string[] options, string output)
        {
            return await CliTestHarness.RunAsync(host, mode,
                ["build", .. options, "--output", workspace.PathFor(output)], TestContext.Current.CancellationToken);
        }
    }

    /// <summary>With Event Buffer Format off, AB Merge refuses instead of guessing a map, and writes nothing.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EventBufferFormatOffRefusesAbMerge(bool enabled)
    {
        using var workspace = TempWorkspace.Create("event-buffer-format-off");
        CompositionHostServices host = await CreateFormatCliHostAsync(workspace, enabled ? null
            : TurnedOff("NfcEventBufferFormat", "[\"input\", \"plan\", \"settings\"]", "[\"NT51950\", \"NT51951\"]"));
        string[] args = CreateFormatCliArguments(workspace, "NT51950", 0x97);
        args[0] = "build";

        CliRunResult result = await CliTestHarness.RunAsync(host, ExperienceIds.AbMerge,
            [.. args, "--loose-files"], TestContext.Current.CancellationToken);

        Assert.True(result.ExitCode == (enabled ? 0 : 1), result.Error);
        Assert.Equal(!enabled, result.Error.Contains("AB_FORMAT_FEATURE_DISABLED", StringComparison.Ordinal));
        Assert.Equal(enabled, File.Exists(workspace.PathFor("output.bin")));
    }

    private static string[] MergeInputs(TempWorkspace workspace, string workflow)
    {
        switch (workflow)
        {
            case ExperienceIds.StandardMerge:
                byte[] tp = new byte[0x40000];
                StandardMergeTestSupport.StampValidSingleIcFirmwareConfig(tp);
                return ["--profile", "NT51929", "--dp", workspace.Write("dp.bin", new byte[0x40000]),
                    "--tp", workspace.Write("tp.bin", tp)];
            case ExperienceIds.AbMerge:
                return ["--profile", "NT51929", "--dp-mode", "dummy", "--acknowledge-non-tp-ff",
                    "--tp-a", workspace.Write("a.bin", CreateTp(0x80, 0)),
                    "--tp-b", workspace.Write("b.bin", CreateTp(0x81, 2))];
            default:
                return ["--profile", "NT51950", "--size", "0x4",
                    "--mapping", $"0x0+0x1+0x1={workspace.Write("source.bin", [0x10])}"];
        }
    }

    private static IcBuiltInFirmwareSource TurnedOff(string id, string scopes, string ics)
    {
        string declared = $"id: \"{id}\"\n    owner: \"NVT\"\n    scopes: {scopes}\n    ics: {ics}\n    default: ";
        return IcTreeResourceFixture.Changed(declared + "true", declared + "false", "catalog/customizations.yaml");
    }

    // CtrlRAM Replace fingerprints include the whole IC tree, so a changed tree loads only with re-pinned policy rows.
    private static CanonicalCapabilityPolicySnapshot RepinnedPolicy(IcBuiltInFirmwareSource source)
    {
        BuiltInFirmwareCatalogBindings bindings = source.CreateDeferredCatalogBindings();
        Func<CapabilityRouteIdentity, CanonicalDynamicRoute> dynamicRoute = bindings.CreateDynamicRouteResolver();
        CanonicalCapabilityPolicySnapshot shipped = bindings.LoadPolicy();
        return shipped with
        {
            Routes = [.. shipped.Routes.Select(route =>
            {
                string current = bindings.IsDynamicRoute(route.Identity)
                    ? dynamicRoute(route.Identity).CapabilityFingerprint
                    : bindings.ResolveCompiledRoute(route.Identity).CapabilityFingerprint;
                return current == route.CapabilityFingerprint ? route : new CanonicalCapabilityPolicyRoute(route.Identity,
                    current, Repin(route.Authoring, current), Repin(route.Publication, current), Repin(route.Evidence, current));
            })],
        };

        static PinnedCapabilityDecision<T> Repin<T>(PinnedCapabilityDecision<T> decision, string fingerprint)
            where T : struct, Enum
        {
            return new(decision.DecisionId, decision.RouteId, fingerprint, decision.Value, decision.SourceReference);
        }
    }
}
