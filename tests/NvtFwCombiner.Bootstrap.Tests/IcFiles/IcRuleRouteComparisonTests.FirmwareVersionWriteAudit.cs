// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Audits complete synthetic version-edit outputs against existing compiler write authority.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs version audits in the existing duration-balanced comparison group.</summary>
    public sealed partial class Group08
    {
        /// <summary>Every Perfect cascade count prepares, previews and builds with a paired version edit.</summary>
        [Theory]
        [MemberData(nameof(CtrlRamDeclaredCascadeCounts), MemberType = typeof(IcRuleRouteComparisonTests))]
        [InlineData("NT51919", 2)]
        [InlineData("NT51929", 2)]
        [InlineData("NT51932", 2)]
        public async Task FirmwareVersionCascadeHostsKeepDeclaredWrites(string ic, int count)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("version-cascade-write-audit");
            Dictionary<string, byte[]> inputs = Comparison.SyntheticPerfectCascadeInputs(ic, count);

            await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, SyntheticAbIcNumber(ic, count), inputs,
                StandardMatrixVersionPair(ic, inputs), workspace);
        }
    }

    private void AssertCtrlRamVersionWriteAudit(byte[] seed, ResolvedCapability capability, CompositionRunResult[] runs)
    {
        CompiledComposition composition = capability.CompiledComposition;
        IPhysicalCompilationContext context = Assert.IsType<IPhysicalCompilationContext>(
            composition.V2Details.Provenance.Context, exactMatch: false);
        List<ByteRange> writes = [];
        if (context.BankReference is { } banks)
        {
            foreach (CompiledReferenceBank bank in banks.Banks)
            {
                CompositionPlan local = bank.LocalComposition.Plan;
                writes.AddRange(local.OrderedOperations.Where(operation => operation.TargetSpaceId == local.OutputSpaceId)
                    .SelectMany(static operation => operation.DeclaredWriteRanges)
                    .Select(range => new ByteRange(checked(bank.OutputRange.Start + range.Start), range.Length)));
            }
            writes.AddRange(composition.Plan.OrderedOperations.Where(operation =>
                operation.TargetSpaceId == composition.Plan.OutputSpaceId &&
                operation.Kind == CompositionOperationKind.RunExternalProcessor)
                .SelectMany(static operation => operation.DeclaredWriteRanges));
        }
        else
        {
            writes.AddRange(composition.Plan.OrderedOperations.Where(operation =>
                operation.TargetSpaceId == composition.Plan.OutputSpaceId)
                .SelectMany(static operation => operation.DeclaredWriteRanges));
        }
        ByteRange[] authority = [.. writes.Distinct().OrderBy(static range => range.Start).ThenBy(static range => range.Length)];
        IPhysicalCompilationContext? localContext = context.BankReference?.Banks[0].LocalComposition.V2Details.Provenance.Context
            as IPhysicalCompilationContext;
        int? count = context.TopologySelection?.ChipCount ?? localContext?.TopologySelection?.ChipCount;
        string selected = string.Join(",", context.BankReference?.Banks.Select(static bank => bank.BankId) ?? []);
        output.WriteLine($"WRITE-AUDIT | {capability.Identity.RouteId} | count={count} | banks={selected} | " +
            $"space={composition.Plan.OutputSpaceId} | [{string.Join(", ", authority)}] | synthetic/canonical-derived; not Golden");
        ChangedRangePolicy policy = new(authority);
        Assert.All(runs, run =>
        {
            Assert.Equal(seed.Length, run.OutputBytes.Length);
            ChangedRangeVerdict verdict = policy.Evaluate(ByteDiff.FindChangedRanges(seed, run.OutputBytes.Span));
            Assert.True(verdict.IsAllowed, $"Output changed outside declared version/CtrlRAM authority: {string.Join(", ", verdict.ViolatingRanges)}");
        });
    }
}
