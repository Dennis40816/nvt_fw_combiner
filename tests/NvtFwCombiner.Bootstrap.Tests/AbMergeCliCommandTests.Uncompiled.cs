using System.Reflection;
using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>CLI refusal coverage for uncompiled AB Merge summaries.</summary>
public sealed partial class AbMergeCliCommandTests
{
    /// <summary>An uncompiled summary reports every issue without selecting topology or executing.</summary>
    [Theory]
    [InlineData("preview")]
    [InlineData("build")]
    public async Task UncompiledSummaryWithTopologyReportsIssuesAsync(string action)
    {
        ArgumentNullException.ThrowIfNull(action);
        CompositionHostServices host = BootstrapTestHost.Services;
        CapabilityProfileSummary summary = Assert.Single(
            host.CompositionCapabilityExperience.GetAbMergeProfileSummaries(),
            candidate => candidate.ProfileId == "nt51950-ab-merge-cascade") with
        {
            CompileSucceeded = false,
            IssueCodes = ["test.ab.compile.first", "test.ab.compile.second"],
        };
        Assert.NotEmpty(host.AbMergeAuthoring.GetTopologyChoices(summary.IcId));
        ICompositionCapabilityExperience capabilities =
            DispatchProxy.Create<ICompositionCapabilityExperience, StandardMergeCliCommandTests.CapturedCliProxy>();
        StandardMergeCliCommandTests.CapturedCliProxy proxy = (StandardMergeCliCommandTests.CapturedCliProxy)capabilities;
        proxy.Target = host.CompositionCapabilityExperience;
        proxy.Intercept = (method, result, _) =>
            method.Name == nameof(ICompositionCapabilityExperience.GetAbMergeProfileSummaries)
                ? (IReadOnlyList<CapabilityProfileSummary>)[summary]
                : result;
        CliChoiceRecordingExecution execution = new(host.CompositionExecution);
        CliCompositionServices services = new(capabilities, host.SavedRuleAuthoring,
            host.StandardMergeAuthoring, host.AbMergeAuthoring, host.CtrlRamAuthoring,
            host.GeneralAuthoring, host.CompositionOutputNaming, execution, host.ReadVendorOptions);
        using StringWriter output = new();
        using StringWriter error = new();

        int exitCode = await AbMergeCliCommandHandler.RunAsync(services, host.LocalFiles,
            [action, "--profile", summary.ProfileId], output, error, TestContext.Current.CancellationToken);

        Assert.Equal(70, exitCode);
        Assert.Equal(string.Join(Environment.NewLine,
            "Issues:",
            $"  test.ab.compile.first: AB Merge profile '{summary.ProfileId}' could not be compiled.",
            $"  test.ab.compile.second: AB Merge profile '{summary.ProfileId}' could not be compiled.",
            string.Empty), error.ToString());
        Assert.Empty(output.ToString());
        Assert.Empty(execution.Requests);
    }
}
