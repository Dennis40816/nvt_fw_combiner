// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Distinguishes source wiring from missing executable authority in the unchanged publication.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>A V2-admitted mapping outside the pinned example retains complete plan and output parity.</summary>
        [Fact]
        public async Task CtrlRamPublicHostRuntimeMappingMatchesV2()
        {
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-mapping-admission");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs("nt51926-fw200-single-auto-prj-597-20260718", 0x40000);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            ActiveSessionSnapshot expected = PrepareCtrlRamHost(v2, "NT51926", "single", paths, inputs, null);
            ResolvedCapability capability = Assert.IsType<ResolvedCapability>(expected.ExactCapability);
            IcPublishedRoute row = Assert.Single(Comparison.Products.Catalog.PublishedRoutes, row => row.RouteId == capability.Identity.RouteId);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            string actualDigest = CompiledComposition.FingerprintRulePlan(capability.CompiledComposition.Plan);

            Assert.NotEqual(declaration.V2PlanFingerprint, actualDigest);
            await Comparison.AssertCtrlRamHostRunsEqualAsync("NT51926", "single", inputs, null, workspace);
            Comparison.CapturedOutput.WriteLine($"{row.RouteId}: published={declaration.V2PlanFingerprint}; requested={actualDigest}");
        }

        /// <summary>A V2-admitted cascade count uses the declared binding interval and retains complete output parity.</summary>
        [Fact]
        public async Task CtrlRamPublicHostRuntimeCascadeCountMatchesV2()
        {
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-count-admission");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs("nt51926-fw200-cascade3-auto-prj-597-20260718", 0x40000);
            await Comparison.AssertCtrlRamHostRunsEqualAsync("NT51926", "cascade", inputs, null, workspace);
        }

        /// <summary>Runtime inputs retain the V2 plan, selected map and complete output through the public host.</summary>
        [Theory]
        [InlineData("single", "nt51926-fw200-single-auto-prj-597-20260718", false)]
        [InlineData("cascade", "nt51926-fw200-cascade3-auto-prj-597-20260718", false)]
        [InlineData("cascade", "nt51926-fw200-cascade3-auto-prj-597-20260718", true)]
        public async Task CtrlRamRuntimeReferenceSingleAdmission(string number, string caseId, bool editVersion)
        {
            ArgumentNullException.ThrowIfNull(number);
            ArgumentNullException.ThrowIfNull(caseId);
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-single-admission");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs(caseId, 0x40000);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CtrlRamFirmwareVersionDraftState? draft = editVersion ? StandardMatrixVersionPair("NT51926", inputs) : null;
            ActiveSessionSnapshot baseline = PrepareCtrlRamHost(await Comparison.CtrlRamHostAsync(false),
                "NT51926", number, paths, inputs, draft);
            ActiveSessionSnapshot candidate = PrepareCtrlRamHost(await Comparison.CtrlRamHostAsync(true),
                "NT51926", number, paths, inputs, draft);
            ResolvedCapability capability = Assert.IsType<ResolvedCapability>(baseline.ExactCapability);
            CompiledComposition expected = capability.CompiledComposition;
            CompiledComposition actual = Assert.IsType<ResolvedCapability>(candidate.ExactCapability).CompiledComposition;
            string digest = CompiledComposition.FingerprintRulePlan(expected.Plan);
            Assert.Equal(digest, CompiledComposition.FingerprintRulePlan(actual.Plan));
            Assert.Equal(expected.V2Details.Provenance.ResolvedMap.ImageMap.MapId, actual.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
            Assert.Equal(expected.V2Details.Provenance.ResolvedMap.TopologySelection, actual.V2Details.Provenance.ResolvedMap.TopologySelection);
            if (number == "single")
            {
                IcPublishedRoute route = Assert.Single(Comparison.Products.Catalog.PublishedRoutes,
                    row => row.RouteId == capability.Identity.RouteId);
                Assert.NotEqual(Assert.Single(route.Publication.Selections).V2PlanFingerprint, digest);
            }
            else
            {
                Assert.Equal(3, actual.V2Details.Provenance.ResolvedMap.TopologySelection?.ChipCount);
            }

            await Comparison.AssertCtrlRamHostRunsEqualAsync("NT51926", number, inputs, draft, workspace);
        }

        /// <summary>Publication can select the rule again without losing admission of the exact runtime request.</summary>
        [Fact]
        public void CtrlRamRuntimeReferenceSingleAdmissionSurvivesPublishedSelection()
        {
            IcBuiltInFirmwareSource source = Comparison.Products.DynamicSource;
            (IcPublishedRoute row, IcRuleSelection selection, IcRuleCompileRequest seed) =
                Comparison.PinnedReferenceRequest(source, Comparison.PinnedReferenceIdentity());
            V2RuntimeReferenceReplaceCompileRequest request = new(
                seed.Inputs.Select(static input => new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)),
                seed.Mappings, processorProtocolPlan: Assert.Single(seed.Processors.Values).Protocol);
            IcRuntimeReferenceInputs inputs = IcDocument.Value(IcRuntimeReferenceInputs.Admit(selection, request));
            IcRuleSelection published = IcDocument.Value(IcRuleSelector.SelectPublished(
                source.Catalog.Require(), row, Assert.Single(row.Publication.Selections), []));
            IcRuleCompileRequest projected = new(inputs.Inputs, inputs.Mappings, seed.Processors) { PreparedReference = inputs };

            Assert.Same(request, inputs.Request);
            Assert.True(inputs.Matches(published, projected));

            IcTreeSourceIdentity tree = source.Capture.Capture!.Identity;
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            (IcCompiledRulePlan plan, IcPublishedPlanBinding binding) = IcDocument.Value(IcPublishedPlanBinding.Admit(
                row, declaration, source.Catalog.Require(), tree,
                new IcRuntimePlanAuthority(IcRuntimePlanKind.Reference, tree.TreeDigest, row.RouteId), projected));

            Assert.Equal(CompiledComposition.FingerprintRulePlan(plan.Plan), binding.PlanFingerprint);
            Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch,
                Assert.IsType<IcPublishedPlanRefusal>(IcPublishedPlanBinding.Admit(row, declaration, plan.Plan).Refusal).Kind);
        }

        /// <summary>Changing only an ignored source tail leaves the complete preview equal to the V2 control.</summary>
        [Fact]
        public async Task CtrlRamRuntimeReferenceSingleAdmissionIgnoresSourceTail()
        {
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-source-tail");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs("nt51926-fw200-single-auto-prj-597-20260718", 0x40000);
            const string source = "replace-ctrlram-normal";
            byte[] ctrlRam = inputs[source];
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            ActiveSessionSnapshot baseline = PrepareCtrlRamHost(v2, "NT51926", "single", paths, inputs, null);
            CompositionRunResult expected = await ExecuteCtrlRamHostAsync(v2, baseline, "NT51926", "single", paths,
                false, workspace.PathFor("v2.bin"));

            CompiledComposition control = Assert.IsType<ResolvedCapability>(baseline.ExactCapability).CompiledComposition;
            long prefix = control.Plan.OrderedOperations.Where(static operation =>
                operation.Kind == CompositionOperationKind.ReplaceRange && operation.SourceSpaceId == source)
                .Max(static operation => operation.SourceRange!.Value.EndExclusive);
            Assert.True(prefix < ctrlRam.Length);
            ctrlRam.AsSpan(checked((int)prefix)).Fill(0xA5);
            paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            ActiveSessionSnapshot candidate = PrepareCtrlRamHost(current, "NT51926", "single", paths, inputs, null);
            CompositionRunResult actual = await ExecuteCtrlRamHostAsync(current, candidate, "NT51926", "single", paths,
                false, workspace.PathFor("ic.bin"));

            Assert.True(expected.Succeeded);
            Assert.True(actual.Succeeded);
            CompiledComposition compiled = Assert.IsType<ResolvedCapability>(candidate.ExactCapability).CompiledComposition;
            CompositionOperation[] writes = [.. compiled.Plan.OrderedOperations.Where(operation =>
                operation.Kind == CompositionOperationKind.ReplaceRange && operation.SourceSpaceId == source)];
            Assert.NotEmpty(writes);
            Assert.Equal(prefix, writes.Max(static operation => operation.SourceRange!.Value.EndExclusive));
            Assert.Equal(expected.OutputBytes.ToArray(), actual.OutputBytes.ToArray());
        }

        /// <summary>A short reference and an empty replacement retain the V2 preparation refusal order.</summary>
        [Fact]
        public async Task CtrlRamRuntimeReferenceSingleAdmissionRejectsShortReference()
        {
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-short-reference");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs("nt51926-fw200-single-auto-prj-597-20260718", 0x3FFFF);
            inputs["replace-ctrlram-normal"] = [];
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51926", "single", paths, inputs);
            CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51926", "single", paths, inputs);

            Assert.Null(expected.AcceptedSession);
            Assert.Null(actual.AcceptedSession);
            Assert.NotEmpty(expected.Issues);
            Assert.Equal(expected.Issues.Select(static issue => (issue.Code, issue.OperationId, issue.Severity)),
                actual.Issues.Select(static issue => (issue.Code, issue.OperationId, issue.Severity)));
        }

        /// <summary>Short sources, escaped targets and overlaps retain V2 issue identity and order.</summary>
        [Theory]
        [InlineData(4, "profile.v2.runtime-reference-replace.source-out-of-bounds")]
        [InlineData(3, "profile.v2.runtime-reference-replace.target-out-of-bounds")]
        [InlineData(3, "profile.v2.runtime-reference-replace.ctrlram-target-invalid")]
        [InlineData(3, "profile.v2.plan.operation-overlap")]
        public void CtrlRamRuntimeReferenceSingleAdmissionRefusals(int length, string code)
        {
            ArgumentNullException.ThrowIfNull(code);
            (V2CompositionPlanCompileResult expected, BuiltInFirmwareSourceResult<CompiledComposition> actual, _) =
                Comparison.CompileReferenceRangeBoundary(3, length,
                    request =>
                    {
                        ExplicitMapping first = request.Mappings[0];
                        return code switch
                        {
                            "profile.v2.runtime-reference-replace.target-out-of-bounds" => request with
                            {
                                Mappings = [ReferenceAdmissionMapping(first, targetStart: request.Inputs[0].Length - 1)],
                            },
                            "profile.v2.runtime-reference-replace.ctrlram-target-invalid" => request with
                            {
                                Mappings = [ReferenceAdmissionMapping(first, targetStart: 0)],
                            },
                            "profile.v2.plan.operation-overlap" => request with
                            {
                                Mappings = [first, new ExplicitMapping("second", first.Sequence + 1, first.OperationKind,
                                    first.SourceBindingId, first.SourceRange, first.TargetSpaceId, first.TargetRange,
                                    first.OverlapPolicy, first.Alignment, first.Reason)],
                            },
                            _ => request,
                        };
                    });

            Assert.False(expected.IsCompiled);
            Assert.Equal(code, expected.Issues[0].Code);
            _ = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actual);
            Assert.Equal(expected.Issues.Select(static issue => (issue.Code, issue.OperationId, issue.Severity)),
                actual.GetIssues().Select(static issue => (issue.Code, issue.OperationId, issue.Severity)));
        }
    }
}
