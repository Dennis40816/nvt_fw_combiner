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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "aa8fe353ae92d2ada2450abe01ecbb5ede2205ade8533ffbf63d9002be6d104a"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "875a6dcb39b066bbbbc65b12d7ea0bec71d98c8039e1c1625fb39c63bd34c264"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "5f791462d86d8688382450f658c9f5039d662086a7107cf208a176cdb7ae5922"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "c7805eb3adc1fd7d41af04fdd7bf4557a07959f5a5bb9a3c2660eb06907852d3"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "e1fce82ca8a1956f4f4a27fb1084813eaf6cfda852be147a11aad655032d1745"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "5ecfdc9d1cc4706589a5ac8e966d22222ca9f5163fbcb15cbcbf88aca41e2e22"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "7736103535545c73d6a1d338220c07562489e8d6067f055dc64c03055cf6cc4c"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "1ab3cecd57502f3b04b875a726f0a05b314c521d3c468b037fbdce81662c5a2e"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "8df658aa7df2aae3c2815fa065c1634ab4ed98979b924a8361a6bd144db86345"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "213f35abe275d3a965562e7be7349bbe66194bc6ee27d5985c2269245876d428"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "385d0c59849dee314cd1dbd2832cd08a3547307d06a0f836f513fff34ecc4c89"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "d447d54710df894ab920b5957faf0a325ebe750418121f14786e4d6d91def940"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "eb6e9945e6d1d67921c9fe4b44f4f9147d1c1b2491f3e2cfc17a10edfc72d5a9"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "8037263877722aca256c36a587bf1b97d1730e77f2fb9084bab57f4b9b697f72"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "0ef084d46f160bbbe35d0d0651c85deb1cc51321536ef4c04909ea191c3f81db"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "5a24e0fd380007c0033d1c574f091180158529ee98f64f81e65b5b1e49d0c08e"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "5a8855d2a7cb679d640bef5e559a5af17ba8fec1b225ee72336f9a56daca4055"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "f24d22adb85be6b2b09950834896bc6e701a6a3784e722b9c866a014481739af"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "cd69f71e8361c2bf931ae92340c25fac994bd74327545a24ccefcd034250ff6b"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "4133929ac86de4efbf610fd873ea207600bc59c467bb26a0c4f8e31c9ea8741c"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "e1831fdeb47f61c734bc2a6f623409236997b491e2d1961465bd97aa5d781c64"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "1f7675730a3031df3432a6d173f9b4e42d61192d2cf5ec90109aa40985a3fa27"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "15a5fe604c3b0833b1b445fe691f91c1a89d5592d1e93115dda952255854ff97"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "5b2b623d5203c9b6e67a3a832f31ad023a8c3832401ba5e429bafddd18d95a45"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "080c604884711fab60658f35f6b55cae4e14361f7971e0efe94bc7954e840b1e"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "0b425dbac927ae7cc4a6897cd54845d35b09aa878b3844844cfd1aef2fd6e2d0"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "2bed4d919473a1f8bc1bb468cb80accb9221604cac63de50dde8d0c5993579b9"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "cec13a1d03b42685fcb2659d1f19d3bf79e62a46355fc9af96cacebe6f3420d4"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "6691dd0dd102603c3495a8d3b66ccda805a3e8f0434e03cd6431142a4e63295f"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "1fc975886737a99c12c597a12ec5f680f5a73de5b78ce04b0f1c81b5bbfc3a7e"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "1244e2a834e03c16f1fdc0a085f2a71c858e9d4e333ade9c1e8ac1fef32c751c"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "21b74f7a56d546fdbc89135205aa24b7c0d589b2628dae61453188e5addbca5f"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "eb11049a2a0976bcb2f2967b37b7698edf7859dfcf36a1154f0931dca8f553f7"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "34ed5a4f920f5df02fb5736a19c46af885ae0096ccb3b209ad1b72b1723403e3"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "da3712b68065dd9c4280c1a453d74c6d62f793cbeac53e3bf2a37fe05ae22a81"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "b95c7de2c1ffbbf79d39f8fb7eccb9522ac3a59e02205b0521385730222579bc"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "47f9a6415077d6205a9c1cc8de1fe406ac5bdbca99d9067dd6396a7fc902b066"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "4f800ff09d2501697f560d6e9a76edef90364b3c7b61e3de87596ef47a43bb89"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "70db3b18d6cb7ea07032243a51684a44ce9d238537120b0122b6e561ca6d8081"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "431d1004713c6627d4a078ff95b82c4ba6fb0387f2ab7d73da8de31ef58dddac"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "f5593a962a460fb1d5080215cc8e4cad1660f3e621379fe3716c3e360a0cf5a3"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "4b75aaba8f881557f86b56254be1c7d6aa20eab9a88dfd8cfac641860d26eae1"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "0997a291b9ecbf096340e365a23717fc885f0d39fe194872f7f0512d33f24555"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "8531fa6d5fda75f71cf010640261b0a1e9036964969d0c17bc4350a44be85694"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "2d3222a22c2ee279521d968e1b4f9d80206bd5eb9231ca37a0fdfe854f27d08b"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "5e1cbb86d8263c6fe03bccd3c47bf20e25999bb64067d7c8e0e38aae376a317b"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "810b15d89c7bd6a50f84fa63f5156a838ce287d2f167cfc162fa84ebdf1ce4c7"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "97a62901d8b33a778d05e2c8a9b4b15a9e2f66d1a95ca49aceb8503664d161c5"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "13e21e6f04b4cb9c7a41d979e8344ee4367c5bed67406bfc7ab6ed88c5c006a1"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "50593484b8023ab89462bb84241b0e4a0456250e0355f906800fb339ce105c7b"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "39a7ef425be72e2386aee29d7b8c844cac899992050951fbd5c4bc8c2f8ac563"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "ef32da098e317a02025b7e8a17f52e44c22429cb8f8ed477d7af5d32b404302a"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "1f771e07dfdc3e228bbdea20f43439c8328139989fd1d13db16e95df6dc095b1"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "068380930a81ec3c620c54482d2807646e8067df7364ad956f892eee309858c0"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "00310c06b05583efaae762568d24d299d0355239cc3b0baf95dd7175d6c111ed"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "f3d7ca2bd768335e67ccdfa692b49a88e7865aad6d1b8c7d595216bbc48a496a"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "40ebe254575cee72d3e03e55cff20fb161f998260fefe1ff938749c4c388f9de"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "e97d42ad840973e1c471363b8b48780254799370f98875266092f27db35308ff"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "53b00923454f96c33bf0776af0ec6991b1ca9c3430125ae26be77698574d0884"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "bca419fe6d237027945eeeaff3a02ef166762332b6e92410213462d7b3de5171"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "e33a251a20e6cc7196284534a692175d9fff4de72d32bbb48ab5aeb067332699"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "bb47b189f7f448719cee41ab03efa5de9a35b451a9af31c99cdd8d6a6f1ece92"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "a4ac81a918c7d8f1a8f6cba91b7f32b44fb869adaf18de388d0bf0c9ec620ab6"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "5eb55a64de7a49d38ab9ef62878bb58644ee921a2b5ad46b8b9e984ebc03767a"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "f5b075cdbc6151a44854a56f03790e6ea4255dcc9464e1c0a48559767388fc50"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "d0a6bfa95f3727931d9636d7675e782a22a09f7bc396a0caa703b33468deeb73"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "7f3131d3efa4e8c8e01bea3c046461835f334c985d024da7d66d9905a8dc686d"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "9ac89c9961e85795ad18e34961af1dbe200d6217e97fc354089d321c366c0636"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "ca1d10c7d2bd8ef7926dcf3a512d5e773bf1273a0d82791a43ee0ec2ff1b9b69"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "3caf9d7b94d9b19b9ec6055e02a620ba367400a1f709bcd9cbc808692e6c878d"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "b5789af9fcaef94e9286286488382168b7f46743c46aeab08384113f175e2024"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "67b875825ab98ed67e05fa920acc97a36d5faf6e9dce609a30198615d19436f3"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "1ec6b3ad0e0ef99e73f18da3a9911a1e597bbdbd007c013088aaf74333dba112"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "b80ecddc804bdeb445fa7accb1723ba6d3e612a22dcc9e324a2df88d121fc9c9"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "cb3b093ba970a411cf12de6a78b0175bab2157b8fe1564a0b9a70f96735c99f6"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "5996f5e997bd73e57505dc256884431f6d10082b3bce969c377362a4d21a46e1"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "1bf8d01dc8878c8f68202a211047c3e6980060d684f5c90c2d9e69775aeff1a4"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "a7bb0e95cccd4af5e6b092fdd6dc161e85fd0c7bd6057e6578b3a612a0da59c7"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "9044379fb0f746523da9b2c4cce2c0a3ae1cbf102c9ac6e9798f8ed779d5154c"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "5e9c72117812b428f3ca22b63caade23fb5fe8c26741057a9a5b6671929d33f7"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "f0095e5a9081d92f2dd977d9bbb8e0d0aa1dc49b97c44396f5107441e8cb0881"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "9310365fe064671b8cf5a404ce3caddb6b5ec75e4050cf60637a03a9dd402cbd"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "c3f28520b8edac2388a22171f35b69929bcd1b283826fd884e69e2fc1f646de1"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "0ad1371f7b457b345993632ad3eb84693b3f11eab8d111e075d24c52ecee5cd7"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
