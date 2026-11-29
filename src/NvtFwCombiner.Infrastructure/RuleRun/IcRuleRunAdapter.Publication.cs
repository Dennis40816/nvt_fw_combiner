// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.RuleRun;

internal sealed partial class IcRuleRunAdapter
{
    public ValueTask<RuleRunStageResult<NamedRunRule>> NameAsync(RuleRunContext context, CheckedRunRule checks, CancellationToken token)
    {
        return BoundaryAsync(context, "name", () =>
        {
            token.ThrowIfCancellationRequested();
            IcRunAuthority authority = (IcRunAuthority)checks.Executed.Compilation.Admission.Authority;
            string? requestedName = context.Request.OutputName ?? (context.Request.Output is RuleOutputTarget.File file ? Path.GetFileName(file.Path) : null);
            if (context.Request.OutputName is not null && context.Request.Output is RuleOutputTarget.File target &&
                !string.Equals(Path.GetFileName(target.Path), context.Request.OutputName, StringComparison.Ordinal))
            {
                return ValueTask.FromResult(Block<NamedRunRule>(context, "rule.name.conflicting-target", "output"));
            }
            OutputNameResolution resolution;
            if (authority.Runtime is { } runtime && authority.BuiltInInputs is { } inputs)
            {
                if (runtime.Request.CompiledComposition.V2Details.OutputNamingRequirement.RendererKind == CompiledOutputNameRendererKind.AbCodeV1 &&
                    authority.Selection.Naming.Tokens.IsEmpty)
                {
                    return ValueTask.FromResult(Block<NamedRunRule>(context, "rule.naming.bank-source-required", authority.Selection.Naming.Id));
                }
                resolution = CompiledOutputNameResolver.ResolveRule(runtime.Request, inputs.InputBytes, inputs.InputSummaries,
                    context.StartedAtUtc, TimeZoneInfo.ConvertTime(context.StartedAtUtc, clock.LocalTimeZone));
                if (requestedName is not null) { resolution = resolution.WithExplicitOverride(runtime.Request.CompiledComposition, requestedName); }
            }
            else
            {
                IcNaming naming = authority.Selection.Naming;
                if (requestedName is not null && naming.Locked)
                {
                    return ValueTask.FromResult(Block<NamedRunRule>(context, "rule.name.locked", naming.Id));
                }
                ResolvedIcRunRule resolved = (ResolvedIcRunRule)checks.Executed.Compilation.Admission.Bound.Rule;
                if (requestedName is not null)
                {
                    CompiledOutputNamingRequirement.ValidateRuntimeLiteralFileName(requestedName, nameof(requestedName));
                    resolution = OutputNameResolution.Static(requestedName);
                }
                else
                {
                    List<OutputNameTokenValue> values = [];
                    foreach (IcNamingToken tokenDeclaration in naming.Tokens)
                    {
                        OutputNameTokenValue? value = SavedNameToken(tokenDeclaration, resolved.Saved!.IcId, context.StartedAtUtc);
                        if (value is null)
                        {
                            return ValueTask.FromResult(Block<NamedRunRule>(context, "rule.naming.field-source-required", tokenDeclaration.Id));
                        }
                        values.Add(value);
                    }
                    if (CompiledOutputNameResolver.ExpandTemplate(naming.Template,
                        values.ToDictionary(static value => value.TokenId, static value => value.Summary.Value, StringComparer.Ordinal)) is null)
                    {
                        return ValueTask.FromResult(Block<NamedRunRule>(context, "rule.naming.field-source-required", naming.Id));
                    }
                    resolution = CompiledOutputNameResolver.ResolveRuleTemplate(naming.Template, values, null,
                        context.StartedAtUtc, naming.Tokens.Any(static item => item.Fact == "run-date-local") ? "run-date-local" : "utc");
                }
            }
            CompositionIssue? blocker = resolution.Issues.FirstOrDefault(static issue => issue.Severity == CompositionIssueSeverity.Error);
            int prefix = authority.Runtime is { } admitted && authority.BuiltInInputs is { } bound
                ? checks.Executed.Execution.Issues.Count + admitted.Request.AdvisoryIssues.Count + bound.AdvisoryIssues.Count : checks.Issues.Length;
            ImmutableArray<CompositionIssue> issues = [.. checks.Issues.Take(prefix), .. resolution.Issues, .. checks.Issues.Skip(prefix)];
            return ValueTask.FromResult(blocker is null
                ? Ok(context, new NamedRunRule(checks with { Issues = issues }, resolution.FileName, resolution))
                : Block<NamedRunRule>(context, blocker.Code, blocker.OperationId ?? "output"));
        });
    }

