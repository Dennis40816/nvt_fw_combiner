// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compiles the declared IC rules and measures every expected compiler blocker.</summary>
public sealed partial class IcRuleGoldenExecutionTests
{
    private async Task<List<PinnedBlocker>> MeasureCaseAsync(JsonElement goldenCase, IcRuleCatalog catalog)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-ic-rule-golden");
        List<PreparedGoldenRoute> routes = await PrepareRoutesAsync(goldenCase, workspace);
        List<PinnedBlocker> blockers = [];
        foreach (PreparedGoldenRoute route in routes)
        {
            CompiledComposition existing = route.Capability.CompiledComposition;
            string runId = Path.GetFileName(workspace.Root);
            Dictionary<string, string> inputHashes = route.Inputs.ToDictionary(
                static pair => pair.Key, static pair => Hash(pair.Value), StringComparer.Ordinal);
            CompositionExecutionResult baseline = await ExecutePlanAsync(existing.Plan, route.Inputs, goldenCase, runId);
            Assert.True(baseline.Status == CompositionExecutionStatus.Succeeded, IssueCodes(baseline.Issues));
            AssertGoldenContract(goldenCase, route.ExpectedView, baseline.OutputBytes.Span);
            IcRuleSelection[] selections = SelectRules(catalog, route, goldenCase);
            Assert.NotEmpty(selections);
            foreach (IcRuleSelection selection in selections)
            {
                IcRuleCompileRequest request = CompileRequest(catalog, selection, route, goldenCase);
                IcFileResult<IcCompiledRulePlan> candidate = IcRuleCompiler.Compile(catalog, selection, request);
                if (candidate is IcFileResult<IcCompiledRulePlan>.Failure failure)
                {
                    blockers.Add(new PinnedBlocker(CaseId(goldenCase), route.Capability.Identity.RouteId,
                        failure.Error.Code, failure.Error.Subject));
                    output.WriteLine($"{CaseId(goldenCase)} | {route.Capability.Identity.RouteId} | " +
                        $"{selection.Binding.Id} | BLOCKED | {failure.Error.Code} | {failure.Error.Subject}");
                    continue;
                }

                IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(candidate).Value;
                // Native AB changes its declared staging/overlay plan; complete
                // byte comparison below remains mandatory for every candidate.
                if (request.Processors.Values.Any(static processor => processor.ManifestInvocation is not null) &&
                    selection.Plan.Initial.Length is not { FurthestPlacementEnd: true })
                {
                    Assert.Empty(NeutralPlanComparison.Compare(existing.Plan, compiled.Plan));
                    Assert.Empty(NeutralPlanComparison.CompareNaming(existing.V2Details.OutputNamingRequirement.FileNameTemplate,
                        existing.V2Details.OutputNamingRequirement.AllowOverride, compiled.Naming.Template, !compiled.Naming.Locked));
                }
                CompositionExecutionResult actual = await ExecutePlanAsync(compiled.Plan, route.Inputs, goldenCase, runId);
                Assert.True(actual.Status == CompositionExecutionStatus.Succeeded, IssueCodes(actual.Issues));
                AssertSameBytes(baseline.OutputBytes.Span, actual.OutputBytes.Span);
                AssertGoldenContract(goldenCase, route.ExpectedView, actual.OutputBytes.Span);
                Assert.All(route.Inputs, pair => Assert.Equal(inputHashes[pair.Key], Hash(pair.Value)));
                output.WriteLine($"{CaseId(goldenCase)} | {route.Capability.Identity.RouteId} | {selection.Binding.Id} | PASS");
            }
        }

