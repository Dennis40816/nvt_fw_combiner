using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class AcceptedSessionFileIdentityTests
{
    /// <summary>One accepted immutable container path may supply CtrlRAM Base and one replacement binding.</summary>
    [Fact]
    public async Task CtrlRamReplaceAcceptedSessionSharesOnePathAcrossLogicalSlots()
    {
        ReloadCatalog();
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            "nt51926-fw200-single-auto-prj-597-20260718");
        JsonElement[] artifacts = [.. fixtureCase.GetProperty("artifacts").EnumerateArray()];
        string sharedPath = CanonicalGoldenTestData.ArtifactPath(artifacts.Single(artifact =>
            artifact.GetProperty("artifactId").GetString() == "expected-output"));
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = sharedPath,
            ["replace-ctrlram-normal"] = sharedPath,
        };
        (ActiveSessionSnapshot? snapshot, _) = CtrlRamReplaceTestSupport.Prepare(
            _host.Canonical,
            "NT51926",
            "single",
            paths,
            firmwareVersionEdit: null);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(snapshot);

        CompositionRunResult result = await CtrlRamReplaceTestSupport.ExecuteAcceptedWithProcessorAsync(
            _host.Canonical,
            accepted,
            paths,
            build: false,
            outputPath: null,
            new PassThroughProcessor(),
            TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal(2, result.Report.Inputs.Count);
        Assert.Equal(2, result.Report.Inputs.Select(static input => input.AddressSpaceId)
            .Distinct(StringComparer.Ordinal).Count());
        _ = Assert.Single(result.Report.Inputs.Select(static input => input.Sha256)
            .Distinct(StringComparer.Ordinal));
        Assert.All(result.Report.Inputs, static input =>
            Assert.Equal(input.AddressSpaceId, input.ArtifactId));
        InputArtifactSummary replacement = result.Report.Inputs.Single(input =>
            input.AddressSpaceId != CompositionAddressSpaceIds.ReferenceBase);
        Assert.Null(replacement.ExecutionSnapshot);
        Assert.Contains(result.Report.Operations, operation =>
            operation.SourceSpaceId == replacement.AddressSpaceId);
        AssertOperationProjection(accepted, result);
    }

    /// <summary>CtrlRAM Build refuses changed or missing selections before creating any bundle artifacts.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CtrlRamReplaceAcceptedSessionRefusesBundleAfterSourceMutation(
        bool deleteSource)
    {
        ReloadCatalog();
        using TempWorkspace workspace = TempWorkspace.Create("nfc-ctrlram-accepted-content");
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            "nt51926-fw200-single-auto-prj-597-20260718");
        JsonElement[] artifacts = [.. fixtureCase.GetProperty("artifacts").EnumerateArray()];
        string basePath = workspace.Write(
            "accepted-base.bin",
            File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(artifacts.Single(artifact =>
                artifact.GetProperty("artifactId").GetString() == "expected-output"))));
        string replacementPath = workspace.Write(
            "accepted-normal-ctrlram.bin",
            File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(artifacts.Single(artifact =>
                artifact.GetProperty("artifactId").GetString() == "normal-ctrlram-input"))));
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = basePath,
            ["replace-ctrlram-normal"] = replacementPath,
        };
        (ActiveSessionSnapshot? snapshot, IReadOnlyList<CompositionIssue> issues) =
            CtrlRamReplaceTestSupport.Prepare(
                _host.Canonical,
                "NT51926",
                "single",
                paths,
                firmwareVersionEdit: null);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(snapshot);
        Assert.Empty(issues);
        CompositionRunResult baseline = await CtrlRamReplaceTestSupport
            .ExecuteAcceptedWithProcessorAsync(
                _host.Canonical,
                accepted,
                paths,
                build: false,
                outputPath: null,
                new PassThroughProcessor(),
                TestContext.Current.CancellationToken);
        CompositionOutputBundleProposal proposal = _host.Services.CompositionOutputNaming
            .ResolveAcceptedBundleProposal(accepted);
        Assert.Equal(2, proposal.Sources.Count);
        Assert.Contains(proposal.Sources, static source =>
            source.SlotId == CompositionAddressSpaceIds.ReferenceBase);
        Assert.Contains(proposal.Sources, static source =>
            source.SlotId == "replace-ctrlram-normal");

        if (deleteSource)
        {
            File.Delete(replacementPath);
        }
        else
        {
            MutateFirstByte(replacementPath);
        }

        string bundleName = deleteSource ? "ctrlram_deleted_source" : "ctrlram_changed_source";
        CompositionPreRunRefusalException refusal = await Assert.ThrowsAsync<CompositionPreRunRefusalException>(() =>
            CtrlRamReplaceTestSupport.ExecuteAcceptedWithProcessorAsync(
                _host.Canonical,
                accepted,
                paths,
                build: true,
                outputPath: null,
                new PassThroughProcessor(),
                TestContext.Current.CancellationToken,
                proposal.CreateIntent(workspace.Root, bundleName)).AsTask());

        Assert.True(baseline.Succeeded, CompositionRunReportJson.Serialize(baseline));
        CompositionIssue issue = Assert.Single(refusal.Issues);
        Assert.Equal(deleteSource ? "input.artifact.read-failed" : "input.artifact.content-snapshot-mismatch", issue.Code);
        Assert.Equal("replace-ctrlram-normal", issue.OperationId);
        Assert.Empty(Directory.GetDirectories(workspace.Root));
        string[] remainingInputs = deleteSource
            ? ["accepted-base.bin"]
            : ["accepted-base.bin", "accepted-normal-ctrlram.bin"];
        Assert.Equal(
            remainingInputs,
            Directory.GetFiles(workspace.Root).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }
}
