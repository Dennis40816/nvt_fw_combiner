// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the three AB Merge routes of 2026-12-02 (NT51919, NT51929 and NT51932), and the
/// formal IC publication identity amendment of 2026-12-05, reconciled with the
/// ADR 0089 overlay declarations and the ADR 0090 optional NT51951 LDC input.
/// Capacity-free Standard publication removes four route rows; the task-base fixture stays frozen.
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "cd0ee4e65609156553cb769df9100d47c51fdc189dfa004078d309a12c5acc42"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "8cad140f03fe1129e902960de5618f2d79d3532ac109b168008ccf736c06ec41"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "2cd79c685459d499bb157fb9398bdd7f440b75e75d76f7db5ab0d915e7e81ead"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "989a0e47b4f5ba3ce7fa424953e7998469990622b9533f2acd41cfed5231e7fd"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "9d2c896293d4f03d4cfe2ba7339d48368ebebaa946a12c06160b92a2f0618da8"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "eb9ca573dd1076072dc61aa23440be11dbc922c7e944a489ae1c18975145c0d8"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "021550e5d8da9091f56487b76f52edad178721de287d1152e1464cde839d22c6"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "0ab0513376ac6bcc2fceb14c6d6f3044dd4458f7df208ea8f4b3702ba8e5bd24"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "95c578e9db81018f579b702765a3de21ca55ea3800f9ba03fe5328a5917956bf"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "aff7121cb33fa23af5dea88e6a059435963586ce13b4cf71b539bc59cefa0c27"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "28767e84d00e5adc70898996d5e88208df9def6b0f4a22e94df5b5e6942791d3"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "33c544db3be315f7b284ae6a3a3d9b5cc3ab9f9f4bef36ddce4dedab6056b75f"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "3bccee3b2be8fa46cc7ceff0abd4cc5906b2a080922cfad723710df90e7a40b2"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "8aaa31159c6463c2c536286b2ee9c334973e9b2c2d57b6252671c23e264f96f2"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "7ae5df048f3a2ef01db8ffd9a4c04784fef73bafaf8aecba411f6c2bd4d6c7e5"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "dec5b4dca257c3af29e173bfa68c415e1a116d76416df53f14b23d96c7dad142"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "522627f19ff6a187aad99240cd5fc25051a51fceb0ac3da9a38266cce1815b27"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "18607b6c5616f6df57ec76770df5c9a4bd9c6cc0839db7c4a3961075af438e05"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "d95672d8f8f3a4b56107ca66d4d0e9dd96422d9860e6abb2cd1614af8514304d"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "165083c1c274d4df6001ee31190acbbbf06b1c2c4628bea60589c21a775517ee"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "460dc944d05c68a99be511c0c65b0a0cea6f6b247d7a59a0929402d9afeb63db"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "eb2a0f8d102c3f91c9204b21f4863de1b935779b6cd6ecd0a0bc3a83f8fab23b"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "e8a8f7e18b0abc2ea2c8e4fc0ecba86ff7312b17d81e54c02ee4537e2ef54b8c"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "565199a1f92aaa4807742b76032937da4e51c189a1b623760974e3204ab8a016"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "7ea406ced11e2b2a58a5b8df57ff96cdd48e1712c6a186ed73aa4565619804e8"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "f9685d99a3abea97900b8e2831818cde1581f0c514a5289285fe1a8591be0311"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "29504cf22584eeeecf64b6348ce4e3b915a3c7d6c84adef3fdfc482cb6f794ef"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "c25a9438cc7936b881d78af421452cd5b7bfa3a9c076dab888990977541ddb79"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "a41bdd47ff423a8c9cfc8597179253a3c1e0951ed756c66d208978f32753d89f"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "6b6605b43135cc4be8e053ac19bc38df78198fddf336be316c6b60804606e239"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "2999899be72f475ce0430dce298aac68f22460ee7eaaf3123b34bf208d316025"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "db129d5cf80ddd51a47076e846aa1b93ef1f2d334f2edce9e24288154f0b4959"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "e6fd8891f903ab21746d127fd80b68050f0f6155f6e66a951223640016e55b7b"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "f13a1b27463f1f315cc58bb592a4b68505b4f9e1778815bb936069577092ba36"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "e197ed59a3c0c393bdb35e54f6f35ac87a8548c355d8f38daa71d8113c53b048"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "98e0b5190e687dd78f2ad4c25a939d390b4c7c6c2df9f689b380d1d431901d45"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "92675c1cbf022c10fd351c6e05ef0bd83a0ff59da4c9d98e7b6f3cd1a4f7c469"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "51a8c808bcea38782ecde01e3ae2b5040be3f856ffe39487636ce59a5418b7cd"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "9b91960f85669e546879c3e688f29c91e81f480e4aca72d93cac993f754baf7e"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "e1de032e5d5429506196d517c4eaed0fea0d3ad6b35af1ea83959105c0908187"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "7ea85f5b66deda07ab46710be5d6ae4b23dff93e51fbb0f1b773b186c79ca446"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "5c4183648fad98b6182d0a3e585f006c5db0eb4d49648648b155be03bcad1519"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "079b2accfbc2aeb584925182ca70c5c6b6783c937831f5c96d7810a1279ad041"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "e7fa45e0222e586f115b2c27350bb2c79ab9c267902ea519dceee932d37ba175"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "9144faf4834ea3782a530e23fb1dfb16ba69de98bc9ea39481020d7ceddc574d"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "e2c5245e318118988bc00966138a89fa7b25500d17245e9d71527be62e830442"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "9b77c3833b10a7c7c1c73134a1490106daf5d7b1b3aa88abd16836ecd4ffe7b5"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "5945cf2039a0320c16152d41898cbc03c7165aab0c54745b14684412af7d6ec5"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "2b26a1c5ee0dcf496aad7003883967694b5d05e339a590f57b4f81c6f981cb77"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "5eb79f5e985582e8a863f899d52b6ba5a1ca278066d1c14831ddc1e98992030f"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "d2ec75645b2de6ad87225bcbe66a674bb4d4b98ceec2b7e52340eb7b68babbe4"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "ccc6d25276cb4f9948fa69723f5743ab7f297ed39e2d0c5db8f78b3f700f6452"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "05fb413ebc6e825eb4efeea038827b73e5d44c8c17215d0ab85ee61872e0b23a"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "9cd49e59d08b2f0cc944ae66fed20aaae19b52d245c587ee732ffa3e0e5853d6"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "dbad4c76f9fb2790bfafbd02d47baa4695e7b416b0527bc590aff7808bb2bf02"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "5f74735d074c8c9a3c47a1606e673deb5d41338953c580515419c9099a4a4c6e"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "04c19737ec5351a8fc62b7f5e701e840bac288fd464bf68db872bb4ad791ff59"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "ff42853412a7a3cde717e46e09849537331a59b579ca8297fc65677028266528"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "776700c0723b9207584a03ca30261ce31db2288ec356fe2d382ee83f41bd1df4"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "c725ea7af28122b43fb6eef32cfe94c3ee7bf405ca82670a1a83a3d29bac3f82"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "b3a713cb63650930b811ea45eba5106cd9e3c5cb0a600a3e66fb99efc44a72d5"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "4d7c6d6362aef4f7d54b5c79af707a0d5fa0eb7558ab342a57575cbf93066056"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "0c2e8c04cac946c00508a8e336bb6063a6d273d8cb1ca04bd831ad40cb97bebe"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "5b8eafa1e13ab3addca1d88768b8cdbbca92ae03dcd9774c76f6d086517360c0"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "53743e760260cbe693ebb8d72f11bea156ab0a335ce48f7c4ee36adf51cc5b2e"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "503872dbbc6a6a1dd32e4711046a28dc9017599d496844ab69628dc80e3fada0"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "2748ad3f877f2d5a9fa16882f42edda3d8e4f8eefde00d49d7f33b36116b53f0"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "80d16830ac815f84905a1b4282f6b3af1ba1f0bf7fab4ea710e8b7d23249132a"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "17ed81872a0e6eb8f73255783a989e50f571dfe5b8ea1b70546cd183adf44703"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "89c51b2c3fd9a57f34e2713b5aeed0e7aee947712c7ed6e3fc51e713cbca86e0"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "e81c5be496e831d24270b2c1a55a9ab268bebd1db71c6faffa103b54f317e103"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "513ff388fb64d5141fa2637eee4e6767fb36a53aaf60939e156ba9a56595f707"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "8c08176a6bbdf274e40cbfac7e8601f3d3a45d2a746961651399796e7ba14425"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "e0259f6977763b01d66bca9cd288d14c709cf9873f227d4b9a777465c2928b9c"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "1bdda842ff857488db744bb9ad609d92d5dfd5089a2d541f2eaedb76b309f8f5"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "30e95ae01a5e2e6c34f4f5ffbd99a8bf9bcb88c6ea034f598bec054fe2f241e3"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "032eb249115a47679be0ee8b0f84e1ceffb7cb145ef82efdb813301373daddb0"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "c6fc7e0dd17c3ef6e82c542d4455d4e82ee54b69419dd61fed1495689187503d"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "2e471f5ce92ecefe96b146a53d4363ef0b01b45c3965176e3e15249fae980549"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "be9dddd34a719128bb05dd1f5125f863280ffd4ffb435c3129a4fb42e7b955f4"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "c5f28f29deb5c1baf3a8f3ce58a0c67ae71d84f1963fa1fcb9904931e07f26d8"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
