namespace NvtFwCombiner.ProfileContract.Tests.SavedRules;

internal static class SavedRuleV1Fixture
{
    // Permanent new-format v1 compatibility witness. Future schema changes
    // must migrate this text rather than rewriting it to the latest format.
    internal const string Text = """
        schema-version: 1
        rule: "user-demo"
        ic: "DEMO-IC"
        layout: "flash"
        base: "merge-demo"
        content-hash: "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
        settings:
          -
            id: "enable-patch"
            value: true
        inputs:
          -
            id: "source"
            file: "input.bin"
        pre: []
        steps:
          -
            kind: "fill"
            to:
              space: "output-image"
              region: "flash"
              offset: "0x0"
              length: "0x10"
            fill: "0xff"
            overlap: "reject"
          -
            kind: "script"
            name: "adjust-header"
            parameters:
              -
                id: "count"
                value: 7
              -
                id: "label"
                value: "demo"
        post: []

        """;
}
