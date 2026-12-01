# Legacy Combiner Packages

Each subfolder is one exact Combiner version. Version strings are never parsed as numbers.

Current binding:

- `1.14.0`: `toolBindingId = legacy-combiner-1.14.0`

The `1.13.0/` directory remains in the source checkout, including its original manifest and runtime. The source loader registers every discovered `manifest.json`, including this version; current profiles select 1.14.0 and the release allowlist ships only 1.14.0. Removal requires a separate owner-approved list.

Runtime profiles should reference `toolBindingId`; they must not reference absolute executable paths.

## Candidate parity evidence (2026-11-30)

The owner supplied the Combiner 1.14.0 Windows x64 executable. Its size is 40,448
bytes and its SHA-256 is
`b4934e59aa009d217679dc3c8f2a2c515cbb67f5da02b118410551d45d225445`.
The development host compared the complete outputs of 1.13.0, 1.14.0 x86 and
1.14.0 x64. All 82 routes that have inputs are equal in the three runs. Twelve
routes have no inputs. In the negative control, 54 routes changed as expected.
The comparison did not run on a clean machine. The result does not promote a
route and does not replace the complete Golden execution against the release
candidate, the firmware-owner approval or the release-owner approval.

## App-local Microsoft runtime

The current package ships `1.14.0/vcruntime140.dll` beside `Combiner.exe`,
using the same approved runtime bytes first shipped with application 1.1.8.
Windows loads this dependency from the executable directory, not the firmware
staging directory. No system installation is required on supported Windows x64.

- Component: Microsoft Visual C++ Runtime, x64, file version `14.44.35211.0`.
- Size: `124544` bytes.
- SHA-256: `d5e4d9a3e835fa679450145d6a7d94e36573a509317111904d9b3712c30d9066`.
- Official source: Visual Studio 2022 Community,
  `VC/Redist/MSVC/14.44.35112/x64/Microsoft.VC143.CRT/vcruntime140.dll`.
- Intake: 2026-09-16; unmodified file, Authenticode status `Valid`, signed by
  Microsoft Windows Software Compatibility Publisher (Microsoft Corporation).
- Redistribution: [Visual Studio 2022 redistribution list](https://learn.microsoft.com/en-us/visualstudio/releases/2022/redistribution),
  subject to the publisher's applicable Visual Studio license. This file is
  not MIT-licensed; see [third-party notices](../../THIRD_PARTY_NOTICES.md).

The packager and independent release smoke pin these exact bytes. Updating the
runtime requires a reviewed identity/notice change and clean-machine Build
verification; never substitute a file from `System32`, a debug runtime or an
unofficial download. Publisher redistribution eligibility must be confirmed
before external distribution.
