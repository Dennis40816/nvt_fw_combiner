// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Application.Tests.UserScripts;

/// <summary>Input-slot copies are isolated while the existing mapping callback remains unique.</summary>
public sealed partial class UserScriptSequenceTests
{
    /// <summary>Two pre scripts update their named copies, then mapping sees both final snapshots.</summary>
    [Fact]
    public async Task PreScriptsAdoptIntoNamedInputCopies()
    {
        UserScriptSequenceStep first = Step("first.py");
        UserScriptSequenceStep second = Step("second.py");
        UserScriptSequenceStep firstSlot = new(first.Script, first.Language, first.Parameters, inputSlot: "a");
        UserScriptSequenceStep secondSlot = new(second.Script, second.Language, second.Parameters, inputSlot: "b");
        Host host = new();
        UserScriptSequence sequence = new(host, new Library(first, second));
        IReadOnlyDictionary<string, ReadOnlyMemory<byte>>? mapped = null;
        UserScriptSequenceRequest request = new(UserScriptRuleKind.User, ReadOnlyMemory<byte>.Empty,
            [firstSlot, secondSlot], [], [], [], null, CreateRequest,
            new Dictionary<string, ReadOnlyMemory<byte>> { ["a"] = new ReadOnlyMemory<byte>([10]), ["b"] = new ReadOnlyMemory<byte>([20]) },
            (inputs, token) =>
            {
                token.ThrowIfCancellationRequested();
                mapped = inputs;
                return ValueTask.FromResult(UserScriptMappingResult.Success(new ReadOnlyMemory<byte>([.. inputs["a"].ToArray(), .. inputs["b"].ToArray()])));
            }, allowedScriptHashes: [first.Script.Sha256, second.Script.Sha256]);

        UserScriptSequenceResult result = await sequence.RunAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.Complete, result.Code);
        Assert.Equal([10, 1, 20, 2], result.OutputBytes.ToArray());
        Assert.Equal([10, 1], Assert.IsType<IReadOnlyDictionary<string, ReadOnlyMemory<byte>>>(mapped, exactMatch: false)["a"].ToArray());
        Assert.Equal([20], host.Requests[1].WorkBytes.ToArray());
        Assert.Equal(["a", "b"], result.Audit.Select(static entry => entry.InputSlot));
        Assert.Equal([10], request.InputSlots!["a"].ToArray());
    }

    /// <summary>An undeclared pre slot cannot fall back to any other input or run a script.</summary>
    [Fact]
    public async Task UnknownPreInputSlotFailsWithoutHostInvocation()
    {
        UserScriptSequenceStep step = Step("pre.py");
        UserScriptSequenceStep missing = new(step.Script, step.Language, step.Parameters, inputSlot: "missing");
        Host host = new();
        UserScriptSequence sequence = new(host, new Library(step));
        UserScriptSequenceRequest request = new(UserScriptRuleKind.User, ReadOnlyMemory<byte>.Empty,
            [missing], [], [], [], null, CreateRequest,
            new Dictionary<string, ReadOnlyMemory<byte>> { ["source"] = new ReadOnlyMemory<byte>([1]) },
            (_, _) => throw new InvalidOperationException("Mapping cannot run."), allowedScriptHashes: [step.Script.Sha256]);

        UserScriptSequenceResult result = await sequence.RunAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptSequenceCode.InvalidStageRequest, result.Code);
        Assert.Empty(host.Requests);
        Assert.True(result.OutputBytes.IsEmpty);
    }

    /// <summary>A missing mapping callback is a rejected request, rather than an unreachable fallback.</summary>
    [Fact]
    public void MissingMappingCallbackIsRejected()
    {
        _ = Assert.Throws<ArgumentException>(() => new UserScriptSequenceRequest(UserScriptRuleKind.User,
            ReadOnlyMemory<byte>.Empty, [], [], [], [], null, CreateRequest));
    }
}
