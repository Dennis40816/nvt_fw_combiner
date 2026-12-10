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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "cb9dffe0690f5046dc4ab1da95548ed081f4cbe08b0325f91668520bd0f5cf80"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "3d29e405de521449411d47c31496a6a4aa55a71d023b27edc7356a0dc7c8981d"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "1f0cf3de26e9f0d8c7fe90ee91dcec0d37b80f87cd112b15a4cf84c4abb6718b"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "9ce72ae7a6454b15a8c80a792d5d3d19aab2ea5e684cab46ea3163653c57beb3"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "19aab7573dfc7b3bb42585dd8880df921dfba68e45d4887dd4a197159d752c4b"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "1335454806adabc8dd87a315bc1cb48a6aa6ea1a57a426a57c9afd2ca1930a23"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "dbb251d8efc3e7b9cfb8602935aa7bce190effd70f34d1894b67f52456193ebb"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "715ac741eae40c4201660592462e183918cf5fbfd63d953afcd4f8604dccf277"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "efde3aad29f3697d110a661c5df0e1223b0879d7dd51dd53f9dd8a2760673c35"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "4d4edd6595651558235db5c6455df34824377e63e98686932c8845b71c582c28"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "3da5a7296b0fbf7bc26e3608e05c03bed39f7aa776073d84bf5c3d3387d6eb62"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "511882534370d6150d2a80a11f3146b95680071e82a85d618e8a23205128ba56"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "590fbd4dcc794645c3971ecf60f678ed1f37db62894247f4ba86c21e1abeeffc"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "f00ec2fc83ca4de08652fa5ab5e7a42423a43bc6dc8b54b8140545d54bedfbb9"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "8aa41ba258d61ce0a8fe2928a35d5896bf79fbba83b95032eef9b7c2f034ee89"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "1f008addc01efef3db7c67b50952013bad0f4acadbebcfb85a937ba81ed5ba0c"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "324b97094592dd7796608f2d63da94e7f38eadb5a3f7f9f3d52752e268476e63"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "44058c2fb27ea9cde5f709806ad89fc23ea690d551728cc58ff11c3b3fb693c0"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "a2c00af3b5891f4ceff99bd6fe691357d18f1901fa5ed5728383b291d40b8733"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "409b84405423d5cde1d6a02d07499a971711e972da8e73b1bce8ff49d6280089"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "921a7427d1ba9b1d38da98f64640c56f56ef2bb9464a2c47ab4cbe1383cba463"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "78650808265610647a4a6653402da53456c41c28153f932a16163021a96709b6"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "ea891f4e3732b7276dc636ea92c1cef497d9ad355e8cea5684d580b06d977a00"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "a93d001eb2ed1874d24b9823e80ac1bb461376359b6ff22f857517cc4aad518e"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "3b3e579e347ba05d3984536e2c1b12f9a1548940cbebab43adb7e31163a18ce1"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "2a05ddd31f08a2b2046a0360d36f45023feeb980d4b06b6e8c18c68eaf898360"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "80aa63da11f37d6de65f9987b52a5287d2f6d0df4af9cf1ec2e37855d56acd36"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "265682e13e6694561ecfb3c9831643326cfc440fcad920b3cfdc95d79089fd18"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "880864a0c25cd04f1be888e14e463ed1cabb134adcaaf6377c33ac08530ef5a1"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "bfb327c784c24e063a021fb62c9e5d292f3e9891206d02b9674ebfa6f05e3aae"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "76045e61aaa74f045cba29001d6dadc30bb233b4cd7909621c709654a8ac62e8"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "5a1009d09704e4397281b73945e5586e98aebbc494fc362f0bca83a1d2ddc727"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "95a909aff13f4fe9a0e13057ffe4d5289376ab5e664f8febd7f6d5a01e04070a"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "8e2304d4824d4a74da3e726375df8127651ef0b3871f391f9b4a659fe701412a"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "202aad580ace3969d617d29020a347371d75fa14691bdf481c94ff4b25f07141"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "281682dbb3d6971dca99b32e03d3e691a18ac292e8ca0e3b66ee38e9c9c5e122"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "fb24e28313969ecbcca2daab8bb671ca9157b2dd73b73e06ce43e326b0d67edc"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "edd11b6b18837b46837f91f89b8402ea56bb2fbd58c70cee74d8a392876c4d27"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "3167ea8cbc80c92ebc14e9ff588f720a5b53a6286e3a034aef8041fd50bf9eaf"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "11cb46080de4d1d7f912e7625e6335f179d6f1e5ddc53477790791d8c80b059b"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "3f973757440b0cb621b32ae4ba9fbbd1df5842c405677d08868b38b6e18343ee"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "1494082fc0def5a13eec0941a80645fb79df759dff7d7ec5d4e5061305a431b2"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "3e04c0ecbc777fd736985071f1d90a35c7b0ebe07a03729180698e9ab41d999c"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "a8ba89ea3f91d631b82493dc873cd974ca819ac338906dd681865bd328741d04"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "4d41c1be2b3e290055d9882295919e1fc0e68613e89e2b5706fb4e23c8c9bd46"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "5dce2c272e6a5cf2c4405484d496756cb6405540085e9607799e7230f8e8dfde"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "1d3e6796f00d9b73640c4f785be81aa3afe50d4b688fd4c079de5aeabd5b445a"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "14a5bf5f810a71a9d9df667d0b90bc18ea97eb9556615fedb7d7764cff31f97e"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "9adfc6ca2f013ce262e05bdcf7884d53a16c6f4b668e888f34a757ffb8614660"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "7de74b0e9aaa9734c6633dc82d1372e659a7a0073ddda17c8173ab94c7916adb"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "3385f4e4a174d145d6612c1144a1b28e674fa84345c3089f46cef0d04c8f7b55"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "7f2a3518167282a1baa9956b23cfd8a02bdc81b2b1c25789cad02473f11a0f79"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "9dd3ba57fd7845785dec54b9d85c357c0edfac020d00d83533aa55b82835de70"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "fd57bf491d2a0cec01ddade4c6ee8d1fad77f67b48cbcf89fd1a384c1d69e55f"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "f60964d533e473943e6bd9bc74c568f4c38c754c0377ce7a668dac547faa4fb3"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "bb67fa0d6da3bda27728a4dedd96e175ea32d203301b671a770a59f3fc9cb6dc"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "ef1b5df0bd18f1285e9fd480626a942615a0fa382c351afc27b0af4b2a03080f"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "dc36e71826f31a14076fde2b8cc4d9db84feb4a06ad97dbb0278a92d5a7bfb65"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "2e9d7f1f5a76a99ac9e65149e4ed4bb15557aa4bcc2e9858e0766075fbf5c38f"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "e23eec94fd39669449777c98b3722fb87f4ef30349ac105da4b1af8585494efb"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "971fc2d8010c00da4d1c06c0bcd9c6267e2fa0878ea9c51ca49874b7d435aa7a"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "eddae334d61b830358c75e96fa5d33d2f8421162ed640eb2dc3ca10ebbae6994"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "7b8c2b6f8bb128501ba0737e4b28be45a49121f0bc89efdc03c178b57b9099ae"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "a252036b28cd0570b92645fb2b11e800f9114724eb3ab474b54aa5d44d24b3b9"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "f75d71ba1e709c61f6c07bc02ff8d822bab479d958f890a95513f9fb919f56c9"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "f2ff6b3c9bd8d004003046688197b51b7042b6579393569d66d113936d02e93b"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "3032da5e792bfe924d7056c4e0fe0d1f1eed2601d0e5338b076ccb27d363e359"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "53a4279ef131da5c6cd0c8d2a1857b51377269bfc018064642ddaf26c7e98fba"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "f0f4d65b38b7e304c229db461162797cba4d801810416e2499f8d0ee32bdc096"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "835f06e78a8b5145a27d66787c6b4d1ccaee757b4dfb2f00ce7878dccc7063b9"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "953b01ed3f49dfa01c15b68b66d5a244b0cb3e975c77fa7fa66fa14e3ed000b8"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "2ee7878a5e4487cbee649054bd9d8c5fb5f8ddbb2f8cf80d26defa2801747a14"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "475b32cf2625c6a80bb46c07de151d78e0fa345abbcbcc5d7f3e486ada418feb"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "593c9cb256070e548b2a2f6b3626c7da4625740688232d05d7a1cbe7f065939b"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "0745d3ee8daf81122a910ef51f790d15e88ee7ce64a949e55a5f7b7659199b03"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "a585aea70f6aa2981d9e6b08ab203fc3df1f66311dfa3dc7a12b16f585f99521"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "c7f939dea02b8e9c03cd171c57ea326d3bcc6f688a1b62e02f4e47977814f2f6"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "1867ec6184bbf1469003551e174ca08d07a896e196b528f61b22b3895d27e603"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "ae293310616329957179817f62ecec92321c6715ef8800270ecc6f9d058a5712"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "7270fee238d35eed6191e74b73d3f07b04d412732d18f13f2d8c39461000a06d"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "0b60615c683ddd004607ff5ccd7850598a93095eafa60bcde3cbe32801583bb4"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "0f9e958a5df353e0ec751746521cd0919ad70352e0c6ce8d7077655af557f142"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "eb3bb3e31dc6887068cccdeccbe1037cda2009f368166aa65f8a1ea37d5d4070"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "87f05513d070ef28537dc8d474fc1f2a06fd64335c7c46153c9281b65cb9de7d"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "7f21da59c2cd06784c8195329c143a3a01316debf97e44d0b1e524d372e27b10"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
