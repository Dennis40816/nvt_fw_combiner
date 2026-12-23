using System.Runtime.CompilerServices;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.Diagnostics;

/// <summary>Protects the current-session diagnostic lifecycle from report/history coupling.</summary>
public sealed partial class SystemInformationServiceTests
{
    /// <summary>Each diagnostic producer carries its original immutable cause and typed remedy into activity history.</summary>
    [Theory]
    [InlineData(CanonicalSupportMatrixCatalogState.LastKnownGood, ExternalProcessorEnvironmentState.Current,
        false, SystemDiagnosticCodes.CapabilityCatalogLastKnownGood, SystemDiagnosticNextAction.ReviewCatalogAndReload,
        SystemActivitySeverity.Warning)]
    [InlineData(CanonicalSupportMatrixCatalogState.ColdStartBlocked, ExternalProcessorEnvironmentState.Current,
        false, SystemDiagnosticCodes.CapabilityCatalogUnavailable, SystemDiagnosticNextAction.ReviewCatalogAndReload,
        SystemActivitySeverity.Error)]
    [InlineData(CanonicalSupportMatrixCatalogState.Current, ExternalProcessorEnvironmentState.LastKnownGood,
        false, SystemDiagnosticCodes.ExternalProcessorEnvironmentLastKnownGood, SystemDiagnosticNextAction.ReviewExternalToolsAndRefresh,
        SystemActivitySeverity.Warning)]
    [InlineData(CanonicalSupportMatrixCatalogState.Current, ExternalProcessorEnvironmentState.Unavailable,
        false, SystemDiagnosticCodes.ExternalProcessorEnvironmentUnavailable, SystemDiagnosticNextAction.ReviewExternalToolsAndRefresh,
        SystemActivitySeverity.Warning)]
    [InlineData(CanonicalSupportMatrixCatalogState.Current, ExternalProcessorEnvironmentState.Current,
        true, SystemDiagnosticCodes.PrebuiltCatalogUnused, SystemDiagnosticNextAction.RepairPackageAndRestart,
        SystemActivitySeverity.Warning)]
    public void ActivatedDiagnosticCarriesItsCauseAndTypedNextAction(
        CanonicalSupportMatrixCatalogState catalogState,
        ExternalProcessorEnvironmentState externalState,
        bool useJsonAdmission,
        string expectedCode,
        SystemDiagnosticNextAction expectedNextAction,
        SystemActivitySeverity expectedSeverity)
    {
        StubCatalog catalog = new(Result(catalogState,
            catalogState == CanonicalSupportMatrixCatalogState.ColdStartBlocked ? null : Matrix()),
            Result(CanonicalSupportMatrixCatalogState.Current, Matrix()));
        StubExternalEnvironmentLoader environment = new(externalState);
        StubAdmissionStatus admission = new()
        {
            Current = useJsonAdmission
                ? new BuiltInProfileAdmission(BuiltInProfileAdmissionSource.Json,
                    BuiltInProfileAdmissionRejectionReason.Missing)
                : null,
        };
        SystemInformationService service = new(
            "test", catalog, catalog, environment, new StubRuntimeProbe(), new StubClock(),
            admissionStatus: admission);

        ActionableSystemDiagnostic diagnostic = Assert.Single(service.Current.ActiveDiagnostics);
        SystemActivityEntry activated = Assert.Single(service.Activity,
            static activity => activity.Code == SystemActivityCodes.DiagnosticActivated);

        Assert.Equal(expectedCode, diagnostic.Code);
        Assert.Equal(expectedNextAction, diagnostic.NextAction);
        ActionableSystemDiagnostic activityDiagnostic = Assert.IsType<ActionableSystemDiagnostic>(activated.Diagnostic);
        Assert.Same(diagnostic, activityDiagnostic);
        Assert.Equal(expectedCode, activityDiagnostic.Code);
        Assert.Equal(expectedNextAction, activityDiagnostic.NextAction);
        Assert.Equal(expectedCode, activated.SubjectId);
        Assert.Null(activated.ContextId);
        Assert.Equal(SystemActivityImportance.Important, activated.Importance);
        Assert.Equal(SystemActivityCategory.Diagnostics, activated.Category);
        Assert.Equal(expectedSeverity, activated.Severity);
        Assert.Same(diagnostic, Assert.Single(service.CreateBundle().Activities,
            static activity => activity.Code == SystemActivityCodes.DiagnosticActivated).Diagnostic);

        _ = service.Refresh(reloadCatalog: false, TestContext.Current.CancellationToken);

        Assert.Same(activated, Assert.Single(service.Activity,
            static activity => activity.Code == SystemActivityCodes.DiagnosticActivated));
        Assert.Same(diagnostic, activated.Diagnostic);
        ActionableSystemDiagnostic previousDiagnostic = Assert.Single(service.Current.ActiveDiagnostics);
        environment.Current = environment.Current with { State = ExternalProcessorEnvironmentState.Current };
        admission.Current = null;

        _ = service.Refresh(reloadCatalog: true, TestContext.Current.CancellationToken);
        SystemActivityEntry resolved = Assert.Single(service.Activity,
            static activity => activity.Code == SystemActivityCodes.DiagnosticResolved);

        // Before this change resolutions contain only a code, so all snapshot assertions fail.
        Assert.Same(previousDiagnostic, resolved.Diagnostic);
        Assert.Equal(activated.Diagnostic, resolved.Diagnostic);
        Assert.Equal(activated.Diagnostic, Assert.Single(service.CreateBundle().Activities,
            static activity => activity.Code == SystemActivityCodes.DiagnosticResolved).Diagnostic);
        // These lifecycle and severity guards already pass; presentation must not change them.
        Assert.Equal(expectedCode, resolved.SubjectId);
        Assert.Equal(SystemActivityImportance.Important, resolved.Importance);
        Assert.Equal(SystemActivitySeverity.Success, resolved.Severity);
        Assert.Empty(service.Current.ActiveDiagnostics);
        Assert.False(service.Current.IsBuildBlocked);
        _ = service.Refresh(reloadCatalog: false, TestContext.Current.CancellationToken);
        Assert.Same(resolved, Assert.Single(service.Activity,
            static activity => activity.Code == SystemActivityCodes.DiagnosticResolved));
        Assert.Same(diagnostic, activated.Diagnostic);
    }

