using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Bundles;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Runtime-routing evidence for hash-anchored built-in V2 Standard Merge bundles.</summary>
public sealed class BuiltInV2StandardMergeRoutingTests
{
    /// <summary>
    /// Every released Standard Merge route can read the TP source view from a complete
    /// canonical FlashCode without changing the independently approved final bytes.
    /// </summary>
    [Theory]
    [InlineData("NT51917", "51927", "nt51927-gen-flash")]
    [InlineData("NT51919", "51929", "nt51929-gen-flash")]
    [InlineData("NT51923", "51923", "nt51923-gen-flash")]
    [InlineData("NT51926", "51926", "nt51926-gen-flash")]
    [InlineData("NT51927", "51927", "nt51927-gen-flash")]
    [InlineData("NT51928", "51928", "nt51928-gen-flash")]
    [InlineData("NT51929", "51929", "nt51929-gen-flash")]
    [InlineData("NT51932", "51929", "nt51929-gen-flash")]
    [InlineData("NT51950", "51950", "51950-dp-256k")]
    [InlineData("NT51951", "51951", "51951-dp-512k")]
    public async Task ReleasedStandardMergeAcceptsCanonicalFlashCodeInTpSlot(
        string icId,
        string canonicalReferenceIc, string caseId)
    {
        JsonElement goldenCase =
            V2StandardMergeGoldenTestSupport.ReadGoldenCase(canonicalReferenceIc, caseId);
        Dictionary<string, byte[]> inputs =
            V2StandardMergeGoldenTestSupport.ReadInputs(goldenCase.GetProperty("inputs"));
        byte[] expectedOutput =
            V2StandardMergeGoldenTestSupport.ReadManifestFile(goldenCase.GetProperty("expectedOutput"));
        inputs[CompositionAddressSpaceIds.TpInput] = expectedOutput;
        bool compiled = BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(
            icId,
            icId is "NT51950" or "NT51951"
                ? inputs[CompositionAddressSpaceIds.DpInput].LongLength
                : null,
            inputs.Keys,
            out CompiledComposition? composition, out _,
            out IReadOnlyList<CompositionIssue> issues);

        Assert.True(compiled, string.Join(Environment.NewLine, issues.Select(static issue => issue.Message)));
        Assert.Empty(issues);
        CompiledComposition artifact = Assert.IsType<CompiledComposition>(composition);
        CompositionRunResult result = await V2StandardMergeGoldenTestSupport.PreviewAsync(
            artifact,
            inputs);

        V2StandardMergeGoldenTestSupport.AssertSuccessfulGoldenOutput(
            result,
            artifact,
            expectedOutput);
    }

    /// <summary>The complete built-in publication remains loadable after Standard Merge naming changes.</summary>
    [Fact]
    public async Task BuiltInCatalogLoadsAfterStandardMergeNamingUpgrade()
    {
        BuiltInFirmwareCatalogBindings bindings = CompositionHostServices.CreateBuiltInFirmwareSource().CreateCatalogBindings().Require();
        CanonicalCapabilityPolicySnapshot policy = bindings.LoadPolicy();
        Func<CapabilityRouteIdentity, CanonicalDynamicRoute> resolveDynamic = bindings.CreateDynamicRouteResolver();
        string[] drift =
        [
            .. policy.Routes.Select(route =>
            {
                string current = bindings.IsDynamicRoute(route.Identity)
                    ? resolveDynamic(route.Identity).CapabilityFingerprint
                    : bindings.ResolveCompiledRoute(route.Identity).CapabilityFingerprint;
                return (route, current);
            })
            .Where(static item => !StringComparer.Ordinal.Equals(
                item.route.CapabilityFingerprint,
                item.current))
            .Select(static item =>
                $"{item.route.Identity.RouteId}|{item.route.CapabilityFingerprint}|{item.current}"),
        ];
        Assert.True(drift.Length == 0, string.Join(Environment.NewLine, drift));

        var host = new IsolatedBootstrapTestHost();
        CapabilityCatalogReloadResult? result = null;
        await foreach (CanonicalCapabilityCatalogLoadUpdate update in
            host.Services.CanonicalCatalogLoader.LoadAsync(
                TestContext.Current.CancellationToken))
        {
            result = update.Result ?? result;
        }

        CapabilityCatalogReloadResult terminal = Assert.IsType<CapabilityCatalogReloadResult>(result);
        Assert.True(
            terminal.Succeeded,
            string.Join(Environment.NewLine, terminal.Issues.Select(static issue =>
                $"{issue.Code}: {issue.Message} [{issue.Subject}]")));
    }

