// Copyright (c) 2026. All rights reserved.

using System.Security.AccessControl;
using System.Security.Principal;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class CustomizedMergeScriptRouteTests
{
    /// <summary>A damaged unrelated ledger cannot change a no-global build's bytes or issues from the base route.</summary>
    [Fact]
    public async Task EmptyGlobalsWithDamagedRevisionPreserveBaseBuild()
    {
        using TempWorkspace workspace = TempWorkspace.Create("customized-empty-ledger");
        (CompositionHostServices host, ActiveSessionSnapshot session, string _) = await PrepareAsync(workspace);
        _ = workspace.Write("local-state/user-scripts/script-globals.json", "{\"schemaVersion\":1,\"entries\":[]}"u8.ToArray());
        _ = workspace.Write("local-state/user-scripts/script-revision.json", "{}"u8.ToArray());

        await AssertMatchesBaseBuildAsync(workspace, host, session);
    }

    /// <summary>Read-only settings are sufficient when the global list is empty, even without an existing lock.</summary>
    [Fact]
    public async Task EmptyGlobalsWithUnwritableSettingsPreserveBaseBuild()
    {
        if (!OperatingSystem.IsWindows()) { throw new PlatformNotSupportedException("Windows directory ACL regression."); }
        using TempWorkspace workspace = TempWorkspace.Create("customized-empty-readonly");
        (CompositionHostServices host, ActiveSessionSnapshot session, string _) = await PrepareAsync(workspace);
        _ = workspace.Write("local-state/user-scripts/script-globals.json", "{\"schemaVersion\":1,\"entries\":[]}"u8.ToArray());
        DirectoryInfo settings = new(workspace.PathFor("local-state/user-scripts"));
        DirectorySecurity original = settings.GetAccessControl();
        DirectorySecurity readOnly = settings.GetAccessControl();
        readOnly.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.WorldSid, null),
            FileSystemRights.Write, AccessControlType.Deny));
        settings.SetAccessControl(readOnly);
        try
        {
            _ = Assert.Throws<UnauthorizedAccessException>(() => new FileStream(
                workspace.PathFor("local-state/user-scripts/.user-scripts.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite).Dispose());
            await AssertMatchesBaseBuildAsync(workspace, host, session);
        }
        finally
        {
            settings.SetAccessControl(original);
        }
    }

    /// <summary>Accepted bindings that the protocol cannot stage are named and refused before requesting consent.</summary>
    [Theory]
    [InlineData("input name", "other")]
    [InlineData("輸入", "other")]
    [InlineData("payload", "Payload")]
    [InlineData("long", "other")]
    public async Task AcceptedUnsupportedBindingRefusesBeforeConsent(string first, string second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        string firstId = first == "long" ? new string('a', 121) : first;
        using TempWorkspace workspace = TempWorkspace.Create("customized-script-binding");
        CompositionHostServices host = CompositionHostServices.Create(workspace.PathFor("local-state"));
        string source = workspace.Write("payload.bin", [0x10, 0x20]);
        GeneralAuthoringSessionPreparation prepared = await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(
            new CanonicalTestContext(host), "NT51950", GeneralTestDraftFactory.CreateMergeDraft("4",
                [GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(firstId, source, "0", "0", "2"),
                    GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(second, source, "0", "2", "2")], "0"),
            TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        await ConfigurePythonAsync(host);
        UserScriptIdentity script = await ImportExampleAsync(host);
        _ = await SelectGlobalAsync(host, script);
        string output = workspace.PathFor("output.bin");

        CompositionRunResult result = await RunAsync(host, session, output);

        Assert.False(result.Succeeded);
        CompositionIssue issue = Assert.Single(result.Report.Issues);
        Assert.Equal("composition.script.input-binding-unsupported", issue.Code);
        Assert.Equal(first == "payload" ? second : firstId, issue.OperationId);
        Assert.Contains(issue.OperationId!, issue.Message, StringComparison.Ordinal);
        Assert.Null(result.Report.UserScripts!.Confirmation);
        Assert.False(File.Exists(output));
        Assert.Equal([firstId, second], session.ExactCapability!.GeneralExecutionPlan!.InputBindings.Select(static binding => binding.BindingId));
    }

    private static async Task AssertMatchesBaseBuildAsync(TempWorkspace workspace, CompositionHostServices host,
        ActiveSessionSnapshot session)
    {
        string output = workspace.PathFor("output.bin");
        CompositionRunResult control = await CompositionExecutionTestSupport.Create(new CanonicalTestContext(host)).ExecuteAsync(
            new AcceptedCompositionExecutionRequest(session, new Dictionary<string, string>(StringComparer.Ordinal),
                build: true, outputPath: workspace.PathFor("control.bin")),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);

        CompositionRunResult result = await RunAsync(host, session, output);

        Assert.True(control.Succeeded, CompositionExecutionTestSupport.FormatIssues(control.Report.Issues));
        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        Assert.Equal(control.OutputBytes.ToArray(), result.OutputBytes.ToArray());
        Assert.Equivalent(control.Report.Issues, result.Report.Issues, strict: true);
        Assert.Equivalent(control.Report.Operations, result.Report.Operations, strict: true);
        Assert.Equivalent(control.Report.Mutations, result.Report.Mutations, strict: true);
        Assert.Null(result.Report.UserScripts);
        Assert.Equal(result.OutputBytes.ToArray(), await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
    }
}
