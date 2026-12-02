// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Application.Tests.UserScripts;

/// <summary>Failure, cancellation and immutable audit behavior.</summary>
public sealed partial class UserScriptSequenceTests
{
    /// <summary>The second post failure discards output while retaining earlier and failing evidence.</summary>
    [Fact]
    public async Task SecondPostFailureRetainsAuditAndReturnsNoOutput()
    {
        UserScriptSequenceStep first = Step("post1.py");
        UserScriptSequenceStep second = Step("post2.py");
        UserScriptSequenceStep global = Step("global.py");
        Host host = new() { FailName = second.Script.Name };
        UserScriptSequence sequence = new(host, new Library(first, second, global), new Approvals());

        UserScriptSequenceResult result = await sequence.RunAsync(Request(post: [first, second], global: [global]),
            TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.ScriptFailed, result.Code);
        Assert.True(result.OutputBytes.IsEmpty);
        Assert.Equal([UserScriptSequenceDisposition.Ran, UserScriptSequenceDisposition.Failed, UserScriptSequenceDisposition.NotStarted],
            result.Audit.Select(entry => entry.Disposition));
        Assert.Equal(2, host.Requests.Count);
        Assert.Equal(7, result.Audit[1].ExitCode);
        Assert.Equal(UserScriptFailureReason.NonZeroExit, result.Audit[1].FailureReason);
        Assert.Equal("synthetic-interpreter", result.Audit[0].InterpreterPath);
        Assert.Equal("synthetic-version", result.Audit[0].InterpreterVersion);
        Assert.Equal(TimeSpan.FromTicks(7), result.Audit[0].Duration);
        Assert.Equal("{\"value\":7}", result.Audit[0].Parameters.GetRawText());
        Assert.Equal([UserScriptWarningCode.Script, UserScriptWarningCode.LengthChanged],
            result.Audit[0].Warnings.Select(static warning => warning.Code));
        Assert.Equal(["synthetic-note"], result.Audit[0].Notes);
        Assert.NotNull(result.Audit[0].BeforeSha256);
        Assert.NotNull(result.Audit[0].AfterSha256);
    }

    /// <summary>Cancellation before admission performs no source or host work.</summary>
    [Fact]
    public async Task CancellationBeforeRunProducesNoOutput()
    {
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        Host host = new();
        Library library = new();
        UserScriptSequence sequence = new(host, library, new Approvals());

        UserScriptSequenceResult result = await sequence.RunAsync(Request(), cancellation.Token);

        Assert.Equal(UserScriptSequenceCode.Cancelled, result.Code);
        Assert.True(result.OutputBytes.IsEmpty);
        Assert.Empty(host.Requests);
        Assert.Equal(0, library.Reads);
    }

    /// <summary>The token reaches an active host step; cancellation prevents all later scripts.</summary>
    [Fact]
    public async Task CancellationDuringScriptRetainsCancelledEntry()
    {
        using CancellationTokenSource cancellation = new();
        UserScriptSequenceStep first = Step("first.py");
        UserScriptSequenceStep second = Step("second.py");
        Host host = new()
        {
            BeforeRunAsync = (_, token) =>
            {
                cancellation.Cancel();
                token.ThrowIfCancellationRequested();
                return ValueTask.CompletedTask;
            },
        };
        UserScriptSequence sequence = new(host, new Library(first, second), new Approvals());

        UserScriptSequenceResult result = await sequence.RunAsync(Request(post: [first, second]), cancellation.Token);

        Assert.Equal(UserScriptSequenceCode.Cancelled, result.Code);
        Assert.True(result.OutputBytes.IsEmpty);
        _ = Assert.Single(host.Requests);
        Assert.Equal([UserScriptSequenceDisposition.Cancelled, UserScriptSequenceDisposition.NotStarted],
            result.Audit.Select(entry => entry.Disposition));
    }

    /// <summary>A cancellation observed after mapping prevents the first post script.</summary>
    [Fact]
    public async Task CancellationBetweenStagesPreventsPostExecution()
    {
        using CancellationTokenSource cancellation = new();
        UserScriptSequenceStep post = Step("post.py");
        Host host = new();
        UserScriptSequence sequence = new(host, new Library(post), new Approvals());

        UserScriptSequenceResult result = await sequence.RunAsync(Request(post: [post], map: (bytes, _) =>
        {
            cancellation.Cancel();
            return ValueTask.FromResult(UserScriptMappingResult.Success(bytes));
        }), cancellation.Token);

        Assert.Equal(UserScriptSequenceCode.Cancelled, result.Code);
        Assert.True(result.OutputBytes.IsEmpty);
        Assert.Empty(host.Requests);
    }

    /// <summary>Mapping refusal exposes its typed code without scripts or partial bytes.</summary>
    [Fact]
    public async Task MappingFailureReturnsNoOutput()
    {
        Host host = new();
        UserScriptSequence sequence = new(host, new Library(), new Approvals());

        UserScriptSequenceResult result = await sequence.RunAsync(Request(map: (_, _) =>
            ValueTask.FromResult(UserScriptMappingResult.Refused("mapping.source-too-short"))), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.MappingFailed, result.Code);
        Assert.Equal("mapping.source-too-short", result.MappingFailureCode);
        Assert.True(result.OutputBytes.IsEmpty);
        Assert.Empty(host.Requests);
    }

