using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Synthetic layout classification requires agreement across maps independently of authoring version selection.</summary>
public sealed class Nt51925MapClassificationTests
{
    /// <summary>Both version lines and unreadable Common FW retain layout classification and consensus TP SVN.</summary>
    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(2, false)]
    public void TpPrefixesClassifyAndReadConsensusMetadataWithoutVersionSelection(byte major, bool readable)
    {
        byte[] tp = CreateReference(major, 0x30000);
        if (!readable) { tp.AsSpan(0x2FFFC, 4).Clear(); }
        CanonicalTestContext canonical = BootstrapTestHost.Canonical;
        var resolver = new FirmwareArtifactClassificationResolver(canonical.Catalog, canonical.Compiler);
        (CompiledFirmwareArtifactClassification? classification, ResolvedCapability? exactCapability,
            IReadOnlyList<ResolvedCapability>? consensusCapabilities) = resolver.ResolveWithExactStandardCapability("NT51925", null, tp);

        Assert.Equal(CompiledFirmwareArtifactKind.TpFirmware, classification?.Kind);
        Assert.Null(exactCapability);
        Assert.Equal(2, Assert.IsType<IReadOnlyList<ResolvedCapability>>(consensusCapabilities, exactMatch: false).Count);
        var adapter = new BuiltInCtrlRamAuthoringAdapter(CompositionHostServices.CreateBuiltInFirmwareSource(), canonical.Catalog, canonical.Projection);
        CtrlRamBaseInspection inspection = resolver.ResolveCtrlRamBase("NT51925", null, tp, null, adapter);
        Assert.Equal(CtrlRamBaseKind.StandardTp, inspection.Kind);
        Assert.Empty(inspection.Issues);
        TpSvnObservation stamp = Assert.IsType<TpSvnObservation>(inspection.StandardTpSvn);
        Assert.Equal(new ByteRange(0x24, 4), stamp.Range.Range);
        Assert.Equal(new byte[] { 0xC0, 0x12, 0x34, 0x56 }, stamp.RawBytes.ToArray());
        Assert.Equal("123456", stamp.RevisionDigits);
        if (readable)
        {
            Assert.Equal((byte)0x5A, inspection.StandardEventBufferFormatVersion);
            Assert.Equal((byte)0x5A, resolver.ReadCommonEventBufferFormatForTp("NT51925",
                canonical.Catalog.GetCurrentSnapshot().ResolutionToken, tp, 0x2F000));
        }
        else
        {
            Assert.Null(inspection.StandardEventBufferFormatVersion);
            Assert.Null(resolver.ReadCommonEventBufferFormatForTp("NT51925",
                canonical.Catalog.GetCurrentSnapshot().ResolutionToken, tp, 0x2F000));
        }
    }

    /// <summary>Explicit maps require both the published allowlist and a map-selection prerequisite.</summary>
    [Theory]
    [InlineData("NT51925", "nt51925-standard-merge-256k", true)]
    [InlineData("NT51925", "nt51925-standard-merge-fw2-256k", true)]
    [InlineData("NT51925", "undeclared-map", false)]
    [InlineData("NT51928", "nt51928-standard-merge-256k", false)]
    public void ExplicitClassificationMapRequestsStayWithinDeclaredAuthority(string icId, string mapId, bool allowed)
    {
        CanonicalTestContext canonical = BootstrapTestHost.Canonical;
        ResolvedCapabilityRoute route = Assert.Single(canonical.Catalog.GetCurrentSnapshot().DynamicRoutes,
            candidate => candidate.Identity.IcId == icId && candidate.Identity.WorkflowId == ExperienceIds.StandardMerge);
        ICanonicalDynamicCompilationAdapter adapter = CompositionHostServices.CreateBuiltInFirmwareSource().CreateDynamicCompiler().Require();
        adapter.Compile(route.Identity, null, [], [], mapId, out CompiledComposition? composition,
            out MetadataPlanDefinition? metadata, out IReadOnlyList<CompositionIssue> issues);
        Assert.Equal(allowed, canonical.Compiler.TryCompilePublishedClassificationCandidate(route, [],
            out ResolvedCapability? capability, mapId));
        if (allowed)
        {
            Assert.Empty(issues);
            Assert.NotNull(metadata);
            Assert.Equal(mapId, Assert.IsType<IPhysicalCompilationContext>(
                Assert.IsType<CompiledComposition>(composition).V2Details.Provenance.Context, exactMatch: false).MapId);
            Assert.Equal(mapId, Assert.IsType<IPhysicalCompilationContext>(
                Assert.IsType<ResolvedCapability>(capability).CompiledComposition.V2Details.Provenance.Context, exactMatch: false).MapId);
            adapter.Compile(route.Identity, null, [], out composition, out metadata, out issues);
            Assert.Null(composition);
            Assert.Null(metadata);
            Assert.Equal("profile.v2.compile.common-fw-version-required", Assert.Single(issues).Code);
        }
        else
        {
            Assert.Null(composition);
            Assert.Null(metadata);
            Assert.NotEmpty(issues);
            Assert.Null(capability);
        }
    }

    /// <summary>Equal-capacity maps preserve agreeing kinds, erase differing signals, and reject differing kinds.</summary>
    [Fact]
    public void EqualCapacityClassificationRequiresConsensusWithoutChoosingAMap()
    {
        CanonicalTestContext canonical = BootstrapTestHost.Canonical;
        var resolver = new FirmwareArtifactClassificationResolver(canonical.Catalog, canonical.Compiler);
        byte[] flash = CreateReference(2, 0x40000, fullFlash: true);
        (CompiledFirmwareArtifactClassification? completeClassification, ResolvedCapability? completeExact,
            IReadOnlyList<ResolvedCapability>? completeConsensus) = resolver.ResolveWithExactStandardCapability("NT51925", null, flash);
        Assert.Equal(CompiledFirmwareArtifactKind.FlashCode, completeClassification?.Kind);
        Assert.Null(completeExact);
        Assert.Equal(2, Assert.IsType<IReadOnlyList<ResolvedCapability>>(completeConsensus, exactMatch: false).Count);

        var agreeing = new FirmwareArtifactClassificationResolver(canonical.Catalog,
            new CanonicalCapabilityCompilerAdapter(canonical.Catalog, new ChangedPlausibilityAdapter(disagree: false)));
        CompiledFirmwareArtifactClassification consensus = Assert.IsType<CompiledFirmwareArtifactClassification>(
            agreeing.Resolve("NT51925", null, CreateReference(1, 0x40000)));
        Assert.Equal(CompiledFirmwareArtifactKind.TpFirmware, consensus.Kind);
        Assert.Equal(CompiledFirmwareArtifactSignalStatus.NotDeclared, Assert.Single(consensus.Signals,
            static signal => signal.Kind == CompiledFirmwareArtifactSignalKind.DpContentPlausibility).Status);

        var conflictingAdapter = new ChangedPlausibilityAdapter(disagree: true);
        ResolvedCapabilityRoute route = Assert.Single(canonical.Catalog.GetCurrentSnapshot().DynamicRoutes,
            static candidate => candidate.Identity.IcId == "NT51925" && candidate.Identity.WorkflowId == ExperienceIds.StandardMerge);
        foreach (string mapId in route.CompilationContract.AllowedMapVariantIds)
        {
            conflictingAdapter.Compile(route.Identity, null, [], [], mapId, out CompiledComposition? composition,
                out _, out IReadOnlyList<CompositionIssue> issues);
            Assert.Empty(issues);
            Assert.Equal(mapId == "nt51925-standard-merge-fw2-256k"
                    ? CompiledFirmwareArtifactKind.Unknown : CompiledFirmwareArtifactKind.FlashCode,
                CompiledFirmwareArtifactClassifier.Classify(Assert.IsType<CompiledComposition>(composition), flash).Kind);
        }
        var conflicting = new FirmwareArtifactClassificationResolver(canonical.Catalog,
            new CanonicalCapabilityCompilerAdapter(canonical.Catalog, conflictingAdapter));
        (CompiledFirmwareArtifactClassification? disagreeClassification, ResolvedCapability? disagreeExact,
            IReadOnlyList<ResolvedCapability>? disagreeConsensus) = conflicting.ResolveWithExactStandardCapability("NT51925", null, flash);
        Assert.Null(disagreeClassification);
        Assert.Null(disagreeExact);
        Assert.Null(disagreeConsensus);
    }

    /// <summary>Replace recognizes both extents and requires a replacement input after authoring opens.</summary>
    [Theory]
    [InlineData(1, 0x30000)]
    [InlineData(2, 0x30000)]
    [InlineData(1, 0x40000)]
    [InlineData(2, 0x40000)]
    public void ReplacePreparationRecognizesBothReferenceExtentsAndRequiresReplacement(byte major, int capacity)
    {
        byte[] reference = CreateReference(major, capacity, fullFlash: capacity == 0x40000);
        var session = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        CtrlRamAuthoringSessionPreparation preparation = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            session, "NT51925", IcNumberSelectionTokens.SingleChip,
            new Dictionary<string, string> { [CompositionSlotIds.ReplaceBase] = "synthetic-reference.bin" },
            new Dictionary<string, byte[]> { [CompositionSlotIds.ReplaceBase] = reference });

        Assert.False(preparation.Succeeded);
        Assert.Null(preparation.AcceptedSession);
        Assert.Null(session.CurrentSnapshot);
        Assert.Contains(preparation.Issues, static issue => issue.Code == CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput);
        Assert.DoesNotContain(preparation.Issues, static issue => issue.Code == "input.reference.unrecognized");
        Assert.True(BootstrapTestHost.Canonical.Catalog.HasAuthorableCapability("NT51925", ExperienceIds.CtrlRamReplace));
    }

    /// <summary>Accepted Standard sessions use version selection and Application's unverified naming rule.</summary>
    [Theory]
    [InlineData(1, "nt51925-standard-merge-256k")]
    [InlineData(2, "nt51925-standard-merge-fw2-256k")]
    [InlineData(3, "nt51925-standard-merge-fw2-256k")]
    public async Task StandardAuthoringProducesUnverifiedOutputName(byte major, string expectedMap)
    {
        using var workspace = TempWorkspace.Create("nt51925-standard-unverified");
        byte[] tp = CreateReference(major, 0x30000);
        byte[] dp = new byte[0x40000];
        dp[0x3E001] = 0x71;
        string tpPath = workspace.Write("tp.bin", tp);
        string dpPath = workspace.Write("dp.bin", dp);
        AuthoringSessionState session = new(ExperienceIds.StandardMerge);
        CompiledAuthoringSessionPreparation prepared = BootstrapTestHost.Services.StandardMergeAuthoring.PrepareSession(
            session, "NT51925", [new("tp-input", tpPath, tp), new("dp-input", dpPath, dp)]);

        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
        Assert.Same(accepted, session.CurrentSnapshot);
        Assert.Equal(expectedMap, accepted.ExactCapability!.CompiledComposition.V2Details.Provenance.PhysicalContext.MapId);
        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await BootstrapTestHost.Services.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted,
                new RunDestination.Preview()),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.StartsWith("NT51925_FlashCode_", result.OutputFileName, StringComparison.Ordinal);
        Assert.EndsWith("_UNVERIFIED.bin", result.OutputFileName, StringComparison.Ordinal);
        Assert.Equal(CapabilityPublicationStatus.Candidate, accepted.ExactCapability.Publication.Value);
        Assert.Equal(CapabilityEvidenceStatus.ContractOnly, accepted.ExactCapability.Evidence.Value);
    }

    /// <summary>Classification agreement cannot supply the Common FW version required for authoring.</summary>
    [Fact]
    public void StandardAuthoringRejectsUnreadableVersionWithoutSelectingAMap()
    {
        byte[] tp = CreateReference(2, 0x30000);
        tp.AsSpan(0x2FFFC, 4).Clear();
        AuthoringSessionState session = new(ExperienceIds.StandardMerge);
        CompiledAuthoringSessionPreparation prepared = BootstrapTestHost.Services.StandardMergeAuthoring.PrepareSession(
            session, "NT51925", [new("tp-input", "tp.bin", tp), new("dp-input", "dp.bin", new byte[0x40000])]);

        Assert.False(prepared.Succeeded);
        Assert.Null(prepared.Snapshot);
        Assert.Null(session.CurrentSnapshot);
        Assert.Contains(prepared.Issues, static issue => issue.Code == "profile.v2.compile.common-fw-version-required");
    }

    internal static byte[] CreateReference(byte major, int capacity, bool fullFlash = false)
    {
        byte[] reference = new byte[capacity];
        Nt51925VersionSelectionTests.CreateTp(major, major == 1 ? (byte)4 : (byte)0, major == 1 ? (byte)1 : (byte)0)
            .CopyTo(reference, 0);
        new byte[] { 0xC0, 0x12, 0x34, 0x56 }.CopyTo(reference, 0x24);
        reference[0x2F000 + FirmwareConfigLayout.FirmwareVersionOffset] = 0x42;
        reference[0x2F000 + FirmwareConfigLayout.FirmwareVersionBarOffset] = 0xBD;
        reference[0x2F000 + FirmwareConfigLayout.ChipNumberOffset] = 1;
        reference[0x2F00C] = 0x5A;
        if (fullFlash) { reference[0x3E001] = 0x71; }
        return reference;
    }

    /// <summary>Read-only metadata must retain the exact route profile, bundle and allowed map.</summary>
    [Theory]
    [InlineData("", true)]
    [InlineData("map", false)]
    [InlineData("profile", false)]
    [InlineData("version", false)]
    [InlineData("bundle", false)]
    [InlineData("missing-source", false)]
    [InlineData("empty", false)]
    public void DeclaredMetadataMustMatchPublishedCompilationContract(string fault, bool admitted)
    {
        CanonicalCapabilityCompilerAdapter compiler = new(BootstrapTestHost.Canonical.Catalog,
            new ChangedPlausibilityAdapter(fault: fault));
        MetadataPlanResolutionResult result = Assert.IsType<MetadataPlanResolutionResult>(
            ((IStandardMergeMetadataPlanQuery)compiler).ResolveSourceEnvelopeMetadataPlan("NT51925", 0x40000));

        Assert.Equal(admitted, result.Succeeded);
        Assert.Equal(admitted, result.MetadataPlan is not null);
        Assert.Equal(admitted ? null : CapabilityCatalogIssueCodes.RouteUnavailable, result.Issue?.Code);
    }

    /// <summary>Bundle failures in prerequisites and declared metadata return typed failures.</summary>
    [Theory]
    [InlineData("prerequisite-io")]
    [InlineData("prerequisite-invalid")]
    [InlineData("prerequisite-access")]
    [InlineData("metadata-io")]
    [InlineData("metadata-invalid")]
    [InlineData("metadata-access")]
    public void DeclaredMetadataBundleFailuresReturnTypedIssues(string fault)
    {
        CanonicalCapabilityCompilerAdapter compiler = new(BootstrapTestHost.Canonical.Catalog,
            new ChangedPlausibilityAdapter(fault: fault));
        MetadataPlanResolutionResult result = Assert.IsType<MetadataPlanResolutionResult>(
            ((IStandardMergeMetadataPlanQuery)compiler).ResolveSourceEnvelopeMetadataPlan("NT51925", 0x40000));

        Assert.False(result.Succeeded);
        Assert.Null(result.MetadataPlan);
        Assert.Equal("profile.v2.builtin-bundle-load-failed", result.Issue?.Code);
    }

    /// <summary>No classification or metadata consensus survives a failed trusted-bundle read.</summary>
    [Theory]
    [InlineData("prerequisite-io")]
    [InlineData("prerequisite-invalid")]
    [InlineData("prerequisite-access")]
    [InlineData("compile-io")]
    [InlineData("compile-invalid")]
    [InlineData("compile-access")]
    public void ClassificationBundleFailuresReturnNoConsensus(string fault)
    {
        CanonicalTestContext canonical = BootstrapTestHost.Canonical;
        CanonicalCapabilityCompilerAdapter compiler = new(canonical.Catalog, new ChangedPlausibilityAdapter(fault: fault));
        FirmwareArtifactClassificationResolver resolver = new(canonical.Catalog, compiler);
        (CompiledFirmwareArtifactClassification? classification, ResolvedCapability? exact,
            IReadOnlyList<ResolvedCapability>? consensus) = resolver.ResolveWithExactStandardCapability(
                "NT51925", null, CreateReference(2, 0x40000, fullFlash: true));

        Assert.Null(classification);
        Assert.Null(exact);
        Assert.Null(consensus);
    }

    private sealed class ChangedPlausibilityAdapter(bool disagree = false, string fault = "") : ICanonicalDynamicCompilationAdapter
    {
        private readonly ICanonicalDynamicCompilationAdapter _inner =
            CompositionHostServices.CreateBuiltInFirmwareSource().CreateDynamicCompiler().Require();

        public CanonicalMapSelectionPrerequisite? GetMapSelectionPrerequisite(string icId, string workflowId)
        {
            ThrowLoadFault("prerequisite");
            return _inner.GetMapSelectionPrerequisite(icId, workflowId);
        }

        public MetadataPlanDefinition? GetDeclaredMapMetadataPlan(string icId, string workflowId)
        {
            ThrowLoadFault("metadata");
            MetadataPlanDefinition plan = _inner.GetDeclaredMapMetadataPlan(icId, workflowId)!;
            MetadataPlanSourceIdentity source = plan.SourceIdentity!;
            if (fault == "missing-source")
            {
                _ = Assert.Throws<ArgumentException>(() => new MetadataPlanDefinition(plan.Entries));
                return new MetadataPlanDefinition([]);
            }
            if (fault == "bundle")
            {
                return ChangedDefinitionIdentity(plan);
            }
            MetadataPlanDefinition selected = fault == "map"
                ? BootstrapTestHost.Canonical.Catalog.ResolveUniqueMetadataPlan(
                    "NT51926", ExperienceIds.StandardMerge, "selector-free").MetadataPlan!.Definition
                : plan;
            IEnumerable<MetadataPlanEntry> entries = fault switch
            {
                "empty" => [],
                _ => selected.Entries,
            };
            MetadataPlanSourceIdentity changedSource = MetadataPlanSourceIdentity.ForIcSource(
                fault == "profile" ? "foreign-profile" : source.ProfileId!,
                fault == "version" ? "9.9.9" : source.ProfileVersion!,
                selected.SourceIdentity!.IcIdentity!);
            return new MetadataPlanDefinition(entries, changedSource);
        }

        private static MetadataPlanDefinition ChangedDefinitionIdentity(MetadataPlanDefinition plan)
        {
            MetadataPlanSourceIdentity source = plan.SourceIdentity!;
            IcCompilationIdentity original = source.IcIdentity!;
            IcSourceReceipt receipt = original.Receipt;
            IcSourceReceipt changedReceipt = new(receipt.ReceiptSha256, receipt.Tree,
                receipt.SourcePath, receipt.SourceH1, new string('a', 64));
            IcCompilationIdentity changed = new(changedReceipt, original.BindingId, original.RuleId,
                original.PlanId, original.NamingId, original.LayoutId, original.MemberId);
            MetadataPlanSourceIdentity changedSource = MetadataPlanSourceIdentity.ForIcSource(
                source.ProfileId!, source.ProfileVersion!, changed);
            IcPhysicalMapCompilationContext context = plan.Entries[0].IcContext!;
            IcPhysicalMapCompilationContext changedContext = new(changed, context.ModeId, context.MapId,
                context.Geometry, context.Banks, context.TopologySelection,
                topologyRequirement: context.TopologyRequirement, metadataMap: context.MetadataMap);
            return new MetadataPlanDefinition(plan.Entries.Select(entry => MetadataPlanEntry.ForIcContext(
                entry.BindingId, entry.SpaceId, entry.SlotId, changedContext, entry.ImageMap,
                entry.MetadataSetBinding, entry.StructureDefinition, entry.TargetReferences,
                entry.Purposes, entry.EvidenceRefs, changedSource)), changedSource);
        }

        private void ThrowLoadFault(string phase)
        {
            if (fault == phase + "-io") { throw new IOException("Synthetic bundle read failure."); }
            if (fault == phase + "-invalid") { throw new InvalidDataException("Synthetic invalid bundle."); }
            if (fault == phase + "-access") { throw new UnauthorizedAccessException("Synthetic bundle access failure."); }
        }

        public bool TryGetAbAuthoringDefinition(CapabilityRouteIdentity identity,
            out CanonicalAbAuthoringDefinition? definition, out IReadOnlyList<CompositionIssue> issues)
        {
            return _inner.TryGetAbAuthoringDefinition(identity, out definition, out issues);
        }

        public IReadOnlyList<long> GetMapCapacities(string icId, string workflowId,
            out IReadOnlyList<CompositionIssue> issues)
        {
            return _inner.GetMapCapacities(icId, workflowId, out issues);
        }

        public void Compile(CapabilityRouteIdentity identity, long? requestedMapCapacity,
            IReadOnlyCollection<string>? selectedInputSlotIds, out CompiledComposition? composition,
            out MetadataPlanDefinition? metadataPlan, out IReadOnlyList<CompositionIssue> issues,
            TopologySelection? requestedTopology = null)
        {
            _inner.Compile(identity, requestedMapCapacity, selectedInputSlotIds,
                out composition, out metadataPlan, out issues, requestedTopology);
        }

        public void Compile(CapabilityRouteIdentity identity, long? requestedMapCapacity,
            IReadOnlyList<FirmwareArtifactPayload> capturedArtifacts, IReadOnlyCollection<string>? selectedInputSlotIds,
            string? explicitMapId, out CompiledComposition? composition, out MetadataPlanDefinition? metadataPlan,
            out IReadOnlyList<CompositionIssue> issues, TopologySelection? requestedTopology = null, byte? outputFillByte = null)
        {
            ThrowLoadFault("compile");
            _inner.Compile(identity, requestedMapCapacity, capturedArtifacts, selectedInputSlotIds, explicitMapId,
                out composition, out metadataPlan, out issues, requestedTopology, outputFillByte);
            if (composition is null || explicitMapId != "nt51925-standard-merge-fw2-256k") { return; }
            V2CompiledCompositionDetails details = composition.V2Details;
            V2CompilationProvenance original = details.Provenance;
            string changedSpace = disagree ? CompositionAddressSpaceIds.TpInput : CompositionAddressSpaceIds.DpInput;
            V2CompilationProvenance provenance = new(original.IcIdentity!, original.Context,
                original.Promotion, original.ProfileEvidenceRefs,
                original.ValidationRequirements.Select(validation =>
                    validation is CompiledUniformInputRangeValidation uniform && uniform.AddressSpaceId == changedSpace
                        ? new CompiledUniformInputRangeValidation(uniform.RuleId, uniform.Severity, uniform.IssueCode,
                            changedSpace, [new ByteRange(disagree ? 0x100 : 0x3E010, 2)]) : validation),
                original.RequiredCapabilities);
            composition = CompiledComposition.CreateV2(composition.Plan,
                new V2CompiledCompositionDetails(details.ProfileId, details.ProfileVersion, details.ExperienceId,
                    details.CompositionKind, provenance, details.InputContract, details.RegionAccessContract,
                    details.OutputNamingRequirement, details.IcNumberInputMode));
        }
    }
}
