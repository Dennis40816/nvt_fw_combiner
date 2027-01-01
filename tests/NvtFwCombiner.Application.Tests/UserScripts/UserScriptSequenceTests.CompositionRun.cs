// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;
using CompositionProcessor = NvtFwCombiner.Application.Tests.CompositionRunServiceTests.FakeExternalProcessor;
using RecordingOutputWriter = NvtFwCombiner.Application.Tests.CompositionRunRequestV2TestSupport.RecordingOutputWriter;

namespace NvtFwCombiner.Application.Tests.UserScripts;

public sealed partial class UserScriptSequenceTests
{
    /// <summary>Ordered globals execute once; resized final bytes publish only after this run's confirmation.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task CompositionRunPublishesOrderedSequenceOnlyAfterLengthConfirmation(bool? confirm)
    {
        UserScriptSequenceStep first = Step("first.py");
        UserScriptSequenceStep second = Step("second.py");
        Host host = new();
        int confirmations = 0;
        (CompositionRunService service, CompositionRunRequest request,
            RecordingOutputWriter writer, CompositionProcessor processor, Preparation preparation) = CompositionRun(host, [first, second],
                confirmLength: confirm is null ? null : (before, after, token) =>
                {
                    token.ThrowIfCancellationRequested();
                    confirmations++;
                    Assert.Equal(4, before);
                    Assert.Equal(6, after);
                    return ValueTask.FromResult(confirm.Value);
                });

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.Equal(confirm == true, result.Succeeded);
        Assert.Equal(1, processor.CallCount);
        Assert.Equal(2, preparation.Calls);
        Assert.Equal(confirm is null ? 0 : 1, confirmations);
        Assert.Equal(confirm == true, writer.WasCalled);
        if (confirm != true)
        {
            Assert.Empty(result.OutputBytes.ToArray());
            Assert.False(result.Report.Output.Committed);
            Assert.Contains(result.Report.Issues, static issue => issue.Code == "composition.script.output-length-changed");
            Assert.Equal(2, host.Requests.Count);
            return;
        }
        Assert.Equal<byte>([0, 3, 4, 0, 1, 2], result.OutputBytes.ToArray());
        Assert.Equal(CanonicalSha256.Compute(result.OutputBytes.Span), result.OutputSha256);
        Assert.Equal(6, result.Report.Output.Size);
        Assert.True(result.Report.Output.Committed);
        Assert.Equal([first.Script, second.Script], host.Requests.Select(static item => item.Script));
        Assert.Equal<byte>([0, 3, 4, 0], host.Requests[0].WorkBytes.ToArray());
        Assert.Equal<byte>([0, 3, 4, 0, 1], host.Requests[1].WorkBytes.ToArray());
        Assert.Equal(new UserScriptRange("work", 1, 3), Assert.Single(host.Requests[1].Writable));
        Assert.Empty(host.Requests[0].Regions);
        Assert.Empty(host.Requests[0].Fields);
        UserScriptInput input = Assert.Single(host.Requests[0].Inputs);
        Assert.Equal("payload", input.Slot);
        Assert.Equal<byte>([3, 4], input.Bytes.ToArray());
        CompositionUserScriptRunSummary audit = Assert.IsType<CompositionUserScriptRunSummary>(result.Report.UserScripts);
        Assert.Equal(UserScriptSequenceCode.Complete, audit.Code);
        Assert.Equal(7, audit.SettingsRevision);
        Assert.Equal(2, audit.Audit.Count);
        Assert.Equal(result.OutputSha256, audit.Audit[^1].AfterSha256);
        Assert.Contains(audit.Audit[0].Warnings, static item => item.Code == UserScriptWarningCode.LengthChanged);
        using var json = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        Assert.Equal(result.OutputSha256, json.RootElement.GetProperty("Output").GetProperty("Sha256").GetString());
        Assert.Equal("Complete", json.RootElement.GetProperty("UserScripts").GetProperty("Code").GetString());
        Assert.False(json.RootElement.GetProperty("UserScripts").TryGetProperty("Sequence", out _));
    }

