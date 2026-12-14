using NvtFwCombiner.Presentation.Avalonia;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Desktop launch arguments, ordered diagnostics and public usage text.</summary>
public sealed class UiLaunchOptionsParsingTests
{
    private const string CaptureTargetIssue =
        "--capture: target is not available for capture yet; use --load-report <json-path> with --open-report.";

    /// <summary>Inline --tp selects Standard Merge even when --ic-num comes before --ic.</summary>
    [Fact]
    public void InlineTpSelectsStandardMerge()
    {
        UiLaunchOptions options = UiLaunchOptions.Parse(["--workflow=standard-merge", "--ic-num=single",
            "--ic", "NT51926", "--dp=dp.bin", "--tp=tp.bin"]);

        Assert.Empty(options.Issues);
        Assert.Equal(new StandardMergeLaunchRequest("NT51926", "single",
            Path.GetFullPath("dp.bin"), Path.GetFullPath("tp.bin")), options.StandardMerge);
    }

    /// <summary>A missing report path names the alias used and leaves --open-report for validation.</summary>
    [Theory]
    [InlineData("--load-report", "--load-report requires a value.")]
    [InlineData("--load-report=", "--load-report requires a value.")]
    [InlineData("--report=", "--report requires a value.")]
    public void MissingReportValuePrecedesOpenAndCaptureIssues(string argument, string issue)
    {
        UiLaunchOptions options = UiLaunchOptions.Parse([argument, "--open-report", "--capture=out.png"]);

        Assert.Equal<string>([
            issue,
            "--open-report requires a loaded report. Pass --load-report <path> or --report <path>.",
            CaptureTargetIssue
        ], options.Issues);
    }

    /// <summary>Both spellings replace the first report and share a single duplicate diagnostic.</summary>
    [Theory]
    [InlineData("--load-report")]
    [InlineData("--report")]
    public void RepeatedLoadReportKeepsLastPathAndIssueOrder(string secondOption)
    {
        UiLaunchOptions options = UiLaunchOptions.Parse(
            ["--load-report=first.json", secondOption, "last.json", "--unknown", "--capture=out.png"]);

        Assert.Equal("last.json", options.ReportPath);
        Assert.Equal<string>([
            "Unsupported startup argument '--unknown'.",
            "Duplicate report option '--load-report'/'--report'.",
            CaptureTargetIssue
        ], options.Issues);
    }

    /// <summary>Duplicate flags are reported before unknown arguments and help restrictions.</summary>
    [Fact]
    public void RepeatedOverwriteWithHelpKeepsIssueOrder()
    {
        UiLaunchOptions options = UiLaunchOptions.Parse(
            ["--help", "--unknown", "--overwrite-capture", "--overwrite-capture"]);

        Assert.Equal<string>([
            "Duplicate option '--overwrite-capture'.",
            "Unsupported startup argument '--unknown'.",
            "--help must be used alone.",
            "--overwrite-capture requires --capture."
        ], options.Issues);
    }

    /// <summary>A repeated capture still requires a path and overwrite takes no value.</summary>
    [Fact]
    public void RepeatedCaptureWithoutPathKeepsIssueOrder()
    {
        UiLaunchOptions options = UiLaunchOptions.Parse(
            ["--capture=first.png", "--capture", "--overwrite-capture=true"]);

        Assert.Null(options.CapturePath);
        Assert.Equal<string>([
            "Duplicate option '--capture'.",
            "--capture requires a value.",
            "Unsupported startup argument '--overwrite-capture=true'.",
            CaptureTargetIssue
        ], options.Issues);
    }

    /// <summary>Every character of the desktop help text is part of the launch contract.</summary>
    [Fact]
    public void UsageMatchesExactDesktopHelp()
    {
        string expected = """
        Usage: NvtFwCombiner.Desktop [options]
          --page home|merge|replace|hex-editor|settings
          --load-report <json-path>            Load a saved report (alias: --report).
          --open-report                       Open the loaded report modal.
          --workflow standard-merge|ab-merge|ctrlram-replace
          --ic <catalog-id> --ic-num <count>   Required input-preload context.
          --dp <bin-path> --tp <bin-path>      Standard Merge inputs.
          --dp <bin-path> --tp-a <bin-path> --tp-b <bin-path>
                                              AB Merge inputs.
          --base <bin-path> --ctrlram <slot-id>=<bin-path>
                                              CtrlRAM inputs; distinct slots may repeat.
        """ + Environment.NewLine + """
          --help                              Print this help (alone).
          --capture <png-path>                Capture a loaded, open saved report, then close.
          --overwrite-capture                 Atomically replace an existing capture.
        Value options accept --name value and --name=value.
        Capture requires an existing parent folder, its real path, and a .png filename.
        Capture persists nothing and uses saved appearance preferences.
        Strict request refusal applies only with --capture or --help.
        Capture exits: 0 committed PNG; 1 load/draw/save failure; 64 refused request;
        70 unexpected exception, cancellation or the 300-second capture deadline.
        Without capture, launch stays interactive.
        """;

        Assert.Equal(expected, UiLaunchOptions.Usage);
    }

    /// <summary>The empty instance carries no preload requests or diagnostics.</summary>
    [Fact]
    public void EmptyHasNoStartupInputsOrIssues()
    {
        UiLaunchOptions options = UiLaunchOptions.Empty;

        Assert.False(options.HasStartupInputs);
        Assert.Null(options.CtrlRam);
        Assert.Null(options.AbMerge);
        Assert.Null(options.StandardMerge);
        Assert.Empty(options.Issues);
    }
}
