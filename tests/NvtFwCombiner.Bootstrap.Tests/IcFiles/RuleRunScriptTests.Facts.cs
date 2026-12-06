// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>The request adapter and final check stage consume canonical declarations and final bytes.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>Regions, access, fields, original input identity, write allowance and length are projected once.</summary>
    [Fact]
    public async Task RuleRunBuildsProtocolFactsFromCanonicalDeclarations()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonElement protocol = default;
        ScriptRunner runner = new(async (command, token) =>
        {
            using JsonDocument request = JsonDocument.Parse(await ReadBytesAsync(Path.Combine(command.WorkingDirectory, "request.json"), token));
            protocol = request.RootElement.Clone();
        });
        IcRuleCatalog catalog = RuleCatalog();
        IcFacts ic = catalog.Ics["ic/synthetic.yaml"];
        IcLayout layout = ic.Layouts["flash"];
        SourceMark mark = new(1, 1);
        IcMetadataField decoded = new("version", "scalar", false,
            new IcLocator.Range(new IcEndpoint.Absolute("output-image", new ByteRange(0, 1), mark)), [],
            IcDocument.Map(IcDocument.Value(RestrictedYamlReader.Read("decoder: \"u8le\"\n"))));
        IcMetadataField unavailable = decoded with
        {
            Id = "unavailable",
            Declaration = IcDocument.Map(IcDocument.Value(RestrictedYamlReader.Read("decoder: \"unsupported\"\n")))
        };
        layout = layout with
        {
            Fields = [new IcLocatedField("version", "version", false, decoded),
            new IcLocatedField("unavailable", "unavailable", false, unavailable)]
        };
        catalog = catalog with { Ics = catalog.Ics.SetItem(ic.SourcePath, ic with { Layouts = ic.Layouts.SetItem(layout.Id, layout) }) };
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false, supplied: catalog);
        using RuleRunService service = fixture.CreateService();

        _ = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        JsonElement region = Assert.Single(protocol.GetProperty("regions").EnumerateArray());
        Assert.Equal("flash", region.GetProperty("name").GetString());
        Assert.Equal("write", region.GetProperty("access").GetString());
        Assert.Equal("work", region.GetProperty("addressSpace").GetString());
        Assert.Equal(32, region.GetProperty("end").GetInt64());
        Assert.Equal(1, protocol.GetProperty("fields")[0].GetProperty("value").GetInt32());
        Assert.Equal(JsonValueKind.Null, protocol.GetProperty("fields")[1].GetProperty("value").ValueKind);
        JsonElement input = Assert.Single(protocol.GetProperty("inputs").EnumerateArray());
        Assert.Equal(1, input.GetProperty("length").GetInt64());
        Assert.Equal("4bf5122f344554c53bde2ebb8cd2b7e3d1600ad631c385a5d7cce23c7785459a", input.GetProperty("sha256").GetString());
        Assert.Equal(1, Assert.Single(protocol.GetProperty("writable").EnumerateArray()).GetProperty("end").GetInt64());
        Assert.Equal(32, protocol.GetProperty("outputLength").GetInt64());
    }

    /// <summary>Known integrity mismatches are observed on the final scripted image and retained as warnings.</summary>
    [Fact]
    public async Task RuleRunChecksIntegrityAfterTheLastGlobal()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new(IncrementWorkAsync);
        IcRuleCatalog catalog = RuleCatalog();
        IcFacts ic = catalog.Ics["ic/synthetic.yaml"];
        IcLayout layout = ic.Layouts["flash"] with
        {
            Checks = [new IcCheck("sum", new IcAddressedRange("output-image", new ByteRange(28, 4)),
                [new IcAddressedRange("output-image", new ByteRange(0, 28))], false, "checksum32", null)],
        };
        catalog = catalog with { Ics = catalog.Ics.SetItem(ic.SourcePath, ic with { Layouts = ic.Layouts.SetItem(layout.Id, layout) }) };
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false, supplied: catalog);
        using RuleRunService service = fixture.CreateService();
        SourceMark mark = new(1, 1);
        SavedRuleStep.BuiltIn checksum = new(new IcStep(IcStepKind.Patch, "stored-checksum", new IcWhen([]), OverlapPolicy.ReplaceExisting, mark)
        {
            To = new IcEndpoint.Region("output-image", "flash", 28, 4, mark),
            Encoding = "u32le",
            Scalar = "0xffffffff",
        });
        SavedRuleDocument document = fixture.Document with { Post = [checksum] };
        _ = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(Assert.IsType<string>(
            SavedRuleWriter.Write(document, SavedRuleScope.UserRule).Value)));

        RuleRunResult.Completed completed = Assert.IsType<RuleRunResult.Completed>(
            await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal([2, .. new byte[27], 0xFF, 0xFF, 0xFF, 0xFF], await ReadBytesAsync(completed.Receipt.OutputId, TestContext.Current.CancellationToken));
        Assert.Contains(completed.Report.Checks, static issue => issue.Code == "rule.saved.integrity-mismatch" &&
            issue.Severity == CompositionIssueSeverity.Warning);
    }

    /// <summary>A changed pre length is handed back to the same compiler and then adopted by mapping.</summary>
    [Fact]
    public async Task RuleRunRecompilesInputLengthAfterPreScript()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new(async (command, token) =>
        {
            using JsonDocument protocol = JsonDocument.Parse(await ReadBytesAsync(Path.Combine(command.WorkingDirectory, "request.json"), token));
            if (protocol.RootElement.GetProperty("step").GetProperty("phase").GetString() == "pre")
            {
                await WriteBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), new ReadOnlyMemory<byte>([7, 8]), token);
            }
        });
        RuleFixture fixture = await RuleAsync(workspace, runner, globalScripts: false);
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Completed completed = Assert.IsType<RuleRunResult.Completed>(
            await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal([7, .. new byte[31]], await ReadBytesAsync(completed.Receipt.OutputId, TestContext.Current.CancellationToken));
        Assert.Contains(completed.Report.Checks, static issue => issue.Code == "user-rule.script.length-changed");
        Assert.Equal(2, Assert.IsType<RuleRunScriptAudit>(completed.Report.UserScripts).Steps[0].ResultLength);
        CompositionIssueLocation location = Assert.Single(Assert.Single(completed.Report.CheckEvidence,
            static issue => issue.Cause.Code == "user-rule.script.outside-declared-range").Locations);
        Assert.Equal("source", location.AddressSpaceId);
        Assert.Equal("source", location.SlotId);
        Assert.Equal(new ByteRange(1, 1), location.SourceRange);
        Assert.Null(location.OutputRange);
    }
    /// <summary>A built-in compiled execution cannot reach the attached user/global sequence.</summary>
    [Fact]
    public async Task BuiltInRuleExecutionStartsNoUserProcess()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new();
        RuleFixture fixture = await RuleAsync(workspace, runner);
        using RuleRunService service = fixture.CreateService();
        string path = workspace.Write("input.bin", new byte[16]);
        RuleRunRequest request = new(new RuleReference.BuiltIn("merge-flash", "SYNTHETIC-IC", []),
            ImmutableDictionary<string, string>.Empty.Add("source", path), []);
        RuleRunDeclaration declaration = Assert.IsType<RuleRunDeclaration>((await fixture.Adapter.ResolveAsync(request, TestContext.Current.CancellationToken)).Value);
        ImmutableDictionary<string, RuleRunSnapshot> snapshots = Assert.IsType<ImmutableDictionary<string, RuleRunSnapshot>>(
            (await fixture.Adapter.BindAsync(request, declaration, TestContext.Current.CancellationToken)).Value);
        RuleRunPreparation preparation = Assert.IsType<RuleRunPreparation>(
            (await fixture.Adapter.PrepareAsync(request, declaration, snapshots, TestContext.Current.CancellationToken)).Value);
        RuleRunLoweredPlan lowered = Assert.IsType<RuleRunLoweredPlan>(
            (await fixture.Adapter.CompileAsync(preparation.Handle, TestContext.Current.CancellationToken)).Value);
        BoundRunRule bound = new(new SourceRunRule(declaration), snapshots.ToImmutableDictionary(static pair => pair.Key,
            static pair => new RuleRunInput(pair.Value.Path, pair.Value.Bytes, new FileStamp(pair.Value.Bytes.Length, pair.Value.Sha256))));
        CompiledRunRule compiled = new(new AdmittedRunRule(bound, new RuleRunAdmissionState(preparation, null, null), []), lowered.Plan, "built-in");
        RuleRunApplicationStages stages = new(fixture.Adapter, new FileContentSnapshotInspector([workspace.Root]),
            new ProtectedCompositionDestinationProvider(), new ManualTimeProvider(), new SavedRunCheckPolicy(),
            new UserScriptSequence(CreateHost(workspace, runner), new UserScriptLibrary(workspace.PathFor("user"), new ManualTimeProvider())));

        RuleRunStageResult<ExecutedRunRule> result = await stages.ExecuteAsync(
            new RuleRunContext(request, new AuthoringRevision(1), DateTimeOffset.UnixEpoch), compiled, TestContext.Current.CancellationToken);

        ExecutedRunRule executed = Assert.IsType<ExecutedRunRule>(result.Value);
        Assert.Null(result.Outcome);
        Assert.Null(preparation.Scripts);
        Assert.Null(executed.UserScripts);
        Assert.Empty(runner.Commands);
    }

    /// <summary>A shortened image retains readable bytes and warns when a known final check loses its carrier.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task ShortenedScriptOutputWarnsForUnreadableIntegrityWithoutDiscardingBytes(int length)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new((command, token) =>
            WriteBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"),
                new ReadOnlyMemory<byte>([.. Enumerable.Repeat((byte)9, length)]), token));
        IcRuleCatalog catalog = RuleCatalog();
        IcFacts ic = catalog.Ics["ic/synthetic.yaml"];
        IcLayout layout = ic.Layouts["flash"] with
        {
            Checks = [new IcCheck("sum", new IcAddressedRange("output-image", new ByteRange(28, 4)),
                [new IcAddressedRange("output-image", new ByteRange(0, 28))], false, "checksum32", null)],
        };
        catalog = catalog with { Ics = catalog.Ics.SetItem(ic.SourcePath, ic with { Layouts = ic.Layouts.SetItem(layout.Id, layout) }) };
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false, supplied: catalog);
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Completed completed = Assert.IsType<RuleRunResult.Completed>(
            await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal(Enumerable.Repeat((byte)9, length), await ReadBytesAsync(completed.Receipt.OutputId, TestContext.Current.CancellationToken));
        Assert.Contains(completed.Report.Checks, static issue => issue.Code == "rule.saved.integrity-unreadable" &&
            issue.Severity == CompositionIssueSeverity.Warning);
        Assert.Contains(completed.Report.Checks, static issue => issue.Code == "user-rule.script.length-changed");
    }

    /// <summary>A script before a later mapping is pre even when another mapping precedes it in the document.</summary>
    [Fact]
    public async Task PositionalScriptPhaseUsesTheRemainingMappingSteps()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new();
        RuleFixture fixture = await RuleAsync(workspace, runner, globalScripts: false);
        using RuleRunService service = fixture.CreateService();
        SavedRuleStep.BuiltIn mapping = MappingStep();
        SavedRuleDocument document = fixture.Document with
        {
            Pre = [],
            Post = [],
            Steps = [mapping, RuleScript(fixture.Pre, "pre", "source") with { Phase = null },
                mapping with { Declaration = mapping.Declaration with { Id = "second-mapping" } },
                RuleScript(fixture.Post, "post") with { Phase = null }],
        };
        _ = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(Assert.IsType<string>(
            SavedRuleWriter.Write(document, SavedRuleScope.UserRule).Value)));
        RuleRunDeclaration declaration = Assert.IsType<RuleRunDeclaration>(
            (await fixture.Adapter.ResolveAsync(fixture.Request, TestContext.Current.CancellationToken)).Value);
        ImmutableDictionary<string, RuleRunSnapshot> inputs = Assert.IsType<ImmutableDictionary<string, RuleRunSnapshot>>(
            (await fixture.Adapter.BindAsync(fixture.Request, declaration, TestContext.Current.CancellationToken)).Value);

        RuleRunPreparation prepared = Assert.IsType<RuleRunPreparation>(
            (await fixture.Adapter.PrepareAsync(fixture.Request, declaration, inputs, TestContext.Current.CancellationToken)).Value);

        RuleRunScripts scripts = Assert.IsType<RuleRunScripts>(prepared.Scripts);
        Assert.Equal(fixture.Pre, Assert.Single(scripts.Pre).Script);
        Assert.Equal(fixture.Post, Assert.Single(scripts.Post).Script);
        Assert.Empty(runner.Commands);
    }

    /// <summary>Unknown integrity algorithms are never treated as none or silently published.</summary>
    [Fact]
    public async Task UnsupportedFinalIntegrityCannotPublishScriptOutput()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new(IncrementWorkAsync);
        IcRuleCatalog catalog = RuleCatalog();
        IcFacts ic = catalog.Ics["ic/synthetic.yaml"];
        IcLayout layout = ic.Layouts["flash"] with
        {
            Checks = [new IcCheck("unknown", new IcAddressedRange("output-image", new ByteRange(28, 4)),
                [new IcAddressedRange("output-image", new ByteRange(0, 28))], false, "unknown", null)],
        };
        catalog = catalog with { Ics = catalog.Ics.SetItem(ic.SourcePath, ic with { Layouts = ic.Layouts.SetItem(layout.Id, layout) }) };
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false, supplied: catalog);
        using RuleRunService service = fixture.CreateService();
        string destination = workspace.Write("output/example.bin", [0xA5]);
        _ = Directory.CreateDirectory(workspace.PathFor("staging"));

        RuleRunResult.Blocked blocked = Assert.IsType<RuleRunResult.Blocked>(
            await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal("rule.saved.integrity-algorithm-unsupported", blocked.Code);
        Assert.Equal([0xA5], await ReadBytesAsync(destination, TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("staging")));
    }


    /// <summary>Refusal in any phase retains imported facts, stops later scripts and publishes no reusable output.</summary>
    [Theory]
    [InlineData("pre", false, 0, 2)]
    [InlineData("pre", true, 0, 2)]
    [InlineData("post", false, 1, 4)]
    [InlineData("post", true, 1, 4)]
    [InlineData("global", false, 2, 6)]
    [InlineData("global", true, 2, 6)]
    public async Task RuleRunOutsideWriteRefusesPublicationInEveryPhase(string targetPhase, bool existingOutput, int failedStep, int commands)
    {
        ArgumentNullException.ThrowIfNull(targetPhase);
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] changed = [];
        ScriptRunner runner = new(async (command, token) =>
        {
            using JsonDocument protocol = JsonDocument.Parse(await ReadBytesAsync(Path.Combine(command.WorkingDirectory, "request.json"), token));
            if (protocol.RootElement.GetProperty("step").GetProperty("phase").GetString() == targetPhase)
            {
                changed = await ReadBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), token);
                changed[^1] = 9;
                await WriteBytesAsync(Path.Combine(command.WorkingDirectory, "work.bin"), changed, token);
            }
        });
        RuleFixture fixture = await RuleAsync(workspace, runner);
        _ = workspace.Write("input.bin", [1, 2]);
        string destination = existingOutput ? workspace.Write("output/example.bin", [0xA5]) : workspace.PathFor("output/example.bin");
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Failed result = Assert.IsType<RuleRunResult.Failed>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal("rule.script.script-failed", result.Code);
        RuleRunScriptAudit audit = Assert.IsType<RuleRunScriptAudit>(result.UserScripts);
        UserScriptSequenceAudit failed = audit.Steps[failedStep];
        Assert.Equal(UserScriptSequenceDisposition.Failed, failed.Disposition);
        Assert.Equal(UserScriptFailureReason.OutputMutationNotAllowed, failed.FailureReason);
        Assert.Equal(changed.Length, failed.OriginalLength);
        Assert.Equal(changed.Length, failed.ResultLength);
        Assert.Equal(0, failed.LengthChange);
        Assert.Equal(NvtFwCombiner.Domain.CanonicalSha256.Compute(changed), failed.AfterSha256);
        Assert.Equal([new UserScriptRange("work", changed.Length - 1, changed.Length)], failed.ChangedRanges);
        Assert.Equal(failed.ChangedRanges, failed.OutsideWriteRanges);
        Assert.Contains(failed.Warnings, static warning => warning.Code == UserScriptWarningCode.OutsideWriteRange);
        Assert.All(audit.Steps.Take(failedStep), static step => Assert.Equal(UserScriptSequenceDisposition.Ran, step.Disposition));
        Assert.All(audit.Steps.Skip(failedStep + 1).Where(static step => step.Disposition != UserScriptSequenceDisposition.SkippedByRule),
            static step => Assert.Equal(UserScriptSequenceDisposition.NotStarted, step.Disposition));
        Assert.Equal(commands, runner.Commands.Count);
        Assert.Equal(existingOutput, File.Exists(destination));
        Assert.Equal(existingOutput ? [0xA5] : [], existingOutput ? await ReadBytesAsync(destination, TestContext.Current.CancellationToken) : []);
        Assert.Equal(existingOutput ? [destination] : [], Directory.GetFiles(workspace.PathFor("output")));
        Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("staging")));
    }
}
