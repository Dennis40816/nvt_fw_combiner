using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionRunServiceTests
{
    /// <summary>Distinct owner rule/range identities survive the real input-load and naming transport.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task SameCodeInputFindingsRetainTheirOperationRangeAndDetailPairs(int secondStart)
    {
        CompiledValidationRequirement[] validations =
        [
            CompiledValidationRequirements.RejectUniformInputRanges("first-rule", CompiledValidationSeverity.Warning,
                "input.uniform-placeholder", "input", [new ByteRange(0, 2)]),
            CompiledValidationRequirements.RejectUniformInputRanges("second-rule", CompiledValidationSeverity.Warning,
                "input.uniform-placeholder", "input", [new ByteRange(secondStart, 2)]),
        ];
        CompositionRunRequest request = CreateUniformInputValidationRequest(CompiledValidationSeverity.Warning,
            validations: validations);
        byte[] bytes = [0xFF, 0xFF, 0x00, 0x00];
        CompositionRunService service = new(new FakeArtifactReader(new Dictionary<string, byte[]>
        {
            ["uniform-artifact"] = bytes,
        }), new FakeClock([FirstTimestamp]));
        CompiledInputArtifactInspectionResult inspection = CompiledInputArtifactInspectionService.Inspect(
            request.CompiledComposition, "input", bytes);
        CapabilityRouteIdentity route = new("NT-SYNTHETIC", ExperienceIds.GeneralMerge, "none", "uniform-input");
        ResolutionToken token = new("synthetic-publication");
        AuthoringRevision revision = new(1);
        AuthoringInputSlotStatus slot = new(route, token, revision, request.CompiledComposition.CompilationFingerprint,
            request.CompiledComposition.CompilationFingerprint,
            new InputSelectionMemberReadiness("input-slot", true, ResolvedChildReadiness.Ready, true, null, null),
            "input", AuthoringSlotLifecycle.Warning, null, inspection);
        CompositionIssueSnapshotIdentity identity = new(route.WorkflowId, route.RouteId, revision, token, CompositionIssueStage.Authoring);

        CompositionOutputNamePreview naming = await service.ResolveOutputNameAsync(request, TestContext.Current.CancellationToken);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, new CapabilityActionAvailability([])), [slot], naming: new(identity, naming));

        CompositionIssueLocation firstLocation = new("input", "input-slot", operationId: "first-rule", sourceRange: new ByteRange(0, 2));
        CompositionIssueLocation secondLocation = new("input", "input-slot", operationId: "second-rule", sourceRange: new ByteRange(secondStart, 2));
        CompositionIssueCauseRef firstCause = new(CompositionIssueSource.Input, "input.uniform-placeholder", "input-slot", Location: firstLocation);
        CompositionIssueCauseRef secondCause = firstCause with { Location = secondLocation };
        Assert.Equal([firstCause, secondCause], snapshot.Occurrences.Select(static occurrence => occurrence.OccurrenceId.Cause));
        Assert.Equal([firstLocation, secondLocation], snapshot.Occurrences.SelectMany(static occurrence => occurrence.Locations));
        Assert.Equal(snapshot.Occurrences.Select(static occurrence => occurrence.OccurrenceId), Assert.Single(snapshot.Groups).Members);
        Assert.Collection(snapshot.Occurrences.SelectMany(static occurrence => occurrence.References)
                .Where(static reference => reference.Detail is CompositionIssueNamingDetail),
            reference =>
            {
                Assert.Same(naming.Issues[0], Assert.IsType<CompositionIssueNamingDetail>(reference.Detail).Issue);
                Assert.Equal([firstLocation], reference.Locations);
            },
            reference =>
            {
                Assert.Same(naming.Issues[1], Assert.IsType<CompositionIssueNamingDetail>(reference.Detail).Issue);
                Assert.Equal([secondLocation], reference.Locations);
            });
        Assert.False(slot.BlocksBuild);
        Assert.True(naming.CanUseAutomaticName);
    }

    /// <summary>Length and TP admission failures share one occurrence with the inspected source location.</summary>
    [Theory]
    [InlineData(false, CompositionIssueCodes.InputAddressSpaceLengthMismatch, 0)]
    [InlineData(true, "firmware-config.chip-count-unreadable", 0)]
    [InlineData(false, CompositionIssueCodes.InputSourceViewIncomplete, 1)]
    [InlineData(false, "TEST_INPUT_REQUIRED_PREFIX_MISSING", 2)]
    [InlineData(false, CompositionIssueCodes.InputAddressSpaceLengthMismatch, 3)]
    [InlineData(false, CompositionIssueCodes.InputAddressSpaceLengthMismatch, 4)]
    public async Task OutputNameInputErrorSharesTheInspectedOccurrence(bool tpAdmission, string issueCode, int lengthPolicy)
    {
        CompiledInputArtifactClass artifactClass = tpAdmission ? CompiledInputArtifactClass.TpFirmware : CompiledInputArtifactClass.Auxiliary;
        CompiledInputLengthRequirement? lengthRequirement = lengthPolicy switch
        {
            1 => new CompiledSourceViewCoverageInputLengthRequirement(),
            2 => new CompiledSourceViewCoverageInputLengthRequirement([4], requiredEndExclusive: 4,
                shortInputIssueCode: issueCode,
                unexpectedOuterLengthIssueCode: "TEST_INPUT_OUTER_LENGTH_UNEXPECTED"),
            3 => new CompiledExactResolvedMapCapacityInputLengthRequirement(4),
            _ => null,
        };
        CompositionRunRequest request = CreateUniformInputValidationRequest(CompiledValidationSeverity.Warning, artifactClass,
            inputLengthRequirement: lengthRequirement);
        byte[] bytes = tpAdmission ? [1, 2, 3, 4] : lengthPolicy == 4 ? [1, 2, 3, 4, 5] : [1, 2, 3];
        CompositionRunService service = new(new FakeArtifactReader(new Dictionary<string, byte[]>
        {
            ["uniform-artifact"] = bytes,
        }), new FakeClock([FirstTimestamp]));
        CompiledInputArtifactInspectionResult inspection = CompiledInputArtifactInspectionService.Inspect(request.CompiledComposition, "input", bytes);
        CapabilityRouteIdentity route = new("NT-SYNTHETIC", ExperienceIds.GeneralMerge, "none", "uniform-input");
        ResolutionToken token = new("synthetic-publication");
        AuthoringRevision revision = new(1);
        AuthoringInputSlotStatus slot = new(route, token, revision, request.CompiledComposition.CompilationFingerprint,
            request.CompiledComposition.CompilationFingerprint,
            new InputSelectionMemberReadiness("input-slot", true, ResolvedChildReadiness.Ready, true, null, null),
            "input", AuthoringSlotLifecycle.Error, null, inspection);
        CompositionIssueSnapshotIdentity identity = new(route.WorkflowId, route.RouteId, revision, token, CompositionIssueStage.Authoring);

        CompositionOutputNamePreview naming = await service.ResolveOutputNameAsync(request, TestContext.Current.CancellationToken);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, new CapabilityActionAvailability([])), [slot], naming: new(identity, naming));

        CompositionIssue issue = Assert.Single(naming.Issues);
        Assert.Equal(issueCode, issue.Code);
        Assert.Equal(issueCode, inspection.IssueCode);
        ByteRange? expectedRange = tpAdmission || lengthPolicy == 4 ? null : new ByteRange(0, 4);
        CompositionIssueLocation location = new("input", "input-slot", operationId: expectedRange is null ? "input" : null,
            sourceRange: expectedRange);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Input, issueCode, "input-slot", Location: location);
        CompositionIssueOccurrence[] expected = [new(new CompositionIssueOccurrenceId(identity, cause), CompositionIssueSeverity.Error,
            [new CompositionIssueReference(new CompositionIssueCauseRef(CompositionIssueSource.Input, issueCode, "input-slot"),
                CompositionIssueSeverity.Error, new CompositionIssueInputDetail(inspection, inspection.NextAction), [location]),
                new CompositionIssueReference(new CompositionIssueCauseRef(CompositionIssueSource.OutputNaming, issueCode, "input"),
                    CompositionIssueSeverity.Error, new CompositionIssueNamingDetail(issue), [location])],
            new CompositionIssueSlotTarget("input-slot"))];
        Assert.Equivalent(expected, snapshot.Occurrences, strict: true);
        Assert.Equal([expected[0].OccurrenceId], Assert.Single(snapshot.Groups).Members);
        Assert.Equal(expectedRange, Assert.Single(snapshot.Occurrences).Locations[0].SourceRange);
        Assert.True(slot.BlocksBuild);
        Assert.False(naming.CanUseAutomaticName);
    }

    /// <summary>Real input-load warnings retain the same cause through automatic naming and slot inspection.</summary>
    [Fact]
    public async Task OutputNameInputWarningSharesTheInspectedOccurrence()
    {
        CompositionRunRequest request = CreateUniformInputValidationRequest(CompiledValidationSeverity.Warning);
        byte[] bytes = [0xFF, 0xFF, 0x10, 0x20];
        CompositionRunService service = new(new FakeArtifactReader(new Dictionary<string, byte[]>
        {
            ["uniform-artifact"] = bytes,
        }), new FakeClock([FirstTimestamp]));
        CompiledInputArtifactInspectionResult inspection = CompiledInputArtifactInspectionService.Inspect(request.CompiledComposition, "input", bytes);
        CapabilityRouteIdentity route = new("NT-SYNTHETIC", ExperienceIds.GeneralMerge, "none", "uniform-input");
        ResolutionToken token = new("synthetic-publication");
        AuthoringRevision revision = new(1);
        AuthoringInputSlotStatus slot = new(route, token, revision, request.CompiledComposition.CompilationFingerprint,
            request.CompiledComposition.CompilationFingerprint,
            new InputSelectionMemberReadiness("input-slot", true, ResolvedChildReadiness.Ready, true, null, null),
            "input", AuthoringSlotLifecycle.Warning, null, inspection);
        CompositionIssueSnapshotIdentity identity = new(route.WorkflowId, route.RouteId, revision, token, CompositionIssueStage.Authoring);

        CompositionOutputNamePreview naming = await service.ResolveOutputNameAsync(request, TestContext.Current.CancellationToken);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, new CapabilityActionAvailability([])), [slot], naming: new(identity, naming));

        CompositionIssue issue = Assert.Single(naming.Issues);
        CompositionIssueLocation location = new("input", "input-slot", operationId: "reject-uniform-input", sourceRange: new ByteRange(0, 2));
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Input, "input.uniform-placeholder", "input-slot", Location: location);
        CompositionIssueOccurrence[] expected = [new(new CompositionIssueOccurrenceId(identity, cause), CompositionIssueSeverity.Warning,
            [new CompositionIssueReference(new CompositionIssueCauseRef(CompositionIssueSource.Input, "input.uniform-placeholder", "input-slot"),
                CompositionIssueSeverity.Warning, new CompositionIssueInputDetail(inspection, inspection.NextAction), [location]),
                new CompositionIssueReference(new CompositionIssueCauseRef(CompositionIssueSource.OutputNaming, "input.uniform-placeholder", "reject-uniform-input"),
                    CompositionIssueSeverity.Warning, new CompositionIssueNamingDetail(issue), [location])],
            new CompositionIssueSlotTarget("input-slot"))];
        Assert.Equivalent(expected, snapshot.Occurrences, strict: true);
        Assert.Equal([expected[0].OccurrenceId], Assert.Single(snapshot.Groups).Members);
        Assert.False(slot.BlocksBuild);
        Assert.True(naming.CanUseAutomaticName);
    }

    /// <summary>A blocking uniform-range rule evaluates the same immutable bytes used by execution.</summary>
    [Theory]
    [InlineData(0x00)]
    [InlineData(0xFF)]
    [InlineData(0xA5)]
    public async Task UniformInputRangeErrorBlocksExecutionAndRetainsDeclaredRangeEvidence(int repeatedByte)
    {
        CompositionRunRequest request = CreateUniformInputValidationRequest(
            CompiledValidationSeverity.Error);
        var service = new CompositionRunService(
            new FakeArtifactReader(new Dictionary<string, byte[]>
            {
                ["uniform-artifact"] = [(byte)repeatedByte, (byte)repeatedByte, 0x10, 0x20],
            }),
            new FakeClock([FirstTimestamp, SecondTimestamp]));

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            request, build: false,
            TestContext.Current.CancellationToken));

        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        CompositionIssue issue = Assert.Single(
            result.Report.Issues,
            candidate => candidate.Code == "input.uniform-placeholder");
        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
        InputDiagnosticSummary diagnostic = Assert.Single(result.Report.InputDiagnostics!);
        Assert.Equal(Array.FindIndex([.. result.Report.Issues], candidate => ReferenceEquals(candidate, issue)), diagnostic.IssueIndex);
        Assert.Equal("input-slot", diagnostic.SlotId);
        Assert.Equal("input", diagnostic.Evidence.AddressSpaceId);
        Assert.Equal(new ByteRange(0, 2), diagnostic.Evidence.SourceRange);
        Assert.Equal((byte)repeatedByte, diagnostic.Evidence.RepeatedByte);
        Assert.Null(diagnostic.Evidence.ActualLength);
        Assert.Null(diagnostic.Evidence.RequiredEndExclusive);
        ValidationRunSummary validation = Assert.Single(result.Report.Validations);
        Assert.Equal(CompiledValidationStage.InputLoad, validation.Stage);
        Assert.Equal(ValidationRunStatus.Failed, validation.Status);
    }

    /// <summary>The same generic content rule can remain warning-only without creating another validator.</summary>
    [Fact]
    public async Task UniformInputRangeWarningIsReportedWithoutBlocking()
    {
        CompositionRunRequest request = CreateUniformInputValidationRequest(
            CompiledValidationSeverity.Warning);
        var service = new CompositionRunService(
            new FakeArtifactReader(new Dictionary<string, byte[]>
            {
                ["uniform-artifact"] = [0xFF, 0xFF, 0x10, 0x20],
            }),
            new FakeClock([FirstTimestamp, SecondTimestamp]));

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(
            request, build: false,
            TestContext.Current.CancellationToken));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        CompositionIssue issue = Assert.Single(
            result.Report.Issues,
            candidate => candidate.Code == "input.uniform-placeholder");
        Assert.Equal(CompositionIssueSeverity.Warning, issue.Severity);
        InputDiagnosticSummary diagnostic = Assert.Single(result.Report.InputDiagnostics!);
        Assert.Equal(Array.FindIndex([.. result.Report.Issues], candidate => ReferenceEquals(candidate, issue)), diagnostic.IssueIndex);
        Assert.Equal(new ByteRange(0, 2), diagnostic.Evidence.SourceRange);
        Assert.Equal((byte)0xFF, diagnostic.Evidence.RepeatedByte);
        ValidationRunSummary validation = Assert.Single(result.Report.Validations);
        Assert.Equal(CompiledValidationSeverity.Warning, validation.Severity);
        Assert.Equal(ValidationRunStatus.Failed, validation.Status);
    }

    /// <summary>A retained warning and a passing rule keep their identities and order unless the capture changes.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AcceptedInputLoadResultsFollowTheVerifiedCapture(bool changed)
    {
        CompiledComposition composition = CreateUniformInputValidationRequest(CompiledValidationSeverity.Warning,
            validations:
            [
                CompiledValidationRequirements.RejectUniformInputRanges("first", CompiledValidationSeverity.Warning,
                    "input.uniform-placeholder", "input", [new ByteRange(0, 2)]),
                CompiledValidationRequirements.RejectUniformInputRanges("second", CompiledValidationSeverity.Error,
                    "input.uniform-placeholder", "input", [new ByteRange(2, 2)]),
            ]).CompiledComposition;
        byte[] bytes = [0xFF, 0xFF, 0x10, 0x20];
        CompiledInputArtifactInspectionResult inspection = CompiledInputArtifactInspectionService.Inspect(composition, "input", bytes);
        InputArtifactBinding binding = new("input", "input", "uniform-artifact", "input.bin",
            CompiledInputArtifactClass.Auxiliary, FileStamp.FromBytes(bytes))
        {
            InspectedComposition = composition,
            AcceptedInspection = inspection,
        };
        CompositionRunRequest request = new("accepted-validation", composition, [binding], "uniform.bin");
        if (changed)
        {
            bytes[0] = 0;
        }
        CompositionRunService service = new(new FakeArtifactReader(new Dictionary<string, byte[]>
        {
            ["uniform-artifact"] = bytes,
        }), new FakeClock([FirstTimestamp, SecondTimestamp]));

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: false, TestContext.Current.CancellationToken));

        Assert.Equal(["first", "second"], result.Report.Validations.Select(static rule => rule.RuleId));
        Assert.Null(Assert.Single(inspection.InputLoad, static rule => rule.RuleId == "second").Result.Issue);
        if (changed)
        {
            Assert.Equal(CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch, Assert.Single(result.Report.Issues).Code);
            Assert.All(result.Report.Validations, static rule => Assert.Equal(ValidationRunStatus.Skipped, rule.Status));
            return;
        }

        Assert.True(result.Succeeded);
        Assert.Equal([ValidationRunStatus.Failed, ValidationRunStatus.Passed],
            result.Report.Validations.Select(static rule => rule.Status));
        InputLoadValidationEvaluationResult first = Assert.Single(inspection.InputLoad, static rule => rule.RuleId == "first").Result;
        Assert.Same(first.Issue, Assert.Single(result.Report.Issues));
        Assert.Same(first.DiagnosticEvidence, Assert.Single(result.Report.InputDiagnostics!).Evidence);
    }

    private static CompositionRunRequest CreateUniformInputValidationRequest(
        CompiledValidationSeverity severity,
        CompiledInputArtifactClass artifactClass = CompiledInputArtifactClass.Auxiliary,
        IReadOnlyList<CompiledValidationRequirement>? validations = null,
        CompiledInputLengthRequirement? inputLengthRequirement = null)
    {
        AddressSpace[] spaces =
        [
            new("input", 4, AddressSpaceMutability.Immutable),
            new("output-image", 4, AddressSpaceMutability.Mutable),
        ];
        var plan = new CompositionPlan(
            ImageInitialization.Blank("output-image", 4, 0),
            spaces,
            [
                CompositionOperation.CopyRange(
                    "copy-input",
                    10,
                    "input",
                    new ByteRange(0, 4),
                    "output-image",
                    new ByteRange(0, 4),
                    OverlapPolicy.Reject,
                    "copy validated input"),
            ]);
        CompiledValidationRequirement validation =
            CompiledValidationRequirements.RejectUniformInputRanges(
                "reject-uniform-input",
                severity,
                "input.uniform-placeholder",
                "input",
                [new ByteRange(0, 2)]);
        CompiledComposition compiled = CreateCompiledComposition(
            plan,
            new TestCompiledCompositionIdentity(
                "uniform-input-validation",
                "1.0.0",
                "NT-SYNTHETIC",
                "uniform-input",
                "customized-merge",
                CompositionKind.Merge),
            "uniform.bin",
            validationRequirements: validations ?? [validation],
            inputLengthRequirement: inputLengthRequirement,
            nonReferenceArtifactClass: artifactClass);
        return new CompositionRunRequest(
            "run-uniform-input-validation",
            compiled,
            [new InputArtifactBinding(
                "input", "input", "uniform-artifact", "input.bin",
                 artifactClass)],
            "uniform.bin");
    }
}
