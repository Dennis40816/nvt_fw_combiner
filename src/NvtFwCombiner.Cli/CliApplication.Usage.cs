using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

public static partial class CliApplication
{
    private const string InfoUsage = "nvt_fw_combiner [--version|version|doctor]";
    private const string SelfTestUsage = "nvt_fw_combiner version-self-test [--registry <https-uri-or-absolute-path>]";
    private const string ProfilesUsage = "nvt_fw_combiner profiles list";
    private const string WorkflowsUsage = "nvt_fw_combiner workflows list [--workflow <id> [--profile <ic>] [--ic-num <token> | --ab-topology <token>]]";
    private const string StandardPreviewUsage = "nvt_fw_combiner standard-merge preview --profile <id|ic> --dp <path> --tp <path> [--ldc <path>] [--fill <0x00..0xFF>] [--output <path>] [--inx-footer <method|off>] [--report <path>]";
    private const string StandardBuildUsage = "nvt_fw_combiner standard-merge build --profile <id|ic> --dp <path> --tp <path> [--ldc <path>] [--fill <0x00..0xFF>] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--inx-footer <method|off>] [--report <path>]";
    private const string AbPreviewUsage = "nvt_fw_combiner ab-merge preview --profile <id|ic> (--dp-ab <path> [--dp-mode normal] | --dp-mode dummy --acknowledge-non-tp-ff) --tp-a <path> --tp-b <path> [--ldc <path>] [--fill <0x00..0xFF>] [--ab-topology <single|cascade>] [--output <path>] [--inx-footer <method|off>] [--report <path>]";
    private const string AbBuildUsage = "nvt_fw_combiner ab-merge build --profile <id|ic> (--dp-ab <path> [--dp-mode normal] | --dp-mode dummy --acknowledge-non-tp-ff) --tp-a <path> --tp-b <path> [--ldc <path>] [--fill <0x00..0xFF>] [--ab-topology <single|cascade>] [--bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--include-a-flashcode] [--loose-files [--output <path>]] [--inx-footer <method|off>] [--report <path>]";
    private const string GeneralPreviewUsage = $"nvt_fw_combiner {ExperienceIds.GeneralMerge} preview --profile <ic> --size <length> [--fill <0x00..0xFF>] --mapping <source-start+target-start+length=path> [--mapping ...] [--inx-footer <method|off>] [--report <path>]";
    private const string GeneralBuildUsage = $"nvt_fw_combiner {ExperienceIds.GeneralMerge} build --profile <ic> --size <length> [--fill <0x00..0xFF>] --mapping <source-start+target-start+length=path> [--mapping ...] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--inx-footer <method|off>] [--report <path>] [--allow-global-scripts] [--allow-script-length-change] [--skip-global-script <name>=<sha256> ...]";
    private const string GeneralScriptConsentUsage = "  Customized Merge Build: --allow-global-scripts consents to configured globals; --allow-script-length-change also permits resized output. --skip-global-script <name>=<sha256> skips that exact global for this run: it is not read or run and needs no consent. Without required consent, nothing is published. All three options apply only to this invocation and are never saved.";
    private const string ValidateRuleUsage = "nvt_fw_combiner saved-rule validate <rule.json>";
    private const string RuleMappingsUsage = "nvt_fw_combiner saved-rule mappings <rule.json>";
    private const string RunUsage = "nvt_fw_combiner run <rule.json> --slot <name>=<path> [--slot ...] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--inx-footer <method|off>] [--report <path>] [--allow-global-scripts] [--allow-script-length-change] [--skip-global-script <name>=<sha256> ...]";
    private const string CtrlRamPreviewUsage = "nvt_fw_combiner ctrlram-replace preview --profile <ic> --ic-num <value> --base <path> --ctrlram <slot-id=path> [--ctrlram <slot-id=path> ...] [--output <path>] [--bank <a|b|both>] [--inx-footer <method|off>] [--report <path>]";
    private const string CtrlRamBuildUsage = "nvt_fw_combiner ctrlram-replace build --profile <ic> --ic-num <value> --base <path> --ctrlram <slot-id=path> [--ctrlram <slot-id=path> ...] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--bank <a|b|both>] [firmware-version options] [--inx-footer <method|off>] [--report <path>]";

