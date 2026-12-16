// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Buffers.Binary;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Tests;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Bootstrap.Tests.IcFiles;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class VendorFooterSharedHostTests
{
    /// <summary>A confirmed method on a two-IC session keeps the observed LDC plan and complete prefix.</summary>
    [Fact]
    public async Task AcceptedSessionKeepsObservedTwoIcSelection()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionHostServices host = await CompositionTestHost.CreateLoadedHostAsync();
        Dictionary<string, byte[]> inputs = Nt51951StandardLdcPasteTests.Inputs(0x80000, 2);
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompiledAuthoringSessionPreparation prepared = host.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51951",
            [.. inputs.Select(pair => new CompiledAuthoringSelectedInput(pair.Key, paths[pair.Key], pair.Value))]);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
        IVendorOptionsSession options = VendorOptionsSamples.Create(capabilities: [VendorOptionsSamples.Footer() with { Id = "inx-footer" }]);
        options.SelectedVendor = options.Vendors[0];
        Assert.Null(options.FooterIntent);
        options.SetToggle("inx-footer", VendorFooterOptionIds.Enabled, true);
        AcceptedCompositionExecutionRequest request = new(session, build: false) { FooterIntent = options.FooterIntent };

        CompositionRunResult result = await host.CompositionExecution.ExecuteAsync(request, new CompositionRunProgressFeed(),
            TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        byte[] expected = [.. inputs["dp-input"]];
        inputs["tp-input"].AsSpan(0xA000, 0x2D000).CopyTo(expected.AsSpan(0xA000));
        IcRuleRouteComparisonTests.CopyExpectedLdcPrimary(expected, inputs["ldc-input"], 2);
        Assert.Equal(expected, result.OutputBytes[..expected.Length].ToArray());
        Assert.Equal(new ByteRange(expected.Length, 16), result.Report.Mutations[^1].TargetRange);
    }

    /// <summary>Declared output extents retain their complete synthetic prefix through the compiler and Composition host.</summary>
    [Theory]
    [InlineData(0x40000, "nt51951-standard-merge-256k")]
    [InlineData(0x60000, "nt51951-standard-merge-256k")]
    [InlineData(0x80000, "nt51951-standard-merge-512k")]
    [InlineData(0x100000, "nt51951-standard-merge-1024k")]
    public async Task CompilerAndHostRetainPrefixAtDeclaredExtents(int length, string layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, length, layout, false);
        CompositionExecutionResult baseline = CompositionEngine.Execute(fixture.Host.CompiledComposition.Plan,
            new CompositionExecutionInput(fixture.Bytes));
        CompositionRunRequest enabled = Bind(fixture);
        CompositionRunResult result = await BuildAsync(fixture, workspace, enabled);

        Assert.Equal(CompositionExecutionStatus.Succeeded, baseline.Status);
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(length, baseline.OutputBytes.Length);
        Assert.Equal(length + 16, result.OutputBytes.Length);
        Assert.Equal(baseline.OutputBytes.ToArray(), result.OutputBytes[..length].ToArray());
        Assert.Equal(enabled.CompiledComposition.CompilationFingerprint, result.Report.CompilationFingerprint);
    }

    /// <summary>A single LDC byte participates in the checksum after the full synthetic overlay completes.</summary>
    [Fact]
    public async Task CompilerFooterChecksumIncludesLdcOverlay()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", true);
        CompositionRunRequest enabled = Bind(fixture);
        CompositionPlan plan = enabled.CompiledComposition.Plan;
        CompositionRunResult baseline = await BuildAsync(fixture, workspace, enabled);
        CompositionOperation ldc = plan.OrderedOperations.First(static operation => operation.SourceSpaceId == "ldc-input");
        fixture.Bytes["ldc-input"][checked((int)ldc.SourceRange!.Value.Start)]--;
        CompositionExecutionResult changed = CompositionEngine.Execute(plan, new CompositionExecutionInput(fixture.Bytes, fixture.Started));

        Assert.Equal(CompositionExecutionStatus.Succeeded, baseline.Status);
        Assert.Equal(CompositionExecutionStatus.Succeeded, changed.Status);
        uint checksum = BinaryPrimitives.ReadUInt32LittleEndian(baseline.OutputBytes.Span.Slice(0x80008, 4));
        Assert.Equal(unchecked(checksum + 1), BinaryPrimitives.ReadUInt32LittleEndian(changed.OutputBytes.Span.Slice(0x80008, 4)));
        Assert.Equal(CompositionOperationKind.AppendVendorFooter, plan.OrderedOperations[^1].Kind);
        Assert.Equal(CompositionOperationKind.CopyRange, baseline.Report.Mutations[0].Kind);
        Assert.Contains(baseline.Report.Mutations, mutation => mutation.OperationId == ldc.OperationId);
    }

    /// <summary>The host commits the complete image with the captured Taiwan instant.</summary>
    [Fact]
    public async Task CompositionPublishesCompiledFooterWithCapturedTaiwanTime()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", true);
        CompositionRunResult result = await BuildAsync(fixture, workspace, Bind(fixture));

        Assert.Equal<byte>([0x20, 0x26, 0x12, 0x06, 0x23, 0x59, 0x59, 0], result.OutputBytes.Slice(0x80000, 8).ToArray());
        Assert.Equal("synthetic-footer.bin", result.Report.Output.FileName);
        Assert.Equal(0x80010, result.Report.Output.Size);
        Assert.True(File.Exists(workspace.PathFor("output/synthetic-footer.bin")));
    }

    /// <summary>A rejected exclusive overlay cannot publish output (only the NT51951 256k plan still rejects DP/TP conflicts).</summary>
    [Fact]
    public async Task FooterExecutionFailurePublishesNothing()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x40000, "nt51951-standard-merge-256k", true, conflict: true);
        CompositionRunResult result = await BuildAsync(fixture, workspace, Bind(fixture));

        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        Assert.Contains(result.Report.Issues, static issue => issue.Code == CompositionIssueCodes.ExecutionExclusiveMergeOverlap);
        Assert.False(result.Report.Output.Committed);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.PathFor("output")));
    }

    /// <summary>Cancellation after admission cannot publish output.</summary>
    [Fact]
    public async Task FooterCancellationPublishesNothing()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", true);
        CompositionRunRequest request = Bind(fixture);
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        Task<CompositionRunResult> run = BuildAsync(fixture, workspace, request, cancellation.Token).AsTask();
        _ = await Task.WhenAny(run);
        Assert.True(run.IsCanceled);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.PathFor("output")));
    }

    /// <summary>A method outside the declaration table refuses publication.</summary>
    [Fact]
    public void WrongFooterMethodPublishesNothing()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", true);
        AssertBlocked(fixture with { Intent = new("inx", "inx-footer", "unknown") },
            "profile.ic.vendor-footer.method-not-declared", workspace);
    }

    /// <summary>A different admitted prefix cannot receive the footer.</summary>
    [Fact]
    public void FooterRejectsDifferentAdmittedPrefix()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", true);
        CompositionRunRequest original = fixture.Host;
        CompositionPlan plan = original.CompiledComposition.Plan;
        CompositionPlan changed = new(ImageInitialization.Blank(plan.OutputSpaceId, plan.OutputInitialization.Capacity, 0xA5),
            plan.AddressSpaces, plan.OrderedOperations);
        CompiledComposition composition = CompiledComposition.CreateV2RuntimeExecutable(changed, original.CompiledComposition.V2Details);
        CompositionRunRequest changedHost = new(original.RunId, composition, original.ArtifactBindings.Values, original.OutputFileName);
        AssertBlocked(fixture with { Host = changedHost }, "rule.compile.current-plan-mismatch", workspace);
    }

    private static void AssertBlocked(FooterFixture fixture, string code, TempWorkspace workspace)
    {
        try
        {
            _ = Bind(fixture);
            Assert.Fail("The host accepted a refused footer.");
        }
        catch (CompositionPreRunRefusalException refusal)
        {
            Assert.Equal(code, Assert.Single(refusal.Issues).Code);
        }
        Assert.False(Directory.Exists(workspace.PathFor("output")));
    }

    private static CompositionRunRequest Bind(FooterFixture fixture)
    {
        return AcceptedSessionCompositionExecution.BindVendorFooter(fixture.Host, fixture.RouteId, fixture.Intent,
            Source.Compilation.CreateAdapter());
    }

    private static ValueTask<CompositionRunResult> BuildAsync(FooterFixture fixture, TempWorkspace workspace,
        CompositionRunRequest request, CancellationToken? token = null)
    {
        DateTimeOffset utc = fixture.Started.ToUniversalTime();
        FakeClock clock = new([utc, utc.AddSeconds(2)], TimeZoneInfo.FindSystemTimeZoneById("Asia/Taipei"));
        CompositionRunService service = new(new FakeArtifactReader(fixture.Artifacts), clock,
            new AtomicFileCompositionOutputWriter(workspace.PathFor("output")));
        return service.PreviewOrBuildAsync(request, build: true, token ?? TestContext.Current.CancellationToken);
    }

    private static readonly IcBuiltInFirmwareSource Source = new(BuiltInIcTreeSource.Instance);

    private static FooterFixture CreateFooterFixture(TempWorkspace workspace, int length, string layout, bool withLdc,
        bool conflict = false, string icId = "NT51951", Dictionary<string, byte[]>? goldenInputs = null, bool declaredNaming = false)
    {
        IcRuleCatalog catalog = Source.Catalog.Require();
        IcPublishedRoute route = catalog.PublishedRoutes.Single(route => route.Publication.Axes.IcId == icId &&
            route.Publication.Axes.WorkflowId == ExperienceIds.StandardMerge && route.Publication.Selections.Any(item => item.LayoutId == layout));
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections.First(item =>
            item.LayoutId == layout && item.Facts.ContainsKey("ldc-input") == withLdc);
        IcRuleSelection selection = Require(IcRuleSelector.Select(catalog, icId, declaration.BindingId, declaration.Facts));
        IcRuleCompileRequest compilation = new([.. selection.Plan.UsesInputs.Where(slot => slot != "ldc-input" || withLdc)
            .Select(slot => new IcResolvedInput(slot, slot, goldenInputs is not null ? goldenInputs[slot].LongLength :
                slot == "dp-input" ? length : IcRuleInputGeometry.CreateDeclaredRuleInputAddressSpace(selection.Layout.Inputs[slot], selection.Plan.Mark).Length))], [], [])
        {
            RouteId = route.RouteId,
        };
        IcCompiledRulePlan baseline = Require(IcRuleCompiler.Compile(catalog, selection, compilation));
        Dictionary<string, byte[]> bytes = goldenInputs ?? compilation.Inputs.ToDictionary(static input => input.BindingId,
            static input => Enumerable.Repeat((byte)0xFF, checked((int)input.Length)).ToArray(), StringComparer.Ordinal);
        // The 256k plan keeps one exclusive step; every other plan copies the DP, then the TP window (owner decision 2026-12-15).
        CompositionOperation overlay = baseline.Plan.OrderedOperations[0];
        (string Space, long Start)[] windows = overlay.Kind == CompositionOperationKind.ExclusiveMerge
            ? [.. overlay.ExclusiveMergeSlots.Select(static slot => (slot.SourceSpaceId, slot.SourceWindow.Start))]
            : [.. baseline.Plan.OrderedOperations.Where(static operation => operation.OperationId is "copy-dp-container" or "overlay-tp")
                .Select(static operation => (operation.SourceSpaceId!, operation.SourceRange!.Value.Start))];
        foreach ((string space, long start) in windows.Where(_ => goldenInputs is null))
        {
            bytes[space][checked((int)start)] = space == "dp-input" ? (byte)0x11 : (byte)0x22;
        }
        if (conflict)
        {
            ExclusiveMergeSlot tp = overlay.ExclusiveMergeSlots.First(static slot => slot.SlotId == "tp-input");
            bytes["dp-input"][checked((int)tp.DestinationRange.Start)] = 0x44;
        }
        Dictionary<string, string> paths = bytes.ToDictionary(static pair => pair.Key,
            pair => workspace.Write(pair.Key + ".bin", pair.Value), StringComparer.Ordinal);
        IcCatalogRouteAxes axes = route.Publication.Axes;
        string mapId = IcBuiltInFirmwareRouteCompilation.DeclaredLayoutMapId(
            new(icId, axes.WorkflowId, axes.IcCountVariant, axes.MapVariant), selection);
        CompiledComposition composition = CompiledCompositionTestFactory.Create(baseline.Plan,
            new TestCompiledCompositionIdentity("synthetic-footer", "1.0.0", icId, ExperienceIds.StandardMerge,
                ExperienceIds.StandardMerge, CompositionKind.Merge), "synthetic-footer.bin", mapId: mapId, nonReferenceArtifactClass: CompiledInputArtifactClass.Auxiliary);
        CompositionRunRequest host = new("synthetic-footer", composition,
            compilation.Inputs.Select(input => new InputArtifactBinding(input.BindingId, input.BindingId, paths[input.BindingId],
                input.BindingId + ".bin", CompiledInputArtifactClass.Auxiliary, acceptedContentStamp: FileStamp.FromBytes(bytes[input.BindingId]))), "synthetic-footer.bin");
        if (declaredNaming)
        {
            host = WithDeclaredFooterNaming(host, Require(IcContractProjector.ProjectNaming(selection, baseline, icId)), route.RouteId);
        }
        return new FooterFixture(host, route.RouteId, bytes,
            paths.ToDictionary(static pair => pair.Value, pair => bytes[pair.Key]),
            new VendorFooterIntent("inx", "inx-footer", "checksum32"),
            new DateTimeOffset(2026, 12, 6, 23, 59, 59, TimeSpan.FromHours(8)));
    }

    private static T Require<T>(IcFileResult<T> result)
    {
        if (result is IcFileResult<T>.Failure failure)
        {
            Assert.Fail($"{failure.Error.Code}: {failure.Error.Subject}");
        }
        return Assert.IsType<IcFileResult<T>.Success>(result).Value;
    }

    private sealed record FooterFixture(CompositionRunRequest Host, string RouteId,
        Dictionary<string, byte[]> Bytes, Dictionary<string, byte[]> Artifacts, VendorFooterIntent Intent, DateTimeOffset Started);
}
