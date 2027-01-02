using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

public static partial class CliApplication
{
    private const string InfoUsage = "nvt_fw_combiner [--version|version|doctor]";
    private const string SelfTestUsage = "nvt_fw_combiner version-self-test [--registry <https-uri-or-absolute-path>]";
    private const string ProfilesUsage = "nvt_fw_combiner profiles list";
    private const string GeneralScriptConsentUsage = "  Customized Merge Build: --allow-global-scripts consents to configured globals; --allow-script-length-change also permits resized output. --skip-global-script <name>=<sha256> skips that exact global for this run: it is not read or run and needs no consent. Without required consent, nothing is published. All three options apply only to this invocation and are never saved.";
    private const string ValidateRuleUsage = "nvt_fw_combiner saved-rule validate <rule.json>";
    private const string RuleMappingsUsage = "nvt_fw_combiner saved-rule mappings <rule.json>";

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
                $"usage: {CliCommands.GeneralPreview.Usage}\n       {CliCommands.GeneralBuild.Usage}")
                .ConfigureAwait(false);
            await output.WriteLineAsync(GeneralScriptConsentUsage).ConfigureAwait(false);
            return;
        }

        string[] lines = command switch
        {
            "run" => [CliCommands.Run.Usage],
            ExperienceIds.StandardMerge => [CliCommands.StandardPreview.Usage, CliCommands.StandardBuild.Usage],
            ExperienceIds.AbMerge => [CliCommands.AbPreview.Usage, CliCommands.AbBuild.Usage],
            ExperienceIds.CtrlRamReplace => [CliCommands.CtrlRamPreview.Usage, CliCommands.CtrlRamBuild.Usage],
            _ => [InfoUsage, SelfTestUsage, ProfilesUsage, CliCommands.WorkflowsList.Usage, CliCommands.StandardPreview.Usage, CliCommands.StandardBuild.Usage,
                CliCommands.AbPreview.Usage, CliCommands.AbBuild.Usage, CliCommands.GeneralPreview.Usage, CliCommands.GeneralBuild.Usage,
                ValidateRuleUsage, RuleMappingsUsage, CliCommands.Run.Usage, CliCommands.CtrlRamPreview.Usage, CliCommands.CtrlRamBuild.Usage],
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
