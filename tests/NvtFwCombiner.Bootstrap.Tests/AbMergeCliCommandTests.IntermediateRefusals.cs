// Copyright (c) 2026. All rights reserved.

using System.Reflection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>CLI handling of typed intermediate preparation failures.</summary>
public sealed partial class AbMergeCliCommandTests
{
    /// <summary>Rejected intermediate naming returns an error and exit 1 for default and explicit loose delivery.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task RejectedIntermediatePreparationReturnsCliErrorAsync(bool loose, bool explicitOutput)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-cli-intermediate-refusal");
        CompositionHostServices host = BootstrapTestHost.Services;
        ICompositionOutputNaming naming = DispatchProxy.Create<ICompositionOutputNaming, StandardMergeCliCommandTests.CapturedCliProxy>();
        StandardMergeCliCommandTests.CapturedCliProxy proxy = (StandardMergeCliCommandTests.CapturedCliProxy)naming;
        proxy.Target = host.CompositionOutputNaming;
        proxy.Intercept = (method, result, _) => method.Name == nameof(ICompositionOutputNaming.ResolveAcceptedBundleProposal)
            ? ((CompositionOutputBundleProposal?)null, (CompositionRefusal?)new CompositionRefusal([
                new CompositionIssue("ab-merge.intermediate.compilation-failed", "Rejected intermediate."),
            ]))
            : result;
        CliChoiceRecordingExecution execution = CaptureDeliveryExecution(host);
        CliCompositionServices services = new(host.CompositionCapabilityExperience, host.SavedRuleAuthoring,
            host.StandardMergeAuthoring, host.AbMergeAuthoring, host.CtrlRamAuthoring,
            host.GeneralAuthoring, naming, execution, host.ReadVendorOptions);
        string[] looseOptions = loose ? ["--loose-files"] : [];
        string[] outputOptions = explicitOutput ? ["--output", workspace.PathFor("output.bin")] : [];
        using StringWriter output = new();
        using StringWriter error = new();

        int exitCode = await AbMergeCliCommandHandler.RunAsync(services, host.LocalFiles,
            ["build", "--profile", "NT51929", "--dp-ab", workspace.Write("dp.bin", new byte[0x80000]),
                "--tp-a", workspace.Write("a.bin", CreateTp(0x80, 1)),
                "--tp-b", workspace.Write("b.bin", CreateTp(0x81, 2)),
                .. looseOptions,
                .. outputOptions],
            output, error, TestContext.Current.CancellationToken);

        Assert.Equal(1, exitCode);
        Assert.Equal("error: ab-merge.intermediate.compilation-failed: Rejected intermediate." + Environment.NewLine, error.ToString());
        Assert.Empty(output.ToString());
        Assert.Empty(execution.Requests);
        Assert.False(File.Exists(workspace.PathFor("output.bin")));
        Assert.Empty(Directory.EnumerateDirectories(workspace.Root));
    }
}