    private OutputNameTokenValue? SavedNameToken(IcNamingToken declaration, string icId, DateTimeOffset startedAtUtc)
    {
        if (declaration.Fact == "compiled-ic" && (declaration.Formatter is "compiled-ic" or "lowercase"))
        {
            OutputNameTokenValue ic = OutputNameTokenValue.ForIc(icId);
            return ic with { FieldId = declaration.Id, Value = declaration.Formatter == "lowercase" ? icId.ToLowerInvariant() : ic.Value };
        }
        if ((declaration.Fact is "run-date-local" or "run-date-utc") && declaration.Formatter == "yyyyMMdd")
        {
            bool local = declaration.Fact == "run-date-local";
            return OutputNameTokenValue.ForDate(local ? TimeZoneInfo.ConvertTime(startedAtUtc, clock.LocalTimeZone) : startedAtUtc, local)
                with
            { FieldId = declaration.Id };
        }
        return declaration.FromFields is not null && declaration.MissingText is { } placeholder
            ? new OutputNameTokenValue(declaration.Id, null, null, null, "ic-rule-unreadable-field", MissingValue: placeholder)
            : null;
    }

    public ValueTask<RuleRunStageResult<ReportedRunRule>> ReportAsync(RuleRunContext context, NamedRunRule named, CancellationToken token)
    {
        return BoundaryAsync(context, "report", () =>
        {
            token.ThrowIfCancellationRequested();
            // A loose BIN plus a separate report path has no shared transaction in
            // the current publisher. Refuse before publishing either artifact.
            if (context.Request.ReportPath is not null)
            {
                return ValueTask.FromResult(Block<ReportedRunRule>(context, "rule.report.atomic-target-required", "report"));
            }
            IcRunAuthority authority = (IcRunAuthority)named.Checked.Executed.Compilation.Admission.Authority;
            CompositionRunReport? legacy = authority.Runtime is { } runtime && authority.BuiltInInputs is { } inputs
                ? CompositionRunService.CreateReport(runtime.Request, named.Checked.Executed.Execution, inputs.InputSummaries,
                    named.Checked.Differences, context.StartedAtUtc, clock.GetUtcNow(), false,
                    outputFileName: named.FileName, outputNaming: named.Resolution?.Summary,
                    additionalIssues: [.. named.Checked.Issues.Where(issue => !named.Checked.Executed.Execution.Issues.Contains(issue))], validations: named.Checked.Validations,
                    executedCommandsByOperationId: named.Checked.Executed.Commands.ToDictionary(StringComparer.Ordinal),
                    inputDiagnosticIssues: inputs.InputDiagnosticIssues, executedPlan: named.Checked.Executed.Compilation.Plan)
                : null;
            RuleRunReport report = new(named.Checked.Executed.Compilation.Admission.Bound.Rule.Id, context.Generation.Value,
                named.Checked.Executed.Compilation.Fingerprint, named.FileName, named.Checked.Issues,
                [.. named.Checked.Executed.Execution.Mutations], context.StartedAtUtc, legacy)
            {
                Inputs = [.. named.Checked.Executed.Compilation.Admission.Bound.Inputs.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                    .Select(static pair => new RuleRunInputSummary(pair.Key, pair.Value.Stamp.AcceptedLength, pair.Value.Stamp.Sha256))],
                Naming = named.Resolution?.Summary,
                CheckEvidence = named.Checked.CheckEvidence,
            };
            return ValueTask.FromResult(Ok(context, new ReportedRunRule(named, report)));
        });
    }

    public ValueTask<RuleRunStageResult<CompositionOutputCommitReceipt>> PublishAsync(RuleRunContext context, ReportedRunRule report, CancellationToken token)
    {
        return BoundaryAsync(context, "publish", async () =>
        {
            token.ThrowIfCancellationRequested();
            BoundRunRule bound = report.Named.Checked.Executed.Compilation.Admission.Bound;
            IcRunAuthority authority = (IcRunAuthority)report.Named.Checked.Executed.Compilation.Admission.Authority;
            InputArtifactBinding[] bindings = Bindings(bound, authority);
            if (context.Request.Output is null && bindings.Length == 0)
            {
                return Block<CompositionOutputCommitReceipt>(context, "rule.output.required", "output");
            }
            string directory = context.Request.Output switch
            {
                RuleOutputTarget.Directory target => Path.GetFullPath(target.Path),
                RuleOutputTarget.File target => Path.GetDirectoryName(Path.GetFullPath(target.Path))!,
                null => CompositionExecutionExperience.ResolveOutputTarget(bindings[0].ArtifactId,
                    true, null, report.Named.FileName, null).Directory,
                _ => throw new ArgumentException("Undefined output target.", nameof(context)),
            };
            ResolvedIcRunRule resolved = (ResolvedIcRunRule)bound.Rule;
            CompositionExecutionProtectedPath[] protectedPaths = resolved.SourcePath is { } rulePath
                ? [new CompositionExecutionProtectedPath(rulePath, "Saved Rule")] : [];
            CompositionExecutionDestination destination = new ProtectedCompositionDestinationProvider().Prepare(
                new CompositionExecutionDestinationRequest(true, directory, report.Named.FileName, false,
                    bindings, protectedPaths, null));
            CompositionOutputCommitReceipt receipt = await destination.OutputWriter!.CommitAsync(report.Named.FileName,
                report.Named.Checked.Executed.Execution.OutputBytes, token).ConfigureAwait(false);
            return Ok(context, receipt);
        });
    }
}
