// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.RuleRun;

internal sealed partial class RuleRunApplicationStages
{
    public ValueTask<RuleRunStageResult<NamedRunRule>> NameAsync(RuleRunContext context, CheckedRunRule checks, CancellationToken token)
    {
        return BoundaryAsync(context, "name", () =>
        {
            token.ThrowIfCancellationRequested();
            RuleRunAdmissionState authority = checks.Executed.Compilation.Admission.Authority;
            string? requestedName = context.Request.OutputName ?? (context.Request.Output is RuleOutputTarget.File file ? Path.GetFileName(file.Path) : null);
            if (context.Request.OutputName is not null && context.Request.Output is RuleOutputTarget.File target &&
                !string.Equals(Path.GetFileName(target.Path), context.Request.OutputName, StringComparison.Ordinal))
            {
                return ValueTask.FromResult(Block<NamedRunRule>(context, "rule.name.conflicting-target", "output"));
            }
            OutputNameResolution resolution;
            if (authority.Preparation.HostAdmission is { } runtime && authority.Inputs is { } inputs)
            {
                if (runtime.Request.CompiledComposition.V2Details.OutputNamingRequirement.RendererKind == CompiledOutputNameRendererKind.AbCodeV1 &&
                    authority.Preparation.Naming.Tokens.IsEmpty)
                {
                    return ValueTask.FromResult(Block<NamedRunRule>(context, "rule.naming.bank-source-required", authority.Preparation.Naming.Id));
                }
                resolution = CompiledOutputNameResolver.ResolveRule(runtime.Request, inputs.InputBytes, inputs.InputSummaries,
                    context.StartedAtUtc, TimeZoneInfo.ConvertTime(context.StartedAtUtc, clock.LocalTimeZone));
                if (requestedName is not null) { resolution = resolution.WithExplicitOverride(runtime.Request.CompiledComposition, requestedName); }
            }
            else
            {
                RuleRunNaming naming = authority.Preparation.Naming;
                if (requestedName is not null && naming.Locked)
                {
                    return ValueTask.FromResult(Block<NamedRunRule>(context, "rule.name.locked", naming.Id));
                }
                if (requestedName is not null)
                {
                    CompiledOutputNamingRequirement.ValidateRuntimeLiteralFileName(requestedName, nameof(requestedName));
                    resolution = OutputNameResolution.Static(requestedName);
                }
                else
                {
                    List<OutputNameTokenValue> values = [];
                    foreach (RuleRunNamingToken tokenDeclaration in naming.Tokens)
                    {
                        OutputNameTokenValue? value = SavedNameToken(tokenDeclaration, authority.Preparation.IcId, context.StartedAtUtc);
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
            int prefix = authority.Preparation.HostAdmission is { } admitted && authority.Inputs is { } bound
                ? checks.Executed.Execution.Issues.Count + admitted.Request.AdvisoryIssues.Count + bound.AdvisoryIssues.Count : checks.Issues.Length;
            ImmutableArray<CompositionIssue> issues = [.. checks.Issues.Take(prefix), .. resolution.Issues, .. checks.Issues.Skip(prefix)];
            return ValueTask.FromResult(blocker is null
                ? Ok(context, new NamedRunRule(checks with { Issues = issues }, resolution.FileName, resolution))
                : Block<NamedRunRule>(context, blocker.Code, blocker.OperationId ?? "output"));
        });
    }

    private OutputNameTokenValue? SavedNameToken(RuleRunNamingToken declaration, string icId, DateTimeOffset startedAtUtc)
    {
        if (declaration.Fact == "compiled-ic" && (declaration.Formatter is "compiled-ic" or "lowercase"))
        {
            OutputNameTokenValue ic = OutputNameTokenValue.ForIc(icId);
            return ic with { FieldId = declaration.Id, Value = declaration.Formatter == "lowercase" ? icId.ToLowerInvariant() : ic.Value };
        }
        if ((declaration.Fact is "run-date-local" or "run-date-utc") && declaration.Formatter == "yyyyMMdd")
        {
            bool local = declaration.Fact == "run-date-local";
            OutputNameTokenValue date = OutputNameTokenValue.ForDate(
                local ? TimeZoneInfo.ConvertTime(startedAtUtc, clock.LocalTimeZone) : startedAtUtc, local);
            return date with { FieldId = declaration.Id };
        }
        return declaration.HasFieldSources && declaration.MissingText is { } placeholder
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
            RuleRunAdmissionState authority = named.Checked.Executed.Compilation.Admission.Authority;
            CompositionRunReport? legacy = authority is { Preparation.HostAdmission: { } host, Inputs: { } inputs, Runner: { } runner }
                ? runner.Report(host.Request, named, inputs, context.StartedAtUtc, clock.GetUtcNow()) : null;
            RuleRunReport report = new(named.Checked.Executed.Compilation.Admission.Bound.Rule.Id, context.Generation.Value,
                named.Checked.Executed.Compilation.Fingerprint, named.FileName, named.Checked.Issues,
                [.. named.Checked.Executed.Execution.Mutations], context.StartedAtUtc, legacy)
            {
                Inputs = [.. named.Checked.Executed.Compilation.Admission.Bound.Inputs.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                    .Select(static pair => new RuleRunInputSummary(pair.Key, pair.Value.Stamp.AcceptedLength, pair.Value.Stamp.Sha256))],
                Naming = named.Resolution?.Summary,
                CheckEvidence = named.Checked.CheckEvidence,
                UserScripts = named.Checked.Executed.UserScripts,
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
            RuleRunAdmissionState authority = report.Named.Checked.Executed.Compilation.Admission.Authority;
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
            RuleRunDeclaration resolved = ((SourceRunRule)bound.Rule).Declaration;
            CompositionExecutionProtectedPath[] protectedPaths = resolved.SourcePath is { } rulePath
                ? [new CompositionExecutionProtectedPath(rulePath, "Saved Rule")] : [];
            CompositionExecutionDestination destination = destinations.Prepare(
                new CompositionExecutionDestinationRequest(true, directory, report.Named.FileName, false,
                    bindings, protectedPaths, null));
            CompositionOutputCommitReceipt receipt = await destination.OutputWriter!.CommitAsync(report.Named.FileName,
                report.Named.Checked.Executed.Execution.OutputBytes, token).ConfigureAwait(false);
            return Ok(context, receipt);
        });
    }
}
