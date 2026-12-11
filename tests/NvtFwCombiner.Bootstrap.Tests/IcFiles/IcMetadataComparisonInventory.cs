// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

// Explicit comparison pairs, prepared from the declared product maps and IC
// layout inventory. This table is test evidence, never a production resolver.
internal static partial class IcMetadataComparisonInventory
{
    internal static (string File, string Layout, string Family, string Map, int Pins)[] Rows()
    {
        const string rows = """
            ic/nt51917.yaml|nt51927-ctrlram-fw132-twochip-tp-work-212k|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw132-twochip-tp-work-212k|17
            ic/nt51917.yaml|nt51927-ctrlram-fw132-twochip-full-flash-ctrlram-replace|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw132-twochip-full-flash|17
            ic/nt51917.yaml|nt51927-ctrlram-fw140-threechip-tp-work-212k|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw140-threechip-tp-work-212k|17
            ic/nt51917.yaml|nt51927-ctrlram-fw140-threechip-full-flash-ctrlram-replace|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw140-threechip-full-flash|17
            ic/nt51917.yaml|nt51927-ctrlram-fw141-single-tp-work-212k|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw141-single-tp-work-212k|17
            ic/nt51917.yaml|nt51927-ctrlram-fw141-single-full-flash-ctrlram-replace|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw141-single-full-flash|17
            ic/nt51917.yaml|nt51927-standard-merge-256k-nt51917-standard-merge-gen-flash-alias|nt51927-standard-merge/families/nt51927-nt51928.json|nt51927-standard-merge-256k|18
            ic/nt51917.yaml|nt51927-standard-merge-256k-nt51917-standard-merge-gen-flash-alias|nt51928-standard-merge/families/nt51927-nt51928-v1.5.json|nt51927-standard-merge-256k|18
            ic/nt51917.yaml|nt51927-ctrlram-fw132-twochip-full-flash-general-replace|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw132-twochip-full-flash|17
            ic/nt51917.yaml|nt51927-ctrlram-fw140-threechip-full-flash-general-replace|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw140-threechip-full-flash|17
            ic/nt51917.yaml|nt51927-ctrlram-fw141-single-full-flash-general-replace|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw141-single-full-flash|17
            ic/nt51923.yaml|nt51923-ctrlram-fw141-cascade3-tp-work-240k|nt51923-ctrlram-replace-candidate/families/nt51923-ctrlram-replace.json|nt51923-ctrlram-fw141-cascade3-tp-work-240k|19
            ic/nt51923.yaml|nt51923-ctrlram-fw141-cascade3-full-flash-ctrlram-replace|nt51923-ctrlram-replace-candidate/families/nt51923-ctrlram-replace.json|nt51923-ctrlram-fw141-cascade3-full-flash|19
            ic/nt51923.yaml|nt51923-ctrlram-fw141-single-tp-work-240k|nt51923-ctrlram-replace-candidate/families/nt51923-ctrlram-replace.json|nt51923-ctrlram-fw141-single-tp-work-240k|19
            ic/nt51923.yaml|nt51923-ctrlram-fw141-single-full-flash-ctrlram-replace|nt51923-ctrlram-replace-candidate/families/nt51923-ctrlram-replace.json|nt51923-ctrlram-fw141-single-full-flash|19
            ic/nt51923.yaml|nt51923-standard-merge-256k|nt51923-standard-merge/families/nt51923-nt51926.json|nt51923-standard-merge-256k|20
            ic/nt51923.yaml|nt51923-ctrlram-fw141-cascade3-full-flash-general-replace|nt51923-ctrlram-replace-candidate/families/nt51923-ctrlram-replace.json|nt51923-ctrlram-fw141-cascade3-full-flash|19
            ic/nt51923.yaml|nt51923-ctrlram-fw141-single-full-flash-general-replace|nt51923-ctrlram-replace-candidate/families/nt51923-ctrlram-replace.json|nt51923-ctrlram-fw141-single-full-flash|19
            ic/nt51925.yaml|nt51925-ctrlram-fw141-cascade-tp-work-192k|nt51925-ctrlram-replace-candidate/families/nt51925-ctrlram-replace.json|nt51925-ctrlram-fw141-cascade-tp-work-192k|0
            ic/nt51925.yaml|nt51925-ctrlram-fw141-cascade-full-flash-256k-ctrlram-replace|nt51925-ctrlram-replace-candidate/families/nt51925-ctrlram-replace.json|nt51925-ctrlram-fw141-cascade-full-flash-256k|0
            ic/nt51925.yaml|nt51925-ctrlram-fw141-single-tp-work-192k|nt51925-ctrlram-replace-candidate/families/nt51925-ctrlram-replace.json|nt51925-ctrlram-fw141-single-tp-work-192k|0
            ic/nt51925.yaml|nt51925-ctrlram-fw141-single-full-flash-256k-ctrlram-replace|nt51925-ctrlram-replace-candidate/families/nt51925-ctrlram-replace.json|nt51925-ctrlram-fw141-single-full-flash-256k|0
            ic/nt51925.yaml|nt51925-ctrlram-fw200-cascade-tp-work-192k|nt51925-ctrlram-replace-candidate/families/nt51925-ctrlram-replace.json|nt51925-ctrlram-fw200-cascade-tp-work-192k|0
            ic/nt51925.yaml|nt51925-ctrlram-fw200-cascade-full-flash-256k-ctrlram-replace|nt51925-ctrlram-replace-candidate/families/nt51925-ctrlram-replace.json|nt51925-ctrlram-fw200-cascade-full-flash-256k|0
            ic/nt51925.yaml|nt51925-ctrlram-fw200-single-tp-work-192k|nt51925-ctrlram-replace-candidate/families/nt51925-ctrlram-replace.json|nt51925-ctrlram-fw200-single-tp-work-192k|0
            ic/nt51925.yaml|nt51925-ctrlram-fw200-single-full-flash-256k-ctrlram-replace|nt51925-ctrlram-replace-candidate/families/nt51925-ctrlram-replace.json|nt51925-ctrlram-fw200-single-full-flash-256k|0
            ic/nt51925.yaml|nt51925-standard-merge-256k|nt51925-standard-merge-candidate/families/nt51925-standard-merge.json|nt51925-standard-merge-256k|3
            ic/nt51925.yaml|nt51925-standard-merge-fw2-256k|nt51925-standard-merge-candidate/families/nt51925-standard-merge.json|nt51925-standard-merge-fw2-256k|3
            ic/nt51925.yaml|nt51925-ctrlram-fw141-cascade-full-flash-256k-general-replace|nt51925-ctrlram-replace-candidate/families/nt51925-ctrlram-replace.json|nt51925-ctrlram-fw141-cascade-full-flash-256k|0
            ic/nt51925.yaml|nt51925-ctrlram-fw141-single-full-flash-256k-general-replace|nt51925-ctrlram-replace-candidate/families/nt51925-ctrlram-replace.json|nt51925-ctrlram-fw141-single-full-flash-256k|0
            ic/nt51925.yaml|nt51925-ctrlram-fw200-cascade-full-flash-256k-general-replace|nt51925-ctrlram-replace-candidate/families/nt51925-ctrlram-replace.json|nt51925-ctrlram-fw200-cascade-full-flash-256k|0
            ic/nt51925.yaml|nt51925-ctrlram-fw200-single-full-flash-256k-general-replace|nt51925-ctrlram-replace-candidate/families/nt51925-ctrlram-replace.json|nt51925-ctrlram-fw200-single-full-flash-256k|0
            ic/nt51926.yaml|nt51926-standard-merge-256k|nt51923-standard-merge/families/nt51923-nt51926.json|nt51926-standard-merge-256k|20
            ic/nt51926.yaml|nt51926-ctrlram-fw141-tp-work-240k-ic-count2-nt51926-ctrlram-replace-fw141-runtime-cascade|nt51926-ctrlram-replace-candidate/families/nt51926-ctrlram-replace.json|nt51926-ctrlram-fw141-tp-work-240k|21
            ic/nt51926.yaml|nt51926-ctrlram-fw141-full-flash-256k-ctrlram-replace-ic-count2-nt51926-ctrlram-replace-fw141-runtime-cascade|nt51926-ctrlram-replace-candidate/families/nt51926-ctrlram-replace.json|nt51926-ctrlram-fw141-full-flash-256k|21
            ic/nt51926.yaml|nt51926-ctrlram-fw141-tp-work-240k-ic-count1-nt51926-ctrlram-replace-fw141-runtime-single|nt51926-ctrlram-replace-candidate/families/nt51926-ctrlram-replace.json|nt51926-ctrlram-fw141-tp-work-240k|21
            ic/nt51926.yaml|nt51926-ctrlram-fw141-full-flash-256k-ctrlram-replace-ic-count1-nt51926-ctrlram-replace-fw141-runtime-single|nt51926-ctrlram-replace-candidate/families/nt51926-ctrlram-replace.json|nt51926-ctrlram-fw141-full-flash-256k|21
            ic/nt51926.yaml|nt51926-ctrlram-fw200-tp-work-240k-ic-count2|nt51926-ctrlram-replace-candidate/families/nt51926-ctrlram-replace.json|nt51926-ctrlram-fw200-tp-work-240k|21
            ic/nt51926.yaml|nt51926-ctrlram-fw200-full-flash-256k-ctrlram-replace-ic-count2|nt51926-ctrlram-replace-candidate/families/nt51926-ctrlram-replace.json|nt51926-ctrlram-fw200-full-flash-256k|21
            ic/nt51926.yaml|nt51926-ctrlram-fw200-tp-work-240k-ic-count1|nt51926-ctrlram-replace-candidate/families/nt51926-ctrlram-replace.json|nt51926-ctrlram-fw200-tp-work-240k|21
            ic/nt51926.yaml|nt51926-ctrlram-fw200-full-flash-256k-ctrlram-replace-ic-count1|nt51926-ctrlram-replace-candidate/families/nt51926-ctrlram-replace.json|nt51926-ctrlram-fw200-full-flash-256k|21
            ic/nt51926.yaml|nt51926-general-replace-full-flash-256k|nt51926-ctrlram-replace-candidate/families/nt51926-ctrlram-replace.json|nt51926-general-replace-full-flash-256k|5
            ic/nt51926.yaml|nt51926-ctrlram-fw141-full-flash-256k-general-replace-ic-count2-nt51926-ctrlram-replace-fw141-runtime-cascade|nt51926-ctrlram-replace-candidate/families/nt51926-ctrlram-replace.json|nt51926-ctrlram-fw141-full-flash-256k|21
            ic/nt51926.yaml|nt51926-ctrlram-fw141-full-flash-256k-general-replace-ic-count1-nt51926-ctrlram-replace-fw141-runtime-single|nt51926-ctrlram-replace-candidate/families/nt51926-ctrlram-replace.json|nt51926-ctrlram-fw141-full-flash-256k|21
            ic/nt51926.yaml|nt51926-ctrlram-fw200-full-flash-256k-general-replace-ic-count2|nt51926-ctrlram-replace-candidate/families/nt51926-ctrlram-replace.json|nt51926-ctrlram-fw200-full-flash-256k|21
            ic/nt51926.yaml|nt51926-ctrlram-fw200-full-flash-256k-general-replace-ic-count1|nt51926-ctrlram-replace-candidate/families/nt51926-ctrlram-replace.json|nt51926-ctrlram-fw200-full-flash-256k|21
            ic/nt51927.yaml|nt51927-ctrlram-fw132-twochip-tp-work-212k|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw132-twochip-tp-work-212k|17
            ic/nt51927.yaml|nt51927-ctrlram-fw132-twochip-full-flash-ctrlram-replace|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw132-twochip-full-flash|17
            ic/nt51927.yaml|nt51927-ctrlram-fw140-threechip-tp-work-212k|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw140-threechip-tp-work-212k|17
            ic/nt51927.yaml|nt51927-ctrlram-fw140-threechip-full-flash-ctrlram-replace|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw140-threechip-full-flash|17
            ic/nt51927.yaml|nt51927-ctrlram-fw141-single-tp-work-212k|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw141-single-tp-work-212k|17
            ic/nt51927.yaml|nt51927-ctrlram-fw141-single-full-flash-ctrlram-replace|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw141-single-full-flash|17
            ic/nt51927.yaml|nt51927-standard-merge-256k-nt51927-standard-merge-gen-flash|nt51927-standard-merge/families/nt51927-nt51928.json|nt51927-standard-merge-256k|18
            ic/nt51927.yaml|nt51927-standard-merge-256k-nt51927-standard-merge-gen-flash|nt51928-standard-merge/families/nt51927-nt51928-v1.5.json|nt51927-standard-merge-256k|18
            ic/nt51927.yaml|nt51927-ctrlram-fw132-twochip-full-flash-general-replace|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw132-twochip-full-flash|17
            ic/nt51927.yaml|nt51927-ctrlram-fw140-threechip-full-flash-general-replace|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw140-threechip-full-flash|17
            ic/nt51927.yaml|nt51927-ctrlram-fw141-single-full-flash-general-replace|nt51927-ctrlram-replace-candidate/families/nt51927-ctrlram-replace.json|nt51927-ctrlram-fw141-single-full-flash|17
            ic/nt51928.yaml|nt51928-ctrlram-fw132-twochip-tp-work-212k|nt51928-ctrlram-replace-candidate/families/nt51928-ctrlram-replace.json|nt51928-ctrlram-fw132-twochip-tp-work-212k|22
            ic/nt51928.yaml|nt51928-ctrlram-fw132-twochip-full-flash-ctrlram-replace|nt51928-ctrlram-replace-candidate/families/nt51928-ctrlram-replace.json|nt51928-ctrlram-fw132-twochip-full-flash|22
            ic/nt51928.yaml|nt51928-ctrlram-fw140-threechip-tp-work-212k|nt51928-ctrlram-replace-candidate/families/nt51928-ctrlram-replace.json|nt51928-ctrlram-fw140-threechip-tp-work-212k|22
            ic/nt51928.yaml|nt51928-ctrlram-fw140-threechip-full-flash-ctrlram-replace|nt51928-ctrlram-replace-candidate/families/nt51928-ctrlram-replace.json|nt51928-ctrlram-fw140-threechip-full-flash|22
            ic/nt51928.yaml|nt51928-ctrlram-fw141-single-tp-work-212k|nt51928-ctrlram-replace-candidate/families/nt51928-ctrlram-replace.json|nt51928-ctrlram-fw141-single-tp-work-212k|22
            ic/nt51928.yaml|nt51928-ctrlram-fw141-single-full-flash-ctrlram-replace|nt51928-ctrlram-replace-candidate/families/nt51928-ctrlram-replace.json|nt51928-ctrlram-fw141-single-full-flash|22
            ic/nt51928.yaml|nt51928-standard-merge-256k|nt51928-standard-merge/families/nt51927-nt51928-v1.5.json|nt51928-standard-merge-256k|18
            ic/nt51928.yaml|nt51928-standard-merge-512k|nt51927-standard-merge/families/nt51927-nt51928.json|nt51928-standard-merge-512k|18
            ic/nt51928.yaml|nt51928-standard-merge-512k|nt51928-standard-merge/families/nt51927-nt51928-v1.5.json|nt51928-standard-merge-512k|18
            ic/nt51928.yaml|nt51928-ctrlram-fw132-twochip-full-flash-general-replace|nt51928-ctrlram-replace-candidate/families/nt51928-ctrlram-replace.json|nt51928-ctrlram-fw132-twochip-full-flash|22
            ic/nt51928.yaml|nt51928-ctrlram-fw140-threechip-full-flash-general-replace|nt51928-ctrlram-replace-candidate/families/nt51928-ctrlram-replace.json|nt51928-ctrlram-fw140-threechip-full-flash|22
            ic/nt51928.yaml|nt51928-ctrlram-fw141-single-full-flash-general-replace|nt51928-ctrlram-replace-candidate/families/nt51928-ctrlram-replace.json|nt51928-ctrlram-fw141-single-full-flash|22
            ic/nt51929.yaml|nt51919-ab-merge-512k-ab-merge-ic-count1|nt51919-nt51929-nt51932-ab-merge/families/nt51919-nt51929-nt51932-ab-merge.json|nt51919-ab-merge-512k|7
            ic/nt51929.yaml|nt51929-ab-merge-512k-ab-merge-ic-count1|nt51919-nt51929-nt51932-ab-merge/families/nt51919-nt51929-nt51932-ab-merge.json|nt51929-ab-merge-512k|7
            ic/nt51929.yaml|nt51932-ab-merge-512k-ab-merge-ic-count1|nt51919-nt51929-nt51932-ab-merge/families/nt51919-nt51929-nt51932-ab-merge.json|nt51932-ab-merge-512k|7
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51919-ic-count2|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw200-single-full-flash-ctrlram-replace-for-nt51919|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw200-single-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51929-ic-count2|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw200-single-full-flash-ctrlram-replace-for-nt51929|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw200-single-full-flash|8
            ic/nt51929.yaml|nt51919-standard-merge-256k|nt51929-standard-merge/families/nt51929-nt51932.json|nt51919-standard-merge-256k|3
            ic/nt51929.yaml|nt51929-standard-merge-256k|nt51929-standard-merge/families/nt51929-nt51932.json|nt51929-standard-merge-256k|3
            ic/nt51929.yaml|nt51932-standard-merge-256k|nt51929-standard-merge/families/nt51929-nt51932.json|nt51932-standard-merge-256k|3
            ic/nt51929.yaml|nt51932-ctrlram-fw1x-single-full-flash-ctrlram-replace|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw1x-single-full-flash|9
            ic/nt51929.yaml|nt51932-ctrlram-fw200-cascade-full-flash-ctrlram-replace-ic-count2|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw200-cascade-full-flash|9
            ic/nt51929.yaml|nt51929-ab-merge-512k-ab-replace-ic-count1|nt51919-nt51929-nt51932-ab-merge/families/nt51919-nt51929-nt51932-ab-merge.json|nt51929-ab-merge-512k|16
            ic/nt51929.yaml|nt51919-ab-merge-512k-ab-replace-ic-count1|nt51919-nt51929-nt51932-ab-merge/families/nt51919-nt51929-nt51932-ab-merge.json|nt51919-ab-merge-512k|16
            ic/nt51929.yaml|nt51919-ab-merge-512k-ab-replace-ic-count2|nt51919-nt51929-nt51932-ab-merge/families/nt51919-nt51929-nt51932-ab-merge.json|nt51919-ab-merge-512k|16
            ic/nt51929.yaml|nt51929-ab-merge-512k-ab-replace-ic-count2|nt51919-nt51929-nt51932-ab-merge/families/nt51919-nt51929-nt51932-ab-merge.json|nt51929-ab-merge-512k|16
            ic/nt51929.yaml|nt51932-ab-merge-512k-ab-replace-ic-count1|nt51919-nt51929-nt51932-ab-merge/families/nt51919-nt51929-nt51932-ab-merge.json|nt51932-ab-merge-512k|16
            ic/nt51929.yaml|nt51932-ab-merge-512k-ab-replace-ic-count2|nt51919-nt51929-nt51932-ab-merge/families/nt51919-nt51929-nt51932-ab-merge.json|nt51932-ab-merge-512k|16
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51919-ic-count3|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51919-ic-count4|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51919-ic-count5|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51919-ic-count6|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51919-ic-count7|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51919-ic-count8|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51929-ic-count3|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51929-ic-count4|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51929-ic-count5|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51929-ic-count6|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51929-ic-count7|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-ctrlram-replace-for-nt51929-ic-count8|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51932-ctrlram-fw200-cascade-full-flash-ctrlram-replace-ic-count3|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw200-cascade-full-flash|9
            ic/nt51929.yaml|nt51932-ctrlram-fw200-cascade-full-flash-ctrlram-replace-ic-count4|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw200-cascade-full-flash|9
            ic/nt51929.yaml|nt51932-ctrlram-fw200-cascade-full-flash-ctrlram-replace-ic-count5|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw200-cascade-full-flash|9
            ic/nt51929.yaml|nt51932-ctrlram-fw200-cascade-full-flash-ctrlram-replace-ic-count6|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw200-cascade-full-flash|9
            ic/nt51929.yaml|nt51932-ctrlram-fw200-cascade-full-flash-ctrlram-replace-ic-count7|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw200-cascade-full-flash|9
            ic/nt51929.yaml|nt51932-ctrlram-fw200-cascade-full-flash-ctrlram-replace-ic-count8|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw200-cascade-full-flash|9
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-general-replace-for-nt51919-ic-count2|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw200-single-full-flash-general-replace-for-nt51919|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw200-single-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-general-replace-for-nt51929-ic-count2|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw200-single-full-flash-general-replace-for-nt51929|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw200-single-full-flash|8
            ic/nt51929.yaml|nt51932-ctrlram-fw1x-single-full-flash-general-replace|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw1x-single-full-flash|9
            ic/nt51929.yaml|nt51932-ctrlram-fw200-cascade-full-flash-general-replace-ic-count2|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw200-cascade-full-flash|9
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-general-replace-for-nt51919-ic-count3|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-general-replace-for-nt51919-ic-count4|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-general-replace-for-nt51919-ic-count5|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-general-replace-for-nt51919-ic-count6|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-general-replace-for-nt51919-ic-count7|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-general-replace-for-nt51919-ic-count8|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-general-replace-for-nt51929-ic-count3|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-general-replace-for-nt51929-ic-count4|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-general-replace-for-nt51929-ic-count5|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-general-replace-for-nt51929-ic-count6|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-general-replace-for-nt51929-ic-count7|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51929-ctrlram-fw1x-cascade-full-flash-general-replace-for-nt51929-ic-count8|nt51929-ctrlram-replace-candidate/families/nt51929-ctrlram-replace.json|nt51929-ctrlram-fw1x-cascade-full-flash|8
            ic/nt51929.yaml|nt51932-ctrlram-fw200-cascade-full-flash-general-replace-ic-count3|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw200-cascade-full-flash|9
            ic/nt51929.yaml|nt51932-ctrlram-fw200-cascade-full-flash-general-replace-ic-count4|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw200-cascade-full-flash|9
            ic/nt51929.yaml|nt51932-ctrlram-fw200-cascade-full-flash-general-replace-ic-count5|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw200-cascade-full-flash|9
            ic/nt51929.yaml|nt51932-ctrlram-fw200-cascade-full-flash-general-replace-ic-count6|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw200-cascade-full-flash|9
            ic/nt51929.yaml|nt51932-ctrlram-fw200-cascade-full-flash-general-replace-ic-count7|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw200-cascade-full-flash|9
            ic/nt51929.yaml|nt51932-ctrlram-fw200-cascade-full-flash-general-replace-ic-count8|nt51932-ctrlram-replace-candidate/families/nt51932-ctrlram-replace.json|nt51932-ctrlram-fw200-cascade-full-flash|9
            ic/nt51950.yaml|nt51950-ab-merge-1024k-ab-merge-banks|nt51950-ab-merge/families/nt51950-ab-merge.json|nt51950-ab-merge-1024k|10
            ic/nt51950.yaml|nt51950-ab-desay-single-1024k|nt51950-ab-merge/families/nt51950-ab-merge.json|nt51950-ab-desay-single-1024k|10
            ic/nt51950.yaml|nt51950-ab-desay-cascade-1024k|nt51950-ab-merge/families/nt51950-ab-merge.json|nt51950-ab-desay-cascade-1024k|10
            ic/nt51950.yaml|nt51950-ab-merge-512k-ab-merge-banks|nt51950-ab-merge/families/nt51950-ab-merge.json|nt51950-ab-merge-512k|10
            ic/nt51950.yaml|nt51950-ctrlram-fw1x-cascade-tp-work|nt51950-ctrlram-replace-candidate/families/nt51950-ctrlram-replace.json|nt51950-ctrlram-fw1x-cascade-tp-work|11
            ic/nt51950.yaml|nt51950-ctrlram-fw1x-cascade-full-flash-ctrlram-replace|nt51950-ctrlram-replace-candidate/families/nt51950-ctrlram-replace.json|nt51950-ctrlram-fw1x-cascade-full-flash|11
            ic/nt51950.yaml|nt51950-ctrlram-fw200-single-tp-work|nt51950-ctrlram-replace-candidate/families/nt51950-ctrlram-replace.json|nt51950-ctrlram-fw200-single-tp-work|11
            ic/nt51950.yaml|nt51950-ctrlram-fw200-single-full-flash-ctrlram-replace|nt51950-ctrlram-replace-candidate/families/nt51950-ctrlram-replace.json|nt51950-ctrlram-fw200-single-full-flash|11
            ic/nt51950.yaml|nt51950-standard-merge-256k|nt51950-nt51951-standard-merge/families/nt51950-nt51951-dp-perspective.json|nt51950-standard-merge-256k|12
            ic/nt51950.yaml|nt51950-standard-merge-512k|nt51950-nt51951-standard-merge/families/nt51950-nt51951-dp-perspective.json|nt51950-standard-merge-512k|12
            ic/nt51950.yaml|nt51950-standard-merge-1024k|nt51950-nt51951-standard-merge/families/nt51950-nt51951-dp-perspective.json|nt51950-standard-merge-1024k|12
            ic/nt51950.yaml|nt51950-ab-merge-512k-ab-replace-banks-b-and-both|nt51950-ab-merge/families/nt51950-ab-merge.json|nt51950-ab-merge-512k|13
            ic/nt51950.yaml|nt51950-ab-merge-1024k-ab-replace-banks-b-and-both|nt51950-ab-merge/families/nt51950-ab-merge.json|nt51950-ab-merge-1024k|14
            ic/nt51950.yaml|nt51950-ab-merge-512k-ab-replace-banks-a|nt51950-ab-merge/families/nt51950-ab-merge.json|nt51950-ab-merge-512k|13
            ic/nt51950.yaml|nt51950-ab-merge-1024k-ab-replace-banks-a|nt51950-ab-merge/families/nt51950-ab-merge.json|nt51950-ab-merge-1024k|14
            ic/nt51950.yaml|nt51950-ctrlram-fw1x-cascade-full-flash-general-replace|nt51950-ctrlram-replace-candidate/families/nt51950-ctrlram-replace.json|nt51950-ctrlram-fw1x-cascade-full-flash|11
            ic/nt51950.yaml|nt51950-ctrlram-fw200-single-full-flash-general-replace|nt51950-ctrlram-replace-candidate/families/nt51950-ctrlram-replace.json|nt51950-ctrlram-fw200-single-full-flash|11
            ic/nt51951.yaml|nt51951-ab-desay-1024k|nt51950-ab-merge/families/nt51950-ab-merge.json|nt51951-ab-desay-1024k|10
            ic/nt51951.yaml|nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|nt51950-ab-merge/families/nt51950-ab-merge.json|nt51951-ab-merge-1024k|10
            ic/nt51951.yaml|nt51951-standard-merge-256k|nt51950-nt51951-standard-merge/families/nt51950-nt51951-dp-perspective.json|nt51951-standard-merge-256k|12
            ic/nt51951.yaml|nt51951-standard-merge-512k|nt51950-nt51951-standard-merge/families/nt51950-nt51951-dp-perspective.json|nt51951-standard-merge-512k|12
            ic/nt51951.yaml|nt51951-standard-merge-1024k|nt51950-nt51951-standard-merge/families/nt51950-nt51951-dp-perspective.json|nt51951-standard-merge-1024k|12
            ic/nt51951.yaml|nt51951-ctrlram-fw1x-cascade-tp-work|nt51951-ctrlram-replace-candidate/families/nt51951-ctrlram-replace.json|nt51951-ctrlram-fw1x-cascade-tp-work|15
            ic/nt51951.yaml|nt51951-ctrlram-fw1x-cascade-full-flash-ctrlram-replace|nt51951-ctrlram-replace-candidate/families/nt51951-ctrlram-replace.json|nt51951-ctrlram-fw1x-cascade-full-flash|15
            ic/nt51951.yaml|nt51951-ctrlram-fw200-single-tp-work|nt51951-ctrlram-replace-candidate/families/nt51951-ctrlram-replace.json|nt51951-ctrlram-fw200-single-tp-work|15
            ic/nt51951.yaml|nt51951-ctrlram-fw200-single-full-flash-ctrlram-replace|nt51951-ctrlram-replace-candidate/families/nt51951-ctrlram-replace.json|nt51951-ctrlram-fw200-single-full-flash|15
            ic/nt51951.yaml|nt51951-ab-merge-1024k-ab-replace-ic-count1-banks-b-and-both|nt51950-ab-merge/families/nt51950-ab-merge.json|nt51951-ab-merge-1024k|14
            ic/nt51951.yaml|nt51951-ab-merge-1024k-ab-replace-ic-count2-banks-b-and-both|nt51950-ab-merge/families/nt51950-ab-merge.json|nt51951-ab-merge-1024k|14
            ic/nt51951.yaml|nt51951-ab-merge-1024k-ab-replace-ic-count1-banks-a|nt51950-ab-merge/families/nt51950-ab-merge.json|nt51951-ab-merge-1024k|14
            ic/nt51951.yaml|nt51951-ab-merge-1024k-ab-replace-ic-count2-banks-a|nt51950-ab-merge/families/nt51950-ab-merge.json|nt51951-ab-merge-1024k|14
            ic/nt51951.yaml|nt51951-ctrlram-fw1x-cascade-full-flash-general-replace|nt51951-ctrlram-replace-candidate/families/nt51951-ctrlram-replace.json|nt51951-ctrlram-fw1x-cascade-full-flash|15
            ic/nt51951.yaml|nt51951-ctrlram-fw200-single-full-flash-general-replace|nt51951-ctrlram-replace-candidate/families/nt51951-ctrlram-replace.json|nt51951-ctrlram-fw200-single-full-flash|15
            """;
        return [.. rows.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(static line =>
        {
            string[] parts = line.Trim().Split('|');
            return (parts[0], parts[1], parts[2], parts[3], int.Parse(parts[4], CultureInfo.InvariantCulture));
        })];
    }

