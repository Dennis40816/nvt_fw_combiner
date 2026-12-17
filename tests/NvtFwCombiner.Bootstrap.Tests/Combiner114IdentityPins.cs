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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "3c37c9dc89ebb1c03c84a9f9d6142fca6b4ae0308483ff8c643d7b51938cc168"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "82de1e9bf489de05c7b717ea30ac9d0c74c5227731456d4c8d8d076e7d5a4448"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "fdb6a5f767182d85ff3d1281a220982068996bd08b3bdf53e4345d17fceaa8af"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "547ea2f44e90db5d7f35547f3f73e479be74928e6ad50c2e6f3e985c6ada8922"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "c955cdcd8af617b5d7f9cfee88b6e78ecc8ab08f6cba1868c7f996eba89b3ead"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "1629a1f7c1b945739edca952a4696db523fc594192763c5d394ca7832b9f7cb8"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "45d62179ca539bd9c93c07eba110c37cfdc321aa5b854fa8209ee1049b829516"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "6c34d42cd9e64a179c8a45b3c5423fd4079a660df9be74b06734199f0027feec"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "476e2a11662558b5b2eb2e15361d08fb3529f4867c3218cd7934329e225fb092"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "9f93fd45cbad9ddf0316d3a0bfc32b4ac5744d455cb64928d820d8a465ee1ab3"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "8bf611b75798c73fdd526dbdc2e3c26b8436960b8804b26c43e296eb43ceed9f"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "738dd0dd7afe38e5fe207a978fa608807bbbef4e4867cbc65e433497ca95bf21"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "475c231667973cce4e29057c3fa335afb8c442cfe4e00a392040de755a8638b5"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "02f96ce1b049ca9d5fa8bee06c46f54f8f92effb18a5807e279dfaa171aab11f"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "67aa50c80481277c9a58b922b3936b9c6ac221b212a70975a7756483d17c120e"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "c404e7df161f3b19a4b5effce8851d75d1c0d1a2d0c9d38d9a670f020533ec9f"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "822dc9d8451c701897876ba5ccff9ec18f6f386b56a22e18bf66e63fe0eb9e18"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "06aa5cb5261f9deffd569c6e755658aa4778f7929e44d2b2472ae659f41a7a94"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "5a4fd82af4643492c09df0eae19ba5c5b17198504c5ccca1430f8af548a1d987"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "ea956e1cc2976fcdb0ed1a7fe59b6ba4331dcc2c218decc15146d17e07e0b421"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "c604208ed54a2e4765f07c001162112310ccefac3500edde4c49ae3fe8ac5bdf"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "79e3cebb9128887b76f4ff9bca3535aabdb918c15e80e26785e9f7aadf0fa8c0"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "98d143fb7f42f044bc3f8a2c61cf014bf6214edf56e805545fb428fb850fe15d"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "a5b5df318855f5074bdd288cb926893e10bdc905105191153490e1a87bc607df"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "dd06fbcf4bccc37387bd2fb5f791ceebd16d4eaa2eca8b2392d23941d153d841"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "9aeadda148be8c70b977efd9d28728328d1c5b22e94e7241d3b677e1b887109f"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "3b87b048b954e9240d1a7c35cbd20aec058c33db9b2b131da65ec94a37ef95e2"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "bf732bee5d3a84e04171199709797a7ef9166fd55688be38021120770c7ecb3e"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "18197d6e2a3e925fec59fa31d4d98cdbd61d27ca9aa27c56f9cfa96f2bd4e4d6"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "eb2fde6aa83f4a49855f4aae920b8bd45138f854e4e232332e3c59d5017983e8"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "c05edd2d945842680a4e166319e5602f07db304d97025fa625c939de4ddbcc26"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "dd7bcf9edd89f55d7642077222fe8f727819ee242fae8e4788ac5ce4a4d4ee93"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "92ba873fa822141ef613d549139dcc374e981e844396072b39a2a95e0f51014b"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "3eb66588d28fed3a24b2e7c7178be0ec68148b621c8f18616625c26ae6749c6f"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "6cb671ce16f4735776a0afedc945ccfa250b3ddcd02da83803bf0e24e0650299"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "fe7e6209c657352c3f991ef1ce3b950b14d135c484e32effa0481476f60dfb1a"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "6f69df456f58934a2e901b6a39538935bf23b798c4661b78b82b3b730c2afd05"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "ea4c1edbeeef8f3dc426f728ede7dd622ff5a94d3b711abb979d856cce6f0082"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "320ea6ca08830998d9f6f16e9648ba31cd14aacd5c09d2b749f6236429a1cede"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "a4254c28544b32a1310d8a9cb396ec0fb38c0ed1dc544c83a5e45ef644142464"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "6112766ab2e5cd8c981de084027bcb858e7502d2c7a098644b222d807a81a1d4"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "02fc6d3d331929977cdbd6fef867c62a4f8edd6da96226185a63deda9a29b013"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "337c6a4af5eded0c2e24648ba1ecfcb236165ec9ac059c79565f3b8e0c9d4786"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "b2e0881464f4d6ed01c5e3b525d530423975b3270480998f1f5cfd76527abcf5"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "25472c4a4899eaf91d88f5866bdebe2ee62f957d9961dc19f2dfffefe176ee46"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "45adf524f1dd942f266675abef000158047220e4655b3e83fc95b4a830721eff"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "f30768278fecc99688b1d3552ff91cd3b6b2684e2708a806a780709e43374db0"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "9afffa2089bc412a7e2231694758ef1c5dcd6eb3e63b9581049aa51a1c02f819"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "9694f96b4c930cb8a0858619f8454afc6095dda5de7f176935ff4e806de9dfe5"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "cb7521d1bd5aab13009d96ad1993ce1322e7ec0dd23726540bfeb78c59632296"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "601893b0e42494d48fdca4a16b638873af49e0a5b8efd0fabdc1d03413571883"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "2799e48e0ae97f5748fce3ec73564a075d9a6b927410b3a57f31f099db7b856d"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "37bf2edc77269b94abcaaabf2015bfb4bf89beb4fe02fa6a5d2fb86999953eb7"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "dd1434e3a58e1be6a0ea1144d718014be405cf1f7862323dbc7b0b23ecddffa7"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "37bb0750668be87cd43b3038bd07fc4890b869e1650ec53390f31db10e878a3c"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "6ec9055e3ad4e35053deb7313f67ac836d559583d1aac4d834585178976494ed"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "39faf5436912c4a6b0d62c08536ecea35dbeb4fbb2fe5337c66319008ed0edc9"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "82b651d67cfac8bb90b3ad2e98a60e3d16bf21042fd36199c47773e194c403ee"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "f949d5e7cf0684da833ea13321a6644a0a08a733aa8759c244f9f8991bcada0a"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "cfb0e709004c171ff6d518895410764bbe85632c8aca5545dc88fb62c59ca536"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "f31905481e6ad584f79be17b292eb750f116574466b74feba9bea99b6fb6d517"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "fc0ab07c3948fe613b9d3c134f3092a352456fb2b196e3e811e53cfe577698c0"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "945a8975da4b36a7b8ca44b831f6afa36e46145204e1e720922eaae469c1f2a9"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "35c1b1f662c2b76dce7d99991736da0a06a427fb64917b98eed59f5e7498e7eb"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "4482f5c28c17be8160bc858e5b7437846c2c3c0fd84dc4b9b17054a1d0554cfc"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "ce637d9d8324af5107eac79f2324af92210ee143cd3bbdd89a94ed845f873ce2"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "9c6fdaeff324ccd83bccf163fdaef71001632ca66d3138cf64c9faefa55b6041"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "45d977273d47a7034bbe823d9a528e42f060f2edbe25f72cce0ed878579b6c22"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "7cc98ecd4e32d16a26e479b0488d2311d0a015ee8515224215d07741d32b03cb"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "4375b2606a5e1b8e491fa755e37da8e59348621663be5721cdedc63af293d244"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "ed24c48d7639d4202259410dbfdc7b6471a55e84e8e8542d5c745ab4156708b2"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "3f17be597a538c8b2d69ebb1e35fbe4a71077c65beae62d6b7912f9879d2781a"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "9d207ab97fde7dcd56833e7851a4c76bad5450a36ee8bc4ea870dae57920e363"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "803dca6ad72c94ac5c5ed3470be6894dc1ba34c128addb13af429d9dce6f1983"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "41eb38edcdaf6cdcd1d8f0382dd2bb681a0332c57c3d7d46df2e5466e5b11870"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "2c3c0b73a29700f9cc3a239f37e6d01cfe39d859d2c2454e547f8b52a725452c"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "ab4d5568419ce5def3a09c64042b406f184f45ce74fe3555b252458dc1a8a2e8"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "2e683794c4dd9eed4abe1267d1d20bb875b28dd2ca90e53e73c5660e3d5b893a"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "817355aababb8066602898201f037434576393349f2e7a16a7955b2405af5158"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "473409aaacc4dc13fefcc5c958fba12d912b0be41ae3126236afc2c38bf3ab0a"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "93b46e1df116cab9304c598ff174887bbc892d44e4cd262198533c63e56c859d"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "19642434b5c451ab8b9d670a9e68b9dc061547f221b00d3ed34c412332b7295f"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "7c24d466135770bdd400e32c0532b28a69d315dc7c27a1898089a202a6804ead"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "73172065c5092176ec3bafe158d408632af9cd738fd8399719eeeec0153a47ce"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
