// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionOutputNameResolverTests
{
    /// <summary>A renderer result without native Admission still requires its exact acquisition scope.</summary>
    [Theory]
    [MemberData(nameof(CompositionIssueSnapshotTests.SourceScopeCases), MemberType = typeof(CompositionIssueSnapshotTests))]
    public void NamingWithoutAdmissionRejectsEveryForeignScopeField(int field)
    {
        OutputNameResolution resolved = CompiledOutputNameResolver.ResolveNormal("NT51929", NormalFlashCodeOutput(),
            CompiledOutputNamingRequirement.NormalFlashCodeV1Template, false, null, [], RunTime);
        CompositionOutputNamePreview preview = new(resolved.FileName, resolved.Summary, resolved.Issues, resolved.IssueCauses);
        CompositionIssueSnapshotIdentity identity = new(ExperienceIds.StandardMerge, "synthetic-route", new AuthoringRevision(1),
            new ResolutionToken("synthetic-publication"), CompositionIssueStage.Preview, "run-1");
        CompositionIssueSnapshotIdentity other = CompositionIssueSnapshotTests.DifferentScope(identity, field);

        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.Project(other,
            new(other, new CapabilityActionAvailability([])), [], naming: new(identity, preview)));

        CompositionIssueSnapshot current = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, new CapabilityActionAvailability([])), [], naming: new(identity, preview));
        Assert.Null(preview.OutputNaming!.Admission);
        Assert.Equal("NT51929_FlashCode_DxxxxTxxxx_20260728.bin", preview.FileName);
        Assert.Equal(preview.IssueCauses.Select(static cause => cause.Cause), current.Occurrences.Select(static occurrence => occurrence.OccurrenceId.Cause));
        Assert.Equal(preview.Issues, current.Occurrences.SelectMany(static occurrence => occurrence.Details)
            .Cast<CompositionIssueNamingDetail>().Select(static detail => detail.Issue));
    }

    /// <summary>Only an unknown value decoded from an accepted snapshot refers to the input advisory.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AbUnknownTokenCauseDistinguishesSnapshotFailureFromDecodedUnknown(bool acceptedSnapshot)
    {
        CompiledComposition composition = CreateAbIssueCauseComposition();
        Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpAbInput] = [1, 2, 3, 4],
            [CompositionAddressSpaceIds.TpAInput] = [1, 2, 3, 4],
            [CompositionAddressSpaceIds.TpBInput] = [1, 2, 3, 4],
        };
        InputArtifactSummary[] summaries = acceptedSnapshot
            ? [.. bytes.Select(pair => new InputArtifactSummary(pair.Key, pair.Key, pair.Value.LongLength, CapabilityFingerprint)
            {
                // Inspection observed the input and could not read a version.
                ObservedVersions = pair.Key switch
                {
                    CompositionAddressSpaceIds.DpAbInput =>
                        [new(CompiledInputVersionKind.DpA, null, null), new(CompiledInputVersionKind.DpB, null, null)],
                    CompositionAddressSpaceIds.TpAInput => [new(CompiledInputVersionKind.TpA, null, null)],
                    _ => [new(CompiledInputVersionKind.TpB, null, null)],
                },
            })]
            : [];

        OutputNameResolution resolved = CompiledOutputNameResolver.Resolve(composition,
            CompiledOutputNamingRequirement.AbCodeV1Template, false, null, null, bytes, summaries, RunTime);
        CompositionOutputNamePreview naming = new(resolved.FileName, resolved.Summary, resolved.Issues, resolved.IssueCauses);
        CompositionIssueSnapshotIdentity identity = new(ExperienceIds.AbMerge, "ab-cause-route", new AuthoringRevision(1),
            new ResolutionToken("ab-cause-publication"), CompositionIssueStage.Authoring);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, new CapabilityActionAvailability([])), [], naming: new(identity, naming));

        CompositionIssueSource expectedSource = acceptedSnapshot ? CompositionIssueSource.Input : CompositionIssueSource.OutputNaming;
        string expectedCode = acceptedSnapshot ? InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown : "output-naming.metadata-unknown";
        Assert.Equal("NT51929_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260728.bin", resolved.FileName);
        Assert.Equal(["dp-a", "tp-a", "dp-b", "tp-b"], naming.IssueCauses.Select(static cause => cause.TokenId));
        Assert.All(naming.IssueCauses, cause =>
        {
            Assert.Equal(expectedSource, cause.Cause.Source);
            Assert.Equal(expectedCode, cause.Cause.Code);
            Assert.Equal("output-naming.metadata-unknown", cause.Issue.Code);
            Assert.Equal(CompositionIssueSeverity.Warning, cause.Issue.Severity);
        });
        Assert.Equal(acceptedSnapshot ? 3 : 4, snapshot.Occurrences.Count);
        Assert.True(naming.CanUseAutomaticName);
    }

    private static CompiledComposition CreateAbIssueCauseComposition()
    {
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", 12, 0xFF),
            [new(CompositionAddressSpaceIds.DpAbInput, 4, AddressSpaceMutability.Immutable),
                new(CompositionAddressSpaceIds.TpAInput, 4, AddressSpaceMutability.Immutable),
                new(CompositionAddressSpaceIds.TpBInput, 4, AddressSpaceMutability.Immutable),
                new("output-image", 12, AddressSpaceMutability.Mutable)],
            [CompositionOperation.CopyRange("dp", 1, CompositionAddressSpaceIds.DpAbInput, new ByteRange(0, 4),
                "output-image", new ByteRange(0, 4), OverlapPolicy.Reject, "Synthetic DP."),
                CompositionOperation.CopyRange("tp-a", 2, CompositionAddressSpaceIds.TpAInput, new ByteRange(0, 4),
                    "output-image", new ByteRange(4, 4), OverlapPolicy.Reject, "Synthetic TP A."),
                CompositionOperation.CopyRange("tp-b", 3, CompositionAddressSpaceIds.TpBInput, new ByteRange(0, 4),
                    "output-image", new ByteRange(8, 4), OverlapPolicy.Reject, "Synthetic TP B.")]);
        return CompiledCompositionTestFactory.Create(plan,
            new TestCompiledCompositionIdentity("ab-issue-causes", "1.0.0", "NT51929", ExperienceIds.AbMerge,
                ExperienceIds.AbMerge, CompositionKind.Merge),
            CompiledOutputNamingRequirement.AbCodeV1Template,
            inputRolesByAddressSpace: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [CompositionAddressSpaceIds.DpAbInput] = "dp-ab",
                [CompositionAddressSpaceIds.TpAInput] = "tp-a",
                [CompositionAddressSpaceIds.TpBInput] = "tp-b",
            },
            outputRequiredTokenIds: ["date", "dp-a", "dp-b", "ic", "tp-a", "tp-b"],
            nonReferenceArtifactClass: CompiledInputArtifactClass.Auxiliary);
    }

    /// <summary>Prepared bundle admission retains every naming cause through the actual transport.</summary>
    [Fact]
    public void PreparedBundleRoundTripRetainsNamingIssueCauses()
    {
        InspectionFixture fixture = CreateInspectionFixture(includeDpcmi: true);
        ResolvedCapability capability = CreateAdmissionCapability(fixture, CreateRuntimeComposition(fixture),
            CapabilityFingerprint, fixture.Plan.ResolutionToken);
        CapabilityRouteIdentity route = capability.Identity;
        AuthoringRevision revision = new(1);
        ActiveSessionSnapshot session = new(route.WorkflowId, capability.ResolutionToken, revision, route.RouteId,
            capability.CapabilityFingerprint, true, route.IcId, route.IcCountVariant, route.MapVariant,
            [route.IcId], [route.IcCountVariant], [], null, null, [],
            capability.CompiledComposition.CompilationFingerprint, capability);
        OutputNameResolution resolved = CompiledOutputNameResolver.ResolveNormal("NT51929", NormalFlashCodeOutput(),
            CompiledOutputNamingRequirement.NormalFlashCodeV1Template, false, null, [], RunTime);
        CompositionOutputNamePreview preview = new(resolved.FileName, resolved.Summary, resolved.Issues, resolved.IssueCauses);
        CompositionOutputBundleAdmission admission = new(session, new CompositionOutputPreparation(preview, []), []);
        CompositionIssueSnapshotIdentity identity = new(route.WorkflowId, route.RouteId, revision, capability.ResolutionToken, CompositionIssueStage.Authoring);

        CompositionOutputNamePreview restored = new(admission.PreparedOutputName, [], []);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, new CapabilityActionAvailability([])), [], naming: new(identity, restored));

        Assert.Equal(preview.FileName, restored.FileName);
        Assert.Equal(preview.Issues, restored.Issues);
        Assert.Equal(preview.IssueCauses, restored.IssueCauses);
        Assert.Equal(preview.IssueCauses.Select(cause => new CompositionIssueOccurrenceId(identity, cause.Cause)),
            snapshot.Occurrences.Select(static occurrence => occurrence.OccurrenceId));
    }

    /// <summary>The actual renderer publishes distinct token causes without parsing diagnostic messages.</summary>
    [Fact]
    public void MissingNamingTokensPublishTypedCausesWithAbsentSourceLocations()
    {
        OutputNameResolution resolved = CompiledOutputNameResolver.ResolveNormal("NT51929", NormalFlashCodeOutput(),
            CompiledOutputNamingRequirement.NormalFlashCodeV1Template, false, null, [], RunTime);
        CompositionIssueSnapshotIdentity identity = new(ExperienceIds.StandardMerge, "synthetic-route", new AuthoringRevision(1),
            new ResolutionToken("synthetic-publication"), CompositionIssueStage.Authoring);
        CompositionOutputNamePreview preview = new(resolved.FileName, resolved.Summary, resolved.Issues, resolved.IssueCauses);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, new CapabilityActionAvailability([])), [], naming: new(identity, preview));

        Assert.Equal("NT51929_FlashCode_DxxxxTxxxx_20260728.bin", resolved.FileName);
        Assert.Equal([new CompositionIssueCauseRef(CompositionIssueSource.OutputNaming, "output-naming.metadata-unknown", "dp-version", "canonical-dpcmi"),
            new CompositionIssueCauseRef(CompositionIssueSource.OutputNaming, "output-naming.metadata-unknown", "tp-version", "canonical-firmware-config-general-parameters")],
            snapshot.Occurrences.Select(static occurrence => occurrence.OccurrenceId.Cause));
        Assert.Empty(snapshot.Occurrences.SelectMany(static occurrence => occurrence.Locations));
        Assert.Equal([CompositionIssueSeverity.Warning, CompositionIssueSeverity.Warning], snapshot.Occurrences.Select(static occurrence => occurrence.Severity));
    }
}