    // Only these layouts add the profile-native LDC version structure to the frozen legacy declarations.
    private static readonly string[] LdcVersionLayouts =
        ["nt51951-ab-merge-1024k-ab-merge-ic-count1-banks", "nt51951-standard-merge-512k", "nt51951-standard-merge-1024k"];

    internal static bool HasLdcVersionDifference(string mapId)
    {
        return Rows().Any(row => row.Map == mapId && LdcVersionLayouts.Contains(row.Layout));
    }

    internal static string[] Expected(int key, string layoutId)
    {
        return LdcVersionLayouts.Contains(layoutId) ? [.. Expected(key), "Structures[ldc-version]: <absent> != <present>"] : Expected(key);
    }

    internal static string[] Expected(int key)
    {
        return key switch
        {
            0 => Expected0(),
            1 => Expected1(),
            2 => Expected2(),
            3 => Expected3(),
            4 => Expected4(),
            5 => Expected5(),
            6 => Expected6(),
            7 => Expected7(),
            8 => Expected8(),
            9 => Expected9(),
            10 => Expected10(),
            11 => Expected11(),
            12 => Expected12(),
            13 => Expected13(),
            14 => Expected14(),
            15 => Expected15(),
            16 => Expected16(),
            17 => ExpectedFixedEndFlag("nt51927-fwconfig-backup-envelope", 0x35000),
            18 => ExpectedFixedEndFlag("firmware-config-general-parameters", 0x35000),
            19 => ExpectedFixedEndFlag("nt51923-fwconfig-backup-envelope", 0x3C000),
            20 => ExpectedFixedEndFlag("firmware-config-general-parameters", 0x3C000),
            21 => ExpectedFixedEndFlag("nt51926-fwconfig-backup-envelope", 0x3C000),
            22 => ExpectedFixedEndFlag("nt51928-fwconfig-backup-envelope", 0x35000),
            _ => throw new ArgumentOutOfRangeException(nameof(key)),
        };
    }

    // ADR 0076's fixed IC declarations intentionally differ from the retained JSON search locators.
    private static string[] ExpectedFixedEndFlag(string structureId, int retainedLength)
    {
        return
        [
            .. Expected0(),
            $"Structures[{structureId}].Locator.SearchRange.Range.Length: {retainedLength} != 4",
            $"Structures[{structureId}].Locator.SearchRange.Range.Start: 0 != {retainedLength - 4}",
        ];
    }
}
