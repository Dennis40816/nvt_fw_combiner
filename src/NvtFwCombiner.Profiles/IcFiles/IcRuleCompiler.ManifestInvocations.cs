// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

// Trusted caller projection of a successful closed host-catalog lookup, never
// loaded from a rule or saved script. It is admission evidence, not a payload.
internal sealed class IcResolvedManifestInvocation(
    string processorId, string toolBindingId, string toolId, IcToolMetadata tool,
    string inputMode, IEnumerable<string> arguments)
{
    internal string ProcessorId { get; } = processorId;
    internal string ToolBindingId { get; } = toolBindingId;
    internal string ToolId { get; } = toolId;
    internal IcToolMetadata Tool { get; } = tool;
    internal string InputMode { get; } = inputMode;
    internal ImmutableArray<string> Arguments { get; } = [.. arguments];
}

internal static partial class IcRuleCompiler
{
    private static void AdmitResolvedProcessor(
        IcRuleSelection selection, IcExternalInvocation declaration, IcResolvedProcessor processor)
    {
        bool manifest = declaration.Commands.Any(static command => command.Parameters.Family == "input-output-file");
        if (processor.ManifestInvocation is not { } resolution)
        {
            if (processor.Protocol is null)
            {
                throw BankError(selection, IcFileErrorCode.MissingFact,
                    manifest ? "resolved manifest invocation" : "resolved postbuild protocol");
            }

            if (manifest)
            {
                throw BankError(selection, IcFileErrorCode.InvalidField, "manifest.protocol");
            }

            return;
        }

        RequireManifest(manifest && declaration.Commands is [IcToolCommand], "manifest.command-family");
        RequireManifest(processor.Protocol is null, "manifest.protocol");
        RequireManifest(declaration.Kind == "legacy-combiner-v1" && declaration.Pre.IsEmpty &&
            declaration.Placement is null && processor.Placement is null &&
            processor.WriteSections.IsEmpty && processor.Assertions.IsEmpty, "manifest.shape");
        RequireManifest(declaration.InvocationId == resolution.ProcessorId &&
            processor.ProcessorId == resolution.ProcessorId, "manifest.processor");
        RequireManifest(declaration.ToolId == resolution.ToolId && declaration.Tool == resolution.Tool &&
            !string.IsNullOrWhiteSpace(resolution.Tool.Version) &&
            processor.ToolBindingId == resolution.ToolBindingId &&
            resolution.ToolBindingId == resolution.ToolId + "-" + resolution.Tool.Version, "manifest.tool-binding");
        IcToolCommand command = declaration.Commands[0];
        RequireManifest(command.Blocks.IsEmpty, "manifest.firmware-blocks");
        IcToolParameters parameters = command.Parameters;
        RequireManifest(parameters.Family == resolution.InputMode && resolution.Arguments.Length == 6,
            "manifest.command-family");
        RequireManifest(parameters.Mode == resolution.Arguments[0], "manifest.command.mode");
        RequireManifest(parameters.Crc == resolution.Arguments[1], "manifest.command.crc");
        RequireManifest(parameters.ArtifactOrder.SequenceEqual(["a-bank", "b-bank"]) &&
            resolution.Arguments[2] == "{staging.artifact.a-bank}" &&
            resolution.Arguments[3] == "{staging.artifact.b-bank}" &&
            resolution.Arguments[4] == "{staging.outputBin}", "manifest.command.artifact-order");
        RequireManifest(parameters.BOffset is > 0 && resolution.Arguments[5] ==
            "0x" + parameters.BOffset.Value.ToString("X", CultureInfo.InvariantCulture), "manifest.command.b-offset");
        AdmitManifestGeometry(selection, declaration, parameters.BOffset.GetValueOrDefault());

        void RequireManifest(bool condition, string subject)
        {
            if (!condition)
            {
                throw BankError(selection, IcFileErrorCode.InvalidField, subject);
            }
        }
    }

    private static void AdmitManifestGeometry(IcRuleSelection selection, IcExternalInvocation declaration, long delta)
    {
        IcAddressedRange stage = IcRuleRanges.Resolve(selection.Layout, declaration.Stage);
        RequireGeometry(stage.Space == "ab-combiner-work" && stage.Range == new ByteRange(0, checked(2 * delta)), "manifest.stage");
        RequireGeometry(selection.Layout.Banks.Length == 2 && selection.Layout.Banks.Any(static bank => bank.Id == "a-bank" && bank.Start == 0) &&
            selection.Layout.Banks.Any(bank => bank.Id == "b-bank" && bank.Start == delta) &&
            selection.Layout.Regions.TryGetValue("a-bank", out IcRegion? a) && a.Origin == "map" &&
            a.Range == new ByteRange(0, delta) &&
            selection.Layout.Regions.TryGetValue("b-bank", out IcRegion? b) && b.Origin == "map" && b.Space == a.Space &&
            b.Range == new ByteRange(delta, delta), "manifest.banks");
        RequireGeometry(declaration.MayRead.Length == 1 &&
            IcRuleRanges.Resolve(selection.Layout, declaration.MayRead[0]) == stage, "manifest.read-range");
        IcAddressedRange[] writes = [.. declaration.MayWrite.Select(endpoint => IcRuleRanges.Resolve(selection.Layout, endpoint))];
        RequireGeometry(writes.SequenceEqual<IcAddressedRange>(
        [
            new(stage.Space, new ByteRange(checked(delta + 0xA100), sizeof(uint))),
            new(stage.Space, new ByteRange(checked(delta + 0xA110), sizeof(uint))),
            new(stage.Space, new ByteRange(checked(delta + 0xA130), sizeof(uint))),
        ]), "manifest.write-ranges");
        RequireGeometry(declaration.Artifacts.Length == 2, "manifest.artifacts");
        for (int index = 0; index < declaration.Artifacts.Length; index++)
        {
            IcToolArtifact artifact = declaration.Artifacts[index];
            RequireGeometry(artifact.Id == (index == 0 ? "a-bank" : "b-bank") && artifact.Basename is null &&
                IcRuleRanges.Resolve(selection.Layout, artifact.From) == new IcAddressedRange(
                    CompositionAddressSpaceIds.OutputImage, new ByteRange(checked(index * delta), delta)), "manifest.artifacts");
        }

        void RequireGeometry(bool condition, string subject)
        {
            if (!condition)
            {
                throw BankError(selection, IcFileErrorCode.InvalidField, subject);
            }
        }
    }
}
