// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class CustomizedMergeScriptRouteTests
{
    private static async Task<(CompositionHostServices Host, ActiveSessionSnapshot Session, string Source)> PrepareAsync(
        TempWorkspace workspace)
    {
        CompositionHostServices host = CompositionHostServices.Create(workspace.PathFor("local-state"));
        byte[] original = [0x10, 0x20, 0x30, 0x40];
        string source = workspace.Write("payload.bin", original);
        GeneralAuthoringSessionPreparation prepared = await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(
            new CanonicalTestContext(host), "NT51950", GeneralTestDraftFactory.CreateMergeDraft("6",
                [GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                    "payload", source, "2", "2", "2", acceptedFileStamp: FileStamp.FromBytes(original))], "0"),
            TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        return (host, Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession), source);
    }

    private static async Task<UserScriptIdentity> ImportExampleAsync(CompositionHostServices host)
    {
        UserScriptLibraryResult result = await host.UserScriptCatalog.ImportAsync("customized-merge.py",
            RepositoryPaths.FromRepositoryRoot("docs", "user-scripts", "customized-merge.py"),
            TestContext.Current.CancellationToken);
        Assert.Null(result.Failure);
        return Assert.IsType<UserScriptIdentity>(result.Identity);
    }

    private static async Task<long> SelectGlobalAsync(CompositionHostServices host, UserScriptIdentity script)
    {
        UserScriptCatalogSnapshot before = Assert.IsType<UserScriptCatalogResult.Ready>(
            await host.UserScriptCatalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Snapshot;
        UserScriptCatalogSnapshot saved = Assert.IsType<UserScriptCatalogResult.Ready>(
            await host.UserScriptCatalog.SaveGlobalsAsync(new([new UserScriptGlobalEntry(script)], before.Revision),
                TestContext.Current.CancellationToken)).Snapshot;
        return saved.Revision;
    }

    private static async Task ConfigurePythonAsync(CompositionHostServices host, string? path = null)
    {
        string python = path ?? Assert.IsType<string>(UserScriptInterpreterResolver.FindExecutable(
            OperatingSystem.IsWindows() ? "python.exe" : "python3"));
        UserScriptInterpreterSettingsResult.Ready before = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(
            await host.UserScriptInterpreterSettings.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
        _ = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(
            await host.UserScriptInterpreterSettings.SaveInterpreterSettingsAsync(
                new(new UserScriptInterpreterSettings(PythonPath: python), before.Revision), TestContext.Current.CancellationToken));
    }

    private static ValueTask<CompositionRunResult> RunAsync(CompositionHostServices host, ActiveSessionSnapshot session,
        string output, long? revision = null, IEnumerable<string>? hashes = null)
    {
        return host.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(session, new Dictionary<string, string>(StringComparer.Ordinal),
                build: true, outputPath: output, allowedScriptHashes: hashes, userScriptSettingsRevision: revision),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
    }
}
