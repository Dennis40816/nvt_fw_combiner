using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Cli.CliTerm;

namespace NvtFwCombiner.Cli;

/// <summary>
/// Every command that takes options, declared once. The usage text and the parser both read these, so an option
/// cannot be shown without being accepted.
/// </summary>
internal static class CliCommands
{
    internal static readonly string[] FirmwareVersionOptions =
    [
        "--firmware-version", "--firmware-sub-version",
        "--a-firmware-version", "--a-firmware-sub-version",
        "--b-firmware-version", "--b-firmware-sub-version",
    ];

    private static readonly CliTerm ProfileOrIc = Value("--profile", "<id|ic>");
    private static readonly CliTerm Ic = Value("--profile", "<ic>");
    private static readonly CliTerm Fill = Optional(Value("--fill", "<0x00..0xFF>"));
    private static readonly CliTerm Output = Value("--output", "<path>");
    private static readonly CliTerm Inx = Optional(Value("--inx-footer", "<method|off>"));
    private static readonly CliTerm Report = Optional(Value("--report", "<path>"));

    private static readonly CliTerm Bundle = All(
        Value(CliBundleOptions.ParentOption, "<existing-directory>"),
        Optional(Value(CliBundleOptions.NameOption, "<plain-folder-name>")));

    private static readonly CliTerm OutputOrBundle = Optional(Either(Output, Bundle));

    private static readonly CliTerm ScriptConsent = All(
        Optional(Flag(MergeCliCommandHandler.AllowGlobalScriptsOption)),
        Optional(Flag(MergeCliCommandHandler.AllowScriptLengthChangeOption)),
        Optional(Many(MergeCliCommandHandler.SkipGlobalScriptOption, "<name>=<sha256>", "...")));

    private static readonly CliTerm StandardInputs = All(
        ProfileOrIc, Value("--dp", "<path>"), Value("--tp", "<path>"), Optional(Value("--ldc", "<path>")), Fill);

    private static readonly CliTerm AbInputs = All(
        ProfileOrIc,
        Group(Either(
            All(Value("--dp-ab", "<path>"), Optional(Value("--dp-mode", "normal"))),
            All(Value("--dp-mode", "dummy"), Flag("--acknowledge-non-tp-ff")))),
        Value("--tp-a", "<path>"), Value("--tp-b", "<path>"), Optional(Value("--ldc", "<path>")), Fill,
        Optional(Value("--ab-topology", "<single|cascade>")));

    private static readonly CliTerm GeneralInputs = All(
        Ic, Value("--size", "<length>"), Fill,
        Many("--mapping", "<source-start+target-start+length=path>", "[--mapping ...]"));

    private static readonly CliTerm CtrlRamInputs = All(
        Ic, Value("--ic-num", "<value>"), Value("--base", "<path>"),
        Many("--ctrlram", "<slot-id=path>", "[--ctrlram <slot-id=path> ...]"));

    private static readonly CliTerm Bank = Optional(Value("--bank", "<a|b|both>"));

    private static readonly CliTerm[] FirmwareVersions =
        [.. FirmwareVersionOptions.Select(static name => Value(name, "<HH>"))];

    internal static readonly CliSyntax WorkflowsList = new(
        "workflows list",
        Optional(
            Value("--workflow", "<id>"), Optional(Ic),
            Optional(Either(Value("--ic-num", "<token>"), Value("--ab-topology", "<token>")))));

    internal static readonly CliSyntax StandardPreview = new(
        $"{ExperienceIds.StandardMerge} preview",
        StandardInputs, Optional(Output), Inx, Report, Unlisted(Bundle));

    internal static readonly CliSyntax StandardBuild = new(
        $"{ExperienceIds.StandardMerge} build",
        StandardInputs, OutputOrBundle, Inx, Report);

    internal static readonly CliSyntax AbPreview = new(
        $"{ExperienceIds.AbMerge} preview",
        AbInputs, Optional(Output), Inx, Report,
        Unlisted(Bundle, Flag("--include-a-flashcode"), Flag("--loose-files")));

    internal static readonly CliSyntax AbBuild = new(
        $"{ExperienceIds.AbMerge} build",
        AbInputs, Optional(Bundle), Optional(Flag("--include-a-flashcode")),
        Optional(Flag("--loose-files"), Optional(Output)), Inx, Report);

    internal static readonly CliSyntax GeneralPreview = new(
        $"{ExperienceIds.GeneralMerge} preview",
        GeneralInputs, Inx, Report, Unlisted(Bundle));

    internal static readonly CliSyntax GeneralBuild = new(
        $"{ExperienceIds.GeneralMerge} build",
        GeneralInputs, OutputOrBundle, Inx, Report, ScriptConsent);

    internal static readonly CliSyntax Run = new(
        "run <rule.json>",
        Many("--slot", "<name>=<path>", "[--slot ...]"), OutputOrBundle, Inx, Report, ScriptConsent);

    internal static readonly CliSyntax CtrlRamPreview = new(
        $"{ExperienceIds.CtrlRamReplace} preview",
        CtrlRamInputs, Optional(Output), Bank, Inx, Report, Unlisted([Bundle, .. FirmwareVersions]));

    internal static readonly CliSyntax CtrlRamBuild = new(
        $"{ExperienceIds.CtrlRamReplace} build",
        CtrlRamInputs, OutputOrBundle, Bank, Summary("[firmware-version options]", FirmwareVersions), Inx, Report);
}
