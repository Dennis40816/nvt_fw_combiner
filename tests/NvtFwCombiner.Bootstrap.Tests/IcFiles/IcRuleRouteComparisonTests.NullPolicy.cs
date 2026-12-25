// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains staged external write authority when runtime placement policy is omitted.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs the bank safety cases through the shared IC fixture.</summary>
    public sealed partial class Group07
    {
        /// <summary>The staged host accepts mapped bytes and refuses the first unmapped byte without widening authority.</summary>
        [Theory]
        [InlineData(0, true)]
        [InlineData(1, true)]
        [InlineData(2, false)]
        public async Task NullPolicyExternalChangedRangeAuditRemainsEnforced(int relativeOffset, bool allowed)
        {
            (IcRuleSelection selection, IcBankReplaceCompileRequest request) = Comparison.PrepareNullPolicyBank(await Comparison.NormalizeNullPolicyReferenceAsync());
            IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                IcRuleCompiler.Compile(Comparison.Products.Catalog, selection, request)).Value;
            CompositionOperation operation = Assert.Single(compiled.Plan.OrderedOperations,
                static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
            ExternalProcessorInvocation invocation = Assert.IsType<ExternalProcessorInvocation>(operation.ExternalProcessorInvocation);
            ByteRange mapped = request.Banks[0].Mappings[0].TargetRange;
            ByteRange changed = new(checked(mapped.Start + relativeOffset), 1);
            Assert.Equal(allowed, new ChangedRangePolicy(invocation.AllowedWriteRanges).Evaluate([changed]).IsAllowed);
            byte[] input = compiled.BankLocals[0].Binding.Reference.Bytes.ToArray();
            byte[] original = [.. input];
            byte replacement = (byte)(input[checked((int)changed.Start)] ^ 0xFF);
            byte[] edited = [.. input];
            edited[checked((int)changed.Start)] = replacement;
            (ExternalProcessorProtocolPlan protocol, ExternalProcessorStagedArtifact[] artifacts) =
                StageThroughArtifacts(Assert.IsType<ExternalProcessorProtocolPlan>(invocation.ProtocolPlan), changed, edited);
            IExternalProcessor processor = Assert.IsType<IExternalProcessor>(
                ExternalProcessorEnvironmentTestSupport.AcquireCurrent().Processor, exactMatch: false);

            ExternalProcessorResult result = await processor.TransformAsync(new ExternalProcessorRequest(
                $"null-policy-audit-{Guid.NewGuid():N}", invocation.ProcessorId, invocation.ToolBindingId,
                input, invocation.AllowedWriteRanges, stagedArtifacts: artifacts,
                resolvedIcCount: 2, protocolPlan: protocol), TestContext.Current.CancellationToken);

            Comparison.CapturedOutput.WriteLine($"external audit result: {result.Succeeded}; issues: {CompositionExecutionTestSupport.FormatIssues(result.Issues)}");
            Assert.True(allowed == result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Issues));
            Assert.NotEmpty(result.ExecutedCommands);
            Assert.Equal(original, input);
            Assert.Equal(allowed ? Array.Empty<string>() : ["external-tool.write-range.violation"],
                result.Issues.Select(static issue => issue.Code));
            Assert.All(result.Issues, issue => Assert.Contains($"0x{changed.Start:X}-0x{changed.Start:X}", issue.Message, StringComparison.Ordinal));
            Assert.Equal(allowed ? replacement : default,
                result.OutputBytes.IsEmpty ? default : result.OutputBytes.Span[checked((int)changed.Start)]);
            Assert.Equal(!allowed, result.OutputBytes.IsEmpty);
            Comparison.CapturedOutput.WriteLine($"synthetic external audit {operation.TargetSpaceId} [0x{changed.Start:X},0x{changed.EndExclusive:X}): allowed={allowed}");
        }

        // The Combiner cuts its BIN files from the input image. Every block that covers the changed byte
        // reads it from an artifact instead, so the input stays untouched and the host sees the write.
        private static (ExternalProcessorProtocolPlan Plan, ExternalProcessorStagedArtifact[] Artifacts) StageThroughArtifacts(
            ExternalProcessorProtocolPlan plan, ByteRange changed, byte[] edited)
        {
            List<ExternalProcessorStagedArtifact> artifacts = [];
            ExternalProcessorProtocolCommand[] commands = [.. plan.Commands.Select(command => new ExternalProcessorProtocolCommand(
                command.CommandId,
                command.Arguments,
                [.. command.Blocks.Select(Redirect)],
                command.RetainShortOutputTail))];
            Assert.NotEmpty(artifacts);
            return (new ExternalProcessorProtocolPlan(plan.ProtocolId, plan.TargetFileName, commands), [.. artifacts]);

            ExternalProcessorProtocolBlock Redirect(ExternalProcessorProtocolBlock block)
            {
                if (block.SourceKind != ExternalProcessorProtocolBlockSourceKind.StagedFile ||
                    !block.FirmwareRange.Contains(changed))
                {
                    return block;
                }

                byte[] bytes = new byte[checked((int)(block.SourceOffset + block.FirmwareRange.Length))];
                edited.AsSpan((int)block.FirmwareRange.Start, (int)block.FirmwareRange.Length)
                    .CopyTo(bytes.AsSpan((int)block.SourceOffset));
                string id = $"audit-{artifacts.Count + 1}";
                artifacts.Add(new ExternalProcessorStagedArtifact(id, bytes));
                return new ExternalProcessorProtocolBlock(block.BlockId, ExternalProcessorProtocolBlockSourceKind.StagedArtifact,
                    block.SourceFileName, block.SourceOffset, block.FirmwareRange, id);
            }
        }
    }

    private async Task<byte[]> NormalizeNullPolicyReferenceAsync()
    {
        CompositionHostServices host = await CtrlRamHostAsync();
        using TempWorkspace workspace = TempWorkspace.Create("null-policy-ic-reference");
        CanonicalFormalRouteRuntimeFixture fixture = Assert.Single(CanonicalFormalRouteRuntimeFixtureCatalog.Create(),
            static fixture => fixture.Policy.Identity.IcId == "NT51929" &&
                fixture.Policy.Identity.WorkflowId == ExperienceIds.CtrlRamReplace &&
                fixture.Policy.Identity.MapVariant.Contains("-ab-merge-", StringComparison.Ordinal) &&
                fixture.Policy.Identity.IcCountVariant == "2-8-ic");
        CanonicalFormalRouteRuntimeCase runtime = Assert.Single(
            CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(fixture, workspace, host),
            static runtime => runtime.ExpectedFirmwareConfigChipCount == 2);
        Dictionary<string, string> paths = runtime.SlotPaths.ToDictionary(StringComparer.Ordinal);
        Dictionary<string, byte[]> bytes = paths.ToDictionary(static pair => pair.Key,
            static pair => File.ReadAllBytes(pair.Value), StringComparer.Ordinal);
        string number = Assert.IsType<string>(runtime.SelectionToken);
        CtrlRamAuthoringSessionPreparation prepared = host.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51929", number, paths, bytes,
            new AbCtrlRamDraftState(AbCtrlRamBankSelection.A));
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        CapabilityActionReadinessSnapshot readiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
            await host.CtrlRamAuthoring.GetActionReadinessAsync("NT51929", number, paths, session, TestContext.Current.CancellationToken));
        CompositionRunResult normalized = Assert.IsType<CompositionRunResult>(await host.CompositionExecution.ExecuteAsync(new AcceptedCompositionExecutionRequest(
            session, new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("normalized.bin"))), actionReadiness: readiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        Assert.True(normalized.Succeeded, CompositionExecutionTestSupport.FormatIssues(normalized.Report.Issues));
        return normalized.OutputBytes.ToArray();
    }

    private (IcRuleSelection Selection, IcBankReplaceCompileRequest Request) PrepareNullPolicyBank(byte[] referenceBytes)
    {
        IcRuleCatalog catalog = products.Catalog;
        IcPublishedRoute route = Assert.Single(catalog.PublishedRoutes, static row =>
            row.Publication.Axes.IcId == "NT51929" && row.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace &&
            row.Publication.Axes.MapVariant.Contains("-ab-merge-", StringComparison.Ordinal) &&
            row.Publication.Axes.IcCountVariant == "2-8-ic");
        IcCatalogSelectionDeclaration seed = route.Publication.Selections[0];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            catalog, "NT51929", seed.BindingId, seed.Facts.SetItem("ic-count", IcFactValue.Integer(2))
                .SetItem("setting.banks", IcFactValue.String("a")))).Value;
        TopologySelection topology = new(2, "cascade", TopologySelectionSource.Requested, "ic-count");
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(catalog, selection, "a-bank", topology);
        ByteRange target = new(local.Layout.Regions["normal-ctrlram"].Range.Start, 2);
        IcStep integrity = Assert.Single(local.Plan.Pre.Concat(local.Plan.Steps).Concat(local.Plan.Post),
            step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, local.Facts, step.Mark));
        IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[integrity.Run!]);
        LegacyCombinerPostbuildProfile profile = Assert.Single(BuiltInPostbuildProfileCatalog.GetProfiles("NT51929"),
            profile => profile.ProcessorId == declaration.InvocationId);
        LegacyCombinerPostbuildPlanSelector selector = Assert.Single(profile.PlanSelectors,
            static selector => selector.MatchesReportedChipCount(2));
        LegacyCombinerPostbuildCommandPlan command = profile.ResolvePlan(selector, 2);
        Assert.True(BuiltInTpFlashMapCatalog.TrySelect("NT51929",
            local.Facts.GetValueOrDefault("fields.common-fw-version")?.Text, out TpFlashMapProfile? map, out string? issue), issue);
        TpCtrlRamPostbuildSource source = Assert.Single(BuiltInTpFlashMapCatalog.GetPostbuildCtrlRamSourcesOf(map, command),
            source => source.Blocks.Any(block => block.FirmwareRange.Contains(target)));
        LegacyCombinerBlockArgument block = Assert.Single(source.Blocks, block => block.FirmwareRange.Contains(target));
        IcResolvedInput reference = new("reference-base", "reference-base", referenceBytes.Length);
        IcResolvedInput input = new(DynamicCtrlRamReplacementIds.Create(source.SourceId), "ctrlram-source", source.RequiredLength);
        ExplicitMapping mapping = new("bank-audit", 1, ExplicitMappingOperationKind.ReplaceRange, input.BindingId,
            new ByteRange(checked(block.SourceOffset + target.Start - block.FirmwareRange.Start), 2),
            CompositionAddressSpaceIds.OutputImage, target, OverlapPolicy.Reject, 1, "Synthetic bank authority audit.");
        IcResolvedProcessor processor = IcRuleRouteComparisonFixture.ResolveDeclaredProcessor(declaration, integrity, command.ProtocolPlan);
        Assert.Null(processor.Placement);
        IcBankReplaceCompileRequest request = new(new IcRuleCompileRequest([reference, input], [], []),
            new FirmwareArtifactPayload(reference.BindingId, referenceBytes), reference, topology,
            [new IcBankReplaceRequest("a-bank", [mapping], [input], processor)]);
        return (selection, request);
    }
}