    /// <summary>Simultaneous diagnostic activations retain ordinal code ordering and their original snapshot owners.</summary>
    [Fact]
    public void SimultaneousDiagnosticActivationsRetainOrderingAndSnapshots()
    {
        StubCatalog catalog = new(Result(CanonicalSupportMatrixCatalogState.ColdStartBlocked));
        SystemInformationService service = new(
            "test", catalog, catalog,
            new StubExternalEnvironmentLoader(ExternalProcessorEnvironmentState.Unavailable),
            new StubRuntimeProbe(), new StubClock(),
            admissionStatus: new StubAdmissionStatus
            {
                Current = new BuiltInProfileAdmission(BuiltInProfileAdmissionSource.Json,
                    BuiltInProfileAdmissionRejectionReason.Missing),
            });

        SystemActivityEntry[] activated = [.. service.Activity.Where(
            static activity => activity.Code == SystemActivityCodes.DiagnosticActivated)];

        Assert.Equal([
            SystemDiagnosticCodes.PrebuiltCatalogUnused,
            SystemDiagnosticCodes.CapabilityCatalogUnavailable,
            SystemDiagnosticCodes.ExternalProcessorEnvironmentUnavailable,
        ], activated.Select(static activity => activity.SubjectId));
        Assert.Equal([2L, 3L, 4L], activated.Select(static activity => activity.Sequence));
        Assert.All(activated, activity => Assert.Contains(
            service.Current.ActiveDiagnostics, diagnostic => ReferenceEquals(diagnostic, activity.Diagnostic)));
    }

