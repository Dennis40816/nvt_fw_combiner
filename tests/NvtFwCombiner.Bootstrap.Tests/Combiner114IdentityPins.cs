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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "8c8033bd4d7a1b553a2d4877a98d36ac7c11e2e2f71a758a680dc3e12575a6f3"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "38c7a518bc6e929cc64343ab146d3e11b7db2ea1d0303d4ca2b937191995bdf5"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "5ae2c836ae7e5b6365cb584981ea6b94d5f60810408353de3249b08987f5848e"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "67cd97f3bbe5976e9c9ab4e3c047d8bdddd54d956682cb3e26be862717989042"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "ab5dced422e15465ff4dd1a492f51eaa9c11359fa2183f66a019682487fe28a9"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "4e5736b2563742ffea29028cb0b1b326d3096d198713c822b4d21cec4a81d06f"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "1af3769d105e5684607abe625c556316aa55a245f0ed5afc1f52da629371dbce"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "5424c37c95a8f43b2d04e575368d07cf4cb6acca5e0897fe378e14d959e29c6c"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "22715f79eeac92ed3ba4f2e9301e223ffe8fa81a991aede27c3b4b31a36094cf"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "d1a8fc76db067ea66a7369f9c42c9485329c0a4ffe0da755e44ec419771b63a6"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "d20d30a74cc255ce353f3116c3792fb3da63bf2c698684f1893de3152c80f5df"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "2071f56f610d0ff47ce12ade7ce78adfeab1d0d04f29c62e22f1304a961f55ed"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "1c95c89634c9640ab50beb9ee5550d47901674088b8c434465cda51c95053248"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "2ad0c6180fedcbb79eadd7e73eed4757eb5a8a9e1452014de77af1a99280343d"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "67bb9b7b0602addebf0e0cbfc69627d468e4636c6d18acf97daf9fe067fe8c8f"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "c9b3f6c09ebe8cc707c910e8bd93ffe3efcf1333ea27ffc5ec29813873768d70"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "de696acb2c524bba76962cd1c70f130fef6603b32ad8bfe8d425ca1b575e01a4"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "5a9fdb600203a13d83b8c77ca3ffe10433f661a5cf71733902d65162395a3f7c"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "fdfdea2d5b1d4d9799264bc191a570741dbdff509c441e51ac96fcff555b0d22"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "7a8f9ca65bfe1729ddd5ca51c1ea9982941afb87e9787583bd496aa2ac6a1358"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "64726669afbf0210398907ea27303dd3e306471bf72845f5abab2e32a3b93c7d"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "a377e33cb7ce8921fd216186ada6547b3e7f0a27d041b1ff9f4f015b0aa11383"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "6181ac6fb19b88807ecb4f0ba05ffc7d7a7d62c96f08e003559068c8a78c41dc"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "6b57213361eaf223267da2328c39ac403d4ac44d87b690e5cb679167678fe66d"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "5e38ae5e5d4753f6b562f3d5f17a35e830c40c127d2fae957c8157eced0ff505"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "76801e5e7881df6836a26bc873d23924efd6cf16f2b54bc726e4ef521c1e6593"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "15d78fc4661a03f70a5cc2e9797c43718a75f679d3e3a018d99e4c801b91ba9f"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "83bc2b99c5d3d741401afd726388eb2446b8a619c87f45af0a28dd91a1c0f36e"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "9bc54c82a9b4dd00ae9aa20234480e9f32c8bc113f9ef00fc1f2a3b92cc3097f"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "7942099433dbfb3e98983df2520a5aa89326353d677ed3e05272bde9e587ce4f"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "a07c3994b7e7c84c393c2f65716d2b3263b14cfb701a89c5498acee20dddd782"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "078b021062f039fed01ab2e223de34747242c703608d682573963a791497bb1b"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "6515683aadf4dfe6bd5037560d5d437ae810b01565aa3316e2ad90510a46bbd1"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "0aacd4d66631832c8eb2b232bc2c5ca841af355707e79fc45c0f119d2b664a6c"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "b6d29229b154c35af72b0f7fb391e50b9883d105267f4c2a164d0f5b1201c7ec"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "61d1b08be3ac7c6da5e99c60961f4dbbbe25930b27a43118f4b90bff1b587c40"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "08abed2b1fffe740937bac7dd40b96ec7186baff5ca6a9cb4814815d7056e82f"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "7155bf31d2e9201215d1156ccf46dbc207b2b4b88439b1dc57912a9be1cd3507"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "8b5c191aeba8f59dc2994735c3f4a780640cebf2ceaa49f18365527bb957e436"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "4d6f27831c0255788e388021746089ef1f7ccba9d9efd32206cdd2981b16c530"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "e34f9b16669bd1827917a9a6e5339e13f4898b86ad892fe63b598b425c88f809"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "262dc9d778875c3a701888444d8607436ae699771ebfa66b937254792b0fa816"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "a525e431eefeafe713bec32cc13757c142c65b51ba31f3eb6427867c185d738a"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "3e546838f06a1f90068a573deb7165822c0ca10526db306974b6e8124556d2f5"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "86b5895f48db73d1fdaf5f0da602b40cde7b5cbcf99bd0e71fa7f3679b1f8e09"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "e517b43a8c0f88d0bea406da9fdf96c2dace47329e22f7a7163e5b7d0bb1ad19"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "6597f63ba895273a2c231f5bff542dc3bbbb8bda4453719bf38e022f2e4a800c"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "a2c21f72bca56fafe4be439834cb418379610b663ea10f18178e239f3c3ec877"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "6de8cd84dd599f9cae10b3ffb4ff08dd740d1a436c7a30d07ff7d3b04e3d4c14"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "6da2807f2dc0d376ae4d16a1c262b142c9502e39eaaeb19cc0775ed31b3c4692"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "69c557637ad35f79e18e66b070cea95246b2ff371616577dc59bc46b49620fdd"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "9da4e432c5dc553ba45f1b9630b101bb9a7634a9298fab44019b2286e65be7a0"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "31a037d350db8823b88596f937ee6edd803ebd21cc906d1598eace184a28e7bb"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "d8d8a02c283b10c630fafe54f4d9250cfa38b0c8447f315d619ff27ee76a964f"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "ccf8fbfb4b9b152da2d33d6981d4b28765b3e0f12a1506551fa4a13284a01bc1"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "cdab229ab433cd306f5bb9ba64455e0b3a207b9276b1070a0d2750b8bacbf8dd"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "58f056fb076ea21e96c59071227bd090d26ae3180fed052ff5b5d837a10c7b1c"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "b8cc0dfb7fc209c373955dfa4109cb853bbaee5cf7af6472105b435b459b44a5"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "048d4d026dacbb8c687f0a72e8335d41ec1047b189882e48b4220a0b961281d2"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "d824a5d6d5cd01ee9eea568f7cd7d27f89726a460237d2b2424aebd43209b9a7"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "40bb0c0d32d90776f79617cb13f9255e0b61575df66c8c76936d46bfcc9bc4c6"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "dac69301a264fb6773b1b24de3404d052ef1c0929a33dcce0884861c5f9c51b0"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "9a489c21177b86eb0df5249baf6170507b3250b406b5746b9e006f724fdea37a"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "3910ea27e12164943912d3d098c03f05cbd30b1a0fc0e5678ecba57c625ff940"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "c43faba8d541b7c303efcce6e670a11b97094e024fbafa58d680e0bc2451bb15"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "a7d96c3b4b390222f3a8f49e7b04b33c16839ec2a4ff9fd29753840854c1ca4c"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "405a9a878f351816cc0f2b4c1a77ad79015519939970fc1066f74c93ec80eb91"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "226c2a8dd248075d915ff708808c3bf6f98be9ed6707cfab3f5fc9101dc0d3b4"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "989925adf4fab2069349993d8d60ec18324e4219e739d2d9afcfee096e58776b"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "16cc195437d873bc4d2659af1a2e54bbe4fdf24429f10337e97cde4efecabc86"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "7c3137546b5857195e66a34603d408ef31f48541991924d50ccdd277c0247d8b"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "e3d64efc2d848ede380f5b518c935ece7bda3b34bed07540d27edbd226a84b26"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "24837c0086eb129e963edf08908e86ada7328a4ee39d85102828cedfa9eba813"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "4baff86ec2edad332068ba97a0eb472c5e589aef1d393d7cf257eafc4537dd70"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "ff1bb96d6a3ad936def63d18c951e24f04ed42ec0e969205295589388ca96a3a"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "9af0816f4d9686501ddf66ab6c0a85297193c69b157c44c9171aa8252d685822"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "5f514aabea6fdc834081d1abb2a7c5f5e46441e4fbf1256b2808c88ce0388815"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "b5b6ddad1dc781e752f50b1949db46fdd2482e52f5c2233d93a884c22e5a17b1"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "707f29f657ea4326066bc50cfc39e6b4ddf7d33683ec2b67d7faa6483bcd7262"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "cec755fe1d4a2d5d6c2bdab5daa234586822cbfc7c9c1fcfb1dc2b2f8b05671b"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "2d7cb765386be7c529f425cd3a5ab90afaf7ac2c11ee5b72b7f102d3cfe31cf2"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "d2f2df818300df2cb72ca567a132175cca7ec1274dc2d65878eb23fe14fb0a71"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "195d6f4485dc9e801dfb51f99f3640a405bef08055c2a6b62eade063ac07cb41"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "4bdc914e37addea192a6454c0e99b5e877cb661a3ad936d49fa412fcb23c459a"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
