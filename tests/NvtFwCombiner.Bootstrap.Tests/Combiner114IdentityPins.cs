// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the three AB Merge routes of 2026-12-02 (NT51919, NT51929 and NT51932), and the
/// formal IC publication identity amendment of 2026-12-05, reconciled with the
/// ADR 0089 overlay declarations and the ADR 0090 optional NT51951 LDC input.
/// 2026-12-10: the TPFW naming declarations of the three AB IC rules (ADR 0050).
/// The task-base fixture stays frozen.
/// </summary>
internal static class Combiner114IdentityPins
{
    internal static FrozenDictionary<string, string> BundleRows { get; } = CreateBundleRows();

    private static FrozenDictionary<string, string> CreateBundleRows()
    {
        (string Key, string Sha256)[] rows =
        [
            ("nt51917-ctrlram-replace-alias-candidate", "104120090a3f789344d88da26796be144bffd3013edbde7715c748f5ad95ed5f"),
            ("nt51923-ctrlram-replace-candidate", "73174b6fc1268ccac61c3fa0c6d48d6c42689ca4a62fd116fc6dfd81db677717"),
            ("nt51926-ctrlram-replace-candidate", "a5e095523fcb5cc24a23d10054d5053cf772f2b854239e07c549a799ef74f12c"),
            ("nt51927-ctrlram-replace-candidate", "907a36fb672f252b1dd8fba3781aa0471cea169a88dfb1717f7253bb0616ed70"),
            ("nt51928-ctrlram-replace-candidate", "1d95f857dbfd31c3672c0573f8b0e25d9e207b30eaef8ce599153d4ce264c139"),
            ("nt51929-ctrlram-replace-candidate", "5b42fef1406d65ae61b3d84894a710b6bf8aff9b9fb89f0ee9e13fef55abddb9"),
            ("nt51932-ctrlram-replace-candidate", "d0e3792ee626f7bb164dc9cb216e0e4b231091858d8895b0d8a589057b3a95a5"),
            ("nt51950-ab-merge", "6e0f7f03bd0cb8634922998d6e19cd163ec8ce9c8758aa80b7d094792a5c122d"),
            ("nt51950-ctrlram-replace-candidate", "8cd807d737c031b3001835b1a7fd2e52fab4e75703b3a9f888f93aeb3128d0b8"),
            ("nt51951-ctrlram-replace-candidate", "8c1a829b82c9e308e80ed6e67e149e68920cdd037f796009d20dce1f38730ac4"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }

    internal static FrozenDictionary<string, string> PolicyRows { get; } = CreatePolicyRows();

    private static FrozenDictionary<string, string> CreatePolicyRows()
    {
        (string Key, string Sha256)[] rows =
        [
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "36a043e0eb625a8fcf9402f566e493f66015acc44b90d9430b3b28bae0a6c19e"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "020058524247fa92cf47e31d5a5b25e50947e3c7b95230f1aa04fc0e8ca0580d"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "1d3dbc6f26f155a64b70717d21e525dd90243ad688b42dab8f4b57fd91b14a64"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "df6e80992102e45790e5f5bb6237fd24c44c382123b1fb578c3c0090d292637b"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "573dd8bad416abd9e448a28bc730ac08da5e9eb9cc64251c23d427ba10b5f56b"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "cf8cc72786ba1525be5bb95e5dc056c0b763d64a02d4032aef53bb6dfca3f9a8"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "60db28f7af393f9bcf8b0189073aba65fa9fb2cbfe61295c73832ed13e6725ba"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "933fb81b720728f6b08fb20346d138111cffa155beb55b12671b900390c8b0fd"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "a12f6ba428da5b562b1043eafb19cd51f142fd69ac47e8cf3856b6dc5a914f3e"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "72e9bde408894a89b3a96470d66d3d72e01dd65519dce269af45fb4dcd349b3e"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "7f2ae8c6e38b8154f75c39694dbfe94f23264802547e00829bed555d5250b5d5"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "7f639ad671465d34f37a5b0bd5c3567e98fd8b0258c670dbf5360b61f4cf397c"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "aa7e3b55f8132c03d7341ef8b7cfcdf568bc7219a47628274f9e801eb4530841"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "d1a506a066c043bb35fe948448f8c76afd5d1b147fedc7a351ae05f00063d43d"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "e28e415ad5d1239f378b08251778b372b323c4dccba1d9750b363f65fcea1f27"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "71b881ba276b86ef66608a9831e2b7fc88f8d78a016c3e58fc1ba18ee028cc6c"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "359ec424615acf084015b68c9e178afeed0d96fd485fd45c44247211adf4be2d"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "16ebe787a39fa0b23c5ef87a93ed5178803f2529b81289fe48feb93762122ec6"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "24553bdd8cfd207b08bbaa2f30ee68e55da9b8ed289356e1ada02637e27a8dc0"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "3d1b000f7b757c70a99d494b5333300f5fe6972761d192361cd4161cef885c41"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "8b8319437c764101aad048d72c66239b0c7e7045d34c1fb406d861a870f2e2cd"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "e50e6ceec41228d27abf5008ddae663c7302b78efeb41e302e98acb22fa02382"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "943c992bb5c77491626ce6910ce372c5e8052338e9e11cc92560fdd83898dd13"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "9a0ad5adebb931e8790258e3982ad6530dbaf603ab04a87612628c526e5544d6"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "e43d2e9cf0c2a15376f965933d38431dbb2c7fb196696b63459c72dd0484f1d0"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "91cb45c91aa275af8bfcce27ec4325afbe012aeaa4483c59251596e4d9a73d4c"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "4c356933b31aae6d7b801c6c80c6ba5e0ead9dcb496cacdb6359fc7d00d4da7a"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "d2ba0c19e0c0188bb21ae1e0bda66c4066cc3e753f1e745845d35a7f80381962"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "aaed22695d3649d867f346eed2aed979eebbdd3fa5ad1f918782c97d50f613b6"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "63c9986a43e45437624c396eae5b1ea433297847bb5c1e9cfb67343a6eb41958"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "84d6977f96bd1b3ed6e3d61a4911ab0b784d6f60978858bd1f4e75e2bbdcd964"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "71052ff7ef8e5fe920b3357934c2cc9e08484f2630deb93cff01cc6121f86af0"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "14539c96522b8e0de9cba8a7a8c36f3e65b46069141ac81fbdc35fed100ae96e"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "175e22563070a39dd8f30d77654ef4419e563fdbf1768f464e447ef0c231c605"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "7a4920f4ec076409abf418a0224cded5d1a1f26c67bb47beb752973c3c919fb9"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "a142f0858f40302460eccdeb52ba790c2835c790a6d7bf2cf649295578cb5f89"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "9a8902ac69249a05387b17f27b17f2582e8f62bd5b036532343ed13fd068895f"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "6fd1e199ef60a8fba3c671400deff90bbadb6258ae8cd8e4fda2f8e40e368974"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "da8a01a674bd1071dab945bd85f66d6f4012af4cb401568030d10708d89dae4d"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "55f22d65ef7a160cca636b6f7f1fc06fb22e9dd0c53d4d384bb5d54e1e6d7170"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "0466cb1055edb1f2a02bee10d47bfba56cb5ab1c39166a32e0dfd02d887233eb"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "93e241ad06c378452ee5eda9c44ea5b5a325f30070d40b5da8dec20eddbe9399"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "aa912bc5acb7dcba536857e62281d7aaef700b19dfb52cc9e90acad221d66488"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "6b77bdf9896a8095bde96052e6023ea5f54257dc0f743a195bcd79d520f67b7d"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "a1f2eaad85777327febd7cee2c682f598e91acd12d11ecb61542872bf108991a"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "5a875ff1f83e3892a318bdf2594c0427222e1163b9fb745407594e6ae0459dcf"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "e2d0fa5501c1dbd4c9523273eca0413a729d8cdfaccd3c57871f862018f961d5"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "37f93ca84eabb9cbae28ae5d3371fb4c57b3fce641d43d8276c0157842b5b738"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "c235c433dd8242c23ffd41cf57e207f18c93ee03f10b9d6d798fcaf2ca3025e3"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "b82e67da01eda81fe378c587a42de3295a8b7c1f9e07f68cccbc266086cc1d20"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "c2ef380a03d577be8627e79fc463cbf2ce86bcbf3aa6518356099ec1b3cb3a38"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "7e28fd96c6e8df2f40b6d52a3734aaa6bb63909b71b1164906a0b394b3e7dc54"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "6fa30c4bfd5a9f62195152fa91fbdd37504b369d54565ffbfd506653479db02a"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "fddb7164c074fc2908580fb4fc1415f3765e9a63398ec856fd5a77dbf1c46f11"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "bc4180a6cab771228913481cc145e87e2faed22f40ce9ab5822c810d2700d41c"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "526bcd7e65b1c0d1415911814a401786a70745ca2080589080309ea7292a32e1"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "ad7fb8963622022cd35c9e96ad0461db7a7fd48abf9debaab17dc5b4df9004f4"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "81c96d01f71c3d7fe717bb5d392cab81bb23e8cabd841702d41a99102ffbfbb2"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "dda41c6bce72fba115c4cbbc11420464342ebbd00847486bea173903ab63bac8"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "80514b6160f3c5c452c2a03d7cfcd19865fb6bed7ccf8330eb7e6dd5efbc375f"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "1e0479c70612c24f28a51e6ac4108f6625e775e86f375166c99b9e07e287258c"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "a0c3fcee4fda52ab79054d2412c3b67425d8d24a0991ba99e4f86adcdc40f9e6"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "2f3176f27f4c88c96a135755096836e5b98071a5b66fb9a74153f5bd423c15bd"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "cfb8cce2651b6ab8d1c69fd714aa8f698c975669e1231c02857f4c1ea85f9fa8"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "9810f3222d30c39140dc50c35b7d88c49a0a734776e42100017f1687bd2d4160"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "354ee16f677a211db8d5efa70a7b27f1a54f6e670b4d0c8650aa24aac8a7aa38"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "9643f173ef7dca3103cc4bd03b51dd4e304fa862c0e4259efc0ceecd485f1add"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "a5cd3df9e1f4c0d930e4fd17af818421e2beaa332c7d24797b71c8621bf43fa8"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "9632fd466380c606e0c714db006cc014656d32c7e61af7986aa20fed1838023c"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "6c4a1685a2184ecb78f6801ab1d44c16bbb9cd674b9f7149113fbbd332de8838"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "5ed76ac442cc0c888032f7462d77f5c9288ac486cc7796f9611c0595ee7b18c1"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "54fb538f30ea5629636c4793f73d5ef551877c230e55951ded1020c48a032f1e"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "2b4508ea73fae3abc3a2bf93dca0ac55c9055d6c41c17e5fcc269fa3cf8eea99"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "89301f4e57c923c8de3949b7b704522a3edfaa48faff462546d8594d884f6b3c"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "60c23bf31afc9ca2e88037b1269c859e55297a753384baa4892fa6f29c7264e7"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "09145dbe28231799ad743ac4085c2e09b533d92860b9d671783b4d01d2e956de"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "292e0dec78b60f6e04c1b2dc0c3caaa07fc48a51b9f56946159b22ce231a4065"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "e10328889c12a0461c66079e4dac71676e14be52a9e8c57a15f68d4776cc8aac"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "95fd7f302b1d4ba4752d76ae138a7dd731aecc77e5edeca1558e06c9cb64b2a6"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "e9f156d14a7c6f9b4ba121c8f6c7d943a21dc3322612c5f1ce44de24c1270a79"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "fc1772b906194a678c404f03e6886eef05ebf872a330be5c7e98649cb62066b3"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "9119d12f1225c65c5a9df4455591b56a858c33da5346bbd0c007b6e3028b71b7"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "53c4d5d465e3f224872a51b48af2375b15348690deb6711dd9460f2e9d3de39d"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "5fc248ffcdd4184ed2a9829ddc3ab166d0da8913c18f2d3883d5aa9bc31e332d"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "163d32726724e5e86efb60c21ca7cde885aa10fe587274594082759b9ef6e5a0"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
