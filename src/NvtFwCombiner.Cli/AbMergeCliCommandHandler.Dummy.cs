namespace NvtFwCombiner.Cli;

internal static partial class AbMergeCliCommandHandler
{
    private const string DpModeOption = "--dp-mode";
    private const string DummyAcknowledgementOption = "--acknowledge-non-tp-ff";

    private static bool TryParseDpMode(
        ParsedCliOptions options, TextWriter error, out AbMergeDpMode mode)
    {
        string token = options.Values.GetValueOrDefault(DpModeOption, "normal").Trim();
        mode = StringComparer.OrdinalIgnoreCase.Equals(token, "dummy")
            ? AbMergeDpMode.Dummy
            : AbMergeDpMode.Normal;
        return mode switch
        {
            AbMergeDpMode.Normal when !StringComparer.OrdinalIgnoreCase.Equals(token, "normal") =>
                CliOptionParser.Fail(error, $"{DpModeOption} must be normal or dummy"),
            AbMergeDpMode.Dummy when options.Values.ContainsKey("--dp-ab") =>
                CliOptionParser.Fail(error, "--dp-ab is not used with --dp-mode dummy"),
            AbMergeDpMode.Normal when options.Flags.Contains(DummyAcknowledgementOption) =>
                CliOptionParser.Fail(error,
                    $"{DummyAcknowledgementOption} requires {DpModeOption} dummy"),
            _ => true,
        };
    }
}
