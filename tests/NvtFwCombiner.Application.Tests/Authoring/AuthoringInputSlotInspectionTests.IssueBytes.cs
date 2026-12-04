using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.Authoring;

public sealed partial class AuthoringInputSlotInspectionTests
{
    /// <summary>Every requested workflow retains rejected bytes while execution still refuses them.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public void ErrorBytesRemainDiagnosticOnly(string workflowId)
    {
        byte[] source = [0x10, 0x20, 0x30];
        AuthoringSessionState session = IssueSession(workflowId, source);
        ActiveSessionSnapshot snapshot = session.CurrentSnapshot!;
        CompositionIssueLocation location = new(SourceSpace, SourceSlot, sourceRange: new ByteRange(1, 5));
        source[1] = 0xFF;

        AuthoringIssueBytes result = session.GetIssueBytes(IssueIdentity(snapshot), location);

        Assert.Equal(AuthoringIssueBytesStatus.Partial, result.Status);
        Assert.Same(location, result.Location);
        Assert.Equal(new ByteRange(1, 2), result.AvailableRange);
        Assert.Equal([0x20, 0x30], result.Bytes.ToArray());
        Assert.Equal(FileStamp.FromBytes([0x10, 0x20, 0x30]), result.FileStamp);
        Assert.True(Assert.Single(snapshot.InputSlotStatuses, status => status.SlotId == SourceSlot).BlocksBuild);
        Assert.Null(Assert.Single(snapshot.InputSlotStatuses, status => status.SlotId == SourceSlot).AcceptedBytes);
        Assert.False(snapshot.HasCurrentInputInspection);
        _ = Assert.Throws<InvalidOperationException>(() =>
            AcceptedSessionExecutionInputs.CreateBindings(snapshot.ExactCapability!.CompiledComposition, snapshot));
        Assert.Same(snapshot, session.CurrentSnapshot);
    }

    /// <summary>Warnings use the same immutable capture as execution without changing readiness.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public void WarningBytesUseAcceptedCapture(string workflowId)
    {
        AuthoringSessionState session = IssueSession(workflowId, [0xAA, 0xAA, 0x10, 0x20]);
        ActiveSessionSnapshot snapshot = session.CurrentSnapshot!;

        AuthoringIssueBytes result = session.GetIssueBytes(IssueIdentity(snapshot), new(SourceSpace, SourceSlot));

        Assert.Equal(AuthoringIssueBytesStatus.Available, result.Status);
        Assert.Null(result.Location.SourceRange);
        Assert.Equal(new ByteRange(0, 4), result.AvailableRange);
        Assert.Equal([0xAA, 0xAA, 0x10, 0x20], result.Bytes.ToArray());
        Assert.Equal(AuthoringSlotLifecycle.Warning,
            Assert.Single(snapshot.InputSlotStatuses, status => status.SlotId == SourceSlot).InspectionLifecycle);
        Assert.True(snapshot.HasCurrentInputInspection);
    }

    /// <summary>No unavailable range is replaced with unrelated bytes.</summary>
    [Theory]
    [InlineData(null, AuthoringIssueBytesStatus.SourceUnreadable)]
    [InlineData(0, AuthoringIssueBytesStatus.RangeUnavailable)]
    [InlineData(3, AuthoringIssueBytesStatus.RangeUnavailable)]
    public void UnreadableEmptyAndPastEndRetainOriginalRange(int? length, AuthoringIssueBytesStatus expected)
    {
        AuthoringSessionState session = IssueSession(ExperienceIds.StandardMerge, length is { } count ? new byte[count] : null);
        CompositionIssueLocation location = new(SourceSpace, SourceSlot, sourceRange: new ByteRange(10, 4));

        AuthoringIssueBytes result = session.GetIssueBytes(IssueIdentity(session.CurrentSnapshot!), location);

        Assert.Equal(expected, result.Status);
        Assert.Same(location, result.Location);
        Assert.Null(result.AvailableRange);
        Assert.True(result.Bytes.IsEmpty);
    }

