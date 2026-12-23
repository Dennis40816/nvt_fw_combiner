using System.Text.Json;
using System.Text.RegularExpressions;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class AbMergeCliCommandTests
{
    /// <summary>
    /// R13-22: the AB file name takes its versions from the input inspection. The CLI run and the GUI
    /// preview keep the same name and issues, also when the accepted range is shorter than the TP file.
    /// </summary>
    [Theory]
    [InlineData("NT51929", false, false, "A_D8200T8004_B_D8301T8102")]
    [InlineData("NT51929", false, true, "A_D8200T8004_B_D8301T8102")]
    [InlineData("NT51929", true, false, "A_DummyT8004_B_DummyT8102")]
    [InlineData("NT51929", true, true, "A_DummyT8004_B_DummyT8102")]
    [InlineData("NT51919", false, false, "A_D8200T8004_B_D8301T8102")]
    [InlineData("NT51932", false, true, "A_D8200T8004_B_D8301T8102")]
    public async Task AbNamesReadTheObservedVersionsInCliAndGuiAsync(
        string icId, bool dummy, bool trailingTail, string expected)
    {
        using var workspace = TempWorkspace.Create("ab-observed-version-naming");
        byte[] dp = new byte[0x80000];
        SetCmiDpVersion(dp, 0, 0x82, 0x0);
        SetCmiDpVersion(dp, 0x40000, 0x83, 0x1);
        byte[] tpA = CreateTp(0x80, 0x04);
        byte[] tpB = CreateTp(0x81, 0x02);
        if (trailingTail)
        {
            // Bytes past the accepted range carry other valid versions that must never reach the name.
            tpA = [.. tpA, .. CreateTp(0x99, 0x09)];
            tpB = [.. tpB, .. CreateTp(0x98, 0x08)];
        }

        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.TpAInput] = tpA,
            [CompositionAddressSpaceIds.TpBInput] = tpB,
        };
        if (!dummy)
        {
            inputs[CompositionAddressSpaceIds.DpAbInput] = dp;
        }

        string expectedName = $"{icId}_FlashCode_{expected}";
        string[] expectedIssues = dummy ? ["output-naming.dummy-dp"] : [];

        (string cliName, string[] cliIssues) = await ResolveCliNameAsync(workspace, icId, dummy, inputs);
        (string guiName, string[] guiIssues) = await ResolveGuiNameAsync(icId, dummy, inputs);

        Assert.Equal(expectedName, cliName);
        Assert.Equal(expectedName, guiName);
        Assert.Equal(expectedIssues, cliIssues);
        Assert.Equal(expectedIssues, guiIssues);
    }

    /// <summary>R13-22: a version observed for a replaced file never stays in the name.</summary>
    [Fact]
    public async Task AbNameFollowsTheReinspectedFileAsync()
    {
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpAbInput] = new byte[0x80000],
            [CompositionAddressSpaceIds.TpAInput] = CreateTp(0x80, 0x04),
            [CompositionAddressSpaceIds.TpBInput] = CreateTp(0x81, 0x02),
        };

        (string before, _) = await ResolveGuiNameAsync("NT51929", false, inputs);
        inputs[CompositionAddressSpaceIds.TpAInput] = CreateTp(0x90, 0x01);
        (string after, _) = await ResolveGuiNameAsync("NT51929", false, inputs);

        Assert.Equal("NT51929_FlashCode_A_D0000T8004_B_D0000T8102", before);
        Assert.Equal("NT51929_FlashCode_A_D0000T9001_B_D0000T8102", after);
    }

    /// <summary>
    /// R13-22: a TP whose version cannot be read is refused at inspection, so no AB name is resolved
    /// from it in either host.
    /// </summary>
    [Fact]
    public async Task AbNameIsNotResolvedFromAnUnreadableTpVersionAsync()
    {
        using var workspace = TempWorkspace.Create("ab-observed-version-unknown");
        byte[] tpA = CreateTp(0x80, 0x04);
        tpA[0x36000 + Application.FlashMaps.FirmwareConfigLayout.FirmwareVersionBarOffset] = 0x80;
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpAbInput] = new byte[0x80000],
            [CompositionAddressSpaceIds.TpAInput] = tpA,
            [CompositionAddressSpaceIds.TpBInput] = CreateTp(0x81, 0x02),
        };

        CliRunResult cli = await RunCliNameAsync(workspace, "NT51929", false, inputs);
        CompiledAuthoringSessionPreparation gui = await PrepareGuiAsync("NT51929", false, inputs);

        Assert.NotEqual(0, cli.ExitCode);
        Assert.Contains("firmware-config.chip-count-unreadable", cli.Output + cli.Error, StringComparison.Ordinal);
        AuthoringInputSlotStatus slot = Assert.Single(gui.Snapshot!.InputSlotStatuses,
            static status => status.AddressSpaceId == CompositionAddressSpaceIds.TpAInput);
        Assert.Equal("firmware-config.chip-count-unreadable", slot.InspectionIssueCode);
        Assert.Null(slot.AcceptedBytes);
    }

    private static async Task<CliRunResult> RunCliNameAsync(
        TempWorkspace workspace, string icId, bool dummy, Dictionary<string, byte[]> inputs)
    {
        string[] dpArguments = dummy
            ? ["--dp-mode", "dummy", "--acknowledge-non-tp-ff"]
            : ["--dp-ab", workspace.Write("dp.bin", inputs[CompositionAddressSpaceIds.DpAbInput])];
        return await CliTestHarness.RunAbAsync(BootstrapTestHost.Services,
            ["preview", "--profile", icId, .. dpArguments,
                "--tp-a", workspace.Write("a.bin", inputs[CompositionAddressSpaceIds.TpAInput]),
                "--tp-b", workspace.Write("b.bin", inputs[CompositionAddressSpaceIds.TpBInput]),
                "--output", workspace.PathFor("out.bin"), "--report", workspace.PathFor("report.json")],
            TestContext.Current.CancellationToken);
    }

    private static async Task<(string Name, string[] Issues)> ResolveCliNameAsync(
        TempWorkspace workspace, string icId, bool dummy, Dictionary<string, byte[]> inputs)
    {
        CliRunResult run = await RunCliNameAsync(workspace, icId, dummy, inputs);
        Assert.True(run.ExitCode == 0, run.Error + run.Output);
        using var report = JsonDocument.Parse(await File.ReadAllTextAsync(
            workspace.PathFor("report.json"), TestContext.Current.CancellationToken));
        return (
            WithoutDate(report.RootElement.GetProperty("OutputNaming").GetProperty("AutomaticFileName").GetString()!),
            [.. report.RootElement.GetProperty("Issues").EnumerateArray()
                .Select(static issue => issue.GetProperty("Code").GetString()!)]);
    }

    private static Task<CompiledAuthoringSessionPreparation> PrepareGuiAsync(
        string icId, bool dummy, Dictionary<string, byte[]> inputs)
    {
        return BootstrapTestHost.Services.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), icId, null,
            [.. inputs.Select(static pair => new CompiledAuthoringSelectedInput(pair.Key, pair.Key + ".bin", pair.Value))],
            dummy ? AbMergeDpMode.Dummy : AbMergeDpMode.Normal, TestContext.Current.CancellationToken).AsTask();
    }

    private static async Task<(string Name, string[] Issues)> ResolveGuiNameAsync(
        string icId, bool dummy, Dictionary<string, byte[]> inputs)
    {
        CompiledAuthoringSessionPreparation prepared = await PrepareGuiAsync(icId, dummy, inputs);
        Assert.True(prepared.Succeeded);
        CompositionOutputPreparation output = await BootstrapTestHost.Services.CompositionOutputNaming
            .PrepareAutomaticOutputAsync(prepared.Snapshot!, TestContext.Current.CancellationToken);
        return (
            WithoutDate(output.OutputName.OutputNaming!.AutomaticFileName),
            [.. output.OutputName.Issues.Select(static issue => issue.Code)]);
    }

    private static string WithoutDate(string fileName)
    {
        return Regex.Replace(fileName, "_[0-9]{8}\\.bin$", string.Empty);
    }
}
