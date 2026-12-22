// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Tests.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks optional LDC naming through the production IC publication.</summary>
public sealed partial class Nt51951LdcVersionTests
{
    /// <summary>The declared off state removes the naming token while retaining the selected LDC version metadata.</summary>
    [Fact]
    public void DisabledLdcVersionNamingRetainsMetadataWithoutNameToken()
    {
        const string Declaration = "id: \"NfcLdcVersionNaming\"\n    owner: \"NVT\"\n    scopes: [\"naming\"]\n    ics: [\"NT51951\"]\n    default: true";
        IcBuiltInFirmwareSource source = IcTreeResourceFixture.Changed(Declaration,
            Declaration.Replace("default: true", "default: false", StringComparison.Ordinal), "catalog/customizations.yaml");
        byte[] tp = new byte[0x37000];
        NvtEndFlagTestData.WriteBackup(tp, 0x36FFC);
        tp[0x36000] = 0x12;
        tp[0x36001] = 0xED;
        tp[0x36017] = 1;
        byte[] ldc = new byte[0x5E000];
        ldc[0x4320A] = 0x56;
        FirmwareArtifactPayload[] captures =
        [
            new("dp-input", new byte[0x80000]), new("tp-input", tp), new("ldc-input", ldc),
        ];
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.StandardMerge, "selector-free", "nt51951-standard-merge-512k");
        CanonicalCompiledRoute route = new IcBuiltInFirmwareRouteCompilation(source).CompileMapBoundPublication(identity,
            0x80000, captures, [.. captures.Select(static capture => capture.ArtifactId)], null, null).Require();
        ResolvedMetadataPlan plan = route.MetadataPlan.Resolve(new ResolutionToken("synthetic-ldc-naming-off"));
        MetadataInspectionSnapshot snapshot = FirmwareMetadataInspector.Inspect(plan, captures);
        AcceptedOutputNamingInspection accepted = new(identity.RouteId, route.Composition.CompilationFingerprint, plan, snapshot);
        CompiledOutputNamingRequirement naming = route.Composition.V2Details.OutputNamingRequirement;

        OutputNameResolution result = CompiledOutputNameResolver.ResolveNormal("NT51951", naming,
            naming.FileNameTemplate, false, accepted, Summaries(captures), NamingDate);

        Assert.Equal("NT51951_FlashCode_D0000T1200_20261211.bin", result.FileName);
        Assert.DoesNotContain(result.Summary!.Tokens, static token => token.TokenId == "ldc-version");
        Assert.Equal((byte)0x56, LdcVersionMetadataProjector.Read(snapshot));
        Assert.Empty(result.Issues);
    }
}
