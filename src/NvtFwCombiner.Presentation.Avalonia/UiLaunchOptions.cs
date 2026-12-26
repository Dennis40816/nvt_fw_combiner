using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

/// <summary>Command-line options that put the UI shell into a reviewable startup state.</summary>
internal sealed partial class UiLaunchOptions
{
    private static readonly string[] ContextKeys = ["--workflow", "--ic", "--ic-num"];
    private static readonly string[] MergeKeys = [.. ContextKeys, "--dp"];
    private static readonly string[] StandardMergeKeys = [.. MergeKeys, "--tp"];
    private static readonly string[] AbMergeKeys = [.. MergeKeys, "--tp-a", "--tp-b"];
    private static readonly string[] CtrlRamKeys = [.. ContextKeys, "--base", "--ctrlram"];

    private UiLaunchOptions(LaunchParseState parsed)
    {
        OpenSettings = parsed.OpenSettings;
        ReportPath = NormalizeBlank(parsed.ReportPath);
        OpenReport = parsed.OpenReport;
        Issues = parsed.Issues;
        IsScriptedRequest = parsed.Scripted;
        Help = parsed.Help;
        OverwriteCapture = parsed.OverwriteCapture;
        CapturePath = NormalizeBlank(parsed.CapturePath);
        ProtectedInputs = parsed.ProtectedInputs;
        HasReportTarget = parsed.ReportTarget is not null;

        switch (parsed.InputOptions.GetValueOrDefault("--workflow"))
        {
            case ExperienceIds.AbMerge:
                AbMerge = ParseAbMergeRequest(parsed);
                break;
            case ExperienceIds.StandardMerge:
                StandardMerge = ParseStandardMergeRequest(parsed);
                break;
            default:
                CtrlRam = ParseCtrlRamRequest(parsed);
                break;
        }
        Page = parsed.Page;
    }

    /// <summary>Gets empty launch options.</summary>
    public static UiLaunchOptions Empty { get; } = new(new LaunchParseState(scripted: false));

    /// <summary>Gets the shell page selected after startup.</summary>
    public ShellPage? Page { get; }

    /// <summary>True when the application Settings modal should open after launch navigation.</summary>
    public bool OpenSettings { get; }

    /// <summary>Gets the run report JSON path loaded after startup.</summary>
    public string? ReportPath { get; }

    /// <summary>True when the report modal should open after loading a report.</summary>
    public bool OpenReport { get; }

    /// <summary>Gets startup argument issues displayed interactively or refused for scripted requests.</summary>
    public IReadOnlyList<string> Issues { get; }

    /// <summary>Explicit input selection only; never grants Preview or Build authority.</summary>
    public CtrlRamLaunchRequest? CtrlRam { get; }

    /// <summary>Explicit AB selections inspected through the ordinary Browse owner; never executes a run.</summary>
    public AbMergeLaunchRequest? AbMerge { get; }

    /// <summary>Explicit Standard Merge selections inspected through the ordinary Browse owner.</summary>
    public StandardMergeLaunchRequest? StandardMerge { get; }

    /// <summary>Gets whether ordinary firmware input preload was requested.</summary>
    public bool HasStartupInputs => CtrlRam is not null || AbMerge is not null || StandardMerge is not null;

    internal bool HasStartupReportStage => Issues.Count > 0 || ReportPath is not null || OpenReport;

