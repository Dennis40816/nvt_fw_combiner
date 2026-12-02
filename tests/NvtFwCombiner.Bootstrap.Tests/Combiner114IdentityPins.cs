// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the four AB Merge routes of 2026-12-02 (NT51919, NT51929, NT51932 and NT51950 single).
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "6647875b3c67b61a114198e2788269a1dac586de91b1b413d93cb885583bf3e8"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "f6dcdee6a1885707ef38ecc13031c00e31e004d3ca56a817c5fce34f477df8cb"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "1d47fc447dabc6f7133e6b427c7ff268028c41002f16f92d52671d50bca400ad"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "c6d8f33346618187f90e6bc1bb78c2ba6af9b2de73a11e09c5e9f8516494a640"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "93d8516c02f85faa6436a7bc730bb01a298b4c1639136966c139667f240e1da5"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "1ee9955a1a717fb1962ad2bd6214018ec3224590d49e97e3b0705ad87509c4a2"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "b9ddcaa9147e30726511ef64c2b297057ec8c7b50b1aafe4310ef450eb2ff700"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "f073653115a1c13741cd61abec43df7f5f87ff72eea14112426471ec6128ccfa"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "b72542498e182cc0e0047d2eaa0987cf0f34f8ea68be1e34f92b82e3e2b5fc01"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "fc89ea27ef2f4b260863799d4af4c89ae0d3e1dc8708efbaa391b6b289a7b0f9"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "fbdc18ffeba0efb65a34ea8ff71beb0a7cff2c573ecbae2ff95bf79b1db678f9"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "51a5083987247f7287f63a5b1325abcf9d6bc0661109f8f0f3179a4014d83147"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "b6532b695c277322331b4b4bd45a5bf3dd3fe044034ac7e55abbf68e413635e6"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "44a19e54162b3c6034112239ca5e67b6f1534c61aa5e319ff21974befe6828b3"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "1563df698eda786a7b3c4f96be18bc38ea6722cf0109fb5b64c8cc1362ed63aa"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "7c41e0fe032b2708509d4efb81905569ce7117e5864f380e006b10b478becf14"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "fad2ae869b390fb3e85729bac79f0d8d4cec1bb300bdca7485d6321482bc5d63"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "8998caa57b0c7ac93e99911b313651f5e62e725698235d3ceb0a2c466a0451b3"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "f740736273717f8b49bc2c94935d299b2569501737e23831e5c8d41c3fb7d5ec"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "4cce86ee429da7a411f9a76eab5565a83de4018fc9426ea6c3fe23ff93a3156f"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "665de17df7c96dd7b8ac4d0aecd668bfa8af32ab079be358060a97ef151eeedd"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "a0749256b8e1f67e99714eda8f52abbcf5702c35f63d0a951cb69e5f0c614958"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "f231ca6cf38fe46c37c1b34ab438572c660135afdf8ea21c6f753e12a48c6d32"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "69c2a2d739eface03b782ef3cd1dbc7b9663f20f3cb7a0cd3e65521d6fb08ac0"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "2bf23b8bbd5260cfa12603c7d00f9620c607a11e97ff3eb84a4be744a074d3b2"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "ec0f86b9939d5df400e7887dba3589a22c7dbd42e5ed5fd60a3a13e317beb732"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "a0943150864e60edde06b98d527caff007808d90512f1a65a74199caf6035f05"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "3d842d45e38029556af70bb72fa876e1198387bab60f9c53e6f2f63a40905895"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "f9195f3b2353f70e746ca3cffd72b3aeaa8dfe707c1fe93b279b1afc40af19cc"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "233a50b7821ea923f91b6ce354ddc408d5246200696af13605f282686ae79daa"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "5146eefc2cc2e4616f2083b0f6b3d21cdb30fe0d813232fbe1e427e9374db224"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "5f40a01888dcd03aed6e389503b6bd48369320bfd95e6621f5297818bda53109"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "f716283cd568ff495da5ec9be49b711e073bb81d60b9000dc989e60b758efac0"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "738aaba658e28fd4ad522fe3787b80560de726e7b3882fc67ae1ed84ebff0a71"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "b43505280494373dcf87415e2ea0cb50823c49bc97010e3a34ce7297fae51f89"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "50b0ac1a7bfa0d35f9c9231142275d47a4596c57a9710138b98c3351cf8df62c"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "9d5d4a02150c100ba0b2db1a7b008518d84d85845376560da823e4d3fc9d96de"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "9d2ee6dbba181591f77d5f6260c944079c75c09481da36938ebf07fb59983501"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "fc0c096ce39ad7e8110d46e269721614972b89e3e969fbbeab975cf8ca9d2550"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "b0365cf15bb3db198d8f3ac9b5288ac5e5129278b498b2185a6eb5d802aca9c3"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "99e44133f7fda942608b36139ab133cc957987611bc33adc68956755bba48a63"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "e121890aa7d14d0a2dddf1cd42a6058a6fc0a8812d45dca3b518007caa86bc8e"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "3fe644a4eb0e35e66b59d6175200cbec67f4a091761f6186c512006ab14e27b2"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "0dd9749c8be55ea5ae7a2a4f3e07bb13465671dec32047c62e05753b7d1a1579"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "85d843f2f67e69ca12d2ba7513bce6806ad4428060165666098530abbeb9a487"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "6fee85b9a0f4b52eee8ca1611c549eb2ae589b92149d39a30bddec51a526054b"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "a97f56cf59c303897e474f8c81896821bee2a18a9609962fbd41df890ac4710d"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "42e94cdafc5d106836e941e3e10e3c59ab609fbd11fccba28197f4f637636b83"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "3684b87622c4859513087a4889650e91246fcfbab0db689087ef0ace0cace7c6"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "060ba8d76744b2f94ccb2e68bf0151b2cd79f3207e48b243533799f4aff32738"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "3a2038d7268d5c0a1f7f7c8b7f03c2a547772747903bc3cd09a16176336105cc"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "1ec29aec12e2bef79c9d0eb7e420db13e3ecdfe8a7b3a14da287d31734684368"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "c9bb02151cbf7470e7ce4eee14c656be1e0d5ee0897cb7a5597f2cc0a7c9b68a"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "25e921f0b166f47f390c14735a96f6443ec75556dc91eb0f5d94d44abe346b0d"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "20594ab65263424aadfa0beb8d9db8cac7cb3a6aadd53e5028ebd3176e1124b1"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "158574edf993b1ed684fd44da65f9df229368910bf18ade3c5f1aec6d9939aea"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "121e5bab1092584ee050c7709efc5708c04607e86076ec0d395f32a161a7cf09"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "1d3863a0d27b407bf3aaf11a6005aefba99ccf9d44c5d7a8b0e28e6797947516"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "3d47dac7f15b79f79ef3dee2afd1ce40d6f0c1defc08b9267d00ddd876aa582d"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "54b7e360b33fd64796281c375cba5b52a10ad48f00a54df76d74f136f39457f6"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "6b4cf60524e141854a86c5f5e87e8e8e23d2286519d508462075307a9688b1e9"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
