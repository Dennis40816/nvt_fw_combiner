using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// What a Standard Merge map selection needs first, on published profiles with synthetic inputs: nothing
/// (NT51927), the DP length (NT51928BT), DP content (NT51950), or TP content (NT51925).
/// </summary>
public sealed class StandardMergeCompilationPrerequisiteTests
{
    private const string Dp = CompositionAddressSpaceIds.DpInput;
    private const string Tp = CompositionAddressSpaceIds.TpInput;
    private const int UnsupportedLength = 0x12345;

    private static IStandardMergeAuthoring Owner => BootstrapTestHost.Services.StandardMergeAuthoring;

    /// <summary>With nothing selected, only a route without a prerequisite is already compiled.</summary>
    [Theory]
    [InlineData("NT51927", null)]
    [InlineData("NT51928BT", Dp)]
    [InlineData("NT51950", Dp)]
    [InlineData("NT51925", Tp)]
    public void EmptyPickerNamesTheInputThatDecidesTheMap(string icId, string? prerequisiteSlotId)
    {
        CompiledAuthoringSelectionSnapshot picker = Pick(icId, [], []);

        Assert.Empty(picker.Issues);
        Assert.Equal(prerequisiteSlotId is null, Assert.Single(picker.Catalog.Routes).ExactCapability is not null);
        Assert.Equal(prerequisiteSlotId is null, Assert.Single(picker.Catalog.Routes).CompilationFingerprint is not null);
        Assert.All(picker.Slots, slot =>
        {
            if (prerequisiteSlotId is null || slot.SlotId == prerequisiteSlotId)
            {
                Assert.Equal(ResolvedChildReadiness.Ready, slot.Readiness);
                Assert.True(slot.CanSelect);
                Assert.Null(slot.NextAction);
            }
            else
            {
                Assert.Equal(ResolvedChildReadiness.PendingInput, slot.Readiness);
                Assert.False(slot.CanSelect);
                Assert.Equal(InputSelectionNextActionKind.LoadArtifactFirst, slot.NextAction!.Kind);
                Assert.Equal(prerequisiteSlotId, slot.NextAction.SubjectId);
            }
        });
    }

    /// <summary>A length-decided map compiles from the accepted DP stamp, without any captured bytes.</summary>
    [Theory]
    [InlineData(0x40000, "nt51928bt-standard-merge-256k")]
    [InlineData(0x80000, "nt51928bt-standard-merge-512k")]
    [InlineData(0x100000, "nt51928bt-standard-merge-1024k")]
    public void LengthDecidedPickerSelectsTheMapFromTheStamp(int length, string map)
    {
        CompiledAuthoringSelectionSnapshot picker = Pick("NT51928BT", [Dp, Tp], [(Dp, Stamp(length))]);

        Assert.Empty(picker.Issues);
        AuthoringCapabilityRoute route = Assert.Single(picker.Catalog.Routes);
        Assert.Equal(map, route.Identity.MapVariant);
        Assert.NotNull(route.ExactCapability);
    }

    /// <summary>Without a prerequisite, no DP length changes the compilation.</summary>
    [Theory]
    [InlineData(0x80000)]
    [InlineData(UnsupportedLength)]
    public void PickerWithoutAPrerequisiteIgnoresTheDpLength(int length)
    {
        CompiledAuthoringSelectionSnapshot empty = Pick("NT51927", [], []);

        CompiledAuthoringSelectionSnapshot picker = Pick("NT51927", [Dp, Tp], [(Dp, Stamp(length))]);

        Assert.Empty(picker.Issues);
        Assert.Equal(
            Assert.Single(empty.Catalog.Routes).CompilationFingerprint,
            Assert.Single(picker.Catalog.Routes).CompilationFingerprint);
    }

    /// <summary>Without a prerequisite, an unreadable DP is reported as that file, after compilation.</summary>
    [Fact]
    public void UnreadableInputWithoutAPrerequisiteIsInspectedAsAnUnreadableFile()
    {
        CompiledAuthoringSessionPreparation prepared = Prepare(
            "NT51927", new AuthoringSessionState(ExperienceIds.StandardMerge),
            (Dp, null), (Tp, new byte[0x40000]));

        Assert.NotNull(Assert.Single(prepared.Selection.Catalog.Routes).ExactCapability);
        CompiledAuthoringInspectionBatch inspection =
            Assert.IsType<CompiledAuthoringInspectionBatch>(prepared.Inspection);
        Assert.Equal(InputArtifactInspectionIssueCodes.SourceUnreadable, inspection.Statuses[Dp].InspectionIssueCode);
        Assert.False(prepared.Succeeded);
    }

    /// <summary>
    /// An absent or unreadable DP leaves session preparation pending with no issue: the next action is the only
    /// guidance, and nothing is compiled or inspected.
    /// </summary>
    [Theory]
    [InlineData("NT51928BT", false)]
    [InlineData("NT51928BT", true)]
    [InlineData("NT51950", false)]
    [InlineData("NT51950", true)]
    public void PreparationWithoutPrerequisiteBytesStaysPending(string icId, bool selectUnreadableDp)
    {
        AuthoringSessionState session = new(ExperienceIds.StandardMerge);
        (string SlotId, byte[]? Bytes) tp = (Tp, new byte[0x40000]);

        CompiledAuthoringSessionPreparation prepared = selectUnreadableDp
            ? Prepare(icId, session, (Dp, null), tp)
            : Prepare(icId, session, tp);

        Assert.False(prepared.Succeeded);
        Assert.Null(prepared.Inspection);
        Assert.Null(prepared.SessionIssue);
        Assert.Empty(prepared.Issues);
        Assert.Null(session.CurrentSnapshot);
        Assert.Null(Assert.Single(prepared.Selection.Catalog.Routes).ExactCapability);
        InputSelectionMemberReadiness pending = prepared.Selection.Slots.Single(static slot => slot.SlotId == Tp);
        Assert.Equal(ResolvedChildReadiness.PendingInput, pending.Readiness);
        Assert.Equal(Dp, pending.NextAction!.SubjectId);
    }

