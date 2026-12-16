using System.Globalization;
using Nvt.Core.Startup;
using NvtFwCombiner.Application.Diagnostics;

namespace NvtFwCombiner.Presentation.Avalonia;

/// <summary>Applies NFC startup trace policy to the shared recorder.</summary>
internal sealed class StartupTraceSession(StartupTrace trace)
{
    internal const string OutputPathEnvironmentVariable = "NFC_STARTUP_TRACE_PATH";
    private bool _profileAdmissionMarked;

    internal static StartupTraceSession Disabled { get; } = new(StartupTrace.Disabled);

    internal bool IsEnabled => trace.IsEnabled;

    internal TimeSpan? ElapsedSinceManagedEntry => trace.ElapsedSinceManagedEntry;

    internal static StartupTraceSession StartFromEnvironment()
    {
        return new(StartupTrace.StartFromEnvironment(OutputPathEnvironmentVariable));
    }

    internal static StartupTraceSession Create(
        string? outputPath,
        TimeProvider? timeProvider = null,
        Func<long>? allocatedBytesProvider = null,
        bool measureWithoutOutput = false)
    {
        return new(StartupTrace.Create(outputPath, timeProvider, allocatedBytesProvider, measureWithoutOutput));
    }

    internal void MarkProfileAdmission(BuiltInProfileAdmission? admission)
    {
        if (admission is null || !IsEnabled || _profileAdmissionMarked)
        {
            return;
        }
        Mark(admission.Source switch
        {
            BuiltInProfileAdmissionSource.Prebuilt => "startup-warmup.catalog-admission.prebuilt",
            BuiltInProfileAdmissionSource.Json => "startup-warmup.catalog-admission.json",
            BuiltInProfileAdmissionSource.EmbeddedIc => "startup-warmup.catalog-admission.embedded-ic",
            _ => throw new ArgumentOutOfRangeException(nameof(admission)),
        });
        _profileAdmissionMarked = true;
    }

    internal void Mark(string stage)
    {
        trace.Mark(stage);
    }

    internal bool Complete(
        string finalStage,
        IReadOnlyList<ShellPreloadStageSnapshot>? preloadStages = null)
    {
        return trace.Complete(finalStage, "nfc-startup-trace-v3", writer =>
        {
            writer.WriteStartArray("preloadStages");
            foreach (ShellPreloadStageSnapshot stage in preloadStages ?? [])
            {
                writer.WriteStartObject();
                writer.WriteString("id", stage.Id);
                writer.WriteString("state", stage.State.ToString());
                writer.WritePropertyName("completedWork");
                writer.WriteRawValue(stage.CurrentAttempt?.CompletedWork?.ToString(CultureInfo.InvariantCulture) ?? "null");
                writer.WritePropertyName("totalWork");
                writer.WriteRawValue(stage.CurrentAttempt?.TotalWork?.ToString(CultureInfo.InvariantCulture) ?? "null");
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        });
    }
}