    /// <summary>Parses UI shell startup arguments; capture validation requires the supplied local-file port.</summary>
    public static UiLaunchOptions Parse(IReadOnlyList<string> args, ILocalFileStore? files = null,
        IReadOnlyList<string>? protectedInputs = null)
    {
        ArgumentNullException.ThrowIfNull(args);

        var parsed = new LaunchParseState(RequestsScriptedCompletion(args));
        List<string> issues = parsed.Issues;
        int pageCount = 0;
        int reportCount = 0;
        if (protectedInputs is not null) { parsed.ProtectedInputs.AddRange(protectedInputs); }

        for (int index = 0; index < args.Count; index++)
        {
            string argument = args[index];
            if (argument is "--open-report" or "--help" or "--overwrite-capture")
            {
                if (!parsed.SingletonFlags.Add(argument) && parsed.Scripted)
                {
                    issues.Add($"Duplicate option '{argument}'.");
                }
                continue;
            }

            (string option, string? inline) = SplitOption(argument);
            if (StandardMergeKeys.Contains(option) || AbMergeKeys.Contains(option) || CtrlRamKeys.Contains(option))
            {
                string? input = TakeOptionValue(args, ref index, option, inline, issues);
                bool first = parsed.InputOptions.TryAdd(option, input ?? string.Empty);
                if (option == "--ctrlram") { AddCtrlRamInput(parsed, input); }
                else if (!first) { issues.Add($"Duplicate option '{option}'."); }
                continue;
            }
            switch (option)
            {
                case "--capture":
                    if (!parsed.SingletonFlags.Add(option)) { issues.Add($"Duplicate option '{option}'."); }
                    parsed.CapturePath = TakeOptionValue(args, ref index, option, inline, issues);
                    break;
                case "--page":
                    pageCount++;
                    string? value = parsed.Scripted
                        ? TakeOptionValue(args, ref index, option, inline, issues)
                        : inline ?? TakeValue(args, ref index, option, issues);
                    parsed.Page = ParsePage(value, issues, out bool settingsRequested);
                    parsed.OpenSettings |= settingsRequested;
                    break;
                case "--load-report":
                case "--report":
                    reportCount++;
                    parsed.ReportPath = TakeOptionValue(args, ref index, option, inline, issues);
                    break;
                default:
                    parsed.UnknownArguments.Add(argument);
                    break;
            }
        }

        string? reportPath = parsed.ReportPath;
        if (!string.IsNullOrWhiteSpace(reportPath))
        {
            try
            {
                _ = Path.GetFullPath(reportPath);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                issues.Add($"Invalid report path: {exception.Message}");
            }
        }

        if (parsed.Scripted)
        {
            foreach (string argument in parsed.UnknownArguments)
            {
                issues.Add($"Unsupported startup argument '{argument}'.");
            }
            parsed.UnknownArguments.Clear();
            if (reportCount > 1) { issues.Add("Duplicate report option '--load-report'/'--report'."); }
            if (parsed.Help && args.Count != 1) { issues.Add("--help must be used alone."); }
            if (parsed.OpenReport && string.IsNullOrWhiteSpace(reportPath))
            {
                issues.Add(MissingReportMessage);
            }
            if (parsed.OpenSettings && (reportPath is not null || parsed.OpenReport))
            {
                issues.Add("--page settings cannot be combined with report loading or --open-report.");
            }
        }
        ValidateCapture(parsed, files);
        if (pageCount > 1) { issues.Add("Duplicate option '--page'."); }
        return new(parsed);
    }

    private static void RequireMergeInputs(LaunchParseState parsed, string workflow, string[] required, string conflicts)
    {
        RequireInputOptions(parsed, workflow, required);
        if (parsed.HasConflictingInputs(required))
        {
            parsed.Issues.Add($"{workflow} startup cannot be combined with {conflicts} inputs.");
        }
    }

    private static void RequireInputOptions(LaunchParseState parsed, string workflow, string[] required)
    {
        foreach (string name in required)
        {
            // Repeated CtrlRAM assignments require at least one parsed slot.
            if (name != "--ctrlram" && string.IsNullOrWhiteSpace(parsed.InputOptions.GetValueOrDefault(name)))
            {
                parsed.Issues.Add($"{workflow} startup requires {name}.");
            }
        }
    }