    /// <summary>Slot and address-space identities cannot be substituted.</summary>
    [Theory]
    [InlineData("other-slot", SourceSpace, AuthoringIssueBytesStatus.SlotMismatch)]
    [InlineData(SourceSlot, "other-space", AuthoringIssueBytesStatus.AddressSpaceMismatch)]
    public void WrongBindingReturnsNoBytes(string slot, string space, AuthoringIssueBytesStatus expected)
    {
        AuthoringSessionState session = IssueSession(ExperienceIds.StandardMerge, [1, 2, 3]);
        AuthoringIssueBytes result = session.GetIssueBytes(IssueIdentity(session.CurrentSnapshot!), new(space, slot));
        Assert.Equal(expected, result.Status);
        Assert.True(result.Bytes.IsEmpty);
    }

    /// <summary>Every issue scope component rejects a stale or foreign request.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void ForeignIssueScopeReturnsNoBytes(int component)
    {
        AuthoringSessionState session = IssueSession(ExperienceIds.StandardMerge, [1, 2, 3]);
        CompositionIssueSnapshotIdentity identity = IssueIdentity(session.CurrentSnapshot!);
        identity = component switch
        {
            0 => identity with { Revision = identity.Revision.Next() },
            1 => identity with { WorkflowId = ExperienceIds.AbMerge },
            2 => identity with { RouteId = "foreign-route" },
            3 => identity with { Publication = new ResolutionToken("foreign-publication") },
            4 => identity with { Stage = CompositionIssueStage.Preview },
            _ => identity with { RunId = "old-run" },
        };
        AuthoringIssueBytes result = session.GetIssueBytes(identity, new(SourceSpace, SourceSlot));
        Assert.Equal(AuthoringIssueBytesStatus.StaleSession, result.Status);
        Assert.True(result.Bytes.IsEmpty);
    }

    /// <summary>Changing selection revokes old bytes even if a caller keeps the old identity.</summary>
    [Fact]
    public void ChangedSelectionAndMissingInspectionReturnNoBytes()
    {
        AuthoringSessionState session = IssueSession(ExperienceIds.StandardMerge, [1, 2, 3]);
        CompositionIssueSnapshotIdentity old = IssueIdentity(session.CurrentSnapshot!);
        Assert.True(session.SetSlotFile(SourceSlot, "different.bin", null).Succeeded);
        Assert.Equal(AuthoringIssueBytesStatus.StaleSession, session.GetIssueBytes(old, new(SourceSpace, SourceSlot)).Status);
        Assert.Equal(AuthoringIssueBytesStatus.BytesUnavailable,
            session.GetIssueBytes(IssueIdentity(session.CurrentSnapshot!), new(SourceSpace, SourceSlot)).Status);
    }

    /// <summary>Extension errors retain diagnostic captures without accepting a file identity.</summary>
    [Fact]
    public void ExtensionErrorCaptureSurvivesObservationRebinding()
    {
        AuthoringSessionState session = IssueSession(ExperienceIds.StandardMerge, [1, 2, 3], "source.txt");
        ActiveSessionSnapshot snapshot = session.CurrentSnapshot!;
        AuthoringInputSlotStatus status = Assert.Single(snapshot.InputSlotStatuses);
        Assert.Null(status.FileStamp);
        Assert.Null(status.AcceptedBytes);
        Assert.NotNull(status.WithTpSvnObservations([]).DiagnosticSource);
        Assert.Equal([1, 2, 3],
            session.GetIssueBytes(IssueIdentity(snapshot), new(SourceSpace, SourceSlot)).Bytes.ToArray());
    }

    /// <summary>Planned output coordinates cannot cause Preview or substitute input bytes.</summary>
    [Fact]
    public void OutputRangeReturnsNoOutputBytesWithoutChangingSession()
    {
        AuthoringSessionState session = IssueSession(ExperienceIds.StandardMerge, [1, 2, 3]);
        ActiveSessionSnapshot snapshot = session.CurrentSnapshot!;
        CompositionIssueLocation location = new("output-image", outputRange: new ByteRange(0, 4));
        AuthoringIssueBytes result = session.GetIssueBytes(IssueIdentity(snapshot), location);
        Assert.Equal(AuthoringIssueBytesStatus.NoOutputBytes, result.Status);
        Assert.Same(location, result.Location);
        Assert.True(result.Bytes.IsEmpty);
        Assert.Same(snapshot, session.CurrentSnapshot);
    }

