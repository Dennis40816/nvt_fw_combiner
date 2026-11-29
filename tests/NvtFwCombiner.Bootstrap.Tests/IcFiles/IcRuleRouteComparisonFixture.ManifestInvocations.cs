// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Globalization;
using System.Text.Json;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static partial class IcRuleRouteComparisonFixture
{
    // Independent of the product operation: command identity and every argv
    // come from the host catalog; geometry is admitted only by the IC compiler.
    internal static IcResolvedProcessor ResolveManifestProcessor(
        IcExternalInvocation declaration, OverlapPolicy overlap = OverlapPolicy.ReplaceExisting)
    {
        ExternalCombinerInvocationProfile[] matches = [.. ExternalCombinerInvocationCatalog.All.Where(
            host => host.ProcessorId == declaration.InvocationId)];
        if (matches is not [ExternalCombinerInvocationProfile host])
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference,
                declaration.Stage.Mark, "manifest.invocation", declaration.InvocationId));
        }

        using FileStream stream = File.OpenRead(RepositoryPaths.FromRepositoryRoot(
            "external-tools", declaration.ToolId, declaration.Tool.Version!, "manifest.json"));
        using JsonDocument document = JsonDocument.Parse(stream);
        JsonElement manifest = document.RootElement;
        string toolId = manifest.GetProperty("toolId").GetString()!;
        string version = manifest.GetProperty("toolVersion").GetString()!;
        string platform = manifest.GetProperty("platform").GetString()!;
        Assert.Equal(host.ToolBindingId, manifest.GetProperty("toolBindingId").GetString());
        Assert.Equal(declaration.ToolId, toolId);
        Assert.Equal(declaration.Tool.Version, version);
        Assert.Equal(declaration.Tool.Platform, platform);
        Assert.Equal(declaration.Tool.Architecture, platform.Split('-')[^1]);
        IcToolCommand command = Assert.Single(declaration.Commands);
        Assert.Empty(command.Blocks);
        Assert.Equal(host.InputMode, command.Parameters.Family);
        string crc = Assert.IsType<string>(command.Parameters.Crc);
        long bOffset = Assert.IsType<long>(command.Parameters.BOffset);
        string[] declaredArguments =
        [
            command.Parameters.Mode, crc,
            .. command.Parameters.ArtifactOrder.Select(static id => "{staging.artifact." + id + "}"),
            "{staging.outputBin}", "0x" + bOffset.ToString("X", CultureInfo.InvariantCulture),
        ];
        Assert.Equal<string>(host.ArgumentTemplate, declaredArguments);
        return new IcResolvedProcessor(host.ProcessorId, host.ToolBindingId, null, overlap)
        {
            ManifestInvocation = new IcResolvedManifestInvocation(host.ProcessorId, host.ToolBindingId, toolId,
                new IcToolMetadata(version, platform.Split('-')[^1], platform), host.InputMode, host.ArgumentTemplate),
        };
    }
}
