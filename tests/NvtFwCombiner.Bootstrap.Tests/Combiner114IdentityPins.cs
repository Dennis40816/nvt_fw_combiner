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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "41fecf73b3344ec8d3b647ff4845db4a4395ca6da3946b6e1f895048eca657a1"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "fbb552a471291160c7941fff6455f95683ca716218d04a1a0fc088fa4f2f4bfc"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "7e14dbb2d6bb6866b70171d7427d9256a98028051d39e46f497c3fd7b4cbb0c7"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "d962a3550dec6211f18e0476a93e101ae35e9de6975becde1319e6a7682f55e3"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "f6eca734811e0cb878cfe5559fed8085d65bd5847d0cabea535a10b1fb389596"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "0cd2435a8cdac00a6f0907da847e04f7275a9bcbfe1ed6213aff136e21e7ed8c"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "a51b11b4b6a01bd1f0702c5e60de6c9609834429b880179a470698c5502c0396"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "e25f46a7e6569aad1c1977fc89022ea8648d8ab07e530978249f48d4452b1c65"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "d186561e6e1db7e88fc5bbda088fee267dcfc0b96eea0cfd159e32734eb983fd"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "cfa3a96672bedaa27e6df30be211d82bdc7aeedfcf87429720ecb56203f66065"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "5e5f94a3556adfc723b8d75dff3b3c8078d67e8db6797ac0fcf89e9527981446"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "e2b3cd54e8b719de931cca14ad0acf9266460b0bfe940225eab5ffbb8709a051"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "9cb63560586f77692212b0d010490f8e6a82de5be20118c17cf5ff01ee0d5310"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "354486d3d5ef3a7dff5720616bc8ff22dc7bd6f564308e7c32874d590dbc16c4"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "09abbbca4966bf3ca0faa7ece4d92b47e5e628175513a9b0d84784b3eda78ca9"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "16a01ec8e414a763e1cde83b5ffd787894a82fbb4e9f372371c58f70f729cb0e"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "937ca0546f72f21c3fc022561dd9ccb5efb769584bb0a7125ad007301d228248"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "abeba71a67e293a1b24868aa109b316f8a0796e6b077edd6dcfccfaaf7ec0801"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "d02123eae828f87e0e19fd4a56efe7d85c73cb85541a33b6aafed7286e259f5d"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "c75d178fddbfe64bee79fee7a3f0a86b537e057ce52511f536e92eeb856c3f84"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "8193a5758f849e56c83eff63b0cb5eee37608005a3d1738e90781238c5908fe4"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "f34acf1174286911b36c3712b0aec18fee768d5cb8d04eeb4be3c25a96ba7d79"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "b563495999f72c1f6b8481fb98c29e4c069d876b8982218a621181d33be59d02"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "111b7959ee1d2e529eeaf7ebc1378ebc8f71eff7cb95e30a4f3c86e82f6f24e8"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "5438868bd297405dc84ca2729e366badd8516272915260c32ab068466caacf8a"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "c759e7756077636c4735ddf8ecf3956fc5dd1778f9b60bee633bdb69e73ed858"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "8ff4c7cc71cedb7cdf97455f3b20d40a5d4e7ac5bd97316062c3f56ae96b4770"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "beb02b5af4e13b4d887a7a33f98636534bce284bab9402e6366cf08d1e8bc2ed"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "fc0de09458d5ee0edbd594621d87597eb6ce9971a89754f5ef2677240efd9e59"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "8cc01b4941bf3e1a26fed3fd6c2281506bb8867811caf6fbb74d52e3879d00e4"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "9f3d2ebccae5625f34421c54266c2f60ad56b38692192b8caad1eaefb12bcc4e"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "8d8778fb0d7a3f05b907909e26b5189317e09cb9a0818dd2746b9982bb753253"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "61d829f31ffb4ee6755e64222bf7bb2134ae3863b040a3a6e10ebf69958edb3c"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "8f69e3e8693aa3dca421f897ebfc7431883c4c4c695bf429fee01bca24f025b5"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "9507a706fdac0ec164244513059dfdf27a7cbca013db2c8e24104e2eb9376716"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "82d46ccdcefe7671c436071cd8ffdef1f1049b258cbf65c5b53f3108e33ced55"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "ea45d0357b01ca6e2a89b08e7b1e8b4d88618cb69f9d90da2636bbdeef58f7e5"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "60846d16bb305f13d2ba5c9d2c4fc9a3120f8e13b798427cce8529ed73bb0ad4"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "b41e5aace19ec8bce2ebcde9ef9640db138f7d919d844e77798213e1a6da7caf"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "649bb36cd65abaac1cc007fe9715d09061469f8360abf2779fd2c47d47ca9d52"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "b051c4c035dcaa3a927744e61b6aa602e6ec9b1f8cc102b765c7772d7d57584d"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "dc8f599faa2a2de3172118d9f84d13e53ed0b33eb720f628ce4ae7713eb168c2"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "96623e718c60dd6fd953aba4a2c2774f8bca4405cf2bba27cbd8cb50d88f1b53"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "c57f653fedab0bffc648b5a6ba6b38d72bff20f9177cd44edbf1cc81b40e8809"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "a2dc7b7c2ce26cf3c6de01bb6780a364d7da6d555b9ebd51cc37e54f174b91f2"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "b48ab8d618d8c3de532cc9a16c7b2cbae65db4a15ec49ccc09bb93cff0c075ac"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "7bd9e903b106c45acd6f766de243cf9925360d9db3db3ce50711782a8f4fe420"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "721acc35e9d4517fb5844acfc97cb0e2d593fc0bb185440888b85be471a8c46f"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "1851fdd0effa93ce51821a14620bfcc8dd99d4da1843907710046e09f027c493"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "82a018c47f596ae4827bd7d11f1a374fe2afc303732e037d4a7d2dbb52d8d44b"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "42b2e4432a5abb01be3647a3afb2ebefc780e49f529d1263d2b40de808d3ec25"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "bec82206431af69d08d228d9347b872f2ff300efea7d10f4ef5a001c3aad1b0e"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "d8c7fc4bda64c226c947e72c2854d77bb9acfbd58410ef7e31feec8b48b2bdf4"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "3aa919f39185154260165168c22c89959220b9fc614c575c08b9b3ec42e1c9fd"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "3a0cac78eb83a4c0ba7f469d4e417b3fa53cb7e9dc898d5147cb958056dafc6b"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "db4cd5029461ea16df6998a049796d07b135078b0beeeeb7b8099ed553f5ac49"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "d763c15670511ef2ba63184d5a4762e7c66659d28a9672ac5c79c3e2c8cc5269"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "c53d37283141c2d5a266fb314b98e44e1461909cf870fb3ff0358a523f638678"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "2b5fced5f8270b2f45a23bd65fb9cdf67e770279cee8bad72404434ae3bf96db"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "28bac2dbab12e8d4c03a190f457ee98ad04480bbdc6db7a1524a746dcf153431"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "0fb6056cae5121bd2259658f4780807a48bcaa8930090b21d231bb82441e35ae"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "8f66245ad692a9b60e40b197792e93e956f316ad6430d3598bbb2b84e526a96f"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "c4a8adb86be4051471184de7f59c4b439669ee1356b10de1a7527b75a32afec2"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "8bdb348824f39781c9a3a88e15bb131641c10aadb22589851a2b5fba4ea157fa"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "2643cf3c4f43b2c87d830b060e5ef8c7d104a3a6fce24a743f644c495873b931"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "f30102ebeaf25481e2f14bfddc4f242539d6a469c8bb6edd25cc93411f25304f"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "ecd8453160fdd54805d6d99696efeef49bc5d0f033cc933805b9880e83976450"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "2a74870a5f42ddff771958a02eaed3b7f94f540c5fc418cd68cfcf528c379130"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "98d25e70651cfe584ed44f8bb604df6f9ed2f4b8926bbfd71c0a2a46f3965524"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "ea65d177c9338703e004401d03bbec1a1997c0450fd7ff52ea36a02595fc0d08"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "5a622639a0d288ef42e9cee0bb8ae70ef3d6ffe8bdddc67d8e6b4626dd1ec93c"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "fa27c4822ba382b3e04db474a5db5a5a85beb5301de1386598c5c6ec79cc20d6"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "3204c116cef5e7f4016c502819afe3ed09629ea706e2a334bf5921770719a02a"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "3322c9aebaa949ccdfa8339427b4dc6ab4752b097a469f15f1e36468716ebb32"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "19e717adba1b2d01322cf64624453489a9d51b074abcdff6e8e54663ab5878f4"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "8ffeb2419d73b7a5ad25d9b99e261a0e01169cae06084865c3279c0b4a6265da"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "b55e701cc8c4555156eb3478e8beb7e6863eeaf546d27cd110f432493167dce0"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "45526021aa1be95ec923eddff8043afcf1011a6bdbb303868df1da6f7dffc064"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "77cdf85255b6bfc17216d3dd3cfcf2c2aa5824ba13ec70a871e74cdc4a8e5f03"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "e4cd7af15d5a55a07b63821474f947c7b856b6cc1a82ddfab17a87244b5e62e9"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "835a9bf97c2eb73492d6b2ef053e488d9f422811f7b6ee819fec7c3d52d596b2"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "dda24ebca7117ef571bc63241bca83c4725473cfd155e93c364b2567aab575e5"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "043162b54fb944649106b4901e3cdfa33ecfe4d0a7c3a8b8706e0073dd284828"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
