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
/// 2026-12-22: NT51951 AB/Standard LDC declarations rebind the merged tree identities.
/// 2026-12-24: the NT51919/29/32 family is built from the target files; the tree identity changes.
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "ae2775ac02dd9afbf759baccfc350f8ea572cbb9a0397b81cfd2f53d5858b7ff"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "aaabe34ec03f12d1e6a0e366a5d70f14091d0a11102b25f489087012b3130dca"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "f846356808cf62d4131f454e6141011319fc7073275e9244242f30bed050da83"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "4d06a2f78d7d9bd53c77d8d8b4a7ad8357fc7615e91963c49470e216df3d7443"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "785ca466832ed867c5fa307f4cb868123d94958be1165c6ef2d1d80235e5f177"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "ec5deb75a5fd0fcc173b2ac08e5851f3ad5f1bf5094e7dace31832e4992a38ac"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "f1ccda8989a5343227b9c042ee77e6600cefae73e4e057183c198723bbe90d5b"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "a9bcddc6df50ca0a07f081e1734d2e0e8f4f8e045cf291d9dff0f5aec7db2747"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "f658260634a090319a6add0afa6126047a2bb717f58cd0c72fd4f13dd2d80ac7"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "1440fd3737f77f06777dc0c2bfccd11c06bf23cccee0573b62f575e973f79bd2"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "0d4825849a814088bc5fa55d30155ba13996457cf2c95b2deff2860a36b84c5c"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "2f18b846e5325b66f8202705c2ab277f73cc94b9e5b680ba1e359e46fd6a87e4"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "abbd94d55e7398421bfa7ba168128096f03f3ced13be3aff35ba9b16648d9e97"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "c7a17920ecd8bdd8f54c784514aa256d95a18bd864e1111022fadc3088868c9e"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "36b78e16ceb4435ca07abebb790dedf04ed633a1296d707671ced4e486f585fa"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "403ff6912e115dffacb24d01ffcac35af1bbe980cd387e5217fc4e5118f7b73d"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "6ed24a0259c8a872b933200a76b3bf762ede47578525732783671d545a780730"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "c10b269ffb342110863071807f9c4442c8e948ace8b9f986ef0ceba1ec2648c4"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "f75cfc4aa1c177f8d006063006ba48312c1c81a9a9b5c21c287024e74add0cd5"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "f3cc1025c6dc4fcfcbfaa2c6d14259ea42bc3c6d6dda4f0c8887f73ce4da62a9"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "bc0eda87055c2c861fb5b16f3a8198a1557f60822fd06f077d56755194ddc8b5"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "f62ad0eaf67f93c5ac903c4e4a3160c4eeeecb949c56e42055d25ddfd8a8119a"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "5a4da903c8285d2d72e56a8bd58a5618ba3477fe540e596b436adbf73a97ef0c"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "656808d53d67dc68db0e81b31c47c1bcb467f31d003a8bf7b27a92f40d3550cc"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "047e0b1c21c362af26cac8bab69aeb7308be812e5ade32e5095ff1ba40fa97d0"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "73bd04fad4485d7d67a57037dbd693152626fe13c179b7b718d1ad6be0ba7bfd"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "fed537c296a1b42f5963f253de286d1bc0e6239188b2205de8a1ca1e18b9edf1"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "50dfae137803524e22d8176715ffb8941de944a5a0339dbe3a9557216e044462"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "abbf005ce2d33dc6971a3534cfca011d8ece1fd9504ceaac39ebaada2264d31f"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "5d1b8c221b7cbe39e267b0a2791a27e483f79879649ff2e2798c63d737d04459"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "c0ccaf6da5e037a0ea6d65f002df561a994380e9b705a63b5da0b7e2cbf294aa"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "f7fea05c1ece42ec39d06d7e8383b5a3b9e932b0ce4021afc22f8339c9507d16"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "57d8a48f298e5e1c94458740a64ddfcb40b3d2ce27b8d82ff43ed0e905d944cd"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "201323fe084aa6e40e08963a59d6f7a5b7ae9f446113fc121049fca9402878c0"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "9631e8492877196f8e64f7c55fc553796a55a7920646acf42fcc41adf77fbe41"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "ed896feb40ec0ea5ff463007dda5a44f23af0821be44f493313ed21790823a37"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "b2ea5d948ec8199b62c42bd00fbf06c09e148c76150e520626d6646b9139dd98"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "9bd8de5534fd38ffb4ace337f554059b353d301250ff76c53b2f9c622a2fee1d"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "f1f6d2a99db17db46d075080ed4dc615c1f930ef441cd74955729b0652ef5860"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "4932f530e8330b66666e1a56e92f1761c99903701cb2bba5765b8ce0aba77150"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "d8cddab9d0bbf63e83fa16cf81845dbd4d3c2c822b52777a937c6476250c41f7"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "96b0ef29e2552589a829bdfb08484ddf280b648229c647b978916fd6bedfbccc"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "d0a3a64b47ccf728a677b495b4f3a3eefe89f9dc6b832b73e67264df00d470f7"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "44e9fa9ea8eef254344e240ec70da03d3511d4903820075c26cbb555c10a33dd"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "07bf0cec57f148f697e6db580e18e62eeb48dd541004a59598db96290e50da02"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "6820bc25f6beda7deb3f286469f052d031cc8aad80563355d652a898ab051414"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "58e57da350badd518c675d0f8bbeafb4010dc81b69edb87336cb7f19aab687d6"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "d853799483c4314fea84f01ea12c3d30cce09e4afc4c92377585d7bd9ce6b12b"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "b3220360825c430d301a7b67e678609ec13f88edd2c002a72e2b75f945982dc4"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "fbbe82e7c7617b23f7112b160bcae02cdde55f14403333d610d0a962a1d17e13"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "149ccd73cc21a58ac0dff8a84884fb14e47c3091f1f15a3e12a7b8f67c14873e"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "3624d11756f9a9d82e78d4f912c4d371bb56931114a2641f6756602cbb46c8cf"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "bd630733d873ca548d450bc28e5ef26356dc6d445a971ec99b25de86e22055f1"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "04def9ec9a4f3435071415799ed4ad1393a236037563d45b9de764d86186f5bf"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "6f6ce943da55f64e9dbafa1de0fda89ab72d82a4c3ff603757615227204f750b"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "747b0251cd3691266b356cdd0b7d463ca52ce206062cdf4216fdf4c3bab0f66e"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "c535aee0022bb7ffdcd13ff8217acedb07ca10c54fa38f3297ea7abc0be945ac"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "83bb785a3836bd5469fb7bee90b6b796f75997753bda5fd1dd81cbb6046b0ad2"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "10e2552a833b291d95bba4d8190d444756fc3f0d4c9313666a6ccd3c569cc90c"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "88348b1c9c99a8d2b630d636469b4d2112f006ad588db4c10ed6dae1a39c3006"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "b32ee08ef426b49c36942b79676021fdd024c71c8130ea204601ff95c5027053"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "5a4d1f1c4994422c3e85f0c1110c39198724d15ae356f42e14d539b72d8f8566"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "29ed344fb7e178916a12444c37cb90904c09b4fc7d6ff856c4d95284414f0ca5"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "0983cb49aff9b420bf56096cbdcef59c84fdb15689c9177ae27912dd25986269"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "6932c61f14505d13c9ee39523db53c168348af4629c39936888d5966e488e22f"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "7c6ba733c301d7274baee6a49302a31bfc3ba92f28478a9b1f22d072fd20201a"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "8cbdc4796daf0e213247b4919b13c9afb712d4e2bb439998e18121c25c1caea6"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "b84bd3d7a53e765b2a966a9866065e67337f50d6a0a451c00dc711b12a1a1fa0"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "d54b349256242a5e63b49151d66c959f5f176c249d389888a99ac3d147522211"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "6b2c74db5c1dd5bbbbb8f9d2351312ac38d2489a6d3ea72938c3f53b26b360e2"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "17e3a9439a354c43081d15caaab480da624733587e55167bcb4d105d77d71d7a"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "59bfdd0788a5b8cc5064464cc35afe16e9b6a2ffb6cc9e12273fa1413d20a161"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "82f147f80c7a8be5e6dc2121edd436fa330547f3348bf4cee1f60a9f4f240d86"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "e9035219e6b549179f6dd631ade87cd287c21cc7babfd793a7a438a7b79e154c"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "0faf7bb5cf487049907d85de9f5cdec5f58637a1f16fe50e8309c14d904097b4"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "4932df5b3b1bd9d5dee0d8fb5bdc2020f3f8fc3c8a29ed676867e63ebd06d0ba"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "7d0b9dff8a1e8716ddb5c15a232a427cf76f0578318dafc00b2351cebda3c2b8"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "417c3c6549cda4f04565ba9b375e77fb6faa4595d2c7a7c919d777dd72ce1cf5"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "4482815b6f61ada5dab190d77666f8946dc2ed2d266176fa118ec833850f5971"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "dc3a405795a77c958a9902657576a74546ad5ed7e435bb4043da8aafeef235b3"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "7bb15990bc09a68fb15472b40f892880839ed903c989ef499b58c598d0b30562"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "256e30b0074a678fe056b99a13a80b323f6183bf4b29736fe004e175b8d99481"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "c993596fbde7fef5c5c72caeac950c7295709b1f4ad739fbb80bfac66a1d2bd8"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
