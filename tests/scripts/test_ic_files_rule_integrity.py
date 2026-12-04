# Copyright (c) 2026 Dennis Liu. All rights reserved.
"""Shared rule integrity keeps raw facts unknown and proves each admitted writer."""
from __future__ import annotations

import copy

import pytest
from jsonschema import Draft202012Validator, ValidationError

from test_ic_files_integrity import route_checker, route_baseline


@pytest.mark.parametrize('file', [
    'nt51917', 'nt51923', 'nt51926', 'nt51927', 'nt51928', 'nt51929', 'nt51950', 'nt51951',
])
def test_general_merge_rule_preserves_only_user_bytes(route_checker, route_baseline, file):
    path = 'ic/' + file + '.yaml'
    binding = next(b for b in route_baseline.documents[path]['rules'] if b['id'] == 'general-merge')
    link = binding['plan-bindings'][0]
    raw = route_baseline.layout(path, link['layout'])
    result = route_checker.integrity_checks.effective_layout(
        route_checker, route_baseline, path, binding, link)
    fact = next(i for i in result['integrity'] if i['id'] == 'header-crc')
    assert fact['kind'] == 'preserve'
    assert fact['sources'] == ['source']
    assert fact['processor-stages'] == []
    assert next(i for i in raw['integrity'] if i['id'] == 'header-crc')['kind'] == 'unknown'


def test_general_merge_without_v2_evidence_stays_unknown(route_checker, route_baseline):
    path = 'ic/nt51925.yaml'
    binding = next(b for b in route_baseline.documents[path]['rules'] if b['id'] == 'general-merge')
    result = route_checker.integrity_checks.effective_layout(
        route_checker, route_baseline, path, binding, binding['plan-bindings'][0])
    assert next(i for i in result['integrity'] if i['id'] == 'header-crc')['kind'] == 'unknown'


@pytest.mark.parametrize('phase', ['pre', 'steps', 'post'])
def test_general_merge_automatic_writer_is_refused(route_checker, route_baseline, phase):
    tree = copy.deepcopy(route_baseline)
    path = 'ic/nt51917.yaml'
    binding = next(b for b in tree.documents[path]['rules'] if b['id'] == 'general-merge')
    tree.rules['general-merge']['plans'][0][phase] = [{'kind': 'integrity', 'run': 'unexpected'}]
    with pytest.raises(ValueError, match='no automatic writers or processors'):
        route_checker.integrity_checks.effective_layout(
            route_checker, tree, path, binding, binding['plan-bindings'][0])


def test_removing_rule_declaration_restores_unknown(route_checker, route_baseline):
    tree = copy.deepcopy(route_baseline)
    tree.rules['general-merge'].pop('integrity')
    path = 'ic/nt51917.yaml'
    binding = next(b for b in tree.documents[path]['rules'] if b['id'] == 'general-merge')
    result = route_checker.integrity_checks.effective_layout(
        route_checker, tree, path, binding, binding['plan-bindings'][0])
    assert next(i for i in result['integrity'] if i['id'] == 'header-crc')['kind'] == 'unknown'


def test_general_merge_cannot_add_automatic_integrity_verification(route_checker, route_baseline):
    tree = copy.deepcopy(route_baseline)
    path = 'ic/nt51917.yaml'
    binding = next(b for b in tree.documents[path]['rules'] if b['id'] == 'general-merge')
    link = binding['plan-bindings'][0]
    tree.layout(path, link['layout'])['checks'] = [{'id': 'unexpected-verification'}]
    with pytest.raises(ValueError, match='no automatic writers or processors'):
        route_checker.integrity_checks.effective_layout(route_checker, tree, path, binding, link)


@pytest.mark.parametrize('field,value', [
    ('kind', 'none'), ('sources', []), ('unknown-field', True),
    ('processor-stages', 'not-an-array'), ('write-locations', []),
])
@pytest.mark.parametrize('engine', ['jsonschema', 'fallback'])
def test_rule_integrity_schema_refuses_invalid_declaration(route_checker, route_baseline, field, value, engine):
    rule = copy.deepcopy(route_baseline.rules['general-merge'])
    rule['integrity'][0][field] = value
    schema = route_checker.read(route_checker.HERE / 'schema/rule.schema.json')
    if engine == 'fallback':
        with pytest.raises(ValueError):
            route_checker.fallback_schema_check(rule, schema)
    else:
        with pytest.raises(ValidationError):
            Draft202012Validator(schema).validate(rule)