    /// <summary>Applies the rules all input startups share, then builds the request.</summary>
    private static T? CreateInputRequest<T>(
        LaunchParseState parsed, string workflow, ShellPage page, Func<T> create) where T : class
    {
        if ((parsed.Page is { } requested && requested != page) || parsed.OpenSettings ||
            parsed.ReportPath is not null || parsed.OpenReport)
        {
            parsed.Issues.Add($"{workflow} startup cannot be combined with another page, Settings or report loading.");
        }
        foreach (string argument in parsed.UnknownArguments)
        {
            parsed.Issues.Add($"Unsupported input startup argument '{argument}'.");
        }
        if (parsed.Issues.Count > 0) { return null; }
        try
        {
            T request = create();
            parsed.Page = page;
            return request;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            parsed.Issues.Add(exception.Message);
            return null;
        }
    }

    private sealed class LaunchParseState(bool scripted)
    {
        internal bool Scripted { get; } = scripted;
        internal HashSet<string> SingletonFlags { get; } = new(StringComparer.Ordinal);
        internal List<string> Issues { get; } = [];
        internal ShellPage? Page { get; set; }
        internal bool OpenSettings { get; set; }
        internal string? ReportPath { get; set; }
        internal bool OpenReport => SingletonFlags.Contains("--open-report");
        internal bool Help => SingletonFlags.Contains("--help");
        internal bool OverwriteCapture => SingletonFlags.Contains("--overwrite-capture");
        internal string? CapturePath { get; set; }
        internal string? ReportTarget => OpenReport && !OpenSettings && InputOptions.Count == 0
            ? NormalizeBlank(ReportPath) : null;
        internal List<string> ProtectedInputs { get; } = [];
        internal Dictionary<string, string> InputOptions { get; } = new(StringComparer.Ordinal);
        internal List<CtrlRamLaunchInput> CtrlRamInputs { get; } = [];
        internal List<string> UnknownArguments { get; } = [];

        internal bool HasConflictingInputs(string[] required)
        {
            return InputOptions.Keys.Any(name => !required.Contains(name, StringComparer.Ordinal));
        }
    }

    internal const string MissingReportMessage =
        "--open-report requires a loaded report. Pass --load-report <path> or --report <path>.";

    internal bool IsScriptedRequest { get; }

    internal static bool RequestsScriptedCompletion(IReadOnlyList<string> args)
    {
        return args.Any(static argument => DesktopApplication.IsCaptureArgument(argument) ||
            argument == "--help" || argument.StartsWith("--help=", StringComparison.Ordinal));
    }

    private const string CoreUsage = """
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
        """;

    internal static string Usage => CoreUsage + Environment.NewLine + CaptureUsage;

    private static (string Option, string? Value) SplitOption(string argument)
    {
        int separator = argument.IndexOf('=', StringComparison.Ordinal);
        return separator < 0 ? (argument, null) : (argument[..separator], argument[(separator + 1)..]);
    }

    private static string? TakeValue(IReadOnlyList<string> args, ref int index, string option, List<string> issues)
    {
        if (index + 1 >= args.Count || args[index + 1].StartsWith("--", StringComparison.Ordinal))
        {
            issues.Add($"{option} requires a value.");
            return null;
        }

        index++;
        return args[index];
    }

    private static string? TakeOptionValue(
        IReadOnlyList<string> args,
        ref int index,
        string option,
        string? inlineValue,
        List<string> issues)
    {
        string? value = inlineValue ?? TakeValue(args, ref index, option, issues);
        if (value is not null && string.IsNullOrWhiteSpace(value) && (inlineValue is not null || RequestsScriptedCompletion(args)))
        {
            issues.Add($"{option} requires a value.");
        }

        return value;
    }

    private static ShellPage? ParsePage(string? value, List<string> issues, out bool openSettings)
    {
        openSettings = string.Equals(value?.Trim(), "settings", StringComparison.OrdinalIgnoreCase);
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant() switch
        {
            "home" or "settings" => ShellPage.Home,
            "merge" => ShellPage.Merge,
            "replace" => ShellPage.Replace,
            "hex-editor" => ShellPage.HexEditor,
            _ => InvalidPage(value, issues),
        };
    }

    private static ShellPage? InvalidPage(string value, List<string> issues)
    {
        issues.Add($"Unsupported --page value '{value}'. Use home, settings, merge, replace, or hex-editor.");
        return null;
    }

    private static string? NormalizeBlank(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
