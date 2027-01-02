using System.Globalization;
using System.Text;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Pins the CLI syntax as it is: the whole help text and the options each command accepts. The option
/// declarations can then be moved without changing what a script sees.
/// </summary>
public sealed class CliSyntaxSnapshotTests
{
    private static readonly string[] EveryOption =
    [
        "--a-firmware-sub-version", "--a-firmware-version", "--ab-topology", "--acknowledge-non-tp-ff",
        "--allow-global-scripts", "--allow-script-length-change", "--b-firmware-sub-version",
        "--b-firmware-version", "--bank", "--base", "--bundle-name", "--bundle-parent", "--ctrlram", "--dp",
        "--dp-ab", "--dp-mode", "--fill", "--firmware-sub-version", "--firmware-version", "--ic-num",
        "--include-a-flashcode", "--inx-footer", "--ldc", "--loose-files", "--mapping", "--output", "--profile",
        "--registry", "--report", "--size", "--skip-global-script", "--slot", "--tp", "--tp-a", "--tp-b",
        "--workflow",
    ];

    /// <summary>Every usage invocation prints the same text and keeps its exit code.</summary>
    [Fact]
    public async Task UsageTextIsUnchangedAsync()
    {
        string[][] invocations =
        [
            [], ["--help"], ["run", "--help"], [ExperienceIds.StandardMerge], [ExperienceIds.AbMerge],
            [ExperienceIds.GeneralMerge], [ExperienceIds.CtrlRamReplace], ["saved-rule"],
        ];
        var actual = new StringBuilder();
        foreach (string[] invocation in invocations)
        {
            CliRunResult run = await CliTestHarness.RunAsync(invocation, TestContext.Current.CancellationToken);
            Assert.Empty(run.Error);
            _ = actual.Append(CultureInfo.InvariantCulture, $"### [{string.Join(' ', invocation)}] exit {run.ExitCode}\n")
                .Append(run.Output.ReplaceLineEndings("\n"));
        }

        Assert.Equal(ExpectedUsage.ReplaceLineEndings("\n"), actual.ToString());
    }

    /// <summary>Each command accepts exactly the same value, repeatable and flag options.</summary>
    [Fact]
    public async Task AcceptedOptionsAreUnchangedAsync()
    {
        (string Name, string[] Prefix)[] commands =
        [
            .. new[]
            {
                ExperienceIds.StandardMerge, ExperienceIds.AbMerge, ExperienceIds.GeneralMerge,
                ExperienceIds.CtrlRamReplace,
            }.SelectMany(static command => new (string, string[])[]
            {
                ($"{command} preview", [command, "preview"]), ($"{command} build", [command, "build"]),
            }),
            ("workflows list", ["workflows", "list"]),
            ("run", ["run", "no-such-rule.json"]),
        ];
        var actual = new StringBuilder();
        foreach ((string name, string[] prefix) in commands)
        {
            List<string> values = [], repeatable = [], flags = [];
            foreach (string option in EveryOption)
            {
                string alone = await ErrorOfAsync([.. prefix, option]);
                if (alone.Contains($"unknown option '{option}'", StringComparison.Ordinal))
                {
                    continue;
                }

                if (!alone.Contains($"option '{option}' requires a value", StringComparison.Ordinal))
                {
                    flags.Add(option);
                    continue;
                }

                string twice = await ErrorOfAsync([.. prefix, option, "x", option, "x"]);
                (twice.Contains($"duplicate option '{option}'", StringComparison.Ordinal) ? values : repeatable)
                    .Add(option);
            }

            _ = actual.Append(CultureInfo.InvariantCulture, $"### {name}\nvalue: {string.Join(' ', values)}\n")
                .Append(CultureInfo.InvariantCulture, $"repeatable: {string.Join(' ', repeatable)}\nflag: {string.Join(' ', flags)}\n");
        }

        Assert.Equal(ExpectedOptions.ReplaceLineEndings("\n"), actual.ToString());
    }

    private static async Task<string> ErrorOfAsync(string[] args)
    {
        CliRunResult run = await CliTestHarness.RunAsync(args, TestContext.Current.CancellationToken);
        return run.Error;
    }

