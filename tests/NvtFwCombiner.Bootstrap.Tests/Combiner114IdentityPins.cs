// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the three AB Merge routes of 2026-12-02 (NT51919, NT51929 and NT51932), and the
/// formal IC publication identity amendment of 2026-12-05, reconciled with the
/// ADR 0089 overlay declarations and the ADR 0090 optional NT51951 LDC input.
/// 2026-12-10: the TPFW naming declarations of the three AB IC rules (ADR 0050).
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "3788ee7eb48ba93e346adeb9cb010f97cbe35bb247e187df199ba9714137eec3"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "c48cf1f8ea5e3af3de7d67de557d220d69299d6308abd5d3ff68752a382906ec"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "fc8860dbc1ef36342e58a5d8627d2d0ec33ddd21c4fa01e75f8b0dbfd503e93d"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "17f805ed4b22cf5d0604c43e6cf47b4259974b643fb46836b025568661a70cc7"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "d32c7963c53ee352b270d01d9db793394940675f199a7a58c7b3cae19deba3e8"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "a04841a4d3a3ecb07741d8e558c61d60f84072b402ecd1075c4cbfc9c923790b"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "78d8a1955116fbbb51bd318b8567e14d349e8c51c9651658284fc30f2694477b"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "1b04d197a9e00a8ff9cc24624fb2e850531aaa186f92fd0c16dcadfde11276fc"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "4126d1798805db0f77a12b357f498fea53b3ada12fbccd040774c41fd59b6b2c"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "50dcfd020e9452fc445379fad6bcb0c09a2f6ea02c9ba2d97028ff91211aa378"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "c741e86ab067bf67d7d35eda4ecd11dcc436f577753ccc3c69fe084678e05777"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "901a8a5f4e6105f36165fa884936a474558cfc39b236b608ea7b4b0762ded00b"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "d7e0f807a83dc863d52dbf3ae225714d046c0b98167126f3edbc64987475ab22"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "d10208896e667d1b83111efdefdf098345960cd3b3f0459262467f52b784fb8e"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "61ddb173c62c7a6b4a63da05d61e7e18d4fb2966b54c450f8a2143fc235ad499"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "055bc37697ea4576cfe07d63726cb6e52601712a38633b1e34651864110c0900"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "09b744e8fd38bad11a64fc17f652079dfe56858c6e5e924daf07ba11ea2440ac"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "0593ffdfebd5708e6204727a5a657df96a98916234ef96dd383529dc687160a8"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "d053ffeb9c5f62f9da4c6a9ae779440c6acd9818cac3924e2c27f0db419c9adc"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "aef6cfd04bb61724c71f2271fef4283681002a7fe7e9f70c164ec72efe2def34"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "d56f4d9d32a35f2286b0040226acfd7894696dbcadea9ee5a6dfa0914197b2e3"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "80307b4c762bd876a94676d5ec3185d2b4db4657c0c2fb6735be050800944f64"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "a703cdab6e94c8e1280feed4ce183efc11b1d2950af1af0564b56acc3eae2c18"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "5d3204bdba447531fe7a7b49af1a696a86dead068f13e9468a7681270856c100"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "32f39da998e892a5b3679559d9530006874e5956ddb394ac4a6365cb1e512fd3"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "b532db9455610c3642d0b5f9fab8c6921ce9ff7026a96f4ca32cd4b30872d0ac"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "c687be7ca2ba249658ba8487c790aae81f55f5c8f04c5306bb2ca1f2f86752b8"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "b8ce71fed67d632b38464b6bfffec7580d4fb81fdd15cfe74a827e5555d26c81"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "33b13683098eade62089b665398b7793ee8a83328fd170579aa30316ab6e02ac"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "f0dd00d40a7c9e08898d5af5ba479712d92e9647c385ea1051cd6153c35c0662"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "ab7cf8dd1635c6ef555f02db2b21bd04a5678b518f7b724127afb58489c9cac4"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "49d12278bc56e1d51a5692dff65e32b2310d0dbd4424614155c124072fa42a9b"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "b113e71e451f107634aa210baba158504abb095bba1b4bc9b6b5601a0b283c51"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "1bc0d0b438bb1bd74d9cb0cd0255eaf64f60bc23f35bfc5ee18b38700e46c070"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "7da7156a567d50773d1a4810dee093d4123c5a7e09ac9111f2aeb6ffddf67110"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "8712591741565b478b67bca049b0f806940635ecec9221617d6baee8471d6beb"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "1e367921387343444ca2206166ae3fbc0756d24f903ffcb63b5c0f12b4a27cad"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "ab1177b55f99b140e52554e63d98b30e26bf0ec14bd560fba85f8462feaa0f19"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "d00cc63906184558f708294174068762c009bfb70342ae2dfd7e4b46bf397d78"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "ede2ff26a57589d5491a0eaad10b7322251066dda1cd9df65e4c51c975e459a2"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "6fd7a85d15c1857dc41514d08dbf4e67b9d162dcfb9cecd4f4c833035674a40d"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "1207e75ee6773d35bba6388f0a4106e3d46a701ffe8ae6bbfafc1a572fea0f0b"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "e03bb7312f6d6e41486c5b8d1b9a99d0ab0e51ea06ff66c9ef446ad47827bb10"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "7de7e4a53c79fffb4b5764e2f50c08daa11dbf72f12b12fed553e9c722cc05e2"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "7890f644f211cb6c6a3a4c035fd0ec527632225f5b12fd3f6b7c0a0c3d006980"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "ec03d18beaf0bfb2751f2b7fa04b15565206bccfcd7638ad78a74adb2e41a154"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "0d1bdacb43dd5d7268f168ad89d3ffa5f19ff50a9725257c7a40d0d9de2e29b6"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "9884be8f906990078dd6ab42430740370a0c08acb5ec8b1e6faae5c8c0021140"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "74d3387bce195383daac7ab2d3656a84156eeced44f8dcf72bc06531ef9ac719"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "18700b2b49b96b3244d1ddc4bf8ab7002ac94092bacb45f89f906c49b5b8c442"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "9b9ee171d766998510095472a68e08979b4ee1b94f41fc61cf251f217ecc1871"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "6dbbeb47ed05f98f6ae2ad73ca6706ec4ac668fddc7b81e1480fecbd4bd28366"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "bd3563950c432e4812dd24712a90c1c23d7b9b3febcc0769e14790f289501c76"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "2adf193724519ca49e34a149645adfc4b41078db009ab50b76bbdb78b8265f13"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "5ac952c8736a195ffa37f285bd80d5106b38a3bc6125a36cf0a58e6c5fa3ff0f"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "059abf300f09d812b6d8d772b1c8ad7c13f8571307d714b0d52b05cb6f72bbe0"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "3bd00fcbb1b7aeddbfbec6d24d2ebddd8e498c8c5ae9734f388fd62a242a5729"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "706e384aabf3bc681c3b4e64be1b7f568921f3ed1d65de3fe90c37e8bb927c8c"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "0117a792d89d8258291dbea87be907ccc025a32a01a7165c12b35d5adca79751"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "c9390233fcd207e3f90de104367483841fb1793603d8a023212f92f03e6829de"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "b00d38ad8bd58d8e0151b09a7765a78b7d2f477d5737c1717b0f346c6c682f33"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "a2dc2f7a9772a22666285ad401f62d18112ea9c49fc96211c994cb845de10cec"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "2a6876d2e1a751f27971a405707ade41440d48b947da8ee11013538ac0d38137"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "1dcbade383f1074a8dfd535b9a6bfb5434571beda7c5a35c0be4529976897e4b"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "682de90c7adf1ae4fe26aede4c45bae96fdaf3c520d83a9bb6ab4ec1da23ba90"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "8dd900270b75bb548ecdcde35b62808f7cf0d7a7c111d13f1a0e7372fea9753b"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "7c2539b391c842867a8fc50f3e47fe10c93d392a74ab5cd76d4bb7310f73762a"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "11f9e259c42220b0bd157c9f9ad68773f7e09f9d3fa9d1e09c30b968091be58b"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "3f7e5b3a8a71ebde7155e0dc2575d0d8f1aa6ef1cbdcde66436cbedbe6895537"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "e2e33fccca5591c3a43799ef130f255e1864e9b81da3675a79a3fe082f6f5048"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "81f8c8a39a5b5220e5b652be73d1ae963fd46673d13fb794f839d072c084022c"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "8e271404ad699b5f031caa52b69e9a564b63e47ebd4855c124157a8cd2fbbf2b"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "d66ca1c8446732b2f465d0a1068351b0f2f7ffbfd653f6e0185d3048eddff475"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "927063dc53cf5820f38d67449949896cd06ba04ab359206d74265e560f6baf87"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "416e1768b106ea594e787b7dddeb541f03fc2657339d36f800b07918f5eed9ee"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "b8eda8aedb60a3bd5de28b8124a21a6cbdc3b09100f11d948944e828db2cfe56"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "8fee584b48c3fb164d6936a039fcc7c29931c5de21c0d50b210ec00da69b6bc8"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "ed83d7c3fbf6d656913d51331023f00293fef6110669287b2dc58fbe837b56ff"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "0f6a7687a58b51b9759222f17092e04518340a8ba58239e9f4af4b5e164400bf"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "a4c0d4b821ed5731e359ad9bdf139cd93cc65764f98ecb93399f6efa17d23c1f"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "14b44de318ea67301f1d940839ceba4eed2a7d653f090c1ad9a958967ecc012a"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "ab3bb30878b21dc197db15fbe5f688afcf4f3dcb45eeb7a8d65ea7b7534cf223"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "b9eb83c2648dd8593e643e70d0ad7ecec030730368d8ddb5c461d27587437cf5"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "7f3b1a5144d648e3a824580188f77cfd95a5235081bcd3beef254069acf067ce"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "092623e8d2d83022e0591a3f01c02eb01343dc2269ec60ea2641b129c0763584"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
