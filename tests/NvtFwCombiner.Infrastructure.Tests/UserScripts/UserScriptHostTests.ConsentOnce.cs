// Copyright (c) 2026. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Run-local consent is the only host admission, including after an upgrade.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>A saved grant cannot admit either run around one explicitly consented invocation.</summary>
    [Fact]
    public async Task LegacySavedApprovalCannotAdmitCurrentOrLaterRun()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-consent");
        UserScriptRequest allowed = CreateRequest();
        UserScriptRequest unconfirmed = CreateRequest(allowed: []);
        byte[] legacy = Encoding.UTF8.GetBytes("{\"schemaVersion\":1,\"approvedSha256\":[\"" + allowed.Script.Sha256 + "\"]}");
        string path = workspace.Write("user/script-approvals.json", legacy);
        ScriptRunner runner = new();
        StagedExternalProcessorHost host = CreateHost(workspace, runner);

        UserScriptOutcome first = await host.RunUserScriptAsync(unconfirmed, TestContext.Current.CancellationToken);
        Assert.Equal(UserScriptOutcomeKind.ApprovalRequired, first.Kind);
        Assert.Equal(allowed.Script, first.Script);
        Assert.Empty(runner.Commands);
        Assert.False(Directory.Exists(workspace.PathFor("staging")));

        UserScriptOutcome admitted = await host.RunUserScriptAsync(allowed, TestContext.Current.CancellationToken);
        UserScriptOutcome next = await host.RunUserScriptAsync(unconfirmed, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Usable, admitted.Kind);
        Assert.Equal(allowed.WorkBytes.ToArray(), admitted.OutputBytes.ToArray());
        Assert.Equal(UserScriptOutcomeKind.ApprovalRequired, next.Kind);
        Assert.Equal(allowed.Script, next.Script);
        Assert.Equal(2, runner.Commands.Count);
        Assert.Equal(legacy, await ReadBytesAsync(path, TestContext.Current.CancellationToken));
    }
}
