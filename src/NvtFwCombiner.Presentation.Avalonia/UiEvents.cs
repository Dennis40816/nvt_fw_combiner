using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Nvt.Core.Threading;

namespace NvtFwCombiner.Presentation.Avalonia;

/// <summary>The one route for async UI event work: a failure is shown instead of ending the process.</summary>
internal static class UiEvents
{
    internal static void Run(Control owner, Func<Task> action, [CallerMemberName] string handler = "")
    {
        // Find the window now: the action may close the surface that holds the control.
        var window = TopLevel.GetTopLevel(owner) as MainWindow;
        new UiEventRunner(
            (operation, failure) =>
            {
                Trace.TraceError("UI event '{0}' failed: {1}", operation, failure);
                window?.ReportUiEventFailure(operation, failure);
            },
            static (_, _) => { }) // The failure is traced before anything that can throw.
            .Run($"{owner.GetType().Name}.{handler}", _ => action());
    }
}
