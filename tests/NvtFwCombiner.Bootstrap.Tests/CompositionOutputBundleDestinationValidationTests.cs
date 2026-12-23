using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Preview and commit validate the same actually allocated bundle names.</summary>
public sealed class CompositionOutputBundleDestinationValidationTests
{
    /// <summary>An override cannot invent an additional delivery or be silently dropped when none is selected.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("unknown-delivery")]
    public void AdditionalOverrideRequiresSelectedDeclaredDelivery(string? kind)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionOutputBundleIntent baseline = CreateIntent(workspace.Root, "bundle", "output.bin", [], "a.bin");
        _ = Assert.Throws<ArgumentException>(() => new CompositionOutputBundleIntent(baseline.Admission,
            workspace.Root, "bundle", kind, additionalOutputFileNameOverride: "custom-a.bin"));
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    /// <summary>Adding the footer mark keeps the names the user chose.</summary>
    [Fact]
    public void FooterMarkKeepsChosenNames()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionOutputBundleIntent baseline = CreateIntent(workspace.Root, "bundle", "output.bin", [], "a.bin");
        var chosen = new CompositionOutputBundleIntent(baseline.Admission, workspace.Root, "bundle", "test-delivery",
            "custom.bin", "custom-a.bin");

        CompositionOutputBundleIntent marked = chosen.WithVendorFooter(new VendorFooterDefinition(0, "checksum32", "INX"));

