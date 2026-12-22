// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Pins bank-local refusal diagnostics at the AB compilation boundary.</summary>
public sealed class IcBuiltInFirmwareBankRefusalTests
{
    /// <summary>An empty CtrlRAM source preserves the joined messages and Reference issue.</summary>
    [Fact]
    public void EmptyCtrlRamSourcePreservesBankRefusalDiagnostics()
    {
        IcTreeResourceFixture resources = new();
        IcBuiltInFirmwareSource source = new(resources.Source());
        CapabilityRouteIdentity identity = new("NT51929", ExperienceIds.CtrlRamReplace,
            "1-ic", "nt51929-ab-merge-512k");
        IcPublishedRoute row = source.Publication.FindDynamicPublication(identity)!.Value.Route;
        byte[] referenceBytes = new byte[0x80000];
        FirmwareArtifactPayload reference = new("reference", referenceBytes);
        CompiledComposition layout = source.Compilation.CompileMapBoundPublication(
            new CapabilityRouteIdentity("NT51929", ExperienceIds.AbMerge, "selector-free", identity.MapVariant),
            reference.LengthBytes, [new FirmwareArtifactPayload("dp-ab-input", referenceBytes)],
            ["dp-ab-input"], identity.MapVariant, null, declarationOnly: true).Require().Composition;
        V2RuntimeReferenceReplaceCompileRequest request = new(
            [new V2ExplicitMappingInputBinding("reference", "reference-base", 0x40000),
                new V2ExplicitMappingInputBinding("nf", "ctrlram-source", 0)], []);

        BuiltInFirmwareSourceResult<CompiledComposition> result = source.Compilation.CompileCtrlRamBanks(
            identity, row, reference, 1, [new V2RuntimeReferenceBankReplaceRequest("a-bank", request)], layout);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(result).Refusal;
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, refusal.Kind);
        Assert.Equal("input.bank-reference.invalid", refusal.Fact);
        CompositionIssue issue = Assert.Single(result.GetIssues());
        Assert.Equal(("input.bank-reference.invalid",
            "Runtime reference-replace bindings must be unique declared reference or source instances with valid exact lengths.; " +
            "Runtime reference-replace compilation requires exactly one map-capacity reference binding and one or more typed per-binding sources.",
            "replace-base"), (issue.Code, issue.Message, issue.OperationId));
    }
}
