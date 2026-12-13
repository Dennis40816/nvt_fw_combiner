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
/// The task-base fixture stays frozen.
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "e84ce37bd8be2183494e19393f57869ad4d40084ea340fcdc20dc311ea010013"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "21f20a1da9e5129a7083d65976e418e7711bf720b2bcd9e945f8505034155d2d"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "c23bb70a52d36037301aa73473a715158146b58f6e80f23cd8f3f48d89b3e9ce"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "c079db508c62a6730428f31cafd1b24a5fd013fc3f91524ea0dc3801b06bac5b"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "1ae25efd823184f82bc61794c5a56c98f2fb4080a47b59cfb0075f9ea2d225f3"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "b7f859577b934f42d5fc544b2b71e00cf3afb97de78f2fc26767ecbc2e2eb16d"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "78d8a1955116fbbb51bd318b8567e14d349e8c51c9651658284fc30f2694477b"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "1b04d197a9e00a8ff9cc24624fb2e850531aaa186f92fd0c16dcadfde11276fc"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "4126d1798805db0f77a12b357f498fea53b3ada12fbccd040774c41fd59b6b2c"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "e04303f96314e7e45216db8c0b99a7e827d529fcf3dea8247cbdafbdd216d2e7"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "d504b1b1b74016b98afca199881b266bb2a2cec2a28f32da8430e36af277f63a"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "901a8a5f4e6105f36165fa884936a474558cfc39b236b608ea7b4b0762ded00b"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "d7e0f807a83dc863d52dbf3ae225714d046c0b98167126f3edbc64987475ab22"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "8ebbd93289d6f01c526723882de3fea50279f24b1fd53c8c42f52c8e0af53248"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "9397cf37d57eb710bac17fdee9784d24ae10671def984a6a4bcc54b0490d74b2"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "5db7ea17081a094006f42033337b05d87134717325b9d4e15f14b495dedd5871"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "077f972ae775c62b6036aa6cda0496b70b1b2f1f072965b51797b8e203481b7a"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "0593ffdfebd5708e6204727a5a657df96a98916234ef96dd383529dc687160a8"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "d053ffeb9c5f62f9da4c6a9ae779440c6acd9818cac3924e2c27f0db419c9adc"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "91447eeea906412a6f74592ee66f807738dcf148ef842fe8b5eb8b89ce93eb81"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "b40a7e52f414a481c0956aba03ecb717b6b083b740119e06725d048964098de2"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "813216345c167972d3fa935f5813e2664c26e718720831cffe878b67809d76b7"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "5c65c1058a575686cf4f8c82c689cad9b5b3aeab79dcf2788d37184cdc15c57c"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "9f5bc973fdd3e5b70617bbcd9d9e2de861b2385bf9c024e55da246fa10e99398"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "70fe929cb2c873a7b228f3bf0285b7a8e0f24721c81bc77c542038ff7afec9f1"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "f752e0a4718de95ba95f6b1d4147576e27cd17bbcedb0cc7948e8f3b0fab51cd"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "5b1b10a85cd54ccb0468c4e67431c33f9e760bae43f8bcab9bdc2c2af5778bfc"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "b8ce71fed67d632b38464b6bfffec7580d4fb81fdd15cfe74a827e5555d26c81"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "33b13683098eade62089b665398b7793ee8a83328fd170579aa30316ab6e02ac"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "f0dd00d40a7c9e08898d5af5ba479712d92e9647c385ea1051cd6153c35c0662"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "f54e7dbdce7b902bdd85443421145de48caa456aba5c614bf20238bf514d8844"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "55b8ee04168badeb1beca186e12a53fc9f90c270e3211d49808887a4a5e35910"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "1dceff397bc8f89683aad1876acffbced99737dc6977d4ce0d0895dd08c81355"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "5002a6e5460b58ce9c7f0b41c8400ad822fcfe6cb4603d88b93680271eebee3d"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "a7bedca623eee4a66f11f5ba2610c997dbb8d7c0834cc32c586b79fd0d6ce66a"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "83d3e05876b1a66c73b3aee73b61ee0e1472e36d2367c2bd7db8ca372f3cc12b"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "1e367921387343444ca2206166ae3fbc0756d24f903ffcb63b5c0f12b4a27cad"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "ab1177b55f99b140e52554e63d98b30e26bf0ec14bd560fba85f8462feaa0f19"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "711abef59338499e984bd006ade803c61e663619b8344cfd5d8660eeba18cef4"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "f0b5dcbe8d0ca405dd7b8b5d7d61d93d3862c091abd29b1f66c03f1e01e9542d"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "06945736ed847fc02ecb03d1c744af83dfdba4194eed14be3d9d232c19fc36a4"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "64506555458da8365b233bf67ce8596c2f1f221b68c30c9fb7d516fe09a5ea01"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "a321e2200feeb6f4186658599ffc157db56bc5823d8ba302734e9381465d18bd"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "d3dedd1138395a2fb509eb2b30bbd9e391d069fe4cdf1362c1cfc607e10f8af4"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "7890f644f211cb6c6a3a4c035fd0ec527632225f5b12fd3f6b7c0a0c3d006980"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "ec03d18beaf0bfb2751f2b7fa04b15565206bccfcd7638ad78a74adb2e41a154"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "0d1bdacb43dd5d7268f168ad89d3ffa5f19ff50a9725257c7a40d0d9de2e29b6"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "2b8e56fd8a1f6d1a464f8626d6cde516c58d0080b5cd5e371e69bd905194a796"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "2de4d826eaddd6ff2262e1f9ed5d4adc03b316f776d1b3492724ca9927bd7707"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "8414050321a56c4a5e69dd2c752cf55c9de71d4bb0ab65321885e73e800c200f"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "9b9ee171d766998510095472a68e08979b4ee1b94f41fc61cf251f217ecc1871"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "6dbbeb47ed05f98f6ae2ad73ca6706ec4ac668fddc7b81e1480fecbd4bd28366"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "bd3563950c432e4812dd24712a90c1c23d7b9b3febcc0769e14790f289501c76"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "25e2ed974d875380ab0aefa547f183573f03edeab25545cdf0fa8e1d0b54c9d5"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "59ae54bc1268e88986c283f32605c6732272193fc61d842c8b3cca325a0f6e6d"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "059abf300f09d812b6d8d772b1c8ad7c13f8571307d714b0d52b05cb6f72bbe0"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "3bd00fcbb1b7aeddbfbec6d24d2ebddd8e498c8c5ae9734f388fd62a242a5729"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "706e384aabf3bc681c3b4e64be1b7f568921f3ed1d65de3fe90c37e8bb927c8c"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "0117a792d89d8258291dbea87be907ccc025a32a01a7165c12b35d5adca79751"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "792256a48f51fddfd4ef873ecffb93e7497d25355d9f5af996cebf5e247dac3f"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "18edcf1b56354630d3da1e6cf2442c9ac753234238b2874807fc9719587037d4"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "f9ab9be391ec79f4b64370c305122a11d4bb030b1aa890b5c6527a1bc775a39c"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "f9ce6a3826b14e63c0c42aaf2926ab56e91e6025bdb11cdc7e41cb2a981fbffb"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "1dcbade383f1074a8dfd535b9a6bfb5434571beda7c5a35c0be4529976897e4b"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "682de90c7adf1ae4fe26aede4c45bae96fdaf3c520d83a9bb6ab4ec1da23ba90"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "8dd900270b75bb548ecdcde35b62808f7cf0d7a7c111d13f1a0e7372fea9753b"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "7c2539b391c842867a8fc50f3e47fe10c93d392a74ab5cd76d4bb7310f73762a"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "11f9e259c42220b0bd157c9f9ad68773f7e09f9d3fa9d1e09c30b968091be58b"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "cf5dbf4133d110b94cfb2894b7d4c92cc81e8ad04871017f4ddf99b301548030"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "5d7924f5023f27661358e0e13d7068410ef966826053c603ce3bde923c89bb3d"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "f33023c0e8772c86ad9cc99d534429d4fa1b7b8565e8d74e1cd27bacafd384d1"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "baccfd937531c41b0e7c2ffa02f638a36065d6a4edb2dc5e4933351e54f6fbbe"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "d66ca1c8446732b2f465d0a1068351b0f2f7ffbfd653f6e0185d3048eddff475"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "927063dc53cf5820f38d67449949896cd06ba04ab359206d74265e560f6baf87"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "416e1768b106ea594e787b7dddeb541f03fc2657339d36f800b07918f5eed9ee"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "b8eda8aedb60a3bd5de28b8124a21a6cbdc3b09100f11d948944e828db2cfe56"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "d17151515320fbd83f5f5386c0fe460601727f8dd387a7129962ef0e0054bc15"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "6fc379e163773558f4f35c54543af4fd5ffea451bd6c69820852b9f52dd95229"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "70153a3983b1eee5d422c8eef40aeee29253df65b25d8c57ad8c8f320e7408a1"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "a7bb3dc92cfbe7e7d84f8cb7e36c40918a3479984dd7877dc4383639c7d8b8bb"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "07b64046690067b6154ca392e7f65c13a41693e450d501aa47c458b143c729b9"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "684fbe712c58e57705f03963856e0fb30ac516c3f425a30f0a1c06fc99941d64"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "1a9f3f5015ebe8316a7dc2082e1dc6d85e4ceae09cce725a49c59f72c265d3f5"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "e7d954491efa3c77ea12df0959bde07de8f45628b649115e8a5e5900ac5450b9"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "f507e7d0844ed6df15c5937dd4d6c1ce3f835f72380768de1f50b9ac84ec761e"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