    private const string ExpectedUsage = """
        ### [] exit 64
        Usage:
          nvt_fw_combiner [--version|version|doctor]
          nvt_fw_combiner version-self-test [--registry <https-uri-or-absolute-path>]
          nvt_fw_combiner profiles list
          nvt_fw_combiner workflows list [--workflow <id> [--profile <ic>] [--ic-num <token> | --ab-topology <token>]]
          nvt_fw_combiner standard-merge preview --profile <id|ic> --dp <path> --tp <path> [--ldc <path>] [--fill <0x00..0xFF>] [--output <path>] [--inx-footer <method|off>] [--report <path>]
          nvt_fw_combiner standard-merge build --profile <id|ic> --dp <path> --tp <path> [--ldc <path>] [--fill <0x00..0xFF>] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--inx-footer <method|off>] [--report <path>]
          nvt_fw_combiner ab-merge preview --profile <id|ic> (--dp-ab <path> [--dp-mode normal] | --dp-mode dummy --acknowledge-non-tp-ff) --tp-a <path> --tp-b <path> [--ldc <path>] [--fill <0x00..0xFF>] [--ab-topology <single|cascade>] [--output <path>] [--inx-footer <method|off>] [--report <path>]
          nvt_fw_combiner ab-merge build --profile <id|ic> (--dp-ab <path> [--dp-mode normal] | --dp-mode dummy --acknowledge-non-tp-ff) --tp-a <path> --tp-b <path> [--ldc <path>] [--fill <0x00..0xFF>] [--ab-topology <single|cascade>] [--bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--include-a-flashcode] [--loose-files [--output <path>]] [--inx-footer <method|off>] [--report <path>]
          nvt_fw_combiner customized-merge preview --profile <ic> --size <length> [--fill <0x00..0xFF>] --mapping <source-start+target-start+length=path> [--mapping ...] [--inx-footer <method|off>] [--report <path>]
          nvt_fw_combiner customized-merge build --profile <ic> --size <length> [--fill <0x00..0xFF>] --mapping <source-start+target-start+length=path> [--mapping ...] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--inx-footer <method|off>] [--report <path>] [--allow-global-scripts] [--allow-script-length-change] [--skip-global-script <name>=<sha256> ...]
          nvt_fw_combiner saved-rule validate <rule.json>
          nvt_fw_combiner saved-rule mappings <rule.json>
          nvt_fw_combiner run <rule.json> --slot <name>=<path> [--slot ...] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--inx-footer <method|off>] [--report <path>] [--allow-global-scripts] [--allow-script-length-change] [--skip-global-script <name>=<sha256> ...]
          nvt_fw_combiner ctrlram-replace preview --profile <ic> --ic-num <value> --base <path> --ctrlram <slot-id=path> [--ctrlram <slot-id=path> ...] [--output <path>] [--bank <a|b|both>] [--inx-footer <method|off>] [--report <path>]
          nvt_fw_combiner ctrlram-replace build --profile <ic> --ic-num <value> --base <path> --ctrlram <slot-id=path> [--ctrlram <slot-id=path> ...] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--bank <a|b|both>] [firmware-version options] [--inx-footer <method|off>] [--report <path>]
          Customized Merge Build: --allow-global-scripts consents to configured globals; --allow-script-length-change also permits resized output. --skip-global-script <name>=<sha256> skips that exact global for this run: it is not read or run and needs no consent. Without required consent, nothing is published. All three options apply only to this invocation and are never saved.
          AB --dp-mode defaults to normal. Dummy omits DP and requires --acknowledge-non-tp-ff: unless --fill is specified, 0xFF replaces every non-TP output; both TP inputs remain required.
          Normal AB builds default to a bundle in the current directory with the primary, required TPFW and sources. Use --bundle-parent to choose another directory.
          Use --loose-files for the primary and required TPFW together. Normal AB --output requires --loose-files. Dummy defaults to one primary file.
          --include-a-flashcode adds the optional A FlashCode on supported builds, in the bundle or beside the loose primary.
          DP/CtrlRAM Replace --bank a|b|both selects AB Reference banks; omitted preserves the Application default.
          Standard Base version: --firmware-version <HH> --firmware-sub-version <HH>
          AB A bank version: --a-firmware-version <HH> --a-firmware-sub-version <HH>
          AB B bank version: --b-firmware-version <HH> --b-firmware-sub-version <HH>
          Version options are available only for ctrlram-replace build. Supply each version/sub-version pair together, using two hexadecimal digits (00..FF); omitted pairs preserve versions. Only selected AB banks may be edited.
          workflows list prints catalog-declared CLI workflows, profile=<ic>, ab-topology=<token> for AB Merge, ic-num=<token> for DP/CtrlRAM Replace and CtrlRAM slot ids in stable order. Base inspection during a run remains authoritative.
        ### [--help] exit 0
        Usage:
          nvt_fw_combiner [--version|version|doctor]
          nvt_fw_combiner version-self-test [--registry <https-uri-or-absolute-path>]
          nvt_fw_combiner profiles list
          nvt_fw_combiner workflows list [--workflow <id> [--profile <ic>] [--ic-num <token> | --ab-topology <token>]]
          nvt_fw_combiner standard-merge preview --profile <id|ic> --dp <path> --tp <path> [--ldc <path>] [--fill <0x00..0xFF>] [--output <path>] [--inx-footer <method|off>] [--report <path>]
          nvt_fw_combiner standard-merge build --profile <id|ic> --dp <path> --tp <path> [--ldc <path>] [--fill <0x00..0xFF>] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--inx-footer <method|off>] [--report <path>]
          nvt_fw_combiner ab-merge preview --profile <id|ic> (--dp-ab <path> [--dp-mode normal] | --dp-mode dummy --acknowledge-non-tp-ff) --tp-a <path> --tp-b <path> [--ldc <path>] [--fill <0x00..0xFF>] [--ab-topology <single|cascade>] [--output <path>] [--inx-footer <method|off>] [--report <path>]
          nvt_fw_combiner ab-merge build --profile <id|ic> (--dp-ab <path> [--dp-mode normal] | --dp-mode dummy --acknowledge-non-tp-ff) --tp-a <path> --tp-b <path> [--ldc <path>] [--fill <0x00..0xFF>] [--ab-topology <single|cascade>] [--bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--include-a-flashcode] [--loose-files [--output <path>]] [--inx-footer <method|off>] [--report <path>]
          nvt_fw_combiner customized-merge preview --profile <ic> --size <length> [--fill <0x00..0xFF>] --mapping <source-start+target-start+length=path> [--mapping ...] [--inx-footer <method|off>] [--report <path>]
          nvt_fw_combiner customized-merge build --profile <ic> --size <length> [--fill <0x00..0xFF>] --mapping <source-start+target-start+length=path> [--mapping ...] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--inx-footer <method|off>] [--report <path>] [--allow-global-scripts] [--allow-script-length-change] [--skip-global-script <name>=<sha256> ...]
          nvt_fw_combiner saved-rule validate <rule.json>
          nvt_fw_combiner saved-rule mappings <rule.json>
          nvt_fw_combiner run <rule.json> --slot <name>=<path> [--slot ...] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--inx-footer <method|off>] [--report <path>] [--allow-global-scripts] [--allow-script-length-change] [--skip-global-script <name>=<sha256> ...]
          nvt_fw_combiner ctrlram-replace preview --profile <ic> --ic-num <value> --base <path> --ctrlram <slot-id=path> [--ctrlram <slot-id=path> ...] [--output <path>] [--bank <a|b|both>] [--inx-footer <method|off>] [--report <path>]
          nvt_fw_combiner ctrlram-replace build --profile <ic> --ic-num <value> --base <path> --ctrlram <slot-id=path> [--ctrlram <slot-id=path> ...] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--bank <a|b|both>] [firmware-version options] [--inx-footer <method|off>] [--report <path>]
          Customized Merge Build: --allow-global-scripts consents to configured globals; --allow-script-length-change also permits resized output. --skip-global-script <name>=<sha256> skips that exact global for this run: it is not read or run and needs no consent. Without required consent, nothing is published. All three options apply only to this invocation and are never saved.
          AB --dp-mode defaults to normal. Dummy omits DP and requires --acknowledge-non-tp-ff: unless --fill is specified, 0xFF replaces every non-TP output; both TP inputs remain required.
          Normal AB builds default to a bundle in the current directory with the primary, required TPFW and sources. Use --bundle-parent to choose another directory.
          Use --loose-files for the primary and required TPFW together. Normal AB --output requires --loose-files. Dummy defaults to one primary file.
          --include-a-flashcode adds the optional A FlashCode on supported builds, in the bundle or beside the loose primary.
          DP/CtrlRAM Replace --bank a|b|both selects AB Reference banks; omitted preserves the Application default.
          Standard Base version: --firmware-version <HH> --firmware-sub-version <HH>
          AB A bank version: --a-firmware-version <HH> --a-firmware-sub-version <HH>
          AB B bank version: --b-firmware-version <HH> --b-firmware-sub-version <HH>
          Version options are available only for ctrlram-replace build. Supply each version/sub-version pair together, using two hexadecimal digits (00..FF); omitted pairs preserve versions. Only selected AB banks may be edited.
          workflows list prints catalog-declared CLI workflows, profile=<ic>, ab-topology=<token> for AB Merge, ic-num=<token> for DP/CtrlRAM Replace and CtrlRAM slot ids in stable order. Base inspection during a run remains authoritative.
        ### [run --help] exit 0
        Usage:
          nvt_fw_combiner run <rule.json> --slot <name>=<path> [--slot ...] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--inx-footer <method|off>] [--report <path>] [--allow-global-scripts] [--allow-script-length-change] [--skip-global-script <name>=<sha256> ...]
        ### [standard-merge] exit 64
        Usage:
          nvt_fw_combiner standard-merge preview --profile <id|ic> --dp <path> --tp <path> [--ldc <path>] [--fill <0x00..0xFF>] [--output <path>] [--inx-footer <method|off>] [--report <path>]
          nvt_fw_combiner standard-merge build --profile <id|ic> --dp <path> --tp <path> [--ldc <path>] [--fill <0x00..0xFF>] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--inx-footer <method|off>] [--report <path>]
        ### [ab-merge] exit 64
        Usage:
          nvt_fw_combiner ab-merge preview --profile <id|ic> (--dp-ab <path> [--dp-mode normal] | --dp-mode dummy --acknowledge-non-tp-ff) --tp-a <path> --tp-b <path> [--ldc <path>] [--fill <0x00..0xFF>] [--ab-topology <single|cascade>] [--output <path>] [--inx-footer <method|off>] [--report <path>]
          nvt_fw_combiner ab-merge build --profile <id|ic> (--dp-ab <path> [--dp-mode normal] | --dp-mode dummy --acknowledge-non-tp-ff) --tp-a <path> --tp-b <path> [--ldc <path>] [--fill <0x00..0xFF>] [--ab-topology <single|cascade>] [--bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--include-a-flashcode] [--loose-files [--output <path>]] [--inx-footer <method|off>] [--report <path>]
          AB --dp-mode defaults to normal. Dummy omits DP and requires --acknowledge-non-tp-ff: unless --fill is specified, 0xFF replaces every non-TP output; both TP inputs remain required.
          Normal AB builds default to a bundle in the current directory with the primary, required TPFW and sources. Use --bundle-parent to choose another directory.
          Use --loose-files for the primary and required TPFW together. Normal AB --output requires --loose-files. Dummy defaults to one primary file.
          --include-a-flashcode adds the optional A FlashCode on supported builds, in the bundle or beside the loose primary.
        ### [customized-merge] exit 64
        usage: nvt_fw_combiner customized-merge preview --profile <ic> --size <length> [--fill <0x00..0xFF>] --mapping <source-start+target-start+length=path> [--mapping ...] [--inx-footer <method|off>] [--report <path>]
               nvt_fw_combiner customized-merge build --profile <ic> --size <length> [--fill <0x00..0xFF>] --mapping <source-start+target-start+length=path> [--mapping ...] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--inx-footer <method|off>] [--report <path>] [--allow-global-scripts] [--allow-script-length-change] [--skip-global-script <name>=<sha256> ...]
          Customized Merge Build: --allow-global-scripts consents to configured globals; --allow-script-length-change also permits resized output. --skip-global-script <name>=<sha256> skips that exact global for this run: it is not read or run and needs no consent. Without required consent, nothing is published. All three options apply only to this invocation and are never saved.
        ### [ctrlram-replace] exit 64
        Usage:
          nvt_fw_combiner ctrlram-replace preview --profile <ic> --ic-num <value> --base <path> --ctrlram <slot-id=path> [--ctrlram <slot-id=path> ...] [--output <path>] [--bank <a|b|both>] [--inx-footer <method|off>] [--report <path>]
          nvt_fw_combiner ctrlram-replace build --profile <ic> --ic-num <value> --base <path> --ctrlram <slot-id=path> [--ctrlram <slot-id=path> ...] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--bank <a|b|both>] [firmware-version options] [--inx-footer <method|off>] [--report <path>]
          DP/CtrlRAM Replace --bank a|b|both selects AB Reference banks; omitted preserves the Application default.
          Standard Base version: --firmware-version <HH> --firmware-sub-version <HH>
          AB A bank version: --a-firmware-version <HH> --a-firmware-sub-version <HH>
          AB B bank version: --b-firmware-version <HH> --b-firmware-sub-version <HH>
          Version options are available only for ctrlram-replace build. Supply each version/sub-version pair together, using two hexadecimal digits (00..FF); omitted pairs preserve versions. Only selected AB banks may be edited.
          workflows list prints catalog-declared CLI workflows, profile=<ic>, ab-topology=<token> for AB Merge, ic-num=<token> for DP/CtrlRAM Replace and CtrlRAM slot ids in stable order. Base inspection during a run remains authoritative.
        ### [saved-rule] exit 64
        usage: nvt_fw_combiner saved-rule validate <rule.json>
               nvt_fw_combiner saved-rule mappings <rule.json>

        """;

