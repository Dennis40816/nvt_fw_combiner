using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;
using FirmwareSources = NvtFwCombiner.Infrastructure.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Shares identity-only policy rebinding with the isolated V2 evidence host.</summary>
public sealed partial class CanonicalCapabilityCatalogMigrationTests
{
    // Frozen publication pins from the same V2 baseline as the embedded policy.
    // 2026-12-13 item 44 (ADR 0099): the retired General Replace route leaves dynamic-routes,
    // disclosure and selector; catalog changes only dynamic-route.count (87 -> 86).
    internal const string V2PublicationSha256 =
        "84e52ee58fb2ed95628def8fca1e9811da52f52aae3f4f85faf604b2f04c62ed";
    internal const int V2PublicationLength = 517_043;

    internal static readonly (string Name, int Length, string Sha256)[] V2PublicationSections =
    [
        ("catalog", 341, "961c1eda5cc38247fb35885e9905784e997494e0dc47beeb8282f19302170461"),
        ("static-routes", 108_496, "2da94d1a2506fcbe645372dedcf70aa7aa779ef489b10749bb2c4fb47aeed5c5"),
        ("dynamic-routes", 270_446, "1e6acba3d9cf34cc30237b5a9ba0242cf7a51425b363fc497b1334c551e4195a"),
        ("full-image-plans", 106_364, "0a9e02a08be9feade8e7a2c1cd1e553166b40f20fd802d57e85f78eb88ddf0a5"),
        ("disclosure", 19_963, "861d149844d65715e1a415faa822a652e46b9ebbbdbd8dbf41b9aafd407bca66"),
        ("selector", 11_409, "e6955b2b076fe68e3fc53ed65f069f5194ca074c0466f37a70044cfbd17ff031"),
        ("certification", 24, "eb0edc192f3394a161de752c7d53cef86dd32bf94e352929b9f715db1efd5353"),
    ];

    internal const string RetiredRouteId =
        "route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k";

    internal static CanonicalCapabilityPolicySnapshot LoadV2Policy()
    {
        // Frozen policy bytes from 13073b91b67a4d8542856747ca6310c6e5bb8833,
        // docs/contracts/canonical-capability-policy-v1.json; independent of the IC release pin.
        using Stream resource = typeof(CanonicalCapabilityCatalogMigrationTests).Assembly
            .GetManifestResourceStream("CanonicalCapabilityPolicy.v2-baseline.json")
            ?? throw new InvalidDataException("The frozen V2 policy resource is missing.");
        using MemoryStream bytes = new();
        resource.CopyTo(bytes);
        const string sourceSha256 = "dbd8a1b8f19b56f1dad4aa472b412bbe1bff4b2f5d0a6494e8f8bef9da3c739d";
        byte[] original = bytes.ToArray();
        if (PinnedJsonCatalogLoader.ComputeSha256(original) != sourceSha256)
        {
            throw new InvalidDataException("The frozen V2 policy resource changed.");
        }

        // Project the renamed workflow on the comparison copy only, after verifying the frozen bytes.
        JsonNode document = JsonNode.Parse(ProjectFrozenIds(System.Text.Encoding.UTF8.GetString(original)))!;
        JsonArray routes = document["routes"]!.AsArray();
        _ = routes.Remove(routes.Single(static route => route!["routeId"]!.GetValue<string>() == RetiredRouteId));
        byte[] active = JsonSerializer.SerializeToUtf8Bytes(document);
        CanonicalCapabilityPolicySnapshot loaded = BuiltInCanonicalCapabilityPolicy.Load(
            active, PinnedJsonCatalogLoader.ComputeSha256(active));
        return loaded with
        {
            SourceSha256 = sourceSha256,
            Routes = [.. loaded.Routes.Select(ApplySourceRebind)],
        };
    }

    // Only frozen test inputs retain the old spelling and the 13-character route component.
    internal static string ProjectFrozenIds(string text)
    {
        return text.Replace("-13-general-merge-", "-16-customized-merge-", StringComparison.Ordinal)
            .Replace("general-merge", "customized-merge", StringComparison.Ordinal);
    }

