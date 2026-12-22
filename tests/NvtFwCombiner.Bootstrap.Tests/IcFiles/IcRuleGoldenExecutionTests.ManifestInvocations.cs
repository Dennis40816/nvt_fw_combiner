// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the actual host-expanded AB argv with the independently selected catalog command.</summary>
public sealed partial class IcRuleGoldenExecutionTests
{
    private static void AssertManifestExecutedCommand(ExternalProcessorInvocation invocation, ExternalProcessorResult result)
    {
        if (invocation.ProtocolPlan is not null)
        {
            return;
        }

        ExternalCombinerInvocationProfile host = Assert.Single(ExternalCombinerInvocationCatalog.All,
            profile => profile.ProcessorId == invocation.ProcessorId && profile.ToolBindingId == invocation.ToolBindingId);
        ExternalProcessInvocation command = Assert.Single(result.ExecutedCommands);
        Assert.Equal(6, host.ArgumentTemplate.Count);
        Assert.True(ExternalCombinerStagingTokens.TryGetArtifactId(host.ArgumentTemplate[2], out string a));
        Assert.True(ExternalCombinerStagingTokens.TryGetArtifactId(host.ArgumentTemplate[3], out string b));
        Assert.Equal<string>(
        [
            host.ArgumentTemplate[0], host.ArgumentTemplate[1],
            Path.Combine(command.WorkingDirectory, "artifact-" + a + ".bin"),
            Path.Combine(command.WorkingDirectory, "artifact-" + b + ".bin"),
            Path.Combine(command.WorkingDirectory, "output.bin"), host.ArgumentTemplate[5],
        ], command.Arguments);
    }
}
