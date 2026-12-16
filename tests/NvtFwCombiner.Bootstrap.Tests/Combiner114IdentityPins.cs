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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "df6c664ded1fd5fa0ab04fc5c715654ff9f319a060b1cb961b4a8a98aff6d1fb"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "7021160c6c26aad406459f92d9d61eaf30fa4b7b935af44c158fb634f58df2ad"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "476b2662b47e4625ae1cf9fdc4027bbd7a338d8a9efa002a9d3060d2d9429fee"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "9b69c3fedca25e1f2d136670b93fe193b09acb7e992634876f4a2f6e3feabb2f"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "53fb29c5ddaac78d5e7985805fff40e9b619d3d04c1341084d66c91f37727a5e"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "7512904d15101e854b94334f4ed75d341511d175943891a4821b07b088f3f9f7"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "de38631a7127e287d9c6261ef0c4cabe58e70ca5c931a8a649685a785ef83645"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "163547d63c2555a56e51fa85d11c6f13475f122c931216d41aae6e8731bc8d68"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "ec4bb87b220a7cd8d18477a17e385f47dc16734b6fc3a23117a8d4db387fdf34"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "6621032750d209a30cfa8079b09b819cd87f70f553e2c6669ed0b85b48f74a40"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "6801df3cd2d95b9878f49f0690fba9a800c4cd01630dbe25021fad236034a35e"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "97bd92b98f52a77aaa21a6ec80a6472d129ea8c33a2a1632a82fbca2c6fe9972"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "b4401642cdf09076807494cf3d2d3f7e628f37bbb5d546b32c6ff465ed23fe9f"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "16b275905c95d7ed2ed69b4115dc6a91b14253848683f3c60d5ad1adf3b09373"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "81bde151571446724dfa926924734049a7005730bf2493fa6be72bdde82eb603"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "cb3631227f94f541ea6db24f5a0ef13a4f3d2167e52446fb5e184036eda61147"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "5c6688e9cae7f8c4fe6bb491ce6e9415e5bf8f6138cd745eeeec4e5a2239b630"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "eeda5f136aa2221b3a201a3456ea0b7d82bd77bf4035a877e82d88ecac1f1f84"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "bcf7c1161027fdccce024c4a227b6c2a1cdf3449585d73a39b7bd0d4448db0a0"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "0b13ff3352bb29773137be6428a2829c737471e18fbc310340b72965c14fb043"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "092555f3bdbddb61736eb4cb535a8d8ff328267880f609e3b50b8c310289ace6"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "33df8cb96c88c9ff18b56ed9205db87a5560789b6f507b30c7406931cdb78f70"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "a3e05bfec912ae9d88146cd1bd88cb5cea6c17619114af030f875049740172a1"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "b040404e6a5af3a60f665e9ca93e0fad9138d63dfc888caf888ffe674c7cda97"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "11baa2b44e49dd5087e67575a416ab0cc52fe99bfa3c74f6420436be6856fcc1"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "aaeb43672ec50553acc1dfbab5c517f43a474435ce29061a2d50e7dfb5b485a9"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "db825d20a0706759b39064d4f2cd7bc2029ea79d0eb1c0c5074a2b1a1b295875"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "3764d961ff4aaab1f157b1a27a46af4583eefaed389761390ca6f244fcc32399"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "36f7ecde3fa9f696d0b05684b9abc1acfc77519c33cd3bf03c70e792cdacbd52"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "83a9effbe1ecbd9e18bcdd9d0ff6a5d684b0d8a06c5c9b0d228100674bec0473"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "3d97585bdfa31bff021462ec749371e3330b591d689a0cbf311771a30d181d30"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "c15e981686b455e97c43eef9e4dac5b41366f60bf822c5aa4ec916537e92bb18"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "cbc4b6b417fc967488a4d6f7ba09339d6b437747865839a6be825004779af4df"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "8703caafc56187c100355a7b247dfc9a572482ae25de15898334b347685d8d58"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "59cd386def87a0ba2ffd63f7196964f3c9807b3cfdbe0d49b8403e0d959db688"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "eff1f07c1394f48b130f808cbd17f66604925b4b46fa3cfa5072e328d40702d7"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "4c034cc691b55cd29650c42fa1096ee6cfada7b750ef15ae45704a32255ed8a1"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "5d1c3856c34b95706c219313477ee8b3327c70dc6ebc744b876938d838b1bf56"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "b8586f95801447a5ce4df2e75e91962d69f875db4275cfb067f723edcd3f5269"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "f3f69a2253397b5c6bc81987fe68a08ad7d7e4365b894e02c4fee4cc3cf3db6a"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "da6863e7af12405cb9b43efe14e719ede160d16e847411f582c23e5698bf0dd1"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "0a6d232711281fb99af48de6833f14554f7e11fb8c93fd9bce3c60277ae246af"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "e10b18f84ce4573ee295e9f4d6b14c87765ca1b3329f3e2f59b9affba251368d"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "0f3019e04d87fea4eb14ca35e423ca102a0f28383b63d1d27393e7c7be6a13f5"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "1dd24110ff28037e9b0ea79085b045c63d1c812c2f94aa8b6e7ee97520afa266"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "d72e6c9edaa8ad08fe16585d84815f766dca1946a6ea20de843dd7eeb447dbbe"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "b17e05483bc582039e3666ecdf3cc6a07800628761b17baa4fee7284013e25a8"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "fcbb882c3eee1b0901040e50a1b22098d4eac5fcb470ed5c833e0a4a9a6a0356"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "74042296e9a99f86995200d77ad9913aa219f9bde4426ee7a6d24b0378c878ac"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "b0e4d8b9418d1ce24c7cd07cb93c81181e6904315e8cf7eb29e76d4cd2499dd0"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "3e3609691b7595c0856f4fbc6d0efb56a86d6ddc2155dfcacf716e1360be2321"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "50250945fef31f3268e5ee076a4b5af57a43cb020897b21df917de2a6f20ab8d"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "b6f35f4989ca8ba065c898ec23b16d1eb991b0a1eae4216ddbd0be0757189458"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "721f2d2ded9128272c8f83f6d319a78d241c6523258ee4b37ae086e551b27447"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "febe312999aff72358c8af2c39eee04e87fcaaae3dd8890e245d922220453159"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "4abea0748c2c00f0283f3076118b0fe0038b33c56e3ee7f516b5562e9c5bfa78"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "1810cb03a1637cd6e58739a81160745063833b444abafa69b14f8aac9ad20224"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "9e4dc2f8ccef4928f46324fe84cc354fa1a28295b0e55a70be32ad1c00732c20"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "2d38fe9925ab971734817f0f6bd3c1ea544750c73aa032bd2e782984d2a77918"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "61747d638703f8b3aa32485175edf75ab2d54029ffd5249967421e8114bb4684"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "720f68953b44ccad6a519842f935118add777b11a94df582958a8779128cc611"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "b5e5e9fab195de58f80d54797b58c356007f88ebd17071a46d1e5642d64e5cc7"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "b59d7844ef7ac6f4c9837c9bb106487095ffa39e9fb99f1a3621d0d2fb8896d8"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "22d68ed639276de747ce3a2b77228fe420a0c3c466857f6b0ccf8d481dca3916"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "25f20183e6062b18144037b807415920ed0dcb748312db859e8f99d33e55a41c"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "119947efef71fa587e7cc914b0a67b95910d75830c87aae3525e7034a8b3bb8e"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "080c30e833ba712e6fc6e89cdd070cd25487efd881d8582499d5f73ac368ee91"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "7a95760a6bce9ddba0c2d9aebcb3c413b51ae06a67b2139cc286dc224677fc9e"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "f828a57fa7d563194db5c0d737524e8eb547535c48e9cda106f702cd1d873a68"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "664f9cdc6139d28c5862ec66b9181a82721210505666920b2faab87d7c3bf23d"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "a3b163926d3f59634e9106f925093b257242994246623bae87d52eade5ab29c9"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "2036a6dca72b3af135375d4104717b4c313db43c6b9b0666b4e8b4b15a991c2f"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "6434e20ddf4ba91193b84437c89b822a43eeee0967a6026c981d8df676c29c1d"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "6e375c6b51e8d3bef14a4a055ba384d8ccf46163be3e41a583b8793ab8456886"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "3a1edd415dba8091d6da5d2dbe3cae7d6e15f5def0a11f6ddf78f2d8a832a074"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "aee12520b389f1ec6d771fcc89988312d8e1b9c9a0cb8cdab3be0cb1103f9ed2"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "b866b9b203a87af129b4ec2a9032487f49afa416b37b0293e57895115b9459ea"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "c9e0685bf0d57dc3dc0f3ef33485c3ad702df0b55f158210414cff249517255a"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "69f78ed551bcd81f58723a69348951a1e6552c95793446be01ac63b904ce9fee"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "1de16c3f0956ead72556f2f0dc61c8d3de0796546c86ca9000544fa305bb9062"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "c983466e860bddc7f5acdb1bc95857568accee1428626256fbaf8c68302b21e9"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "46cc4a768ecc79100b344c496dbe935f328eae833db7deb8b577efee4fe165eb"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "b5ba42a357aa043f9c1828aa345d57a1ec098ab5d5a48e367f116b5d5cc2fb6d"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "a54e9ba407b1e1c03fd466876b0a950e0d0b176b2d646998e8003875679056f7"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
