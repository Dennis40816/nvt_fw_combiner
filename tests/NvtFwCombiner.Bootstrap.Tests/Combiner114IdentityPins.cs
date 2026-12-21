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
/// 2026-12-21: NT51951 AB and Standard LDC map declarations rebind source identities only.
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "2348f2d27d9d832dc39f86958918bd9fe27050d0f40b99d201055969708bba01"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "06f1c729b895ac2db9106c0ed6143f6074050fce98a013fede7018f2c4f1610a"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "db181a0dae8f5f309738ce8619010b2b4518d45ab4be38db1f549d1c6d77dd5e"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "b3667e51f0b1a514f6bff54ae911ca57dccf0a6789c83da3789ab7e50302063a"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "d2594bb35bc02f9a2f9c43ef72d31eb06cbb7ab87b0ab06fbf108597b1b1ace9"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "c10fc1449231ea65328484d7cb3e233359d6d4bc59b46f02fdb2d989ad9bdc55"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "800c83210c2af1ee47f937ed1d0b59e37f272e60a60db53f60f2b28a543dc80a"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "e440787856d9800e69299606406709a1b272063ddfdfcc8367890eeccd235a9a"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "ebafb88b79bfbc20371f7020419d4c893905c17f370a28929430bd9f304c16e6"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "87baf6559c033899104723f8aa1bfe293395935663906295106118fb98ab88b6"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "f0a8bba0fc5568804ab5c8ab4fb495707e175dda03b3c4634e426de1739d5c0e"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "9b41fa242d15dfde6aa0783bcbc42c3a9f934e426bbb8c9b5bfc12353c56d56a"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "9e5eb5473648127cbe4a3e24b93fea3336885d7ab39859008ba977104165c688"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "02f287e879fd20eeaeb2e95d1aae9bbe0c794a7d58b173d125711368603bb5f3"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "dc2db1f5326ac9c85a4ef5bc3f8d626a84c4f7d30d68f40f523a60fb452799bb"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "f1c15fe0ee3365284385a11df80ae6be0d7fead6563b85d96b6bd9637df102ca"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "5bb7ff881f64e9bc10c05631798d674649c8792dd304e16295ffcf9f4f4600be"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "f762398b4db7c65327b237d1b1e5de975d1dc37106b961591027f558fa7f0de4"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "6e398320062c74eedf04bc33ae26f3a26bff4a630b48a6a547ab92d44da90336"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "3da803c60a276cc07d4249465878fbd35d826e3b1b9a87c3121015ab7dd6325c"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "7be637e1ef70ced3d2cb9c0a7a9d9b3249344c990d91b0b748b3756f30cb6056"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "f9fef7df1af8de21521217ccf142aa200aaf40a5d4b66800af50b8a3094f1c89"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "422ca49482b86ad1effe357982c0e414f87e4708c096ee3db62a63e9e876b03f"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "84603cc9424fad40d51e2396d42bf7a91c4c77b996daa5dcc030296ae1d7e9c8"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "51efdc8c686f837cdb1797727bf9f906bf3183b57007fa43824ed3c994f45436"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "117243402d5faf0ef7ef1dd3ef7421d66a04dc7121c70386670bd42e4c9d1b56"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "6bfc5b84406a218ac8a0e904db6f781f405201a266ea6687f2f5d45b7b5be5b7"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "18a043ae31cd382e401b178c2ee17eb3fab560ca07f6c262f08dfa292b992223"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "4f0c89d52ec4cde30f8d4a5fcebed41ee2d6369dc91bb0475dc8980e9da2fbde"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "08506aa86e4fb667786e352319f7fe89959e4e5f33c833019b3b216e1aad74d4"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "abb4857de073273367d5a28639c6e94c50e63f8f53587139e16aee5a2de21650"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "914787957b055eb20e850850d3b5e74e7b93e7077d1cdf10f389dbfe4c6c5d55"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "89096623b2799f97e0d4e47aa4015c11bfa4d0f4df4feca0e16f1e761638d1ff"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "80f2246b4c197b7c57f319a2ebd17a56ffd1acbeec5d296d9c85d21b6e9e0df1"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "a9a296b0aa7ad144e3267bbe77c3db23740e9ded5a1d63cfcd0ddf3b4f4319bb"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "45c0a1e5b0972e303e4bfe7f7dea67d3ba85850eff259675df594ec786cafc47"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "69b74dc96bb178bc36adfa2184312bfc97d5ab8ac96a75521a37b4dfcce7082b"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "c0f3556d2626b977d5d31482cd61c6d98cdecdd0130fdae8be00b83dd4e834f2"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "5b259b657e0146e2f72ba06c2e84d624b90897678ee4148abacaa4d4dfe19fe8"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "cebe138653b080d92cad022de0a4bbf20e8fbbf01e8ecdfc7be8c56f086fbe3a"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "42964de2ffd3beccbd629738207228cbfc085f3d117a9e0c18e547f57c846643"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "ee941984f921a5d8f361c7d245a81305428178816e8bfcc64a88e90db9b140ae"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "39077b8f22357aebaec698773266a822d17ed137ca3aafb59be9375fc4357ff7"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "cf1c437e5702466d8e2fc53d7a59ea6764084d61cc05538ef407d3a4f1599722"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "f7bef50f14461c8dccffbba228e9a67c45479298e50d972c72e9887887277483"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "262acc57f57a3c9428889c8772d271cc0366f166fa7ba767c7c4e1142af0efae"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "c43e64a9999602217d566a450870883fd231e195f02cee6d016b92986e796fde"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "af74c94380c108ee9fc0a91ad4398e6dfcde959aa13bbed1c2043dab93cd35ee"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "93e70261d0f20ca51506a5428de7915e36e1537ff8f53fcdcc6c497792fb627c"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "d71a6c365e407f85d23fecb95a7f5c33aaa209aa199088c9921db4ed5148be28"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "08b85937f37f2648b8d12dc52d9595fa5bb8a4c9c96f23227ed661c2979ff3df"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "c5d32d25c283663a8b075ec17632e172efc1d90434638176caf8abac9683d122"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "512ddfd21e15c4ec46b046f2c6ef22ae6e3b1526730518d56aaa70f11734e57f"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "15a249daa0fb591c1f0bfe51b322bf8dc48d9ac2953cc1e22bb80f2c70de24bc"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "4a27bc4834e817cc0c0c3d6b600f1e32bc66f208564fe6774ad4165c027be947"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "ae86578699f386fc5af4194e891b533a65ed30e99799e264fe0b3e38c3e79185"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "6980159b1bbcfc0e29cb6405ebe95ba50ed168fed3ae1edcbcddb85ac3240402"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "8d7f19d7c352f5227d44564f49d379e6c2ba3e21d4c51ecf48f2016ef0bb6fab"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "c114eadc732695d6a569f58373462a58c28edd3a80b2d2a43761134e201b7cfa"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "7bd84f193de603bbac74f76f2521073a9521ec1bdbe97a0aaee5842672471e30"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "dbe4c89bbb7bf1e238a8eced5c5d7fc7ae0b309a9e448f3957abde13826a6384"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "02c43935b889ed7cb2de941c76093112e93a966aa821e31f4723b54f9b7741a2"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "62825264078e144fd6485654fd5a73b2cfc218d58faafcd093ae41358d2ab92e"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "c6adbc11f19c0d9bccf1aa8653e0141b2ccecea9baaf405990f9e7ee7e5fc1de"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "e10e57d9048618d8c3b022a94f03931cf04c2628da1acf9816eabb4f5d5caf5a"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "49a0aae54cd8774624241e57d82a68b1d6c8233e1f3e80a0d7724bf17f131d76"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "681eb97d8a93217efaf193b47ad27b5d2139ea509e06ba405959135adb14b4dd"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "b7eceb56201b2c7038ac42a7799c6273eab3ac0d55b1be4a91541275f7579b97"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "b624e4d3f4c7d0e912d09bacac3282d0968f3e51ff3ba876e62432d77d4a1bcf"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "e22203a292ed50d813b4c616abaf19518dd9766e90b5a36140cad3ef1330e30d"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "1da1fb9c18e5b86d41d25fa58e79221f3f62b09e9d6e6e73e16175e6fbf3b847"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "e0a4dccdfb9138211389bdb4b6e4a2bda9147de93429ebc88766e3891dd8fd22"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "a44c27fdc6c44cb279b52274c77e304080b9965ae37b617a5dc5a915974983ba"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "b97690317d7ebd6e2a168515b1be7bb93e53ce28c1019905b27f82d10eb3b55d"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "b5f4e23fe2aa2114587793c83596f95ca3cac67232fbb0879315e05108588eb1"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "d72330ad260a11fcdd83523492a10e5b4f55e7b45b9a71ad934963c3606561b6"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "21d89d2cc7e826d968ba4c3d056c8f76714f112392395ae6ae5a225f6dc2bf8e"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "1ebb21e27e1baa91bb01d874a061bcf66d9cfa448a19c327db407f949deca952"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "006c02f2f61cb0c3f809c95acc821bcf20ded6a9842f00a4c49ed0e31f78e680"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "6dccb5518197fc43b1848fd605bf579c7d567b5680ae98be826709e856fc46d2"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "2cb59483349a4f8ac76dcc140d53e61d72d8697d09e34fe04fe604cef6339890"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "c15acb63a2f9df3bb742141fe4d4926abaaf7d1eb2a565a218a58661deaf488e"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "6fe5359979e6f12eb93ffcda8a48bcbcd48e8faa98c540151a1659241d3f43eb"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
