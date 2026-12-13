using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Presentation.Avalonia;

/// <summary>Capture request validation and public help for the single launch parser.</summary>
internal sealed partial class UiLaunchOptions
{
    internal const string CaptureExtension = ".png";

    /// <summary>Gets whether standalone public help was requested.</summary>
    public bool Help { get; }

    /// <summary>Gets the normalized destination for a requested capture.</summary>
    public string? CapturePath { get; }

    /// <summary>Gets whether atomic replacement of an existing capture was authorized.</summary>
    public bool OverwriteCapture { get; }

    internal IReadOnlyList<string> ProtectedInputs { get; }
    internal bool HasReportTarget { get; }

    private static void ValidateCapture(LaunchParseState parsed, ILocalFileStore? files)
    {
        string? report = parsed.ReportTarget;
        if (report is not null)
        {
            parsed.ProtectedInputs.Add(report);
        }
        if (!parsed.SingletonFlags.Contains("--capture"))
        {
            if (parsed.Scripted && parsed.OverwriteCapture)
            {
                parsed.Issues.Add("--overwrite-capture requires --capture.");
            }
            return;
        }
        if (report is null)
        {
            parsed.Issues.Add("--capture: target is not available for capture yet; use --load-report <json-path> with --open-report.");
        }
        else if (!string.IsNullOrWhiteSpace(parsed.CapturePath))
        {
            parsed.CapturePath = ValidateCapturePath(
                files ?? throw new InvalidOperationException("Capture validation requires a local-file port."),
                parsed.CapturePath, parsed.ProtectedInputs, parsed.OverwriteCapture, parsed.Issues);
        }
    }

    private const string CaptureUsage = """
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

    internal static bool IsCaptureValidationFailure(Exception exception)
    {
        return exception is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException;
    }

    internal static string? ValidateCapturePath(
        ILocalFileStore files,
        string capturePath,
        IReadOnlyList<string> protectedInputs,
        bool overwrite,
        List<string> issues)
    {
        try
        {
            return DesktopScreenshotCapture.ValidateDestinationAsync(files, capturePath, protectedInputs, overwrite)
                .AsTask().GetAwaiter().GetResult();
        }
        catch (Exception exception) when (IsCaptureValidationFailure(exception))
        {
            issues.Add($"validation --capture '{capturePath}'{DesktopScreenshotCapture.DescribeProtectedInputs(protectedInputs)}: {exception.Message}");
            return null;
        }
    }
}