AB_CASES = [(ic, count, bank) for ic, counts in [
    ('nt51919', range(1, 9)), ('nt51929', range(1, 9)), ('nt51932', range(1, 9)),
    ('nt51950', [1, 2]), ('nt51951', [1, 2]),
] for count in counts for bank in ['a', 'b', 'both']]


@pytest.mark.parametrize('ic,count,bank', AB_CASES)
def test_ab_rule_uses_local_stages_and_b_finalizer(route_checker, route_baseline, ic, count, bank):
    path = 'ic/' + ('nt51929' if ic in {'nt51919', 'nt51932'} else ic) + '.yaml'
    facts = {'ic-count': count, 'setting.banks': bank, 'reference-base': True,
             'fields.common-fw-version': '1.0.0'}
    candidates = [b for b in route_baseline.documents[path]['rules']
                  if b['rule'].startswith('ab-replace.') and ic.upper() in b['ic-refs']
                  and any(route_checker.matches(case['when'], facts)
                          for v in b['variants'] for case in v['cases'])]
    assert len(candidates) == 1
    binding = candidates[0]
    raw, _, _, _, identity = route_baseline.select(path, binding['id'], facts)
    link = next(l for l in binding['plan-bindings'] if l['layout'] == identity[0])
    result = route_checker.integrity_checks.effective_layout(
        route_checker, route_baseline, path, binding, link)
    declaration = next(i for i in result['integrity'] if i['id'] == 'header-crc')
    assert declaration['kind'] == 'preserve'
    assert declaration['sources'] == ['reference-base']
    assert declaration['processor-stages']
    expected_finalizer = ic in {'nt51950', 'nt51951'} and bank != 'a'
    assert (ic + '-ab-combiner' in declaration['processor-stages']) == expected_finalizer
    assert next(i for i in raw['integrity'] if i['id'] == 'header-crc')['kind'] == 'unknown'


@pytest.mark.parametrize('mutation,message', [
    ('local-unknown', 'Unproved local bank integrity'),
    ('local-range', 'Processor may-write ranges differ'),
    ('missing-finalizer', 'requires its finalizer'),
    ('missing-imports', 'do not match declared bank selection'),
    ('swapped-imports', 'import ranges differ'),
    ('finalizer-range', 'Processor may-write ranges differ'),
])
def test_ab_unproved_processor_or_import_is_refused(route_checker, route_baseline, mutation, message):
    tree = copy.deepcopy(route_baseline)
    path = 'ic/nt51950.yaml'
    binding = next(b for b in tree.documents[path]['rules']
                   if b['id'] == 'ab-replace@nt51950-ab-merge-512k@1-ic')
    link = binding['plan-bindings'][0]
    layout = tree.layout(path, link['layout'])
    plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
    local_binding = next(b for b in tree.documents[path]['rules']
                         if b['id'] == layout['bank-processing'][0]['rule'])
    local_link = local_binding['plan-bindings'][0]
    local = tree.layout(path, local_link['layout'])
    if mutation == 'local-unknown':
        local_link.pop('integrity')
    elif mutation == 'local-range':
        stage = next(i for i in local['integrity'] if i.get('run') in tree.invocations
                     and tree.invocations[i['run']]['kind'] != 'vendor-footer')
        tree.invocations[stage['run']]['may-write'].pop()
    elif mutation == 'missing-finalizer':
        layout['bank-processing'][1].pop('finalize')
    elif mutation == 'missing-imports':
        plan['post'] = []
    elif mutation == 'swapped-imports':
        plan['post'][0]['to'], plan['post'][1]['to'] = plan['post'][1]['to'], plan['post'][0]['to']
    else:
        tree.invocations[layout['bank-processing'][1]['finalize']]['may-write'].pop()
    with pytest.raises(ValueError, match=message):
        route_checker.integrity_checks.effective_layout(route_checker, tree, path, binding, link)


def test_ab_finalizer_cannot_claim_no_crc(route_checker, route_baseline, monkeypatch):
    documents = copy.deepcopy(route_checker.builtin_documents())
    for profile in documents:
        if isinstance(profile, dict):
            for stage in profile.get('processorStages', []):
                if stage['processorStageId'] == 'nt51950-ab-combiner':
                    stage['integrityDisposition'] = 'none'
    monkeypatch.setattr(route_checker, 'builtin_documents', lambda: documents)
    path = 'ic/nt51950.yaml'
    binding = next(b for b in route_baseline.documents[path]['rules']
                   if b['id'] == 'ab-replace@nt51950-ab-merge-512k@1-ic')
    with pytest.raises(ValueError, match='Wrong B finalizer integrityDisposition'):
        route_checker.integrity_checks.effective_layout(
            route_checker, route_baseline, path, binding, binding['plan-bindings'][0])