    /// <summary>Source observation never reloads and repeated refresh retains exactly one warning activation.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AdmissionObservationIsPassiveAndFallbackWarningIsDeduplicated(bool blocked)
    {
        var status = new StubAdmissionStatus();
        var catalog = new StubCatalog(Result(blocked ? CanonicalSupportMatrixCatalogState.ColdStartBlocked :
            CanonicalSupportMatrixCatalogState.Current, blocked ? null : Matrix()));
        var service = new SystemInformationService("test", catalog, catalog,
            new StubExternalEnvironmentLoader(), new StubRuntimeProbe(), new StubClock(), admissionStatus: status);
        Assert.Null(service.BuiltInProfileAdmission);
        Assert.DoesNotContain(service.Current.ActiveDiagnostics, d => d.Code == SystemDiagnosticCodes.PrebuiltCatalogUnused);
        status.Current = new(BuiltInProfileAdmissionSource.Json, BuiltInProfileAdmissionRejectionReason.Missing);
        Assert.Same(status.Current, service.BuiltInProfileAdmission);
        Assert.Null(service.Current.BuiltInProfileAdmission);
        for (int i = 0; i < 3; i++)
        {
            SystemInformationSnapshot snapshot = service.Refresh(reloadCatalog: i == 2, TestContext.Current.CancellationToken);
            Assert.Same(status.Current, snapshot.BuiltInProfileAdmission);
            ActionableSystemDiagnostic warning = Assert.Single(snapshot.ActiveDiagnostics, d => d.Code == SystemDiagnosticCodes.PrebuiltCatalogUnused);
            Assert.Equal(SystemDiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal(SystemDiagnosticCategory.CapabilityCatalog, warning.Category);
            Assert.Contains("restart", warning.Action, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(blocked, snapshot.IsBuildBlocked);
        }
        _ = Assert.Single(service.Activity, a => a.Code == SystemActivityCodes.DiagnosticActivated &&
            a.SubjectId == SystemDiagnosticCodes.PrebuiltCatalogUnused);
        Assert.Equal(1, catalog.ReloadCount);
    }

    /// <summary>Closed source and reason facts cannot render arbitrary diagnostics.</summary>
    [Fact]
    public void AcceptedAdmissionHasNoWarningAndClosedTokensRejectInvalidFacts()
    {
        var fact = new BuiltInProfileAdmission(BuiltInProfileAdmissionSource.Prebuilt);
        var catalog = new StubCatalog(Result(CanonicalSupportMatrixCatalogState.Current, Matrix()));
        var service = new SystemInformationService("test", catalog, catalog,
            new StubExternalEnvironmentLoader(), new StubRuntimeProbe(), new StubClock(),
            admissionStatus: new StubAdmissionStatus { Current = fact });
        Assert.Same(fact, service.Current.BuiltInProfileAdmission);
        Assert.Empty(service.Current.ActiveDiagnostics);
        Assert.Equal("prebuilt", fact.SourceToken);
        Assert.Null(fact.RejectionCode);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new BuiltInProfileAdmission((BuiltInProfileAdmissionSource)99));
        _ = Assert.Throws<ArgumentException>(() => new BuiltInProfileAdmission(BuiltInProfileAdmissionSource.Prebuilt,
            BuiltInProfileAdmissionRejectionReason.Format));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new BuiltInProfileAdmission(BuiltInProfileAdmissionSource.Json,
            (BuiltInProfileAdmissionRejectionReason)99));
        Assert.Equal(["missing", "file-access", "file-bound", "format", "body-integrity", "trust-index-mismatch",
            "bundle-set-mismatch", "manifest-set-mismatch", "manifest-admission", "document-set-mismatch",
            "document-integrity", "entry-limits"], Enum.GetValues<BuiltInProfileAdmissionRejectionReason>()
                .Select(reason => new BuiltInProfileAdmission(BuiltInProfileAdmissionSource.Json, reason).RejectionCode));
    }

    private sealed class StubAdmissionStatus : IBuiltInProfileAdmissionStatus
    {
        public BuiltInProfileAdmission? Current { get; set; }
    }

