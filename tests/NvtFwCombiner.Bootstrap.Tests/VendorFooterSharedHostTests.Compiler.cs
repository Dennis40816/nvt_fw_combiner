// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Buffers.Binary;
using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.VendorOptions;
using NvtFwCombiner.Bootstrap.Tests.IcFiles;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Infrastructure.RuleRun;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class VendorFooterSharedHostTests
{
    /// <summary>Declared output extents retain their complete synthetic prefix through the compiler and host bridge.</summary>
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
        CompositionRuleRunBridge runner = new CompositionRunService(new FakeArtifactReader(fixture.Artifacts), new FakeClock([])).ForRuleRun();
        BoundInputs inputs = await runner.ReadInputs(fixture.Runtime.Request, TestContext.Current.CancellationToken);
        CompositionExecutionResult baseline = CompositionEngine.Execute(fixture.Runtime.Request.CompiledComposition.Plan,
            new CompositionExecutionInput(inputs.InputBytes));
        (RuleRunApplicationStages stages, RuleRunContext context) = FooterStages(fixture, workspace);

        CompiledRunRule compiled = await CompileFooterAsync(stages, context);
        CompositionRunRequest enabled = compiled.Admission.Authority.Preparation.HostAdmission!.Request;
        CompositionExecutionResult result = await runner.Execute(enabled, inputs,
            new Dictionary<string, IReadOnlyList<ExternalProcessInvocation>>(),
            new CompositionRunProgressPublisher(enabled, false, null), TestContext.Current.CancellationToken,
            compiled.Plan, context.StartedAtLocal);

        Assert.Equal(CompositionExecutionStatus.Succeeded, baseline.Status);
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(length, baseline.OutputBytes.Length);
        Assert.Equal(length + 16, result.OutputBytes.Length);
        Assert.Equal(baseline.OutputBytes.ToArray(), result.OutputBytes[..length].ToArray());
        Assert.Equal(CompiledComposition.FingerprintRulePlan(compiled.Plan),
            CompiledComposition.FingerprintRulePlan(enabled.CompiledComposition.Plan));
    }

    /// <summary>A single LDC byte participates in the checksum after the full synthetic overlay completes.</summary>
    [Fact]
    public async Task CompilerFooterChecksumIncludesLdcOverlay()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", true);
        (RuleRunApplicationStages stages, RuleRunContext context) = FooterStages(fixture, workspace);
        CompiledRunRule compiled = await CompileFooterAsync(stages, context);
        Dictionary<string, byte[]> bytes = fixture.Runtime.Compilation.Inputs.ToDictionary(static input => input.BindingId,
            input => fixture.Artifacts[fixture.Request.Inputs[input.SlotId]], StringComparer.Ordinal);
        CompositionExecutionResult baseline = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(bytes, context.StartedAtLocal));
        CompositionOperation overlay = compiled.Plan.OrderedOperations[0];
        ExclusiveMergeSlot ldc = Assert.Single(overlay.ExclusiveMergeSlots, static slot => slot.SlotId == "ldc-input");
        long ldcOffset = ((IcRunHandle)compiled.Admission.Authority.Preparation.Handle).Selection.Layout.Regions["ldc-code"].Range.Start;
        bytes[ldc.SourceSpaceId][checked((int)ldcOffset)]++;

        CompositionExecutionResult changed = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(bytes, context.StartedAtLocal));

        Assert.Equal(CompositionExecutionStatus.Succeeded, baseline.Status);
        Assert.Equal(CompositionExecutionStatus.Succeeded, changed.Status);
        uint checksum = BinaryPrimitives.ReadUInt32LittleEndian(baseline.OutputBytes.Span.Slice(0x80008, 4));
        Assert.Equal(unchecked(checksum - 1), BinaryPrimitives.ReadUInt32LittleEndian(changed.OutputBytes.Span.Slice(0x80008, 4)));
        Assert.Equal(CompositionOperationKind.AppendVendorFooter, compiled.Plan.OrderedOperations[^1].Kind);
        Assert.Equal(CompositionOperationKind.ExclusiveMerge, baseline.Mutations[0].OperationKind);
    }

    /// <summary>The real RuleRun flow shares the captured Taiwan instant and delivers only after all stages pass.</summary>
    [Fact]
    public async Task RuleRunPublishesCompiledFooterWithCapturedTaiwanTime()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", true);
        (RuleRunApplicationStages stages, RuleRunContext context) = FooterStages(fixture, workspace);
        CompiledRunRule compiled = await CompileFooterAsync(stages, context);
        RuleRunStageResult<ExecutedRunRule> execution = await stages.ExecuteAsync(context, compiled, TestContext.Current.CancellationToken);
        ExecutedRunRule executed = Assert.IsType<ExecutedRunRule>(execution.Value);
        fixture.Clock.Advance(TimeSpan.FromSeconds(2));
        CheckedRunRule checks = Assert.IsType<CheckedRunRule>((await stages.CheckAsync(context, executed, TestContext.Current.CancellationToken)).Value);
        NamedRunRule named = Assert.IsType<NamedRunRule>((await stages.NameAsync(context, checks, TestContext.Current.CancellationToken)).Value);

        Assert.Equal(0, fixture.Clock.UtcNowReads);
        Assert.Equal<byte>([0x20, 0x26, 0x12, 0x06, 0x23, 0x59, 0x59, 0], executed.Execution.OutputBytes.Slice(0x80000, 8).ToArray());
        Assert.Equal("synthetic-footer.bin", named.FileName);
        using RuleRunService service = new(stages, fixture.Clock);
        RuleRunResult.Completed result = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal(2, fixture.Clock.UtcNowReads);
        Assert.Equal(0x80010, result.Receipt.OutputSize);
        Assert.True(File.Exists(workspace.PathFor("output/synthetic-footer.bin")));
    }

    /// <summary>A typed overlay failure in a footer-enabled RuleRun delivers no file or receipt.</summary>
    [Fact]
    public async Task RuleRunFooterExecutionFailurePublishesNothing()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", true, conflict: true);
        (RuleRunApplicationStages stages, _) = FooterStages(fixture, workspace);
        using RuleRunService service = new(stages, fixture.Clock);

        RuleRunResult result = await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken);

        _ = Assert.IsType<RuleRunResult.Failed>(result);
        Assert.False(Directory.Exists(workspace.PathFor("output")));
    }

    /// <summary>Cancellation after admission cannot publish a footer-enabled run or a receipt.</summary>
    [Fact]
    public async Task RuleRunFooterCancellationPublishesNothing()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", true);
        using CancellationTokenSource cancellation = new();
        (RuleRunApplicationStages stages, _) = FooterStages(fixture, workspace, cancellation);
        using RuleRunService service = new(stages, fixture.Clock);

        RuleRunResult result = await service.RunAsync(fixture.Request, cancellation.Token);

        _ = Assert.IsType<RuleRunResult.Cancelled>(result);
        Assert.False(Directory.Exists(workspace.PathFor("output")));
    }

    /// <summary>A method not present in the declared table stops before execution or publication.</summary>
    [Fact]
    public async Task RuleRunWrongFooterMethodPublishesNothing()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", true);
        fixture = fixture with { Request = fixture.Request with { FooterIntent = new VendorFooterIntent("inx", "inx-footer", "unknown") } };
        (RuleRunApplicationStages stages, _) = FooterStages(fixture, workspace);
        using RuleRunService service = new(stages, fixture.Clock);

        RuleRunResult.Blocked result = Assert.IsType<RuleRunResult.Blocked>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal("profile.ic.vendor-footer.method-not-declared", result.Subject);
        Assert.False(Directory.Exists(workspace.PathFor("output")));
    }

    /// <summary>Footer admission cannot turn an unrelated host prefix into an accepted compiled plan.</summary>
    [Fact]
    public async Task RuleRunFooterRejectsDifferentAdmittedPrefix()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", true);
        CompositionRunRequest original = fixture.Runtime.Request;
        CompositionPlan plan = original.CompiledComposition.Plan;
        CompositionPlan changed = new(ImageInitialization.Blank(plan.OutputSpaceId, plan.OutputInitialization.Capacity, 0xA5),
            plan.AddressSpaces, plan.OrderedOperations);
        CompiledComposition composition = CompiledComposition.CreateV2RuntimeExecutable(changed, original.CompiledComposition.V2Details);
        fixture = fixture with
        {
            Runtime = fixture.Runtime with
            {
                Request = new CompositionRunRequest(original.RunId, composition, original.ArtifactBindings.Values, original.OutputFileName),
            },
        };
        (RuleRunApplicationStages stages, _) = FooterStages(fixture, workspace);
        using RuleRunService service = new(stages, fixture.Clock);

        RuleRunResult.Blocked result = Assert.IsType<RuleRunResult.Blocked>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal("rule.compile.current-plan-mismatch", result.Subject);
        Assert.False(Directory.Exists(workspace.PathFor("output")));
    }

    private static async Task<CompiledRunRule> CompileFooterAsync(RuleRunApplicationStages stages, RuleRunContext context)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        ResolvedRunRule resolved = Assert.IsType<ResolvedRunRule>((await stages.ResolveAsync(context, token)).Value, exactMatch: false);
        BoundRunRule bound = Assert.IsType<BoundRunRule>((await stages.BindAsync(context, resolved, token)).Value);
        AdmittedRunRule admitted = Assert.IsType<AdmittedRunRule>((await stages.AdmitAsync(context, bound, token)).Value);
        return Assert.IsType<CompiledRunRule>((await stages.CompileAsync(context, admitted, token)).Value);
    }

    private static (RuleRunApplicationStages Stages, RuleRunContext Context) FooterStages(FooterFixture fixture,
        TempWorkspace workspace, CancellationTokenSource? cancellation = null, Action? onRuntime = null)
    {
        IcRuleRuntimeContext runtime = fixture.Runtime;
        IcRuleRunAdapter adapter = new(fixture.Catalog, SavedRuleIdHistory.Create([], [], SavedRuleScope.UserRule).Value!, [],
            new LocalFileStore(), new FileContentSnapshotInspector([workspace.Root]), (_, _, _, _) =>
            {
                cancellation?.Cancel();
                onRuntime?.Invoke();
                return ValueTask.FromResult<IcRuleRuntimeContext?>(runtime);
            });
        RuleRunApplicationStages stages = new(adapter, new FileContentSnapshotInspector([workspace.Root]),
            new ProtectedCompositionDestinationProvider(), fixture.Clock, new SavedRunCheckPolicy());
        return (stages, new RuleRunContext(fixture.Request, new AuthoringRevision(1),
            new DateTimeOffset(2026, 12, 6, 23, 59, 59, TimeSpan.FromHours(8))));
    }

    private static FooterFixture CreateFooterFixture(TempWorkspace workspace, int length, string layout, bool withLdc,
        bool conflict = false, string icId = "NT51951", Dictionary<string, byte[]>? goldenInputs = null, bool declaredNaming = false)
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcPublishedRoute route = catalog.PublishedRoutes.Single(route => route.Publication.Axes.IcId == icId &&
            route.Publication.Axes.WorkflowId == ExperienceIds.StandardMerge && route.Publication.Selections.Any(item => item.LayoutId == layout));
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections.First(item => item.LayoutId == layout);
        IcRuleSelection selection = Require(IcRuleSelector.Select(catalog, icId, declaration.BindingId,
            withLdc ? declaration.Facts.SetItem("ldc-input", IcFactValue.Boolean(true)) : declaration.Facts));
        IcNaming naming = declaredNaming ? selection.Naming : selection.Naming with { Template = "synthetic-footer.bin", Locked = true, Tokens = [] };
        IcRule rule = catalog.Rules[selection.Binding.RuleId];
        catalog = catalog with { Rules = catalog.Rules.SetItem(rule.Id, rule with { Naming = rule.Naming.SetItem(naming.Id, naming) }) };
        selection = selection with { Naming = naming };
        IcRuleCompileRequest compilation = new([.. selection.Plan.UsesInputs.Where(slot => slot != "ldc-input" || withLdc)
            .Select(slot => new IcResolvedInput(slot, slot, goldenInputs is not null ? goldenInputs[slot].LongLength :
                slot == "dp-input" ? length : IcRuleInputGeometry.CreateDeclaredRuleInputAddressSpace(selection.Layout.Inputs[slot], selection.Plan.Mark).Length))], [], [])
        {
            RouteId = route.RouteId,
        };
        IcCompiledRulePlan baseline = Require(IcRuleCompiler.Compile(catalog, selection, compilation));
        Dictionary<string, byte[]> bytes = goldenInputs ?? compilation.Inputs.ToDictionary(static input => input.BindingId,
            static input => Enumerable.Repeat((byte)0xFF, checked((int)input.Length)).ToArray(), StringComparer.Ordinal);
        CompositionOperation overlay = baseline.Plan.OrderedOperations[0];
        foreach (ExclusiveMergeSlot slot in overlay.ExclusiveMergeSlots.Where(_ => goldenInputs is null))
        {
            long position = slot.SlotId == "ldc-input" ? selection.Layout.Regions["ldc-code"].Range.Start : slot.SourceWindow.Start;
            bytes[slot.SourceSpaceId][checked((int)position)] = slot.SlotId == "dp-input" ? (byte)0x11 : (byte)0x22;
        }
        if (conflict)
        {
            ExclusiveMergeSlot tp = overlay.ExclusiveMergeSlots.First(static slot => slot.SlotId == "tp-input");
            bytes["dp-input"][checked((int)tp.DestinationRange.Start)] = 0x44;
        }
        Dictionary<string, string> paths = bytes.ToDictionary(static pair => pair.Key,
            pair => workspace.Write(pair.Key + ".bin", pair.Value), StringComparer.Ordinal);
        CompiledComposition composition = CompiledCompositionTestFactory.Create(baseline.Plan,
            new TestCompiledCompositionIdentity("synthetic-footer", "1.0.0", icId, ExperienceIds.StandardMerge,
                ExperienceIds.StandardMerge, CompositionKind.Merge), "synthetic-footer.bin", nonReferenceArtifactClass: CompiledInputArtifactClass.Auxiliary);
        CompositionRunRequest host = new("synthetic-footer", composition,
            compilation.Inputs.Select(input => new InputArtifactBinding(input.BindingId, input.BindingId, paths[input.BindingId],
                input.BindingId + ".bin", CompiledInputArtifactClass.Auxiliary, acceptedContentStamp: FileStamp.FromBytes(bytes[input.BindingId]))), "synthetic-footer.bin");
        if (declaredNaming)
        {
            host = WithDeclaredFooterNaming(host, Require(IcContractProjector.ProjectNaming(selection, baseline, icId)), route.RouteId);
        }
        IcVendorOptions options = Require(IcVendorOptionsReader.Read(catalog, route.RouteId));
        VendorOptionsSession session = new(icId, ExperienceIds.StandardMerge, options.Vendors, options.Capabilities)
        {
            SelectedVendor = options.Vendors[0],
        };
        session.SetToggle("inx-footer", VendorFooterOptionIds.Enabled, true);
        RuleRunRequest request = new(new RuleReference.BuiltIn(declaration.BindingId, icId,
            selection.Facts.Where(pair => IcRuleSelector.DeclaredFacts(selection.Binding, rule).Contains(pair.Key)).ToImmutableDictionary(
                static pair => pair.Key, static pair => pair.Value.Kind == YamlScalarKind.Boolean
                    ? (RuleValue)new RuleValue.Flag(pair.Value == IcFactValue.Boolean(true)) : new RuleValue.Text(pair.Value.Text))),
            compilation.Inputs.ToImmutableDictionary(static input => input.SlotId, input => paths[input.BindingId]), [],
            new RuleOutputTarget.Directory(workspace.PathFor("output")), ConfirmAll: true)
        {
            FooterIntent = session.CaptureFooterIntent(),
        };
        ManualTimeProvider clock = new(TimeZoneInfo.CreateCustomTimeZone("footer-Taiwan", TimeSpan.FromHours(8), "Taiwan", "Taiwan"));
        clock.Advance(new DateTimeOffset(2026, 12, 6, 15, 59, 59, TimeSpan.Zero) - DateTimeOffset.UnixEpoch);
        return new FooterFixture(catalog, request, new IcRuleRuntimeContext(host, compilation, null, [], selection.Binding.Id,
            selection.Layout.Id), paths.ToDictionary(static pair => pair.Value, pair => bytes[pair.Key]), clock);
    }

    private static T Require<T>(IcFileResult<T> result)
    {
        return Assert.IsType<IcFileResult<T>.Success>(result).Value;
    }

    private sealed record FooterFixture(IcRuleCatalog Catalog, RuleRunRequest Request, IcRuleRuntimeContext Runtime,
        Dictionary<string, byte[]> Artifacts, ManualTimeProvider Clock);
}