    // Item 44 changed the NT51926 family. Item 46 changed a schema shared by all V2 bundles.
    // The checked resource fixes the original rows. Pin current fingerprints independently of the loader.
    private static readonly Dictionary<string, string> SourceRebinds = new(StringComparer.Ordinal)
    {
        ["route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k"] =
            "39e7f76885a72e8ea9d15bbab824662bf02e22dffeb92412447f4708c69c7463",
        ["route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash"] =
            "841ea471fca6c656ce883ea28c58afed3fd0a2dd833fd4f085e4ac22fbf07211",
        ["route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k"] =
            "31319c1117f442f2eb3ace7d34d0f4b6600931219262421f35035af2c95ca6dd",
        ["route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash"] =
            "5469481d0d51399041f32a26287f37f351751414848eebcaf3aa029e06131aea",
        ["route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k"] =
            "dc4918a786262b8e37e63ba57a1d4aa26cdf6a4fb5f9cac8996a6ce007a4e67a",
        ["route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash"] =
            "a475d940b81345b6b12dd38ea64cf1554dd9049ef712cc4b823ed06d077ccd9b",
        ["route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k"] =
            "cddedd76c07767568fd7893de6ebe5874946c74255ff9460687c9d27d6221d89",
        ["route-7-nt51917-16-customized-merge-14-not-applicable-7-generic"] =
            "80dd5309e1eb86aa9ebf47392780c66ca0dc9799a7edd843a2e8b9da2198cd35",
        ["route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k"] =
            "df75caba58e6350928d98e3ac72d164982ea992923fccf3cb99a988f2303a300",
        ["route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k"] =
            "a965c2c823bf4491b81824ef85df6e2886110b4f53b537d8853cfdec664223c6",
        ["route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash"] =
            "766ff0126e49aae77d9cd8ca4805a47d268793f9b8a1c479f961e3748530ead3",
        ["route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k"] =
            "efdf3d57470e5d4c9e548c162b43355bc0e0305cb92e42da92b4fbaee933fe4d",
        ["route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash"] =
            "95a88a569347d654806962b19af0f1eb5600559de728ade2b047b261169dc514",
        ["route-7-nt51919-16-customized-merge-14-not-applicable-7-generic"] =
            "3d5c79870159cca94514ccc718cd452da943722f8703a5549b86b5caccb6eaad",
        ["route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k"] =
            "adf9224e6726b4a2efd3f3d6fd17ea900090a9b1de8cd1a466293ed5d0b16ec1",
        ["route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k"] =
            "9445199559d77b1080a8155a201b7429fa4aa03ed48fca26d2c85732873a71df",
        ["route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash"] =
            "db8faced329d5496285669c4a75404df5cfe82acf333164ccf132f1657e393ba",
        ["route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k"] =
            "8df15fa9c5300d74e2c089b88273240717985fc60fed1a247c3b31e67d4c932e",
        ["route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash"] =
            "ca7a54d33b1f5d11bcb05af3032ea8557af70fae1518e7d804e797739adcfc7d",
        ["route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k"] =
            "cd3324b38ac8987441751e2ec8328ec7059971f5d9c7602794e9318029033de0",
        ["route-7-nt51923-16-customized-merge-14-not-applicable-7-generic"] =
            "80eb775c6b2ed08ed4216b4704bfebe0b7ec55e663a105cf813a9944f4f05ae6",
        ["route-7-nt51925-14-standard-merge-13-selector-free-22-nt51925-common-fw-256k"] =
            "c04a1908892a6171aa456b96b9df951a70ae2cbfd37a74bff3f997288eb97cc3",
        ["route-7-nt51925-15-ctrlram-replace-4-1-ic-41-nt51925-ctrlram-fw141-single-tp-work-192k"] =
            "524d548562ce7683960de884e0a7b8137eec8884f19bcac9cd08292e49b2349d",
        ["route-7-nt51925-15-ctrlram-replace-4-1-ic-41-nt51925-ctrlram-fw200-single-tp-work-192k"] =
            "dd8738e6dc4d724e0ce3142d5d0fee26740e7c551ff518117528c2484b4fc8e9",
        ["route-7-nt51925-15-ctrlram-replace-4-1-ic-44-nt51925-ctrlram-fw141-single-full-flash-256k"] =
            "04064de6ad4fd0ecb43348578a4df5e4d07f7d3c85dbd09da2af3aa968a2ec8d",
        ["route-7-nt51925-15-ctrlram-replace-4-1-ic-44-nt51925-ctrlram-fw200-single-full-flash-256k"] =
            "999ddc446c88a314ea1b923ba6e29ff1c7945c0cbd5a2074a9cb4f104d1c79e8",
        ["route-7-nt51925-15-ctrlram-replace-9-2-plus-ic-42-nt51925-ctrlram-fw141-cascade-tp-work-192k"] =
            "bbb3d35fd87a2512a4ee84a2d414e22d3e1d39f6253f8089e97573356f070eda",
        ["route-7-nt51925-15-ctrlram-replace-9-2-plus-ic-42-nt51925-ctrlram-fw200-cascade-tp-work-192k"] =
            "cd6661a534f51f4920fb503cd27032dc2890165435c9eff27e8bcfb9dd4566ed",
        ["route-7-nt51925-15-ctrlram-replace-9-2-plus-ic-45-nt51925-ctrlram-fw141-cascade-full-flash-256k"] =
            "39388de4e45c57edb4b44b0cfd832c1de378e8237dd88b0600ddde52420c473d",
        ["route-7-nt51925-15-ctrlram-replace-9-2-plus-ic-45-nt51925-ctrlram-fw200-cascade-full-flash-256k"] =
            "59db21b7657f476fd9cc0d3c6555df4c95dcaaca9330e6b3795cc82df0a2f6b6",
        ["route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k"] =
            "d1b205b9a226434aa95bf29ac1ea9cc86f850c4b3e992fbd96a9e8bfad4dac7d",
        ["route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k"] =
            "75f7cc7d77e11f59e1219a825c5c67cac091cdfe77e1ee3a17fa3b14cecb9301",
        ["route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k"] =
            "3d77e885bb96a414cbb764d392bcf947d1cc246e4cbe8f9a995949c8acef3392",
        ["route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k"] =
            "ce706469d97545efd149941be3615ba4e9a9ea0540d0dba830ece9ecb82d183d",
        ["route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k"] =
            "1d7fbd2110f550c7d6b6ee4dba6285ed2f2b7f31e1ebd897bfb47747cd3a54c8",
        ["route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k"] =
            "aa3b855dd3f875d38ea1022e8165749e62212038dc2d58ce31195f7d1018b1e5",
        ["route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k"] =
            "a2e108688d4488281d631e8e144976d128b39fad01c8d2f017bb0c7ef287d749",
        ["route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k"] =
            "146c9baa31a9804e6e175848760a5fac30b666b09704872d4c9af4d8e7a4f577",
        ["route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k"] =
            "aa4a056d9e813975703519b854c3301c97f652be05509e310ad089cedde94e32",
        ["route-7-nt51926-16-customized-merge-14-not-applicable-7-generic"] =
            "2154040a77d6a01b4f0e8b67e666b3f1c28a059ed03bdd9fcf6543e1b2dd4a89",
        ["route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k"] =
            "b04eaf2917ea0e479b66ce8f264d0d85b10c775058cef14fb2433c54cedcced1",
        ["route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash"] =
            "67e076d704914de84e77ca69bfd089574dfb78b528fc3de4bacacc057974c93b",
        ["route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k"] =
            "b80e160facd13ca28bfc9f62299eb71d04cb484c61278326c09a77719209d0c7",
        ["route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash"] =
            "9bafc734b8041a86de3a47de1379c13c5495f47d1d6f0012da5a3df11f9f7b25",
        ["route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k"] =
            "14c2be9ca5c1c630b9dcdabb986159bbab7b3b39460316a61b057ae583bde3f8",
        ["route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash"] =
            "15eefd63025112a5f02a6aede756bb4a348e9e1ae99d50784c9b66144081b5bf",
        ["route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k"] =
            "3a7ccd7c57c79174a4a7ac6dcf68fb8f7235537cc9f9f2c0ced75950ea99f98c",
        ["route-7-nt51927-16-customized-merge-14-not-applicable-7-generic"] =
            "99e85a40dec0e92fc35c2d934cca49132bf7db9e943f58bde2cf0577d81678a9",
        ["route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k"] =
            "b3e6718c04c23e2390fc13a4b19e812de0bf42c141acdcd2ed879f81552fcd40",
        ["route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash"] =
            "306ad7279a3a26e19b9662434faeceaa3ac051a3554e4f622c365c95ea29af50",
        ["route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k"] =
            "a122a101fdef4df4043d2f5df5d4cd9655625a751e04810d473f2d51884e3ce3",
        ["route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash"] =
            "e34bfeffd8e86a764ce7a161f8d13db5b1147fe175d365bf47c6b235cdc4e7b2",
        ["route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k"] =
            "9216a55ada1cd2189a5bec7957c4b2d4c8933eff0f3ff99b05b34ce1d3156ac5",
        ["route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash"] =
            "fd449034fc782eaf4d60777112d6bb220c0b3d50a33c6cb1d8f7a0c7f27357a4",
        ["route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k"] =
            "194eb7ac5f68448558f079991c29a846f653881d4cf2551cc1abc1210c70800a",
        ["route-7-nt51928-16-customized-merge-14-not-applicable-7-generic"] =
            "86ee906c091ff3c578e410b47e4b85ef25410516b173bd0815f16497839bb6ec",
        ["route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k"] =
            "45d980411e0a32d29ca841ee925deac25b2a799a8b244818ac2eb59cea231e18",
        ["route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k"] =
            "3342c8ae593bad42d311f0eebe2585637bafaa863f94be5ff1595e97600b6a9b",
        ["route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash"] =
            "5486578f2b9d339f6733a74883be2bb3cbc501fdd48f82f897c340edaa5eef63",
        ["route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k"] =
            "d8470f27300938342176fc87137ad5288a5620dd8fd2d4fe438696cd38c0f7b5",
        ["route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash"] =
            "a85948e8fcf7a276d685285548a5b41d744e6c9769deeb88a8cbcf9ad533489a",
        ["route-7-nt51929-16-customized-merge-14-not-applicable-7-generic"] =
            "ffb227d45854c10b03f7dcfa9e1f6e21bb4bd1b033e66a107e7231d5a4ac3b5a",
        ["route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k"] =
            "ae432addc2f6562d29c3021175751165e47e6c7cbeac83a994b779430e64eec8",
        ["route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k"] =
            "0e521d8639a85185422b7aba58470bdfa3744f2f875506a2ff3cce328129c8da",
        ["route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k"] =
            "273e6b416d1a8f20429f4793408cb1244c3545a181b17ea1a37c6328f5483a5e",
        ["route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash"] =
            "3dafaacb0f46b18c3544fda00cecd1ea133f2c91cc9d09258cca82610efd9552",
        ["route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k"] =
            "6181b292c20be766e00ea1979bea3ee1244322d814c164a8a53afe97d9f7241d",
        ["route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash"] =
            "546c779800f8a8cdc3c0895b6837472e60fe3df7a8af0b2040da25e5f0f984e8",
        ["route-7-nt51932-16-customized-merge-14-not-applicable-7-generic"] =
            "e15e734e8f476631fd8d82506ff8125ac7178408b721e997f59bedb5a3570134",
        ["route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k"] =
            "9475a5911c512c9f337ab54681759180ae496875e14b6485360b8543013dd6df",
        ["route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k"] =
            "53f28d72dc83203d3fc8b35684e8c287e35c9ec227d057951007137be367bc34",
        ["route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k"] =
            "09eceaa9ecea3836710a67a7a9a9ee1937041d0d776b74dc5fa225ba252515c7",
        ["route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k"] =
            "2b2e542e632fbab95423e02a94f706356e68063d6367e10e5947b899ca4a6aee",
        ["route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k"] =
            "ccb54d903abadce1eb58097a36614d211ea229599b3552a9ab8e38d7a65cd186",
        ["route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work"] =
            "e09e4801ff1086cbba106fa9f6f8ea7f3c993a1ddca877b72ad2b55465af5d67",
        ["route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash"] =
            "e75f0555fc0f5b73b3e3f9409b78f6eb46c5f269bbf931c8d7447b993d9712b7",
        ["route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k"] =
            "b966064df01ca46972ff53894b975c361f9498372ed5474767fd306c9e13101e",
        ["route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work"] =
            "80f51bc64e0730a057590b165dc031e6682804164e80bb0b9cc60abf5872d815",
        ["route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash"] =
            "b0dd0dacc6c07ee23b2d4f80d7d8855430cb9ae093df3c0678f6248aeddfeb65",
        ["route-7-nt51950-16-customized-merge-14-not-applicable-7-generic"] =
            "4c4a17d3f3f086733110fc57634c4b97721aa2961d1ccca1915217761ccbc188",
        ["route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps"] =
            "3608d37a556f96ba05f18a0ad2c75275e11858d92fb0ce07d321dfb5c4ff6eaf",
        ["route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps"] =
            "eecbffbb8f998e514e6374a555b6cc0c2ef85f7650692e7aa70b7791b7efbe76",
        ["route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k"] =
            "2069d0323d924398b00a904afa039641e1f389b5a19a7db2fd9f82a360171488",
        ["route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k"] =
            "73fcc0fe1afd11a35fd761ae94826b64401683d8523d548d6deb509b99767158",
        ["route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k"] =
            "9ba14eef0ce71635f4234ca6a6e758883cf1ad4e07de346b30967eac691a1e0c",
        ["route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k"] =
            "534bea4ca26f3512af7b2739e63ec890389f7d009f97d5ad1a3023413d5334eb",
        ["route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work"] =
            "f6c4a888abcbe53018abdf076663d7d846665363a0e23cad957026da10112421",
        ["route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash"] =
            "c5029007c4fead5999ac176ffe9d43cd3a164dfdca63c31577b37b59ed6fa549",
        ["route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k"] =
            "1206f3cb024fc58dc18d1b49a0b86b6a12c041b8bc8a06663cb01ee299ef09a5",
        ["route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work"] =
            "a9e95a041c239078443c037326b011c72a5a88750c7dfcd865ddbd52e4f8c222",
        ["route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash"] =
            "e6d54e85a4bad610d36759194980d6269b166d87163a8f5fdf8f5942392c1ed8",
        ["route-7-nt51951-16-customized-merge-14-not-applicable-7-generic"] =
            "514ec0db95a3eb5ca4cdcc624950dfbbefb6ec8fc2cc5a0e9dc9a7f5882a2333",
        ["route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k"] =
            "9e55977017aab23533caa765b90d640bc63db509ff5d1468f346403cfb4a1044",
    };

