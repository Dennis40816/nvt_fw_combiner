# BUG-20261201-ic-ab-layout-metadata-envelope-gap: AB metadata-plan sources lack admitted envelopes

Status: fixed
Severity: P1
Found: 2026-12-01, primary Codex, during nfc-dynfacts at feature/1.3.0/ic-swdyn2@f35c50bff7552d4bb75b97ae4efd99467a7d9bd8
Where: catalog/routes-*.yaml metadata-plan; ic/nt51929.yaml and ic/nt51950.yaml metadata-families; IcBuiltInFirmwareSource.Metadata.Static.cs
Observed: The three Perfect AB layout profiles name nt51919-nt51929-nt51932-ab-merge@0.3.1, absent from embedded metadata-families. Partial AB profiles name nt51950-ab-merge@0.7.4, whose envelope is configuration-provider only, while ResolveStaticMetadataMap requires MetadataProvider.
Expected: Exact family/version/content-hash/map authority must exist before complete AB metadata materialization. ADR 0087/0088 forbid V2 fallback or invented ownership.
Evidence: Offline inventory of all metadata-families and AB profile metadata-plan source tuples; source-only reasoning, not an executed C# failure.
Owner: static lane / IC integration owner
Resolution: Fixed in #820: a route reads the exact family its plan names, whatever the provider role (`RouteDeclaredFamilies`), and all AB Merge routes pass the formal route closure. Checked 2027-01-02 at 347bb4f16, where CI run 53094918962 passed 43 of 43 jobs. Earlier note: Supply/reconcile the exact envelopes and provider ownership through the static lane. This lane is restricted to dynamic catalog rows/profiles and leaves IC YAML unchanged. Dynamic publication uses declared layout geometry and format policy; full bank composition remains separately gated.

## Host confirmation (2026-12-01, nfc-dyfix)

At merged head 2227d252ad55b80663bc56734626c171e6bbfdbb, dy5-Bootstrap.txt
confirms three Perfect AB static-publication MissingFact failures. The exact
metadata envelopes remain integration-owner inputs. The separate static
end-flag admission conflict is recorded in
BUG-20261201-ic-static-end-flag-authority.md.