    /// <summary>Verifies every registered IC selects one deployed V2 artifact without legacy fallback.</summary>
    [Theory]
    [InlineData("NT51917", "nt51917-standard-merge-gen-flash-alias", "nt51927-standard-merge", "e82c360843bc6d6d8cc154e22d680c2145fb086999043e884836ad8bf9b9c656", "dp-input,tp-input", "DpFirmware,TpFirmware")]
    [InlineData("NT51919", "nt51919-standard-merge-gen-flash-alias", "nt51929-standard-merge", "10428e02b26e3b11492abc36e4cd56fa84576eff5f2f02e9738f3c2638cd4eb5", "dp-input,tp-input", "DpFirmware,TpFirmware")]
    [InlineData("NT51923", "nt51923-standard-merge-gen-flash", "nt51923-standard-merge", "4d1b570c9488c2df2e7124bbb48dde7da39669aa2ea68ad3d9e8349039a2d703", "dp-input,tp-input", "DpFirmware,TpFirmware")]
    [InlineData("NT51926", "nt51926-standard-merge-gen-flash", "nt51923-standard-merge", "4d1b570c9488c2df2e7124bbb48dde7da39669aa2ea68ad3d9e8349039a2d703", "dp-input,tp-input", "DpFirmware,TpFirmware")]
    [InlineData("NT51927", "nt51927-standard-merge-gen-flash", "nt51927-standard-merge", "e82c360843bc6d6d8cc154e22d680c2145fb086999043e884836ad8bf9b9c656", "dp-input,tp-input", "DpFirmware,TpFirmware")]
    [InlineData("NT51928", "nt51928-standard-merge-gen-flash", "nt51928-standard-merge", "e7f4fa034e59cefa80f438e8633862cd7975687d9ae4b07fd48555c6150dc386", "dp-input,tp-input", "DpFirmware,TpFirmware")]
    [InlineData("NT51929", "nt51929-standard-merge-gen-flash", "nt51929-standard-merge", "10428e02b26e3b11492abc36e4cd56fa84576eff5f2f02e9738f3c2638cd4eb5", "dp-input,tp-input", "DpFirmware,TpFirmware")]
    [InlineData("NT51932", "nt51932-standard-merge-gen-flash", "nt51929-standard-merge", "10428e02b26e3b11492abc36e4cd56fa84576eff5f2f02e9738f3c2638cd4eb5", "dp-input,tp-input", "DpFirmware,TpFirmware")]
    public void RegisteredStandardMergeUsesDeployedTrustedV2Artifact(
        string icId,
        string profileId,
        string bundleDirectory,
        string bundleContentHash,
        string expectedInputAddressSpaceIds,
        string expectedArtifactClasses)
    {
        ArgumentNullException.ThrowIfNull(expectedInputAddressSpaceIds);
        ArgumentNullException.ThrowIfNull(expectedArtifactClasses);
        string deployedManifestPath = Path.Combine(
            AppContext.BaseDirectory,
            "profiles",
            "built-in",
            bundleDirectory,
            "profile-bundle.json");
        Assert.True(File.Exists(deployedManifestPath), $"Deployed bundle manifest is missing: {deployedManifestPath}");
        bool compiled = BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(
            icId,
            dpInputLength: null, selectedInputSlotIds: null,
            out CompiledComposition? composition, out _,
            out IReadOnlyList<CompositionIssue> issues);

        Assert.True(compiled, string.Join(Environment.NewLine, issues.Select(static issue => issue.Message)));
        Assert.Empty(issues);
        CompiledComposition artifact = Assert.IsType<CompiledComposition>(composition);
        Assert.Equal(CompiledCompositionEligibility.V2RuntimeExecutable, artifact.Eligibility);
        V2CompiledCompositionDetails details = Assert.IsType<V2CompiledCompositionDetails>(artifact.V2Details);
        AssertTrustedStandardSource(icId, bundleContentHash, artifact, null);
        Assert.Equal(profileId, artifact.V2Details.ProfileId);
        Assert.Equal(icId, artifact.V2Details.Provenance.Context.MemberId);
        Assert.Equal(
            CompiledOutputNameRendererKind.NormalFlashCodeV1,
            details.OutputNamingRequirement.RendererKind);
        Assert.Equal(
            CompiledOutputNamingRequirement.NormalFlashCodeV1Template,
            details.OutputNamingRequirement.FileNameTemplate);
        Assert.Equal(
            expectedInputAddressSpaceIds.Split(','),
            artifact.Plan.RequiredInputAddressSpaceIds.Order(StringComparer.Ordinal));
        Assert.Equal(
            expectedArtifactClasses.Split(','),
            details.InputContract.Slots
                .OrderBy(static slot => slot.SlotId, StringComparer.Ordinal)
                .Select(static slot => slot.ArtifactClass.ToString()));
    }

