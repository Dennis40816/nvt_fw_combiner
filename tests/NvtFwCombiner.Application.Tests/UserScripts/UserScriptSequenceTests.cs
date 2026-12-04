// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Application.Tests.UserScripts;

/// <summary>Order, byte hand-over, applicability and aggregate approval behavior.</summary>
public sealed partial class UserScriptSequenceTests
{
    /// <summary>Two scripts per phase see the preceding bytes, around the existing mapping stage.</summary>
    [Fact]
    public async Task TwoScriptsPerPhasePreserveOrderAndBytes()
    {
        UserScriptSequenceStep a = Step("pre1.py");
        UserScriptSequenceStep b = Step("pre2.py");
        UserScriptSequenceStep c = Step("post1.py");
        UserScriptSequenceStep d = Step("post2.py");
        UserScriptSequenceStep e = Step("global1.py");
        UserScriptSequenceStep f = Step("global2.py");
        Host host = new();
        UserScriptSequence sequence = new(host, new Library(a, b, c, d, e, f), new Approvals());

        UserScriptSequenceResult result = await sequence.RunAsync(Request([a, b], [c, d], [e, f]), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.Complete, result.Code);
        Assert.Equal([0, 1, 2, 9, 3, 6], result.OutputBytes.ToArray());
        Assert.Equal(["pre1.py", "pre2.py", "post1.py", "post2.py", "global1.py", "global2.py"],
            host.Requests.Select(request => request.Script.Name));
        Assert.Equal([UserScriptPhase.Pre, UserScriptPhase.Pre, UserScriptPhase.Post, UserScriptPhase.Post,
            UserScriptPhase.Global, UserScriptPhase.Global], host.Requests.Select(request => request.Phase));
        Assert.Equal([0, 1, 2, 3, 4, 5], result.Audit.Select(entry => entry.StepNumber));
        Assert.Equal([0, 1, 2, 9], host.Requests[2].WorkBytes.ToArray());
        Assert.Equal([0, 1, 2, 9, 3, 5], host.Requests[^1].WorkBytes.ToArray());
        Assert.All(result.Audit, entry => Assert.Equal(UserScriptSequenceDisposition.Ran, entry.Disposition));
    }

    /// <summary>Skipped globals need no source or approval and remain in the audit.</summary>
    [Fact]
    public async Task RuleSkipRetainsGlobalAuditWithoutReadingOrExecutingSource()
    {
        UserScriptSequenceStep skipped = Step("skip.py");
        UserScriptSequenceStep active = Step("active.py");
        Library library = new(active);
        Host host = new();
        Approvals approvals = new(false);
        _ = approvals.Hashes.Add(active.Script.Sha256);
        UserScriptSequence sequence = new(host, library, approvals);

        UserScriptSequenceResult result = await sequence.RunAsync(Request(global: [skipped, active], skipped: [skipped.Script]),
            TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.Complete, result.Code);
        Assert.Equal(UserScriptSequenceDisposition.SkippedByRule, result.Audit[0].Disposition);
        Assert.Null(result.Audit[0].InterpreterPath);
        Assert.Equal(UserScriptSequenceDisposition.Ran, result.Audit[1].Disposition);
        Assert.Equal(active.Script, Assert.Single(host.Requests).Script);
        Assert.Equal(1, library.Reads);
    }

    /// <summary>Every built-in kind omits globals and never calls the script host.</summary>
    [Fact]
    public async Task BuiltInGlobalsAreNotApplicable()
    {
        UserScriptSequenceStep global = Step("global.py");
        Library library = new();
        Host host = new();
        UserScriptSequence sequence = new(host, library, new Approvals(false));

        UserScriptSequenceResult result = await sequence.RunAsync(Request(global: [global], kind: UserScriptRuleKind.BuiltIn),
            TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.Complete, result.Code);
        Assert.Equal(UserScriptSequenceDisposition.NotApplicable, Assert.Single(result.Audit).Disposition);
        Assert.Empty(host.Requests);
        Assert.Equal(0, library.Reads);
        Assert.Equal([0, 9], result.OutputBytes.ToArray());
    }

    /// <summary>Local scripts on built-in requests are a typed refusal before mapping or host execution.</summary>
    [Fact]
    public async Task BuiltInLocalScriptsAreRefused()
    {
        UserScriptSequenceStep step = Step("local.py");
        Host host = new();
        UserScriptSequence sequence = new(host, new Library(), new Approvals());

        UserScriptSequenceResult result = await sequence.RunAsync(Request(pre: [step], kind: UserScriptRuleKind.BuiltIn),
            TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.BuiltInScriptsForbidden, result.Code);
        Assert.Empty(host.Requests);
        Assert.True(result.OutputBytes.IsEmpty);
    }

    /// <summary>Missing hashes across all phases are deduplicated before any process or mapping starts.</summary>
    [Fact]
    public async Task AllMissingHashesAreAggregatedBeforeFirstStart()
    {
        UserScriptSequenceStep pre = Step("pre.py");
        UserScriptSequenceStep post = Step("post.py");
        UserScriptSequenceStep global = Step("global.py");
        Host host = new();
        UserScriptSequence sequence = new(host, new Library(pre, post, global), new Approvals(false));
        bool mappingStarted = false;

        UserScriptSequenceResult result = await sequence.RunAsync(Request([pre, pre], [post], [global], map: (bytes, token) =>
        {
            mappingStarted = true;
            return MapAsync(bytes, token);
        }), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.ApprovalRequired, result.Code);
        Assert.Equal([pre.Script.Sha256, post.Script.Sha256, global.Script.Sha256], result.MissingApprovalHashes);
        Assert.Empty(host.Requests);
        Assert.False(mappingStarted);
        Assert.True(result.OutputBytes.IsEmpty);
    }

    /// <summary>Changed content under the same name is a new hash requiring its own approval.</summary>
    [Fact]
    public async Task ChangedContentRequiresNewApproval()
    {
        UserScriptSequenceStep original = Step("script.py");
        UserScriptSequenceStep changed = Step("script.py", "changed source");
        Library library = new(original, changed);
        library.Sources[changed.Script] = System.Text.Encoding.UTF8.GetBytes("changed source");
        Approvals approvals = new(false);
        _ = approvals.Hashes.Add(original.Script.Sha256);
        Host host = new();
        UserScriptSequence sequence = new(host, library, approvals);

        UserScriptSequenceResult result = await sequence.RunAsync(Request(post: [changed]), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.ApprovalRequired, result.Code);
        Assert.Equal([changed.Script.Sha256], result.MissingApprovalHashes);
        Assert.Empty(host.Requests);
    }

    /// <summary>Caller collection changes and attempted audit mutation cannot change the admitted snapshot.</summary>
    [Fact]
    public async Task RequestAndAuditCollectionsAreOwnedSnapshots()
    {
        UserScriptSequenceStep post = Step("post.py");
        List<UserScriptSequenceStep> ordered = [post];
        UserScriptSequenceRequest request = Request(post: ordered);
        ordered.Clear();
        UserScriptSequence sequence = new(new Host(), new Library(post), new Approvals());

        UserScriptSequenceResult result = await sequence.RunAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(post.Script, Assert.Single(result.Audit).Script);
        _ = Assert.Throws<NotSupportedException>(() => ((IList<UserScriptSequenceAudit>)result.Audit).Clear());
        _ = Assert.Throws<NotSupportedException>(() => ((IList<UserScriptWarning>)result.Audit[0].Warnings).Clear());
        _ = Assert.Throws<NotSupportedException>(() => ((IList<string>)result.Audit[0].InterpreterArguments).Clear());
    }
}