    /// <summary>A skipped global is never read, run or consented; the others still run and the audit keeps the skip.</summary>
    [Fact]
    public async Task CompositionRunSkipsOnlyTheSkippedGlobal()
    {
        UserScriptSequenceStep first = Step("first.py");
        UserScriptSequenceStep second = Step("second.py");
        Host host = new();
        Library library = new(second);
        (CompositionRunService service, CompositionRunRequest request,
            RecordingOutputWriter writer, CompositionProcessor processor, Preparation preparation) = CompositionRun(host, [first, second],
                new(7, [second.Script.Sha256], [first.Script]), library: library,
                confirmLength: static (_, _, _) => ValueTask.FromResult(true));

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded);
        Assert.True(writer.WasCalled);
        Assert.Equal(1, processor.CallCount);
        Assert.Equal(2, preparation.Calls);
        Assert.Equal(1, library.Reads);
        Assert.Equal(second.Script, Assert.Single(host.Requests).Script);
        Assert.Equal<byte>([0, 3, 4, 0, 2], result.OutputBytes.ToArray());
        CompositionUserScriptRunSummary audit = Assert.IsType<CompositionUserScriptRunSummary>(result.Report.UserScripts);
        Assert.Equal([UserScriptSequenceDisposition.SkippedByRule, UserScriptSequenceDisposition.Ran],
            audit.Audit.Select(static item => item.Disposition));
        Assert.Equal([first.Script, second.Script], audit.Audit.Select(static item => item.Script));
    }

    /// <summary>When every global is skipped the run needs no consent and no length confirmation, and runs no script.</summary>
    [Fact]
    public async Task CompositionRunWithEveryGlobalSkippedRunsNoScript()
    {
        UserScriptSequenceStep first = Step("first.py");
        UserScriptSequenceStep second = Step("second.py");
        Host host = new();
        Library library = new();
        (CompositionRunService service, CompositionRunRequest request,
            RecordingOutputWriter writer, CompositionProcessor processor, Preparation _) = CompositionRun(host, [first, second],
                new(7, skippedScripts: [first.Script, second.Script]), library: library);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded);
        Assert.True(writer.WasCalled);
        Assert.Equal(1, processor.CallCount);
        Assert.Equal(0, library.Reads);
        Assert.Empty(host.Requests);
        Assert.Equal<byte>([0, 3, 4, 0], result.OutputBytes.ToArray());
        CompositionUserScriptRunSummary audit = Assert.IsType<CompositionUserScriptRunSummary>(result.Report.UserScripts);
        Assert.All(audit.Audit, static item => Assert.Equal(UserScriptSequenceDisposition.SkippedByRule, item.Disposition));
    }

    /// <summary>Missing consent returns the complete confirmation and revision without engine or host execution.</summary>
    [Fact]
    public async Task CompositionRunReturnsAllMissingConfirmationsBeforeMapping()
    {
        UserScriptSequenceStep first = Step("first.py");
        UserScriptSequenceStep second = Step("second.py");
        Host host = new();
        (CompositionRunService service, CompositionRunRequest request,
            RecordingOutputWriter writer, CompositionProcessor processor, Preparation _) = CompositionRun(host, [first, second], intent: new());

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.False(result.Succeeded);
        Assert.False(writer.WasCalled);
        Assert.Equal(0, processor.CallCount);
        Assert.Empty(host.Requests);
        CompositionUserScriptRunSummary scripts = Assert.IsType<CompositionUserScriptRunSummary>(result.Report.UserScripts);
        Assert.Equal(7, scripts.SettingsRevision);
        Assert.Equal([first.Script.Name, second.Script.Name], scripts.Confirmation!.Confirmations.Select(static item => item.Subject));
        Assert.Equal([first.Script.Sha256, second.Script.Sha256], scripts.Confirmation.Confirmations.Select(static item => item.Sha256));
        Assert.Null(scripts.Sequence);
        using var json = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        JsonElement summary = json.RootElement.GetProperty("UserScripts");
        Assert.Equal(7, summary.GetProperty("SettingsRevision").GetInt64());
        Assert.Equal(2, summary.GetProperty("Confirmation").GetProperty("Confirmations").GetArrayLength());
    }

    /// <summary>A confirmed request with an obsolete revision cannot reach the engine.</summary>
    [Fact]
    public async Task CompositionRunRejectsInitiallyStaleSettings()
    {
        UserScriptSequenceStep step = Step("global.py");
        (CompositionRunService service, CompositionRunRequest request,
            RecordingOutputWriter writer, CompositionProcessor processor, Preparation _) = CompositionRun(new(), [step], new(6, [step.Script.Sha256]));

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.Equal(UserScriptStoreFailure.StaleRevision, result.Report.UserScripts!.StoreFailure);
        Assert.Equal(0, processor.CallCount);
        Assert.False(writer.WasCalled);
    }

    /// <summary>Source preparation can change settings; the second revision admission still precedes mapping.</summary>
    [Fact]
    public async Task CompositionRunRechecksRevisionAfterSourcePreparation()
    {
        UserScriptSequenceStep step = Step("global.py");
        Preparation preparation = new([step]);
        Library library = new(step) { BeforeRead = () => preparation.Revision++ };
        Host host = new();
        (CompositionRunService service, CompositionRunRequest request,
            RecordingOutputWriter writer, CompositionProcessor processor, Preparation _) = CompositionRun(host, [step], preparation: preparation, library: library);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.Equal(UserScriptStoreFailure.StaleRevision, result.Report.UserScripts!.StoreFailure);
        Assert.Equal(UserScriptSequenceCode.MappingFailed, result.Report.UserScripts.Code);
        Assert.Equal(2, preparation.Calls);
        Assert.Equal(0, processor.CallCount);
        Assert.Empty(host.Requests);
        Assert.False(writer.WasCalled);
    }

    /// <summary>Supplying hashes without the confirmed revision cannot execute nonempty globals.</summary>
    [Fact]
    public async Task CompositionRunRequiresTheConfirmedRevision()
    {
        UserScriptSequenceStep step = Step("global.py");
        (CompositionRunService service, CompositionRunRequest request,
            RecordingOutputWriter writer, CompositionProcessor processor, Preparation _) = CompositionRun(new(), [step], new(null, [step.Script.Sha256]));

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.Equal(UserScriptStoreFailure.StaleRevision, result.Report.UserScripts!.StoreFailure);
        Assert.Equal(0, processor.CallCount);
        Assert.False(writer.WasCalled);
    }

    /// <summary>The failed global's host explanation reaches both the composition issue and the ordered audit.</summary>
    [Fact]
    public async Task CompositionRunReportsHostFailureDetailForTheFailedGlobal()
    {
        UserScriptSequenceStep second = Step("second.py");
        Host host = new() { FailName = second.Script.Name };
        (CompositionRunService service, CompositionRunRequest request, RecordingOutputWriter writer, _, _) =
            CompositionRun(host, [Step("first.py"), second, Step("third.py")]);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(
            await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.False(writer.WasCalled);
        CompositionIssue issue = Assert.Single(result.Report.Issues, static item => item.Code == "composition.script.sequence-refused");
        Assert.Contains("synthetic-failure", issue.Message, StringComparison.Ordinal);
        using var json = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        JsonElement audit = json.RootElement.GetProperty("UserScripts").GetProperty("Audit");
        Assert.False(audit[0].TryGetProperty("Detail", out _));
        Assert.Equal("synthetic-failure", audit[1].GetProperty("Detail").GetString());
    }

    /// <summary>A failed host audit stops later globals and publication while retaining completed mapping evidence.</summary>
    [Fact]
    public async Task CompositionRunRefusesOutsideWritesAndRetainsAudit()
    {
        UserScriptSequenceStep first = Step("first.py");
        UserScriptSequenceStep second = Step("second.py");
        Host host = new()
        {
            OutputOverride = [9, 3, 4, 0],
            Mutation = static request => new(request.WorkBytes.Length,
                [new("work", 0, 1)], [new("work", 0, 1)], []),
        };
        (CompositionRunService service, CompositionRunRequest request,
            RecordingOutputWriter writer, CompositionProcessor processor, Preparation _) = CompositionRun(host, [first, second]);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.False(result.Succeeded);
        Assert.Empty(result.OutputBytes.ToArray());
        Assert.False(writer.WasCalled);
        Assert.Equal(1, processor.CallCount);
        _ = Assert.Single(host.Requests);
        Assert.All(result.Report.Operations, static operation => Assert.Equal(OperationRunStatus.Succeeded, operation.Status));
        Assert.NotEmpty(result.Report.Mutations);
        CompositionUserScriptRunSummary scripts = Assert.IsType<CompositionUserScriptRunSummary>(result.Report.UserScripts);
        Assert.Equal(UserScriptSequenceCode.ScriptFailed, scripts.Code);
        Assert.Equal(UserScriptFailureReason.OutputMutationNotAllowed, scripts.Audit[0].FailureReason);
        Assert.Equal(new UserScriptRange("work", 0, 1), Assert.Single(scripts.Audit[0].OutsideWriteRanges));
        Assert.Equal(UserScriptSequenceDisposition.NotStarted, scripts.Audit[1].Disposition);
    }

    /// <summary>Cancellation during a script retains audit and never invokes publication.</summary>
    [Fact]
    public async Task CompositionRunCancellationPublishesNothing()
    {
        using CancellationTokenSource cancellation = new();
        Host host = new()
        {
            BeforeRunAsync = (_, token) =>
            {
                cancellation.Cancel();
                token.ThrowIfCancellationRequested();
                return ValueTask.CompletedTask;
            },
        };
        (CompositionRunService service, CompositionRunRequest request,
            RecordingOutputWriter writer, CompositionProcessor processor, Preparation _) = CompositionRun(host, [Step("global.py")]);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, cancellation.Token));

        Assert.False(result.Succeeded);
        Assert.Equal(UserScriptSequenceCode.Cancelled, result.Report.UserScripts!.Code);
        Assert.Equal(UserScriptSequenceDisposition.Cancelled, Assert.Single(result.Report.UserScripts.Audit).Disposition);
        Assert.False(writer.WasCalled);
        Assert.Equal(1, processor.CallCount);
    }

    /// <summary>An empty global catalog still executes the existing engine exactly once.</summary>
    [Fact]
    public async Task CompositionRunWithEmptyGlobalsRunsMappingOnce()
    {
        Host host = new();
        (CompositionRunService service, CompositionRunRequest request,
            RecordingOutputWriter writer, CompositionProcessor processor, Preparation _) = CompositionRun(host, []);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded);
        Assert.Equal<byte>([0, 3, 4, 0], result.OutputBytes.ToArray());
        Assert.Equal(1, processor.CallCount);
        Assert.Empty(host.Requests);
        Assert.True(writer.WasCalled);
    }

    /// <summary>Globals see a bundle's prepared output name, including an explicit override, else the run's name.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompositionRunShowsGlobalsTheBundleOutputName(bool bundleOverride)
    {
        Host host = new();
        (CompositionRunService service, CompositionRunRequest request, _, _, _) = CompositionRun(host, [Step("first.py")],
            confirmLength: static (_, _, _) => ValueTask.FromResult(true));
        string expected = request.OutputFileName;
        if (bundleOverride)
        {
            expected = "bundle-override.bin";
            request.PreparedOutputName = OutputNameResolution.Static(expected);
        }

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded);
        Assert.Equal(expected, Assert.Single(host.Requests).Rule.FileName);
    }

    /// <summary>Source failures remain typed and cannot trigger mapping or publication.</summary>
    [Fact]
    public async Task CompositionRunSourceRefusalPublishesNothing()
    {
        UserScriptSequenceStep step = Step("global.py");
        Library library = new(step) { Failure = UserScriptStoreFailure.HashMismatch };
        Host host = new();
        (CompositionRunService service, CompositionRunRequest request,
            RecordingOutputWriter writer, CompositionProcessor processor, Preparation _) = CompositionRun(host, [step], library: library);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.Equal(UserScriptSequenceCode.LibraryFailure, result.Report.UserScripts!.Code);
        Assert.Equal(UserScriptStoreFailure.HashMismatch, result.Report.UserScripts.StoreFailure);
        Assert.Equal(0, processor.CallCount);
        Assert.Empty(host.Requests);
        Assert.False(writer.WasCalled);
    }

    /// <summary>Mapping failure stops the global sequence while preserving engine issues.</summary>
    [Fact]
    public async Task CompositionRunMappingRefusalDoesNotStartGlobals()
    {
        CompositionProcessor processor = new(static _ =>
            ExternalProcessorResult.Failed([new CompositionIssue("synthetic.mapping.failed", "Synthetic mapping failure.")]));
        Host host = new();
        (CompositionRunService service, CompositionRunRequest request,
            RecordingOutputWriter writer, CompositionProcessor _, Preparation _) = CompositionRun(host, [Step("global.py")], processor: processor);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.Equal(UserScriptSequenceCode.MappingFailed, result.Report.UserScripts!.Code);
        Assert.Contains(result.Report.Issues, static issue => issue.Code == "synthetic.mapping.failed");
        Assert.Equal(1, processor.CallCount);
        Assert.Empty(host.Requests);
        Assert.False(writer.WasCalled);
    }

    /// <summary>Final firmware validation observes the script's bytes rather than the engine's valid image.</summary>
    [Fact]
    public async Task CompositionRunFinalValidationRejectsScriptDrift()
    {
        byte[] payload = new byte[0x1100];
        payload[4 + FirmwareConfigLayout.FirmwareVersionOffset] = 0x27;
        payload[4 + FirmwareConfigLayout.FirmwareVersionBarOffset] = 0xD8;
        payload[4 + FirmwareConfigLayout.FirmwareSubVersionOffset] = 0x04;
        payload[0x1001] = (byte)'N';
        payload[0x1002] = (byte)'V';
        payload[0x1003] = (byte)'T';
        byte[] drifted = [.. payload];
        drifted[4 + FirmwareConfigLayout.FirmwareVersionOffset] = 0x26;
        drifted[4 + FirmwareConfigLayout.FirmwareVersionBarOffset] = 0xD9;
        Host host = new() { OutputOverride = drifted };
        UserScriptSequenceStep step = Step("global.py");
        (CompositionRunService service, CompositionRunRequest request,
            RecordingOutputWriter writer, CompositionProcessor processor, Preparation _) = CompositionRun(host, [step], payload: payload);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.False(result.Succeeded);
        Assert.Equal(UserScriptSequenceCode.Complete, result.Report.UserScripts!.Code);
        Assert.Equal(ValidationRunStatus.Failed, Assert.Single(result.Report.Validations).Status);
        Assert.Contains(result.Report.Issues, static issue => issue.Code == "synthetic.version.mismatch");
        Assert.Equal(CanonicalSha256.Compute(drifted), result.OutputSha256);
        Assert.Equal(1, processor.CallCount);
        Assert.False(writer.WasCalled);
    }

    /// <summary>A script-enabled run cannot proceed without both existing script ports.</summary>
    [Fact]
    public async Task CompositionRunRequiresConfiguredScriptServices()
    {
        (CompositionRunService _, CompositionRunRequest request,
            RecordingOutputWriter writer, CompositionProcessor _, Preparation _) = CompositionRun(new(), [Step("global.py")]);
        CompositionRunService service = new(new FakeArtifactReader(new Dictionary<string, byte[]> { ["payload"] = [3, 4] }),
            new FakeClock([DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch]), writer);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.Equal("composition.script.host-required", Assert.Single(result.Report.Issues).Code);
        Assert.False(writer.WasCalled);
    }

    /// <summary>Configured services alone cannot enable scripts on an existing run.</summary>
    [Fact]
    public async Task CompositionRunWithoutScriptIntentPreservesExistingBytesAndReport()
    {
        Host host = new();
        (CompositionRunService service, CompositionRunRequest scripted,
            RecordingOutputWriter writer, CompositionProcessor processor, Preparation preparation) = CompositionRun(host, [Step("global.py")]);
        CompositionRunRequest request = new(scripted.RunId, scripted.CompiledComposition,
            scripted.ArtifactBindings.Values, scripted.OutputFileName);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded);
        Assert.Equal<byte>([0, 3, 4, 0], result.OutputBytes.ToArray());
        Assert.True(writer.WasCalled);
        Assert.Equal(1, processor.CallCount);
        Assert.Equal(0, preparation.Calls);
        Assert.Empty(host.Requests);
        Assert.Null(result.Report.UserScripts);
        using var json = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        Assert.False(json.RootElement.TryGetProperty("UserScripts", out _));
    }

    /// <summary>A script intent on another mode fails closed without affecting its mapping or destination.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public async Task CompositionRunRejectsScriptsOutsideCustomizedMerge(string experience)
    {
        ArgumentNullException.ThrowIfNull(experience);
        Host host = new();
        (CompositionRunService service, CompositionRunRequest request,
            RecordingOutputWriter writer, CompositionProcessor processor, Preparation preparation) = CompositionRun(host, [Step("global.py")], experience: experience);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

        Assert.False(result.Succeeded);
        Assert.Equal("composition.script.route-unsupported", Assert.Single(result.Report.Issues).Code);
        Assert.Equal(0, preparation.Calls);
        Assert.Equal(0, processor.CallCount);
        Assert.Empty(host.Requests);
        Assert.False(writer.WasCalled);
    }

    private static (CompositionRunService Service, CompositionRunRequest Request,
        RecordingOutputWriter Writer,
        CompositionProcessor Processor, Preparation Preparation) CompositionRun(
        Host host, UserScriptSequenceStep[] steps, UserScriptRunPreparationRequest? intent = null,
        Preparation? preparation = null, Library? library = null, string experience = ExperienceIds.GeneralMerge,
        CompositionProcessor? processor = null, byte[]? payload = null,
        Func<long, long, CancellationToken, ValueTask<bool>>? confirmLength = null)
    {
        int capacity = payload?.Length ?? 4;
        byte[] input = payload ?? [3, 4];
        ByteRange mappedRange = new(payload is null ? 1 : 0, input.Length);
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", capacity, 0),
            [new AddressSpace("source", input.Length, AddressSpaceMutability.Immutable), new AddressSpace("output-image", capacity, AddressSpaceMutability.Mutable)],
            [CompositionOperation.CopyRange("copy", 10, "source", new ByteRange(0, input.Length), "output-image", mappedRange, OverlapPolicy.Reject, "Copy payload"),
                CompositionOperation.RunExternalProcessor("observe", 20, "output-image", new ByteRange(0, capacity),
                    new ExternalProcessorInvocation("synthetic", "synthetic", [new ByteRange(0, capacity)], [mappedRange]),
                    OverlapPolicy.ReplaceExisting, "Observe engine invocation")]);
        CompiledComposition compiled = CompiledCompositionTestFactory.Create(plan,
            new("script-run", "1.0.0", "SyntheticIC", experience, experience, CompositionKind.Merge), "output.bin",
            nonReferenceArtifactClass: CompiledInputArtifactClass.Auxiliary,
            validationRequirements: payload is null ? [] : [CompiledValidationRequirements.FirmwareConfigBackupVersion(
                "verify-version", "synthetic.version.invalid", "synthetic.version.mismatch", 0x27, 0x04)],
            nvtEndFlagStart: payload is null ? null : 0x1000);
        // A CtrlRAM Replace context names each binding after its address space.
        bool ctrlRam = experience == ExperienceIds.CtrlRamReplace;
        CompositionRunRequest request = new("script-run", compiled,
            [new InputArtifactBinding("source", ctrlRam ? "source" : "payload", "payload", "payload.bin",
                ctrlRam ? CompiledInputArtifactClass.CtrlRamReplacement : CompiledInputArtifactClass.Auxiliary)],
            "output.bin", userScriptRequest: intent ?? new(7, steps.Select(static step => step.Script.Sha256)))
        {
            ConfirmScriptOutputLengthAsync = confirmLength,
        };
        RecordingOutputWriter writer = new();
        CompositionProcessor selectedProcessor = processor ?? new(static invocation => ExternalProcessorResult.Success(invocation.InputBytes, [], []));
        Preparation selectedPreparation = preparation ?? new(steps);
        CompositionRunService service = new(new FakeArtifactReader(new Dictionary<string, byte[]> { ["payload"] = input }),
            new FakeClock([DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch]), writer, selectedProcessor, null,
            selectedPreparation, new(host, library ?? new Library(steps)));
        return (service, request, writer, selectedProcessor, selectedPreparation);
    }

    private sealed class Preparation(UserScriptSequenceStep[] steps) : IUserScriptRunPreparation
    {
        internal long Revision { get; set; } = 7;
        internal int Calls { get; private set; }

        public ValueTask<UserScriptRunPreparationResult> PrepareRunAsync(UserScriptRunPreparationRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            UserScriptCatalogSnapshot snapshot = new([.. steps.Select(static step => new UserScriptCatalogEntry(step.Script, step.Language, []))],
                [.. steps.Select(static step => new UserScriptGlobalEntry(step.Script))], [], null,
                Revision, [new(new("python"), UserScriptLanguage.Python, "Python", null)]);
            return ValueTask.FromResult(UserScriptRunPreparation.FromCatalog(snapshot, request));
        }
    }
}