        return [.. blockers.Distinct()];
    }

    private static IcRuleSelection[] SelectRules(
        IcRuleCatalog catalog, PreparedGoldenRoute route, JsonElement goldenCase)
    {
        CapabilityRouteIdentity identity = route.Capability.Identity;
        IcRuleInventoryRoute inventory = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(),
            row => row.RouteId == identity.RouteId);
        Assert.Equal(identity.IcId, inventory.IcId);
        IcFacts ic = Assert.Single(catalog.Ics.Values,
            facts => facts.IcIds.Contains(identity.IcId, StringComparer.Ordinal));
        long capacity = route.Capability.CompiledComposition.V2Details.Provenance.PhysicalContext.CapacityBytes;
        List<IcRuleSelection> selected = [];
        foreach (IcRuleInventorySelection seed in inventory.Selections.Where(seed => ic.Layouts[seed.Layout].Size.Length == capacity))
        {
            const string formatFact = "fields.nt51950-partial-family-ab-event-buffer";
            if (seed.Facts.TryGetValue(formatFact, out IcFactValue? format))
            {
                Assert.NotNull(route.AbFormatId);
                if (format.Text != route.AbFormatId)
                {
                    continue;
                }
            }
            ImmutableDictionary<string, IcFactValue>.Builder facts = seed.Facts.ToBuilder();
            foreach ((string space, byte[] bytes) in route.Inputs)
            {
                facts[space] = IcFactValue.String("present");
                facts[space + ".length"] = IcFactValue.Integer(bytes.LongLength);
            }
            if (goldenCase.TryGetProperty("icCount", out JsonElement count))
            {
                facts["ic-count"] = IcFactValue.Integer(count.GetInt32());
            }
            if (route.Inputs.TryGetValue(CompositionAddressSpaceIds.ReferenceBase, out byte[]? reference))
            {
                Assert.True(FirmwareConfigMetadataReader.TryReadBackup(reference, out FirmwareConfigMetadata metadata));
                facts["fields.common-fw-version"] = IcFactValue.String(metadata.CommonFwVersion);
            }

            IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(catalog, identity.IcId, seed.Binding, facts)).Value;
            // A route inventory selection is an example, not an IC Count override. Actual
            // declared case facts may select another count-specific layout under that binding.
            if (rule.Layout.Size.Length == capacity && AcceptsInputSlots(rule,
                route.Capability.CompiledComposition.V2Details.InputContract.SpaceBindings.Select(static binding => binding.SlotId)))
            {
                Assert.Equal(seed.File, rule.Ic.SourcePath);
                Assert.Equal(identity.WorkflowId, rule.Plan.Kind);
                selected.Add(rule);
            }
        }

        return [.. selected.DistinctBy(static rule => (rule.Layout.Id, rule.Plan.Id))];
    }

    private static bool AcceptsInputSlots(IcRuleSelection rule, IEnumerable<string> slots)
    {
        // Fixed-source and runtime-mapping declarations can share map capacity.
        // Only the plan admitting the product's resolved input slots is comparable.
        return slots.All(slot => rule.Plan.UsesInputs.Contains(slot, StringComparer.Ordinal));
    }

    private static IcRuleCompileRequest CompileRequest(
        IcRuleCatalog catalog, IcRuleSelection selection, PreparedGoldenRoute route, JsonElement goldenCase)
    {
        CompiledComposition existing = route.Capability.CompiledComposition;
        ImmutableArray<IcResolvedInput> inputs = [.. existing.V2Details.InputContract.SpaceBindings.Select(binding =>
            new IcResolvedInput(binding.AddressSpaceId, binding.SlotId, route.Inputs[binding.AddressSpaceId].LongLength))];
        HashSet<string> mappingSources = inputs.Where(static input => input.SlotId == "ctrlram-source")
            .Select(static input => input.BindingId).ToHashSet(StringComparer.Ordinal);
        ImmutableArray<ExplicitMapping> mappings = [.. existing.Plan.OrderedOperations.Where(operation =>
            operation.Kind == CompositionOperationKind.ReplaceRange &&
            operation.SourceSpaceId is { } source && mappingSources.Contains(source)).Select(static operation =>
                new ExplicitMapping(operation.OperationId, operation.Sequence, ExplicitMappingOperationKind.ReplaceRange,
                    operation.SourceSpaceId!, operation.SourceRange!.Value, operation.TargetSpaceId, operation.TargetRange,
                    operation.OverlapPolicy, 1, operation.Reason, provenance: operation.Provenance))];
        ImmutableDictionary<string, IcResolvedProcessor>.Builder processors =
            ImmutableDictionary.CreateBuilder<string, IcResolvedProcessor>(StringComparer.Ordinal);
        foreach (IcStep step in selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post)
            .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, selection.Facts, step.Mark)))
        {
            IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[step.Run!]);
            CompositionOperation old = Assert.Single(existing.Plan.OrderedOperations, operation =>
                operation.Kind == CompositionOperationKind.RunExternalProcessor &&
                operation.ExternalProcessorInvocation!.ProcessorId == declaration.InvocationId);
            ExternalProcessorInvocation invocation = Assert.IsType<ExternalProcessorInvocation>(old.ExternalProcessorInvocation);
            if (invocation.ProtocolPlan is not { } protocol)
            {
                processors.Add(step.Run!, IcRuleRouteComparisonFixture.ResolveManifestProcessor(declaration, old.OverlapPolicy));
                continue;
            }

            int count = goldenCase.GetProperty("icCount").GetInt32();
            LegacyCombinerPostbuildProfile profile = Assert.Single(BuiltInPostbuildProfileCatalog.GetProfiles(
                route.Capability.Identity.IcId), profile => profile.ProcessorId == invocation.ProcessorId);
            CanonicalCtrlRamDefinition definition = Assert.Single(CtrlRamV2RouteRegistry.All
                .SelectMany(CanonicalDynamicRouteInventory.CreateCtrlRamDefinitions),
                definition => definition.Identity.RouteId == route.Capability.Identity.RouteId);
            LegacyCombinerPostbuildCommandPlan command = profile.ResolvePlan(definition.Selector, count);
            Assert.Empty(IcRuleRouteComparisonTests.CompareToolCommandFacts(selection.Layout,
                declaration, command.Commands, profile.ProcessorId));
            V2RuntimeReferenceReplacePostbuildPolicy? placement =
                IcRuleRouteComparisonFixture.CreatePlacementPolicy(declaration, profile, count);
            processors.Add(step.Run!, new IcResolvedProcessor(invocation.ProcessorId, invocation.ToolBindingId,
                protocol, old.OverlapPolicy, placement)
            {
                WriteSections = [.. invocation.AllowedWriteRangeSections],
                Assertions = [.. invocation.OutputAssertions],
            });
        }

        return new IcRuleCompileRequest(inputs, mappings, processors.ToImmutable());
    }
}
