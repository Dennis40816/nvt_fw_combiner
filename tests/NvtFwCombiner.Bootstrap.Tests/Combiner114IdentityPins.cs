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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "80445d5b562d23138b40eb72bdbe3b150ba36c2233c3d2b779d59fd50ab9a467"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "4b3d71fc8af1c312d9f977c6a65446d61955e8a2f87460e3504ee8dd5834d520"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "1838922fb37f256194fe6e2cc31c63aec0733de6a7552fc9f43d9c2c68609c5f"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "859aedf2634550d2321a9d1d518864fb35d7ca01d19713312806d37e25ac7097"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "303e79a2866e8aa12aed1c317ec6b531be7806b23a6e9c8b77fbfb5620fbad68"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "97d06d17bf4db5f69e4661644456a632e1da66520c553ee92fd6214547585808"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "9bc485aaa85a6d508661f0cb0084f61affd72ba9120eeeae1caa69431c2d2b40"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "87e1c7beda780a6f57905275dae884d45769e5767708a9dcaefaecda6a03eec3"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "6795e1d33e560ea879ed8dbb233a03204a9ec27668639430d8ceaa7229192864"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "463fb2320d8722c451d3031ad40ea2fb2aeded1401639a7fcce88d67a5849fc1"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "cf7ab6af576cdbc72a2eb7c04dcf7b142a25e57758ac4ef5327ff203b35dff96"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "abcfdd416419fba8813a89c93a964f1cb0010b051f5cc1f5eb42199b77e95422"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "f47202d04ba5f63237898c47b7ec9585ff906b7ea6bebfe8cdb2012fcca03540"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "38ca7597aa4abffab13197c75efaf54164d282ee0246a86852635e444c1dae65"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "c7399060a9d45db6c38a258c3337c50d475848ae528c105ebd9e07516d1a70b7"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "f0a6f6402711568657efefbb385854910df3e13849f5c05e0fe47edde55f1ac5"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "848096a42cad70db9dd9d6f0f1f992edc4eca0a78868d401b838215c922c40ce"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "e6726df2a0e55c7b9a2e57b4e4e858e3d677006031c1bec0238f0a798e0e09d5"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "358b56bd5bef40ca68fe9889f08145fd3ff5f7fb2b8b8bb5dbf3fa953f348ff5"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "d6690dc48843196253ab46fc5dd129d4d740ed48128983ec5b5d8e2886be9f9b"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "d112ce4aa742c22949d52fc0e2ba4e988c2c90d76ba98d02c0ad4b3895fb2479"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "198f1bc0818517fe0ca381890206c5d89985055d2fbe8fcb6edad7a6a3a15fee"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "b4967648273e65735c3183ce13b075cb23c4e417bd11cb60baec5aa0b27277a3"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "45e0e7cbfbe2521ae04c227361e78e115618a0fd96dcd6ce3cd4721c6d4c95b3"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "3ecdfab2676e9b2ad1bb1c00d0d337f29e9050194135a12d9002445e607c30be"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "1b1df8b5810b25e45398e109942ef2e59a2f2be1ae5fc006e92ad087411b8dec"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "c01557eacc595374b957d3a9eeace7cada63f88c6858bd0fb06141cbcefb2271"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "eac899bdc5fbb28ac848ae836406d12f0f95b2174ee1c66e6dfb2832da208de3"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "799d739000710ef7943509dced6867957c99e1acdbeddda5411416b657c6aad1"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "9ddadc1e1e847ef39c9872a3537c6f8599e157841131ea8a1ae2752df537a683"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "fdb06f9597508932445d0a016c230ef93f9adf82119eb99d4cdc54add079740c"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "10229a9178630529620d541d428e5e8be003a4ce8c9ea49cbf72dcd6f60b2855"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "68b5f2bde75bf3d428948d777cc7ba1a663245c29e3972ff6d7a2d9fcb7e6d68"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "634ff443e1df66f27e55d6725a4907b115b0a045665426e1a1efea8b348fba10"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "28234e0937a030ed77158ef3e1d7299f6651b7553c630669bd3918b27a776c39"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "ff7ae6172fef1fdf4004b982c0f52c005c7e2be8b5e179aad075cb1732b90ae5"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "a4a03875ce7fd05cbcbcb955707e4c6e90184ef3be6b932940033731545b018c"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "f000bbea6e84fe5cba11e62061a6917dd4175ec9ac2f842687a89acc91f558d4"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "3127fb2fdeddd2eab6ac2b024ff4e4e278b074f927a255ea02ceed14ca765125"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "de112e76e346b3ca341fac200e466df329b88368920397f18bf7e1e260b04fc9"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "d56ff6fab9b2a1e6400a261d98d6aa62daf49611ed06ceeedb41f05559865281"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "bb9011521ead63fef5e47aa0a319a493bf815bb4396cb6455c94ffe14b4ec749"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "5b9d473fd160beab5587ff34c7c7fa0d55fd312ec1e39bfbcbb868533ca611fa"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "2637d2341d32952a631edf191f74d9bdd33d951f2fbef25bcc81c0ce480e8ed6"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "7bf94645344ef7f99adb18b00ba4f30a4fd1b8a383d87d051a20c62b6c04779f"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "f55fac85dc715cc253279a24fe05a4d3e195225382d8b1eddf9293a9e666a03c"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "ff63ec7bea2d7b6be3ba9bf4bf585d5ed6792d322b11ad2a3d14090b25336fa6"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "143e674822a35fc19ffd715689e84cacc9f1b471e3c32bbb95b869fb212bb100"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "d51f53b674dd3365e55408db45065d80897c1d8b4348863042a4370d7a615740"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "16f8e6c7577f649f96ebd868fa864096a76adbf3971c38afd11c80df5f507a29"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "cd4747ca25478ffd94c04a67d46f6593f9964fc59ef0219d1440c27b9fa7127b"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "92e9222609a8e7ddb42d9ce4488f6190d2a2d0dbadce9dc2c78129a6e61723a0"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "dfedf543172dfff7dd5e093587de4c1e88132cf0ce36d3d60d3bd70ff4a3d6cf"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "f26f58db134352e01b092914f45eb88fdfdcd0bb39b103774c46a3a5723ff55b"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "c36aded67543a208a39044636727a2d46eb93226eb0b89081d6fabf604043157"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "4927501544a909d40aa302faeb5d5473a05920784894dcdd00220620a0c1c11f"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "4ef37f8e5e9e9a9c758d35c2547f336159c7994ef476a0577d52bad8e96d9b09"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "d1c959a7547a3777ccfa8271909ffeec2001d38a0ccc8813364a0547ad8603da"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "fbb930ae19cb53c0f4dfb828cce63b5685b47d670afe7fa1365a39b2c4d8d430"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "a113ffe4454607e5f7e9ad4943c1701e711f4c89243a86559b2e2194e7c06164"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "51bdfefd1c844eefa000c6254c4363975c67fd3cb41e6b5ba04e27d4dae4fb08"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "22efae3ca90c1c853e0882e5844362030cf09816e5f5ca74e085ea45601f7605"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "8e8c694c9b4fc96f2df550434a29795b4a074b190ec1b777fddf5baf31119202"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "44ccabb2d711df7e9ecd94007af6a9e3b80860a1992180edbe30844cdcd1e51c"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "47cfea31987a64a2f52b11602f3047f5a2e5b0e7adea2af31e112bab3171b1e7"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "05f1fe64f984bf9c55b7828a845455b1c9fd5ac226f777b665aa506ac74637e3"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "0cd9fd1b32422c5ae6240353d964e69714b9f248e318e0191bde7a6aff37ac3c"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "7fbf795e2daad8835cb9d2075dc0e0cfa43f44be6bade9c79a88225789ea8fd2"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "890d025fbc0e7cad295380a616977c9743043268dd65477a82820c147493ca66"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "a02c9984ef6e7424265e9011ea5d5695303bb246e29ac87ec587bea31b73b5e2"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "54a5d3fd98127c90b1ad489c03806454396feeb5dbb7479c7558abffe466a603"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "8da0c2be0701e8aea9ed136d77bf6636f1eb0b89fc62b4cc4c45ce8e6b606767"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "62c30b35b1a0fb01d8fa94b09983555996f54c49f414d852d3100a66ddaf2d03"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "5ef261037495f05feaddb0575be1385f555cc3153ed88025fbe424933e97b727"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "8a4910cccdf92691c9eaca59e6e3424f084a7814b8fbe4915e4deccd07aa15fc"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "d0061ae40347c6dbfb893a0084ef00fc96cdf33042e85a1d05bdcf1b5e50ab0e"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "b1d333c7b49dc8074276c12f2c5ac9476ef6d9813569504e1ce32ddbbc93d654"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "8d52636f62284ffccbdf7016116094c1b99caea41da4d59ca7b59f21f52d935f"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "94850794e2b9bca057c916c162f0433a8269cb213fc34cc943422eda67a638fd"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "6f5093f81be00f1dfe89ba3b16b7024737663c2107801e633c8f54efa3d82c6e"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "f35b673dd7ff6fbf3c1dc552f364743fd10bafc223d830cca04b9d87874ec903"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "fe36b4b4c2449629c87f8bd8126cf8b1d9ce1f223fa19b6aac54faead52edb91"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "31782f87c0c4db7641be4f9ba4b6302b76dbbfcfc701cabd97242eebe334af23"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
