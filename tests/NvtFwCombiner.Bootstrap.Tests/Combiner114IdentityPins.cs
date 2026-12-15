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
            ("nt51926-ctrlram-replace-candidate", "950750970100f0bbfee29da2da94fe8a4f063362493eb8c7cf0cef9d6e90a111"),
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "8fbbe3cba596bf0ce256684d3ff1b3dce0e4e78cb993a1d91bc1b978ae9dae4d"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "6443b7a84bcdcd3dfa12f589f84431e053a40af5fa732f66a04a70754214b047"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "3227b2b959253f6af9e981a10d7f5e9a9734d4dc489b4d3627ebab696f1644b8"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "3fad928216b5977065087755eaca94989d7858560419177cd6db5a726d1c1415"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "599f07431e67d3c847b01b00d0e77a4b18e2101bd739212bc31818f2942eb9c5"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "7e01eb67d323eb94ce33b8ea651e005dac5c3c51de158496f19badb78b7b2827"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "0232dd4cf13e1cc7d0f5407607433196100fce1af7746e40e70db826b5531fd7"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "7b6eef7b826f08c6394efa07bda8488baf34aaf5ae624ddf5982b21f09e07539"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "dd05e1aad253edfb0337317b8236a0fdfff12a4f81904d80fe0a2e0a24358a55"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "e19a98e15abd46729d3fa3484756c246c9bf429a860e13e91518f090105ea6a0"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "dae00a71061d1d4e768bf30cb59341d2b6c4a8130d0cfde6ba6bc50ecbbcbf61"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "6993e7d377460c3770da9eae0a61961c64c2bc9f3cfb2a8388fcfbf0ee6bb9f7"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "af5fc382215e0379b6d5f46a74ced71725f5b763ae32bdfeeb59bb0845066f55"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "4c3ddd51d05978b7784b04f42be793e4643a45950cdbab444746eaec88209ca2"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "c545d3f46baf31c0e9b157b769dd89d8606810881d286434ae8ec303be6bd939"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "77e676d883ce41dbad96fc73b52f74313db67aaf22f4989336c85cd2df4d89a8"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "b9824e2174858533637d2e9a7158eb7fa1420af7f3e193b84f04eff41f20239e"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "5e956ce866168b3841d87d722b0231bd58006877d2be085a00e3fecabae5d973"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "6a701c818abbf5c57e961119fe97c8420648dbaf6c98e2bf446651e106b2e6ac"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "f35dbeb650939cae535837843ba4f286ff688bccd9e621e105a8a6c298073a53"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "7794bbca5546e61034b21ea67c2552ad2283aab5bd6e404ee45757a716e53361"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "71db4d51332368ee97a8691ea54f9cd884102cbc01bf0bacfb0fd657cfa80ca1"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "f5fcaca54d09371c553ff794e34c9aeee5f9af74f16aed5ec668a9f8871948d5"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "42dcfc9d08f6ab305f66c7d5cf43f4f58c928b1a3883b1a7c27c608a2fa3a360"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "f717aea388342d02338d1b1bbc2e334fae261ca700ec1090b50c6e0ab3b3f691"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "18c76e141509c04a4b3b5e83fb2d7840a958959ddd223ca0904ae9ef8ad1b08b"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "590b32797aad22b6a440d994bacb253e14db7ff415cc050a35b54c4d4174c441"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "842c57fc5000c07530fd361e8ece7bb36daf2f5015a158d043f265c6f5a0b50a"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "05435a3f1f22105029be3decd4617f3c9adb571dc1ffa96e7acc7edbdd502b1f"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "61dbaa4233980a702d1a0a2a2bd5fc911ee545e2b55b5e7dd6c328359624b265"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "860cac515128e794aff99616a93b6f9179dc185525842e0f7f2360ebde1713a8"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "88574d11ab50c628e5a2c4629721b553cda810c7cc3acb68ef70497446f61e39"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "a3b15fa199882c8008c5f9ac6657f8d28bb4bef32d7d0a1b77d5367880059ce9"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "51c92f7897903edf2ad6b6a82bb2d0421d3a337b02fa112ef7d465339bd8cd77"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "9308bef243e8d61afed9ad749f1fc9c00e728f78b1aad2770381e1a3f73758bc"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "06d225c69ba30dab3a3853ec2da644d9297b2ac7d8530117c7044637276439c6"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "8643eb5ad86dda350be55af9553793a7ae3aff97c2bf80441f2c59fbaa980cbe"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "22890ce89180b3c793c174900c9f84e9e6e2589e7c29849a6535ccb6f577bae0"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "53d48d8679664f3412fc0adc1fc9493c3723d36d61842fa2250813da44755465"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "8d191c02d659481823d9335ac4cad212247e5b5c945c0b78a2822f86615697ac"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "83cead400920e787ab71b94dcc63b5d8fcd8a276eb4739d64c6d8eb0fd32f950"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "25a433ac766c4e2379ae2c5bb0073a956b4bfbe0634283985a3d01e0f02372fb"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "281411468268798b91156773df88ec4367bcd574f90939384b2c7bcd0cea0e63"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "b2742dc9779489f75a2b4ee5635602bbedc5e0712a1f9e911df324df5cfc3543"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "c49e75ffc44427f75a056699cd28a5a3ea4f53fb15875020e081ab545413aff8"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "c035f77b9c06b7e1f89f3f73581cc5caaddd3d60faf9f9cf2ebd13afa6575677"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "2e747379979f8ea0d99c878405595a1b43ab1bc4b0c17975396919f4eb93527d"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "c14d4e7496cb318c344a4d81503f9a259caf5f96a529581654764aa1573128b0"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "78a54021296115a802e320844b22575ccc08fcc48054c43fc950f5bd24e9868f"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "6c853cbd0a99e96ad6afd4005be34845945d1dc847b627baf6aa1e9c4602df83"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "168890d13f19b5980f8d88454dae20b2a691cd4ec8dddc6e6e04b3bedea71cc0"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "94356e5b7be376618398aafd6e2ee7751d7ee83ef8126825889fba4c6ee5b0b1"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "e561cb25cf23f803b12bdd488585c0aebc2b529584671ff1d3cb21bd21dbc11d"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "58df9b7aa4ab499da9383cd9e7672792bc95d867b958e849c486a606db629cf8"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "d5d0fe9bd09e582589edc352b3be210c4caca5edadf6ff4295f06d4c1753b1d9"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "a276e1635f97dee359d63b4e894f62f7cda66c9f7bda02de459c2c6e8fd6fd72"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "1a36c106d46f22a775e9c08e991dd045ebf497a7b72cca233d3e6e06484fd09a"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "515287b0d27ae6a919ea94bfa8ce941e5869d8ee10f23f1622f5fbf53a1af198"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "a41e36dcf8c4dfde66bd8810ca3a36cc042fdb6085ec8ab81c627e65bcf8f921"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "c8f2630c39764eacfd7c959dba1b34ff203346ef1fc766837c55323262558027"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "203297cb99d17b2f52eed4303e2bbb28c35dd989e890134cb7bd8489efb38b8f"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "4df054bdbdb69923e0b45e465b92a8aba4511b7a77dbd3664968d3837b833590"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "aaf40907611af9506d6ed0a0ec75ca9b52fc85664b5c3be76065b69313e9ddcc"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "9e1ef975eb17ab737079e6e00dec17bfa8a4b4b95bf0a7a1018276b8da5fbc1e"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "c522dd218e834a9e5467e21bd77a5311cbaa8c5edcb265f2e76853f56c9eb1d1"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "b3ec2ea3dadf797b5c768685f41c7fdcb1ed4b8d62bd7e3ff23ca8a0fb8b95c7"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "88e0ef7eb151430989984e3a85a9b5f547b797df5319fbc53d135388539a173d"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "1cc089c6f9b2df03078c371453bfb9172574b0b2a3a96682f844beee32b47d95"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "b3dca0d124fa873c7c76aa55dd65c88d18f0d7cf5dc36e6972c9669ba57350de"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "d7d70c79254388ac0217534d088456ec0c351787ea9a8ab21ce6871b15307e4e"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "6d5df9640e421f8aac1ca2fa9c28379b122d55369a354ca4c099ed9ab16b1326"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "d2a5226d9fc896d9a48d7061f1a29db82aea7bef5d6484e5be9d5e781df4b6cd"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "666960f4b5aa42036b98576ac51df1343e4d37d748929e1fb011549808d4d53e"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "23801fd888894303115f4b85dbbbe523a15b766f6d4d37b8b4f5edee46e7fff4"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "57e09c42d1bf7c23de428ea6e225da9386f4e0947211a3518d3b8a1c0bfe8ca6"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "74cec78f59e99e97708a9237c235ca57133cee6ee547d34e16eb09aa99a86d5e"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "f5f834674f1d2cafdde2661261959097d64c787d1da274b8410480c706a98e7f"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "5ff9f5b9d83187ffac4d58f759373a4564f86e8b7d4753b0ae8f25cd7cf25590"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "e0dc1c8672ca099f7fee16c5968d405764ca0abe7edc50bde5b26d90ede71834"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "a23fe877bba386a6e54c19e1b3ccd4f602606c76b1cc3f8a3ed8b13619851619"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "bef76dd3c24b2d49d523bfc9f4532d780d9962e873a7b415bc261fe8129c4ba8"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "c0f63f4e3b8938181566beb851ef251083746f93cce2c5c96b361d3ef3788f0e"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "23757f36c512dd9b095d50108bcf2563566d641ec41da39160ed104f336b5c3c"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "72fc076490547056a7a947fe69db9536a3280c6ac2b0a0d61f2978bc433faea1"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
