// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains named Standard matrix failures as V2 behavior, without claiming output support.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Formal version-edit rows retain the V2 preparation exception and write nothing.</summary>
        [Theory]
        [InlineData("S45E", "NT51950", "nt51950-ctrlram-fw1x-cascade-tp-work", "2-ic")]
        [InlineData("S46E", "NT51950", "nt51950-ctrlram-fw1x-cascade-full-flash", "2-ic")]
        [InlineData("S49E", "NT51951", "nt51951-ctrlram-fw1x-cascade-tp-work", "2-ic")]
        public async Task StandardMatrixFormalVersionPreparationExceptionsMatchV2(
            string row, string ic, string mapId, string icCountVariant)
        {
            ArgumentNullException.ThrowIfNull(row);
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(mapId);
            ArgumentNullException.ThrowIfNull(icCountVariant);
            using TempWorkspace workspace = TempWorkspace.Create("standard-matrix-formal-preparation-failure");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            (string number, Dictionary<string, byte[]> inputs) = Comparison.StandardMatrixFormalVersionInputs(v2, ic, mapId, icCountVariant, workspace);
            Comparison.CapturedOutput.WriteLine($"{row} | V2 preparation defect; no output support | {mapId}");

            await Comparison.AssertStandardMatrixPreparationExceptionsEqualAsync(v2, ic, number, inputs, workspace, StandardMatrixVersionPair(ic, inputs));
        }

        /// <summary>Canonical-derived version-edit rows retain the complete V2 exception rather than disappearing.</summary>
        [Theory]
        [InlineData("S44E", "NT51932", "cascade_2to8", "nt51932-fw200-cascade3-auto-prj-525-20260718", 0x40000)]
        [InlineData("S50E", "NT51951", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", 0x80000)]
        public async Task StandardMatrixVersionPairPreparationExceptionsMatchV2(
            string row, string ic, string number, string caseId, int length)
        {
            ArgumentNullException.ThrowIfNull(row);
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(number);
            ArgumentNullException.ThrowIfNull(caseId);
            using TempWorkspace workspace = TempWorkspace.Create("standard-matrix-version-pair-preparation-failure");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs(caseId, length);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            Comparison.CapturedOutput.WriteLine($"{row} | V2 preparation defect; no output support | {caseId} | length={length}");

            await Comparison.AssertStandardMatrixPreparationExceptionsEqualAsync(v2, ic, number, inputs, workspace, StandardMatrixVersionPair(ic, inputs));
        }

        /// <summary>The unavailable propagation route keeps the exact typed V2 refusal and produces no output.</summary>
        [Theory]
        [InlineData("S43E", "NT51932", "nt51932-ctrlram-fw1x-single-full-flash", "1-ic")]
        public async Task StandardMatrixFormalVersionPreparationRefusalMatchesV2(
            string row, string ic, string mapId, string icCountVariant)
        {
            ArgumentNullException.ThrowIfNull(row);
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(mapId);
            ArgumentNullException.ThrowIfNull(icCountVariant);
            using TempWorkspace workspace = TempWorkspace.Create("standard-matrix-formal-preparation-refusal");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            (string number, Dictionary<string, byte[]> inputs) = Comparison.StandardMatrixFormalVersionInputs(v2, ic, mapId, icCountVariant, workspace);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            Comparison.CapturedOutput.WriteLine($"{row} | V2 preparation refusal; no output support | {mapId}");

            CtrlRamAuthoringSessionPreparation expected = PrepareCtrlRamWithoutInputMutation(v2, ic, number, paths, inputs, workspace, StandardMatrixVersionPair(ic, inputs));
            CtrlRamAuthoringSessionPreparation actual = PrepareCtrlRamWithoutInputMutation(current, ic, number, paths, inputs, workspace, StandardMatrixVersionPair(ic, inputs));

            Assert.False(expected.Succeeded);
            Assert.False(actual.Succeeded);
            Assert.Null(expected.AcceptedSession);
            Assert.Null(actual.AcceptedSession);
            CompositionIssue issue = Assert.Single(expected.Issues);
            // main: BuiltInCtrlRamAuthoringAdapter.FirmwareVersion.cs:71-79 refuses the missing reviewed write route.
            Assert.Equal(CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareVersionPropagationUnavailable, issue.Code);
            Assert.Equal("TP FW version editing requires one reviewed legacy Combiner path from the modeled primary FWConfig to the canonical NVT Backup.", issue.Message);
            Assert.Equal("postbuild", issue.OperationId);
            Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Preparation.Issues"));
        }
    }

    private (string Number, Dictionary<string, byte[]> Inputs) StandardMatrixFormalVersionInputs(
        CompositionHostServices v2, string ic, string mapId, string icCountVariant, TempWorkspace workspace)
    {
        CapabilityRouteIdentity identity = new(ic, ExperienceIds.CtrlRamReplace, icCountVariant, mapId);
        CanonicalFormalRouteRuntimeCase witness = PublishedFormalWitness(identity.RouteId, 0, workspace, v2);
        Dictionary<string, byte[]> inputs = witness.SlotPaths.ToDictionary(static pair => pair.Key,
            static pair => IcRuleGoldenExecutionTests.ReadPath(pair.Value), StringComparer.Ordinal);
        return (Assert.IsType<string>(witness.SelectionToken), inputs);
    }

    private async Task AssertPostbuildPreparationRefusalAsync(string ic, string number,
        Dictionary<string, byte[]> inputs, CtrlRamAuthoringDraftState draft, TempWorkspace workspace)
    {
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        if (draft is not AbCtrlRamDraftState)
        {
            await AssertStandardMatrixPreparationExceptionsEqualAsync(v2, ic, number, inputs, workspace, draft);
            return;
        }

        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompositionHostServices current = await CtrlRamHostAsync(true);
        CtrlRamAuthoringSessionPreparation expected = PrepareCtrlRamWithoutInputMutation(v2, ic, number, paths, inputs, workspace, draft);
        CtrlRamAuthoringSessionPreparation actual = PrepareCtrlRamWithoutInputMutation(current, ic, number, paths, inputs, workspace, draft);

        Assert.False(expected.Succeeded);
        Assert.False(actual.Succeeded);
        Assert.Null(expected.AcceptedSession);
        Assert.Null(actual.AcceptedSession);
        CompositionIssue issue = Assert.Single(expected.Issues);
        Assert.Equal("input.bank-reference.invalid", issue.Code);
        Assert.Equal(CompositionSlotIds.ReplaceBase, issue.OperationId);
        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
        Assert.StartsWith("The compiled processor write ranges and sections do not match the exact planner-owned postbuild authority. ",
            issue.Message, StringComparison.Ordinal);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected, actual, "Preparation"));
    }

    private async Task AssertStandardMatrixPreparationExceptionsEqualAsync(CompositionHostServices v2,
        string ic, string number, Dictionary<string, byte[]> inputs, TempWorkspace workspace, CtrlRamAuthoringDraftState draft)
    {
        (ArgumentException expected, ArgumentException actual) =
            await AssertStandardMatrixPreparationExceptionsEqualAsync<ArgumentException>(v2, ic, number, inputs, workspace,
                "The compiled processor write ranges and sections do not match the exact planner-owned postbuild authority. ", draft);
        Assert.Equal("composition", expected.ParamName);
        Assert.Equal(expected.ParamName, actual.ParamName);
        const string source = "RuntimeReferenceCompilationProof.ValidateProcessorWriteAuthority";
        Assert.Contains(source, expected.StackTrace, StringComparison.Ordinal);
        Assert.Contains(source, actual.StackTrace, StringComparison.Ordinal);
    }

    private async Task<(TException Expected, TException Actual)> AssertStandardMatrixPreparationExceptionsEqualAsync<TException>(
        CompositionHostServices v2, string ic, string number, Dictionary<string, byte[]> inputs, TempWorkspace workspace,
        string messagePrefix, CtrlRamAuthoringDraftState draft) where TException : Exception
    {
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompositionHostServices current = await CtrlRamHostAsync(true);
        Exception? expected = Record.Exception(() =>
        {
            _ = PrepareCtrlRamWithoutInputMutation(v2, ic, number, paths, inputs, workspace, draft);
        });
        Exception? actual = Record.Exception(() =>
        {
            _ = PrepareCtrlRamWithoutInputMutation(current, ic, number, paths, inputs, workspace, draft);
        });

        TException expectedException = Assert.IsType<TException>(expected);
        TException actualException = Assert.IsType<TException>(actual);
        Assert.StartsWith(messagePrefix, expectedException.Message, StringComparison.Ordinal);
        Assert.Equal(expectedException.Message, actualException.Message);
        Assert.Equal(expectedException.Source, actualException.Source);
        Assert.NotNull(expectedException.TargetSite);
        Assert.Equal(expectedException.TargetSite, actualException.TargetSite);
        return (expectedException, actualException);
    }

    private static CtrlRamAuthoringSessionPreparation PrepareCtrlRamWithoutInputMutation(CompositionHostServices host,
        string ic, string number, Dictionary<string, string> paths, Dictionary<string, byte[]> inputs, TempWorkspace workspace, CtrlRamAuthoringDraftState draft)
    {
        string[] entries = [.. Directory.EnumerateFileSystemEntries(workspace.Root, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)];
        Dictionary<string, byte[]> files = Directory.EnumerateFiles(workspace.Root, "*", SearchOption.AllDirectories)
            .ToDictionary(static path => path, IcRuleGoldenExecutionTests.ReadPath, StringComparer.Ordinal);
        Dictionary<string, byte[]> captures = inputs.ToDictionary(static pair => pair.Key,
            static pair => pair.Value.ToArray(), StringComparer.Ordinal);
        try
        {
            return host.CtrlRamAuthoring.PrepareSession(new AuthoringSessionState(ExperienceIds.CtrlRamReplace),
                ic, number, paths, inputs, draft);
        }
        finally
        {
            Assert.Equal(entries, Directory.EnumerateFileSystemEntries(workspace.Root, "*", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal));
            Assert.All(files, static pair => Assert.Equal(pair.Value, IcRuleGoldenExecutionTests.ReadPath(pair.Key)));
            Assert.Equal(captures.Keys.Order(StringComparer.Ordinal), inputs.Keys.Order(StringComparer.Ordinal));
            Assert.All(captures, pair => Assert.Equal(pair.Value, inputs[pair.Key]));
        }
    }
}