    /// <summary>A cold catalog owns one global blocker that disappears after a successful refresh.</summary>
    [Fact]
    public void ColdCatalogBlocksBuildAndResolutionClearsTheActiveBadge()
    {
        StubCatalog catalog = new(
            Result(CanonicalSupportMatrixCatalogState.ColdStartBlocked),
            Result(CanonicalSupportMatrixCatalogState.Current, Matrix()));
        SystemInformationService service = CreateService(catalog, activityLimit: 8);

        Assert.True(service.Current.IsBuildBlocked);
        Assert.Equal(SystemDiagnosticCodes.CapabilityCatalogUnavailable,
            Assert.Single(service.Current.ActiveDiagnostics).Code);
        ActionableSystemDiagnostic activatedDiagnostic = Assert.Single(service.Current.ActiveDiagnostics);

        SystemInformationSnapshot refreshed = service.Refresh(
            reloadCatalog: true,
            TestContext.Current.CancellationToken);

        Assert.False(refreshed.IsBuildBlocked);
        Assert.Empty(refreshed.ActiveDiagnostics);
        Assert.Equal(1, catalog.ReloadCount);
        Assert.Contains(service.CreateBundle().Activities, activity =>
            activity.Code == SystemActivityCodes.DiagnosticResolved &&
            activity.SubjectId == SystemDiagnosticCodes.CapabilityCatalogUnavailable);
        Assert.Same(activatedDiagnostic, Assert.Single(service.Activity,
            static activity => activity.Code == SystemActivityCodes.DiagnosticActivated).Diagnostic);
        Assert.Equal(SystemDiagnosticNextAction.ReviewCatalogAndReload, activatedDiagnostic.NextAction);
        // Previously the resolved entry discarded this diagnostic.
        Assert.Same(activatedDiagnostic, Assert.Single(service.Activity,
            static activity => activity.Code == SystemActivityCodes.DiagnosticResolved).Diagnostic);
    }

