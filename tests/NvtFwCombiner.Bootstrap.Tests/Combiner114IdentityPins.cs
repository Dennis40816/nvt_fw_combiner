// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the three AB Merge routes of 2026-12-02 (NT51919, NT51929 and NT51932), and the
/// formal IC publication identity amendment of 2026-12-05, reconciled with the
/// ADR 0089 overlay declarations and the ADR 0090 optional NT51951 LDC input. The task-base fixture stays frozen.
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "aca7f29675ec6637108050094a0c9c93fd6162a5c88b6d38fc87195b7471e360"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "9debad41351984d711723d785327b2b7f7d424a7757a9df4649ff3c8ad85f887"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "6c5cf855ab38f3ff0166a16e028975b4448238824256ccd06010e9bb7be01c2b"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "a651af62220a4fc3a1a6c4962f447a530f51a35fbc092c730fbbaab95b894c8d"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "bd1b79c18bdb1203d669f0e395472a06a0d3379cfbb115791ae9e24f88c47744"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "fd3c351dda2bceb5f764c75ddb052eeb35370f6d31e2b1c9fe63964221c6fcdf"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "60db28f7af393f9bcf8b0189073aba65fa9fb2cbfe61295c73832ed13e6725ba"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "933fb81b720728f6b08fb20346d138111cffa155beb55b12671b900390c8b0fd"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "14887b1c21fc22c9aff08d94ef0dc795c7d907712f3b583cdfda041fc3e5dba6"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "381108c9d6ce284ec9a8be4b172a504207d9e8eff78023b1245230ce448fa432"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "4c0798833d3f757d46cf44fa49083feee5a581077a40476d6eb68e16ae7f3b35"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "9c3ad34d7c88948a1415f49fd0133a6ad793a7c708ee0e003d3b82e20b27590b"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "50d33f1e7f7c21836da74b01f4735b4acf0b50e24a662936a698605985d7b8b7"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "ba855d8de66113c8dafe6661064e6b0be346908ae3a8861eed722092822a1150"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "549afceb6579f7da0c7e2914213e86a51558247d08532c3e5f0ce1b42b01bfc8"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "a100a08e66004770b93a8aebd56c3fd2506901812095edd386e41ea8174c48d1"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "7c185d1a5e7077dc3c4a7bd75600ec6516445670d990cfc893d71a9d1293315b"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "16ebe787a39fa0b23c5ef87a93ed5178803f2529b81289fe48feb93762122ec6"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "24553bdd8cfd207b08bbaa2f30ee68e55da9b8ed289356e1ada02637e27a8dc0"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "a519ed023d831b25aad7e44810c33029fe64fd5a30cb3f99834df1ac2b0e4c0e"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "587767115659b25842841ceb8c8f03c4a0b33402a324a489644ca408f9044f0c"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "71e5611b2ad5ff0887fc27d469cf2b91a71df2de42b148ad8ae1c4885805ab08"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "624e2b44d4eef58a10e109a6fffaee1d24e66cfd8b6275d7bed12b50ff808cf7"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "3f832f2a6b024f89061a23083ac4d662c9e9a0293db486bd6d393a08475050c4"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "fdeb7fdea6e22b205aaf6bc87fee589dd7179b3b5ae5ce2bff96a62e3df1c59d"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "e6521168ca18c3ce4414fbf9427fee0232f622cae422aa930585599f5249eeee"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "a62d8021ebf0adf49ef936da39c28ef6f3c49ee87be1730ee7e091ff3da3de3e"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "d2ba0c19e0c0188bb21ae1e0bda66c4066cc3e753f1e745845d35a7f80381962"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "aaed22695d3649d867f346eed2aed979eebbdd3fa5ad1f918782c97d50f613b6"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "63c9986a43e45437624c396eae5b1ea433297847bb5c1e9cfb67343a6eb41958"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "c9b2ccb0452db2d6cb8d5bf797808580c8781e6851f6a9477b9a6b349f161918"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "44dcd8889d6c0deb5c9f75651c4b70cf77f34d621655086ce7d148b4d2376d4d"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "976fee194d95230cd774c400303a7b63e938b1835ffabb1634f9d419cf17769a"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "102f02a4f21e763e0c201d43181baba7530d0f9583191af4a76977970ce1247b"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "0b046846922ea77cb1c24576478e58c6351a2bad4643cad44bfc5d88f182101a"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "7c061d201044cc93c14b53b7cbfd9da6c8f5c45896d94fb7fb13ff10e8eb61bd"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "9a8902ac69249a05387b17f27b17f2582e8f62bd5b036532343ed13fd068895f"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "6fd1e199ef60a8fba3c671400deff90bbadb6258ae8cd8e4fda2f8e40e368974"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "70980c5dc574fd6954f4ad5525fa0c831c856d3b6e2a836f2cdc252222e0b250"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "d35ce2516075fe7952485f3b2b03247e75fc64e7286a8579890e3ee3b0915ea8"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "197450940483c63f16314ae22f2ebd777e8b64ccd71f7c1788ab042fbdc11d2f"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "39793495fb4fd8b34db99141192b855419d6f8f0d73dc45a0a1bed3c60ab3e14"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "63ea204471744a65eb529be865805ec5b680170cdb867fe3823bd3cb99c6cb6b"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "a2b9463caa808579340b8d4c4aaa64f47f3c3614c215c4ba3f23ce9bfd67e6bf"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "a1f2eaad85777327febd7cee2c682f598e91acd12d11ecb61542872bf108991a"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "5a875ff1f83e3892a318bdf2594c0427222e1163b9fb745407594e6ae0459dcf"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "09d92b012a35a8ec2d223faeea399a175f722c7f2f6e1266679df05d46c0a63d"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "3b7f4c28bc968c54f90c12404afda522e7f0d61028a934e08c182a302c8ac8a2"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "b25666f03132413675a45d8a0cce76cc4985296eaf01ebf73abe78f5f736069e"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "e7890b89a0df65ade7eae937855365e03338014227a366e3bded41a2284f81e3"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "2ce3fb769edf16c1a9fa97bff376d414954b27d3a8d900fa7fe2cc286ef528e6"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "8224f83d797606c64d6cc09579f9e31182ffe98de4d9629caabd1129b87cc6b1"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "9de38dfc31ebdb4ee37cafb1295ee4d47f529d1f5abd012f68a5e5f881acf8ee"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "9d4ec9ad9e164c47c9b522301b8cbaad39302e16e1066a6b654a30505b0fd0ba"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "d14f6585379dc9a5c94575a965f28e56db0b895fdc49fca7901c21b25845b6c5"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "2eb9d0fe1ea5f9a757acbca7e0fd933c270379f3a319dc1fe6f15c627c52870f"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "b6605daf3f05f4aea9a25f9db8b3b62493d9a0ac1fb1db78c8065c7339f58b6a"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "b01831f7ef0bd7d0fff4a30860fe757bf13cd7b86576d2f2b87c4e6def84c7c9"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "ec7a42ead012ba6e1d3c20e38520e1963f526f5e83755f97e29d1a943dee84a0"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "6f35a926dc6fdc56d8ca0952ababc667368a3dd42e28fda046d12520f819dd38"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "92dd6d16b65961518d8dcb467977915a69dc1ef5f0bb1c92ce16a0bda233cbf2"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "3d4830a7143432bebeca2168ab15ba3b14039aa7015de025a17b1862845a8f55"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "bcc0866e0bbb168afd9ef086561b94d1fda5d49b1792e911a4c1c889fe9038e2"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "aebfde5b4914fb2035cfddb12b5d90911e22e1ee0fd14de7ab7f6e64dd06d960"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "12f9dd94dcd535f63b135338eaeba9476c9bef133db0aa1417a6f47628440023"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "6ac8fe2948d6b71e67a1bd236fda856d710eda56cc68f93b4196e7a81133d7be"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "891d99d3bf53b80515a152946042f6fe3827e0b69818e0dfdef5cf0b248ed4d0"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "5162e5c8301cddda992b51961538ad143a134a6e453e952650d9cd6b87fce3e1"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "59f51ee9ff0e550a8cfdfc5d7bd04bc5918067c36a459a1ed4a9c7ec69f875a4"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "e1939b73a04edb6420be83c42d60b9a192090700251265f6880f90ec7ad3c70f"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "6f5b04c24e48b10f0ba980fd625c81e8143ac0813481ecee29bbe73d3e952a2a"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "561c3187f52be9120720790c363ac51eb152bacb8e9118d7b80e21c31f2cfe44"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "70ad78508a6a680b2a0cba90d859b2e96c707e2710e6382a7c48f4c2425e5c9b"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "d354d0c7c5fbe2cc736e7c22cd7aa45961e8ae86d53849f70cabd88a8faeb6fc"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "4f06a29a4af24e783f7bde32922b0028c0f9f20db09fecef8c561cf26b4f0bdf"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "0dc0c2b1f60c172af24d83373deff679297901671e91e6bd41c3858b85d94adf"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "f84b785e2e608099fa7eed01bdbe1ea7dfffe39046d9bc167e09cf404b2a86ea"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "f4d452a8f52d9f7f293749f9b3e1226e8ed0515b43254c50aba73b0f25b33508"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "e7434aedba51e93e66f1979dc8ad51d31d053bdeac033b596c4c41a62fff0931"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "a833c474dedbcccf77335ced019e8ed1bc77ec763b7cc398f91783054da34548"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "94a2cd3a36a97d00d0f04fdc693a24d63cd70dcd98d765f9db1c69f9d5fb6010"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "1e54e30e3bd87ae51b22ef59b6553fa2dd057e05181d3f87b274944bbe0c2125"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "9a14b9193d371e65d68381a94ac271e8384e1996060dec59e6ac07b6ebbaded3"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "4c56e81a06d03b5e191b218af35a511c37bb6ea5f910923f52717945580bbf37"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "fbcbbb27f29a2d246137d891f5cb441fc51416839cabb3eafbbfe60e8073c276"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
