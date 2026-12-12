// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Checks the script sequence independently of the retired CLI envelope.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>Pre, post, global and skipped scripts retain the complete frozen audit and output identity.</summary>
    [Fact]
    public async Task AllScriptPhasesMatchFrozenAudit()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CancellationToken token = TestContext.Current.CancellationToken;
        UserScriptLibrary library = new(workspace.PathFor("user"), new ManualTimeProvider());
        using JsonDocument parameters = JsonDocument.Parse("{}");
        async Task<UserScriptSequenceStep> ImportAsync(string name, string? slot = null)
        {
            string path = workspace.Write(name, Encoding.UTF8.GetBytes("# " + name + "\n"));
            UserScriptLibraryResult imported = await library.ImportAsync(name, path, token);
            return new(Assert.IsType<UserScriptIdentity>(imported.Identity), UserScriptLanguage.Python,
                parameters.RootElement, inputSlot: slot);
        }

        UserScriptSequenceStep pre = await ImportAsync("pre.py", "source");
        UserScriptSequenceStep post = await ImportAsync("post.py");
        UserScriptSequenceStep global = await ImportAsync("global.py");
        UserScriptSequenceStep skipped = await ImportAsync("skipped.py");
        ScriptRunner runner = new(async (command, cancellation) =>
        {
            string path = Path.Combine(command.WorkingDirectory, "work.bin");
            byte[] bytes = await ReadBytesAsync(path, cancellation);
            bytes[0]++;
            await WriteBytesAsync(path, bytes, cancellation);
        });
        UserScriptSequence sequence = new(CreateHost(workspace, runner), library);
        UserScriptSequenceRequest request = new(UserScriptRuleKind.User, new ReadOnlyMemory<byte>([1]),
            [pre], [post], [global, skipped], [skipped.Script],
            static (bytes, _) => ValueTask.FromResult(UserScriptMappingResult.Success(new ReadOnlyMemory<byte>([bytes.Span[0], .. new byte[31]]))),
            static step => new UserScriptRequest($"rule-build-0-{Guid.Empty:N}-{step.StepNumber}",
                "SYNTHETIC-IC", new("script-rule", "rule.yaml"), step.StepNumber, step.Phase, step.Step.Parameters,
                step.Step.Script, step.Step.Language, step.ScriptBytes, step.WorkBytes, [], [], [],
                [new UserScriptRange("work", 0, 1)], step.Step.TimeoutSeconds, step.AllowedScriptHashes),
            allowedScriptHashes: [pre.Script.Sha256, post.Script.Sha256, global.Script.Sha256]);

        UserScriptSequenceResult result = await sequence.RunAsync(request, token);

        Assert.Equal(UserScriptSequenceCode.Complete, result.Code);
        Assert.Equal<byte>([4, .. new byte[31]], result.OutputBytes.ToArray());
        string expectedPath = Path.Combine(RepositoryPaths.FindRepositoryRoot(),
            "tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/RuleRunScriptReport.golden.json");
        using JsonDocument expected = JsonDocument.Parse(await ReadBytesAsync(expectedPath, token));
        Assert.Equal(expected.RootElement.GetProperty("sha256").GetString(), CanonicalSha256.Compute(result.OutputBytes.Span));
        string actual = JsonSerializer.Serialize(new UserScriptRunAudit([.. result.Audit]), AuditJson)
            .Replace(JsonEncodedText.Encode(workspace.Root).ToString(), "WORKSPACE", StringComparison.Ordinal)
            .Replace("\\\\", "/", StringComparison.Ordinal);
        Assert.Equal(expected.RootElement.GetProperty("userScripts").GetRawText(), actual);
        Assert.Equal(6, runner.Commands.Count);
        Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("staging")));
        Assert.False(File.Exists(workspace.PathFor("user/script-approvals.json")));
    }

    private static readonly JsonSerializerOptions AuditJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };
}
