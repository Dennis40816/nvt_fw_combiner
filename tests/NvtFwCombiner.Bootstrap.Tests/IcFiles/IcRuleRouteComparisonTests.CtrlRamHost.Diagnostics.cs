// Copyright (c) 2026. All rights reserved.

using System.Runtime.CompilerServices;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains the complete process result before the adapter shortens its failure message.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    // Test-only observation preserves the loaded host, staging, runner and returned result.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_processRunner")]
    private static extern ref IExternalProcessRunner CtrlRamProcessRunner(StagedExternalProcessorHost host);

    private sealed class CtrlRamDiagnosticProcessRunner(IExternalProcessRunner inner) : IExternalProcessRunner
    {
        /// <summary>Prints the original result and returns it unchanged to the staged host.</summary>
        public async ValueTask<ExternalProcessResult> RunAsync(
            ExternalProcessStartInfo startInfo, CancellationToken cancellationToken)
        {
            ExternalProcessResult result = await inner.RunAsync(startInfo, cancellationToken);
            TestContext.Current.TestOutputHelper!.WriteLine(
                $"External process result: exit={result.ExitCode}; timedOut={result.TimedOut}; cleanup={result.Cleanup}");
            TestContext.Current.TestOutputHelper!.WriteLine("stdout:" + Environment.NewLine + result.StandardOutput);
            TestContext.Current.TestOutputHelper!.WriteLine("stderr:" + Environment.NewLine + result.StandardError);
            return result;
        }
    }
}
