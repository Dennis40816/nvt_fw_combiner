// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Definition failures must not accuse the selected Base firmware.</summary>
public sealed partial class CtrlRamBlockingLocationTests
{
    /// <summary>A rejected map definition is reported as a source definition error.</summary>
    [Fact]
    public void RejectedDefinitionIsNotAReferenceLengthFailure()
    {
        LegacyCombinerPostbuildProfile profile = Assert.Single(BuiltInPostbuildProfileCatalog.GetProfiles("NT51927"),
            static profile => profile.ProcessorId == "nfc.nt51927.ctrlram-postbuild-v1");
        LegacyCombinerPostbuildCommandPlan plan = profile.ResolvePlan(IcNumberSelection.FromToken("3"));
        V2BuiltInFirmwareSource source = RejectedDefinitionSource();

        BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute> result = source.ReadCtrlRamRoute(plan, 0x80000);

        CompositionIssue issue = Assert.Single(result.GetIssues());
        Assert.Equal(CapabilityCatalogIssueCodes.SourceInvalid, issue.Code);
        Assert.Equal(ExperienceIds.CtrlRamReplace, issue.OperationId);
        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected,
            Assert.IsType<BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Refused>(result).Refusal.Kind);
    }

    /// <summary>A valid Base and replacement retain a definition issue without Base Hex evidence.</summary>
    [Fact]
    public void RejectedDefinitionHasNoBaseFinding()
    {
        BuiltInCtrlRamAuthoringAdapter.CtrlRamReplaceRunContext context = Context("NT51927", "3",
            Reference("nt51927-3chip-self-20260705"), "replace-ctrlram-vn", [0xA5], RejectedDefinitionSource());

        CompositionIssue issue = Assert.Single(context.ValidationIssues);
        Assert.Equal(CapabilityCatalogIssueCodes.SourceInvalid, issue.Code);
        Assert.Equal(ExperienceIds.CtrlRamReplace, issue.OperationId);
        Assert.NotNull(context.CommandPlan);
        Assert.Empty(context.Findings);
    }

    /// <summary>
    /// An unsupported exact Base length alone retains the Base slot and length evidence. NT51951 declares a
    /// reference envelope, so the exact template lengths are not the complete accepted set and are not attached.
    /// </summary>
    [Fact]
    public void UnmatchedBaseCapacityAlonePublishesBaseFinding()
    {
        byte[] reference = new byte[0x40000];
        Reference("nt51951-fw200-cascade2-auto-prj-599-20260731").CopyTo(reference, 0);
        BuiltInCtrlRamAuthoringAdapter.CtrlRamReplaceRunContext context = Context("NT51951", "cascade",
            reference, "replace-ctrlram-diff", new byte[0x1400]);

        CompositionIssue issue = Assert.Single(context.ValidationIssues);
        Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthMismatch, issue.Code);
        Assert.Equal(CompositionSlotIds.ReplaceBase, issue.OperationId);
        Assert.Contains("accepted exact reference lengths are 0x37000 / 0x80000", issue.Message,
            StringComparison.Ordinal);
        Assert.Equal(new InputDiagnosticEvidence(CompositionAddressSpaceIds.ReferenceBase,
            reference.LongLength, null, null, null), Assert.Single(context.Findings).DiagnosticEvidence);
    }

    /// <summary>
    /// The V2 source preserves its exact-length refusal independently of definition rejection. The NT51951
    /// reference envelope keeps the typed accepted-length set off the refusal; the message is unchanged.
    /// </summary>
    [Fact]
    public void V2UnmatchedBaseRetainsLengthRefusal()
    {
        LegacyCombinerPostbuildProfile profile = Assert.Single(BuiltInPostbuildProfileCatalog.GetProfiles("NT51951"));
        byte[] reference = Reference("nt51951-fw200-cascade2-auto-prj-599-20260731");
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(reference, out FirmwareConfigMetadata metadata));
        Assert.True(profile.TryResolvePlan(IcNumberSelection.FromToken("cascade"), metadata,
            out LegacyCombinerPostbuildCommandPlan? plan, out CompositionIssue? selectionIssue));
        Assert.Null(selectionIssue);
        V2BuiltInFirmwareSource source = new();

        BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute> result = source.ReadCtrlRamRoute(Assert.IsType<LegacyCombinerPostbuildCommandPlan>(plan), 0x40000);

        CompositionIssue issue = Assert.Single(result.GetIssues());
        Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthMismatch, issue.Code);
        Assert.Equal(CompositionSlotIds.ReplaceBase, issue.OperationId);
        Assert.Contains("accepted exact reference lengths are 0x37000 / 0x80000", issue.Message,
            StringComparison.Ordinal);
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Refused>(result)
            .Refusal;
        Assert.Same(issue, Assert.Single(refusal.CompilationIssues));
        Assert.Null(refusal.ReferenceLength);
    }

    private static V2BuiltInFirmwareSource RejectedDefinitionSource()
    {
        return new V2BuiltInFirmwareSource(plan =>
        {
            Assert.True(CtrlRamV2RouteRegistry.TryResolve(plan, out CtrlRamV2Route? route));
            return route with { ProfileId = "missing-test-definition" };
        });
    }
}
