// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Tests;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Exercises the Composition script step with the catalog and staged runner.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>Consecutive globals under one run ID reacquire staging and consume the preceding output.</summary>
    [Fact]
    public async Task CompositionRunReusesStagingForOrderedCatalogScripts()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot snapshot = await fixture.SeedAsync(2);
        List<string> executed = [];
        ScriptRunner runner = new(async (command, token) =>
        {
            executed.Add(Path.GetFileName(command.Arguments[0]));
            string path = Path.Combine(command.WorkingDirectory, "work.bin");
            byte[] bytes = await ReadBytesAsync(path, token);
            bytes[0]++;
            await WriteBytesAsync(path, bytes, token);
            await WriteResultAsync(command.WorkingDirectory, """{"warnings":[{"message":"Inspect the result."}]}""", token);
        });
        ByteRange range = new(0, 1);
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", 1, 0),
            [new AddressSpace("source", 1, AddressSpaceMutability.Immutable), new AddressSpace("output-image", 1, AddressSpaceMutability.Mutable)],
            [CompositionOperation.CopyRange("copy", 10, "source", range, "output-image", range, OverlapPolicy.Reject, "Copy payload")]);
        CompiledComposition compiled = CompiledCompositionTestFactory.Create(plan,
            new("script-run", "1.0.0", "SyntheticIC", ExperienceIds.GeneralMerge, ExperienceIds.GeneralMerge, CompositionKind.Merge),
            "output.bin", nonReferenceArtifactClass: CompiledInputArtifactClass.Auxiliary);
        CompositionRunRequest request = new("script-run", compiled,
            [new InputArtifactBinding("source", "payload", "payload", "payload.bin", CompiledInputArtifactClass.Auxiliary)],
            "output.bin", userScriptRequest: new(snapshot.Revision, snapshot.Globals.Select(static item => item.Script.Sha256)));
        CompositionRunService service = new(new FakeArtifactReader(new Dictionary<string, byte[]> { ["payload"] = [3] }),
            new FakeClock([DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch]),
            new AtomicFileCompositionOutputWriter(fixture.Workspace.PathFor("output")), null, null,
            fixture.Catalog, new(CreateHost(fixture.Workspace, runner), fixture.Catalog));

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded);
        Assert.Equal(snapshot.Globals.Select(static item => item.Script.Name), executed);
        CompositionUserScriptRunSummary scripts = Assert.IsType<CompositionUserScriptRunSummary>(result.Report.UserScripts);
        Assert.Equal(snapshot.Globals.Select(static item => item.Script), scripts.Audit.Select(static step => step.Script));
        Assert.All(scripts.Audit, static step =>
            Assert.Equal(new UserScriptWarning(UserScriptWarningCode.Script, "Inspect the result."), Assert.Single(step.Warnings)));
        byte[] published = await ReadBytesAsync(fixture.Workspace.PathFor("output/output.bin"), TestContext.Current.CancellationToken);
        Assert.Equal<byte>([5], published);
    }
}
