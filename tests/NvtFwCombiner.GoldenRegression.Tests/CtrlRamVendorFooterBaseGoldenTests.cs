// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.GoldenRegression.Tests;

/// <summary>Compares a footer-bearing CtrlRAM Replace Base against committed Golden bytes.</summary>
[Collection(nameof(GoldenHostCatalogReloadSerialGroup))]
public sealed class CtrlRamVendorFooterBaseGoldenTests
{
    /// <summary>Replacing a declared INX Base preserves the Golden payload and recomputes its footer.</summary>
    [Fact]
    public async Task InxFooterBaseProducesCompleteGoldenOutputWithRecomputedFooter()
    {
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(ExperienceIds.CtrlRamReplace,
            "nt51923-fw141-single-auto-prj-662-20260717");
        string ArtifactPath(string artifactId)
        {
            return CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(goldenCase, artifactId));
        }

        byte[] expectedPayload = File.ReadAllBytes(ArtifactPath("expected-output"));
        using TempWorkspace workspace = TempWorkspace.Create();
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = workspace.Write("base.bin",
                AppendInxFooter(expectedPayload, new DateTime(2026, 12, 16, 12, 34, 56))),
            ["replace-ctrlram-normal"] = ArtifactPath("postbuild-normal-ctrlram"),
            ["replace-ctrlram-mp"] = ArtifactPath("postbuild-mp-ctrlram"),
            ["replace-ctrlram-nf"] = ArtifactPath("postbuild-nf-ctrlram"),
            ["replace-ctrlram-vn"] = ArtifactPath("postbuild-vn-ctrlram"),
        };
        CompositionHostServices host = CompositionHostServices.Create(
            new ExternalProcessorEnvironmentLoader(RepositoryPaths.FromRepositoryRoot("external-tools")),
            workspace.PathFor("state"));
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Assert.True(host.Catalog.Reload(cancellationToken).Succeeded);
        Assert.True((await host.ExternalEnvironmentLoader.LoadToCompletionAsync(null, cancellationToken)).Succeeded);
        CtrlRamAuthoringSessionPreparation prepared = host.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51923", "single", paths,
            paths.ToDictionary(static pair => pair.Key, static pair => File.ReadAllBytes(pair.Value), StringComparer.Ordinal));
        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues.Select(static issue => issue.Message)));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(accepted.ExactCapability);
        ExternalProcessorEnvironmentLease runtime = host.ExternalEnvironment.AcquireCurrent();
        CapabilityActionReadinessSnapshot readiness = await CapabilityActionReadinessResolver.RefreshAndResolveAsync(
            CapabilityAdmissionSnapshot.FromResolvedCapability(capability, accepted.AuthoringRevision),
            accepted.InputSlotStatuses.Select(static status => new CapabilityChildReadiness(status.SlotId, ResolvedChildReadiness.Ready)),
            RuntimeDependencyReadinessRequest.FromResolvedCapability(capability, accepted.AuthoringRevision),
            runtime.ReadinessProvider, runtime.Generation, host.ExternalEnvironment.IsCurrent, cancellationToken);

        CompositionRunResult result = await host.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted, new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("output.bin"))), actionReadiness: readiness),
            new CompositionRunProgressFeed(), cancellationToken);

        Assert.True(result.Succeeded, string.Join(" | ", result.Report.Issues.Select(static issue => $"{issue.Code}: {issue.Message}")));
        // Only the captured run time comes from the report, never the generated payload or footer.
        DateTime localRunTime = result.Report.StartedAtUtc.LocalDateTime;
        byte[] actual = File.ReadAllBytes(Assert.IsType<string>(result.CommittedOutputId));
        byte[] payload = actual[..^16];
        // The hash is the output of this case without a footer, already locked by
        // Nt51923CtrlRamFw141EvidenceTests. It differs from the owner output in 16 approved CRC bytes.
        Assert.Equal("4759a8e87ad7ff8a8e41ae91af6f0d05a847659ffbf06f3864d1ca093453da38",
            Convert.ToHexStringLower(SHA256.HashData(payload)));
        Assert.Equal(16, CanonicalGoldenTestData.AssertAllowedByteDifferences(
            goldenCase, expectedPayload, payload).DifferenceCount);
        GoldenAssert.AssertEqualsGolden(AppendInxFooter(payload, localRunTime), actual);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(actual)), result.OutputSha256);
    }

    private static byte[] AppendInxFooter(byte[] payload, DateTime localTime)
    {
        // profiles/ic-files/catalog/vendor-options.yaml declares this NT51923 full-flash route.
        // tools/integrity-methods.yaml declares 0x04: SHA-256 digest-first4, covering the whole
        // payload; its 16-byte layout is BCD date/time, method, value4, zero4.
        return [.. payload,
            Bcd(localTime.Year / 100), Bcd(localTime.Year % 100), Bcd(localTime.Month), Bcd(localTime.Day),
            Bcd(localTime.Hour), Bcd(localTime.Minute), Bcd(localTime.Second), 4,
            .. SHA256.HashData(payload).AsSpan(0, 4), 0, 0, 0, 0];
    }

    private static byte Bcd(int value)
    {
        return (byte)(((value / 10) << 4) | (value % 10));
    }
}