    private static CanonicalCapabilityPolicyRoute ApplySourceRebind(CanonicalCapabilityPolicyRoute route)
    {
        string current = SourceRebinds[route.Identity.RouteId];
        return route with
        {
            CapabilityFingerprint = current,
            Authoring = Rebind(route.Authoring, current),
            Publication = Rebind(route.Publication, current),
            Evidence = Rebind(route.Evidence, current),
        };
    }

    internal static ICanonicalCapabilityCatalogSource CreateV2CatalogSource()
    {
        FirmwareSources.V2BuiltInFirmwareSource source = new();
        return CompositionHostServices.CreateCanonicalCapabilityCatalogSource(source,
            loadPolicy: () => RebindV2Policy(LoadV2Policy(), source));
    }

    internal static async Task<CompositionHostServices> CreateV2HostAsync(
        ExternalProcessorEnvironmentLoader environment, string localStateDirectory, CancellationToken cancellationToken)
    {
        FirmwareSources.V2BuiltInFirmwareSource source = new();
        CompositionHostServices host = CompositionHostServices.Create(environment,
            () => RebindV2Policy(LoadV2Policy(), source), localStateDirectory,
            builtInFirmwareSource: source);
        return (await host.ExternalEnvironmentLoader.LoadToCompletionAsync(null, cancellationToken)).Succeeded
            ? host : throw new InvalidOperationException("The V2 baseline external environment did not load.");
    }

    internal static CanonicalCapabilityPolicySnapshot RebindV2Policy(
        CanonicalCapabilityPolicySnapshot policy, FirmwareSources.V2BuiltInFirmwareSource source)
    {
        return BuiltInFirmwareComparisonTestSupport.RebindV2Policy(policy, source);
    }

    internal static PinnedCapabilityDecision<TValue> Rebind<TValue>(
        PinnedCapabilityDecision<TValue> decision, string fingerprint) where TValue : struct, Enum
    {
        return BuiltInFirmwareComparisonTestSupport.Rebind(decision, fingerprint);
    }
}