    /// <summary>Each Reference bank keeps its local coordinates and owner-captured bytes.</summary>
    [Theory]
    [InlineData("a-bank")]
    [InlineData("b-bank")]
    public void BankLocalWarningUsesObservationBytes(string bank)
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.CtrlRamReplace);
        AuthoringCapabilityCatalogSnapshot catalog = AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(capability);
        AuthoringSessionState session = new(ExperienceIds.CtrlRamReplace);
        Assert.True(session.Activate(catalog).Succeeded);
        CompiledInputSpaceBinding binding = Assert.Single(capability.CompiledComposition.V2Details.InputContract.SpaceBindings,
            item => item.AddressSpaceId == "reference-base");
        AuthoringSlotInspectionStartResult started = session.BeginSlotFileInspection(binding.SlotId, "reference.bin");
        ByteRange range = new(2, 4);
        TpSvnObservation observation = new("tp-svn", new FirmwareAddressedRange(TpSpace, range), [1, 2, 3, 4]);
        AuthoringInputSlotStatus status = AuthoringInputSlotInspectionService.Inspect(capability,
            started.Snapshot!.AuthoringRevision, ReadySelection() with { SlotId = binding.SlotId }, binding.AddressSpaceId,
            new byte[8], "reference.bin").WithTpSvnObservations([new(bank, observation)]);
        Assert.True(session.TryCompleteSlotFileInspectionBatch(catalog, [started.Lease!],
            new Dictionary<string, AuthoringInputSlotStatus>(StringComparer.Ordinal) { [binding.SlotId] = status }).Succeeded);
        CompositionIssueLocation location = new(TpSpace, binding.SlotId, sourceRange: range, regionId: bank);
        AuthoringIssueBytes result = session.GetIssueBytes(IssueIdentity(session.CurrentSnapshot!), location);
        Assert.Equal(AuthoringIssueBytesStatus.Available, result.Status);
        Assert.Equal(range, result.AvailableRange);
        Assert.Equal(observation.RawBytes.ToArray(), result.Bytes.ToArray());
        Assert.Equal(status.FileStamp, result.FileStamp);
    }

    private static AuthoringSessionState IssueSession(string workflowId, byte[]? source, string path = "source.bin")
    {
        CompiledValidationRequirement warning = CompiledValidationRequirements.RejectUniformInputRanges(
            "plausibility", CompiledValidationSeverity.Warning, "UNIFORM_WARNING", SourceSpace, [new ByteRange(0, 2)]);
        ResolvedCapability capability = CreateCapability(workflowId, validationRequirement: warning);
        CompiledAuthoringWorkflowService service = new(new FixedCapabilityResolver(capability, prerequisiteSlotId: null));
        AuthoringSessionState session = new(workflowId);
        CompiledAuthoringSessionPreparation prepared = service.PrepareExactSession("NT-HEADLESS", session,
            [.. capability.CompiledComposition.V2Details.InputContract.SpaceBindings.Select(binding =>
                new CompiledAuthoringSelectedInput(binding.SlotId, path, binding.AddressSpaceId == SourceSpace
                    ? source is null ? (ReadOnlyMemory<byte>?)null : new ReadOnlyMemory<byte>(source)
                    : new ReadOnlyMemory<byte>(new byte[8])))]);
        Assert.Null(prepared.SessionIssue);
        Assert.NotNull(prepared.Snapshot);
        return session;
    }

    private static CompositionIssueSnapshotIdentity IssueIdentity(ActiveSessionSnapshot snapshot)
    {
        return new(snapshot.WorkflowId, snapshot.SelectedRouteId, snapshot.AuthoringRevision,
            snapshot.ResolutionToken, CompositionIssueStage.Authoring);
    }
}