    /// <summary>Corrupt approval storage is a typed failure and cannot start a script.</summary>
    [Fact]
    public async Task ApprovalStorageFailureNeverStartsHost()
    {
        UserScriptSequenceStep post = Step("post.py");
        Host host = new();
        UserScriptSequence sequence = new(host, new Library(post),
            new Approvals() { Failure = UserScriptStoreFailure.InvalidApprovalDocument });

        UserScriptSequenceResult result = await sequence.RunAsync(Request(post: [post]), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.ApprovalStoreFailure, result.Code);
        Assert.Equal(UserScriptStoreFailure.InvalidApprovalDocument, result.StoreFailure);
        Assert.True(result.OutputBytes.IsEmpty);
        Assert.Empty(host.Requests);
    }

    /// <summary>Unverifiable source stops the sequence during admission.</summary>
    [Fact]
    public async Task LibraryHashFailureNeverStartsHost()
    {
        UserScriptSequenceStep post = Step("post.py");
        Host host = new();
        UserScriptSequence sequence = new(host, new Library() { Failure = UserScriptStoreFailure.HashMismatch }, new Approvals());

        UserScriptSequenceResult result = await sequence.RunAsync(Request(post: [post]), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.LibraryFailure, result.Code);
        Assert.Equal(UserScriptStoreFailure.HashMismatch, result.StoreFailure);
        Assert.True(result.OutputBytes.IsEmpty);
        Assert.Empty(host.Requests);
    }

    /// <summary>A request builder cannot redirect a global step to another phase or identity.</summary>
    [Fact]
    public async Task InvalidStageRequestNeverStartsHost()
    {
        UserScriptSequenceStep global = Step("global.py");
        Host host = new();
        UserScriptSequence sequence = new(host, new Library(global), new Approvals());

        UserScriptSequenceResult result = await sequence.RunAsync(Request(global: [global],
            createRequest: invocation => CreateRequest(invocation with { Phase = UserScriptPhase.Post })),
            TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.InvalidStageRequest, result.Code);
        Assert.True(result.OutputBytes.IsEmpty);
        Assert.Empty(host.Requests);
    }

    /// <summary>Every stable terminal code has an explicit behavioral contract and test in this suite.</summary>
    [Fact]
    public void StableSequenceCodesHaveCompleteCoverage()
    {
        Assert.Equal([UserScriptSequenceCode.Complete, UserScriptSequenceCode.ApprovalRequired,
            UserScriptSequenceCode.LibraryFailure, UserScriptSequenceCode.ApprovalStoreFailure,
            UserScriptSequenceCode.ScriptFailed, UserScriptSequenceCode.MappingFailed,
            UserScriptSequenceCode.Cancelled, UserScriptSequenceCode.BuiltInScriptsForbidden,
            UserScriptSequenceCode.InvalidStageRequest], Enum.GetValues<UserScriptSequenceCode>());
        Assert.Equal([UserScriptWarningCode.Script, UserScriptWarningCode.OutsideWriteRange,
            UserScriptWarningCode.LengthChanged, UserScriptWarningCode.InputCopyChanged], Enum.GetValues<UserScriptWarningCode>());
        Assert.Equal([UserScriptSequenceDisposition.NotStarted, UserScriptSequenceDisposition.Ran,
            UserScriptSequenceDisposition.Failed, UserScriptSequenceDisposition.SkippedByRule,
            UserScriptSequenceDisposition.NotApplicable, UserScriptSequenceDisposition.Cancelled],
            Enum.GetValues<UserScriptSequenceDisposition>());
        Assert.Equal([UserScriptStoreFailure.InvalidName, UserScriptStoreFailure.NameCaseConflict,
            UserScriptStoreFailure.UnsafePath, UserScriptStoreFailure.TooLarge, UserScriptStoreFailure.NotFound,
            UserScriptStoreFailure.HashMismatch, UserScriptStoreFailure.InvalidApprovalDocument,
            UserScriptStoreFailure.Unavailable, UserScriptStoreFailure.StaleRevision,
            UserScriptStoreFailure.DuplicateScript, UserScriptStoreFailure.InvalidTimeout,
            UserScriptStoreFailure.InterpreterNotFound, UserScriptStoreFailure.InterpreterLanguageMismatch,
            UserScriptStoreFailure.InUse, UserScriptStoreFailure.InvalidGlobals,
            UserScriptStoreFailure.InvalidInterpreterPath], Enum.GetValues<UserScriptStoreFailure>());
    }

    /// <summary>Length changes remain usable and the next step receives exactly the adopted work bytes.</summary>
    [Fact]
    public async Task ChangedLengthFlowsToNextScript()
    {
        UserScriptSequenceStep first = Step("first.py");
        UserScriptSequenceStep second = Step("second.py");
        Host host = new() { OutputOverride = [] };
        UserScriptSequence sequence = new(host, new Library(first, second), new Approvals());

        UserScriptSequenceResult result = await sequence.RunAsync(Request(post: [first, second]), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.Complete, result.Code);
        Assert.True(result.OutputBytes.IsEmpty);
        Assert.True(host.Requests[1].WorkBytes.IsEmpty);
        Assert.Equal(-2, result.Audit[0].LengthChange);
        Assert.Contains(result.Audit[0].Warnings, warning => warning.Code == UserScriptWarningCode.LengthChanged);
    }
}
