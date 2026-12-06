using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Application report serialization preserves legacy issue shapes.</summary>
public sealed partial class ExclusiveMergeProjectionTests
{
    /// <summary>Both report paths omit empty arguments and preserve nonempty ordered arguments.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReportArgumentsArePresentOnlyWhenNonempty(bool diagnosticPreview, bool withArguments)
    {
        string[] arguments = withArguments ? ["row", "source.bin", "aaaaaaaaaaaa", "bbbbbbbbbbbb"] : [];
        CompositionIssue issue = new("warning", "Warning.", "row", CompositionIssueSeverity.Warning, arguments: arguments);
        GeneralReplaceDiagnosticPreviewSummary diagnostic = new(null,
            new CapabilityActionBlocker(CapabilityActionReadinessIssueCodes.PostbuildStageAuthorityMissing,
                CapabilityReadinessDimension.Execution, "parent", "POSTBUILD unavailable.",
                CapabilityReadinessNextAction.ReviewCompilation), []);
        CompositionRunReport report = new("run", "profile", "1.0.0", "NT-SYNTHETIC", "mode", "experience",
            CompositionKind.Replace, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, [], [], [], [issue],
            new OutputArtifactSummary("empty.bin", 0,
                "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", committed: false),
            diagnosticPreview: diagnosticPreview ? diagnostic : null);
        CompositionRunResult result = new(CompositionExecutionStatus.Succeeded, ReadOnlyMemory<byte>.Empty,
            report, null, null, null, null, null);

        using JsonDocument json = JsonDocument.Parse(diagnosticPreview
            ? CompositionRunReportJson.SerializeDiagnosticPreview(report)
            : CompositionRunReportJson.Serialize(result));
        JsonElement serialized = json.RootElement.GetProperty("Issues")[0];

        string[] expectedNames = withArguments
            ? ["Code", "Message", "Severity", "OperationId", "Arguments"]
            : ["Code", "Message", "Severity", "OperationId"];
        Assert.Equal(expectedNames, serialized.EnumerateObject().Select(static property => property.Name));
        Assert.Equal(issue.Code, serialized.GetProperty("Code").GetString());
        Assert.Equal(issue.Message, serialized.GetProperty("Message").GetString());
        Assert.Equal(issue.Severity, serialized.GetProperty("Severity").GetString());
        Assert.Equal(issue.OperationId, serialized.GetProperty("OperationId").GetString());
        Assert.Equal(arguments, withArguments
            ? serialized.GetProperty("Arguments").EnumerateArray().Select(static argument => argument.GetString())
            : []);
    }
}