    internal static async Task WriteUsageAsync(TextWriter output, string? command = null)
    {
        if (command == "saved-rule")
        {
            await output.WriteLineAsync($"usage: {ValidateRuleUsage}\n       {RuleMappingsUsage}").ConfigureAwait(false);
            return;
        }
        if (command == ExperienceIds.GeneralMerge)
        {
            await output.WriteLineAsync(
                $"usage: {GeneralPreviewUsage}\n       {GeneralBuildUsage}")
                .ConfigureAwait(false);
            await output.WriteLineAsync(GeneralScriptConsentUsage).ConfigureAwait(false);
            return;
        }

        string[] lines = command switch
        {
            "run" => [RunUsage],
            ExperienceIds.StandardMerge => [StandardPreviewUsage, StandardBuildUsage],
            ExperienceIds.AbMerge => [AbPreviewUsage, AbBuildUsage],
            ExperienceIds.CtrlRamReplace => [CtrlRamPreviewUsage, CtrlRamBuildUsage],
            _ => [InfoUsage, SelfTestUsage, ProfilesUsage, WorkflowsUsage, StandardPreviewUsage, StandardBuildUsage,
                AbPreviewUsage, AbBuildUsage, GeneralPreviewUsage, GeneralBuildUsage,
                ValidateRuleUsage, RuleMappingsUsage, RunUsage, CtrlRamPreviewUsage, CtrlRamBuildUsage],
        };
        await output.WriteLineAsync("Usage:").ConfigureAwait(false);
        foreach (string line in lines)
        {
            await output.WriteLineAsync($"  {line}").ConfigureAwait(false);
        }
        if (command is null)
        {
            await output.WriteLineAsync(GeneralScriptConsentUsage).ConfigureAwait(false);
        }

        if (command is null or ExperienceIds.AbMerge)
        {
            await output.WriteLineAsync($"  AB --dp-mode defaults to normal. Dummy omits DP and requires --acknowledge-non-tp-ff: unless --fill is specified, 0x{GeneralMergeOutputInitializer.DefaultFillByte:X2} replaces every non-TP output; both TP inputs remain required.").ConfigureAwait(false);
            await output.WriteLineAsync("  Normal AB builds default to a bundle in the current directory with the primary, required TPFW and sources. Use --bundle-parent to choose another directory.").ConfigureAwait(false);
            await output.WriteLineAsync("  Use --loose-files for the primary and required TPFW together. Normal AB --output requires --loose-files. Dummy defaults to one primary file.").ConfigureAwait(false);
            await output.WriteLineAsync("  --include-a-flashcode adds the optional A FlashCode on supported builds, in the bundle or beside the loose primary.").ConfigureAwait(false);
        }
        if (command is null or ExperienceIds.CtrlRamReplace)
        {
            await output.WriteLineAsync("  DP/CtrlRAM Replace --bank a|b|both selects AB Reference banks; omitted preserves the Application default.").ConfigureAwait(false);
            await output.WriteLineAsync("  Standard Base version: --firmware-version <HH> --firmware-sub-version <HH>").ConfigureAwait(false);
            await output.WriteLineAsync("  AB A bank version: --a-firmware-version <HH> --a-firmware-sub-version <HH>").ConfigureAwait(false);
            await output.WriteLineAsync("  AB B bank version: --b-firmware-version <HH> --b-firmware-sub-version <HH>").ConfigureAwait(false);
            await output.WriteLineAsync("  Version options are available only for ctrlram-replace build. Supply each version/sub-version pair together, using two hexadecimal digits (00..FF); omitted pairs preserve versions. Only selected AB banks may be edited.").ConfigureAwait(false);
            await output.WriteLineAsync("  workflows list prints catalog-declared CLI workflows, profile=<ic>, ab-topology=<token> for AB Merge, ic-num=<token> for DP/CtrlRAM Replace and CtrlRAM slot ids in stable order. Base inspection during a run remains authoritative.").ConfigureAwait(false);
        }
    }
}
