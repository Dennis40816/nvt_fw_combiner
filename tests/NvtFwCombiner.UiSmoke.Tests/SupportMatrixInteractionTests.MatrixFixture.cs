using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.ReportControlTestHost;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class SupportMatrixInteractionTests
{
    private static CanonicalSupportMatrixQueryResult PlainMatrixResult()
    {
        CanonicalSupportMatrixRow[] rows =
        [
            MatrixRoute("NT51929", ExperienceIds.StandardMerge, CapabilityEvidenceStatus.DirectGolden),
            MatrixRoute("NT51929", ExperienceIds.CtrlRamReplace, CapabilityEvidenceStatus.SyntheticOracle),
            MatrixRoute("NT51929", ExperienceIds.GeneralMerge, CapabilityEvidenceStatus.ContractOnly),
            MatrixRoute("NT51929", ExperienceIds.GeneralReplace, CapabilityEvidenceStatus.ApprovedAlias),
            MatrixRoute("NT51929", ExperienceIds.GeneralReplace, CapabilityEvidenceStatus.Missing, false),
            MatrixRoute("NT51950", ExperienceIds.StandardMerge, CapabilityEvidenceStatus.DirectGolden),
            MatrixRoute("NT51950", ExperienceIds.StandardMerge, CapabilityEvidenceStatus.Missing),
            MatrixRoute("NT51950", ExperienceIds.GeneralMerge, CapabilityEvidenceStatus.Missing, false),
            MatrixRoute("NT51951", ExperienceIds.StandardMerge, CapabilityEvidenceStatus.DirectGolden, false),
        ];
        return new CanonicalSupportMatrixQueryResult(
            CanonicalSupportMatrixCatalogState.Current, MatrixSnapshot(rows));
    }

    private static CanonicalSupportMatrixSnapshot MatrixSnapshot(CanonicalSupportMatrixRow[] rows)
    {
        CanonicalSupportMatrixRow[] authorable = [.. rows.Where(static row =>
            row.Authoring.Value == CapabilityAuthoringAvailability.Available)];
        return new CanonicalSupportMatrixSnapshot(
            "test-catalog", "catalog-version", new string('f', 64), new ResolutionToken("test-resolution:1"), rows,
            new CapabilityCatalogSummary(
                authorable.Select(static row => row.Identity.IcId).Distinct().Count(),
                authorable.Where(static row => row.Identity.WorkflowId == ExperienceIds.StandardMerge)
                    .Select(static row => row.Identity.IcId).Distinct().Count(),
                authorable.Where(static row => row.Identity.WorkflowId == ExperienceIds.CtrlRamReplace)
                    .Select(static row => row.Identity.IcId).Distinct().Count()));
    }

    private static CanonicalSupportMatrixRow MatrixRoute(
        string ic, string workflow, CapabilityEvidenceStatus evidence, bool authorable = true)
    {
        string mapVariant = $"{ic}-{workflow}-{evidence}".ToLowerInvariant();
        var identity = new CapabilityRouteIdentity(ic, workflow, "selector-free", mapVariant);
        string fingerprint = new('a', 64);
        PinnedCapabilityDecision<T> Decision<T>(T value, string id) where T : struct, Enum
        {
            return new PinnedCapabilityDecision<T>(
                $"policy-id-{id}", identity.RouteId, fingerprint, value, $"source-reference-{id}");
        }

        return new CanonicalSupportMatrixRow(identity, fingerprint,
            Decision(authorable ? CapabilityAuthoringAvailability.Available : CapabilityAuthoringAvailability.Unavailable, "authoring"),
            Decision(CapabilityPublicationStatus.Candidate, "publication"),
            Decision(evidence, "evidence"),
            authorable ? CanonicalSupportMatrixExecutionState.RequiresAuthoringCompilation : CanonicalSupportMatrixExecutionState.Unavailable,
            authorable ? [] : [new CanonicalSupportMatrixBlocker(
                CanonicalSupportMatrixBlockerKind.AuthoringUnavailable,
                CapabilityCatalogIssueCodes.AuthoringUnavailable, "source-reference-blocker")]);
    }

    private static async Task<PresentationHostServices> CreateMatrixServicesAsync(
        TempWorkspace workspace, CanonicalSupportMatrixQueryResult result)
    {
        PresentationHostServices services = await CreateServicesAsync(workspace);
        return new PresentationHostServices(services.Composition, services.FileReveal, new MatrixQuery(result),
            services.SystemInformation, services.SystemDiagnosticsExporter, services.RawBinaryEditorFileSessions,
            services.CanonicalCatalogLoader, services.ExternalEnvironmentLoader, services.LocalFiles, services.LocalStateDirectory);
    }

    private sealed class MatrixQuery(CanonicalSupportMatrixQueryResult result) : ICanonicalSupportMatrixQuery
    {
        public CanonicalSupportMatrixQueryResult Query()
        {
            return result;
        }
    }
}