    /// <summary>A failed reload identifies LKG without disabling execution through the retained publication.</summary>
    [Fact]
    public void LastKnownGoodIsWarningAndRetainsSafeCatalogIdentity()
    {
        SystemInformationService service = CreateService(new StubCatalog(Result(
            CanonicalSupportMatrixCatalogState.LastKnownGood,
            Matrix(),
            new CapabilityCatalogIssue("catalog.invalid", "private/path/catalog.json", null))));

        ActionableSystemDiagnostic warning = Assert.Single(service.Current.ActiveDiagnostics);

        Assert.Equal(SystemDiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(SystemDiagnosticCategory.CapabilityCatalog, warning.Category);
        Assert.False(service.Current.IsBuildBlocked);
        Assert.Equal("1.5.0", service.Current.CatalogVersion);
        Assert.Equal(["catalog.invalid"], service.Current.CatalogIssueCodes);
        Assert.DoesNotContain("private/path", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>An explicit failed reload keeps and clearly identifies the prior coherent publication.</summary>
    [Fact]
    public void FailedExplicitReloadPublishesLastKnownGoodWarning()
    {
        CanonicalSupportMatrixSnapshot matrix = Matrix();
        StubCatalog catalog = new(
            Result(CanonicalSupportMatrixCatalogState.Current, matrix),
            Result(
                CanonicalSupportMatrixCatalogState.LastKnownGood,
                matrix,
                new CapabilityCatalogIssue("catalog.reload.failed", "private detail", null)));
        SystemInformationService service = CreateService(catalog);

        SystemInformationSnapshot result = service.Refresh(
            reloadCatalog: true,
            TestContext.Current.CancellationToken);

        Assert.Equal(CanonicalSupportMatrixCatalogState.LastKnownGood, result.CatalogState);
        Assert.Equal("1.5.0", result.CatalogVersion);
        Assert.Equal(
            SystemDiagnosticCodes.CapabilityCatalogLastKnownGood,
            Assert.Single(result.ActiveDiagnostics).Code);
        Assert.False(result.IsBuildBlocked);
    }

    /// <summary>External unavailable/LKG state is actionable but only route-specific readiness blocks execution.</summary>
    [Fact]
    public void ExternalEnvironmentFailuresRemainNonGlobalWarnings()
    {
        foreach ((ExternalProcessorEnvironmentState state, string code) in new[]
                 {
                     (ExternalProcessorEnvironmentState.Unavailable,
                         SystemDiagnosticCodes.ExternalProcessorEnvironmentUnavailable),
                     (ExternalProcessorEnvironmentState.LastKnownGood,
                         SystemDiagnosticCodes.ExternalProcessorEnvironmentLastKnownGood),
                 })
        {
            var catalog = new StubCatalog(Result(
                CanonicalSupportMatrixCatalogState.Current,
                Matrix()));
            SystemInformationService service = CreateService(catalog, externalState: state);

            ActionableSystemDiagnostic warning = Assert.Single(service.Current.ActiveDiagnostics);
            Assert.Equal(code, warning.Code);
            Assert.Equal(SystemDiagnosticCategory.ExternalProcessorEnvironment, warning.Category);
            Assert.Equal(SystemDiagnosticSeverity.Warning, warning.Severity);
            Assert.False(service.Current.IsBuildBlocked);
        }
    }

    /// <summary>A slow source reload never holds the current-snapshot reader lock.</summary>
    [Fact]
    public async Task CurrentRemainsReadableWhileCatalogReloadIsBlocked()
    {
        var catalog = new BlockingReloadCatalog();
        SystemInformationService service = new(
            "0.10.3-test",
            catalog,
            catalog,
            new StubExternalEnvironmentLoader(),
            new StubRuntimeProbe(),
            new StubClock());
        Task<SystemInformationSnapshot> refresh = Task.Run(() => service.Refresh(
            reloadCatalog: true,
            TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);

        try
        {
            await catalog.ReloadEntered.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);
            Task<SystemInformationSnapshot> read = Task.Run(
                () => service.Current,
                TestContext.Current.CancellationToken);
            Task completed = await Task.WhenAny(
                read,
                Task.Delay(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken));
            Assert.Same(read, completed);
            Assert.Equal(1, (await read).Generation);
        }
        finally
        {
            catalog.ReleaseReload.SetResult();
        }

        Assert.Equal(2, (await refresh).Generation);
    }

    /// <summary>Activity history is bounded in memory and diagnostic bundles expose no report model.</summary>
    [Fact]
    public void CurrentSessionActivityIsBoundedAndBundleIsReportFree()
    {
        StubCatalog catalog = new(
            Result(CanonicalSupportMatrixCatalogState.ColdStartBlocked),
            Result(CanonicalSupportMatrixCatalogState.Current, Matrix()),
            Result(CanonicalSupportMatrixCatalogState.ColdStartBlocked),
            Result(CanonicalSupportMatrixCatalogState.Current, Matrix()));
        SystemInformationService service = CreateService(catalog, activityLimit: 3);

        _ = service.Refresh(true, TestContext.Current.CancellationToken);
        _ = service.Refresh(true, TestContext.Current.CancellationToken);
        ActionableSystemDiagnostic previousDiagnostic = Assert.Single(service.Current.ActiveDiagnostics);
        _ = service.Refresh(true, TestContext.Current.CancellationToken);
        SystemDiagnosticsBundle bundle = service.CreateBundle();

        // The bounded history has evicted activation, but resolution must still keep its cause.
        Assert.DoesNotContain(bundle.Activities, entry => entry.Code == SystemActivityCodes.DiagnosticActivated);
        Assert.Same(previousDiagnostic, Assert.Single(bundle.Activities,
            entry => entry.Code == SystemActivityCodes.DiagnosticResolved).Diagnostic);

        Assert.Equal(3, bundle.Activities.Count);
        Assert.DoesNotContain(
            typeof(SystemDiagnosticsBundle).GetProperties(),
            property => property.Name.Contains("Transition", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(SystemDiagnosticsBundle.CurrentSchemaVersion, bundle.SchemaVersion);
        Assert.DoesNotContain(
            typeof(SystemDiagnosticsBundle).GetProperties(),
            property => property.Name.Contains("Report", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>User actions share the sole bounded activity owner and remain hidden at default disclosure.</summary>
    [Fact]
    public void UserActivitySupportsImportantAndDebugDisclosureLevels()
    {
        SystemInformationService service = CreateService(new StubCatalog(Result(
            CanonicalSupportMatrixCatalogState.Current,
            Matrix())));

        // Startup was Important before this change; its severity remains Information.
        SystemActivityEntry startup = Assert.Single(service.Activity);
        Assert.Equal(SystemActivityImportance.Debug, startup.Importance);
        Assert.Equal(SystemActivitySeverity.Information, startup.Severity);
        service.RecordActivity(new SystemActivityDraft(
            SystemActivityCodes.UserNavigated,
            SystemActivityImportance.Debug,
            SystemActivityCategory.Navigation,
            SystemActivitySeverity.Information,
            "Merge"));
        service.RecordActivity(new SystemActivityDraft(
            SystemActivityCodes.BuildFailed,
            SystemActivityImportance.Important,
            SystemActivityCategory.Composition,
            SystemActivitySeverity.Error,
            "standard-merge",
            "NT51950"));

        Assert.Contains(service.Activity, activity =>
            activity.Code == SystemActivityCodes.UserNavigated &&
            activity.Importance == SystemActivityImportance.Debug);
        Assert.Contains(service.Activity, activity =>
            activity.Code == SystemActivityCodes.BuildFailed &&
            activity.Importance == SystemActivityImportance.Important);
    }

    /// <summary>Activity tokens reject raw paths before they can enter memory or exported diagnostics.</summary>
    [Theory]
    [InlineData("C:\\private\\firmware.bin")]
    [InlineData("/private/firmware.bin")]
    [InlineData("line\nbreak")]
    public void ActivityRejectsPathOrMultilineTokens(string unsafeToken)
    {
        SystemInformationService service = CreateService(new StubCatalog(Result(
            CanonicalSupportMatrixCatalogState.Current,
            Matrix())));

        _ = Assert.Throws<ArgumentException>(() => service.RecordActivity(new SystemActivityDraft(
            SystemActivityCodes.InputSelected,
            SystemActivityImportance.Debug,
            SystemActivityCategory.Input,
            SystemActivitySeverity.Information,
            unsafeToken)));
    }

    /// <summary>Exported activity cannot contain undefined disclosure, category, or severity values.</summary>
    [Fact]
    public void ActivityRejectsUndefinedClosedVocabularyValues()
    {
        SystemInformationService service = CreateService(new StubCatalog(Result(
            CanonicalSupportMatrixCatalogState.Current,
            Matrix())));
        SystemActivityDraft[] invalid =
        [
            new(
                SystemActivityCodes.UserNavigated,
                (SystemActivityImportance)999,
                SystemActivityCategory.Navigation,
                SystemActivitySeverity.Information),
            new(
                SystemActivityCodes.UserNavigated,
                SystemActivityImportance.Debug,
                (SystemActivityCategory)999,
                SystemActivitySeverity.Information),
            new(
                SystemActivityCodes.UserNavigated,
                SystemActivityImportance.Debug,
                SystemActivityCategory.Navigation,
                (SystemActivitySeverity)999),
        ];

        foreach (SystemActivityDraft activity in invalid)
        {
            _ = Assert.Throws<ArgumentOutOfRangeException>(() => service.RecordActivity(activity));
        }

        Assert.DoesNotContain(service.Activity, activity =>
            activity.Code == SystemActivityCodes.UserNavigated);
    }

    /// <summary>Existing diagnostic and activity constructors retain their optional metadata defaults.</summary>
    [Fact]
    public void ExistingDiagnosticAndActivityCallersKeepTheirDefaults()
    {
        ActionableSystemDiagnostic diagnostic = new(
            "system.test", SystemDiagnosticCategory.CapabilityCatalog,
            SystemDiagnosticSeverity.Warning, "Diagnostic detail.", "Review the source.");
        SystemInformationService service = CreateService(new StubCatalog(Result(
            CanonicalSupportMatrixCatalogState.Current, Matrix())));
        SystemActivityDraft draft = new(
            SystemActivityCodes.UserNavigated, SystemActivityImportance.Debug,
            SystemActivityCategory.Navigation, SystemActivitySeverity.Information, "Merge");

        service.RecordActivity(draft);

        Assert.Equal(SystemDiagnosticNextAction.None, diagnostic.NextAction);
        Assert.Null(draft.Diagnostic);
        Assert.Null(Assert.Single(service.Activity,
            static activity => activity.Code == SystemActivityCodes.UserNavigated).Diagnostic);
    }

    /// <summary>New diagnostic metadata cannot introduce undefined next actions or unsafe cause tokens.</summary>
    [Theory]
    [InlineData("system.test", (SystemDiagnosticNextAction)999)]
    [InlineData("C:\\private\\catalog.json", SystemDiagnosticNextAction.ReviewCatalogAndReload)]
    public void ActivityRejectsInvalidDiagnosticMetadata(string code, SystemDiagnosticNextAction nextAction)
    {
        SystemInformationService service = CreateService(new StubCatalog(Result(
            CanonicalSupportMatrixCatalogState.Current, Matrix())));
        SystemActivityDraft draft = new(
            SystemActivityCodes.DiagnosticActivated, SystemActivityImportance.Important,
            SystemActivityCategory.Diagnostics, SystemActivitySeverity.Warning)
        {
            Diagnostic = new ActionableSystemDiagnostic(
                code, SystemDiagnosticCategory.CapabilityCatalog,
                SystemDiagnosticSeverity.Warning, "Diagnostic detail.", "Review the source.")
            {
                NextAction = nextAction,
            },
        };

        _ = Assert.ThrowsAny<ArgumentException>(() => service.RecordActivity(draft));

        Assert.DoesNotContain(service.Activity,
            static activity => activity.Code == SystemActivityCodes.DiagnosticActivated);
    }

    private static SystemInformationService CreateService(
        StubCatalog catalog,
        int activityLimit = 16,
        ExternalProcessorEnvironmentState externalState = ExternalProcessorEnvironmentState.Current)
    {
        return new SystemInformationService(
            "0.10.3-test",
            catalog,
            catalog,
            new StubExternalEnvironmentLoader(externalState),
            new StubRuntimeProbe(),
            new StubClock(),
            activityLimit);
    }

    private static CanonicalSupportMatrixQueryResult Result(
        CanonicalSupportMatrixCatalogState state,
        CanonicalSupportMatrixSnapshot? matrix = null,
        params CapabilityCatalogIssue[] issues)
    {
        return new CanonicalSupportMatrixQueryResult(state, matrix, issues);
    }

    private static CanonicalSupportMatrixSnapshot Matrix()
    {
        return new CanonicalSupportMatrixSnapshot(
            "canonical-capability-policy",
            "1.5.0",
            new string('a', 64),
            new ResolutionToken("catalog:test"),
            [], new CapabilityCatalogSummary(0, 0, 0));
    }

    private sealed class StubCatalog(params CanonicalSupportMatrixQueryResult[] results) :
        ICanonicalSupportMatrixQuery,
        ICanonicalCapabilityCatalogReloader
    {
        private int _index;

        internal int ReloadCount { get; private set; }

        public CanonicalSupportMatrixQueryResult Query()
        {
            return results[Math.Min(_index, results.Length - 1)];
        }

        public void Reload(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ReloadCount++;
            _index = Math.Min(_index + 1, results.Length - 1);
        }
    }

    private sealed class StubExternalEnvironmentLoader(
        ExternalProcessorEnvironmentState state = ExternalProcessorEnvironmentState.Current) :
        IExternalProcessorEnvironmentLoader
    {
        public ExternalProcessorEnvironmentStatus Current { get; set; } = new(
            state,
            RequestGeneration: 1,
            PublicationGeneration: state == ExternalProcessorEnvironmentState.Unavailable ? 0 : 1,
            ManifestCount: 0,
            Issues: []);

        public async IAsyncEnumerable<ExternalProcessorEnvironmentLoadUpdate> LoadAsync(
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class BlockingReloadCatalog :
        ICanonicalSupportMatrixQuery,
        ICanonicalCapabilityCatalogReloader
    {
        internal TaskCompletionSource ReloadEntered { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        internal TaskCompletionSource ReleaseReload { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public CanonicalSupportMatrixQueryResult Query()
        {
            return Result(CanonicalSupportMatrixCatalogState.Current, Matrix());
        }

        public void Reload(CancellationToken cancellationToken)
        {
            ReloadEntered.SetResult();
            ReleaseReload.Task.Wait(cancellationToken);
        }
    }
}
