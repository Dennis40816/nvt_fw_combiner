// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the three AB Merge routes of 2026-12-02 (NT51919, NT51929 and NT51932), and the
/// formal IC publication identity amendment of 2026-12-05, reconciled with the
/// ADR 0089 overlay declarations. The task-base fixture stays frozen.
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "719d83e3ae3baf1f25cd1b81a258043512fe05108a5150623fc19f81eb4a21e3"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "03165481246053b0ead4a5778b6c90b640fee5a931dd11d47238e0dfa5e36cd9"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "62af9f4dec09810d6ebed1ece122e3291d70ffe4135ba59637b178d6fe1b0a3d"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "49cc5d50443dc8bb851c4063fdf324a94a2a2facb9267d507a3ff9e6cb9c5745"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "d5427de32618437cdf744c14d2564e9866a87a640d49276d342e356e40e697e7"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "39597362a0a6995a8b03a1fadd8211e2e4fc88dba5764c1c9c5d19e2839031c8"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "d718b238c9383001a9069765675b1292a828f39ae57afb36cb66f0881048dc66"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "5ddfadd6d4c25e3fcf1c62273c39c9dad4e713bc480f69a61e40aaf0db207f05"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "586893a8d0cb84b2995f22ce3d64163eb72b4d14caa6780ac406f28a748ade65"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "b26974b7dd65776e0712c5bf43fb74fdf68cba4fb67beacf14581d4f076bfbce"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "508031065cf992737b326fc03c3af2adbfa631720188171003423d32d692dfb4"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "0dd19a4c96e57eca998fbe608c37310eaaf4b9cd907bd958c5aa459bd6fb83cb"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "eaa9b0fb27e2ad5e5267017541939c0243732b640279e4eaadf1c77087e26241"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "478a00f2243f5be75ad4a82f9385af370052143e0c5da28e1b92959d13a23499"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "e427502018d9c6565b87e64081b4e5b06041469ca62fa525e50605ab21b82e4b"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "1cc8f5eb1665a0f098213cd5b6871f25a4f39e9c7b0e20543a25175a7045e2a1"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "a386f460d88cee89effd5015deb450adf745aa14a8a8f6debd72f2275162d78e"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "1879c5fad8b5d054f5447856ec6ce4408e6cf27690c712e99037168e92197805"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "d1fdd110f7b4e6023889b5ca730772b8cebdf0871c5d34d34304f1413e345a6f"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "4ac6987d5a5d8fe5ae7f1fe913a0e0ea686389ae9a39f362c55cc0295aece71e"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "cda9253af6c72298d8f5c9959933bb8b18098e821e76f3be00242096bd4aabcc"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "a793fd711c03898197f19df2c5f6ecb031587553b74b2ed3a93d2efb2567ed54"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "23241b76a47ab3a18396e4e39af208d3c71252b185932c1da2075f7e4d9407cc"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "86922977a2d9abb6b1233090226cfc85b29b0257c742c3785493daad030b0bb8"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "d80c48703d4729511f7b6f01c00ec85c4e887f553e030883cef67b3f4c919042"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "8888cb12799e6bedc372c21edb84067b285c3f0cb0960bd334530026d44c518b"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "324082398d99e8ce35259f8bdb1abcf6a634635b4ed8f29b3c64cf992d5391e5"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "368c9f4d0ee3db091ca37f3b1fd8c02a2f917f2afdca87e8ad3de6a3842f27dc"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "246a3fae084d4274a19f1c4d947187a9f2c914648c0a553a747230b0de56375b"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "f35ad1036f6adab6c6c1c8e047b918cf39d3dbc90b3298d5c3638bfe10204830"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "28b925a88071db4be71fe3d84a3386a91557b988cc3d88fcd59bde0609571617"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "5685a3b49931e8a737ddad33fdd4767b2fcf8fc42f048af7c271d57d31b730b2"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "57e4d7ede74f814756f439bb4fd7b15ce4307d134cf3ca5f7daa588056291f34"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "111f92036a263163167530c1c86387110d5822a302c2e05e10e4fe7f78905cc0"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "867be76bc425edb104de8dd0bc5c1ebd33ea598cd9665a6090ce0802c9234d8f"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "cd7d830a227740f689e76495c5a1729c9ee88e7919acb2133afa1e74aa0f5a22"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "53e8207d984d2f1ffc46fb5f637ce5b5ca77f3cfa89d998eedc63a747e439522"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "e7c1b82de075ca1653c38927edf3b7a6607151c4f4dcc5e8d8aab9ed4b2ce3ff"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "ac0f0249b9edb17e968874ad3617bb63cf5f4d99cc032f60c98a59ee8d533504"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "0933c8492321653e7129fcba643e4539b1b035e4ce7597ac8e3a0feeab14c889"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "979707deeeac4928243f79d2d66f28d2d1c702096c260bb1658ad9ce8eccd2da"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "96ce33e0df4c27d54b926c27505e080059636588a4c189311210e9abdc230aa3"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "d00a6db796e368e5d9b2e6a95a78c14a4b6c7d0e7c3cce624efb2f6c30198df9"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "ca59eb2349205da7ecf662a30f554f3318712f3b5da743b83a7fe1bbc2c19652"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "75a168d47c3eaed4e5d84ced1dfc116ad21e755e30eda362771d6db363aa46e3"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "a14aba119ff2d56b5537d90ceb5c434c4ecaecc00b54b46ce499ddbc484ee9f9"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "e5d19cb8785adf4c83fd5496fd70ae6066c4927780481bd7ac3cd5b7f37ce3a5"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "1bd5636ff50c952a985f6ac09e65f9a776900fba30793bd17b293faff40a5378"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "c76803668ad45f761f3473e457dc073e84f7b07dc8950ab704a7d3014a8621e9"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "c5ab91db630027812d2f6de110a5598e1c4dbb480e6573b8aa3e83debf86dae6"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "444d6794c4586554ad66fd1e20a87a5de958f12fb148db8cc8b8b8f86d706736"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "d3d6f77fbcb648e3ec6e3b6fc4201a8e7997afbc242200cba9c748928cae165d"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "217d1e55e1c8ff2d1574854625e67fcce8fffd2116b8bdfe8cbb6d584d8660df"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "303fb8e18da369e0f8ece3a14ba7ffeb92281588e6718ae334c8b5941b995820"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "3dc28f3512b815d7abb85cf860102bd777eb64552a03535521ec55dc9edcdcc9"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "905b00aff444cdb20b705b39ea8cd55d81019f03deb363e74ecd2bb8623ddd81"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "6ac7f5916bd118ca12dce30cf56baa830fe161e30f376f594ea133ee27fb79e4"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "4b44c2132b66fcbc2c712f1426a3ea4fe0ca7b6724cecc1ed85504be2efb3e5f"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "9d3f113032b27f8a37a6dafe3b9cbbe2487624756d0a251c511bce16e4e8dba6"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "e7673517cc502c29fb86b3661685647e27777f72e28e0f873b42042fce4d32bd"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "457f9c95b317cd7ffdb002bb03acc7dad53abfe609712e7e8da87c188b128e2f"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "5f1325254f0160430cde64bed00eaeea99f41bac60bb7d8b33a719545f7a4878"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "cef28513871811a2319c1538b347b512f7d9438ba3c86f36ffd6790f418f7aad"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "3f04c5bacb59faa54bf3050cdd868a4b8b238f4d6c4e3ebeaead9720d354d44a"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "477de7bdf830a6edf90f8ffd2f4dab9025add145c943a614489bc0d0f0ba8f45"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "dcec40c46ef4e9fa40df7774d60c190842c0c19c3707611c9c7aa6017195ca84"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "9a1c271ad8d680ff66ec3e5612bac44022ecede17daf62bf065b7fd5b03927b4"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "ff2012bf08848a873dbfaa9869153ba8b1079d8563f28e73365ae3c9116afb06"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "aff51d25ccb0bbee37f6d088413639ba36bd03b046088d61487c64a4a2d6d201"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "762310c1de0d6f5857945e004d30b136560df812e27069eff9fd310150ac0a7f"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "16c53bc5314252a7e359adbdd9416197832a3f5ef14bce3fd7e7957da19d6b6e"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "c1f32ea2a4fed3239b852520dc67dae07593b1463acb5dc4d22493d8af6360af"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "3096334d8618bcea4c963855696657d9a3525021a454186480ab049c7a64468b"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "7ecc9561c5d4ae0784157d57acf9c80f1ee96ed3be1f1bd221b4c95279a3ca83"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "a94947c740a83bba3a22769a576b337461b9e54d7ca3242fb0a9fe2c66e3d278"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "1793b414cc863e9baf1bd55efd53f9be425a35950c6342e91fa3950217e02c6d"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "c84ac8e09529c1c8f30077b7727efdc5af12a316c1f2481d261835ce4ab99c5e"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "94c413e7e30356d8d2ad0a310f22b86b8e99e9ee553d4c4870f65b5d867b5d2c"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "4732917001f390c89625a8f578d7edc4a642e0dcd660690640c8c9c08d95d29b"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "6fef624bc0c2b1937a7b96278597fd30d61d5aff9858fb4d14a9b863b7008d1a"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "ddc419196a0c9ed671aa190e154c1f75485193beefcd7ca747e8770405d841c2"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "511f8d3e6ab3a5e39bee636eecd39a82de2df08bc3bbe47b6a565d9fce2d7564"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "4d2e65f83c5e1780c6f361fca222a96d2058590f35d3a506e616927fcc2a7d66"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "8761a2871b69fba26a15883e85814453b5c8bb0b3d3ab55936eda02b5a69fa71"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "6ea086c6e44bc590ae97cce32e0d610054edc3924fc4edbdb5fe7fdcbdc57473"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
