// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the three AB Merge routes of 2026-12-02 (NT51919, NT51929 and NT51932), and the
/// formal IC publication identity amendment of 2026-12-05, reconciled with the
/// ADR 0089 overlay declarations and the ADR 0090 optional NT51951 LDC input.
/// 2026-12-10: the TPFW naming declarations of the three AB IC rules (ADR 0050).
/// 2026-12-11: the INX vendor options files change the IC tree digest that CtrlRAM Replace identities bind.
/// 2026-12-12: retire one route and rebind the retained IC tree and NT51926 bundle.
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
            ("nt51926-ctrlram-replace-candidate", "950750970100f0bbfee29da2da94fe8a4f063362493eb8c7cf0cef9d6e90a111"),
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "d0b7612f670ccf2264cf1d446980f88b49728a2fef69351d979391b772a95a5a"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "cb505244d00e9902e6f38e2b76368828b53f53e26478db4868c009504146550b"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "97b499deeaa3fbd2eff28f6add3c73d78e4ff86062db930265320d6cc32cffde"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "7aeb48a29072670ca29affea17a0a08e7ecd58fb596a8cf83ac6101006da10c0"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "4105cd4b97cb179b966d1f1957f14a21777adef0a5a3051542865f7e91e9bee0"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "89768e5aba5212fd6ee5c56ef9e57c8727bdddebf8327ef1b49ab307b522ff82"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "44d36cf5e2cd27a6da682e4ce75a8cee762541f2a1ae9d6475f2d4c209142936"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "afa6b9a60defcb2ba153abffa04e3d2f1b2cb8117c0886a36e6e090b99f6276c"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "90f34bf16ad415f4d31e45511f8caff0071c32c00e6a8e799cf2737a9864f2a2"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "c70a50d9b3bc564d0477240195064c793c00c074512dcad7b4a51de271078d38"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "2f6d3f7519d60461315a610c5b5b32fbb6609a4b315b1f2daf8699aeb37bc41d"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "a6b750f6072abc8d8e930eee00bcf8ce84e1b482b315ff36980b46c9ee1becf4"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "dd81aa33f68a55ec672279912a1994a2076d25753c95eaee7773a2fc40b9bb32"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "c03b4e86f70ac62a712bb241e387223308fcb6236a3856db64e5060cd5c5ff7c"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "80b2b4727f7c0f3c1d704a00aac686c328569ed207a18318a761df2168cf0d04"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "33e42b5da5e2e581e5293d0f08def32827cb3f275f38ba537464b4728c46d3d6"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "bcf2b915ac78011f5c33e9b1708f3162c5e3512ba90263bcc8bb65ef9b93d7b5"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "698b00b7c69ebd12aae2fdf88737711dd930bfd85644a74a78773eb33baf54cd"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "5de1b7ff6b5d350543963de2b5df85232725aef3d0b1fc8da2aaf8900d2570d2"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "db40a9d1ad700995691964fcab17fdf0ef2660b60807fc78e80a037262ae0d94"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "4738a8a384acf26f5139d9f8fe96f1d9cd2f2dee2e7cff5e4fa6add97e42164a"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "ec070404b409ea6e00fc80e8ae3942924b692de41cd4c2c44a0fefe37312fb55"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "2cbfd7c5bf535825c686ffe4e35f6d27165ba518451ad084bda8d464ef2d9c6a"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "d67b50c48913196359a3712c91f22b3dbe50d1e794975567d6a870e9d2d9c551"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "2d8f22e2059a69395722f909976a08861069e47d804ec46a876ada472ee1d9a6"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "0f735ab667565dae6ce2bb4164f510402f8de9c882b30b796ce997aad23ae38c"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "9701670f57f02db09f7d5dee4f0d8b172273bc16758398a823b75f8560f9158a"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "5a6b12fca399ec346897da69667f756a09914e9eecd53aa8495ab30541a8a5d4"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "f9cd19196dfad1cb5a1b0dc95148938ae2759dc37e86574eb810b049fb8b6d28"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "c05011899c91b22b610512b2830e392fac6b44c7789dc48d56e9e614a81bd645"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "e6028749660970e1fcc0dcc360b2fc772f3b0faff1e4ac3ff29482740b1ff636"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "2d3c2dec180cad109cf89a3b9e0f0240a6dc2e46979d81ead5200228272e9fad"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "11bfd3fbe622f4e5667deb5c32b92d106e27d09e8c94768fc5015ac0162053f3"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "5fd586ddbab2eaa2fd20b60fe29667cc68fe9512315b56110bb9e99c6d97dbc4"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "c52908e43f31d451eccff56561458c27da02f424452e1acc92fe8cba9906e4ca"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "e72649455063a0de1ba6f977f6595b0cf6465f9aa419f88d2b3c753068f83ccc"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "91f94c981051a70106f0675f8aa253c794d35bcbab0e8fcff6b0c63f7910b326"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "d6f9af8c71cd905be9b8b2e039d257516118d12c7a1e4f42169be1285741d02a"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "a47100603355ccee0d945e18d092de363024880e67f0cde8d2d1e0e622942462"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "f6994cdc0420e1bc0801c7171f4c234e21769304e3d71df1daa81998cc446d92"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "9cde682a0f2e802c6bd3ca6e862bacb18eeba07b5d14f090a4a3a1861d7a2b21"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "b814e95aea924e9ee8ae6da8605e72f4fe5e3322cf40533d9f6e7d310d4d87e1"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "adb4cd8859d1ae99b96586b6fe0f7f442d9092f1953942a4955f170c36d769ee"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "15184db9cf021e4a95f916f38ceb3b9fd0278785470ea049bbecd16020bf7345"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "f8ca3bc50c37733bcfbd1a99e6f0bdc750ab7b424a7f9a2cc7f5527508f5aedd"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "299e95da773d058836b65b81823a135fd2d81880eb95d574d0e5564d48df995d"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "5c7c5ed2006389ef49442e203097571243ad2ce6b03d9cec30ad7ec1d8ba54b4"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "70382db354c574801868e17f1c8e5753de170f81ee916cb0d6ebbae10afb935d"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "21f697078413d6696f02ab90e34794b41d067fa86e522cbefe394098ee9c4527"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "b330c0cba927d00ad81c92cee657a9f20f7f93a536c2059cb00131b34c1d8fdf"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "a3e148c5908e9d1edade31ef0654f06337d10b6d1cab638f9662372d693a0e8d"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "d28c458ea6b4817392f48b1ec2cf86c0f7827d9a9d24268bc28515efd6469e5b"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "4383a21a7a1ceb4ebfd0ce0a1199ca6d5b731b32f7ac7aefb4ebfd78a75795f7"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "3d2f27bfd526f42f10ee7d8d47a224c461f467f8066d07eeb5663e6103ff3995"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "027f5b180b87363998b661273db08dbf0cd6ada80e8de1827a2abddb7cc49672"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "dc9fdd26bab7446b1857a0d33eaa9b328ac5f41d16b918156eec4bbd7c42076d"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "397b016ee813b09843dbf0aa3eae04564f3e8f8c8c1ed9f34304eda7275a2742"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "0592d2c71560d8b04d25116d4a811f148ccae4df986e7d53a027ce8d7b10e086"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "29484ace475318d81f0e2ffa348ac62429f8d8d5930c8364c632432d232dc371"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "01130f576456c681b443dd7ef17b53297e600da8d933ddb941a1e464697b51b7"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "7944a592a4e841d8f0df2c6397dcc954ed95e24d93155b09387dd083bc8580f9"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "063644b14ff83fa5132146bb34ce90df9bf7cb1cdb9edf6860c5fed4ef555e5c"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "cc32c409955d30c823c98975618cab7b87aab195887d6095af61af6c4cb812a3"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "f1011f15a9b9bcb4a800836b0674d58f5723109d240ebaabcd11c6801269f9b4"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "b0db0cab3b32ecf401cf80605008cabcebe318894fe763f022db637159f9d457"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "7a766e01b4b5294cc7946c5c9c3cd6156c7c358fea228f9dbf0400d3f9447fa9"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "323e2b5e7295ce042912f29a2c09921f3baf902f360ec75f72d1c7ade9cd56c3"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "99f980c5da4424fd45b64d935094129035c43492c84874c479d04a9331acad5e"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "9fa31184de76c25fb6f66c892b95955f89e398918386b7c54d42fd372b23daa3"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "453e4470b2846130afe600ed06e70b2cca2cb576c6cce38009cc828a3ad049d5"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "197657e6b1bf0d1b2b6a648efda1f167579b9191b80cca5ba57fcef9d500ce1b"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "35a3d0b72ec3d30c7a8d8b6da94dfacf70cf7c799bfd3a79c2a6cb089c701d4e"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "efcf8345f3f9ec2765427b4534c856b8febed737ca9049c40457b715fb476fc8"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "540602e00547ef680171b7a30719c6ca8207bc0dc23c38fa74cb9d17e61b0854"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "941901eb8e89df9ef2bafbad0a63ed546b56fbac0706d02a71a36f6a70461be8"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "5d66a60f04c11df59de43ead22d7403dd5498b82fb2c97ce1ec0ed7b8c1eb7f9"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "10d1ad9b2ba633d2ffa21792994b77e640fe0866d45af6ec42e58cee4af35e18"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "61d68d99d7de5c94a1c1618036808187c50aff591e0866adcc46404b6e6b01fc"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "b036bb08ef8955cd4b325ddd369830028548026863be96f4934ae8ecc005881e"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "9947d4fd73908ee931442a59e13b333c18f5c01b57cd734b5e0da63911714bcf"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "1cf7fc389c75808536c3a95e41bdb9dfc35fe535dc3aabfeac19caf23c4cb90f"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "e935459e3efcee6ebdbc1d74a1451981c095aa1291d88ba10bc468172838c1ca"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "9d803bc54dca2bccdcff56b426313af34131c3938db792e2caa85a81ed1afb1f"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "ef751fefcddc7ecb9c0454fd42b79756d13987ef7da6ba3f935f3e850c46f97a"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
