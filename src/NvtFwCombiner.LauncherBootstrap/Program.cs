using NvtFwCombiner.Infrastructure.VersionManagement;
using ImmutableBootstrapExitCodeCodec = Nvt.Core.Launcher.Transport.ImmutableBootstrapExitCodeCodec;
using ImmutableBootstrapExitIssue = Nvt.Core.Launcher.Transport.ImmutableBootstrapExitIssue;

namespace NvtFwCombiner.LauncherBootstrap;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            var options = LauncherBootstrapLaunchOptions.Parse(args, AppContext.BaseDirectory);
            return LauncherBootstrapRuntime.RunEntryAsync(
                    options.ManagedRoot,
                    options.StatePath,
                    CancellationToken.None)
                .AsTask()
                .GetAwaiter()
                .GetResult();
        }
        catch (ArgumentException)
        {
            return ImmutableBootstrapExitCodeCodec.EncodeFailure(
                ImmutableBootstrapExitIssue.InvalidArguments);
        }
        catch (InvalidOperationException)
        {
            return ImmutableBootstrapExitCodeCodec.EncodeFailure(
                ImmutableBootstrapExitIssue.InvariantViolation);
        }
    }

}