    private const string ExpectedOptions = """
        ### standard-merge preview
        value: --bundle-name --bundle-parent --dp --fill --inx-footer --ldc --output --profile --report --tp
        repeatable: 
        flag: 
        ### standard-merge build
        value: --bundle-name --bundle-parent --dp --fill --inx-footer --ldc --output --profile --report --tp
        repeatable: 
        flag: 
        ### ab-merge preview
        value: --ab-topology --bundle-name --bundle-parent --dp-ab --dp-mode --fill --inx-footer --ldc --output --profile --report --tp-a --tp-b
        repeatable: 
        flag: --acknowledge-non-tp-ff --include-a-flashcode --loose-files
        ### ab-merge build
        value: --ab-topology --bundle-name --bundle-parent --dp-ab --dp-mode --fill --inx-footer --ldc --output --profile --report --tp-a --tp-b
        repeatable: 
        flag: --acknowledge-non-tp-ff --include-a-flashcode --loose-files
        ### customized-merge preview
        value: --bundle-name --bundle-parent --fill --inx-footer --profile --report --size
        repeatable: --mapping
        flag: 
        ### customized-merge build
        value: --bundle-name --bundle-parent --fill --inx-footer --output --profile --report --size
        repeatable: --mapping --skip-global-script
        flag: --allow-global-scripts --allow-script-length-change
        ### ctrlram-replace preview
        value: --a-firmware-sub-version --a-firmware-version --b-firmware-sub-version --b-firmware-version --bank --base --bundle-name --bundle-parent --firmware-sub-version --firmware-version --ic-num --inx-footer --output --profile --report
        repeatable: --ctrlram
        flag: 
        ### ctrlram-replace build
        value: --a-firmware-sub-version --a-firmware-version --b-firmware-sub-version --b-firmware-version --bank --base --bundle-name --bundle-parent --firmware-sub-version --firmware-version --ic-num --inx-footer --output --profile --report
        repeatable: --ctrlram
        flag: 
        ### workflows list
        value: --ab-topology --ic-num --profile --workflow
        repeatable: 
        flag: 
        ### run
        value: --bundle-name --bundle-parent --inx-footer --output --report
        repeatable: --skip-global-script --slot
        flag: --allow-global-scripts --allow-script-length-change

        """;
}
