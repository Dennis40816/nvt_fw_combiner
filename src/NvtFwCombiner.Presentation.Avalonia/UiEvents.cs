using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Nvt.Core.Threading;

namespace NvtFwCombiner.Presentation.Avalonia;

/// <summary>The one route for UI failures: a failed event or command is shown instead of ending the process.</summary>
internal static class UiEvents
{
    internal static void Run(Control owner, Func<Task> action, [CallerMemberName] string handler = "")
    {
        // Find the window now: the action may close the surface that holds the control.
        var window = TopLevel.GetTopLevel(owner) as MainWindow;
        Run($"{owner.GetType().Name}.{handler}", action,
            (operation, failure) => window?.ReportUiEventFailure(operation, failure));
    }

    /// <summary>The same route for work that no handler awaits and that has no control, such as a view model refresh.</summary>
    internal static void Run(string operation, Func<Task> action, Action<string, Exception> show)
    {
        new UiEventRunner(
            (name, failure) => Report(show, name, failure),
            static (_, _) => { }) // The failure is traced before anything that can throw.
            .Run(operation, _ => action());
    }

    /// <summary>
    /// Commands rethrow their failure on the UI thread. Only a failure raised through a command or a command
    /// source, which is a user action, is kept from ending the process: a failure in layout, rendering, binding
    /// or posted work can leave a broken window, and running out of memory is not safe to continue from.
    /// </summary>
    internal static void RecoverCommandFailure(MainWindow window, DispatcherUnhandledExceptionEventArgs args)
    {
        if (!args.Handled && args.Exception is not OutOfMemoryException && IsFromCommand(args.Exception))
        {
            Report(window.ReportUiEventFailure, "Command", args.Exception);
            args.Handled = true;
        }
    }

    private static bool IsFromCommand(Exception failure)
    {
        // The command source and key binding also count: the runtime may inline a short command into its caller.
        return new StackTrace(failure).GetFrames().Any(static frame =>
            frame.GetMethod()?.DeclaringType is { } type &&
            (type.Namespace == "CommunityToolkit.Mvvm.Input" || type == typeof(KeyBinding) ||
             typeof(ICommandSource).IsAssignableFrom(type)));
    }

    private static void Report(Action<string, Exception> show, string operation, Exception failure)
    {
        if (failure is OutOfMemoryException)
        {
            // The runner caught it; hand it back to the dispatcher so the process still ends.
            Dispatcher.UIThread.Post(() => ExceptionDispatchInfo.Throw(failure));
            return;
        }
        Trace.TraceError("UI event '{0}' failed: {1}", operation, failure);
        show(operation, failure);
    }
}
