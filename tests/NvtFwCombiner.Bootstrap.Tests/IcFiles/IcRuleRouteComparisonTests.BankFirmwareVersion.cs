// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Tests.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares bank-scoped version edits through the existing V2 and IC owners.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Covers every Perfect count and both Partial shapes, with independent bank edits.</summary>
    public static TheoryData<string, int, string, string> BankFirmwareVersionCases()
    {
        TheoryData<string, int, string, string> cases = [];
        foreach (IcPublishedRoute row in IcRuleRouteComparisonFixture.LoadCatalog().PublishedRoutes.Where(static row =>
            row.DynamicPublication?.CompositeProfileId is not null &&
            row.Publication.Axes.IcId is "NT51919" or "NT51929" or "NT51932" or "NT51950" or "NT51951"))
        {
            int first = checked((int)IcRuleSelector.ParseInteger(row.Publication.Selections[0].Facts["ic-count"]));
            int last = first == 1 || row.Publication.Axes.IcId is "NT51950" or "NT51951" ? first : 8;
            for (int count = first; count <= last; count++)
            {
                cases.Add(row.RouteId, count, "a", "a-bank");
                cases.Add(row.RouteId, count, "b", "b-bank");
                cases.Add(row.RouteId, count, "both", "a-bank");
                cases.Add(row.RouteId, count, "both", "b-bank");
                cases.Add(row.RouteId, count, "both", "both");
            }
        }
        Assert.Equal(140, cases.Count);
        return cases;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>Both the version map and CtrlRAM compilation reject a bank linked to another IC in the family.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void BankBLinkedToAnotherIcRetainsTheLocalParentRefusal(bool resolveVersionMap)
        {
            CapabilityRouteIdentity identity = new("NT51929", ExperienceIds.CtrlRamReplace, "1-ic", "nt51929-ab-merge-512k");
            // The published request selects both banks. The interactive request selects B alone.
            (V2RuntimeReferenceBankReplacePlan plan, IcBankReplaceCompileRequest request, _) =
                Comparison.PrepareBankFirmwareVersionComparison(identity.RouteId, 1, resolveVersionMap ? "both" : "b", "b-bank");
            IcBuiltInFirmwareSource source = IcTreeResourceFixture.Changed(
                "bank: \"b-bank\"\n        rule: \"nt51929-ctrlram-replace-fw200-single@nt51929-ctrlram-fw200-single-full-flash\"",
                "bank: \"b-bank\"\n        rule: \"nt51919-ctrlram-replace-fw200-single@nt51929-ctrlram-fw200-single-full-flash\"",
                "ic/nt51929.yaml");
            IcPublishedRoute row = Assert.Single(source.Catalog.Require().PublishedRoutes,
                candidate => candidate.RouteId == identity.RouteId);

            BuiltInFirmwareSourceResult<CompiledComposition> result = resolveVersionMap
                ? source.Compilation.CompileBankReplace(identity, Assert.Single(row.Publication.Selections), request)
                : new IcBuiltInFirmwareRouteCompilation(source).CompileCtrlRamBanks(identity, row, request.Reference,
                    request.Topology.ChipCount, BankSelectionSourceRequests(plan, request), plan.AbLayout);

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
                BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(result).Refusal;
            Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, refusal.Kind);
            IcFileError error = Assert.IsType<IcFileError>(refusal.IcError);
            Assert.Equal(IcFileErrorCode.InvalidField, error.Code);
            Assert.Equal("rules/ab-replace.nt51929.yaml", error.SourcePath);
            Assert.Equal("same-IC bank-local parent", error.Subject);
            CompositionIssue issue = Assert.Single(result.GetIssues());
            Assert.Equal("capability.route.unavailable", issue.Code);
            Assert.Equal("CompilationRejected: same-IC bank-local parent", issue.Message);
        }

        /// <summary>Real AB inputs retain the V2 local plans, publication, write authority and complete output.</summary>
        [Theory]
        [InlineData(AbCtrlRamBankSelection.A, false, false)]
        [InlineData(AbCtrlRamBankSelection.A, true, false)]
        [InlineData(AbCtrlRamBankSelection.B, false, false)]
        [InlineData(AbCtrlRamBankSelection.B, false, true)]
        [InlineData(AbCtrlRamBankSelection.Both, false, false)]
        [InlineData(AbCtrlRamBankSelection.Both, true, false)]
        [InlineData(AbCtrlRamBankSelection.Both, false, true)]
        [InlineData(AbCtrlRamBankSelection.Both, true, true)]
        public async Task BankLocalCompilationMatchesOuterPlan(AbCtrlRamBankSelection selection, bool editA, bool editB)
        {
            AbCtrlRamDraftState draft = new(selection, editA ? new CtrlRamFirmwareVersionDraftState(0x21, 0x32) : null,
                editB ? new CtrlRamFirmwareVersionDraftState(0x29, 0x41) : null);
            string[] devices = ["NT51929", "NT51950"];
            foreach (string ic in devices)
            {
                await AssertBankLocalCompilationMatchesOuterPlanAsync(ic, selection, draft, editA, editB);
            }
        }

        private async Task AssertBankLocalCompilationMatchesOuterPlanAsync(
            string ic, AbCtrlRamBankSelection selection, AbCtrlRamDraftState draft, bool editA, bool editB)
        {
            using TempWorkspace workspace = TempWorkspace.Create("bank-local-plans");
            bool osd = ic == "NT51950";
            string referenceCase = osd ? "nt51950-ab-osd-d03t02-20260924" : "nt51929-ab-t05-d06";
            string sourceCase = osd ? "nt51950-fw200-single-auto-prj-676-20260717" : "nt51929-fw200-single-auto-prj-594-20260717";
            JsonElement reference = CanonicalGoldenTestData.LoadDirectCase("ab-merge", referenceCase);
            JsonElement sources = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", sourceCase);
            byte[] seed = IcMetadataComparisonFixture.ReadArtifact(CanonicalGoldenTestData.Artifact(reference, "expected-output"), referenceCase);
            Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
            {
                [CompositionSlotIds.ReplaceBase] = seed,
                ["replace-ctrlram-normal"] = IcMetadataComparisonFixture.ReadArtifact(
                    CanonicalGoldenTestData.Artifact(sources, "postbuild-normal-ctrlram"), sourceCase),
            };
            Assert.Equal(osd ? 0x100000 : 0x80000, seed.Length);
            Assert.Equal(655360, inputs["replace-ctrlram-normal"].Length);
            if (!osd)
            {
                inputs["replace-ctrlram-nf"] = IcMetadataComparisonFixture.ReadArtifact(
                    CanonicalGoldenTestData.Artifact(sources, "postbuild-nf-ctrlram"), sourceCase);
                inputs["replace-ctrlram-vn"] = IcMetadataComparisonFixture.ReadArtifact(
                    CanonicalGoldenTestData.Artifact(sources, "postbuild-vn-ctrlram"), sourceCase);
                Assert.Equal(1624, inputs["replace-ctrlram-nf"].Length);
                Assert.Equal(6496, inputs["replace-ctrlram-vn"].Length);
            }

            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            ActiveSessionSnapshot baseline = PrepareCtrlRamHost(await Comparison.CtrlRamHostAsync(false), ic, "single", paths, inputs, draft);
            ActiveSessionSnapshot candidate = PrepareCtrlRamHost(await Comparison.CtrlRamHostAsync(true), ic, "single", paths, inputs, draft);
            CompiledComposition expected = Assert.IsType<ResolvedCapability>(baseline.ExactCapability).CompiledComposition;
            CompiledComposition actual = Assert.IsType<ResolvedCapability>(candidate.ExactCapability).CompiledComposition;
            AssertBankPlans(expected.Plan, actual.Plan);
            RuntimeReferenceBankReplaceV2CompilationContext v2 = Assert.IsType<RuntimeReferenceBankReplaceV2CompilationContext>(
                expected.V2Details.Provenance.Context);
            IcPhysicalMapCompilationContext context = Assert.IsType<IcPhysicalMapCompilationContext>(actual.V2Details.Provenance.Context);
            IcReferenceBankCompilationContext banks = Assert.IsType<IcReferenceBankCompilationContext>(context.BankReference);
            Assert.Same(actual.Plan, banks.CheckedPlan);
            string[] selected = selection == AbCtrlRamBankSelection.Both ? ["a-bank", "b-bank"] :
                selection == AbCtrlRamBankSelection.A ? ["a-bank"] : ["b-bank"];
            Assert.Equal(selected, banks.Banks.Select(static bank => bank.BankId));
            Assert.Equal(selected, v2.Banks.Select(static bank => bank.BankId));
            foreach ((CompiledReferenceBank before, CompiledReferenceBank after) in v2.Banks.Zip(banks.Banks))
            {
                Assert.Equal(before.WorkspaceId, after.WorkspaceId);
                Assert.Equal(before.OutputRange, after.OutputRange);
                Assert.Equal(before.Reference, after.Reference);
                int start = after.BankId == "a-bank" ? 0 : 0x40000;
                Assert.Equal(new ByteRange(start, 0x40000), after.OutputRange);
                Assert.Equal(new FirmwareArtifactPayload(after.Reference.ArtifactId, seed.AsSpan(start, 0x40000)).Identity, after.Reference);
                AssertBankPlans(before.LocalComposition.Plan, after.LocalComposition.Plan);
                Assert.Equal(inputs.Keys.Where(static key => key != CompositionSlotIds.ReplaceBase).Order(StringComparer.Ordinal),
                    after.LocalComposition.V2Details.InputContract.SpaceBindings.Where(static input => input.SlotId == "ctrlram-source")
                        .Select(static input => input.AddressSpaceId).Order(StringComparer.Ordinal));
                CtrlRamFirmwareVersionDraftState? edit = after.BankId == "a-bank" ? draft.AVersion : draft.BVersion;
                CompiledFirmwareConfigBackupVersionValidation? version = after.LocalComposition.V2Details.Provenance.ValidationRequirements
                    .OfType<CompiledFirmwareConfigBackupVersionValidation>().SingleOrDefault();
                Assert.Equal(edit?.FirmwareVersion, version?.FirmwareVersion);
                Assert.Equal(edit?.FirmwareSubVersion, version?.FirmwareSubVersion);
                Assert.Equal(before.LocalComposition.V2Details.Provenance.ResolvedMap.ImageMap.MapId,
                    after.LocalComposition.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
                Assert.Equal(after.LocalComposition.V2Details.Provenance.ValidationRequirements,
                    actual.V2Details.Provenance.ValidationRequirements.OfType<CompiledBankScopedValidation>()
                        .Where(validation => validation.Bank == after).Select(static validation => validation.Local));
                if (osd)
                {
                    Assert.Contains(after.LocalComposition.Plan.OrderedOperations, static operation =>
                        operation.Kind == CompositionOperationKind.ReplaceRange && operation.SourceSpaceId == "replace-ctrlram-normal" &&
                        operation.TargetRange.Start == 0x25610);
                }
            }
            if (osd)
            {
                Assert.Equal(0x100000, context.SourceEnvelope?.ActualOutputLength);
                Assert.All(actual.Plan.OrderedOperations, static operation => Assert.True(operation.TargetRange.EndExclusive <= 0x80000));
                if (selection == AbCtrlRamBankSelection.A)
                {
                    Assert.DoesNotContain(actual.Plan.OrderedOperations, static operation => operation.OperationId == "ab-replace/b-finalize");
                }
                else
                {
                    CompositionOperation finalizer = Assert.Single(actual.Plan.OrderedOperations,
                        static operation => operation.OperationId == "ab-replace/b-finalize");
                    Assert.Equal(new ByteRange(0, 0x80000), finalizer.TargetRange);
                    Assert.Equal<ByteRange>([new(0x4A100, 4), new(0x4A110, 4), new(0x4A130, 4)], finalizer.DeclaredWriteRanges);
                }
            }
            await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, "single", inputs, draft, workspace);
            if (osd)
            {
                byte[] output = IcRuleGoldenExecutionTests.ReadPath(workspace.PathFor("ic/result.bin"));
                Assert.Equal(seed[0x80000..], output[0x80000..]);
                foreach (CompiledReferenceBank bank in banks.Banks)
                {
                    int offset = bank.BankId == "a-bank" ? 0x25610 : 0x65610;
                    Assert.Equal(inputs["replace-ctrlram-normal"][0], output[offset]);
                }
            }
            else if (selection == AbCtrlRamBankSelection.Both && !editA && !editB)
            {
                using TempWorkspace alternate = TempWorkspace.Create("bank-local-andes");
                const string andes = "nt51929-andes-normal-cross-110us-to-115us-20260724";
                inputs["replace-ctrlram-normal"] = IcMetadataComparisonFixture.ReadArtifact(
                    CanonicalGoldenTestData.Artifact(CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", andes), "normal-ctrlram-input"), andes);
                Assert.Equal(655360, inputs["replace-ctrlram-normal"].Length);
                await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, "single", inputs, draft, alternate);
            }
        }

        private static void AssertBankPlans(CompositionPlan expected, CompositionPlan actual)
        {
            Assert.Empty(NeutralPlanComparison.Compare(expected, actual));
            Assert.Equal(CompiledComposition.FingerprintRulePlan(expected), CompiledComposition.FingerprintRulePlan(actual));
        }

        /// <summary>Legal bank edits succeed with the same V2 plan, processor authority, complete output and write ranges.</summary>
        [Theory]
        [MemberData(nameof(BankFirmwareVersionCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task BankFirmwareVersionRetainsCompleteV2Results(string routeId, int count, string banks, string edits)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            ArgumentNullException.ThrowIfNull(banks);
            ArgumentNullException.ThrowIfNull(edits);
            using TempWorkspace workspace = TempWorkspace.Create("released-bank-version");
            Dictionary<string, byte[]> inputs = await Comparison.SyntheticAbCtrlRamHostInputsAsync(Comparison.RouteIdentity(routeId).IcId, count, workspace);
            (V2RuntimeReferenceBankReplacePlan expected, IcBankReplaceCompileRequest request, IcRuleSelection rule) =
                Comparison.PrepareBankFirmwareVersionComparison(routeId, count, banks, edits, inputs[CompositionSlotIds.ReplaceBase]);

            IcCompiledRulePlan actual = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                IcRuleCompiler.Compile(Comparison.Products.Catalog, rule, request)).Value;

            AssertBankPlans(expected.Plan, actual.Plan);
            Assert.Empty(Comparison.CompareBankValidations(expected, actual));
            Assert.Equal(expected.Banks.Select(static bank => bank.BankInstanceId), actual.BankLocals.Select(static item => item.Binding.BankInstanceId));
            for (int index = 0; index < expected.Banks.Count; index++)
            {
                V2RuntimeReferenceBankReplaceBinding before = expected.Banks[index];
                (BankReferencePlanBinding binding, IcCompiledBankLocal local) = actual.BankLocals[index];
                Assert.Same(binding.LocalPlan, local.Compiled.Plan);
                Assert.Same(binding.Reference, actual.CapturedReferences[index + 1]);
                Assert.Equal(before.Reference.Bytes.ToArray(), binding.Reference.Bytes.ToArray());
                AssertBankPlans(before.LocalComposition.Plan, binding.LocalPlan);
                Assert.Equal(request.Banks[index].FirmwareVersionEdit, local.Request.FirmwareVersionEdit);
                Assert.Same(request.Banks[index].FirmwareVersionMap, local.Request.FirmwareVersionMap);
            }
            Assert.All(request.Banks, bank =>
            {
                int patchCount = bank.FirmwareVersionEdit is null ? 0 : 2;
                Assert.Equal(patchCount, actual.Plan.OrderedOperations.Count(operation =>
                    operation.Kind == CompositionOperationKind.PatchScalar && operation.TargetSpaceId == $"ab-replace/{bank.BankInstanceId}/work"));
            });
            await Comparison.AssertBankFirmwareVersionRuntimeMatchesV2Async(routeId, expected, request);
            AbCtrlRamBankSelection selected = banks == "a" ? AbCtrlRamBankSelection.A :
                banks == "b" ? AbCtrlRamBankSelection.B : AbCtrlRamBankSelection.Both;
            CtrlRamFirmwareVersionDraftState version = new(0x27, 0x04);
            AbCtrlRamDraftState draft = new(selected,
                edits is "a-bank" or "both" ? version : null, edits is "b-bank" or "both" ? version : null);
            await Comparison.AssertCtrlRamHostRunsEqualAsync(Comparison.RouteIdentity(routeId).IcId,
                SyntheticAbIcNumber(Comparison.RouteIdentity(routeId).IcId, count), inputs, draft, workspace);
        }

        /// <summary>Invalid lengths, regions and bounds retain V2's exact edit refusal on a selected bank.</summary>
        [Theory]
        [InlineData("NT51929", "1-ic", 0x1F200, 1, 0x1F211, 1)]
        [InlineData("NT51929", "1-ic", 0x1F200, 2, 0x1F211, 2)]
        [InlineData("NT51929", "1-ic", 0, 2, 0x1F211, 1)]
        [InlineData("NT51929", "1-ic", 0x1F200, 2, 0x2E011, 1)]
        [InlineData("NT51929", "1-ic", 0x40000, 2, 0x1F211, 1)]
        [InlineData("NT51950", "1-ic", 0x22200, 1, 0x22211, 1)]
        [InlineData("NT51951", "2-ic", 0x22200, 2, 0x36011, 1)]
        public void BankFirmwareVersionInvalidEditKeepsV2Issue(string ic, string variant, long start, long length, long subStart, long subLength)
        {
            (CapabilityRouteIdentity identity, IcRuleSelection _) = Comparison.BankProofSelection(ic, variant);
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, IcRuleSelection outer) =
                Comparison.PrepareBankFirmwareVersionComparison(identity.RouteId, variant == "1-ic" ? 1 : 2, "b", "b-bank");
            IcBankReplaceRequest bank = request.Banks[0];
            V2RuntimeReferenceReplaceFirmwareVersionEdit invalid = bank.FirmwareVersionEdit! with
            {
                SourceFirmwareVersionAndBarRange = new ByteRange(start, length),
                SourceFirmwareSubVersionRange = new ByteRange(subStart, subLength),
            };
            request = request with { Banks = [bank with { FirmwareVersionEdit = invalid }] };
            BankReplaceRouteBinding route = Comparison.Products.FindBankDefinition(identity.RouteId) ?? throw new InvalidDataException("No bank route.");
            FirmwareArtifactPayload reference = new(request.ReferenceBinding.BindingId, prepared.Banks[0].Reference.Bytes);
            V2RuntimeReferenceReplaceCompileRequest replace = Assert.Single(BankSelectionSourceRequests(prepared, request)).Replace;

            V2CompositionPlanCompileResult expected = BuiltInV2BundleRegistry.All[route.Local.Route.BundleId].CompileRuntimeReferenceReplace(
                route.Local.Route.ProfileId, route.Local.Route.ProfileVersion, ic, ExperienceIds.CtrlRamReplace, request.Topology, [reference], replace);
            IcFileError actual = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(IcRuleCompiler.Compile(Comparison.Products.Catalog, outer, request)).Error;

            Assert.False(expected.IsCompiled);
            Assert.Equal("profile.v2.runtime-reference-replace.firmware-version-edit-invalid", Assert.Single(expected.Issues).Code);
            Assert.Equal(IcFileErrorCode.InvalidCompilation, actual.Code);
            Assert.Equal(Assert.Single(expected.Issues).Code, actual.Subject);
        }

        /// <summary>A bank edit cannot silently drop metadata and compile without backup write authority.</summary>
        [Fact]
        public void BankFirmwareVersionWithoutResolvedLocalMapIsRefused()
        {
            (CapabilityRouteIdentity identity, IcRuleSelection _) = Comparison.BankProofSelection("NT51929", "1-ic");
            (V2RuntimeReferenceBankReplacePlan _, IcBankReplaceCompileRequest request, IcRuleSelection rule) =
                Comparison.PrepareBankFirmwareVersionComparison(identity.RouteId, 1, "a", "a-bank");
            request = request with { Banks = [request.Banks[0] with { FirmwareVersionMap = null }] };

            IcFileError actual = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(IcRuleCompiler.Compile(Comparison.Products.Catalog, rule, request)).Error;

            Assert.Equal(IcFileErrorCode.InvalidCompilation, actual.Code);
            Assert.Equal("profile.v2.runtime-reference-replace.firmware-version-edit-invalid", actual.Subject);
        }

        /// <summary>The shared authoring owner refuses edits on either unselected bank without publishing a revision.</summary>
        [Theory]
        [InlineData(AbCtrlRamBankSelection.A)]
        [InlineData(AbCtrlRamBankSelection.B)]
        public async Task BankFirmwareVersionUnselectedEditKeepsV2Issue(AbCtrlRamBankSelection selected)
        {
            using TempWorkspace workspace = TempWorkspace.Create("bank-version-unselected");
            Dictionary<string, byte[]> inputs = Comparison.AbCtrlRamHostInputs("NT51929", "single", "nt51929-fw200-single-auto-prj-594-20260717");
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices host = await Comparison.CtrlRamHostAsync(false);
            AuthoringSessionState session = new(ExperienceIds.CtrlRamReplace);
            CtrlRamAuthoringSessionPreparation prepared = host.CtrlRamAuthoring.PrepareSession(session, "NT51929", "single", paths, inputs,
                new AbCtrlRamDraftState(selected));
            Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
            CtrlRamFirmwareVersionDraftState edit = new(0x27, 0x04);
            AbCtrlRamDraftState draft = new(selected, selected == AbCtrlRamBankSelection.B ? edit : null,
                selected == AbCtrlRamBankSelection.A ? edit : null);

            CtrlRamAuthoringTransitionResult actual = host.CtrlRamAuthoring.TransitionFirmwareVersionCompilation(
                session, "NT51929", "single", paths, draft);

            Assert.False(actual.Succeeded);
            Assert.Equal("authoring.ctrlram.unselected-bank-version", Assert.Single(actual.Issues).Code);
            Assert.Same(prepared.AcceptedSession, session.CurrentSnapshot);
        }
    }

    private (V2RuntimeReferenceBankReplacePlan Expected, IcBankReplaceCompileRequest Request, IcRuleSelection Rule)
        PrepareBankFirmwareVersionComparison(string routeId, int count, string banks, string edits, byte[]? referenceBytes = null)
    {
        CapabilityRouteIdentity identity = RouteIdentity(routeId);
        IcPublishedRoute row = products.Catalog.PublishedRoutes.First(row => row.RouteId == routeId);
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        ImmutableDictionary<string, IcFactValue> facts = declaration.Facts.SetItem("ic-count", IcFactValue.Integer(count))
            .SetItem("setting.banks", IcFactValue.String(banks));
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(products.Catalog, identity.IcId, declaration.BindingId, facts)).Value;
        (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
            PrepareCanonicalBankComparison(products.Catalog, identity, rule, 0, false, out string blocker)
                ?? throw new InvalidDataException(blocker);
        if (referenceBytes is not null)
        {
            (prepared, request) = RebindReleasedBankReference(identity, prepared, request, referenceBytes);
        }
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(products.Catalog, rule, request.Banks[0].BankInstanceId, request.Topology);
        IcPublishedRoute parent = Assert.Single(products.DynamicSource.Publication.FindDynamicBankLocals(identity, local));
        CapabilityRouteIdentity localIdentity = new(identity.IcId, ExperienceIds.CtrlRamReplace,
            parent.Publication.Axes.IcCountVariant, parent.Publication.Axes.MapVariant);
        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);
        request = request with
        {
            Banks = [.. request.Banks.Select(bank =>
            {
                bool edited = edits == "both" || edits == bank.BankInstanceId;
                FirmwareArtifactPayload slice = new(request.ReferenceBinding.BindingId,
                    prepared.Banks.First(item => item.BankInstanceId == bank.BankInstanceId).Reference.Bytes);
                FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap map =
                    compiler.ReadDynamicPhysicalFacts(localIdentity, local, [slice], request.Topology).Require();
                long start = map.ImageMap.Regions.First(static region => region.RegionId == "fw-config-source").Range.Start;
                return bank with { FirmwareVersionEdit = edited ? VersionEdit(start) : null, FirmwareVersionMap = edited ? map : null };
            })],
        };
        BankReplaceRouteBinding route = products.FindBankDefinition(routeId) ?? throw new InvalidDataException("No bank route.");
        TrustedProfileBundleCatalog catalog = BuiltInV2BundleRegistry.GetSelectedBundleEvidence(route.Local.Route.BundleId).Catalog;
        V2RuntimeReferenceBankReplacePlan expected = V2CompositionPlanCompiler.PrepareAbRuntimeReferenceReplace(
            prepared.AbLayout, request.Reference, route.Definition, count, catalog, BankSelectionSourceRequests(prepared, request));
        return (expected, request, rule);
    }

    private async Task AssertBankFirmwareVersionRuntimeMatchesV2Async(string routeId, V2RuntimeReferenceBankReplacePlan expected,
        IcBankReplaceCompileRequest request)
    {
        CapabilityRouteIdentity identity = RouteIdentity(routeId);
        IcBuiltInFirmwareSource source = RuntimePinnedSource(identity,
            products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
        IcPublishedRoute row = source.Catalog.Require().PublishedRoutes.First(row => row.RouteId == routeId);
        CompiledComposition layout = source.ReadAbCtrlRamRoute(identity, request.Reference).Require().Layout;
        CompiledComposition actual = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Available>(
            new IcBuiltInFirmwareRouteCompilation(source).CompileCtrlRamBanks(identity, row, request.Reference,
                request.Topology.ChipCount, BankSelectionSourceRequests(expected, request), layout)).Value;
        await AssertReleasedBankCompilationAsync(identity, expected, request, actual);
    }
}