    /// <summary>NT51928 selects its LDC-capable map only when the optional LDC slot is selected.</summary>
    [Fact]
    public void Nt51928StandardMergeLdcSelectionResolvesThe512KVariant()
    {
        bool compiled = BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(
            "NT51928",
            dpInputLength: null,
            [
                CompositionAddressSpaceIds.DpInput,
                CompositionAddressSpaceIds.TpInput,
                CompositionAddressSpaceIds.LdcInput,
            ],
            out CompiledComposition? composition, out _,
            out IReadOnlyList<CompositionIssue> issues);

        Assert.True(compiled, string.Join(Environment.NewLine, issues.Select(static issue => issue.Message)));
        Assert.Empty(issues);
        CompiledComposition artifact = Assert.IsType<CompiledComposition>(composition);
        Assert.Equal(0x80000, artifact.Plan.OutputInitialization.Capacity);
        Assert.Equal(
            [CompositionAddressSpaceIds.DpInput, CompositionAddressSpaceIds.LdcInput, CompositionAddressSpaceIds.TpInput],
            artifact.Plan.RequiredInputAddressSpaceIds.Order(StringComparer.Ordinal));
        CompiledInputSelectionGroup group = Assert.Single(artifact.V2Details.InputContract.SelectionGroups);
        Assert.Equal("ldc-selection", group.GroupId);
        Assert.Equal([CompositionAddressSpaceIds.LdcInput], group.ApplicableMemberSlotIds);
        Assert.Equal([CompositionAddressSpaceIds.LdcInput], group.SelectedSlotIds);
        Assert.Empty(group.NotApplicableReasons);
    }

