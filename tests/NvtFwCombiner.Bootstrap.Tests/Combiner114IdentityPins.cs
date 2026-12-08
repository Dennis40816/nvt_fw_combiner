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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "880c90c40c941b3f2d1386c5f4bd99d43945c2bbc35d92f0cb817ecbd9bb97eb"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "c558bf1c031e3cc0ad1778b3526e0f27c0cb318923f85c04e5dc2fd8d111f669"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "5f52094d7e7e1f9eba6bdc4b008192b8ec53bfa9a3ad7c5090dffdface6a5664"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "69e5d27208964d10e626792bb7d90183577af426eccf5cdc437a21dab2e34399"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "bc0295c86ca499d69bf7096bef107c72b9b4a0734da4a45a1cfa52186c857f4e"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "9bf55c39b814f03c98d40185990c0a67a4fc333a67d1185ed43e9b957c579e76"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "d718b238c9383001a9069765675b1292a828f39ae57afb36cb66f0881048dc66"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "5ddfadd6d4c25e3fcf1c62273c39c9dad4e713bc480f69a61e40aaf0db207f05"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "66c349e83268731576856834a6bbb9ec9999c4b1d09f71abe5cb90c531ace2ed"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "9cf5758eb18fa57648e6d373d5fb9f9f024ec1087738c80c3338a36a988b81e2"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "a99b7ae6ab9b48c062d78c3d0330da0fc2b9da7e4dca0dd1bb2a55daf3822771"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "179285ecd0281ef4237bf49b9db3f1406ac935c355d6b563bd2af10046a54b4f"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "ef8e754f07ddda97de4eefd9baf1af40bc5e99215c4af67816fedfb837daf494"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "ff0edad222668f1c0ac3b190ace3f2dba86f91817e3b815c2c22ce83ef5a704a"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "3e400ef1f1887147f37eac0d1ee6ab2ccd838d2c541d18f3a048a62833212ce5"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "eb785490e559e28b0628eda64313f81e4c1440626490346aa20d96d8837fc8d0"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "b6f8e03aff9e8cd09f505f01e19220d0d1af4fd475dda8b0eaff8506eb951b6b"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "1879c5fad8b5d054f5447856ec6ce4408e6cf27690c712e99037168e92197805"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "d1fdd110f7b4e6023889b5ca730772b8cebdf0871c5d34d34304f1413e345a6f"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "47a30efb643d69529f21632dd3ae9f6edc3baa4360246c73479f7233824904bd"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "062c4d4ef3834ee495f516f0f19ba846439be655e37085010ee37843cf233103"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "50401fe9b7674c08eb8136f3c4252fa97f59402ac09dd2786c560a9b9ef82514"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "36c3460c2b4b69b2ed71c091c19838b0915012ad8d331a6767958870097f56b3"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "8cd9900973c66a0e9ff36876adf3269c3d241d401729ff7c31dbf7501c5f9c25"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "12afc2cad2941bee45a85388c019a9756df5765d2ce5d8dd13e5120090a51ed4"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "03641dc17401c6fc55d76d1f54f9efd4d3ea35b603b123a363ee41364a85c6a0"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "6f69c4f9ea013604311e437a157f60cff52770e6477f23913ef5a00e5b51bb13"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "368c9f4d0ee3db091ca37f3b1fd8c02a2f917f2afdca87e8ad3de6a3842f27dc"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "246a3fae084d4274a19f1c4d947187a9f2c914648c0a553a747230b0de56375b"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "f35ad1036f6adab6c6c1c8e047b918cf39d3dbc90b3298d5c3638bfe10204830"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "26518f8511783a602433f742fbb7526066e8991d80d3ccd61a58b3d14e774667"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "29dd22a066aa1a2cbb478045ae385113c74d8a0fc2c86c724253ed9ae5b7c792"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "8ad8f89db1812b1a186c3b0710726a9a0a6f8d97f9022ca6ab4ee0837101ef1f"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "a840371acdfd00de481a3d651bfddd314265edd0e7c71fa164e083e77c4ade4b"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "fdcf49f05fe765948b078da40e695ffe55d6da4cddcbd027ec3fcb956c023cef"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "baf497a6690af5ae1e70fb803ed000798d208582c50425fc14529c8a89f9bddc"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "53e8207d984d2f1ffc46fb5f637ce5b5ca77f3cfa89d998eedc63a747e439522"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "e7c1b82de075ca1653c38927edf3b7a6607151c4f4dcc5e8d8aab9ed4b2ce3ff"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "892a90fdb7756673313a3944fbf5ede5dfb15fe93a39e6479559e4eac4cb7cff"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "7ec9c84c1a4e865c68d6bcb97a032548852b9285438ed453e35b479df1668613"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "6c00479e9c618ce028fb0e7a27d731e3dffe610c779077def34620384fccd373"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "9d797f2948ee7280afcc7189f683dc4c5cb6489f4d56e9199cada8058ed65264"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "827a4ada4ff8f774217fc50be8b5cafc13ebfe02a54243f0f0d0d9ea7fe14db2"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "32a0c7e353b500e36b3f2d13756f05966db3a7486c28487b506cd85f3e42ac29"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "75a168d47c3eaed4e5d84ced1dfc116ad21e755e30eda362771d6db363aa46e3"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "a14aba119ff2d56b5537d90ceb5c434c4ecaecc00b54b46ce499ddbc484ee9f9"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "ef1e0d4a2a30485a2036fd2b78b226b55d5c37a262a3e582d4c02beff3a4be9b"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "daa3b049ea4697ea2061dd77141df2abdda38830c9643ce7aa41c4ce40a71dff"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "1eb64d5f2aa65538bb4a5445e280194d97f7cd999dd419cd7a64d4d5d8f43592"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "515886263602b3d42e37b1bfeadab5dd54faff3322e49c8d22adaf5244d3bf23"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "53adf3d05a305d17a4b86e225d9f83549b0a20f1f5932b618c5e04b6da1a6caa"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "311d5bcbca9fa46634eb9480bdbec0c04f90034672d3b42bdf541b1483e35f8b"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "9544f1c56956d27fea5601799db6ffc64637756fb77f09ae208f315e4d75e2ce"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "7a36c490446d8e14e0c5c5bd8b927fa02102f9c3f0b4b88c200b6f7b812c1cab"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "50e29fe48db4d6502d79982574daf1dbc42bccf9dd5f181a6e4470ebc02c8727"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "bbac7fb83d21c1ff7a71ab519680085c249fba0c794309cb6c6ffa6bca18fe0e"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "38233acfc48e874f0374f897d29ed9641492756bc18a2516f27ff2a5f860eb63"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "9d0388a1f74b610db3f749049505aea72d86aabb075f27e0c554cd11c171bf5b"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "7b333cb28f9973b8d4f7821417345521b156e7fbb2790a6d3d07a1e6a74beb21"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "ea479893780d965a4580229d76bce1b871c468a82bd8f5474fe20e16ceacf11a"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "589c46bb4bf480f5394e5dc5ed35b22e5f47732dcd616358b46656da652823b2"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "c0656845aa511998b520f3e903971306988a1f73fba039ff0fb3d4210be2cc0f"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "0502488169affe6f066ed5a5d23185adb46f7ef1aa938222dcc06f4d7b15f1ca"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "8cf730b46b6d4027ae5c8dd28bf3ffd6c718cde84713553732e7570bd489b4a0"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "e114a4955487fc3c46773d22af729a1715f692858ca93a09b05544e4fe110054"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "6850e8498fda4024ae433734110082e5062810e37cdd6ac7c8f965d4a092fad3"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "6b2fd68856af3f013a339e75c43866d3065b9d72e81966b63469f51f3555501f"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "6d9e2d176c31cea9438a1fb4046b481261a6e1bfbf3eb0450f8bb1344aa8c240"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "60e49438c3d654d379dfee2371d17ff4b4abcfc01717f9121eb5fb2d706bbeab"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "d2d3839cf1675cb8659cc490f4f8f362cede0a23a1fe15b0f9040775cce80ac0"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "d81b17b370398ff7e27b622e320eb07cde1044480073beb3df91ff74612c0744"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "29b57535de829e96686143a94445fb30a16a08d0f7fdb8f49a7ae76a5c534f8f"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "04f79e404051962c101712e5a3e7e4481d47da9bd32616c413f6c3967a28be56"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "ed0d4ee42646772ab57b0acad8511677ec5e81897a3f3b6a837f8552e81b3aaa"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "00e2d0be0ebe2f80b3e21c365482b47a6dc51186ea431fd92b2dbe54bfc90717"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "2f353dded02e26f943bedf90acd399c0bba7c355e31b86d14c8ac037f353e149"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "91cdc5efd8dd8cc752696baa5e0ab99999d9fc017efd6160db047ffee0918580"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "ee3df50aeaeb7faf33e2c7d29e29525db8113f7b465ef39ecba225d6228c176e"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "a8d62ab162b1c507d7e1ea504af7941a82f392f68dfd42e04524aeadb0daf434"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "93163c798275ebb5cdc5a44a78109c007c9a4e6965f1480d202aa47703f91de4"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "e790a7330dbf9fb6f2bf2d0670e289e2f46572e5f87ba3357f554e3ced8a6a0c"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "4db306bdf3be2a98079608fa1a86f39fb74d52ab778a68c31059d1a23db54155"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "a1c0150f988bf5e66e61252f42112e9d1712460785fb2958f29fb03e95f6eef1"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "104039583d4491fa2ffb7cb09435f7e862ef92acdd7c2107aa55baae4af85df6"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "c8082747c344f6bf8b6b4ac16cd1237dd93a9032cea5836d05bead9eaecf9c99"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
