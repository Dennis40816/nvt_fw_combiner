using System.Text;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Domain.Firmware.FirmwareFingerprintWriter;

namespace NvtFwCombiner.Application.ExternalTools;

public static partial class LegacyCombinerPostbuildPlanCompiler
{
    private const string IntegrityFingerprintFormat =
        "nfc.legacy-combiner.postbuild-plan.integrity.v1";

    /// <summary>
    /// Calculates one canonical identity over the selected postbuild plan and
    /// its maximum declared write authority for the supplied firmware capacity.
    /// </summary>
    public static string CalculateIntegrityFingerprint(
        LegacyCombinerPostbuildCommandPlan plan,
        long capacity)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        var builder = new StringBuilder();
        LegacyCombinerPostbuildProfile profile = plan.Profile;
        LegacyCombinerPostbuildPlanSelector selector = plan.Selector;
        AppendField(builder, "format", IntegrityFingerprintFormat);
        AppendField(builder, "profile.processor-id", profile.ProcessorId);
        AppendField(builder, "profile.ic-id", profile.IcId);
        AppendField(builder, "profile.tool-binding-id", profile.ToolBindingId);
        AppendField(builder, "profile.firmware-file-name", profile.FirmwareFileName);
        AppendEnum(builder, "profile.assembly-kind", profile.AssemblyKind);
        AppendField(
            builder,
            "profile.effective-common-fw-version",
            profile.EffectiveCommonFwVersion.ToString());
        AppendEnum(
            builder,
            "profile.firmware-config-write-route",
            profile.FirmwareConfigWriteRoute);
        AppendEnum(builder, "selector.kind", selector.Kind);
        AppendEnum(builder, "selector.branch", selector.Branch);
        AppendInteger(builder, "selector.minimum-count", selector.MinimumCount);
        AppendInteger(builder, "selector.maximum-count", selector.MaximumCount);
        AppendInteger(builder, "firmware.capacity", capacity);

        AppendInteger(builder, "command.count", plan.Commands.Count);
        for (int commandIndex = 0; commandIndex < plan.Commands.Count; commandIndex++)
        {
            LegacyCombinerPostbuildCommand command = plan.Commands[commandIndex];
            string commandPrefix =
                FormattableString.Invariant($"command.{commandIndex}");
            AppendField(builder, $"{commandPrefix}.id", command.CommandId);
            AppendEnum(builder, $"{commandPrefix}.family", command.Family);
            AppendField(builder, $"{commandPrefix}.mode", command.ModeArgument);
            AppendField(
                builder,
                $"{commandPrefix}.crc",
                command.CrcArgument ?? string.Empty);
            AppendInteger(
                builder,
                $"{commandPrefix}.block.count",
                command.Blocks.Count);
            for (int blockIndex = 0; blockIndex < command.Blocks.Count; blockIndex++)
            {
                LegacyCombinerBlockArgument block = command.Blocks[blockIndex];
                string blockPrefix = FormattableString.Invariant(
                    $"{commandPrefix}.block.{blockIndex}");
                AppendField(builder, $"{blockPrefix}.id", block.BlockId);
                AppendEnum(
                    builder,
                    $"{blockPrefix}.source-kind",
                    block.SourceKind);
                AppendField(
                    builder,
                    $"{blockPrefix}.source-file-name",
                    block.SourceFileName);
                AppendInteger(
                    builder,
                    $"{blockPrefix}.source-offset",
                    block.SourceOffset);
                AppendRange(
                    builder,
                    $"{blockPrefix}.firmware-range",
                    block.FirmwareRange);
                AppendField(
                    builder,
                    $"{blockPrefix}.staged-artifact-id",
                    block.StagedArtifactId ?? string.Empty);
            }
        }

        ByteRange[] stagedTargetRanges =
        [
            .. plan.Commands
                .SelectMany(static command => command.Blocks)
                .Where(static block =>
                    block.SourceKind is
                        LegacyCombinerBlockSourceKind.StagedFile or
                        LegacyCombinerBlockSourceKind.StagedArtifact)
                .Select(static block => block.FirmwareRange)
                .Distinct()
                .OrderBy(static range => range.Start)
                .ThenBy(static range => range.Length),
        ];
        IReadOnlyList<ExternalProcessorWriteRangeSection> writeSections =
            GetAllowedWriteRangeSectionsForStagedSources(
                plan,
                capacity,
                stagedTargetRanges,
                stagedTargetRanges);
        AppendInteger(
            builder,
            "write-section.count",
            writeSections.Count);
        for (int index = 0; index < writeSections.Count; index++)
        {
            ExternalProcessorWriteRangeSection section = writeSections[index];
            string prefix =
                FormattableString.Invariant($"write-section.{index}");
            AppendField(builder, $"{prefix}.id", section.SectionId);
            AppendRange(builder, $"{prefix}.range", section.Range);
            AppendRange(builder, $"{prefix}.source-range", section.SourceRange);
        }

        return CanonicalSha256.Compute(Encoding.UTF8.GetBytes(builder.ToString()));
    }
}
