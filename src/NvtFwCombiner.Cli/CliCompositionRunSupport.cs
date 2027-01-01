using System.Globalization;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using static NvtFwCombiner.Cli.CliApplication;

namespace NvtFwCombiner.Cli;

internal static class CliCompositionRunSupport
{
    /// <summary>Issue printed when a requested report is not written after the Build output committed.</summary>
    internal const string CommittedReportFailedIssueCode = "cli.report.failed";

    private static readonly UTF8Encoding ReportEncoding = new(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    internal static async Task WarnForIcMismatchesAsync(
        ICompositionCapabilityExperience capabilities,
        string icId,
        IReadOnlyList<string> choices,
        IEnumerable<CompiledAuthoringSelectedInput> inputs,
        TextWriter error)
    {
        foreach (CompiledAuthoringSelectedInput input in inputs.DistinctBy(
            static selected => selected.SelectedPathHint, StringComparer.Ordinal))
        {
            (string? hintedIc, FirmwareIcHintSource source) = FirmwareInspectionSnapshot.DetectIcHint(
                input.SelectedPathHint, input.Bytes.GetValueOrDefault().Span);
            if (FirmwareInspectionSnapshot.IsIcMismatch(hintedIc, source, icId, choices, capabilities))
            {
                string origin = source == FirmwareIcHintSource.PrintableHeader ? "BIN header" : "File name";
                await error.WriteLineAsync(
                    $"{origin} suggests {hintedIc}.{error.NewLine}" +
                    $"{Path.GetFileName(input.SelectedPathHint)} was selected for {icId}.{error.NewLine}" +
                    "Check the input and --profile before using the output.").ConfigureAwait(false);
            }
        }
    }

    internal static CliOutputTarget ResolveOutputTarget(string? requestedOutput, string defaultFileName)
    {
        string outputPath = string.IsNullOrWhiteSpace(requestedOutput)
            ? Path.GetFullPath(defaultFileName)
            : Path.GetFullPath(requestedOutput);
        string? directory = Path.GetDirectoryName(outputPath);
        string fileName = Path.GetFileName(outputPath);
        return string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(fileName)
            ? throw new ArgumentException("Output must resolve to a file path.")
            : new CliOutputTarget(directory, fileName);
    }

    internal static InputArtifactBinding[] CheckFixedPaths(
        ActiveSessionSnapshot session, IReadOnlyDictionary<string, string> slotPaths, CliOutputTarget outputTarget,
        bool looseBuild, string? reportPath)
    {
        bool replace = session.WorkflowId == ExperienceIds.CtrlRamReplace;
        IEnumerable<KeyValuePair<string, string>> paths = replace
            ? slotPaths.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
            : slotPaths;
        InputArtifactBinding[] bindings = [.. paths.Select(static pair => new InputArtifactBinding(
            pair.Key == CompositionSlotIds.ReplaceBase ? CompositionAddressSpaceIds.ReferenceBase : pair.Key,
            pair.Key, pair.Value))];

        bool verified = looseBuild && EnsureOutputDoesNotAlias(outputTarget,
            ProtectedPathGuard.CreateProtectedPaths(bindings, outputPath: null), nameof(outputTarget));
        EnsureReportDoesNotAliasProtectedPaths(reportPath, bindings, outputTarget,
            session.WorkflowId == ExperienceIds.StandardMerge ? verified : looseBuild);
        return bindings;
    }

    internal static async Task<int> ExecuteAsync(
        CliCompositionServices services, ActiveSessionSnapshot session, ParsedCliOptions options, bool build,
        CliOutputTarget target, CompositionOutputBundleIntent? bundle, IReadOnlyList<InputArtifactBinding>? bindings,
        TextWriter output, TextWriter error, CancellationToken cancellationToken, CapabilityActionReadinessSnapshot? readiness = null,
        string? additionalPath = null, UserScriptRunPreparationRequest? scripts = null)
    {
        bool replace = session.WorkflowId == ExperienceIds.CtrlRamReplace;
        bool looseBuild = build && bundle is null;
        string? reportPath = options.Values.GetValueOrDefault("--report");
        AcceptedCompositionExecutionRequest request = CreateRequest();
        CompositionRunOutcome outcome = await services.Execution.ExecuteAsync(
            request, new CompositionRunProgressFeed(), cancellationToken).ConfigureAwait(false);
        if (outcome is CompositionRefusal refusal)
        {
            await (session.WorkflowId == ExperienceIds.AbMerge
                ? error.WriteLineAsync($"error: {refusal.Message}")
                : PrintIssuesAsync(error, refusal.Issues)).ConfigureAwait(false);
            return CompositionFailed;
        }

        var result = (CompositionRunResult)outcome;
        return await CompleteRunAsync().ConfigureAwait(false);

        AcceptedCompositionExecutionRequest CreateRequest()
        {
            bool explicitOutput = options.Values.ContainsKey("--output");
            RunDestination destination = bundle is not null ? new RunDestination.Bundle(bundle)
                : build ? new RunDestination.Loose(
                    OutputTarget.FromPath(target.FullPath, usesAutomaticName: !explicitOutput),
                    additionalPath is null ? null : OutputTarget.FromPath(additionalPath, usesAutomaticName: true))
                : new RunDestination.Preview(!replace && explicitOutput ? target.FileName : null);
            string? method = options.Values.GetValueOrDefault("--inx-footer");
            VendorFooterIntent? intent = null;
            VendorCapability? footer = null;
            if (method is not (null or "off"))
            {
                (string? vendorId, footer) = ReadFooterOption(services, session);
                // Execution reports explicit requests on routes without a footer declaration.
                intent = new VendorFooterIntent(vendorId ?? string.Empty, footer?.Id ?? string.Empty, method);
            }

            var accepted = new AcceptedCompositionExecutionRequest(session, destination,
                reportPath: build && !replace ? reportPath : null, actionReadiness: readiness,
                allowedScriptHashes: scripts?.AllowedScriptHashes,
                userScriptSettingsRevision: scripts?.ExpectedRevision, skippedScripts: scripts?.SkippedScripts)
            {
                FooterIntent = intent,
                DisableFooter = method == "off",
                ConfirmScriptOutputLengthAsync = scripts is not null && options.Flags.Contains(MergeCliCommandHandler.AllowScriptLengthChangeOption)
                    ? static (_, _, _) => ValueTask.FromResult(true) : null,
            };
            if (accepted.EffectiveFooter is { } effective)
            {
                WarnForUnverifiedFooter(
                    intent is null ? ReadFooterOption(services, session).Footer : footer, effective.Algorithm, error);
            }
            return accepted;
        }

        async Task<int> CompleteRunAsync()
        {
            reportPath = (session.WorkflowId is ExperienceIds.StandardMerge or ExperienceIds.AbMerge) && string.IsNullOrWhiteSpace(reportPath)
                ? null : reportPath;
            if (reportPath is not null && result.CommittedOutputId is null)
            {
                try
                {
                    await WriteRunReportAsync(reportPath).ConfigureAwait(false);
                }
                catch (Exception exception) when (session.WorkflowId == ExperienceIds.GeneralMerge &&
                    !result.Succeeded && IsReportFailure(exception))
                {
                    await MergeCliCommandHandler.PrintResultAsync(result, error, reportWritten: false).ConfigureAwait(false);
                    throw;
                }
            }
            await PrintRunResultAsync(request, result, output, error, reportPath is not null).ConfigureAwait(false);
            if (reportPath is not null && result.CommittedOutputId is not null)
            {
                try
                {
                    await WriteRunReportAsync(reportPath).ConfigureAwait(false);
                }
                catch (Exception exception) when (IsReportFailure(exception))
                {
                    await PrintIssuesAsync(error, [new CompositionIssue(CommittedReportFailedIssueCode,
                        $"Partial success: the Build output is committed, but the requested report '{reportPath}' was not written: {exception.Message}")])
                        .ConfigureAwait(false);
                    // A failed replacement can leave an earlier run's report beside the new firmware.
                    if (exception is IOException or UnauthorizedAccessException && File.Exists(reportPath))
                    {
                        return CompositionFailed;
                    }
                }
            }
            return result.DeliverySucceeded ? Success : CompositionFailed;

            async Task WriteRunReportAsync(string path)
            {
                if (replace)
                {
                    bool explicitOutput = options.Values.ContainsKey("--output");
                    ProtectedPathGuard.EnsureReportDoesNotAliasProtectedPaths(path, bindings!,
                        looseBuild && explicitOutput ? target.FullPath : null, nameof(reportPath));
                }
                else if (bindings is not null)
                {
                    EnsureReportDoesNotAliasProtectedPaths(path, bindings, target with { FileName = result.OutputFileName }, looseBuild);
                }
                if (result.CommittedOutputId is not null)
                {
                    ProtectedPathGuard.EnsureDoesNotAlias(path, "Report path", result.CommittedFiles().Select(item =>
                        new ProtectedPathGuard.ProtectedPath(item.Path, item.Delivery is not { } file
                            ? "committed firmware output"
                            : looseBuild && file.Role == CompositionOutputBundleCommitArtifact.AdditionalDeliveryRole
                                ? $"committed {file.BindingId} delivery '{file.OutputFileName}'"
                                : $"committed bundle {file.Role} artifact '{file.OutputFileName}'")), "--report");
                }
                await WriteReportJsonAsync(path, CompositionRunReportJson.Serialize(result), output, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static (string? VendorId, VendorCapability? Footer) ReadFooterOption(
        CliCompositionServices services, ActiveSessionSnapshot session)
    {
        (IReadOnlyList<VendorChoice> vendors, IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> capabilities) =
            services.ReadVendorOptions(session.SelectedRouteId);
        return (
            from vendor in vendors
            from capability in capabilities[vendor.Id]
            where capability.TypeId == VendorFooterOptionIds.TypeId && capability.IsAvailable
            select (vendor.Id, capability)).FirstOrDefault();
    }

    private static void WarnForUnverifiedFooter(VendorCapability? footer, string method, TextWriter error)
    {
        VendorChoiceSetting? methods = footer?.Settings.OfType<VendorChoiceSetting>()
            .FirstOrDefault(static setting => setting.Id == VendorFooterOptionIds.Method);
        if (methods?.FindChoice(method) is { IsVerified: false } choice)
        {
            error.WriteLine("The footer method has not been matched to a real sample.");
            error.WriteLine($"Method: {choice.Label}.");
            error.WriteLine("Review the selected footer method before continuing.");
        }
    }

    /// <summary>
    /// Refuses a primary output that aliases a protected path before the run. A destination whose identity
    /// cannot be verified, such as a locked file, returns false so report/output comparison can wait for
    /// Execution: it repeats the same check before any work and returns the typed pre-run refusal.
    /// </summary>
    internal static bool EnsureOutputDoesNotAlias(
        CliOutputTarget outputTarget,
        IEnumerable<ProtectedPathGuard.ProtectedPath> protectedPaths,
        string parameterName)
    {
        try
        {
            ProtectedPathGuard.EnsureDoesNotAlias(
                outputTarget.FullPath,
                "Output path",
                protectedPaths,
                parameterName);
            return true;
        }
        catch (IOException)
        {
            // Execution owns this refusal (output.destination-refused) and checks the destination again.
            return false;
        }
    }

    private static void EnsureReportDoesNotAliasProtectedPaths(
        string? reportPath,
        IReadOnlyList<InputArtifactBinding> bindings,
        CliOutputTarget outputTarget,
        bool protectOutput)
    {
        if (string.IsNullOrWhiteSpace(reportPath))
        {
            return;
        }

        ProtectedPathGuard.EnsureReportDoesNotAliasProtectedPaths(
            reportPath,
            bindings,
            protectOutput ? outputTarget.FullPath : null,
            "--report");
    }

    /// <summary>
    /// Writes one report so that its destination is replaced whole or not at all: the UTF-8 report is
    /// written and flushed to a new staging file in the destination directory and then renamed over the
    /// destination. A failure or cancellation before that rename leaves the destination's earlier bytes,
    /// or its absence, unchanged and deletes the staging file this write created (best effort: a failed
    /// deletion keeps the original failure as the one reported). A pre-existing file with the staging
    /// name is never deleted.
    /// </summary>
    internal static Task WriteReportJsonAsync(
        string reportPath,
        string reportJson,
        TextWriter output,
        CancellationToken cancellationToken)
    {
        return WriteReportJsonAsync(
            reportPath,
            reportJson,
            output,
            $".nfc-report-{Guid.NewGuid():N}.tmp",
            static (staging, content, token) => staging.WriteAsync(content, token),
            cancellationToken);
    }

    /// <summary>
    /// Writes one report as described above through the staging file named
    /// <paramref name="stagingFileName"/> in the destination directory;
    /// <paramref name="writeStagingContent"/> writes the complete report bytes into the open staging file.
    /// The staging name must be a plain file name that does not name the report itself.
    /// </summary>
    internal static async Task WriteReportJsonAsync(
        string reportPath,
        string reportJson,
        TextWriter output,
        string stagingFileName,
        Func<Stream, ReadOnlyMemory<byte>, CancellationToken, ValueTask> writeStagingContent,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentException.ThrowIfNullOrWhiteSpace(stagingFileName);
        ArgumentNullException.ThrowIfNull(writeStagingContent);
        string fullPath = Path.GetFullPath(reportPath);
        string? directory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(Path.GetFileName(fullPath)))
        {
            throw new ArgumentException("Report path must resolve to a file path.", nameof(reportPath));
        }

        string stagingPath = ResolveStagingPath(directory, fullPath, stagingFileName);
        byte[] content = ReportEncoding.GetBytes(reportJson);
        cancellationToken.ThrowIfCancellationRequested();
        _ = Directory.CreateDirectory(directory);
        bool stagingCreated = false;
        try
        {
            await using (var staging = new FileStream(
                             stagingPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 0,
                             FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                // Only a staging file this write created is ever deleted; an existing file of that name is not ours.
                stagingCreated = true;
                await writeStagingContent(staging, content, cancellationToken).ConfigureAwait(false);
                await staging.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(stagingPath, fullPath, overwrite: true);
        }
        catch
        {
            if (stagingCreated)
            {
                DeleteStagingFile(stagingPath);
            }

            throw;
        }

        await output.WriteLineAsync($"Report: {fullPath}").ConfigureAwait(false);
    }

    /// <summary>
    /// Resolves the staging file as a new direct child of the report directory. A name that is not a plain
    /// file name, or that names the report itself after path normalization (for example trailing dots),
    /// case folding or Unicode normalization, would let the write skip the rename, so it is refused.
    /// </summary>
    private static string ResolveStagingPath(
        string directory,
        string reportFullPath,
        string stagingFileName)
    {
        string stagingPath = Path.GetFullPath(Path.Combine(directory, stagingFileName));
        return stagingFileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
            IsEquivalentPath(Path.GetDirectoryName(stagingPath), directory) &&
            !IsEquivalentPath(stagingPath, reportFullPath)
                ? stagingPath
                : throw new ArgumentException(
                    "The staging file must be a plain file name in the report directory that does not name the report.",
                    nameof(stagingFileName));
    }

    private static bool IsEquivalentPath(string? left, string right)
    {
        return left is not null &&
            string.Equals(
                NormalizeForComparison(left),
                NormalizeForComparison(right),
                StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeForComparison(string path)
    {
        try
        {
            return path.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            // A path that is not valid Unicode is compared as written.
            return path;
        }
    }

    private static void DeleteStagingFile(string stagingPath)
    {
        try
        {
            File.Delete(stagingPath);
        }
        catch (IOException)
        {
            // The original report failure is the one reported; the destination is unchanged either way.
        }
        catch (UnauthorizedAccessException)
        {
            // The original report failure is the one reported; the destination is unchanged either way.
        }
    }

    private static bool IsReportFailure(Exception exception)
    {
        return exception is IOException or
            UnauthorizedAccessException or
            ArgumentException or
            NotSupportedException or
            JsonException or
            InvalidOperationException or
            FormatException or
            OverflowException or
            OperationCanceledException;
    }

    internal static async Task PrintOutputSummaryAsync(
        CompositionRunResult result,
        TextWriter output)
    {
        await output.WriteLineAsync($"Output: {result.OutputFileName}").ConfigureAwait(false);
        await output.WriteLineAsync($"Size: {result.OutputSize.ToString(CultureInfo.InvariantCulture)} bytes").ConfigureAwait(false);
        await output.WriteLineAsync($"SHA256: {result.OutputSha256}").ConfigureAwait(false);
        if (result.CommittedOutputId is not null)
        {
            await output.WriteLineAsync($"Committed: {result.CommittedOutputId}").ConfigureAwait(false);
        }
    }

    internal static async Task PrintMutationsAsync(
        IReadOnlyList<MutationRunSummary> mutations,
        TextWriter output)
    {
        if (mutations.Count == 0)
        {
            return;
        }

        await output.WriteLineAsync("Mutations:").ConfigureAwait(false);
        foreach (MutationRunSummary mutation in mutations)
        {
            await output.WriteLineAsync(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"  {mutation.OperationId}: {mutation.TargetSpaceId} {AuthoringByteRangeCodec.FormatRange(mutation.TargetRange)} changed={mutation.ChangedByteCount}"))
                .ConfigureAwait(false);
        }
    }

    internal static CompositionIssue? ActionBlocker(
        CapabilityActionReadinessSnapshot? readiness, bool build, string workflowId, string unavailableMessage)
    {
        return readiness is null
            ? new CompositionIssue(CapabilityActionReadinessIssueCodes.RuntimeSnapshotStale, unavailableMessage, workflowId)
            : (build ? readiness.Build : readiness.Preview).PrimaryBlocker is { } blocker
            ? new CompositionIssue(blocker.Code, blocker.Message, blocker.SubjectId ?? workflowId)
            : null;
    }

    internal static async Task PrintIssuesAsync(
        TextWriter error,
        IReadOnlyList<CompositionIssue> issues)
    {
        await error.WriteLineAsync("Issues:").ConfigureAwait(false);
        foreach (CompositionIssue issue in issues)
        {
            string operation = string.IsNullOrWhiteSpace(issue.OperationId) ? string.Empty : $" [{issue.OperationId}]";
            await error.WriteLineAsync($"  {issue.Code}{operation}: {issue.Message}").ConfigureAwait(false);
        }
    }
}

internal readonly record struct CliOutputTarget(string OutputDirectory, string FileName)
{
    internal string FullPath => ProtectedPathGuard.CombineFullPath(OutputDirectory, FileName);
}
