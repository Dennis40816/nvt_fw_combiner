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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "b76410bb9e8bfaf78bf6df2faa02b3c21204f8c0902d318d91762673731b0ee3"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "3cfd6541df6e78077089679ba35b1458bcadf690c9d6d5b8d7ff9f11fc92349f"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "87c88eede3b0bd78f1bdc2ffc80248d5a47a06ecc2c80e775c5c54e2ed30f6c7"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "fe20c23f7e8d139aabc920144dd16bb3e1424d2c2fe56c1cafe044a21eb15b0a"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "fcd7f4493f5aefe224963caa18e92a77358bd4a05351d6932f7a16d7790103be"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "afaddf99be9722f5d4ab621ee1f50a8dfafe28d4676b0b17790bfd36ab2a2f2b"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "a51b11b4b6a01bd1f0702c5e60de6c9609834429b880179a470698c5502c0396"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "e25f46a7e6569aad1c1977fc89022ea8648d8ab07e530978249f48d4452b1c65"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "288a02885fd7ea593aa7995e5e6c45d2cb86b6b3fd3fd464bdb21c97f741ee1c"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "1c608a0446e7ce2acdb8b258742512b23e318acf51680af036b7ea178b040ddd"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "508b38b2225dd9b8ffe1a830e869d7ce6800c8110e6764008206910556b52f1a"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "22b77bb9bc94ef873839affa889176b74cc79e54f52851f2c97ddd802bb2b8a1"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "e783175a255d6f2792102b5dd1abdd72a9df2c712175210c732e9bd972fc63b0"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "d01968204998fc6aecac0fbc0a7043f0702cc26789e1d8ee5d1df157a06631f8"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "0bf634e48a65334f099d3b8a4cf1dcc41a80c18b00eada253c66340366b561d7"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "f180b54d97e58efca3936274e8844980a6b8267f2025fb651c172de7dc212dfa"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "d4c1062569b6ffe88f90ddaeaec460cdacf0e34b7d94a4416799cd5d62e507a3"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "abeba71a67e293a1b24868aa109b316f8a0796e6b077edd6dcfccfaaf7ec0801"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "d02123eae828f87e0e19fd4a56efe7d85c73cb85541a33b6aafed7286e259f5d"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "02bca9b4917a0996ed0235f7f3d535ef9ccb5f8e6f9daec2a3702ba0fcf6e9ef"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "6f8f986f0e76a3fa3b92e718ef85192f815ca8d3562661d97832d9f9870aa849"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "6249889c8b74e56660c834ce940aa644fd26529ab577a3e86d0cba3ad52db166"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "58b61499defde31b0a0fc42d96f148df99202e11fbbee805bf085786ada75ad8"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "986d2f5206c5f08fa0ad568ccfc774371da60d0727448b12ce48591f0dd5d330"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "4e574f314baba1109d8d8788b4d334a4773f3947f9f7d9484a0d200be2229a69"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "cddde32c4cc3ed8a9d065098b05681a773c7d945cd521faa9f48349ac3ce0b7a"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "40d11101344a764535b5425bc14c3185004932161d3cac0416413f8464171d07"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "beb02b5af4e13b4d887a7a33f98636534bce284bab9402e6366cf08d1e8bc2ed"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "fc0de09458d5ee0edbd594621d87597eb6ce9971a89754f5ef2677240efd9e59"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "d57e9561b0a7bd38cc0701bc2f71c56e619f44aa7c7903bb30ab27116d58cca0"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "2a1f6faf9fdb5ef1eba1150fc8e6a271d26b237308d0e5a0636aa432ec4ee301"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "5f27cb79c01a712cc08c9b1ba8b71f54bc1023ff99a90af338d96b0bee60759d"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "8d4a455a6df4e911891424d15395cec223996e31659eabbb4cdb75982b5edcb6"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "38531ef1f590d3313a292f2b6ee570a3a255e78c3683d72d42386ad03f5f878f"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "9a923fa304fd65bc84b99341b231c74aac35ac491c3e338ed528a2a265d8f452"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "82d46ccdcefe7671c436071cd8ffdef1f1049b258cbf65c5b53f3108e33ced55"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "ea45d0357b01ca6e2a89b08e7b1e8b4d88618cb69f9d90da2636bbdeef58f7e5"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "1d757f17876f805ad1a839ee13fbe47855dbf7cc7af87ec8c1c7bc295beff73e"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "e0bb6d273eb495109902607cfd13e7a2f6406d3b670392fcd2295854cba96a52"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "c9e8325e1ffafd1679615183f8d2f357d1aa7a415ca9daea85a6bf972172c7e0"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "5797f58225cd52e124292fa8d4fb4e2269b6cd06675f3779bcfde73e2054cc7b"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "9dc5197f6c59a7c2670fdb4ca9c789a08f01240cc37220e35f8e6f893acc350a"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "866ea7b3b3a7b1b95fddd24ab3762afbab44245399e4045203e2a0f6e2c36a57"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "c57f653fedab0bffc648b5a6ba6b38d72bff20f9177cd44edbf1cc81b40e8809"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "a2dc7b7c2ce26cf3c6de01bb6780a364d7da6d555b9ebd51cc37e54f174b91f2"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "c5799891890e02d1e3281631aba33453aa7df6db1a27f4238ad34c9884355290"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "f3964e93bec6bb974c367fed0d1b4631d4f637875c05466c6fa4c5a92b5a4741"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "f0e420ecc5f3f07e2d809420d80538d599d2f6fffeae6f55aec46ad0575da029"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "83b00551acb83c6d38b1da64c5518bf0d7c3f6777865c324a1374c9ee9ae6ae1"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "6805fa12dbd5c929d498423024a4e03d619bbb4e26d2e4a61d9806d01c75bc87"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "41fc0e4a2813f7a5549d71163f49a9be660f287e8ee14d96a764143d273e1dce"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "53dc0394706b19ce93a9db70e83564fbd94433e68c4556cf79897ca247532afc"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "d3eedbe31f1e7790938cca300894bc29be1df2bb0fbcd65feac380d497eeac86"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "53476ba7c14ab1270bedf24c6f3c6150c57008c1afdf996c33fe249c5e7c35f1"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "aac11bfde5627a9da4a11f0c255ed1f75de3b5fd282fd43a4eeecd7bc3630fcb"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "ab269f366ceda63f3873c5b1c1c732c85d56f0c06f4096b419c649e904d056a9"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "65120fae4bd3472e5e4a7a0e68b3f1eb01311915f0851b1ee8f05981602c8803"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "27bb2e54b22271013f31f796a3f0efecb28c1e6c1e750e7d1277cca31a39489d"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "d587c70926cea343429d00b8c8584e62bb0702005a7f7299823bc3cb588508c3"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "fc944d925c4beb0896922b8937899a293e0cf955bebadfb6de668a2399daa7a9"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "2966622d29c1e50bdbd0e5885e8165f9039b439a823f5c771e81bb77b03dda17"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "4b6eed884e96a478c29b9bf8ecda67c193ec13891d60f22cba7cdd2b830b3341"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "d6b5c20f7781a7af7e776ff3478476b4c089f322e9cf2c89ad7cd10c7a03b443"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "ad4ede1d2cbe82567e010031ab73bd855873f4d6f5c2447dc93a161965bff0c3"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "914e596c7b72e499ca5ac39bb0abe700720c76bb7400cc433682085637c150a6"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "1e186c9f3590ad68aaa94b8e52efccf9deb72c4bdddabea25ed7b80e6a25b275"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "396528fcca12cadf7c67f3423c8d467479857beaf41b63c77c62fe0a7d51b80c"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "02a72835934ac25fa2f4c4c7d325f8e78ae7f7857814303ac576f04ab10ebe45"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "4ca039fa70714adf282e3c1f36cacb3c9e931b4e054373c360366b281a871eeb"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "07e52f27ba640b6dd218b81c6cbfcab8e262e2faa5c136465364bfa02e70e66d"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "e9926dafd0bac919ed004f2a4876cae94718239a4f02d8b00e0d12cc54c9df53"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "b8c498816c4cb94926367d09570e9117e977c043bdf544561e550db0af7d85f0"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "0b6cf57c38d2838f3f4ac09afea77bf6808401106e33fa6b8b6eb429d13d846f"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "1b481ec27ea362a53ceec57df30b30bae1ac41c203578d42c5ca7c3df15685b8"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "9edb6e97ed799ab1159d3da48a5b23a7d7432bcf473be54319bf40dae39fd767"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "5f01744a6dbf70e6a947cd918c3a272d2ba3f2817df56bc8a69b624392b8e73a"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "cd88d4e8de670b8f3ea390b781a8cb55020b9776498419ee99cd587a09fd88ff"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "925fc2f798f5537c60ce23a64491fa1edf9b501dc7a667c5ac2a210b2537a3a3"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "83708ff7ca4e66fe8bb74fbdd87f5084c2c93b065b38ffc1da66c72f9bcfe77c"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "c8ff9c1b88acb70f9be052734f9e0b002dd1bac6e0d6c5abaab8ea99b63cd38f"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "b8649b1286001ad40396d482c3ce3bfc4e65e48316b07e140424a5af753d789a"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "b1b1322d143512b3fbff7cd5126a2604ac6f0bd08c8d1f1407a2609627a6bb30"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "c8805772dae1767beebafe7969389942c3bf3a5a0b6cb301e2c9976642fb52eb"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
