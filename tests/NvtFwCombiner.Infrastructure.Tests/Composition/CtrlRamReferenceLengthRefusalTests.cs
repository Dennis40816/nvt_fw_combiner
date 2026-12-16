// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.Infrastructure.Tests.Composition;

/// <summary>The CtrlRAM reference-length refusal carries typed accepted lengths only when they are the complete set.</summary>
public sealed class CtrlRamReferenceLengthRefusalTests
{
    /// <summary>A complete exact set without the refused length is carried, ascending, with the exact issue.</summary>
    [Fact]
    public void CompleteExactSetIsCarriedWithItsIssue()
    {
        LegacyCombinerPostbuildCommandPlan plan = Plan();

        BuiltInFirmwareSourceRefusal refusal = BuiltInCtrlRamRoute.CreateReferenceLengthRefusal(
            plan, 0x40000, [0x80000, 0x37000], referenceEnvelope: false);

        CompositionIssue issue = AssertMessageRefusal(refusal, plan, 0x40000, "0x37000 / 0x80000");
        BuiltInReferenceLengthRefusal carried = Assert.IsType<BuiltInReferenceLengthRefusal>(refusal.ReferenceLength);
        Assert.Same(issue, carried.Issue);
        Assert.Equal([0x37000L, 0x80000L], carried.AllowedLengths);
    }

    /// <summary>A reference envelope also accepts longer references, so the exact lengths are not carried.</summary>
    [Fact]
    public void ReferenceEnvelopeKeepsTheMessageOnly()
    {
        LegacyCombinerPostbuildCommandPlan plan = Plan();

        BuiltInFirmwareSourceRefusal refusal = BuiltInCtrlRamRoute.CreateReferenceLengthRefusal(
            plan, 0x37001, [0x37000, 0x40000], referenceEnvelope: true);

        _ = AssertMessageRefusal(refusal, plan, 0x37001, "0x37000 / 0x40000");
        Assert.Null(refusal.ReferenceLength);
    }

    /// <summary>An empty set cannot form diagnostic evidence; the refusal keeps its message and does not throw.</summary>
    [Fact]
    public void EmptySetKeepsTheMessageOnly()
    {
        LegacyCombinerPostbuildCommandPlan plan = Plan();

        BuiltInFirmwareSourceRefusal refusal = BuiltInCtrlRamRoute.CreateReferenceLengthRefusal(
            plan, 0x40000, [], referenceEnvelope: false);

        _ = AssertMessageRefusal(refusal, plan, 0x40000, string.Empty);
        Assert.Null(refusal.ReferenceLength);
    }

    /// <summary>A set that names the refused length would contradict the refusal, so it is not carried.</summary>
    [Fact]
    public void SetContainingTheRefusedLengthKeepsTheMessageOnly()
    {
        LegacyCombinerPostbuildCommandPlan plan = Plan();

        BuiltInFirmwareSourceRefusal refusal = BuiltInCtrlRamRoute.CreateReferenceLengthRefusal(
            plan, 0x37000, [0x37000, 0x80000], referenceEnvelope: false);

        _ = AssertMessageRefusal(refusal, plan, 0x37000, "0x37000 / 0x80000");
        Assert.Null(refusal.ReferenceLength);
    }

    /// <summary>A capacity declared twice is refused as ambiguous, so the set would name a refused length.</summary>
    [Fact]
    public void DuplicateCapacityKeepsTheMessageOnly()
    {
        LegacyCombinerPostbuildCommandPlan plan = Plan();

        BuiltInFirmwareSourceRefusal refusal = BuiltInCtrlRamRoute.CreateReferenceLengthRefusal(
            plan, 0x40000, [0x37000, 0x80000, 0x80000], referenceEnvelope: false);

        _ = AssertMessageRefusal(refusal, plan, 0x40000, "0x37000 / 0x80000");
        Assert.Null(refusal.ReferenceLength);
    }

    /// <summary>
    /// The completeness flag follows template selection: a longer reference is accepted only through exactly
    /// one largest template that allows the envelope, never through an envelope on a smaller template.
    /// </summary>
    [Theory]
    [InlineData(new long[] { 0x37000, 0x40000 }, new[] { false, true }, true)]
    [InlineData(new long[] { 0x37000, 0x40000 }, new[] { true, false }, false)]
    [InlineData(new long[] { 0x37000, 0x40000 }, new[] { false, false }, false)]
    [InlineData(new long[] { 0x40000, 0x40000 }, new[] { false, true }, true)]
    [InlineData(new long[] { 0x40000, 0x40000 }, new[] { true, true }, false)]
    public void LongerReferenceFlagFollowsTemplateSelection(long[] capacities, bool[] envelopes, bool accepted)
    {
        ArgumentNullException.ThrowIfNull(capacities);
        ArgumentNullException.ThrowIfNull(envelopes);
        int[] templates = [.. Enumerable.Range(0, capacities.Length)];

        bool flag = BuiltInCtrlRamRoute.AcceptsLongerReference(templates, index => capacities[index],
            index => envelopes[index]);

        Assert.Equal(accepted, flag);
        Assert.Equal(accepted, BuiltInCtrlRamRoute.SelectReferenceTemplates(templates, 0x80000,
            index => capacities[index], index => envelopes[index]).Length == 1);
    }

    private static CompositionIssue AssertMessageRefusal(
        BuiltInFirmwareSourceRefusal refusal, LegacyCombinerPostbuildCommandPlan plan, long referenceLength,
        string acceptedLengths)
    {
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.SelectionRejected, refusal.Kind);
        Assert.Equal("CtrlRam.ReferenceLength", refusal.Fact);
        Assert.Null(refusal.IcError);
        Assert.Null(refusal.CaptureRefusal);
        Assert.Null(refusal.CatalogIssue);
        CompositionIssue issue = Assert.Single(refusal.CompilationIssues);
        Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthMismatch, issue.Code);
        Assert.Equal(CompositionSlotIds.ReplaceBase, issue.OperationId);
        Assert.Equal(
            $"Base firmware BIN length 0x{referenceLength:X} is unsupported for {plan.Profile.IcId} / {plan.Selector.Token} DP/CtrlRAM Replace; accepted exact reference lengths are {acceptedLengths}.",
            issue.Message);
        return issue;
    }

    private static LegacyCombinerPostbuildCommandPlan Plan()
    {
        LegacyCombinerPostbuildProfile profile = Assert.Single(BuiltInPostbuildProfileCatalog.GetProfiles("NT51927"),
            static profile => profile.ProcessorId == "nfc.nt51927.ctrlram-postbuild-v1");
        return profile.ResolvePlan(IcNumberSelection.FromToken("3"));
    }
}
