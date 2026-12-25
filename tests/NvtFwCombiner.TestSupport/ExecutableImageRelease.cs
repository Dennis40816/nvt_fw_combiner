namespace NvtFwCombiner.TestSupport;

/// <summary>Waits for Windows executable images to become writable before filesystem changes.</summary>
public static class ExecutableImageRelease
{
    /// <summary>Waits up to sixty seconds by default and reports held images using relative paths only.</summary>
    public static async Task WaitAsync(
        string directory,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        long deadline = Environment.TickCount64 + (long)(timeout ?? TimeSpan.FromSeconds(60)).TotalMilliseconds;
        string[] images =
        [
            .. Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
                .Where(path => string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(Path.GetExtension(path), ".dll", StringComparison.OrdinalIgnoreCase)),
        ];
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            List<string> held = [];
            foreach (string image in images)
            {
                try
                {
                    using FileStream writable = new(
                        image, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    held.Add(Path.GetRelativePath(directory, image));
                }
            }

            if (held.Count == 0)
            {
                return;
            }

            long remaining = deadline - Environment.TickCount64;
            if (remaining <= 0)
            {
                throw new TimeoutException($"Executable images are still held: {string.Join(", ", held)}");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(Math.Min(25, remaining)), cancellationToken);
        }
    }
}
