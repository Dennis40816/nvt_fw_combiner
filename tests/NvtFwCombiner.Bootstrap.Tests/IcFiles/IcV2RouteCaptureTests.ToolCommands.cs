// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves the existing tool-command comparison used by the temporary capture owner.</summary>
public sealed partial class IcV2RouteCaptureTests
{
    internal static ImmutableArray<PlanDifference> CompareToolCommandFacts(
        IcLayout layout, IcExternalInvocation declaration,
        IReadOnlyList<LegacyCombinerPostbuildCommand> legacyCommands, string legacyInvocationId)
    {
        List<NeutralValue> expected =
        [
            new("tool.invocationId", legacyInvocationId),
            new("tool.commandCount", legacyCommands.Count.ToString(CultureInfo.InvariantCulture)),
        ];
        List<NeutralValue> actual =
        [
            new("tool.invocationId", declaration.InvocationId),
            new("tool.commandCount", declaration.Commands.Length.ToString(CultureInfo.InvariantCulture)),
        ];
        for (int commandIndex = 0; commandIndex < legacyCommands.Count; commandIndex++)
        {
            LegacyCombinerPostbuildCommand command = legacyCommands[commandIndex];
            string path = $"tool.commands[{commandIndex}]";
            expected.Add(new NeutralValue(path + ".id", command.CommandId));
            expected.Add(new NeutralValue(path + ".family", command.Family switch
            {
                LegacyCombinerCommandFamily.MergeMode => "merge-mode",
                LegacyCombinerCommandFamily.NormalMode => "normal-mode",
                LegacyCombinerCommandFamily.NtBasedNormalMode => "ntbased-normal-mode",
                LegacyCombinerCommandFamily.CrcOnlyMode => "crc-only-mode",
                _ => command.Family.ToString(),
            }));
            expected.Add(new NeutralValue(path + ".mode", command.ModeArgument));
            expected.Add(new NeutralValue(path + ".crc", command.CrcArgument));
            expected.Add(new NeutralValue(path + ".blockCount", command.Blocks.Count.ToString(CultureInfo.InvariantCulture)));
            for (int blockIndex = 0; blockIndex < command.Blocks.Count; blockIndex++)
            {
                LegacyCombinerBlockArgument block = command.Blocks[blockIndex];
                string blockPath = $"{path}.blocks[{blockIndex}]";
                expected.Add(new NeutralValue(blockPath + ".sourceSpace", block.SourceKind ==
                    LegacyCombinerBlockSourceKind.FirmwareImage
                    ? CompositionAddressSpaceIds.OutputImage
                    : block.StagedArtifactId ?? throw new InvalidDataException(
                        "Nonfirmware block lacks a declared staged artifact ID.")));
                expected.Add(new NeutralValue(blockPath + ".sourceOffset", block.SourceOffset.ToString(CultureInfo.InvariantCulture)));
                expected.Add(new NeutralValue(blockPath + ".sourceLength", block.FirmwareRange.Length.ToString(CultureInfo.InvariantCulture)));
                expected.Add(new NeutralValue(blockPath + ".targetSpace", CompositionAddressSpaceIds.OutputImage));
                expected.Add(new NeutralValue(blockPath + ".target", block.FirmwareRange.ToString()));
            }
        }

        for (int commandIndex = 0; commandIndex < declaration.Commands.Length; commandIndex++)
        {
            IcToolCommand command = declaration.Commands[commandIndex];
            string path = $"tool.commands[{commandIndex}]";
            actual.Add(new NeutralValue(path + ".id", command.Id));
            actual.Add(new NeutralValue(path + ".family", command.Parameters.Family));
            actual.Add(new NeutralValue(path + ".mode", command.Parameters.Mode));
            actual.Add(new NeutralValue(path + ".crc", command.Parameters.Crc));
            actual.Add(new NeutralValue(path + ".blockCount", command.Blocks.Length.ToString(CultureInfo.InvariantCulture)));
            for (int blockIndex = 0; blockIndex < command.Blocks.Length; blockIndex++)
            {
                IcStep block = command.Blocks[blockIndex];
                string blockPath = $"{path}.blocks[{blockIndex}]";
                actual.Add(new NeutralValue(blockPath + ".sourceSpace", block.From!.Space));
                actual.Add(new NeutralValue(blockPath + ".sourceOffset",
                    IcRuleRanges.Resolve(layout, block.From!).Range.Start.ToString(CultureInfo.InvariantCulture)));
                actual.Add(new NeutralValue(blockPath + ".sourceLength",
                    IcRuleRanges.Resolve(layout, block.From!).Range.Length.ToString(CultureInfo.InvariantCulture)));
                actual.Add(new NeutralValue(blockPath + ".targetSpace", block.To!.Space));
                actual.Add(new NeutralValue(blockPath + ".target", IcRuleRanges.Resolve(layout, block.To!).Range.ToString()));
            }
        }

        return NeutralPlanComparison.CompareContractValues(expected, actual);
    }

}
