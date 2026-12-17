using System.Text.Json;
using Avalonia.Media.Imaging;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Real 950-family Cascade input inspection keeps physical display and Build readiness independent.</summary>
public sealed class CtrlRamCascadeMemoryLayoutTests
{



    internal static async Task LoadCascadeAsync(MainWindowViewModel shell, string ic)
    {
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", "nt51951-fw200-cascade2-auto-prj-599-20260731");
        string PathFor(string id)
        {
            return CanonicalGoldenTestData.ArtifactPath(fixture.GetProperty("artifacts").EnumerateArray()
                .Single(artifact => artifact.GetProperty("artifactId").GetString() == id));
        }
        var inputs = new Dictionary<string, string>
        {
            ["replace-ctrlram-normal"] = PathFor("normal-ctrlram-input"),
            ["replace-ctrlram-vn"] = PathFor("vn-ctrlram-input"),
            ["replace-ctrlram-diff"] = PathFor("diffdlm-input"),
        };
        // NT51950 has a declared TP-work geometry alias, not a 512-KiB FlashCode fixture.
        var options = UiLaunchOptions.Parse(["--workflow", "ctrlram-replace", "--ic", ic,
            "--ic-num", "cascade", "--base", PathFor(ic == "NT51950" ? "tp-firmware-input" : "expected-output"),
            "--ctrlram", "replace-ctrlram-normal=" + inputs["replace-ctrlram-normal"]]);
        Assert.Empty(options.Issues);
        await MainWindow.ApplyCtrlRamLaunchAsync(shell, options.CtrlRam!, TestContext.Current.CancellationToken);
        if (shell.WorkflowSession.IsFirmwareIcMismatchModalOpen)
        {
            Assert.Equal("NT51950", ic);
            shell.WorkflowSession.DismissFirmwareIcMismatchCommand.Execute(null);
        }
        foreach ((string slot, string path) in inputs)
        {
            if (!shell.Replace.ReplaceSlots.Single(candidate => candidate.SlotId == slot).HasFile)
            {
                await shell.WorkflowSession.SetSlotFileAsync(slot, path, TestContext.Current.CancellationToken);
            }
            if (shell.WorkflowSession.IsFirmwareIcMismatchModalOpen)
            {
                Assert.Equal("NT51950", ic);
                shell.WorkflowSession.DismissFirmwareIcMismatchCommand.Execute(null);
            }
        }
    }

    internal static async Task CaptureAsync(MainWindow window, string name)
    {
        string? directory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
        if (string.IsNullOrWhiteSpace(directory)) { return; }
        using Bitmap frame = await window.CaptureSettledFrameAsync(name);
        _ = Directory.CreateDirectory(directory);
        frame.SavePng(Path.Combine(directory, name + ".png"));
    }

}
