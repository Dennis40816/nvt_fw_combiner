// Copyright (c) 2026. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Application.Tests.UserScripts;

/// <summary>Preparation identity and mapping exception custody.</summary>
public sealed partial class UserScriptSequenceTests
{
    /// <summary>A malformed grant fails at preparation with the grant diagnostic.</summary>
    [Fact]
    public void InvalidGrantStopsPreparation()
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() =>
            new UserScriptRunPreparationRequest(allowedScriptHashes: [new string('A', 63) + "G"]));

        Assert.Equal(new ArgumentException("A script grant must contain exactly 64 hexadecimal characters.",
            "hashes").Message, error.Message);
    }

    /// <summary>Mapping exceptions keep the completed pre script and every not-started step.</summary>
    [Fact]
    public async Task MappingExceptionAfterPreRetainsAuditWithoutOutput()
    {
        UserScriptSequenceStep pre = Step("pre.py");
        UserScriptSequenceStep post = Step("post.py");
        Host host = new();
        UserScriptSequence sequence = new(host, new Library(pre, post));

        UserScriptSequenceResult result = await sequence.RunAsync(Request(pre: [pre], post: [post],
            map: static (_, _) => throw new IOException("Mapping port failed.")), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.MappingFailed, result.Code);
        Assert.Equal("rule.execute.failed", result.MappingFailureCode);
        Assert.True(result.OutputBytes.IsEmpty);
        Assert.Equal([UserScriptSequenceDisposition.Ran, UserScriptSequenceDisposition.NotStarted],
            result.Audit.Select(static entry => entry.Disposition));
        Assert.NotNull(result.Audit[0].AfterSha256);
        _ = Assert.Single(host.Requests);
    }

    /// <summary>Two imported names share hash approval but each source is verified and each step runs.</summary>
    [Fact]
    public async Task TwoNamesWithOneApprovedHashVerifyBothSourcesAndRunBoth()
    {
        UserScriptSequenceStep first = Step("first.py", "same source");
        UserScriptSequenceStep second = Step("second.py", "same source");
        Library library = new(first, second);
        library.Sources[first.Script] = Encoding.UTF8.GetBytes("same source");
        library.Sources[second.Script] = Encoding.UTF8.GetBytes("same source");
        Host host = new();
        UserScriptSequence sequence = new(host, library);

        UserScriptSequenceResult result = await sequence.RunAsync(Request(post: [first, second]), TestContext.Current.CancellationToken);

        Assert.Equal(first.Script.Sha256, second.Script.Sha256);
        Assert.Equal(UserScriptSequenceCode.Complete, result.Code);
        Assert.Equal(2, library.Reads);
        Assert.Equal([first.Script, second.Script], host.Requests.Select(static request => request.Script));
    }

    /// <summary>Unapproved aliases report one missing hash while retaining both name-specific audit entries.</summary>
    [Fact]
    public async Task TwoNamesWithOneUnapprovedHashRequireOneGrant()
    {
        UserScriptSequenceStep first = Step("first.py", "same source");
        UserScriptSequenceStep second = Step("second.py", "same source");
        Host host = new();
        Library library = new(first, second);
        library.Sources[first.Script] = Encoding.UTF8.GetBytes("same source");
        library.Sources[second.Script] = Encoding.UTF8.GetBytes("same source");
        UserScriptSequence sequence = new(host, library);

        UserScriptSequenceResult result = await sequence.RunAsync(Request(post: [first, second], allowed: []), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.ApprovalRequired, result.Code);
        Assert.Equal(first.Script.Sha256, Assert.Single(result.MissingApprovalHashes));
        Assert.Equal([first.Script, second.Script], result.Audit.Select(static entry => entry.Script));
        Assert.Equal(2, library.Reads);
        Assert.Empty(host.Requests);
    }
}
