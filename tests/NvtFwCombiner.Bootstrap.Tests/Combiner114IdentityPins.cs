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
/// Item 45 rebinds Standard fill and shared IC identities.
/// Item 46 rebinds the shared schema and renamed workflow. The task-base fixture stays frozen.
/// </summary>
internal static class Combiner114IdentityPins
{
    internal static FrozenDictionary<string, string> BundleRows { get; } = CreateBundleRows();

    private static FrozenDictionary<string, string> CreateBundleRows()
    {
        (string Key, string Sha256)[] rows =
        [
            ("nt51917-nt51927-customized-merge-logical-candidate", "16d0c2c6851f7f296dfbeb06a0c79088be1ce9231df75588523c6216ab80700a"),
            ("nt51919-nt51929-nt51932-customized-merge-logical-candidate", "8af3b7e8e7be46a7b09b946e934ca40fceaaed0cf710dfc28436f679b8e98e13"),
            ("nt51923-nt51926-customized-merge-logical-candidate", "e42e6dafdaa5348c13c8dd8427e6bb13d85b1d3b4433b23737a8001b37477644"),
            ("nt51928-customized-merge-logical-candidate", "cafd8e96c89637ce8deca7f4f0ee730e420957f1fdbce8ea8f3504e2150d6048"),
            ("nt51950-nt51951-customized-merge-logical-candidate", "5e9ccffde9807d347c48e1648940d2ff4f1d2edcc4aee5748a380a6d1915b1bb"),
            ("nt51923-ctrlram-replace-candidate", "2ecf68211bf8ddcbc53ddf456b2be03740068c7e5190580d33016924ae72a616"),
            ("nt51926-ctrlram-replace-candidate", "6ef90f26bc8f549e914b0d7c87bbd9a6df1a8590d049def1d59931dc66bb6546"),
            ("nt51917-ctrlram-replace-alias-candidate", "b11cad2784f985e0cfddc325063a21569fc4f7bdf422793ca22fc8dbce3e3e8b"),
            ("nt51927-ctrlram-replace-candidate", "d3d791223fd6213d019f722de97a953b81914ec53d6ba278df0193bfe8e86841"),
            ("nt51928-ctrlram-replace-candidate", "23fa4c1739820191962966f54742eaca4186f8dae795600723b6d477ee030fb3"),
            ("nt51929-ctrlram-replace-candidate", "cbfe4bd5a19000e3714e32a29040aef9d1e78a52fe09b5a884e8c5f364cc5b5d"),
            ("nt51932-ctrlram-replace-candidate", "cad2ab39e7025b219bc5ec128ed274e744c3e41e8031ccf2dc12909ed398acea"),
            ("nt51950-ctrlram-replace-candidate", "5a6b1f29042912cc0a78b2f5662c60e7889114c55b40ad5e886947ec0dde931c"),
            ("nt51951-ctrlram-replace-candidate", "a9c2df5b5e7fd2fc8aadfa3b573d334604064cbe0b55e156a054e9768a1fb7d9"),
            ("nt51923-standard-merge", "835fae771c2ab5accf1a4a0c874353c729c3ac3940faabcd43b88bd6bad6bc71"),
            ("nt51927-standard-merge", "fed87724e8be3d61d151f41c466d0aef9b677ea625bf12cda897bdcbb995ae34"),
            ("nt51928-standard-merge", "ab82a4902b9919be84268cfe1da4da69e1b5b9f112be5546d0d42bb41461ef2d"),
            ("nt51929-standard-merge", "0d3696faff09ac80fd3ae9ebfc6429e42c9dbf3872a5d25efde6d21d8c9d65da"),
            ("nt51919-nt51929-nt51932-ab-merge", "36bc9b99e5b8259a40befa86a2b0d08da4b4c371d977ed0edd4830f936436926"),
            ("nt51950-ab-merge", "d8d097e8279ced87a7e5919ae832c8e693c628b0c22f5e3761b2a126cb447d38"),
            ("nt51950-nt51951-standard-merge", "3ead03d24561cabf8461d64a2b83fc3d4c097bc714c3f07472f3ef238c383e31"),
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "a8a9b2dda2363c99ec5d0cfb4b9a611a3ac1fd723979f4a05309498fa37910f9"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "793877126e278fe2dfbceebd9266c0ff5cb2f3e6474d0650948bd6311cdbb51d"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "a846182df2d78cd4dea5c6b81d6d07e7af09093f1f10562b0752256d8dbda9bf"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "2ea601ae50cce23b8ffa48d536732dd0a928f0314d4869dee19ff67f13bf7bf3"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "07568f23fd4f22bfd90eefb59eb5b73bba8809ac69191bd4edc2bbf94776ae5b"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "cd701b6e9d6baf80da373126fd2dda198c61308b3c50f297942db91eab4d0d34"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "800c83210c2af1ee47f937ed1d0b59e37f272e60a60db53f60f2b28a543dc80a"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "e440787856d9800e69299606406709a1b272063ddfdfcc8367890eeccd235a9a"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "ebafb88b79bfbc20371f7020419d4c893905c17f370a28929430bd9f304c16e6"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "362dc2166ce61f2a5da3538f922356cefaf2d7c6b6a1bd93477e4efe1b886738"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "2e25440d110e49b056a3ffac0ab722d72ad765d920f3e2af567c4ed7c01f7782"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "9b41fa242d15dfde6aa0783bcbc42c3a9f934e426bbb8c9b5bfc12353c56d56a"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "9e5eb5473648127cbe4a3e24b93fea3336885d7ab39859008ba977104165c688"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "0fbe7b9f206df9a5077bde6c1a9f45202bad2da823400f19c1479e5ac058dc41"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "ba5a5a1ff15cf08ab809d4dc3788cf1aade9f96e53bd4a471ac704fa0f1ec7dc"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "3ee567be1e2cba52b5a2a87f2c881e291b3c3d9fdff5b69d98c6804a93ab3964"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "bbac7a7843f9f5d72110f46e0d28a8d864f030ef5f028885e59bad12efa3097c"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "f762398b4db7c65327b237d1b1e5de975d1dc37106b961591027f558fa7f0de4"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "6e398320062c74eedf04bc33ae26f3a26bff4a630b48a6a547ab92d44da90336"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "4816e323edfe1c568e83f45daf2d66cbd730a7bc5826651fe71ed9b4bc0116d5"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "3c0bfcef718dd1106b7f9d97f9d921a2a86fd7ffb500bb589678393270a51e56"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "2e15e0a24a08da25a9fc5409dfcb505d123d67f3e3878f3bf77e3e6dc93d6ecd"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "c646062682de2f813e6ec78122340b8490efffc014540599d1b27fb21fec29f6"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "84b9ad7f650f3d3b31b649166fdd1921fe6df3a9d2ae97e5487ae563baac615a"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "24676caf9d4173751d98a330891ae1ea912c86293e46a63367a3b4ed56ec742e"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "191ec020e90e402d90c7eaea89b931b344e416968def9e98db607821043ffcdf"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "ab90b0a0e29b9525d1c762f5ee9f3f256828b899c51fc67c8860b4fa825a5e4b"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "18a043ae31cd382e401b178c2ee17eb3fab560ca07f6c262f08dfa292b992223"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "4f0c89d52ec4cde30f8d4a5fcebed41ee2d6369dc91bb0475dc8980e9da2fbde"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "a0f771982aee59e76efa160dc156f05d0077aa163204eecc50f1a51d76d44b76"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "0ff1575a1ea4c72ee950e1fa11289810295828fd2d0e91924b562ff31c035e42"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "a5bd62942ff29fea817ed31757f3e065e61dd09a9c4ca659899089108cd592cb"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "6f59759f70ca411e65732aad64cf2f47d48fd3526ca055f0e4e84f0cff8c4829"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "59b921ea8c800214b9c6116543912e7ad408946159c8409f0c6a1808e69ee1ec"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "15f2559dee4950912cbdb49b3c7f22885b14c95a1ee26f900e9c603981b3d5de"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "45c0a1e5b0972e303e4bfe7f7dea67d3ba85850eff259675df594ec786cafc47"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "69b74dc96bb178bc36adfa2184312bfc97d5ab8ac96a75521a37b4dfcce7082b"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "3945be69dcfb95a6ccbd3247060bb08ccdcb9ba7ea1a9680ea05879064bf7452"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "cda08238c30ff3c5544b22432d055267c3a9dcf49a3fe6d783def8e8a5f4e179"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "8649b4c3e66fd2d43e4a1fbea12bb25d1eeff60f11961fcba8c4ff4b846b3964"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "f0a990a16a69ec902c7d0b2c1a99496c5acbf3f01edcdd0ebbd4a6fa9cc2cb36"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "6bee62c8a046d3f767d0ee1bbe659e81ae0ec09a3b33dd7304abd73a4268d401"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "14b767d1c1667d1ceee02f913fe3deed97a1eae9d505f1c1971818aa8c95625d"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "cf1c437e5702466d8e2fc53d7a59ea6764084d61cc05538ef407d3a4f1599722"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "f7bef50f14461c8dccffbba228e9a67c45479298e50d972c72e9887887277483"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "262acc57f57a3c9428889c8772d271cc0366f166fa7ba767c7c4e1142af0efae"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "52d9a5afd0ef86ed9aeead3f4d9533b69f39b89f94c15715ac31d2c9ed5e4362"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "88bfacda7a22e03d5794588010f1f6f7b04c777b0fca2d5cfaef9e1a070ec053"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "dc303a7a8c5cfcf09e0349db859a26b9292f6d9a5afc83ad7d5cbed4a712848c"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "d71a6c365e407f85d23fecb95a7f5c33aaa209aa199088c9921db4ed5148be28"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "08b85937f37f2648b8d12dc52d9595fa5bb8a4c9c96f23227ed661c2979ff3df"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "c5d32d25c283663a8b075ec17632e172efc1d90434638176caf8abac9683d122"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "8eeacf5561c00d85822d80086ad15ba052819e4462e1dc6b964e3b9a8e0490a3"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "9e3821569b2283f6fd617fb165dbefc2bd92c7128da004dac15e503617a4f54e"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "4a27bc4834e817cc0c0c3d6b600f1e32bc66f208564fe6774ad4165c027be947"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "ae86578699f386fc5af4194e891b533a65ed30e99799e264fe0b3e38c3e79185"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "25c327705be26d089243562827e33c2a1c4b8842186917f133b80494f6365de0"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "64bde7a3ded67a69d650e14cc5781d241d752338fab9225ca993e307db23af30"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "9afc14032957feabc95db4a0b8758d163af24ada17babe8737370ec1030b670f"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "e48134319a088f6a1bf7e3ad5bfd477f9cab97bad43f35fbbbfa226d7013d5f0"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "50e249a41c0affb3f71c8f2c047727a4dd738c9c931bae305d092b23fa0c4b60"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "02fd26e17c00ebc54585ebc15f0b4f1c010e9b5dc4f41496049dc3f30c23114e"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "30bf5f3ab58f3cb5aa4d704a41a363af4304d59a9040bf0492a39f01a951a52e"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "9eb76aab60b0f309e2d95eab48e6f4ed406016e1bad3fd5c8ce05a84af280cb3"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "1efc35c0515210ee54040178e919f498875b6d1940424bd7d38bdee6785e0cde"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "3fc0bedf816a47fcde746b62263025473afdb88fc2d798ba29f9aca8da5a1eea"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "57a424688a69d04834e65c5194fbc7b16b24108a1ad270a39b529e90d35bbcbb"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "a7ca82ba654e61e7ca4182a9952c3728217cc54058ee5cba45f68986aa820611"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "be2d43f9b824ccbf46618f088a24b7bb137ea58a3ac5d365521f59a0ab9ce87e"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "c7722287869ae4e485d9a846ae718691b7910c1955dffa093c5ae5099a10dfed"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "4cc166b31776ca8a7665edc5d0ef641855824974bbada1f25fcd84bfa073406a"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "db273bfc941a0ebab3790c8a8b4f35c7bc684474301007e4b986d7a94e35474c"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "d42f7e5100bbba659c54cfd47c18c6fd66273e2cec2f405fc6ad094678113632"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "ed51fff19e38a7796bcda8a5b51131f2f6e0e642354227944a10a00281acd8ed"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "55c6ae9878276c45c1e91d361dbce6ae47406173106c5b8df596ef04af759b54"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "3359df2559b3cdd8660fd5196222fb476544fef571d1ed708c0d4545a163a003"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "6c0549f122d293043ae9a3bdeab4e65cb7f175416d9acc3083025c0ae446dfd2"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "055cd1eb0910bdb6cf02bf9d03f56dd7d9501f49795554c3abbab042c1808bc8"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "3c063fd9c754243d01c75c90989a7e5c4d8ec4e1050607032f9c1a795288359e"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "84ae9648e86e767b9994b16abc633c312ffdbfdff0f4cf17e0b7e07ebfcb06bd"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "43253c97b70e831609e4bb9894e2799b970448b92018391672452ef447655a7f"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "6adacdc5bf9763315c374f964a11209c618482e37ab80c3ebf364ef43a71ff86"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "df5bb038bd7a90db6f66e907aea3e5406ca9669e93a3d5ca3e7429f6d4e1a575"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
