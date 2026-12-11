// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Tests;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

public sealed partial class Nt51951LdcVersionTests
{
    private static readonly DateTimeOffset NamingDate = new(2026, 12, 11, 0, 0, 0, TimeSpan.Zero);

    /// <summary>The normal renderer adds L only for a selected LDC and preserves the no-LDC name exactly.</summary>
    [Theory]
    [InlineData(false, 1, "")]
    [InlineData(true, 1, "L80")]
    [InlineData(true, 2, "L9F")]
    public void StandardNameIncludesOnlySelectedLdc(bool selected, byte count, string suffix)
    {
        byte[] dp = new byte[0x80000];
        dp[0x5017] = 0x89;
        byte[] tp = new byte[0x37000];
        NvtEndFlagTestData.WriteBackup(tp, 0x36FFC);
        tp[0x36000] = 0x81;
        tp[0x36001] = 0x7E;
        tp[0x36017] = count;
        byte[] ldc = new byte[0x5E000];
        ldc[0x4320A] = 0x80;
        ldc[0x4420A] = 0x9F;
        FirmwareArtifactPayload[] captures =
        [
            new("dp-input", dp), new("tp-input", tp),
            .. selected ? new[] { new FirmwareArtifactPayload("ldc-input", ldc) } : [],
        ];
        CanonicalCompiledRoute route = CompileRoute(0x80000, captures);
        ResolvedMetadataPlan plan = route.MetadataPlan.Resolve(new ResolutionToken("ldc-name"));
        MetadataInspectionSnapshot snapshot = FirmwareMetadataInspector.Inspect(plan, captures);
        AcceptedOutputNamingInspection accepted = new("ldc-name", route.Composition.CompilationFingerprint, plan, snapshot);
        CompiledOutputNamingRequirement naming = route.Composition.V2Details.OutputNamingRequirement;

        OutputNameResolution result = CompiledOutputNameResolver.ResolveNormal("NT51951", naming,
            naming.FileNameTemplate, false, accepted, Summaries(captures), NamingDate);

        Assert.Equal($"NT51951_FlashCode_D8900T8100{suffix}_20261211.bin", result.FileName);
        Assert.Empty(result.Issues);
        Assert.Equal(selected, result.Summary!.Tokens.Any(static token => token.TokenId == "ldc-version"));
    }

    /// <summary>The AB renderer places the shared LDC token after TP-B and leaves both TP tokens intact.</summary>
    [Theory]
    [InlineData(false, "")]
    [InlineData(true, "L80")]
    public void AbNameIncludesOnlySelectedLdc(bool selected, string suffix)
    {
        byte[] tp = new byte[0x37000];
        NvtEndFlagTestData.WriteBackup(tp, 0x36FFC);
        tp[0x36017] = 1;
        byte[] ldc = new byte[0x100000];
        ldc[0x4320A] = 0x80;
        FirmwareArtifactPayload[] captures =
        [
            new("dp-ab-input", new byte[4]), new("tp-a-input", tp), new("tp-b-input", tp),
            .. selected ? new[] { new FirmwareArtifactPayload("ldc-input", ldc) } : [],
        ];
        AddressSpace[] spaces = [.. captures.Select(static capture => new AddressSpace(capture.ArtifactId,
            capture.LengthBytes, AddressSpaceMutability.Immutable)), new("output-image", 16, AddressSpaceMutability.Mutable)];
        CompositionOperation[] operations = [.. captures.Select((capture, index) => CompositionOperation.CopyRange(
            capture.ArtifactId, index + 1, capture.ArtifactId, new ByteRange(0, 1), "output-image",
            new ByteRange(index, 1), OverlapPolicy.Reject, "Synthetic naming input."))];
        CompositionPlan execution = new(ImageInitialization.Blank("output-image", 16, 0xFF), spaces, operations);
        CompiledComposition composition = CompiledCompositionTestFactory.Create(execution,
            new TestCompiledCompositionIdentity("ab-ldc-name", "1.0.0", "NT51951", ExperienceIds.AbMerge,
                ExperienceIds.AbMerge, CompositionKind.Merge), CompiledOutputNamingRequirement.AbCodeV1Template,
            inputRolesByAddressSpace: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["dp-ab-input"] = "dp-ab",
                ["tp-a-input"] = "tp-a",
                ["tp-b-input"] = "tp-b",
                ["ldc-input"] = "ldc",
            }, outputRequiredTokenIds: ["date", "dp-a", "dp-b", "ic", "tp-a", "tp-b"],
            nonReferenceArtifactClass: CompiledInputArtifactClass.Auxiliary);
        ResolvedMetadataPlan plan = CreateAbPlan();
        MetadataInspectionSnapshot snapshot = FirmwareMetadataInspector.Inspect(plan, captures);
        AcceptedOutputNamingInspection? accepted = selected
            ? new("ab-ldc-name", composition.CompilationFingerprint, plan, snapshot) : null;
        OutputNamingAdmissionIdentity? admission = selected
            ? new("ab-ldc-name", composition.CompilationFingerprint, plan.ResolutionToken, snapshot.AuthoringRevision) : null;
        CompositionRunRequest request = new("ab-ldc-name", composition,
            [.. captures.Select(static capture => new InputArtifactBinding(capture.ArtifactId, capture.ArtifactId,
                capture.ArtifactId, "input.bin", CompiledInputArtifactClass.Auxiliary))],
            CompiledOutputNamingRequirement.AbCodeV1Template,
            outputNamingInspection: accepted, outputNamingAdmission: admission);

        OutputNameResolution result = CompiledOutputNameResolver.Resolve(request,
            captures.ToDictionary(static capture => capture.ArtifactId, static capture => capture.Bytes.ToArray(), StringComparer.Ordinal),
            Summaries(captures), NamingDate);

        Assert.Equal($"NT51951_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx{suffix}_20261211.bin", result.FileName);
        Assert.Equal(selected, result.Summary!.Tokens.Any(static token => token.TokenId == "ldc-version"));
    }

    private static InputArtifactSummary[] Summaries(FirmwareArtifactPayload[] captures)
    {
        return [.. captures.Select(static capture => new InputArtifactSummary(capture.ArtifactId, capture.ArtifactId,
            capture.LengthBytes, capture.Identity.Sha256))];
    }
}