        Assert.Equal("custom_INX.bin", marked.OutputFileName);
        Assert.Equal("custom-a_INX.bin", marked.AdditionalDelivery!.FileName);
    }

    /// <summary>Platform preflight validates the effective additional name, not merely its valid automatic suggestion.</summary>
    [Theory]
    [InlineData("CON.bin")]
    [InlineData("bad?.bin")]
    public void AdditionalOverrideRetainsCanonicalNameButUsesEffectiveNameForValidation(string invalid)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionOutputBundleIntent baseline = CreateIntent(workspace.Root, "bundle", "output.bin", [], "a.bin");
        var edited = new CompositionOutputBundleIntent(baseline.Admission, workspace.Root, "bundle", "test-delivery",
            additionalOutputFileNameOverride: invalid);
        Assert.Equal("a.bin", edited.AdditionalDelivery!.SuggestedFileName);
        Assert.Equal(invalid, edited.AdditionalDelivery.FileName);
        Assert.False(new FileSystemCompositionOutputBundleDestinationValidator().Validate(edited).IsValid);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    /// <summary>The resolved folder component includes its actual filesystem collision suffix.</summary>
    [Fact]
    public void PreviewRejectsOverlongActualFolderComponent()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string folder = new('f', 252);
        _ = Directory.CreateDirectory(Path.Combine(workspace.Root, folder));
        CompositionOutputBundleIntent intent = CreateIntent(workspace.Root, folder, "output.bin", []);

        CompositionOutputBundleDestinationValidation result = new FileSystemCompositionOutputBundleDestinationValidator()
            .Validate(intent);

        Assert.Contains(result.Issues, issue => issue.Code == CompositionOutputBundleValidationIssueCodes.PathTooLong &&
            issue.Message.Contains("255 UTF-16", StringComparison.Ordinal));
        _ = Assert.Throws<PathTooLongException>(() => CreateWriter(intent).EnsureCanCommit(intent.OutputFileName, null));
        _ = Assert.Single(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    /// <summary>Collision suffixes on either optional delivery or accepted source count toward the full path.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreviewRejectsActualChildCollisionPath(bool additional)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string folder = new('f', 50);
        string name = new string('a', 259 - workspace.Root.Length - folder.Length - 6) + ".bin";
        CompositionOutputBundleIntent intent = CreateIntent(workspace.Root, folder, name,
            additional ? [] : [name], additional ? name : null);
        Assert.Equal(259, Path.Combine(workspace.Root, folder, name).Length);

        CompositionOutputBundleDestinationValidation result = new FileSystemCompositionOutputBundleDestinationValidator()
            .Validate(intent);

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, issue => issue.Code == CompositionOutputBundleValidationIssueCodes.PathTooLong);
        _ = Assert.Throws<PathTooLongException>(() => CreateWriter(intent).EnsureCanCommit(name, null));
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    /// <summary>Additional delivery reserves suffix 2 before sources advance the final suffix from 9 to 10.</summary>
    [Theory]
    [InlineData(254, true)]
    [InlineData(255, false)]
    public void PreviewCountsTwoDigitSourceSuffixAfterAdditionalDelivery(int originalPathLength, bool valid)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string folder = new('f', 50);
        string name = new string('a', originalPathLength - workspace.Root.Length - folder.Length - 6) + ".bin";
        CompositionOutputBundleIntent intent = CreateIntent(workspace.Root, folder, name,
            [.. Enumerable.Repeat(name, 8)], name);

        CompositionOutputBundleDestinationValidation result = new FileSystemCompositionOutputBundleDestinationValidator()
            .Validate(intent);

        Assert.Equal(valid, result.IsValid);
        if (valid)
        {
            Assert.Null(CreateWriter(intent).EnsureCanCommit(name, null));
        }
        else
        {
            Assert.Contains(result.Issues, issue => issue.Code == CompositionOutputBundleValidationIssueCodes.PathTooLong);
            _ = Assert.Throws<PathTooLongException>(() => CreateWriter(intent).EnsureCanCommit(name, null));
        }
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    /// <summary>Preview admits exactly the boundary without reserving hypothetical suffixes.</summary>
    [Fact]
    public void PreviewAcceptsBoundaryWithoutCollision()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string folder = new('f', 50);
        string name = new string('a', 259 - workspace.Root.Length - folder.Length - 6) + ".bin";
        CompositionOutputBundleIntent intent = CreateIntent(workspace.Root, folder, name, []);

        CompositionOutputBundleDestinationValidation result = new FileSystemCompositionOutputBundleDestinationValidator()
            .Validate(intent);

        Assert.True(result.IsValid);
        Assert.Null(CreateWriter(intent).EnsureCanCommit(name, null));
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    /// <summary>Every allocated child is checked against every accepted identity, including output and delivery.</summary>
    [Theory]
    [InlineData("output.bin")]
    [InlineData("delivery.bin")]
    public void PreviewRejectsChildAliasingAcceptedSource(string protectedName)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionOutputBundleIntent intent = CreateIntent(workspace.Root, "bundle", "output.bin",
            ["source.bin"], "delivery.bin", Path.Combine(workspace.Root, "bundle", protectedName));

        CompositionOutputBundleDestinationValidation result = new FileSystemCompositionOutputBundleDestinationValidator()
            .Validate(intent);

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, issue => issue.Code == CompositionOutputBundleValidationIssueCodes.ProtectedAlias);
        _ = Assert.Throws<ArgumentException>(() => CreateWriter(intent).EnsureCanCommit(intent.OutputFileName, null));
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    /// <summary>Primary, additional, and source collisions preserve allocation order and complete accepted bytes.</summary>
    [Fact]
    public async Task PreviewAndCommitShareAdditionalThenSourceCollisionOrder()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionOutputBundleIntent intent = CreateIntent(workspace.Root, "bundle", "output.bin",
            ["OUTPUT.bin", "output (2).bin"], "output.bin");
        CompositionOutputBundleDestinationValidation result = new FileSystemCompositionOutputBundleDestinationValidator()
            .Validate(intent);
        Assert.True(result.IsValid);
        AtomicBundleCompositionOutputWriter writer = CreateWriter(intent);
        Assert.Null(writer.EnsureCanCommit(intent.OutputFileName, null));

        CompositionOutputCommitReceipt receipt = (await writer.CommitBundleAsync(intent.OutputFileName,
            new byte[] { 0xA9 }, [new CompositionOutputBundleCommitArtifact("additional-delivery", "test-delivery",
                "output.bin", new byte[] { 0xA8 })], TestContext.Current.CancellationToken)).Receipt!;

        Assert.Equal(result.ResolvedDirectoryPreview, receipt.Bundle!.ResolvedDirectory);
        Assert.Equal(["output.bin", "output (2).bin", "OUTPUT (3).bin", "output (2) (2).bin"],
            receipt.Bundle.Artifacts.Select(static artifact => artifact.DeliveredFileName));
        byte[][] expected = [[0xA9], [0xA8], [1], [2]];
        for (int index = 0; index < expected.Length; index++)
        {
            Assert.Equal(expected[index], await File.ReadAllBytesAsync(
                Path.Combine(receipt.Bundle.ResolvedDirectory, receipt.Bundle.Artifacts[index].DeliveredFileName),
                TestContext.Current.CancellationToken));
        }
    }

    /// <summary>The locked TPFW occupies its name before source copies, including during preview.</summary>
    [Fact]
    public async Task PreviewReservesIntermediateBeforeAllocatingSourcesAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionOutputBundleIntent intent = CreateIntent(workspace.Root, "bundle", "output.bin",
            ["TPFW.bin"], "output.bin", intermediate: "tpfw.bin");
        FileSystemCompositionOutputBundleDestinationValidator validator = new();
        CompositionOutputBundleDestinationValidation preview = validator.Validate(intent);
        Assert.True(preview.IsValid);
        CompositionOutputBundleIntent alias = CreateIntent(workspace.Root, "bundle", "output.bin",
            ["TPFW.bin"], "output.bin", Path.Combine(workspace.Root, "bundle", "TPFW (2).bin"), "tpfw.bin");
        Assert.Equal(CompositionOutputBundleValidationIssueCodes.ProtectedAlias, Assert.Single(validator.Validate(alias).Issues).Code);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));

        CompositionOutputCommitReceipt receipt = (await CreateWriter(intent).CommitBundleAsync("output.bin",
            new byte[] { 3 }, [new("additional-delivery", "test-delivery", "output.bin", new byte[] { 2 }),
                new("intermediate", "ab-dummy-dp", "tpfw.bin", new byte[] { 4 })], TestContext.Current.CancellationToken)).Receipt!;
        CompositionOutputBundleCommitReceipt bundle = Assert.IsType<CompositionOutputBundleCommitReceipt>(receipt.Bundle);
        Assert.Equal(preview.ResolvedDirectoryPreview, bundle.ResolvedDirectory);
        Assert.Equal(["output.bin", "output (2).bin", "tpfw.bin", "TPFW (2).bin"],
            bundle.Artifacts.Select(static artifact => artifact.DeliveredFileName));
        Assert.Equal([4], await File.ReadAllBytesAsync(Path.Combine(bundle.ResolvedDirectory, "tpfw.bin"), TestContext.Current.CancellationToken));
        Assert.Equal([1], await File.ReadAllBytesAsync(Path.Combine(bundle.ResolvedDirectory, "TPFW (2).bin"), TestContext.Current.CancellationToken));
    }

    /// <summary>Neither an edited primary nor an optional delivery can rename the required intermediate.</summary>
    [Theory]
    [InlineData("TPFW.bin", "a.bin")]
    [InlineData("output.bin", "TPFW.bin")]
    public void PreviewAndWriterRefuseLockedIntermediateCollision(string output, string additional)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionOutputBundleIntent intent = CreateIntent(workspace.Root, "bundle", output, [], additional, intermediate: "tpfw.bin");
        CompositionOutputBundleDestinationValidation preview = new FileSystemCompositionOutputBundleDestinationValidator().Validate(intent);
        Assert.Equal("ab-merge.intermediate.destination-refused", Assert.Single(preview.Issues).Code);
        CompositionRefusal refusal = Assert.IsType<CompositionRefusal>(Prepare(intent).Refusal);
        CompositionIssue issue = Assert.Single(refusal.Issues);
        Assert.Equal("ab-merge.intermediate.destination-refused", issue.Code);
        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    private static AtomicBundleCompositionOutputWriter CreateWriter(CompositionOutputBundleIntent intent)
    {
        return Assert.IsType<AtomicBundleCompositionOutputWriter>(Prepare(intent).OutputWriter);
    }

    private static CompositionExecutionDestination Prepare(CompositionOutputBundleIntent intent)
    {
        CompositionOutputBundleCommitArtifact? intermediate = intent.TpFirmwareFileName is { } name
            ? new("intermediate", "ab-dummy-dp", name, new byte[] { 4 }) : null;
        return new ProtectedCompositionDestinationProvider().Prepare(
            new CompositionExecutionDestinationRequest(true, intent.ParentDirectory, intent.OutputFileName, false,
                [], [], null, intent, intermediate));
    }

    private static CompositionOutputBundleIntent CreateIntent(string parent, string folder, string output,
        string[] sources, string? additional = null, string? acceptedIdentity = null, string? intermediate = null)
    {
        var host = new IsolatedBootstrapTestHost();
        Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(host.Canonical.Catalog.ResolveUniqueRoute(
            "NT51929", ExperienceIds.StandardMerge, "selector-free").Capability);
        var session = new ActiveSessionSnapshot(ExperienceIds.StandardMerge, capability.ResolutionToken,
            new AuthoringRevision(1), "test-route", capability.CapabilityFingerprint, true,
            "NT51929", "selector-free", "test-map", [], [], [], null, null, [],
            capability.CompiledComposition.CompilationFingerprint, capability);
        CompositionAdditionalDeliveryPlan[] additionalPlans = additional is null ? [] :
            [new CompositionAdditionalDeliveryPlan("test-profile", "test-delivery", new ByteRange(0, 1), additional)];
        var preparation = new CompositionOutputPreparation(new CompositionOutputNamePreview(output, null, []),
            additionalPlans)
        { TpFirmwareFileName = intermediate };
        var admission = new CompositionOutputBundleAdmission(session, preparation,
            [.. sources.Select((name, index) => new CompositionExecutionBundleSource($"source-{index}", $"slot-{index}",
                acceptedIdentity ?? Path.Combine(parent, $"accepted-{index}.bin"), FileStamp.FromBytes([(byte)(index + 1)]), name,
                [(byte)(index + 1)]))]);
        return new CompositionOutputBundleIntent(admission, parent, folder,
            additional is null ? null : "test-delivery");
    }
}
