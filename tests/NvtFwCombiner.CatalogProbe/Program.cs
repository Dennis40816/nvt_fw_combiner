using System.Text.Json.Nodes;
using NvtFwCombiner.CatalogProbe;

try
{
    string mode = args.SingleOrDefault() ?? "ic-base-inspection";
    if (mode != "ic-base-inspection")
    {
        throw new ArgumentException("The catalog probe requires ic-base-inspection.");
    }
    Console.WriteLine(IcSourceInspectionEvidence.Capture().ToJsonString());
    return 0;
}
catch (Exception error)
{
    Console.WriteLine(new JsonObject { ["fatal"] = error.ToString() }.ToJsonString());
    return 1;
}
