// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the three AB Merge routes of 2026-12-02 (NT51919, NT51929 and NT51932), and the
/// formal IC publication identity amendment of 2026-12-05. The task-base fixture stays frozen.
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "65e149d8670d28a0a5d6bb49d67eaad7af8af705e82e4d9db948e5e9d02b97f4"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "ca146cfd46994cbc2ebea863b20c8e6cd0fdcc1b7151c8212417a2cd3e95bb46"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "414bc8c62c26d2021bf1db964225adfb44139a231a709074d5c19abffa80a89b"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "14cc86cfb83cf0b11b4dac330c8a36a3379c8b904a5f7e1ccbc2254c9c426da0"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "9f1dcc2341a47cfeaa31f19bfade2ac29c5314227bfbcb7f2fd7a76e38e65728"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "feb21371b5cd44c42bea185865d47adab7cfda48dc13ba50893abf284d24058a"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "53fc8427357b8b321f980497cda880cb521e1c10c4613de090246f1aeec8ed2a"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "507debab4be92d7cb5306457fd74f77b2291217d77394f14ac13c027bb82bcaa"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "6ea4c7c226cc3d66324dd545fa8c8c8ab559bffb73ce149364c762ae433f987b"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "aa6867cd7443fdcbf9afe4aa0807edcf3daa95106b3fb6dc03d7dc23f3594d55"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "8bbfd5c8bb99e908b2e95ccf2157a9233be52746a136f0392c87acbacfd230ab"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "89f6ce94e9618b8efd9e103c06cd12364a030ec51f689ae7397d49d0d98b12ff"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "579c73a2c07fe380ba0d535b9181fa21489c8beb77bf195405057fecfeb81e8b"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "8e2f87e3d5ec01f0ffa0c93f406e719f2ec4de0f543cc7dfd56c7e1ccb660d47"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "da94434647984e6379b7f5ccb1750b70c056f3084e18b4dbac2963e8097d92e1"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "7d1617b440885479b9613718a4aae0b9d1c219a248260ee3a2ba90e51d4d46ca"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "1ed05703910a554525363b024a9fef817e8a4f78a223b883e5bfbee494ad2a8a"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "d21f75ad650c213fe6bf944b9eb4735355c10022555ddb68deb45d2728ef1106"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "b6836be046bde981ba5ef9ceab89b9177b293776196cece0688cd086360cfccc"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "577797a7206a781c7f2ba9a7684bbd2e03a60d9c5dab9474892b1179a792a7bd"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "316a3482590fef771fd6a4f6b34f88d93823f5b2079d4b4c75a9a4915dbf10fa"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "a42728572ebf67ab3bd03ce8e0b88418ea4cb2f1a297f570bcfe0a6d58b7cfa0"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "5915118c54d63a2c0fc1f21743d10b810ddd5f71bfd72d82c18306044cf8869f"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "acef262c576dac3884c7c90f557df7e3cbfdecdbd0b5f17ce095f786e9c6b01e"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "bcc9ba161171ef2c932bfc5b9b7d3957fbbe6d7515b08a3c7e71fdc6d8d1c3a9"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "5e6056d02e84e69eaf3880b047816dc21cf14e7328454b0e4bd4e36c55651067"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "6f5a98441b2fccdd21502eb0362c56be8dd3e3dcd408215d3adc85d8ac2d8d57"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "67bd9179ac9a698cea944dc78660cfa0a7f5f8bbf6cb333200329f810cb78d8a"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "9f89732234aa82ff955e3398d9e4bd78be723542ed1b32c0b980f411d1439ca9"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "c7e5f0613b5803b15153f808497ee5ae02dc98ed3879d5a934a3c140d7316098"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "a8102bbafa03a6350ffc23caafbae8e8df8aca92628ae1051b66dce54f743b7d"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "26c6b01a647e75d2bed5079f9d7ea101292e11053b27f494972c4fc617374f9b"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "4ca77351ad8c190c4315805e627db39d93be5798d03170f7e3f6b8e4b1526464"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "aac00e4d368368a036db86ffb303427fa5681aae23bc21d54159b55efc8a743c"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "0f51bca7f2fbb205f2e829f3475b25415a6a57ecb717a1ebd88712cbc4605823"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "425e78802cda8c8a5cf0a161344eb0bf634f5ed2e9115d1b7145963cccac805d"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "308e4b084099f15dd58c51f2a79f0500b6667bd7dd58036c847bb1db2a1ae6b9"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "e7818ae4a7c05b670d5a692659ae07a110350bbf1280c9fb9ecf7fa2665ebab6"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "621d35586ee724660fb312957ca9b1f552b330bc39806b45b52183e3b39328e2"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "98b007fa2ac2bb8c719a6e328051154297fc8d4f757a1e7b074225c5de008020"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "6c6002b531e924d1d18ce0c36534a8be68301c3e065e552ab1c08c1e431fe234"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "774baf6861e903ce03347e8fe711bdaba0282ef5a4e782c467dfb0ccf15d9408"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "cf4ebd0d96463e926640f9341d0c94d8decde9753a182980a1854055004a7707"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "04c70a57f1567ac69e0eab85aa564bcb0e53e36d2b287624617bb0d75a964aca"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "ecc996f4f7024ee75739bba3ccdbf33c7132c320ab9c7e8656f76ae95c054776"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "9d24fa9aaa24b87870034c70760a1fde33ec9e4d562b40100599103a121a9389"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "f4b3ce4336feda1b6fd0bd2c9aea18f13b6e4e364607ca02fd989d038a55703b"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "24c712f99c6f14bf55d8b5797b700629b7966b79dc508bbfe8e4e155abd64059"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "7a0a926e1c4b426c59352bdaffcc1f00c80476c52823d5f3553dd08c8cb62119"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "01449bffc842e6dfc630276c85af0b06088864971312898284df92078ec054f7"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "f74446398f03449240dc7a1bc5e995efd8d01bb62c45fbbbe050327a12c67c82"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "89ea270d08a11ab1af9908f4c43357f03db1fc6162dffcda4807c945a3f2040b"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "e02dafb48aae01931000adfbe466c634f834e41895cd0988e6a22f8147ee5587"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "151722798f69c87321986c2e8070c1115f91f92b28bff9dc1de3795299dbcc62"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "904a351a7f851f8304a22e16bb7ec423c1644e6c33b97ea5bd24d8117725ea75"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "632335dcfbfacb1f25e1c04f9110042fbb7066d23ec018b86cea3a40ab7c9fe4"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "7abc671b112aa10da5e85e54001235bcd25409e840f9355fe3655a49154e996f"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "1c8c5b6eea48d651a0b07cad49b55c3eba641fcbc2e218029fa430d4a151cfd3"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "ee90996ebe2ceb8016b6f76a2272f7e0c6fdfaccadda3d93552df0ef6b46e660"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "7c05613dafc3bca02b1d2e204df5d4d732d68a8b62c6cbc7e98303e3429a1f0d"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "3aece0713e3cf674a720d31b7eca3636e5573862a0ad8d7478f9743d42d2909e"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "2e6d1f9009e94da69ce34af8763b299a918075ca6fcbf82350b22d71817e69c9"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "98a225cc1c6d096eb88dd4f58f4c73e403f00b6947e51bc26050697f210a9678"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "b1d61bcb1ae75cfed8f770e147ef370d988a05662bf28df6f39653f7ecb4ab7d"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "f31e401204b9622f3203fedb57fb761c1517021db51bfb24b6724b448a001b4d"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "4725c5964e933d9880d93b269af707599a8bb027820c9af4d2cfdf1b583e12cd"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "4d451f531e7d17cdaa7b12d83f406575ee02866d74863e49953ecd0024fa7889"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "6e837348401c07e4bff70dd1cdcef521532014078a7ad99670747b9fff10f57d"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "23e63c13261d796f782a4955fcd41f6566722efedab40063fd966ad7863e053e"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "24e2252049031c7d3d512c75572b5395622382125e45241a7fedac20c2903962"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "50a212bd4d3268a9b38986b52bf481089a61a91583e68200d1b38060b737c149"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "fb243581a232081ccb18a118b89d7a3c05f6426e040dcaad04cc1a05188c34ea"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "924297df1c2e9cca963991a8204ee838a386d4d13a86e1483353625ca4ed2b3c"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "73e3da05a240a5e5f4ed885775d8feee29eb8a9b491161151b93ace34cd49fa0"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "93760154582e051b4f38c85e69375dfc8172273a4fb91bc701daa2e5e74d4dae"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "b99d2dd461c172fe2651c92d4d4411d384816e1de89d56964df81c3db4af5fdc"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "f8576b3bcbe5551976044676c168af38ae625c89185382fdee08311c3eb5909f"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "607e7d55e12259cca2f36e7de9ada35a36c562522ca42e13279196c34f7c723c"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "df6461a810c90993e0536d793148cd643dd2022b6f5c4cde5d05b271cd8ad02a"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "331cd1244b12d2bca0bdb3d202096d1cfaf395149e8acc4de2ca4e4bfc3e5a40"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "9c064b20b65e523af3bbe1b1fbf791ce9d66e525838fbd4462a73edee2eed1a3"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "5857494d2dd2a2c99500b4b54d6492962225cf275fd75f8fbdc25617dbe8066e"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "d91ad41244fa5d9d50ca45b1c7ca7f3b1b9c67f6eac33a034485fb72167dc63a"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "a79dbf9ce8ae894c90ded4551d4cd55c7e1899436360a1221f140374ca435319"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "05c881d20725620236c74de8e78cdc80462971ac6da507bce889514b450bfdfd"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