    /// <summary>Exact byte oracles cover the no-LDC 256-KiB and selected-LDC 512-KiB Standard Merge variants.</summary>
    [Theory]
    [InlineData("NT51928", false, 0x40000)]
    [InlineData("NT51928", true, 0x80000)]
    [InlineData(" 51928 ", false, 0x40000)]
    public async Task Nt51928StandardMergeBuildsTheSelectedCapacityWithoutImplicitLdcAsync(
        string icId,
        bool selectLdc,
        int expectedCapacity)
    {
        using var workspace = TempWorkspace.Create($"nfc-nt51928-standard-{expectedCapacity:X}");
        byte[] tp = CreatePattern(0x40000, 0x31);
        StampValidSingleIcFirmwareConfig(tp);
        byte[] dp = CreatePattern(expectedCapacity, 0x72);
        byte[] ldc = CreatePattern(0x80000, 0xB5);
        string outputPath = workspace.PathFor("output.bin");
        var slotPaths = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.TpInput] = workspace.Write("tp.bin", tp),
            [CompositionAddressSpaceIds.DpInput] = workspace.Write("dp.bin", dp),
        };
        if (selectLdc)
        {
            slotPaths[CompositionAddressSpaceIds.LdcInput] = workspace.Write("ldc.bin", ldc);
        }

        CompositionRunResult result = await StandardMergeTestSupport.RunAsync(BootstrapTestHost.Services,
            icId,
            slotPaths,
            build: true,
            TestContext.Current.CancellationToken,
            outputPath);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        byte[] expected = new byte[expectedCapacity];
        tp.AsSpan(0, 0x35000).CopyTo(expected.AsSpan(0, 0x35000));
        dp.AsSpan(0x3C000, 0x4000).CopyTo(expected.AsSpan(0x3C000, 0x4000));
        if (selectLdc)
        {
            ldc.AsSpan(0x40000, 0x22000).CopyTo(expected.AsSpan(0x40000, 0x22000));
        }

        Assert.Equal(expected, File.ReadAllBytes(outputPath));
    }

    /// <summary>Verifies DP Perspective routing selects the trusted map that exactly matches the supplied DP container length.</summary>
    [Theory]
    [InlineData("NT51950", "nt51950-standard-merge-dp-perspective", 0x40000)]
    [InlineData("NT51951", "nt51951-standard-merge-dp-perspective", 0x80000)]
    public void DpPerspectiveStandardMergeUsesCapacitySelectedTrustedV2Artifact(
        string icId,
        string profileId,
        long dpInputLength)
    {
        bool compiled = BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(
            icId,
            dpInputLength, selectedInputSlotIds: null,
            out CompiledComposition? composition, out _,
            out IReadOnlyList<CompositionIssue> issues);

        Assert.True(compiled, string.Join(Environment.NewLine, issues.Select(static issue => issue.Message)));
        Assert.Empty(issues);
        CompiledComposition artifact = Assert.IsType<CompiledComposition>(composition);
        Assert.Equal(CompiledCompositionEligibility.V2RuntimeExecutable, artifact.Eligibility);
        V2CompiledCompositionDetails details = Assert.IsType<V2CompiledCompositionDetails>(artifact.V2Details);
        AssertTrustedStandardSource(icId,
            "a7e32c2cf73f78d3a5e02fe20a50001582a40508db8febb70f313bfd9dba603a", artifact, dpInputLength);
        Assert.Equal(profileId, artifact.V2Details.ProfileId);
        Assert.Equal(icId, artifact.V2Details.Provenance.Context.MemberId);
        Assert.Equal(dpInputLength, artifact.Plan.OutputInitialization.Capacity);
        Assert.Equal(
            CompiledOutputNameRendererKind.NormalFlashCodeV1,
            details.OutputNamingRequirement.RendererKind);
        Assert.Equal(
            CompiledOutputNamingRequirement.NormalFlashCodeV1Template,
            details.OutputNamingRequirement.FileNameTemplate);
    }

    /// <summary>Verifies every production-materialized bundle is sourced from its manifest-pinned entries.</summary>
    [Fact]
    public void EveryProductionDeploymentMaterializesManifestPinnedEntries()
    {
        string repositoryRoot = RepositoryPaths.FindRepositoryRoot();
        string builtInRoot = Path.Combine(repositoryRoot, "profiles", "built-in");
        var testOutput = new DirectoryInfo(AppContext.BaseDirectory);
        string materializedBuiltInRoot = Path.Combine(
            repositoryRoot,
            "src",
            "NvtFwCombiner.Bootstrap",
            "obj",
            testOutput.Parent!.Name,
            testOutput.Name,
            "mp");
        string deployedBuiltInRoot = Path.Combine(AppContext.BaseDirectory, "profiles", "built-in");
        string[] bundleDirectories =
        [
            .. ProfileBundlePackageTrustIndexLoader.Load(
                    RepositoryPaths.FromRepositoryRoot(
                        "profiles",
                        "built-in",
                        "package-trust-index.json"))
                .Bundles
                .Select(static bundle => bundle.BundleDirectory)
                .Order(StringComparer.Ordinal),
        ];
        string[] expectedBundles =
        [
            "nt51917-ctrlram-replace-alias-candidate", "nt51917-nt51927-customized-merge-logical-candidate",
            "nt51917-nt51927-shared-facts", "nt51919-nt51929-nt51932-ab-merge",
            "nt51919-nt51929-nt51932-customized-merge-logical-candidate", "nt51919-nt51929-nt51932-shared-facts",
            "nt51923-ctrlram-replace-candidate", "nt51923-nt51926-customized-merge-logical-candidate",
            "nt51923-nt51926-shared-facts", "nt51923-standard-merge",
            "nt51925-ctrlram-replace-candidate", "nt51925-standard-merge-candidate",
            "nt51926-ctrlram-replace-candidate",
            "nt51927-ctrlram-replace-candidate", "nt51927-standard-merge", "nt51928-ctrlram-replace-candidate",
            "nt51928-customized-merge-logical-candidate", "nt51928-standard-merge", "nt51929-ctrlram-replace-candidate",
            "nt51929-standard-merge", "nt51932-ctrlram-replace-candidate", "nt51950-ab-merge",
            "nt51950-ctrlram-replace-candidate", "nt51950-nt51951-customized-merge-logical-candidate",
            "nt51950-nt51951-standard-merge", "nt51951-ctrlram-replace-candidate",
        ];
        Assert.Equal(expectedBundles, bundleDirectories);
        foreach (string root in new[] { builtInRoot, materializedBuiltInRoot, deployedBuiltInRoot })
        {
            Assert.Equal(expectedBundles, Directory.EnumerateDirectories(root)
                .Where(static directory => File.Exists(Path.Combine(directory, "profile-bundle.json")))
                .Select(static directory => Path.GetFileName(directory)).Order(StringComparer.Ordinal));
        }
        foreach (string retired in new[]
        {
            "nt51923-dp-replace", "nt51927-dp-replace", "nt51928-dp-replace",
            "nt51929-dp-replace", "nt51950-nt51951-dp-replace",
        })
        {
            Assert.False(Directory.Exists(Path.Combine(materializedBuiltInRoot, retired)));
            string deployedRetiredRoot = Path.Combine(deployedBuiltInRoot, retired);
            if (Directory.Exists(deployedRetiredRoot))
            {
                Assert.Empty(Directory.EnumerateFiles(deployedRetiredRoot, "*", SearchOption.AllDirectories));
            }
        }

        List<string> deployedFiles = ["package-trust-index.json", "prebuilt-profile-catalog.pack", "ctrlram-postbuild-v2/catalog.json", "ctrlram-postbuild-v2/flash-map.json"];
        Assert.Equal(File.ReadAllBytes(Path.Combine(materializedBuiltInRoot, "prebuilt-profile-catalog.pack")),
            File.ReadAllBytes(Path.Combine(deployedBuiltInRoot, "prebuilt-profile-catalog.pack")));
        foreach (string bundleDirectory in bundleDirectories)
        {
            string sourceBundleRoot = Path.Combine(builtInRoot, bundleDirectory);
            Assert.True(Directory.Exists(sourceBundleRoot), $"Production bundle has no repository source: {bundleDirectory}");
            string materializedRoot = Path.Combine(materializedBuiltInRoot, bundleDirectory);
            string deployedRoot = Path.Combine(deployedBuiltInRoot, bundleDirectory);
            string sourceManifestPath = Path.Combine(sourceBundleRoot, "profile-bundle.json");
            string materializedManifestPath = Path.Combine(materializedRoot, "profile-bundle.json");
            string deployedManifestPath = Path.Combine(deployedRoot, "profile-bundle.json");
            Assert.Equal(File.ReadAllBytes(sourceManifestPath), File.ReadAllBytes(materializedManifestPath));
            Assert.Equal(File.ReadAllBytes(sourceManifestPath), File.ReadAllBytes(deployedManifestPath));

            using var manifest = JsonDocument.Parse(File.ReadAllText(sourceManifestPath));
            Assert.False(
                Directory.Exists(Path.Combine(sourceBundleRoot, "schemas")),
                $"Source bundle must not be used as a runtime root: {sourceBundleRoot}");
            JsonElement[] entries = [.. manifest.RootElement.GetProperty("entries").EnumerateArray()];
            string[] expectedFiles = ["profile-bundle.json", .. entries.Select(static entry => entry.GetProperty("path").GetString()!)];
            deployedFiles.AddRange(expectedFiles.Select(file => $"{bundleDirectory}/{file}"));
            foreach (string root in new[] { materializedRoot, deployedRoot })
            {
                Assert.Equal(expectedFiles.Order(StringComparer.Ordinal), Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                    .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/')).Order(StringComparer.Ordinal));
            }
            Assert.Contains(
                entries,
                static entry => StringComparer.Ordinal.Equals(entry.GetProperty("kind").GetString(), "schema"));

            foreach (JsonElement entry in entries)
            {
                string relativePath = entry.GetProperty("path").GetString()!;
                string contentHash = entry.GetProperty("contentHash").GetString()!;
                string sourcePath = BuiltInProfileMaterializationTestSupport.ResolveManifestEntrySource(
                    bundleDirectory,
                    entry);
                string materializedPath = Path.Combine(materializedRoot, relativePath);
                string deployedPath = Path.Combine(deployedRoot, relativePath);

                Assert.True(File.Exists(sourcePath), $"Materialization source is missing: {sourcePath}");
                Assert.True(File.Exists(materializedPath), $"Materialized bundle entry is missing: {materializedPath}");
                Assert.True(File.Exists(deployedPath), $"Deployed bundle entry is missing: {deployedPath}");
                byte[] sourceBytes = File.ReadAllBytes(sourcePath);
                Assert.Equal(contentHash, Convert.ToHexString(SHA256.HashData(sourceBytes)).ToLowerInvariant());
                Assert.Equal(sourceBytes, File.ReadAllBytes(materializedPath));
                Assert.Equal(sourceBytes, File.ReadAllBytes(deployedPath));
            }

            _ = V2StandardMergeGoldenTestSupport.LoadDeployedCatalog(
                bundleDirectory,
                manifest.RootElement.GetProperty("contentHash").GetString()!);

            V2StandardMergeGoldenTestSupport.AssertSourceCatalogIsRejected(
                bundleDirectory,
                manifest.RootElement.GetProperty("contentHash").GetString()!);
        }
        Assert.Equal(deployedFiles.Order(StringComparer.Ordinal), Directory.EnumerateFiles(deployedBuiltInRoot, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(deployedBuiltInRoot, file).Replace('\\', '/')).Order(StringComparer.Ordinal));
    }

    /// <summary>Verifies the second bundle reaches the shared engine with original input trace names.</summary>
    [Fact]
    public async Task Nt51929WorkbenchPreviewUsesTrustedV2InputBindings()
    {
        using var workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x40000];
        byte[] tp = new byte[0x40000];
        dp[0] = 0x11;
        tp[0x7000] = 0x22;
        StampValidSingleIcFirmwareConfig(tp);
        string dpPath = workspace.Write("nt51929-dp.bin", dp);
        string tpPath = workspace.Write("nt51929-tp.bin", tp);

        var progress = new CompositionRunProgressFeed();
        CompositionRunResult result = await StandardMergeTestSupport.RunAsync(BootstrapTestHost.Services,
            "NT51929",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["dp-input"] = dpPath,
                ["tp-input"] = tpPath,
            },
            build: false,
            TestContext.Current.CancellationToken,
            progress: progress);
        List<CompositionRunProgressSnapshot> snapshots = [];
        await foreach (CompositionRunProgressSnapshot snapshot in
            progress.ReadAllAsync(TestContext.Current.CancellationToken))
        {
            snapshots.Add(snapshot);
        }

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.True(progress.IsAttached);
        Assert.Equal(
            [
                CompositionRunPhase.Preparing,
                CompositionRunPhase.ReadingInputs,
                CompositionRunPhase.ExecutingComposition,
                CompositionRunPhase.ValidatingOutput,
                CompositionRunPhase.PreparingReport,
            ],
            snapshots.Select(static snapshot => snapshot.CurrentPhase));
        Assert.Equal(0x40000, result.OutputSize);
        using var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        Assert.Equal("nt51929-standard-merge-gen-flash", report.RootElement.GetProperty("ProfileId").GetString());
        Assert.Equal(
            ["nt51929-dp.bin", "nt51929-tp.bin"],
            report.RootElement.GetProperty("Inputs")
                .EnumerateArray()
                .Select(static input => input.GetProperty("OriginalFileName").GetString())
                .Order(StringComparer.Ordinal));
    }

    private static void AssertTrustedStandardSource(
        string icId, string bundleContentHash, CompiledComposition artifact, long? dpInputLength)
    {
        BuiltInV2RegistrationRegistry.StandardMergeByIc[icId].TryCompile(dpInputLength,
            out CompiledComposition? reference, out IReadOnlyList<CompositionIssue> issues);
        Assert.Empty(issues);
        Assert.NotNull(reference);
        Assert.Equal(bundleContentHash, reference.V2Details.Provenance.Bundle.ContentHash);
        Assert.Equivalent(reference.V2Details.InputContract.Slots, artifact.V2Details.InputContract.Slots, strict: true);
        Assert.Equivalent(reference.V2Details.InputContract.SpaceBindings, artifact.V2Details.InputContract.SpaceBindings, strict: true);
        Assert.Equivalent(reference.V2Details.OutputNamingRequirement, artifact.V2Details.OutputNamingRequirement, strict: true);
        AssertRegionAccessContract(icId, dpInputLength, reference.V2Details.RegionAccessContract,
            artifact.V2Details.RegionAccessContract);
        Assert.Equal(reference.V2Details.Provenance.Context.ContractFacts, artifact.V2Details.Provenance.Context.ContractFacts);
        IcPhysicalMapCompilationContext context = Assert.IsType<IcPhysicalMapCompilationContext>(artifact.V2Details.Provenance.Context);
        Assert.Equivalent(reference.V2Details.Provenance.PhysicalContext.Geometry, context.Geometry, strict: true);
        BuiltInIcTreeCapture capture = Assert.IsType<BuiltInIcTreeCapture>(BuiltInIcTreeSource.Instance.Capture().Capture);
        IcCompilationIdentity identity = Assert.IsType<IcCompilationIdentity>(artifact.V2Details.Provenance.IcIdentity);
        Assert.Equal(capture.Identity, identity.Tree);
        Assert.Equal(capture.ReceiptSha256, identity.ReceiptSha256);
        Assert.Equal(capture.FileHashes[identity.SourcePath], identity.SourceH1);
        Assert.Equal(capture.UnitHashes[icId], artifact.V2Details.Provenance.DefinitionContentHash);
        Assert.Equal(context.IcIdentity, identity);
    }

    // Owner decision 2026-12-15: the NT51950/NT51951 plans replace the TP range over the DP base, and the NT51951 512k and
    // 1024k plans also replace the optional LDC windows. Their access reason is the one declared difference from the
    // V2 bundle (IcRuleRouteComparisonTests.LdcPasteAccessReason / ReplaceTpAccessReason); every other field matches.
    private static void AssertRegionAccessContract(
        string icId, long? dpInputLength, CompiledRegionAccessContract reference, CompiledRegionAccessContract actual)
    {
        if (icId is not ("NT51950" or "NT51951"))
        {
            Assert.Equivalent(reference, actual, strict: true);
            return;
        }

        IcFiles.PlanDifference declared = icId == "NT51951" && dpInputLength is 0x80000 or 0x100000
            ? IcFiles.IcRuleRouteComparisonTests.LdcPasteAccessReason
            : IcFiles.IcRuleRouteComparisonTests.ReplaceTpAccessReason;
        Assert.Equivalent(reference.ResolvedViews, actual.ResolvedViews, strict: true);
        CompiledRegionAccessRequirement expected = Assert.Single(reference.Requirements);
        CompiledRegionAccessRequirement requirement = Assert.Single(actual.Requirements);
        Assert.Equal(declared.Expected, expected.Reason);
        Assert.Equal(declared.Actual, requirement.Reason);
        Assert.Equal(expected.RegionId, requirement.RegionId);
        Assert.Equal(expected.Access, requirement.Access);
        Assert.Equal(expected.AllowedSubregionIds, requirement.AllowedSubregionIds);
        Assert.Equivalent(expected.GoverningRegionChain, requirement.GoverningRegionChain, strict: true);
    }

    private static void StampValidSingleIcFirmwareConfig(byte[] tp)
    {
        const int backupStart = 0x1000;
        const byte version = 0x81;
        tp[backupStart + FirmwareConfigLayout.FirmwareVersionOffset] = version;
        tp[backupStart + FirmwareConfigLayout.FirmwareVersionBarOffset] = unchecked((byte)~version);
        tp[backupStart + FirmwareConfigLayout.ChipNumberOffset] = 1;
        "\0NVT"u8.CopyTo(tp.AsSpan(backupStart + 0xFFC));
    }

    private static byte[] CreatePattern(int length, byte salt)
    {
        byte[] bytes = new byte[length];
        for (int index = 0; index < bytes.Length; index++)
        {
            bytes[index] = unchecked((byte)(salt + (index * 37)));
        }

        return bytes;
    }

}
