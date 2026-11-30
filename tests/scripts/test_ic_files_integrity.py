# Copyright (c) 2026 MSP/FW3. All rights reserved.
"""Exercise rule-scoped preservation and refuse missing or contradictory proof."""
from __future__ import annotations

import copy
import importlib
from pathlib import Path

import pytest

ROOT = Path(__file__).resolve().parents[2]
FILE = 'ic/nt51926.yaml'
BINDING = 'nt51926-ctrlram-replace-fw141-runtime-single@nt51926-ctrlram-fw141-tp-work-240k'


@pytest.fixture
def checker(monkeypatch):
    monkeypatch.syspath_prepend(str(ROOT / 'scripts'))
    return importlib.import_module('check_ic_files')


@pytest.fixture(params=[False, True], ids=['jsonschema', 'fallback'])
def route(checker, request):
    tree = checker.Tree(checker.HERE, request.param)
    binding = next(b for b in tree.documents[FILE]['rules'] if b['id'] == BINDING)
    return tree, binding, binding['plan-bindings'][0]


def test_valid_declaration_preserves_named_inputs_and_stage(checker, route):
    tree, binding, link = route
    result = checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)
    item = next(i for i in result['integrity'] if i['id'] == 'header-crc')
    assert item['kind'] == 'preserve'
    assert item['sources'] == ['reference-base']
    assert item['processor-stages'] == ['nt51926-fw141-single-runtime-combiner']
    checker.fallback_schema_check(link['integrity'][0], checker.read(checker.HERE / 'schema/ic.schema.json')['$defs']['integrityFact'] | {'$defs': checker.read(checker.HERE / 'schema/ic.schema.json')['$defs']})


def test_declaration_without_same_route_proof_is_refused(checker, route):
    tree, binding, link = route
    binding['id'] = 'no-accepted-host-plan'
    with pytest.raises(ValueError, match='No same-route built-in profile'):
        checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)


def test_wrong_stage_disposition_is_refused(checker, route, monkeypatch):
    tree, binding, link = route
    documents = copy.deepcopy(checker.builtin_documents())
    profile = next(p for p in documents if isinstance(p, dict) and p.get('profileId') == BINDING.split('@')[0])
    profile['processorStages'][0]['integrityDisposition'] = 'none'
    monkeypatch.setattr(checker, 'builtin_documents', lambda: documents)
    with pytest.raises(ValueError, match='Wrong stage integrityDisposition'):
        checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)


def test_wrong_processor_range_is_refused(checker, route):
    tree, binding, link = route
    layout = tree.layout(FILE, link['layout'])
    stage = next(i for i in layout['integrity'] if i['id'] == 'nt51926-fw141-single-runtime-combiner')
    run = tree.invocations[stage['run']]
    run['may-write'].pop()
    with pytest.raises(ValueError, match='Processor may-write ranges differ'):
        checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)


@pytest.mark.parametrize('field,value,message', [
    ('sources', ['ctrlram-source'], 'sources differ'),
    ('processor-stages', [], 'stages differ'),
    ('write-locations', [], 'location differs'),
])
def test_declaration_must_match_exact_provenance(checker, route, field, value, message):
    tree, binding, link = route
    link['integrity'][0][field] = value
    with pytest.raises(ValueError, match=message):
        checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)


def test_saved_rule_layout_retains_unknown_without_binding(checker, route):
    tree, binding, link = route
    checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)
    layout = tree.layout(FILE, link['layout'])
    assert next(i for i in layout['integrity'] if i['id'] == 'header-crc')['kind'] == 'unknown'
    unaccepted = copy.deepcopy(link)
    unaccepted.pop('integrity')
    result = checker.integrity_checks.effective_layout(checker, tree, FILE, binding, unaccepted)
    assert next(i for i in result['integrity'] if i['id'] == 'header-crc')['kind'] == 'unknown'


def test_preservation_cannot_be_declared_on_raw_layout(checker, route):
    tree, binding, link = route
    next(i for i in tree.layout(FILE, link['layout'])['integrity'] if i['id'] == 'header-crc')['kind'] = 'preserve'
    with pytest.raises(ValueError, match='requires a rule/layout/plan binding'):
        checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)


def test_general_replace_mapping_must_match_region_access_policy(checker):
    tree = checker.Tree(checker.HERE)
    binding = next(b for b in tree.documents[FILE]['rules'] if b['id'].split('@')[0] == 'nt51926-general-replace-dp-single-candidate')
    link = binding['plan-bindings'][0]
    raw = next(i for i in tree.layout(FILE, link['layout'])['integrity'] if i['id'] == 'header-crc')
    declaration = copy.deepcopy(raw) | {'kind': 'preserve'}
    sources, stages = checker.integrity_checks.proof(checker, tree, FILE, binding, link, declaration)
    assert sources == ['reference-base']
    assert stages == []
    plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
    plan['user-mappings'][0]['allowed-regions'].append('flash-image')
    with pytest.raises(ValueError, match='Mapping access differs'):
        checker.integrity_checks.proof(checker, tree, FILE, binding, link, declaration)


def test_check_integrity_requires_the_exact_binding_proof(checker, route):
    tree, binding, link = route
    layout = tree.layout(FILE, link['layout'])
    plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
    context = FILE + ':' + link['layout']
    tree.check_integrity(layout, plan, context, FILE, binding, link)
    effective = checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)
    with pytest.raises(ValueError, match='Preservation requires accepted rule/layout/plan proof'):
        tree.check_integrity(effective, plan, context)


def test_declared_stage_must_actually_execute(checker, route):
    tree, binding, link = route
    plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
    plan['steps'] = []
    with pytest.raises(ValueError, match='Declared processor stage is not executed'):
        checker.integrity_checks.effective_layout(checker, tree, FILE, binding, link)
