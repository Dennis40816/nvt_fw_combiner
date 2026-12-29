namespace NvtFwCombiner.Infrastructure.VersionManagement;

internal sealed class JournalNames<T>(string error, params (string Name, T Value)[] entries)
    where T : struct, Enum
{
    internal T? Parse(string? name)
    {
        foreach ((string entryName, T value) in entries)
        {
            if (entryName == name)
            {
                return value;
            }
        }
        return null;
    }

    internal string Format(T value)
    {
        return entries.FirstOrDefault(entry => entry.Value.Equals(value)).Name
            ?? throw new InvalidOperationException(error);
    }
}
