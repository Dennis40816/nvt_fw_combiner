// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Shared UI fixture sizes; long lists contain exactly 500 rows without timing assertions.</summary>
public enum UiPortSample
{
    /// <summary>A small populated example.</summary>
    Normal,
    /// <summary>An intentionally empty collection.</summary>
    Empty,
    /// <summary>A 500-row collection.</summary>
    LongList,
}

internal static class UiPortSamples
{
    internal static string BaseHash => new('a', 64);
    internal static string OtherHash => new('b', 64);

    internal static int Count(UiPortSample sample)
    {
        return sample switch
        {
            UiPortSample.Normal => 2,
            UiPortSample.Empty => 0,
            UiPortSample.LongList => 500,
            _ => throw new ArgumentOutOfRangeException(nameof(sample)),
        };
    }

    internal static string Id(int index)
    {
        return index.ToString(CultureInfo.InvariantCulture);
    }

    internal static UiPortMessage Message(string code)
    {
        return new UiPortMessage(code, []);
    }

    internal static IcFileStateSnapshot State(UiPortSample sample)
    {
        return new IcFileStateSnapshot([.. Enumerable.Range(0, Count(sample)).Select(File)], []);
    }

    internal static ValueTask<UserScriptMappingResult> MapScriptBytesAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(UserScriptMappingResult.Success(bytes));
    }

    internal static UserScriptRequest CreateScriptRequest(UserScriptSequenceInvocation invocation)
    {
        return new UserScriptRequest("demo-run", "DEMO-IC", new UserScriptRule("user-demo", "rule.yaml"),
            invocation.StepNumber, invocation.Phase, invocation.Step.Parameters, invocation.Step.Script,
            invocation.Step.Language, invocation.ScriptBytes, invocation.WorkBytes, [], [], [], [],
            allowedScriptHashes: invocation.AllowedScriptHashes);
    }

    private static IcFileState File(int index)
    {
        return index == 0
            ? new IcFileState("demo-0", "ic/demo-0.yaml", IcFileOrigin.BuiltIn, [])
            : new IcFileState("demo-" + Id(index), "ic/demo-" + Id(index) + ".yaml", IcFileOrigin.Override,
                [new IcFileValueChange("size", IcFileOrigin.Override,
                    new IcFileLocation("overrides/demo.yaml", 7, 3),
                    new RuleValue.Number(4096), new RuleValue.Number(8192))]);
    }
}
