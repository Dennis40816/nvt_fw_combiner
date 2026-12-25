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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "8e1e1764d51bc88b9f5ecf60610d9b9616673a20fbdbd13172759b0acc04a86b"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "4ecc4eab1503023db0ace39713898beca20dbcc674278a040c75a017f02021fb"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "cbce8ed818baeda6a1697f022b44b19d9d11cbbc5acd86d17a736a293cd2ffe7"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "6bd9e59d106c47ecbf24d1efb9ddb94ff1a4ae116bc423333cfae471b464f79b"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "c84f8386f827487a1e80c89eea39eac1a73aab8ec984e2e3fd431e2b85cd8176"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "a93f2a42f9ef8d1d2764fd07168d26729dc1bcbd2a2b4433fe06a9ae29820971"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "a51b11b4b6a01bd1f0702c5e60de6c9609834429b880179a470698c5502c0396"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "e25f46a7e6569aad1c1977fc89022ea8648d8ab07e530978249f48d4452b1c65"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "b1fa74ff6b3f5f5dea5f0824cebc11476fb1886eaae1bc1b35d15642e1d34bd0"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "ffe541bb341b8566c89ba6a1b4a796379b1628ff05f2026a8705f29bb4c67d5f"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "b58ab804f5bf0961ec85457013f21105ef1adf85ef58188672dbd9e3cfd8e670"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "6612d2b147d0e91738174d663feb88acf98b2afd5ec4dfd72d9fcaad39692be2"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "f1270abe29d60596a28cc7f2bc5915ba33ae3c30862889e4e89bc49c0c56e9f4"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "41dd1c2fa154425ed6b6fbae03cfb7d40e4f1b07b662f03795b95fbcbd905fb3"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "bfa25d3323e0fb47975973634b153cb840ae4941d0f372bf90877cbcdc832e73"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "92d6b4cb1d7e3aa28aea2ea2b0ae787362edf179475e94f70f598400542d645e"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "d00a13159c86c7e55895b747274a1c40d3b116eb050591701e32b204665a3953"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "abeba71a67e293a1b24868aa109b316f8a0796e6b077edd6dcfccfaaf7ec0801"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "d02123eae828f87e0e19fd4a56efe7d85c73cb85541a33b6aafed7286e259f5d"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "1fbc185625c397de37c9638bb3b9826885f5e5261bc4c9789d60a301765bb5d2"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "c480811f36b8d69744433522d20413c8adc9c78338ef9862b340303faf0f865c"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "8bc0bfd453dec9d48b30b280a480415a0feb4d5414dd8ecb0332f1f0584247dc"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "523b1a198e7f2d68092ac199c94e90166f0d6433e014bcedc264f1f823a7e89c"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "6fe38c5fb45c180a2c6fabbec1fe86c3fa31d47a53617791dad7b95d841d9181"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "61a3d714a453b21f2606ba6a646fd8f85d17ff61bc8b24dd2bc70957d0230ef7"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "faa2e61cfda75bf6d720552cddae864d13127a441b24b179107a54781e52b352"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "8b1a841ed28e527e1ca2316b027f7859580a67d7beccf1afb203dfefc22cb2db"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "beb02b5af4e13b4d887a7a33f98636534bce284bab9402e6366cf08d1e8bc2ed"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "fc0de09458d5ee0edbd594621d87597eb6ce9971a89754f5ef2677240efd9e59"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "618ad3aae0606907ea9120f0f28e8db8b154ccf18d8d7cf3e1a8b7fd98071bbf"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "a06b1532fea48595dcfd880530061d3426321e0c45bb8fbb9faa653b491e4b12"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "15a44e8d2818e9b7b28388689e99fdd368a6665fef21ea41ef4f237664a3705e"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "d54d0acc1fa08cbabea9b0628dcf2a157198126aa772fb6776cf893a1a4a71f4"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "1c4f3a5952560b8756210d080b66cdfad83db66dd7b5a442da2cf9f6cb1f243c"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "b48ae81da6d40e566b50df83accf54cd10e11f87004562a6b1a3c3dc7af35166"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "82d46ccdcefe7671c436071cd8ffdef1f1049b258cbf65c5b53f3108e33ced55"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "ea45d0357b01ca6e2a89b08e7b1e8b4d88618cb69f9d90da2636bbdeef58f7e5"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "f3015622e94cf4d238cd6c458b4bc4a3e937b4b43bb88c924d6acb4e7e11e0dd"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "437bc2e5374c32dfd3df9f00be882696591bd9139f023a89d737bcaea3a05548"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "798ef54bd0bd9373744d2db58d67e37423d5e472c6e09f496c897087ca3975ab"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "0a563f94181f5ac7714cfb6c8e62cf0c383412580a35eec325c5d66ef4895b0c"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "c3a0d18cbe22246fc0ece62ad323b929fa3313d3b668b70bbc2e944a15ed247f"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "4f0f93d17c09bbba1950ff60c60f17b6ae18013ede763165f90920223cc4c659"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "c57f653fedab0bffc648b5a6ba6b38d72bff20f9177cd44edbf1cc81b40e8809"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "a2dc7b7c2ce26cf3c6de01bb6780a364d7da6d555b9ebd51cc37e54f174b91f2"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "18d2dc7bd93eb8042a006264b392026586c55d9bf2a97c1733d1ffd2e3b27673"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "f825de06d3633cad0da9e4290cb122d4d6257ce18ecd2beb8b7a82a8bc09ae79"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "e94c4938c8af1a0b43c772a861efba5135bbe9d91fef1c390bc5829f5e81230c"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "7c28c427ad129aead8da8bd8e765f28e831cccad2c0bc7869deb2700b3df92fb"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "494cb03ab9f8a5f2a844668319beb5ee8b82c92084242d9f21082b6e50ecc437"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "731313d375a5415bdde5266ae09fc11292e41efb79f4a25a27ff3f7895c08ef5"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "461e2282945b5ecccacc6e24c76e419fd1ca029c6c60f2baca84a6e1c04c740c"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "728209d6367e17c63cbca212714b33e499705faf2ce4f4f7685f30f1edc99701"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "fa96f5c8ccaf58147fcb917cc7103e2000bdb1882bb34c46529397a8e293c570"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "9ae3e313a330b345a058504380ed461e6f13bf9d359851b4af061fe507d79641"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "94612b6ccc2813ecf74de030db5fda4a9d194c4d0df0eb8367446d6e34f66be3"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "d763c15670511ef2ba63184d5a4762e7c66659d28a9672ac5c79c3e2c8cc5269"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "c53d37283141c2d5a266fb314b98e44e1461909cf870fb3ff0358a523f638678"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "0aebde6f1f8a8f5269131bec61cb7686a79f1e611070a4ed872c152eb5c34bd7"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "12d30b0347e29d355416a5e512c0a19b274d3acb80d8a6398dd2e7bd95dda181"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "69e4175285f5e3babcbaac107f02a39918992d6041da60cbcabfc9a65669b3e8"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "ff06f5cac8b92fd2008f5b575dbc4ab606134e00134864178e7fca2994d7d4d7"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "c4a8adb86be4051471184de7f59c4b439669ee1356b10de1a7527b75a32afec2"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "8bdb348824f39781c9a3a88e15bb131641c10aadb22589851a2b5fba4ea157fa"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "2643cf3c4f43b2c87d830b060e5ef8c7d104a3a6fce24a743f644c495873b931"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "f30102ebeaf25481e2f14bfddc4f242539d6a469c8bb6edd25cc93411f25304f"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "ecd8453160fdd54805d6d99696efeef49bc5d0f033cc933805b9880e83976450"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "dac7528c461485cea6dc415f5e2bdcdb9195cc9721eb29190bebcdea2f90f24d"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "4fc0f1099aac15b35a7bc8ec85e25826d92e34e11dfc8deca3234e64d35280b9"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "31e0372fd6d6251ee07bc3114184dc83e7c236bd3f51e445f8e78e9fe07b4a42"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "46e6db1898558d3125a8f6c0cd965fd1485f5574b558ec7ccaae5c81f82d35da"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "fa27c4822ba382b3e04db474a5db5a5a85beb5301de1386598c5c6ec79cc20d6"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "3204c116cef5e7f4016c502819afe3ed09629ea706e2a334bf5921770719a02a"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "3322c9aebaa949ccdfa8339427b4dc6ab4752b097a469f15f1e36468716ebb32"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "f84fd275ec74e8341370925b24cb8be79838a42a098e0c5636fc83faba47a9e1"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "96e9608dec2bf0520e0af10014a138f4f5b00e619aca642e1811df7d4981a81a"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "200fe30066501fcfb7b90a115f9e07a500529e8eaf54db893b30b46bf08c2989"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "5b67975a40c3bd0777320373c1e0e386b4818bf7b1e84d742e4f0bbbe848d53e"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "f21e9aecb8e932ecaefb9f7ad1eb07e893cc5a3219b77157f763a164c38a6ba2"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "a9857348c32073a140cbd6da231204a5e6f0c5eadda9ae6ab72ad3f438c6346b"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "3a13fc31df44317e48e6045742ba50e6d833ecd83a27f5135fe5cf17314d7e29"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "4208bc9f3c48385c10ef67861c40c4f668312924c82dc987fa1a490a843e1773"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "90107811c95e162a53d15b25b2e0d061e6a928bb9221d7cecd29c040b28a5105"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
