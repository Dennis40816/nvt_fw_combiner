using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class CtrlRamConfirmationTests
{
    /// <summary>Only a changed draft, newly captured content or a new catalog needs another CtrlRAM compilation.</summary>
    [Fact]
    public async Task ConfirmationAndReadinessReuseOnlyTheCurrentAcceptedCompilation()
    {
        var host = new IsolatedBootstrapTestHost();
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        Assert.True(host.Catalog.Reload(cancellation).Succeeded);
        var adapter = new CountingCtrlRamAuthoringAdapter(new BuiltInCtrlRamAuthoringAdapter(
            CompositionHostServices.CreateBuiltInFirmwareSource(), host.Canonical.Catalog, host.Canonical.Projection));
        var authoring = new CtrlRamAuthoringExperience(adapter, host.Services.ExternalEnvironment,
            new FirmwareArtifactClassificationResolver(host.Canonical.Catalog, host.Services.Compiler));
        (Dictionary<string, string> paths, Dictionary<string, byte[]> bytes) =
            Nt51925CtrlRamCountTests.Inputs(Nt51925CtrlRamCountTests.CreateReference(2, 1, 0x40000));
        var session = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot accepted = InspectAndAdopt(authoring, session, "1", paths, bytes);
        Assert.Equal(1, adapter.ResolveCalls);

        async Task ConfirmUnchangedAsync(AuthoringSessionState state, ActiveSessionSnapshot expected, string number,
            CtrlRamAuthoringDraftState? draft = null)
        {
            int before = adapter.ResolveCalls;
            CtrlRamAuthoringTransitionResult result =
                authoring.TransitionFirmwareVersionCompilation(state.Fork(), Ic, number, paths, draft);
            Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Issues));
            Assert.Same(expected, result.Session);
            Assert.NotNull(await authoring.GetActionReadinessAsync(Ic, number, paths, expected, cancellation));
            Assert.Equal(0, adapter.ResolveCalls - before);
        }

        await ConfirmUnchangedAsync(session, accepted, "1");
        int calls = adapter.ResolveCalls;
        AuthoringSessionState candidate = session.Fork();
        CtrlRamAuthoringTransitionResult edited = authoring.TransitionFirmwareVersionCompilation(
            candidate, Ic, "1", paths, new CtrlRamFirmwareVersionDraftState(0x27, 0x04));
        Assert.True(edited.Succeeded, CompositionExecutionTestSupport.FormatIssues(edited.Issues));
        Assert.True(adapter.ResolveCalls > calls);
        ActiveSessionSnapshot versioned = Assert.IsType<ActiveSessionSnapshot>(edited.Session);
        Assert.NotEqual(accepted.CompilationFingerprint, versioned.CompilationFingerprint);
        await ConfirmUnchangedAsync(candidate, versioned, "1", new CtrlRamFirmwareVersionDraftState(0x27, 0x04));

        calls = adapter.ResolveCalls;
        bytes[CompositionSlotIds.ReplaceBase][0x100] ^= 1;
        accepted = InspectAndAdopt(authoring, session, "1", paths, bytes);
        Assert.True(adapter.ResolveCalls > calls);
        await ConfirmUnchangedAsync(session, accepted, "1");

        calls = adapter.ResolveCalls;
        bytes[Vn][0] ^= 1;
        accepted = InspectAndAdopt(authoring, session, "1", paths, bytes);
        Assert.True(adapter.ResolveCalls > calls);
        await ConfirmUnchangedAsync(session, accepted, "1");

        Assert.True(host.Catalog.Reload(cancellation).Succeeded);
        Assert.Null(await authoring.GetActionReadinessAsync(Ic, "1", paths, accepted, cancellation));
        Assert.False(authoring.TransitionFirmwareVersionCompilation(session, Ic, "1", paths, null).Succeeded);
        Assert.Same(accepted, session.CurrentSnapshot);
        calls = adapter.ResolveCalls;
        ActiveSessionSnapshot reloaded = InspectAndAdopt(authoring, session, "1", paths, bytes);
        Assert.True(adapter.ResolveCalls > calls);
        Assert.NotEqual(accepted.ResolutionToken, reloaded.ResolutionToken);
        Assert.Equal(accepted.CompilationFingerprint, reloaded.CompilationFingerprint);
        await ConfirmUnchangedAsync(session, reloaded, "1");

        calls = adapter.ResolveCalls;
        ActiveSessionSnapshot single = InspectAndAdopt(authoring, session, "single", paths, bytes);
        Assert.True(adapter.ResolveCalls > calls);
        Assert.Equal(reloaded.CompilationFingerprint, single.CompilationFingerprint);
        await ConfirmUnchangedAsync(session, single, "single");
    }
}
