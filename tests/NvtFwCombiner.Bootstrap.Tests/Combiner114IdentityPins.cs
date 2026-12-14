// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the three AB Merge routes of 2026-12-02 (NT51919, NT51929 and NT51932), and the
/// formal IC publication identity amendment of 2026-12-05, reconciled with the
/// ADR 0089 overlay declarations and the ADR 0090 optional NT51951 LDC input.
/// 2026-12-10: the TPFW naming declarations of the three AB IC rules (ADR 0050).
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "60908c901060e6a506131c2515c39afc9be419df7801390e8522ae1e34e9c33f"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "cdaafffe9c1177e27956d541192fc520838bfa064b28703ab3060131e059f67c"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "12b84a0bd40c04668313a861f9e33b0e44ed431ef480e5fe2ee218c215584b34"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "f36e61369e3f71e93853434c78dad8d0ee3aff999bc63d08ca68bbaae4102b0a"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "492c5b717de348648293f8d3422884a3de5fe79f648fa1e60dd4bf57a586e81d"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "cadf7370f12fd2aaf6e3ac9b769cbddcb81063fc296ee5012568d4e84ae78fc2"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "44d36cf5e2cd27a6da682e4ce75a8cee762541f2a1ae9d6475f2d4c209142936"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "afa6b9a60defcb2ba153abffa04e3d2f1b2cb8117c0886a36e6e090b99f6276c"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "90f34bf16ad415f4d31e45511f8caff0071c32c00e6a8e799cf2737a9864f2a2"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "00b8f92cbe902119dc5b86c6573ae6291e51780b90542b185c0e57ca161bee1a"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "ebc79bfdf085dba06a1fa21f41534010b038a84072ab7f9a5e24952ce2c48274"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "a6b750f6072abc8d8e930eee00bcf8ce84e1b482b315ff36980b46c9ee1becf4"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "dd81aa33f68a55ec672279912a1994a2076d25753c95eaee7773a2fc40b9bb32"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "fe493cb0f62394a6ce6509bff222bc2428efd923bf986813b2433bf93e8facea"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "b93850d6207d02247ccf3effd40cd27b435d66f3ec127b7a0cd9db1505d0d956"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "a2a7506cf19a16e4e1e64a174635414c3462d95719e992e9e152da1213243d41"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "b50d55808644b2e03e05eb77141cd8aafad41b9fd2a2b491c88cd1dfd75b7593"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "698b00b7c69ebd12aae2fdf88737711dd930bfd85644a74a78773eb33baf54cd"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "5de1b7ff6b5d350543963de2b5df85232725aef3d0b1fc8da2aaf8900d2570d2"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "8855b5d49aa58cbc45d292b77e41f47d139d4d90d02662a95e1325e9514fcad6"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "e5db3ce3126522d381f0bfbfb10f1d34fe3bd4ac7a2c2fc0a167b5c51b24d86e"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "295242f86da4b044744ee38b3c46de7e908701e8b695f1d17b0d0efb25d0129c"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "3c15d7d94bbb921f47ace42ca14f6f14616122cf7ae1d85c91761b0682dd0c15"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "8ceab4c38b8df3c68100d27136c52f0388680bb5f31ecfb216b53e61a88c7263"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "9586a3fd3f9dc762f2d0efa733d48644fb01c58d0db88f4a0df8a1a5869b7048"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "7592efdce0508ee8bac4734215bd36812f15e8258c9271d141c0cbc98f0b03fe"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "a7f5374db8a368e1d65f3261752795494e912148b2ebd03b327ab9110a27daf8"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "5a6b12fca399ec346897da69667f756a09914e9eecd53aa8495ab30541a8a5d4"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "f9cd19196dfad1cb5a1b0dc95148938ae2759dc37e86574eb810b049fb8b6d28"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "f56dbe74548e24e0cc44b5807f4a6c991763603c51134cf49cd7343044d5a541"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "2a55e2728660fed754ae99abceb98c0ca95ee1ff7ecbb631e1fdfff2f9b68567"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "4f7686bd544cd0b95dadd58cf5f12d80d5d0724ee6d80079c842730c29de4319"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "b82494fc4255c47a9cbbbbeb41422a0597328f7422319c5c2da6af01a96c0949"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "734ca32dae12a85d32affe8e2457cc5c3e2fe15efb6489498f350454b5bf976b"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "0d5d35cd69e7ae3254b7a83bab48d2b8ca3a542185645b6d6b13c18c76733f04"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "e72649455063a0de1ba6f977f6595b0cf6465f9aa419f88d2b3c753068f83ccc"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "91f94c981051a70106f0675f8aa253c794d35bcbab0e8fcff6b0c63f7910b326"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "aad2da279187e33eedfcd6793029d0f0331b0435185fd06af6ec38a11828e11e"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "35111d8dd55a36225ab817aef59fc65207a16a987a242ce1f4fde30fde87124a"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "d96bc6a1fdd37ffa3a35109774884b874fd4bbd8f3016b398f0a7bf41658bd44"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "115c52950f321b80dce757de2e4cf07dd8bf5c89353fb51710813baac2cf5c9c"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "115762e30901c5969397dbd23129967897a57810d8ac987e765498daaaebab58"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "8b38cd4023b2ca39cd66c771e54112b4f44ab8e58dae520262e41285ac8cbdfa"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "15184db9cf021e4a95f916f38ceb3b9fd0278785470ea049bbecd16020bf7345"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "f8ca3bc50c37733bcfbd1a99e6f0bdc750ab7b424a7f9a2cc7f5527508f5aedd"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "299e95da773d058836b65b81823a135fd2d81880eb95d574d0e5564d48df995d"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "2ba3573325ab54c2b56ccc317f1733c6b02c9fefc09b5661be3bbbb6ba66e129"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "b45d44a5e86c30d864f9cb2be787943381cab67981278901e036f425b5226986"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "3d42f5eb6fd32e97deafcb518ebd2e5a5ba9e82af12b64fceb1ac938f4161d08"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "b330c0cba927d00ad81c92cee657a9f20f7f93a536c2059cb00131b34c1d8fdf"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "a3e148c5908e9d1edade31ef0654f06337d10b6d1cab638f9662372d693a0e8d"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "d28c458ea6b4817392f48b1ec2cf86c0f7827d9a9d24268bc28515efd6469e5b"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "6ecab2e142f5bd409b09222664597cae4069dfa456124dbf9531ce5710b42c35"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "3cda134ddb0966d222811518d1fe0151dd6ab4a0b3ee1dac7d261fd0364682f7"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "027f5b180b87363998b661273db08dbf0cd6ada80e8de1827a2abddb7cc49672"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "dc9fdd26bab7446b1857a0d33eaa9b328ac5f41d16b918156eec4bbd7c42076d"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "397b016ee813b09843dbf0aa3eae04564f3e8f8c8c1ed9f34304eda7275a2742"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "0592d2c71560d8b04d25116d4a811f148ccae4df986e7d53a027ce8d7b10e086"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "78c7d97b4bb7c2d829758b0f9faae40ce80ca0ca2550c6c2bb1e8cb34f2c384e"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "89f454dae0aa7256f124c05ae431d74cd4139e40e03d28a62a0c9f30383e17be"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "dfaebaca9657dfbcf5aec9dd812a15d2bf3e29ef533b4011e0a972e169a2feea"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "a1fd5cbdbdb72b066eb3d8906f34ce826bc6e9de150f313e22cb1a4d87c05d72"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "cc32c409955d30c823c98975618cab7b87aab195887d6095af61af6c4cb812a3"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "f1011f15a9b9bcb4a800836b0674d58f5723109d240ebaabcd11c6801269f9b4"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "b0db0cab3b32ecf401cf80605008cabcebe318894fe763f022db637159f9d457"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "7a766e01b4b5294cc7946c5c9c3cd6156c7c358fea228f9dbf0400d3f9447fa9"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "323e2b5e7295ce042912f29a2c09921f3baf902f360ec75f72d1c7ade9cd56c3"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "355541422c16eb36551ff24bfe0ba4da16b8a277ba8b7d8abce285bbe6e10048"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "bc570742aa54ca219c70cf32458dec6e5d3b5437641892a0b9d95d2012260084"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "68ed192233c86dfb40d147bcadf9b9f806c6185350d280dfeff3f4a8b4051001"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "eba94969705917f1779aadf0c0963e68a50e69d2b330c3ef7131462af07f389e"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "35a3d0b72ec3d30c7a8d8b6da94dfacf70cf7c799bfd3a79c2a6cb089c701d4e"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "efcf8345f3f9ec2765427b4534c856b8febed737ca9049c40457b715fb476fc8"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "540602e00547ef680171b7a30719c6ca8207bc0dc23c38fa74cb9d17e61b0854"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "941901eb8e89df9ef2bafbad0a63ed546b56fbac0706d02a71a36f6a70461be8"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "6d4f5799417ffad14600c444a76a1e719c0d85c866995afa615f48c864ca6f16"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "d119d65e1bc5a7eae22bf6bf514e5f29b42548a0c054a6b340c6741d2f3a41b8"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "8a4acb7bb30529f27c2a959f92a365cece6926a8277a7f55aa3a241cad85a367"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "1208a544540fe5b5fbed539a37bd9f0db0d9f25ccaa56d9bb1adddb3b5029969"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "8187c5e8db0f550ba4d0f9e8c7504edd170fb6ef3cf4597c9cc90badc03b81b9"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "9ae4b7e0ec2622d58ddbda7298a0f53cf8edf6a5acad338fb0a5314b9a9319a7"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "6f783811680a78aa04ac2d8b9c005474e5d140ab78e98ee8589ce17ccb058229"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "3ffdaa60db67033fc11f1a40546a8d0d84e23d45af799a9764a64df7b0d37795"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "1ef95bb6d723d2e1a9d22b6a989f26b1832577cdb5cb6f44ab5070a6fb696edd"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
