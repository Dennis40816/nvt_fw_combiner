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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "9c6026b22ef5f32bd272448470d7a11b43adf1b0dc041706a6de2a830322bc4c"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "5b2787f22e1cba9f71ce39fe2df0eb156ac20e25ee007c7d69679c5badaafcbe"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "ba902ea3d120efaff7acf158d8db4b16740c893605cf9b66be9e6379185fade1"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "29efa20f2e5453d55f975e0831f73e88ba5de91082ddba01c5169202082d7d84"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "8f04298ed127329249041aa50d96833a264418d2e991027771aeb323fc4305b2"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "beb23cbb84fa5d5ee56885eb58b12d2f1c8c22c08ce2125269418a757643ab88"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "45d62179ca539bd9c93c07eba110c37cfdc321aa5b854fa8209ee1049b829516"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "6c34d42cd9e64a179c8a45b3c5423fd4079a660df9be74b06734199f0027feec"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "476e2a11662558b5b2eb2e15361d08fb3529f4867c3218cd7934329e225fb092"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "949fb5ac0be95c5d6a010167a49b12c03a948751d1647ae67279f03592655aa0"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "70cad1081d257c014b87d76a83b8c708b7bfe3f68846a29938580b0c5cb20f5e"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "738dd0dd7afe38e5fe207a978fa608807bbbef4e4867cbc65e433497ca95bf21"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "475c231667973cce4e29057c3fa335afb8c442cfe4e00a392040de755a8638b5"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "7acc2361d90694a5cdc15e1a5742a97f5e2add01d7e0dfa56f4c4007bf712195"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "f16704ccc9f39b49e1bd88eafaa859182b3407f2f2f5d8707d575ff9fd44c182"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "ed54180c5e84f71339b0ac36f831442cc1bf1301bbf2e6a126597cf5f9f1dff8"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "d9c20841c2cb674e69390ad5889219d73b43cc1a6dce4e029974c77b3646d89c"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "06aa5cb5261f9deffd569c6e755658aa4778f7929e44d2b2472ae659f41a7a94"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "5a4fd82af4643492c09df0eae19ba5c5b17198504c5ccca1430f8af548a1d987"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "de2323527f4af09a6c315206b10313d5089b77e457122e70f947ae72a1aab76b"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "76ca119261462ac3ff1fd8616e018819e508b440a25c05b94043169c2feeefe7"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "410c03a544d59d8786fadc344e36394beb81598f36bd49f7968800c258e06b19"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "cf58a87aaae1bb03289a12118230a7bf443131e338439737e12a5dd156b0df43"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "97004969749d7929af1bb7976c4ab5d92429f74979b743f9f7b943aa2809bd60"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "1668b60dac3b97f33a93d85622972b14d22a47d1b3b91f30b83570f3f8bad879"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "c5f07182faf575b3a25ec6f9d5e2c415c2f36bebcf2727e54270425a1ec0a77c"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "bbac3e7593f1c584798e53404e704f6b833256d1ff5ccf7ecb9b98cd542c878f"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "bf732bee5d3a84e04171199709797a7ef9166fd55688be38021120770c7ecb3e"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "18197d6e2a3e925fec59fa31d4d98cdbd61d27ca9aa27c56f9cfa96f2bd4e4d6"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "cceedbc12713161624933223cbc49af1c96b496ce2cdbbf08ae0ef785fff4460"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "9ac5499b49a09f9e436db0361420ff364eaff1e0b349c133bbb5ae7cff6518ed"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "fc5416e638a4f6816564216b1de55f42e9518b38c8eb5a02cc2185f8439e0844"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "fd421a4baaa4307d0c0ea9673105c3a69617a3b1d140d759a7dbd64b4a109f3f"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "5d32ca706175b813c799089d6deaea26e93730390afd3d28b911a3b1ee9cced6"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "58c4db542edaba67c7cc304c19b2fef0c0a617d69acbbb1c74cb1bc677f52114"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "fe7e6209c657352c3f991ef1ce3b950b14d135c484e32effa0481476f60dfb1a"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "6f69df456f58934a2e901b6a39538935bf23b798c4661b78b82b3b730c2afd05"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "3d28642a2667f980cde7775a83f653b343ef18ad99025493d6f4099feba71295"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "18173ca04b4c82fa7f5efa4f23a7f852872b8979f2df5d4392f0c349887a8505"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "9268181d1608568863f65d264ef2cb5f79315c1a98480bb069af81cb4130b510"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "1b622ba483ecd70573422a8efd2fda0610f64844cb103e86f357c0bbe7a230b0"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "90a23090ece0a2f0349c2aecd34de9f5ec2d95e720fb04899bb19d19c0cdf5ac"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "64d87b188c4575b3f481bcc9bdd9d5a1f493e59c7ab94e885df5b4b6235e119a"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "b2e0881464f4d6ed01c5e3b525d530423975b3270480998f1f5cfd76527abcf5"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "25472c4a4899eaf91d88f5866bdebe2ee62f957d9961dc19f2dfffefe176ee46"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "45adf524f1dd942f266675abef000158047220e4655b3e83fc95b4a830721eff"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "363ca689bf5392aadd55e2489b6dd498dbc927d4daf6c7ef1aebf43e748cf308"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "29f1433f2020abe37505c5373a52cf3132c9be1e4028ff8326c2fcae0df61cba"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "cffd1a45d7cecc5e2e4d17ef4ec3d53d60225d826016bf3cd5d300ec49205f11"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "cb7521d1bd5aab13009d96ad1993ce1322e7ec0dd23726540bfeb78c59632296"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "601893b0e42494d48fdca4a16b638873af49e0a5b8efd0fabdc1d03413571883"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "2799e48e0ae97f5748fce3ec73564a075d9a6b927410b3a57f31f099db7b856d"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "a78de89d2e5ec57af1831cc42bff7057a64cebc0de27aca119f421b80b6b9834"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "749a84740706c9de50ee2e21b8402c52425016b49271adf9507e71f36a6d243a"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "37bb0750668be87cd43b3038bd07fc4890b869e1650ec53390f31db10e878a3c"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "6ec9055e3ad4e35053deb7313f67ac836d559583d1aac4d834585178976494ed"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "85c1703f62ea3ec9f7ecfd2fb9e0ecc18108ddcc80a53feabaa82854d078c53c"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "b9f37e9e3ced51a5462e0949701ba2b812513027a73f79da043909f31b65d66d"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "b2f0fa87107e9276a2196e76df0915e528df55d7c9b1be672e5ea3992d3dcca4"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "35d83539f38c7802157cfaccab7fa574294aec137378877097b271a8cd93ab2f"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "7cdb1f5e6ea82c49bc1a8222073fa568d0942620cc34ea6cba231d2b56610e71"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "f8aeb9d755cbe8347f75cc4f7e51430665a0296a61696a14c019ce0426ec20a3"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "210fc1ddd21f8d0838f1a1de8c85e90ea35d74cf970ba30c5890113dfa14bf52"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "f9f267bba3965caeffe9690c9483f789ce058572353c010ba7bd78ce7f55331a"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "9a65eff1360d9087c7be48ab25dfb1eff665055681ecd2184d9adb21471ef59e"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "7261111518f7a4a414fb78ae90f4f2e67e1b3e40c93a40c93f55c6006f2521f8"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "0171b2f25f4371d3b36394d8c6db25a98472f6591285ecc5501cc518c905a0e6"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "6378eb305b01af5eeb52ebbf46a233e1170b19c95aeb1fa0223758265629b4ea"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "157c1ad08d366d4c25ddb09d3eb233785429817dea1faa955c90df57b751fd61"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "46edae1ccbfffd79256a23712dadbf8ad7f97f7e3ea7a19a0f7da33eeae09fa8"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "3d51c0124e1a1affb9123892fc0ad70ef2c8bb7cf5f4d60730b98dd82290e2ff"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "9f15ffb6167dc8eb43f5cdc93ea6761790c66f0a4f5ba1a625825543362e530f"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "8e33e4500348d609e50b562e1d8f357b04bcd1e22e875a8a5e732eca1154c29b"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "8c3eb37e894122189ee4b49e4609f0cfa9509842270e3543aa6d3844dcc1a105"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "f37d60ddc9afe9b829d2a7670e67104f9668e55584e1a9d2237e66d71eda5081"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "6a4396a5066625fcc09e24a5f62f49720e7c3d1c3dba1d7b58e401432a756746"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "d6d939186bbc3773ea217056489b68b666c1dcd338493fd13446ce8109dbb46b"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "0b93086fa180e0db84637734a08b28b54a06db19fb88216cd4bc5da039fc72b3"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "89dbaa8c2473f54a77b05f9747edceff2a682c948fdf559fdaac2db773a11793"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "928a0b361eac451f8ce8a7893228363cd703b9b48fb1785e07b9e30b06a82a2d"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "8280a485754bd9bf2771599204f27eef68d175832606429e23326981af6a9aeb"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "c1f354195f4316fba61ff84db11319ae593110e49f6c2f792b97aff49d9212a5"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "97f78a8ebcf00fad4c64f9bf7377f999eae82249c86012c305ce87c28c30640a"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "22b121466c56012ce588f175443d2e35d7e8fd7a1c10bfea14af6768a2613b3e"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
