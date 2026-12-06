// Copyright (c) 2026. All rights reserved.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Application.Tests.UserScripts;

/// <summary>Deterministic script sequence tests with in-memory ports and no installed interpreter.</summary>
public sealed partial class UserScriptSequenceTests
{
    private static UserScriptSequenceStep Step(string name, string? source = null)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(source ?? name);
        using JsonDocument parameters = JsonDocument.Parse("{\"value\":7}");
        return new(new(name, Convert.ToHexStringLower(SHA256.HashData(bytes))), UserScriptLanguage.Python,
            parameters.RootElement);
    }

    private static UserScriptSequenceRequest Request(IEnumerable<UserScriptSequenceStep>? pre = null,
        IEnumerable<UserScriptSequenceStep>? post = null, IEnumerable<UserScriptSequenceStep>? global = null,
        IEnumerable<UserScriptIdentity>? skipped = null, UserScriptRuleKind kind = UserScriptRuleKind.User,
        Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask<UserScriptMappingResult>>? map = null,
        Func<UserScriptSequenceInvocation, UserScriptRequest>? createRequest = null,
        IEnumerable<string>? allowed = null)
    {
        return new(kind, new ReadOnlyMemory<byte>([0]), pre ?? [], post ?? [], global ?? [], skipped ?? [],
            map ?? MapAsync, createRequest ?? CreateRequest,
            allowedScriptHashes: allowed ?? (pre ?? []).Concat(post ?? []).Concat(global ?? []).Select(step => step.Script.Sha256));
    }

    private static ValueTask<UserScriptMappingResult> MapAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(UserScriptMappingResult.Success(new ReadOnlyMemory<byte>([.. bytes.ToArray(), 9])));
    }

    private static UserScriptRequest CreateRequest(UserScriptSequenceInvocation invocation)
    {
        return new("sequence-" + invocation.StepNumber, "SyntheticIC", new("user-rule", "rule.json"),
            invocation.StepNumber, invocation.Phase, invocation.Step.Parameters, invocation.Step.Script,
            invocation.Step.Language, invocation.ScriptBytes, invocation.WorkBytes, [], [], [], [], invocation.Step.TimeoutSeconds, allowedScriptHashes: invocation.AllowedScriptHashes);
    }

    private sealed class Library : IUserScriptLibrary
    {
        // Each test owns this dictionary and mutates it only in arrange, before a sequential run.
        internal Dictionary<UserScriptIdentity, byte[]> Sources { get; } = [];
        internal UserScriptStoreFailure? Failure { get; init; }
        internal int Reads { get; private set; }
        internal Action? BeforeRead { get; init; }

        internal Library(params UserScriptSequenceStep[] steps)
        {
            foreach (UserScriptSequenceStep step in steps)
            {
                Sources[step.Script] = Encoding.UTF8.GetBytes(step.Script.Name);
            }
        }

        public ValueTask<UserScriptLibraryResult> ImportAsync(string name, string sourcePath, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(UserScriptLibraryResult.Refused(UserScriptStoreFailure.Unavailable));
        }

        public ValueTask<UserScriptLibraryResult> ReadAsync(UserScriptIdentity identity, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Reads++;
            BeforeRead?.Invoke();
            return ValueTask.FromResult(Failure is { } failure
                ? UserScriptLibraryResult.Refused(failure)
                : UserScriptLibraryResult.Success(identity, Sources[identity]));
        }
    }

    private sealed class Host : IUserScriptHost
    {
        // The owning sequence calls this fake sequentially. All evidence is invocation-local.
        internal List<UserScriptRequest> Requests { get; } = [];
        internal Func<UserScriptRequest, CancellationToken, ValueTask>? BeforeRunAsync { get; init; }
        internal string? FailName { get; init; }
        internal UserScriptStoreFailure? StoreFailure { get; init; }
        internal byte[]? OutputOverride { get; init; }
        internal Func<UserScriptRequest, UserScriptMutationAudit>? Mutation { get; init; }
        internal ManualTimeProvider Clock { get; } = new();

        public async ValueTask<UserScriptOutcome> RunUserScriptAsync(UserScriptRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            if (BeforeRunAsync is not null)
            {
                await BeforeRunAsync(request, cancellationToken);
            }

            long start = Clock.GetTimestamp();
            Clock.Advance(TimeSpan.FromTicks(7));
            byte[] output = OutputOverride ?? [.. request.WorkBytes.ToArray(), checked((byte)(request.StepNumber + 1))];
            UserScriptExecutionAudit execution = new(request.Script, request.Phase, request.StepNumber, request.Parameters,
                new ExternalProcessInvocation("synthetic-interpreter", "synthetic-staging", ["script", "request.json"]),
                "synthetic-version", FailName == request.Script.Name ? 7 : 0, Clock.GetElapsedTime(start), "stderr",
                Hash(request.WorkBytes.Span), Hash(output));
            return FailName == request.Script.Name
                ? UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.NonZeroExit, "synthetic-failure", execution, StoreFailure)
                : UserScriptOutcome.FromAudit(output, Mutation?.Invoke(request) ?? new(request.WorkBytes.Length, [], [], []), execution,
                    [new UserScriptWarning(UserScriptWarningCode.Script, "synthetic-warning")], ["synthetic-note"]);
        }

        private static string Hash(ReadOnlySpan<byte> bytes)
        {
            return Convert.ToHexStringLower(SHA256.HashData(bytes));
        }
    }
}