    /// <summary>A DP that selects no map blocks every selected slot with the compiler issue and inspects nothing.</summary>
    [Theory]
    [InlineData("NT51928BT", "standard-merge.dp-length-unsupported")]
    [InlineData("NT51950", "profile.v2.plan.invalid-view")]
    public void UnmatchedDpBlocksTheSelectionWithTheCompilerIssue(string icId, string issueCode)
    {
        AuthoringSessionState session = new(ExperienceIds.StandardMerge);

        CompiledAuthoringSessionPreparation prepared = Prepare(
            icId, session, (Dp, new byte[UnsupportedLength]), (Tp, new byte[0x40000]));

        Assert.False(prepared.Succeeded);
        Assert.Null(prepared.Inspection);
        Assert.Null(session.CurrentSnapshot);
        Assert.Equal(issueCode, Assert.Single(prepared.Issues).Code);
        Assert.Null(Assert.Single(prepared.Selection.Catalog.Routes).ExactCapability);
        Assert.All(prepared.Selection.Slots, slot =>
        {
            Assert.Equal(ResolvedChildReadiness.Blocked, slot.Readiness);
            Assert.Equal(InputSelectionNextActionKind.CorrectSelection, slot.NextAction!.Kind);
            Assert.Equal(issueCode, slot.IssueCode);
        });
    }

    /// <summary>
    /// A changed length-decided stamp is not refused as stale: the picker recompiles from the new length, and the
    /// accepted stamp keeps the accepted capability.
    /// </summary>
    [Fact]
    public void LengthDecidedPickerRecompilesForAChangedStamp()
    {
        byte[] dp = new byte[0x40000];
        AuthoringSessionState session = new(ExperienceIds.StandardMerge);
        CompiledAuthoringSessionPreparation prepared = Prepare("NT51928BT", session, (Dp, dp));
        ResolvedCapability accepted = Assert.IsType<ResolvedCapability>(prepared.Snapshot?.ExactCapability);

        CompiledAuthoringSelectionSnapshot same = Pick(
            "NT51928BT", [Dp], [(Dp, FileStamp.FromBytes(dp))], session);
        CompiledAuthoringSelectionSnapshot changed = Pick(
            "NT51928BT", [Dp], [(Dp, Stamp(0x80000))], session);

        Assert.Same(accepted, Assert.Single(same.Catalog.Routes).ExactCapability);
        Assert.Empty(changed.Issues);
        Assert.Equal("nt51928bt-standard-merge-512k", Assert.Single(changed.Catalog.Routes).Identity.MapVariant);
    }

    /// <summary>
    /// A stamp covers the whole file. The footer length is left out of map selection only when the retained session
    /// has inspected that footer.
    /// </summary>
    [Fact]
    public void LengthDecidedPickerExcludesOnlyAnInspectedFooter()
    {
        byte[] footed = ChecksumFooter.AppendTo(new byte[0x80000]);
        AuthoringSessionState session = new(ExperienceIds.StandardMerge);
        _ = Assert.IsType<ResolvedCapability>(
            Prepare("NT51928BT", session, (Dp, footed)).Snapshot?.ExactCapability);
        (string, FileStamp)[] stamps = [(Dp, FileStamp.FromBytes(footed))];

        CompiledAuthoringSelectionSnapshot uninspected = Pick("NT51928BT", [Dp, Tp], stamps);
        // Adding TP changes the selection, so the accepted capability is not reused and the length decides again.
        CompiledAuthoringSelectionSnapshot inspected = Pick("NT51928BT", [Dp, Tp], stamps, session);

        Assert.Equal("standard-merge.dp-length-unsupported", Assert.Single(uninspected.Issues).Code);
        Assert.Empty(inspected.Issues);
        Assert.Equal("nt51928bt-standard-merge-512k", Assert.Single(inspected.Catalog.Routes).Identity.MapVariant);
    }

    private static FileStamp Stamp(int length)
    {
        return new FileStamp(length, new string('a', 64));
    }

    private static CompiledAuthoringSelectionSnapshot Pick(
        string icId,
        string[] selectedSlotIds,
        (string SlotId, FileStamp Stamp)[] stamps,
        AuthoringSessionState? session = null)
    {
        return Owner.GetAuthoringSnapshot(
            icId,
            selectedSlotIds,
            stamps.ToDictionary(static item => item.SlotId, static item => item.Stamp, StringComparer.Ordinal),
            session?.CurrentAuthoringRevision ?? new AuthoringRevision(1),
            session?.CurrentSnapshot);
    }

    private static CompiledAuthoringSessionPreparation Prepare(
        string icId,
        AuthoringSessionState session,
        params (string SlotId, byte[]? Bytes)[] inputs)
    {
        return Owner.PrepareSession(
            session,
            icId,
            [
                .. inputs.Select(static input => new CompiledAuthoringSelectedInput(
                    input.SlotId,
                    input.SlotId + ".bin",
                    input.Bytes is { } bytes ? new ReadOnlyMemory<byte>(bytes) : (ReadOnlyMemory<byte>?)null)),
            ]);
    }
}
