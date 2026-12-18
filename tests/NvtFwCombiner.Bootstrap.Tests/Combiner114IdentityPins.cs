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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "c9b7e0bc8254e93172211a792be1245ff4d387c93ee9115616ca7baf90c82cab"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "61d5faca16fdf671c7c36342caf651d893a6014bc090ac9f35e9d8ec3454dd33"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "41fd617ce022671d5858fedbf3cf51f5b676c00ff2038c5b5e880f0998eedb42"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "b8c7453cace299e5b39462e4380fed75f89ca682b7bd66c60ddea327015db0f4"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "f38dfbc8dbbdc5e192e4e1c2cd55dbfdb6170951b64a5687963177e9274aad53"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "273dfd3b86f3d3d6f5a9fc98dcfdf9983ac29a6ec37d6e075a329979ee4c0324"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "800c83210c2af1ee47f937ed1d0b59e37f272e60a60db53f60f2b28a543dc80a"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "e440787856d9800e69299606406709a1b272063ddfdfcc8367890eeccd235a9a"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "ebafb88b79bfbc20371f7020419d4c893905c17f370a28929430bd9f304c16e6"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "aed420978aaae1ee7d970db5bde0639cefdc54f5f333108a7c157f3fd5306dcf"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "e09e6beb5b3964815846a11d59e9a363645fd478ee48bff251b72a7b8cc396c2"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "9b41fa242d15dfde6aa0783bcbc42c3a9f934e426bbb8c9b5bfc12353c56d56a"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "9e5eb5473648127cbe4a3e24b93fea3336885d7ab39859008ba977104165c688"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "16015f0f841b3e78fff1187a1af23f951249b31cf934099b8cd206c5efc2daf2"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "d5d93efe21ffbe0176cb0c646922e8fc46d71f7fe4e99a9f17156276b4ef59a4"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "aa8c4e8c0ed98995aa5c424c7e3fbe76fc0557bd138426ccb90d6d34cd3bda05"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "b129886f53b48c0328d4d05115bf3bc2caba602d9e96f1a51c66cc7bc84235d8"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "f762398b4db7c65327b237d1b1e5de975d1dc37106b961591027f558fa7f0de4"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "6e398320062c74eedf04bc33ae26f3a26bff4a630b48a6a547ab92d44da90336"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "d564244ea983a99b0499ad0c7bb3dd7580c1b6ef9d8a6da2c7bf97a96819e79f"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "856f1ebf9de54d9f88c504e7b0c6fc5b503449f29c88ab856f7d26038b91089e"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "19213692a57b429cc79cf81302fd5704139fd4623ae6917444493ae7483b9ae5"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "f70c7f67644f1d58a4aa794477df7d9efb5748d6de6c90e370a26901511d9331"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "295b3f954611d2b6c05675b40e5fa2de33bed9372e8f7fbb42ea3168c9081b20"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "52961cb2b45b03b1ca1015a342ec7819883d789fb37da60e32666782b5242071"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "967a113780d19d20cf01d3a4c9d39c124b39bf54f0fce40f6e1366518ac08f2c"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "e0c36312f8b4c9c3515e8ba540024a83219a115e64c16b6900515f8235e9876b"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "18a043ae31cd382e401b178c2ee17eb3fab560ca07f6c262f08dfa292b992223"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "4f0c89d52ec4cde30f8d4a5fcebed41ee2d6369dc91bb0475dc8980e9da2fbde"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "f9f1006cea59ee3f8f151fbcd9b779478d625303f70f21e13bb5351583528bad"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "a3fb7168882484107b247a95e2abccae78321f3f5a4d929b524fe2172aff84d7"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "a07bf2583810cbde6ce03ed5df08baa53450d546515b1791ba9c624a74f8eba5"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "edb218f04fa9a4fa45b388cdbaff4b60c25909a6929f2cccf5e4859df043beff"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "9ee4a1aa84a15a7d1775ebab714f26f492354156d31bc114a683253c174925ae"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "b3114ade096873fc264a2549ad13a1399b57ed49211b7db67b582e5ac41e2751"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "45c0a1e5b0972e303e4bfe7f7dea67d3ba85850eff259675df594ec786cafc47"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "69b74dc96bb178bc36adfa2184312bfc97d5ab8ac96a75521a37b4dfcce7082b"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "662823fb3ed224526ee1e3ba0d10bc26001c2cfcf1465a09a9b8074adf802bcf"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "83da0b65e4eb9b748be1a6c6593d7f8d8580b5a43215fc1f6343752aee043af2"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "3028187d7d361e01719085a428700c50d52cc9808e58398df755dc3825811b2d"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "8fe7e7058058cc1bb9b1461c3da28e95139144bb3cbc41b9d70b8a2f12138053"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "1018dc1c666962eb93f5f61b6a9784c0d04e918be75391eaf0842203b7599d9e"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "d0346a2af892983e1f681602f149716f31967fcafe6013ba1cb0457669d84856"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "cf1c437e5702466d8e2fc53d7a59ea6764084d61cc05538ef407d3a4f1599722"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "f7bef50f14461c8dccffbba228e9a67c45479298e50d972c72e9887887277483"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "262acc57f57a3c9428889c8772d271cc0366f166fa7ba767c7c4e1142af0efae"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "a16ac9066458252d8fbac3c8b1769dd00a98f8dbfa3d87f86468254573ad0ef8"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "2c552c5330a30065bbf4b1b4463768a7ba90986092c9885a13935dc30046ddc4"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "55662f6af742a1795c0478aeb32e91ea35e76a5d8816b89459bf47dc578609a9"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "d71a6c365e407f85d23fecb95a7f5c33aaa209aa199088c9921db4ed5148be28"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "08b85937f37f2648b8d12dc52d9595fa5bb8a4c9c96f23227ed661c2979ff3df"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "c5d32d25c283663a8b075ec17632e172efc1d90434638176caf8abac9683d122"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "e9cc4184493e3c3521cbd6d6a4a60a17679b2ecdbd01cf6ee4493482985dcfd2"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "7254bb0e3d8fe8ffefc38265b0b6c81b847532a3375977197aec76c1ab6f877a"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "4a27bc4834e817cc0c0c3d6b600f1e32bc66f208564fe6774ad4165c027be947"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "ae86578699f386fc5af4194e891b533a65ed30e99799e264fe0b3e38c3e79185"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "57a89c727b7ed90a1ce48c9d5a9d54e909d97e728a60bc389ea8df8a5c652ccd"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "67b1b07082d1bfcf33d34d16f5a4a42e442c251f2e24ee7c80f8a44080dd0e9e"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "ffeccdde5e9ea1f1ecf22fc51ba82ef2a6e7d8b765bb8ab51670dcd2a0dcb26f"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "71606bb6c423f39c7e13e478e1682c338738bbc2532f926885fcf208828dfaf5"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "628bf1b34d5d7bbcd49ff11c8982e6a51d6864815734e047f8ccdb1cd8385f12"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "9c8b92670430aaa8aaafb1c3696cc22dcaa21ebfc5c18ef617a1ed415758eb12"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "8cca8e1f09add449ea86b5e59243b4813641f399eb7cf75bc38b3c27dc150474"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "a048d57d335310e3c8bb5d454ca18252990de48b906c3544df5dc15b8ccd651c"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "b9724b5ef681f11dcafc1b85456e5d3133143a44d8f88f563be44b33bb81fa41"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "acb11876111488b6230d35b3a23eedf82714e0a2dfcd3339fc6c34ff06d93cfe"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "50f267e55fc8b4206b37daf2549b344a2b1912bb14f4ff7d7b810cf8a31ec4d0"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "64a53babfc30b85a9bba4e60eb932dc4f037189ff1ced72442f966749e38a45b"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "ffd6ee0fc16c6ed83c4f22c525a30cfa55b96cfd8834ff86cac87cc3562f0f04"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "aa0fb6aae59e5b8afbed8b944035cdda8b261934646420d66e7c0eccc2753b88"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "7cfce159b67075adc5861e8936033577046524a280b40d1a8b97be225dcdfdc5"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "d5a1efec256290429fc6916d3dd5b0eb97fbcfebf1a29fc4939bff5a2d55cfe7"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "6ba66a46542f9cef078f447b89986b688f661d5b961e2073a95b9d17bae8ac27"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "01a372f7003dd57ffff234c24b5de0b873b7129decfd1dfb139de66b44f0f88c"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "a9cfedf9a3f4149e1db26d2173bbaed0ee07606723a9cdb7e0c8066f645a8de7"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "d953827ddbe864a24f1e2371c0ffc76d4c663d37516ad1e2d745eaa45b9de6fd"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "a069e7cf3dbac875d060327ab43df06ecbe091ce3989c4c36fdb5b4c77a4e3a1"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "731d8d0239d42ebb88bd039d13dbbbb47cd130b93c0c822ab850f4be305d9518"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "383c33f9500f4fd5ddae463a9ce0e83568dbd0779f380806f07103ad8cc58f5f"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "472d252bc8e248f607de683d9247c6271b8488b05277f7de21512709a8b5e785"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "9593c6a980a2f0abb0c96890959fb5931fe5d15d9af310fc1c52063aa634baca"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "beaddf9dbb2c2a672868f9077b774a074f203667da9e36a6ce54be9867a4c00d"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "ca5333597c57736d5c679fd7d128e3d9e2b1aa4966ba5fcb9803567fa1265c12"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "0f80602d857bc899f99e571eed921067ca24c7c7b691be387879bbbce7ead6f6"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
