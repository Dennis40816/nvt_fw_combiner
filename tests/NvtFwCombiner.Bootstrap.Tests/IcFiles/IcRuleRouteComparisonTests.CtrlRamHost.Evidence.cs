// Copyright (c) 2026. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains private comparison outputs and checks stable execution evidence.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private void DumpCtrlRamHostComparison(string ic, byte[] seed, CtrlRamAuthoringDraftState? draft,
        ActiveSessionSnapshot session, CompositionRunResult expected, CompositionRunResult? actual)
    {
        string? root = Environment.GetEnvironmentVariable("NFC_CTRLRAM_COMPARISON_DUMP_DIR");
        if (string.IsNullOrWhiteSpace(root))
        {
            return;
        }
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(session.ExactCapability);
        // The compiled chip count names the folder. An AB seed has no whole-image FWConfig Backup to read.
        IPhysicalCompilationContext selected = Assert.IsType<IPhysicalCompilationContext>(
            capability.CompiledComposition.V2Details.Provenance.Context, exactMatch: false);
        // A bank Reference carries its count on the local layout. A route without any count falls back to the seed.
        IPhysicalCompilationContext? local = selected.BankReference?.LayoutComposition.V2Details.Provenance.Context
            as IPhysicalCompilationContext;
        int? chipCount = selected.TopologySelection?.ChipCount ?? local?.TopologySelection?.ChipCount;
        string folder = chipCount?.ToString(CultureInfo.InvariantCulture) ??
            ("seed-" + IcRuleComparisonProducts.HashBytes(seed)[..12]);
        long delta = products.FindBankDefinition(capability.Identity.RouteId)?.Definition.BankCapacityBytes ?? 0;
        string banks = draft is AbCtrlRamDraftState ab ? ab.Banks.ToString() : "local";
        string directory = Path.Combine(root, ic, folder, banks, Guid.NewGuid().ToString("N"));
        _ = Directory.CreateDirectory(directory);
        (string Name, CompositionRunResult? Result)[] runs = [("v2", expected), ("ic", actual)];
        foreach ((string name, CompositionRunResult? result) in runs)
        {
            if (result is not null)
            {
                using FileStream stream = new(Path.Combine(directory, name + ".bin"), FileMode.Create, FileAccess.Write, FileShare.None);
                stream.Write(result.OutputBytes.Span);
            }
        }
        using StreamWriter evidence = new(Path.Combine(directory, "comparison.txt"));
        evidence.WriteLine("evidence=host comparison; not golden");
        evidence.WriteLine($"seed.sha256={IcRuleComparisonProducts.HashBytes(seed)}");
        evidence.WriteLine(FormattableString.Invariant($"bank.delta={delta}"));
        foreach ((string name, CompositionRunResult? result) in runs)
        {
            evidence.WriteLine($"{name}.status={result?.Status.ToString() ?? "not-run"}");
            evidence.WriteLine($"{name}.sha256={(result is null ? "unavailable" : IcRuleComparisonProducts.HashBytes(result.OutputBytes.Span))}");
            evidence.WriteLine(FormattableString.Invariant($"{name}.length={result?.OutputBytes.Length}"));
        }
    }

    private static void AssertCtrlRamHostBanksPreserved(byte[] seed, CtrlRamAuthoringDraftState? draft,
        ResolvedCapability capability, CompositionRunResult[] runs)
    {
        if (draft is not AbCtrlRamDraftState ab || ab.Banks == AbCtrlRamBankSelection.Both)
        {
            return;
        }
        IPhysicalCompilationContext physical = Assert.IsType<IPhysicalCompilationContext>(
            capability.CompiledComposition.V2Details.Provenance.Context, exactMatch: false);
        IReferenceBankCompilationContext banks = Assert.IsType<IReferenceBankCompilationContext>(physical.BankReference, exactMatch: false);
        int length = checked((int)banks.BankCapacityBytes);
        // Ranges are in the complete AB output address space; B begins at the declared bank delta.
        int start = ab.Banks == AbCtrlRamBankSelection.A ? length : 0;
        byte[] preserved = seed.AsSpan(start, length).ToArray();
        Assert.All(runs, run => Assert.Equal(preserved, run.OutputBytes.Slice(start, length).ToArray()));
    }

    private static void AssertCtrlRamHostReportFactsEqual(CompositionRunReport expected, CompositionRunReport actual)
    {
        Assert.Empty(IcContractStructuralComparer.AllDifferences(CtrlRamHostReportFacts(expected), CtrlRamHostReportFacts(actual), "Report"));
    }

    private static object CtrlRamHostReportFacts(CompositionRunReport report)
    {
        // Run ids/timestamps and source-specific capability/fingerprints identify executions, not parity facts.
        return new
        {
            report.ProfileId,
            report.ProfileVersion,
            report.IcId,
            report.ModeId,
            report.ExperienceId,
            report.CompositionKind,
            report.MapId,
            report.Inputs,
            Operations = report.Operations.Select(CtrlRamHostOperationFacts),
            report.Mutations,
            report.Issues,
            report.Output,
            report.OutputDifferences,
            report.Validations,
            OutputNaming = report.OutputNaming is { } naming ? new
            {
                naming.RendererKind,
                naming.Template,
                naming.AutomaticFileName,
                naming.ActualFileName,
                naming.IsExplicitOverride,
                naming.DateSource,
                naming.Tokens,
                Admission = naming.Admission is { } admission ? new { admission.RouteId, admission.AuthoringRevision } : null,
            } : null,
            report.DeliveryArtifacts,
            report.GeneralAdmission,
            report.ImageInitialization,
            report.DiagnosticPreview,
            report.BundleDelivery,
            report.AbMergeFormat,
            report.SourceEnvelope,
            report.InputDiagnostics,
        };
    }

    private static object CtrlRamHostOperationFacts(OperationRunSummary operation)
    {
        return new
        {
            operation.OperationId,
            operation.Sequence,
            operation.Kind,
            operation.Status,
            operation.SourceSpaceId,
            operation.SourceRange,
            operation.TargetSpaceId,
            operation.TargetRange,
            operation.OverlapPolicy,
            operation.ProcessorId,
            operation.ToolBindingId,
            operation.ProcessorAllowedReadRanges,
            operation.ProcessorAllowedWriteRanges,
            operation.Reason,
            operation.Provenance,
            operation.ExclusiveMergeSlots,
            operation.ExclusiveMergeWriteRanges,
            operation.Issues,
            // Each execution owns a different staging directory; retain every expanded argument after relocation.
            Commands = operation.ExecutedCommands.Select(static command => new
            {
                command.ExecutablePath,
                Arguments = command.Arguments.Select(argument =>
                    argument.Replace(command.WorkingDirectory, "<staging>", StringComparison.Ordinal)),
            }),
        };
    }
}
